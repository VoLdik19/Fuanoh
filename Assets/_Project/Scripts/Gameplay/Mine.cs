using System.Collections.Generic;
using UnityEngine;

namespace M2
{
    /// <summary>
    /// v0.19.0 (H2): Doly Černé rudy – druhý dungeon, 6. mapa (index 5, střed 5000,0), od Lv 35, vstup přes Strážce dolů na SV Údolí Puertono (DungeonGate).
    /// Je to časovka pro partu: když do dolů vstoupí první hráč, monstra se rozestaví nanovo a běží limit 15 minut.
    /// Kdo je v dolech, když padne Hrudar, dostane truhlu podle času: do 7 min zlatou, do 10 min stříbrnou, jinak bronzovou.
    /// Po vypršení času nebo po odměně se doly vyprázdní a hráče to vyhodí ven ke vchodu; další výprava jde hned potom.
    /// Stav výpravy drží host (<see cref="HostTick"/>) a posílá ho klientům (<see cref="MineStateMsg"/>).
    /// </summary>
    public static class Mine
    {
        public const int MapIndex = 5;
        public const int MinLevel = 35;
        public const string BossId = "boss_mine";
        public const float TimeLimit = 15 * 60f;
        public static readonly float[] TierTimes = { 7 * 60f, 10 * 60f, TimeLimit };   // zlato, stříbro, bronz
        /// <summary>v0.28.0 (H1): těžká verze má kratší limit i hranice truhel.</summary>
        static readonly float[] HardTimes = { 6 * 60f, 8.5f * 60f, 12 * 60f };
        public static float[] Tiers => HardMode.On(MapIndex) ? HardTimes : TierTimes;
        public static float Limit => Tiers[2];
        public const float DoneSeconds = 150f;      // po pádu bosse: čas na truhlu a odchod
        public const float FailSeconds = 8f;        // po vypršení času: hláška a vyhození
        public const float CloseSeconds = 4f;       // úklid dolů (hráče to vyhodí ven)
        public const float EmptyAbortSeconds = 20f; // v dolech nikdo není → výprava se zruší

        public static Vector3 Origin => new Vector3(MapIndex * WorldMap.MapSpacing, 0, 0);
        public static Vector3 W(float x, float z) => Origin + new Vector3(x, 0, z);
        public static Vector3 W(Vector3 l) => Origin + new Vector3(l.x, 0, l.z);

        public static readonly Vector3 EntranceLocal = new Vector3(0, 0, -106f);   // v0.28.0: dál od portálu, ať za ním neskončí kamera
        public static readonly Vector3 ExitLocal = new Vector3(0, 0, -117f);
        public static readonly Vector3 BossLocal = new Vector3(-17f, 0, 16f);
        public static readonly Vector3 ChestLocal = new Vector3(-17f, 0, 33f);
        public static readonly Vector3 BossExitLocal = new Vector3(-34f, 0, 34f);

        /// <summary>Štoly a síně (lokálně): xMin, zMin, xMax, zMax.</summary>
        public static readonly Vector4[] Areas =
        {
            new Vector4(-10, -120, 10, -100),   // 0 vstupní štola
            new Vector4(-3, -101, 3, -76),      // 1 přístupová štola
            new Vector4(-16, -77, 16, -55),     // 2 rozcestí
            new Vector4(15, -69, 60, -63),      // 3 kolejová štola
            new Vector4(59, -85, 91, -45),      // 4 rudná jeskyně
            new Vector4(71, -46, 77, 0),        // 5 šachta
            new Vector4(50, -1, 96, 30),        // 6 tavírna
            new Vector4(5, 10, 51, 16),         // 7 západní štola
            new Vector4(-40, -5, 6, 40),        // 8 Hrudarova sluj
        };

        static readonly string[] AreaNames =
        {
            "Vstupní štola", "Přístupová štola", "Rozcestí", "Kolejová štola", "Rudná jeskyně", "Šachta", "Tavírna", "Západní štola", "Hrudarova sluj",
        };

        public static string AreaName(Vector3 world)
        {
            var l = world - Origin;
            for (int i = Areas.Length - 1; i >= 0; i--)
            {
                var a = Areas[i];
                if (l.x >= a.x && l.x <= a.z && l.z >= a.y && l.z <= a.w) return Loc.T(AreaNames[i]);
            }
            return Loc.T("Doly Černé rudy");
        }

