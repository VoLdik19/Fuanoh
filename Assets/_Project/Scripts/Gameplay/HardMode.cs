using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

namespace M2
{
    /// <summary>Žádost klienta o vstup (to = 0) a odpověď hostitele (ok, text); state = platná obtížnost dungeonů (bity podle mapy).</summary>
    [Serializable] public class HardMsg { public int map; public bool hard, ok, state; public int mask; public string text; }

    /// <summary>
    /// v0.28.0 (H1): těžká verze dungeonů Nevreth, Doly Černé rudy a Zapečetěný chrám.
    /// Odemkne ji první dokončení normální verze a vyšší level. O obtížnosti rozhoduje hostitel: platí pro celý dungeon,
    /// dokud v něm někdo je; po odchodu všech se dungeon vrátí na normální.
    ///
    /// Kromě vyšších statů (<see cref="Hp"/>, <see cref="Dmg"/>) má každý dungeon vlastní mechaniku:
    ///  • Nevreth – mrtví po chvíli vybuchnou (fialový kruh) a Morvaka při 66 % a 33 % HP chrání jeho strážci.
    ///  • Doly – kratší limit, na hráče padá strop a Hrudar při polovině HP zavalí sluj a zrychlí.
    ///  • Chrám – pasti běží rychleji, Kharzul zapaluje dva kruhy naráz a láva teče už od druhé fáze.
    /// </summary>
    public static class HardMode
    {
        static int mask;                 // bit = index mapy
        static readonly float[] reserved = new float[16];   // hostitel: hráč právě vchází (chvíli ho ještě nevidí uvnitř)
        const float ReserveSeconds = 12f;

        public static bool On(int map) => map >= 0 && (mask & (1 << map)) != 0;
        public static bool OnAt(Vector3 world) { if (mask == 0) return false; var m = WorldMap.At(world); return m != null && On(m.index); }

        public static float Hp(MobDef d) => d.isBoss ? 1.7f : d.isMetin ? 1.5f : 1.9f;
        public const float Dmg = 1.45f, Exp = 1.5f;

        public static readonly int[] Maps = { Dungeon.MapIndex, Mine.MapIndex, Temple.MapIndex };
        public static int MinLevel(int map) => map == Dungeon.MapIndex ? 32 : map == Mine.MapIndex ? 45 : 60;

        /// <summary>Kolikrát hráč dokončil normální i těžkou verzi.</summary>
        static int Clears(PlayerData d, int map) => map == Dungeon.MapIndex ? d.stNevreth : map == Mine.MapIndex ? d.stMine : d.stTemple;

        public static bool Unlocked(LocalPlayer p, int map, out string why)
        {
            why = null;
            if (Clears(p.ch.data, map) < 1) { why = Loc.T("Těžká verze se odemkne, až dungeon poprvé dokončíš."); return false; }
            if (p.ch.data.level < MinLevel(map)) { why = Loc.T("Těžká verze je od levelu ") + MinLevel(map) + "."; return false; }
            return true;
        }

        public static string Describe(int map)
        {
            if (map == Dungeon.MapIndex) return Loc.T("Těžká verze: mrtví po chvíli vybuchnou, Morvaka chrání strážci. Lepší truhla.");
            if (map == Mine.MapIndex) return Loc.T("Těžká verze: limit 12 minut, na hlavu ti padá strop, Hrudar zavalí sluj. Lepší truhla.");
            return Loc.T("Těžká verze: rychlejší pasti, Kharzul zapaluje dva kruhy naráz a láva teče dřív. Lepší truhla.");
        }

        // ------------------------------------------------------------------ vstup
        static Action onAccepted;
        static int waitMap; static bool waitHard; static float waitUntil;

        /// <summary>Hráč chce dovnitř v dané obtížnosti. enter se zavolá, až hostitel souhlasí (v singleplayeru hned).</summary>
        public static void Request(LocalPlayer p, int map, bool hard, Action enter)
        {
            if (hard && !Unlocked(p, map, out string why)) { p.ch.Msg(why, new Color(1f, 0.6f, 0.4f)); return; }
            if (World.I != null && World.I.authority)
            {
                if (HostTry(map, hard, out string no)) enter(); else p.ch.Msg(no, new Color(1f, 0.6f, 0.4f));
                return;
            }
            if (waitUntil > Time.time) return;
            waitMap = map; waitHard = hard; onAccepted = enter; waitUntil = Time.time + 4f;
            Net.I?.ClientSendHard(new HardMsg { map = map, hard = hard });
        }

        static int PlayersIn(int map)
        {
            int n = 0;
            if (World.I != null) foreach (var a in World.I.avatars) if (a != null && WorldMap.At(a.Pos)?.index == map) n++;
            return n;
        }