        public static bool Walkable(Vector3 world, float r)
        {
            var l = world - Origin;
            return Dungeon.OutsideDistance(Areas, l.x, l.z) <= -r;
        }

        public static bool In(Vector3 world) => WorldMap.At(world)?.index == MapIndex;

        /// <summary>Skupiny monster (lokálně). Poslední je boss.</summary>
        public static readonly (Vector3 c, string[] ids)[] Groups =
        {
            (new Vector3(0, 0, -86), new[] { "mine_digger", "mine_digger" }),
            (new Vector3(-6, 0, -66), new[] { "mine_digger", "mine_slinger", "mine_digger" }),
            (new Vector3(8, 0, -60), new[] { "mine_slinger", "mine_slinger" }),
            (new Vector3(38, 0, -66), new[] { "mine_digger", "mine_digger", "mine_slinger" }),
            (new Vector3(68, 0, -74), new[] { "ore_golem" }),
            (new Vector3(82, 0, -56), new[] { "mine_overseer", "mine_digger", "mine_digger" }),
            (new Vector3(74, 0, -24), new[] { "mine_digger", "mine_slinger", "mine_digger" }),
            (new Vector3(62, 0, 14), new[] { "ore_golem", "mine_slinger" }),
            (new Vector3(84, 0, 20), new[] { "mine_overseer", "mine_slinger", "mine_slinger" }),
            (new Vector3(28, 0, 13), new[] { "mine_digger", "mine_digger", "mine_digger" }),
            (BossLocal, new[] { BossId, "mine_overseer", "ore_golem" }),
        };

        // ================================================================== výprava (host je autorita)
        public enum RunState { Idle, Running, Done, Failed, Closing }
        public static RunState State { get; private set; }
        static float runStart, stateUntil, emptyT;
        public static float FinishTime { get; private set; }   // za kolik sekund padl boss
        public static int Tier { get; private set; }            // 0 = zlato, 1 = stříbro, 2 = bronz
        static float sendT;
        public static readonly List<MonsterGroup> groups = new List<MonsterGroup>();

        public static float Elapsed => State == RunState.Running ? Time.time - runStart : FinishTime;
        public static float Remaining => Mathf.Max(0f, Limit - Elapsed);
        public static float StateLeft => Mathf.Max(0f, stateUntil - Time.time);
        public static int TierFor(float t) => t <= Tiers[0] ? 0 : t <= Tiers[1] ? 1 : 2;
        public static string TierName(int t) => t == 0 ? Loc.T("Zlatá") : t == 1 ? Loc.T("Stříbrná") : Loc.T("Bronzová");
        public static Color TierColor(int t) => t == 0 ? new Color(1f, 0.8f, 0.3f) : t == 1 ? new Color(0.82f, 0.86f, 0.92f) : new Color(0.85f, 0.55f, 0.32f);

        /// <summary>Testy: kolik výprav začalo / skončilo neúspěchem.</summary>
        public static int TestRuns, TestFails;

        /// <summary>Testy: posune hodiny výpravy o s sekund dopředu.</summary>
        public static void TestShift(float s) { runStart -= s; stateUntil -= s; }

        public static void ResetState()
        {
            State = RunState.Idle; runStart = 0f; stateUntil = 0f; emptyT = 0f; FinishTime = 0f; Tier = 2;
            eligible = false;
        }

        public static int PlayersInMine()
        {
            int n = 0;
            if (World.I == null) return 0;
            foreach (var a in World.I.avatars) if (a != null && In(a.Pos)) n++;
            return n;
        }

        /// <summary>Odolnost bosse podle počtu hráčů v dolech (jako Kharzul).</summary>
        public static float BossDamageTakenMul() => 1f / (1f + 0.45f * Mathf.Max(0, PlayersInMine() - 1));

        /// <summary>Host: řídí výpravu (volá World.Update 4× za sekundu).</summary>
        public static void HostTick(World w)
        {
            int n = PlayersInMine();
            switch (State)
            {
                case RunState.Idle:
                    if (n > 0) StartRun(w);
                    break;
                case RunState.Running:
                    if (n == 0) { emptyT += 0.25f; if (emptyT > EmptyAbortSeconds) Close(w); }
                    else emptyT = 0f;
                    if (Time.time - runStart > Limit)
                    {
                        State = RunState.Failed; stateUntil = Time.time + FailSeconds; FinishTime = Limit; TestFails++;
                        Despawn(w);
                        Broadcast(true);
                    }
                    break;
                case RunState.Done:
                case RunState.Failed:
                    if (Time.time > stateUntil) Close(w);
                    break;
                case RunState.Closing:
                    if (Time.time > stateUntil) { State = RunState.Idle; HardMode.HostEmptied(MapIndex); Broadcast(true); }
                    break;
            }
            sendT -= 0.25f;
            if (sendT <= 0f && (State != RunState.Idle || n > 0)) Broadcast(false);
        }

        static void StartRun(World w)
        {
            Despawn(w);
            foreach (var g in groups) w.RespawnGroup(g);
            State = RunState.Running; runStart = Time.time; emptyT = 0f; FinishTime = 0f; Tier = 2; TestRuns++;
            Broadcast(true);
        }

        static void Close(World w)
        {
            Despawn(w);
            DungeonChest.Clear(DungeonChest.Kind.Mine);
            State = RunState.Closing; stateUntil = Time.time + CloseSeconds;
            Broadcast(true);
        }

        /// <summary>Odstraní všechna monstra v dolech (i vyvolaná bossem) – bez kořisti a bez obnovy.</summary>
        static void Despawn(World w)
        {
            var list = new List<Monster>();
            foreach (var m in w.monsters.Values) if (m != null && In(m.transform.position)) list.Add(m);
            foreach (var m in list) w.DespawnMonster(m);
            foreach (var g in groups) { g.members.Clear(); g.respawnAt = -1f; }
        }

        static void Broadcast(bool now)
        {
            sendT = 2f;
            Net.I?.HostSendMine(new MineStateMsg { state = (int)State, elapsed = Elapsed, left = StateLeft, tier = Tier });
        }

        /// <summary>Klient: stav od hostu.</summary>
        public static void ApplyState(MineStateMsg m)
        {
            var prev = State;
            State = (RunState)m.state;
            if (State == RunState.Running) runStart = Time.time - m.elapsed;
            else FinishTime = m.elapsed;
            stateUntil = Time.time + m.left;
            Tier = m.tier;
            if (prev != State) OnStateChanged(prev);
        }

        static void OnStateChanged(RunState prev)
        {
            var w = World.I;
            if (w == null || w.local == null || !In(w.local.transform.position)) return;
            var ch = w.local.ch;
            if (State == RunState.Running && prev != RunState.Running) ch.Msg(string.Format(Loc.T("Výprava začala! Doběhni k Hrudarovi do {0} minut. Čím rychleji, tím lepší truhla."), Mathf.RoundToInt(Limit / 60f)), new Color(1f, 0.8f, 0.45f));
            if (State == RunState.Failed) ch.Msg(Loc.T("Čas vypršel. Hrudar zavalil štoly – doly tě vyhodí ven."), new Color(1f, 0.45f, 0.35f));
        }

        // ================================================================== hráč (lokálně)
        static float kickT;

        /// <summary>Lokální hráč: vyhození z dolů po neúspěchu a při úklidu.</summary>
        public static void LocalTick(LocalPlayer p)
        {
            if (p == null || p.IsDead || !In(p.transform.position)) { kickT = 0f; return; }
            bool kick = State == RunState.Closing || (State == RunState.Failed && StateLeft < FailSeconds - 3f);
            if (!kick) { kickT = 0f; return; }
            kickT += Time.deltaTime;
            if (kickT < 0.3f) return;
            kickT = 0f;
            Leave(p);
        }

        public static void Leave(LocalPlayer p)
        {
            p.TeleportTo(World.TownSpawnFor(p.transform.position), 0f);
            Sfx.Play(SfxId.Teleport);
            p.ch.Msg(Loc.T("Vrátil ses z dolů."), new Color(0.6f, 0.9f, 1f));
            Net.I?.SendPlayerState(p, true);
        }

        public static bool CanEnter(LocalPlayer p, out string why)
        {
            why = null;
            if (p.ch.data.level < MinLevel) { why = Loc.T("Do Dolů Černé rudy tě pustím až od levelu 35."); return false; }
            if (State == RunState.Done || State == RunState.Failed || State == RunState.Closing)
            {
                why = Loc.T("V dolech se ještě uklízí po minulé výpravě. Zkus to za ") + Mathf.CeilToInt(StateLeft + (State == RunState.Closing ? 0f : CloseSeconds)) + " s.";
                return false;
            }
            return true;
        }