        /// <summary>Hostitel: smí se do dungeonu vstoupit v této obtížnosti? Prázdný dungeon se podle ní nastaví.</summary>
        public static bool HostTry(int map, bool hard, out string why)
        {
            why = null;
            if (Array.IndexOf(Maps, map) < 0 || World.I == null) { why = ""; return false; }
            if (On(map) != hard)
            {
                bool busy = PlayersIn(map) > 0 || Time.time < reserved[map] || map == Mine.MapIndex && Mine.State != Mine.RunState.Idle;
                if (busy)
                {
                    why = On(map) ? Loc.T("V dungeonu právě běží těžká verze. Přidej se k ní, nebo počkej, až se vyprázdní.")
                                  : Loc.T("V dungeonu právě běží normální verze. Přidej se k ní, nebo počkej, až se vyprázdní.");
                    return false;
                }
                Set(map, hard);
                if (map != Mine.MapIndex) World.I.ResetDungeon(map);   // doly se staví až při startu výpravy
            }
            reserved[map] = Time.time + ReserveSeconds;
            return true;
        }

        static void Set(int map, bool hard)
        {
            mask = hard ? mask | (1 << map) : mask & ~(1 << map);
            Broadcast();
        }

        /// <summary>Hostitel: dungeon se vyprázdnil → zpátky na normální (vrací true, když se něco změnilo).</summary>
        public static bool HostEmptied(int map)
        {
            if (!On(map) || Time.time < reserved[map]) return false;
            Set(map, false);
            return true;
        }

        /// <summary>Hostitel: někdo teprve vchází – dungeon ještě neobnovovat.</summary>
        public static bool Reserved(int map) => map >= 0 && map < reserved.Length && On(map) && Time.time < reserved[map];

        static float sendT;
        static void Broadcast() { sendT = 3f; Net.I?.HostSendHard(new HardMsg { state = true, mask = mask }); }

        /// <summary>Hostitel: žádost klienta.</summary>
        public static HardMsg HostHandle(HardMsg m)
        {
            bool ok = HostTry(m.map, m.hard, out string why);
            return new HardMsg { map = m.map, hard = m.hard, ok = ok, text = why, mask = mask };
        }

        /// <summary>Klient: stav nebo odpověď hostitele.</summary>
        public static void Receive(HardMsg m)
        {
            mask = m.mask;
            if (m.state || Time.time > waitUntil || m.map != waitMap || m.hard != waitHard) return;
            waitUntil = 0f;
            var go = onAccepted; onAccepted = null;
            var p = World.I != null ? World.I.local : null;
            if (p == null) return;
            if (m.ok) go?.Invoke(); else if (!string.IsNullOrEmpty(m.text)) p.ch.Msg(m.text, new Color(1f, 0.6f, 0.4f));
        }

        public static void Reset() { mask = 0; for (int i = 0; i < reserved.Length; i++) reserved[i] = 0f; blasts.Clear(); shieldPhase = 0; guards.Clear(); collapsed = false; waitUntil = 0f; onAccepted = null; }

        // ------------------------------------------------------------------ mechaniky (hostitel)
        static readonly List<(float at, Vector3 pos)> blasts = new List<(float, Vector3)>();
        static float rockT;

        /// <summary>Každý snímek na hostiteli.</summary>
        public static void HostTick(World w, float dt)
        {
            if (mask != 0) { sendT -= dt; if (sendT <= 0f) Broadcast(); }   // kdo se připojí později, dozví se obtížnost do 3 s
            for (int i = blasts.Count - 1; i >= 0; i--)
                if (Time.time >= blasts[i].at)
                {
                    Temple.SpawnHazard(Temple.HazardKind.Soul, blasts[i].pos, 0f, 3.2f, 1.5f, 0.2f, 0.22f);
                    blasts.RemoveAt(i);
                }
            if (On(Mine.MapIndex) && Mine.State == Mine.RunState.Running)
            {
                rockT -= dt;
                if (rockT <= 0f)
                {
                    rockT = Random.Range(5.5f, 8f);
                    foreach (var a in w.avatars)
                    {
                        if (a == null || a.IsDead || !Mine.In(a.Pos)) continue;
                        // jeden kámen přímo na hráče, druhý vedle, aby nestačil krok stranou bez dívání
                        Rock(a.Pos);
                        var r = Random.insideUnitCircle.normalized * Random.Range(3.5f, 5f);
                        Rock(a.Pos + new Vector3(r.x, 0, r.y));
                    }
                }
            }
        }

        static void Rock(Vector3 p)
        {
            if (Mine.Walkable(p, 0.5f)) Temple.SpawnHazard(Temple.HazardKind.Rock, p, 0f, 2.6f, 1.4f, 0.2f, 0.2f);
        }

        /// <summary>Hostitel: monstrum v těžkém dungeonu padlo.</summary>
        public static void OnMobKilled(Monster m)
        {
            if (m == null || m.def.isMetin || m.def.isBoss || !m.HardNow || m.Map.index != Dungeon.MapIndex) return;
            blasts.Add((Time.time + 0.6f, m.transform.position));
        }