        public static void Enter(LocalPlayer p)
        {
            bool join = State == RunState.Running;
            p.TeleportTo(W(EntranceLocal.x + Random.Range(-2f, 2f), EntranceLocal.z + Random.Range(-1f, 1f)), 0f);
            FX.Ring(p.transform.position, 4f, new Color(0.8f, 0.55f, 1f));
            Sfx.Play(SfxId.Teleport);
            p.ch.Msg(join ? Loc.T("Připojil ses k probíhající výpravě v Dolech Černé rudy.")
                          : string.Format(Loc.T("Sestoupil jsi do Dolů Černé rudy. Hrudar čeká na konci štol – máš {0} minut."), Mathf.RoundToInt(Limit / 60f)), new Color(0.85f, 0.7f, 1f));
            if (World.I != null && World.I.authority && State == RunState.Idle) HostTick(World.I);   // výprava začne hned (singleplayer, host)
            Net.I?.SendPlayerState(p, true);
        }

        // ================================================================== truhla
        public static int killSerial;
        public static int lootedSerial = -1;
        static bool eligible;

        /// <summary>Hrudar padl (host i klienti): konec výpravy a truhla podle času.</summary>
        public static void OnBossDied()
        {
            killSerial++;
            var w = World.I;
            if (State == RunState.Running)
            {
                FinishTime = Time.time - runStart;
                Tier = TierFor(FinishTime);
                State = RunState.Done; stateUntil = Time.time + DoneSeconds;
                if (w != null && w.authority) Broadcast(true);
            }
            eligible = w != null && w.local != null && In(w.local.transform.position);
            DungeonChest.Spawn(W(ChestLocal), killSerial, DungeonChest.Kind.Mine);
            if (eligible)
                w.local.ch.Msg(Loc.T("Hrudar padl za ") + Clock(FinishTime) + "! " + TierName(Tier) + Loc.T(" truhla čeká v sluji."), TierColor(Tier));
        }

        public static void OnBossSpawned() { DungeonChest.Clear(DungeonChest.Kind.Mine); }

        public static bool CanLoot(int serial) => eligible && lootedSerial != serial;

        public static string Clock(float t) { int s = Mathf.Max(0, Mathf.FloorToInt(t)); return (s / 60) + ":" + (s % 60).ToString("00"); }

        /// <summary>Vlastní odměna podle stupně truhly (každý si losuje sám).</summary>
        public static List<ItemInstance> RollLoot(int job, int tier, out int yang)
        {
            var list = new List<ItemInstance>();
            yang = tier == 0 ? Random.Range(120000, 180001) : tier == 1 ? Random.Range(80000, 120001) : Random.Range(50000, 80001);
            list.Add(new ItemInstance("red_potion_l", tier == 0 ? 10 : 6));
            list.Add(new ItemInstance("mat_black_ore", tier == 0 ? 6 : tier == 1 ? 4 : 2));
            var table = new (string id, int count, int weight)[]
            {
                ("skill_book", 1, 30), ("reinforce_item", 1, 15), ("enchant_item", 1, 15), ("blessing_scroll", 1, 18), ("precious_gem", 1, 12), ("green_potion_m", 2, 5), ("purple_potion_m", 2, 5), ("focus_rune", 1, 10), ("ancient_rune", 1, 2),
            };
            int rolls = tier == 0 ? 3 : tier == 1 ? 2 : 1;
            for (int r = 0; r < rolls; r++)
            {
                int total = 0; foreach (var t in table) total += t.weight;
                int pick = Random.Range(0, total);
                foreach (var t in table) { if (pick < t.weight) { list.Add(new ItemInstance(t.id, t.count)); break; } pick -= t.weight; }
            }
            // vzácná odměna: Soudcův meč pro povolání hráče
            float wch = tier == 0 ? 0.2f : tier == 1 ? 0.08f : 0.03f;
            if (Random.value < wch) list.Add(new ItemInstance(DB.ForJob("justice_sword", job), 1, tier == 0 ? 5 : 3));
            if (tier == 0 && Random.value < 0.06f) list.Add(new ItemInstance("master_book"));
            return list;
        }

        /// <summary>EXP z truhly: kus levelu podle stupně; do Lv 48 plně, pak už jen malý bonus.</summary>
        public static long ChestExp(int level, int tier)
        {
            float f = tier == 0 ? 0.3f : tier == 1 ? 0.2f : 0.12f;
            if (level > 48) f *= 0.25f;
            return (long)(DB.ExpToNext(Mathf.Min(level, 48)) * f);
        }

        // ================================================================== stavba
        static readonly Color timber = new Color(0.36f, 0.24f, 0.13f);
        static readonly Color timberDark = new Color(0.24f, 0.16f, 0.09f);
        static readonly Color iron = new Color(0.2f, 0.2f, 0.22f);
        static readonly Color ore = new Color(0.55f, 0.3f, 0.95f);

        public static System.Collections.IEnumerator Build(Transform parent, World w)
        {
            var root = new GameObject("Mine").transform;
            root.SetParent(parent, false);
            var statics = new GameObject("MineStatic").transform;
            statics.SetParent(root, false);
            var rng = new System.Random(5150);
            yield return null;
            for (int i = 0; i < Areas.Length; i++)
            {
                var a = Areas[i];
                bool corridor = (a.z - a.x) < 9f || (a.w - a.y) < 9f;
                if (corridor) Supports(root, statics, a);
                else Room(root, statics, a, rng, i == Areas.Length - 1);
            }
            // koleje v kolejové štole a vozík
            yield return null;
            for (int s = -1; s <= 1; s += 2)
                Res.Prim(PrimitiveType.Cube, statics, W(37.5f, -66f + s * 0.7f) + Vector3.up * 0.06f, new Vector3(45f, 0.08f, 0.1f), iron);
            yield return null;
            for (float x = 16f; x < 60f; x += 1.6f)
                Res.Prim(PrimitiveType.Cube, statics, W(x, -66f) + Vector3.up * 0.03f, new Vector3(0.3f, 0.06f, 1.9f), timberDark);
            yield return null;
            Cart(statics, W(24f, -66f), 90f);
            yield return null;
            Cart(statics, W(64f, -50f), 20f);
            // tavírna: pec s rozžhavenou rudou
            yield return null;
            Furnace(root, statics, W(88f, 26f));
            // Hrudarův trůn z rudy
            yield return null;
            var th = W(-17f, 37f);
            yield return null;
            Res.Prim(PrimitiveType.Cube, statics, th + new Vector3(0, 0.4f, 0), new Vector3(5f, 0.8f, 3f), timberDark, true);
            yield return null;
            Res.Prim(PrimitiveType.Cube, statics, th + new Vector3(0, 2.2f, 1f), new Vector3(2.4f, 3.6f, 0.6f), new Color(0.18f, 0.16f, 0.2f), true);
            yield return null;
            Crystal(statics, th + new Vector3(-1.4f, 3.6f, 1f), 0.6f, rng);
            yield return null;
            Crystal(statics, th + new Vector3(1.4f, 3.6f, 1f), 0.6f, rng);
            yield return null;
            var gate = DungeonGate.Arrive(MapIndex);   // v0.19.0: ven ke štole v Puertonu
            Portal.Create(root, W(ExitLocal), gate, Loc.T("Východ z dolů"));
            Portal.Create(root, W(BossExitLocal), gate, Loc.T("Východ z dolů"));
            yield return MeshMerge.Steps(statics);
            StaticBatchingUtility.Combine(statics.gameObject);
        }