        static int shieldPhase;
        static readonly List<Monster> guards = new List<Monster>();
        static bool collapsed;
        static float shieldMsgT;

        public static bool Shielded { get { guards.RemoveAll(g => g == null || g.dead); return guards.Count > 0; } }

        public static void OnBossSpawned(string id)
        {
            if (id == Dungeon.BossId) { shieldPhase = 0; guards.Clear(); }
            if (id == Mine.BossId) collapsed = false;
        }

        /// <summary>Hostitel: zásah bosse v těžké verzi – strážci Morvaka zadrží 90 % zranění.</summary>
        public static int BossDamage(Monster m, int dmg)
        {
            if (!m.HardNow || m.def.id != Dungeon.BossId || !Shielded) return dmg;
            if (Time.time > shieldMsgT) { shieldMsgT = Time.time + 5f; Temple.Shout(Dungeon.MapIndex, Loc.T("Morvaka chrání jeho strážci. Nejdřív zabij je!")); }
            return Mathf.Max(1, dmg / 10);
        }

        /// <summary>Hostitel: po každém zásahu bosse zkontroluje, jestli nezačíná další fáze.</summary>
        public static void BossHit(Monster m, Avatar attacker)
        {
            if (!m.HardNow || m.dead) return;
            if (m.def.id == Dungeon.BossId)
            {
                int want = m.HP01 < 0.33f ? 2 : m.HP01 < 0.66f ? 1 : 0;
                if (want <= shieldPhase) return;
                shieldPhase = want;
                Temple.Shout(Dungeon.MapIndex, Loc.T("Morvak: „Ke mně, moji strážci!“"));
                const string id = "nev_warden";
                var g = new MonsterGroup { center = m.transform.position, mobIds = new[] { id }, temporary = true };
                for (int i = 0; i < 2 + want; i++)
                {
                    float a = (i / (float)(2 + want)) * Mathf.PI * 2f;
                    var p = Dungeon.ClampInside(m.transform.position + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 5f, m.transform.position);
                    var s = World.I.SpawnMonster(id, WorldMap.GroundAt(p), g);
                    if (s == null) continue;
                    guards.Add(s);
                    if (attacker != null) s.SetTarget(attacker, false);
                }
            }
            if (m.def.id == Mine.BossId && !collapsed && m.HP01 < 0.5f)
            {
                collapsed = true;
                m.speedMul = 1.3f; m.cdMul = 0.75f;
                Temple.Shout(Mine.MapIndex, Loc.T("Hrudar: „Pohřbím vás tu všechny!“"));
                for (int i = 0; i < 9; i++)
                {
                    var r = Random.insideUnitCircle * 14f;
                    Rock(m.transform.position + new Vector3(r.x, 0, r.y));
                }
            }
        }

        // ------------------------------------------------------------------ odměna
        /// <summary>Truhla těžké verze navíc: jistý kus výbavy s 3 bonusy a vyšším +, drahokam a šance na vzácné věci.</summary>
        public static void AddLoot(List<ItemInstance> list, int map, int job, ref int yang)
        {
            yang = Mathf.RoundToInt(yang * 1.8f);
            string w = map == Dungeon.MapIndex ? "battle_sword" : map == Mine.MapIndex ? "justice_sword" : "seal_sword";
            string armor = map == Temple.MapIndex ? "seal_plate" : BestArmor(map == Dungeon.MapIndex ? 34 : 45, job);
            string id = Random.value < 0.5f || armor == null ? DB.ForJob(w, job) : armor;
            var it = new ItemInstance(id, 1, Random.Range(3, 6));
            it.RollBonuses(Character.Rng, 3);
            list.Add(it);
            var gem = DB.GemKinds[Random.Range(0, DB.GemKinds.Length)];
            list.Add(new ItemInstance(DB.GemId(gem.key, map == Dungeon.MapIndex ? 1 : 2)));
            list.Add(new ItemInstance("reinforce_item"));
            if (Random.value < (map == Temple.MapIndex ? 0.12f : 0.05f)) list.Add(new ItemInstance("ancient_rune"));
            if (Random.value < (map == Temple.MapIndex ? 0.3f : 0.12f)) list.Add(new ItemInstance("master_book"));
        }

        static string BestArmor(int level, int job)
        {
            ItemDef best = null;
            foreach (var d in DB.Items.Values)
                if (d.type == ItemType.Armor && d.level <= level && d.AllowsJob(job) && (best == null || d.level > best.level)) best = d;
            return best?.id;
        }

        public static void TestDropGuards() => guards.Clear();
        public static void TestEndReserve() { for (int i = 0; i < reserved.Length; i++) reserved[i] = 0f; }
        public static int Coins(int normal) => normal * 2;
    }
}