        /// <summary>Výdřeva v chodbě: dva sloupy a trám každých ~7 m, napříč chodbou.</summary>
        static void Supports(Transform root, Transform s, Vector4 a)
        {
            bool alongX = (a.z - a.x) > (a.w - a.y);
            float len = alongX ? a.z - a.x : a.w - a.y;
            float half = (alongX ? a.w - a.y : a.z - a.x) / 2f - 0.35f;
            int cnt = Mathf.Max(1, Mathf.FloorToInt(len / 7f));
            for (int k = 0; k < cnt; k++)
            {
                float t = (k + 0.5f) / cnt;
                float cx = alongX ? Mathf.Lerp(a.x, a.z, t) : (a.x + a.z) / 2f;
                float cz = alongX ? (a.y + a.w) / 2f : Mathf.Lerp(a.y, a.w, t);
                Vector3 side = alongX ? Vector3.forward : Vector3.right;
                var c = W(cx, cz);
                for (int sd = -1; sd <= 1; sd += 2)
                    Res.Prim(PrimitiveType.Cube, s, c + side * (half * sd) + Vector3.up * 1.6f, new Vector3(0.32f, 3.2f, 0.32f), timber, true);
                Res.Prim(PrimitiveType.Cube, s, c + Vector3.up * 3.3f, alongX ? new Vector3(0.36f, 0.3f, half * 2f + 0.5f) : new Vector3(half * 2f + 0.5f, 0.3f, 0.36f), timberDark);
                if (k % 2 == 0) Lantern(root, s, c + Vector3.up * 2.95f, false);   // lucerna visí z trámu
            }
        }

        /// <summary>Síň: sloupy z trámů v rozích, krystaly rudy u stěn, lucerny se světlem, suť.</summary>
        static void Room(Transform root, Transform s, Vector4 a, System.Random rng, bool boss)
        {
            for (int k = 0; k < 4; k++)
            {
                float px = k % 2 == 0 ? a.x + 2.2f : a.z - 2.2f, pz = k < 2 ? a.y + 2.2f : a.w - 2.2f;
                var p = W(px, pz);
                Res.Prim(PrimitiveType.Cube, s, p + Vector3.up * 2.2f, new Vector3(0.45f, 4.4f, 0.45f), timber, true);
                Res.Prim(PrimitiveType.Cube, s, p + Vector3.up * 4.3f, new Vector3(1.4f, 0.3f, 0.45f), timberDark);
                Lantern(root, s, p + Vector3.up * 2.6f + (W((a.x + a.z) / 2f, (a.y + a.w) / 2f) - p).normalized * 0.35f, boss);
            }
            // krystaly rudy podél stěn (jen na skutečné stěně)
            int n = boss ? 10 : 6;
            for (int k = 0; k < n; k++)
            {
                int side = rng.Next(4);
                float u = (float)rng.NextDouble();
                float lx = side < 2 ? Mathf.Lerp(a.x + 3f, a.z - 3f, u) : side == 2 ? a.x + 0.6f : a.z - 0.6f;
                float lz = side >= 2 ? Mathf.Lerp(a.y + 3f, a.w - 3f, u) : side == 0 ? a.y + 0.6f : a.w - 0.6f;
                if (Dungeon.OutsideDistance(Areas, lx + (side == 2 ? -2f : side == 3 ? 2f : 0f), lz + (side == 0 ? -2f : side == 1 ? 2f : 0f)) < 0.5f) continue;   // průchod do štoly
                var p = W(lx, lz);
                Crystal(s, new Vector3(p.x, WorldMap.HeightAt(p.x, p.z) + 0.1f, p.z), 0.5f + (float)rng.NextDouble() * 0.5f, rng);
            }
            // suť a hromádky rudy
            for (int k = 0; k < 5; k++)
            {
                float px = Mathf.Lerp(a.x + 3, a.z - 3, (float)rng.NextDouble()), pz = Mathf.Lerp(a.y + 3, a.w - 3, (float)rng.NextDouble());
                float sz = 0.3f + (float)rng.NextDouble() * 0.5f;
                var r = Res.Prim(PrimitiveType.Cube, s, W(px, pz) + new Vector3(0, sz * 0.35f, 0), new Vector3(sz, sz * 0.7f, sz * 0.9f), k % 2 == 0 ? new Color(0.26f, 0.23f, 0.22f) : new Color(0.18f, 0.16f, 0.18f));
                r.transform.rotation = Quaternion.Euler(0, (float)rng.NextDouble() * 90f, 0);
            }
        }

        /// <summary>Shluk fialových krystalů Černé rudy (svítí, bez světla – světlo dávají lucerny).</summary>
        static void Crystal(Transform s, Vector3 p, float size, System.Random rng)
        {
            var mat = Res.Emissive(ore, 1.3f);
            for (int i = 0; i < 4; i++)
            {
                float h = size * (0.6f + (float)rng.NextDouble() * 0.8f);
                var c = Res.Prim(PrimitiveType.Cube, s, p + new Vector3(((float)rng.NextDouble() - 0.5f) * size * 0.8f, h * 0.4f, ((float)rng.NextDouble() - 0.5f) * size * 0.8f), new Vector3(size * 0.22f, h, size * 0.22f), mat);
                c.transform.rotation = Quaternion.Euler(((float)rng.NextDouble() - 0.5f) * 40f, (float)rng.NextDouble() * 90f, ((float)rng.NextDouble() - 0.5f) * 40f);
            }
            Res.Prim(PrimitiveType.Cube, s, p + Vector3.up * 0.08f, new Vector3(size * 0.9f, size * 0.25f, size * 0.8f), new Color(0.16f, 0.14f, 0.17f)).transform.rotation = Quaternion.Euler(0, (float)rng.NextDouble() * 90f, 0);
        }

        /// <summary>Lucerna na trámu: železný rámeček, teplé světlo.</summary>
        static void Lantern(Transform root, Transform s, Vector3 p, bool boss)
        {
            Res.Prim(PrimitiveType.Cube, s, p, new Vector3(0.26f, 0.34f, 0.26f), iron);
            Color fire = boss ? new Color(0.75f, 0.45f, 1f) : new Color(1f, 0.62f, 0.28f);
            Res.Prim(PrimitiveType.Cube, root, p, new Vector3(0.2f, 0.26f, 0.29f), Res.Emissive(fire, 3f));
            Res.Prim(PrimitiveType.Cube, root, p, new Vector3(0.29f, 0.26f, 0.2f), Res.Emissive(fire, 3f));
            var lg = new GameObject("lanternLight");
            lg.transform.SetParent(root, false);
            lg.transform.position = p;
            var l = lg.AddComponent<Light>();
            l.type = LightType.Point; l.color = fire; l.range = boss ? 16f : 13f; l.intensity = boss ? 3.2f : 2.8f; l.shadows = LightShadows.None;
        }

        static void Cart(Transform s, Vector3 p, float yaw)
        {
            var rot = Quaternion.Euler(0, yaw, 0);
            Transform P(Vector3 l, Vector3 sc, Color c) { var g = Res.Prim(PrimitiveType.Cube, s, p + rot * l, sc, c).transform; g.rotation = rot; return g; }
            P(new Vector3(0, 0.62f, 0), new Vector3(0.9f, 0.6f, 1.4f), timber);
            P(new Vector3(0, 0.95f, 0), new Vector3(0.95f, 0.08f, 1.45f), iron);
            P(new Vector3(0, 0.98f, 0), new Vector3(0.7f, 0.12f, 1.1f), new Color(0.15f, 0.13f, 0.16f));   // ruda
            for (int x = -1; x <= 1; x += 2) for (int z = -1; z <= 1; z += 2)
            {
                var wh = Res.Prim(PrimitiveType.Cylinder, s, p + rot * new Vector3(x * 0.5f, 0.22f, z * 0.45f), new Vector3(0.4f, 0.04f, 0.4f), iron).transform;
                wh.rotation = rot * Quaternion.Euler(0, 0, 90f);
            }
        }

        static void Furnace(Transform root, Transform s, Vector3 p)
        {
            Res.Prim(PrimitiveType.Cube, s, p + Vector3.up * 1.4f, new Vector3(3.4f, 2.8f, 2.6f), new Color(0.3f, 0.25f, 0.24f), true);
            Res.Prim(PrimitiveType.Cylinder, s, p + new Vector3(0, 3.6f, 0.3f), new Vector3(1f, 1.2f, 1f), new Color(0.22f, 0.19f, 0.19f));
            var glow = new Color(1f, 0.45f, 0.15f);
            Res.Prim(PrimitiveType.Cube, root, p + new Vector3(0, 0.9f, -1.31f), new Vector3(1.4f, 0.9f, 0.05f), Res.Emissive(glow, 4f));
            Atmosphere.AddFire(p + new Vector3(0, 1.1f, -1.5f), glow, MapIndex, 5f, true);   // v0.21.0 (G1): jiskry z pece
            var lg = new GameObject("furnaceLight");
            lg.transform.SetParent(root, false);
            lg.transform.position = p + new Vector3(0, 1.2f, -2f);
            var l = lg.AddComponent<Light>();
            l.type = LightType.Point; l.color = glow; l.range = 14f; l.intensity = 3.4f; l.shadows = LightShadows.None;
        }
    }
}
