using System.Collections.Generic;
using UnityEngine;

namespace M2
{
    /// <summary>
    /// v0.29.0 (L2): Strom duší – dungeon uprostřed Lesa šepotů (Lv 70+, pro 1–4 hráče). Cesta vede z kořenů vzhůru: dutinou kmene,
    /// po větvích mezi plošinami v koruně až na vrchol, kde čeká Eldrun, strážce lesa. Kolem větví je propast (spadnout se nedá).
    /// Plochy jsou obdélníky (<see cref="Areas"/>) s výškou (<see cref="Levels"/>): síně jsou rovné, větve mezi nimi stoupají.
    /// </summary>
    public static class SoulTree
    {
        public const int MapIndex = 8;
        public const int MinLevel = 70;
        public const string BossId = "boss_forest";
        public const float ArenaRadius = 27f;
        public static Vector3 Origin => new Vector3(MapIndex * WorldMap.MapSpacing, 0, 0);

        public static readonly Vector3 EntranceLocal = new Vector3(0, 0, -110f), ExitLocal = new Vector3(-11f, 0, -113f);
        public static readonly Vector3 BossLocal = new Vector3(-80f, 0, 114f), ChestLocal = new Vector3(-80f, 0, 134f), BossExitLocal = new Vector3(-58f, 0, 134f);
        static readonly Vector2 TrunkC = new Vector2(0, -4f);

        /// <summary>Plochy (lokálně): xMin, zMin, xMax, zMax.</summary>
        public static readonly Vector4[] Areas =
        {
            new Vector4(-16, -121, 16, -92),   // 0 Kořenová síň
            new Vector4(-4, -93, 4, -60),      // 1 kořen vzhůru
            new Vector4(-20, -61, 20, -27),    // 2 Dutina kmene
            new Vector4(19, -48, 62, -40),     // 3 východní větev
            new Vector4(61, -62, 95, -28),     // 4 Houbová plošina
            new Vector4(74, -29, 82, 20),      // 5 větev vzhůru
            new Vector4(60, 19, 98, 52),       // 6 Hnízdo bludiček
            new Vector4(18, 31, 61, 39),       // 7 větev k srdci
            new Vector4(-22, 18, 19, 54),      // 8 Srdce koruny
            new Vector4(-64, 32, -21, 40),     // 9 západní větev
            new Vector4(-98, 18, -63, 54),     // 10 Síň ozvěn
            new Vector4(-84, 53, -76, 84),     // 11 poslední větev
            new Vector4(-110, 83, -50, 141),   // 12 Vrchol koruny (boss)
        };
        /// <summary>Výška plochy: x = začátek, y = konec; z = osa stoupání (0 rovná, 1 po X, 2 po Z).</summary>
        static readonly Vector3[] Levels =
        {
            new Vector3(0, 0, 0), new Vector3(0, 6, 2), new Vector3(6, 6, 0), new Vector3(6, 12, 1), new Vector3(12, 12, 0), new Vector3(12, 20, 2), new Vector3(20, 20, 0),
            new Vector3(27, 20, 1), new Vector3(27, 27, 0), new Vector3(33, 27, 1), new Vector3(33, 33, 0), new Vector3(33, 40, 2), new Vector3(40, 40, 0),
        };
        static readonly string[] AreaNames =
        {
            "Kořenová síň", "Kořenová stezka", "Dutina kmene", "Východní větev", "Houbová plošina", "Strmá větev", "Hnízdo bludiček", "Větev k srdci", "Srdce koruny", "Západní větev", "Síň ozvěn", "Poslední větev", "Vrchol koruny",
        };

        public static readonly (Vector3 c, string[] ids)[] Groups =
        {
            (new Vector3(0, 0, -98), new[] { "soul_keeper", "soul_keeper" }),
            (new Vector3(-10, 0, -50), new[] { "soul_keeper", "soul_keeper", "soul_archer" }),
            (new Vector3(10, 0, -36), new[] { "soul_treant" }),
            (new Vector3(12, 0, -53), new[] { "soul_archer", "soul_archer" }),
            (new Vector3(42, 0, -44), new[] { "soul_keeper", "soul_keeper" }),
            (new Vector3(70, 0, -54), new[] { "soul_keeper", "soul_keeper", "soul_keeper" }),
            (new Vector3(87, 0, -38), new[] { "soul_treant", "soul_archer" }),
            (new Vector3(78, 0, -4), new[] { "soul_archer", "soul_keeper" }),
            (new Vector3(70, 0, 28), new[] { "soul_archer", "soul_archer", "soul_archer" }),
            (new Vector3(88, 0, 43), new[] { "soul_treant", "soul_keeper" }),
            (new Vector3(40, 0, 35), new[] { "soul_keeper", "soul_keeper" }),
            (new Vector3(8, 0, 26), new[] { "soul_treant", "soul_archer" }),
            (new Vector3(-10, 0, 46), new[] { "soul_keeper", "soul_keeper", "soul_archer" }),
            (new Vector3(-42, 0, 36), new[] { "soul_archer", "soul_keeper" }),
            (new Vector3(-88, 0, 28), new[] { "soul_treant", "soul_treant" }),
            (new Vector3(-72, 0, 46), new[] { "soul_keeper", "soul_keeper", "soul_archer" }),
            (new Vector3(-80, 0, 68), new[] { "soul_treant" }),
            (BossLocal, new[] { BossId }),
        };

        // ------------------------------------------------------------------ plochy a výšky
        /// <summary>Výška podlahy nejbližší plochy a vzdálenost od jejího kraje (záporná = uvnitř).</summary>
        public static float Floor(float lx, float lz, out float outside)
        {
            int bi = 0; float best = float.MaxValue;
            for (int i = 0; i < Areas.Length; i++)
            {
                var a = Areas[i];
                float dx = Mathf.Max(a.x - lx, lx - a.z), dz = Mathf.Max(a.y - lz, lz - a.w);
                float d = dx > 0 || dz > 0 ? Mathf.Sqrt(Mathf.Max(dx, 0) * Mathf.Max(dx, 0) + Mathf.Max(dz, 0) * Mathf.Max(dz, 0)) : Mathf.Max(dx, dz);
                // v překryvu má přednost rovná síň (větev v tom místě už má stejnou výšku)
                if (d < best - 0.001f && !(best <= 0f && Levels[i].z > 0f)) { best = d; bi = i; }
            }
            outside = best;
            var v = Levels[bi]; var ar = Areas[bi];
            if (v.z == 0f) return v.x;
            float t = v.z == 1f ? Mathf.InverseLerp(ar.x + 1.5f, ar.z - 1.5f, lx) : Mathf.InverseLerp(ar.y + 1.5f, ar.w - 1.5f, lz);
            return Mathf.Lerp(v.x, v.y, t);
        }

        public static bool Void(Vector3 v) { Floor(v.x, v.z, out float od); return od > Rim; }
        public const float Rim = 3.1f;   // za krajem plochy se kmen větve zaoblí dolů, dál už je jen vzduch

        public static float Height(float x, float z)
        {
            float f = Floor(x, z, out float od);
            if (od <= 0f) return f + (Mathf.PerlinNoise(x * 0.35f + 4f, z * 0.35f + 9f) - 0.5f) * 0.16f * Mathf.Clamp01(-od);
            return od < Rim ? f - 0.42f * od * od : Mathf.Max(f - 40f, f - 4f - (od - Rim) * 9f);
        }

        public static bool Walkable(Vector3 world, float r)
        {
            var l = world - Origin;
            return Dungeon.OutsideDistance(Areas, l.x, l.z) <= -r;
        }

        public static bool In(Vector3 world) => WorldMap.At(world)?.index == MapIndex;
        public static int AreaAt(Vector3 world)
        {
            var l = world - Origin;
            for (int i = Areas.Length - 1; i >= 0; i--) { var a = Areas[i]; if (l.x >= a.x && l.x <= a.z && l.z >= a.y && l.z <= a.w) return i; }
            return -1;
        }
        public static string AreaName(Vector3 world) { int i = AreaAt(world); return Loc.T(i >= 0 ? AreaNames[i] : "Strom duší"); }
        public static Vector3 W(float x, float z) => Origin + new Vector3(x, 0, z);

        public static Color GroundColor(float lx, float lz, float noise)
        {
            float od = Dungeon.OutsideDistance(Areas, lx, lz);
            Color bark = Color.Lerp(new Color(0.27f, 0.2f, 0.14f), new Color(0.38f, 0.29f, 0.2f), noise);
            // vlákna dřeva a letokruhy v síních
            float grain = Mathf.PerlinNoise(lx * 1.7f, lz * 0.22f);
            bark *= 0.82f + grain * 0.36f;
            Color moss = Color.Lerp(new Color(0.18f, 0.36f, 0.22f), new Color(0.27f, 0.48f, 0.28f), noise);
            Color c = Color.Lerp(bark, moss, Mathf.InverseLerp(0.5f, 0.72f, Mathf.PerlinNoise(lx * 0.11f + 30f, lz * 0.11f + 8f)) * 0.85f);
            c = Color.Lerp(c, moss * 0.9f, Mathf.InverseLerp(-2.2f, -0.2f, od) * 0.7f);
            float bd = new Vector2(lx - BossLocal.x, lz - BossLocal.z).magnitude;
            if (bd < 30f)
            {
                float ring = Mathf.Abs(Mathf.Repeat(bd, 5f) - 2.5f);   // letokruhy arény, dva svítí
                c = Color.Lerp(c, new Color(0.2f, 0.15f, 0.11f), Mathf.InverseLerp(2.1f, 2.5f, ring) * 0.6f);
                c = Color.Lerp(c, new Color(0.3f, 0.85f, 0.7f), (1f - Mathf.InverseLerp(0.15f, 0.55f, Mathf.Abs(bd - 21f))) * 0.7f + (1f - Mathf.InverseLerp(0.1f, 0.4f, Mathf.Abs(bd - 9f))) * 0.6f);
            }
            if (od > Rim) c = new Color(0.05f, 0.13f, 0.12f);
            else if (od > 0f) c = Color.Lerp(c, new Color(0.18f, 0.13f, 0.09f), od / Rim);
            c.a = 1f;
            return c;
        }

        // ------------------------------------------------------------------ vstup
        public static bool CanEnter(LocalPlayer p, out string why)
        {
            why = null;
            if (p.ch.data.level >= MinLevel) return true;
            why = Loc.T("Kořeny se před tebou sevřely. Do Stromu duší se dá vstoupit až od levelu 70.");
            return false;
        }

        public static void Enter(LocalPlayer p)
        {
            p.TeleportTo(WorldMap.GroundAt(W(EntranceLocal.x + Random.Range(-2f, 2f), EntranceLocal.z + Random.Range(-1f, 1f))), 0f);
            FX.Ring(p.transform.position, 4f, Forest.Spirit);
            Sfx.Play(SfxId.Teleport);
            p.ch.Msg(Loc.T("Vstoupil jsi do Stromu duší. Cesta vede po větvích až na vrchol koruny."), new Color(0.6f, 1f, 0.88f));
            Net.I?.SendPlayerState(p, true);
        }

        static Vector3 lastOk; static bool hasOk;
        /// <summary>Pojistka: kdo se (skokem dovednosti, odhozením) dostane mimo větev, vrátí se na poslední pevné místo.</summary>
        public static bool Rescue(Vector3 pos, out Vector3 safe)
        {
            safe = lastOk;
            if (!In(pos)) { hasOk = false; return false; }
            if (Walkable(pos, 0.3f)) { lastOk = pos; hasOk = true; return false; }
            if (Walkable(pos, 0f) && pos.y > WorldMap.HeightAt(pos.x, pos.z) - 0.5f) return false;
            if (!hasOk) safe = WorldMap.GroundAt(W(EntranceLocal.x, EntranceLocal.z));
            return true;
        }

        // ------------------------------------------------------------------ boss Eldrun
        static int bossPhase;
        static float slamT, ringT, rainT, summonT;
        public static int TestPhase => bossPhase;

        public static void OnBossSpawned() { bossPhase = 0; DungeonChest.Clear(DungeonChest.Kind.Tree); }

        public static void ResetState() { bossPhase = 0; }

        static int Players() { int n = 0; foreach (var a in World.I.avatars) if (a != null && In(a.Pos)) n++; return n; }
        /// <summary>Odolnost podle počtu hráčů (stejně jako Kharzul).</summary>
        public static float BossDamageTakenMul() => 1f / (1f + 0.45f * Mathf.Max(0, Players() - 1));

        static void Say(string t) => Temple.Shout(MapIndex, t);

        /// <summary>
        /// Chování bosse (jen autorita): 1. fáze kořeny pod cílem; 2. (66 %) trnité kruhy a Strážci větví;
        /// 3. (33 %) déšť svítících plodů po celé aréně a zuřivost.
        /// </summary>
        public static void BossThink(Monster m, float dt)
        {
            if (m.state == MobState.Return || m.state == MobState.Idle)
            {
                if (bossPhase != 0)
                {
                    bossPhase = 0; m.speedMul = m.cdMul = 1f;
                    Temple.ClearHazards(true);
                    Net.I?.HostSendHazard(new HazardMsg { k = -2 });
                }
                return;
            }
            float hp = m.HP01;
            int phase = hp > 0.66f ? 1 : hp > 0.33f ? 2 : 3;
            if (phase != bossPhase)
            {
                if (bossPhase == 0) Say(Loc.T("Eldrun: „Kdo ruší sen stromu?“"));
                bossPhase = phase;
                if (phase == 2) { Say(Loc.T("Eldrun: „Větve, braňte své srdce!“")); Summon(m, 3); summonT = 18f; }
                if (phase == 3) { Say(Loc.T("Eldrun: „Les si vás vezme zpátky!“")); m.speedMul = 1.3f; m.cdMul = 0.75f; rainT = 1f; }
                slamT = 2.5f; ringT = 4f;
            }
            slamT -= dt; ringT -= dt; summonT -= dt; rainT -= dt;
            Vector3 c = m.transform.position;
            if (slamT <= 0f && m.target != null)
            {
                // kořeny vyrazí pod cílem a kousek před ním (kdo jen couvá, neuteče)
                slamT = phase == 1 ? 6f : phase == 2 ? 7f : 5f;
                Vector3 tp = m.target.Pos, d = tp - c; d.y = 0; d = d.sqrMagnitude > 0.1f ? d.normalized : Vector3.forward;
                Temple.SpawnHazard(Temple.HazardKind.Slam, tp, 0f, 4.2f, 1.4f, 0.2f, 0.34f);
                Vector3 side = Dungeon.ClampInside(tp + d * 7f, tp);
                if ((side - tp).sqrMagnitude > 1f) Temple.SpawnHazard(Temple.HazardKind.Slam, side, 0f, 4.2f, 1.7f, 0.2f, 0.34f);
                m.netAnim = 2;
            }
            if (phase >= 2 && ringT <= 0f)
            {
                ringT = 7f;
                float r0 = Random.value < 0.5f ? 3f : 7.5f;
                Temple.SpawnHazard(Temple.HazardKind.Fire, c, r0, r0 + 4.5f, 1.4f, 3f, 0.08f);
            }
            if (phase == 2 && summonT <= 0f) { summonT = 18f; Summon(m, 2); }
            if (phase == 3 && rainT <= 0f)
            {
                rainT = 3.4f;
                foreach (var a in World.I.avatars)
                    if (a != null && !a.IsDead && In(a.Pos)) Temple.SpawnHazard(Temple.HazardKind.Soul, a.Pos, 0f, 3f, 1.5f, 0.2f, 0.26f);
                for (int i = 0; i < 4; i++)
                {
                    var q = Random.insideUnitCircle * (ArenaRadius - 4f);
                    Temple.SpawnHazard(Temple.HazardKind.Soul, W(BossLocal.x + q.x, BossLocal.z + q.y), 0f, 3f, 1.3f + i * 0.2f, 0.2f, 0.26f);
                }
            }
        }

        static void Summon(Monster m, int count)
        {
            var g = new MonsterGroup { center = m.transform.position, mobIds = new[] { m.def.summonId }, temporary = true };
            int alive = 0;
            foreach (var mm in World.I.monsters.Values) if (mm != null && !mm.dead && mm.group != null && mm.group.temporary && In(mm.transform.position)) alive++;
            for (int i = 0; i < count && alive < 6; i++, alive++)
            {
                float a = Random.Range(0, Mathf.PI * 2);
                Vector3 p = Dungeon.ClampInside(m.transform.position + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * Random.Range(4f, 7f), m.transform.position);
                var s = World.I.SpawnMonster(m.def.summonId, WorldMap.GroundAt(p), g);
                if (s != null && m.target != null) s.SetTarget(m.target, false);
            }
            FX.Ring(m.transform.position, 6f, Forest.Spirit);
        }

        // ------------------------------------------------------------------ truhla
        public static int killSerial, lootedSerial = -1;
        static bool eligible;

        public static void OnBossDied()
        {
            killSerial++;
            bossPhase = 0;
            Temple.ClearHazards(true);
            var w = World.I;
            eligible = w != null && w.local != null && AreaAt(w.local.Pos) == Areas.Length - 1;
            DungeonChest.Spawn(W(ChestLocal.x, ChestLocal.z), killSerial, DungeonChest.Kind.Tree);
            if (w != null && w.local != null && In(w.local.Pos))
                w.local.ch.Msg(Loc.T("Eldrun usnul. Na vrcholu koruny se objevila truhla s odměnou."), new Color(0.6f, 1f, 0.88f));
        }

        public static bool CanLoot(int serial) => eligible && lootedSerial != serial;

        /// <summary>Odměna z truhly: vždy kus řady Šepot (+3 až +6), často šperk z jantaru, vylepšovací předměty.</summary>
        public static List<ItemInstance> RollLoot(int job, out int yang)
        {
            var list = new List<ItemInstance>();
            yang = Random.Range(260000, 420001);
            list.Add(new ItemInstance("red_potion_l", 12));
            string weapon = DB.ForJob("whisper_sword", job);
            string[] gear = { weapon, "whisper_plate", "whisper_helmet", "whisper_shield", "whisper_shoes", weapon };
            list.Add(new ItemInstance(gear[Random.Range(0, gear.Length)], 1, Random.Range(3, 7)));
            if (Random.value < 0.35f) { string[] am = { "amber_bracelet", "amber_necklace", "amber_earrings" }; list.Add(new ItemInstance(am[Random.Range(0, 3)], 1, Random.Range(1, 4))); }
            if (Random.value < 0.2f) list.Add(new ItemInstance("master_book"));
            if (Random.value < 0.3f) { var gem = DB.GemKinds[Random.Range(0, DB.GemKinds.Length)]; list.Add(new ItemInstance(DB.GemId(gem.key, 2))); }
            var table = new (string id, int count, int weight)[]
            {
                ("precious_gem", 2, 26), ("reinforce_item", 2, 20), ("enchant_item", 2, 20), ("blessing_scroll", 3, 18), ("focus_rune", 1, 14), ("ancient_rune", 1, 5),
            };
            int total = 0; foreach (var t in table) total += t.weight;
            int pick = Random.Range(0, total);
            foreach (var t in table) { if (pick < t.weight) { list.Add(new ItemInstance(t.id, t.count)); break; } pick -= t.weight; }
            return list;
        }

        // ------------------------------------------------------------------ stavba
        public static System.Collections.IEnumerator Build(Transform parent, World w, WorldMap map)
        {
            var root = new GameObject("SoulTree").transform; root.SetParent(parent, false);
            yield return null;
            var s = new GameObject("SoulTreeStatic").transform; s.SetParent(root, false);
            var rng = new System.Random(8080);
            float R() => (float)rng.NextDouble();
            Vector3 At(float x, float z, float up = 0f) => new Vector3(Origin.x + x, Floor(x, z, out _) + up, z);

            yield return null;
            Underside(s, map);
            // obří kmen uprostřed: větve z něj vyrůstají, nahoře mizí v koruně
            yield return null;
            Props.Place("soul_trunk", s, Origin + new Vector3(TrunkC.x, -34f, TrunkC.y), 0f, 1f, Forest.SoulLeaf);

            // silné větve z kmene nesou všechny síně
            yield return null;
            var bark = new Color(0.25f, 0.19f, 0.14f);
            yield return null;
            foreach (int i in new[] { 0, 2, 4, 6, 8, 10, 12 })
            {
                var a = Areas[i]; float cx = (a.x + a.z) / 2f, cz = (a.y + a.w) / 2f, fl = Levels[i].x;
                float rad = Mathf.Min(Mathf.Min(a.z - a.x, a.w - a.y) * 0.22f, 7f);
                Bough(s, new Vector3(TrunkC.x, fl - 26f, TrunkC.y), new Vector3(cx, fl - rad - 2.5f, cz), 6.5f, rad, bark);
            }
            // listí: pod úrovní cest všude kolem, vysoko nad korunou řidší střecha (dál od cest, ať nepřekáží kameře)
            yield return null;
            for (int i = 0, n = 0; i < 6000 && n < 420; i++)
            {
                if ((i & 63) == 63) yield return null;
                float x = -140f + R() * 280f, z = -140f + R() * 290f;
                float f = Floor(x, z, out float od);
                if (od < 5f || od > 46f || new Vector2(x - TrunkC.x, z - TrunkC.y).magnitude < 17f) continue;
                n++;
                float up = od > 22f && R() < 0.45f ? 6f + R() * 24f : -6.5f - R() * 9f;
                float sc = 0.8f + R() * 0.8f + (od > 22f ? 0.5f : 0f);
                Props.Place("soul_leaves", s, new Vector3(Origin.x + x, f + up, z), R() * 360f, sc, Color.Lerp(Forest.SoulLeaf, new Color(0.16f, 0.34f, 0.36f), R()) * (0.75f + R() * 0.4f));
            }
            // svítící plody visí po stranách větví
            yield return null;
            for (int i = 0, n = 0; i < 1500 && n < 90; i++)
            {
                float x = -125f + R() * 240f, z = -130f + R() * 285f;
                float f = Floor(x, z, out float od);
                if (od < 2f || od > 9f) continue;
                n++;
                Props.Place("soul_fruit", s, new Vector3(Origin.x + x, f + 1f + R() * 5f, z), R() * 360f, 0.8f + R() * 0.7f, Color.white);
            }
            // výzdoba síní: houby, lucerny, kapradí a spící stromy na krajích
            yield return null;
            for (int i = 0; i < Areas.Length; i++)
            {
                var a = Areas[i];
                bool room = Levels[i].z == 0f;
                float w0 = a.z - a.x, h0 = a.w - a.y;
                if (!room)
                {
                    bool alongX = Levels[i].z == 1f; float len = alongX ? w0 : h0;
                    for (float t = 6f; t < len - 3f; t += 11f)
                    {
                        float sd = Mathf.RoundToInt(t / 11f) % 2 == 0 ? 0.5f : -0.5f;
                        float x = alongX ? a.x + t : (a.x + a.z) / 2f + sd * (w0 - 1.2f), z = alongX ? (a.y + a.w) / 2f + sd * (h0 - 1.2f) : a.y + t;
                        Lamp(root, s, At(x, z), sd > 0 ? 180f : 0f, R() < 0.7f);
                    }
                    continue;
                }
                int count = i == 12 ? 26 : 13;
                for (int k = 0; k < count; k++)
                {
                    // podél krajů, ne v průchodech
                    float t = (k + R() * 0.6f) / count * 4f; int side = Mathf.FloorToInt(t); t -= side;
                    float ins = 1.4f + R() * 1.2f;
                    float x = side == 0 ? a.x + ins : side == 1 ? a.z - ins : Mathf.Lerp(a.x + 2f, a.z - 2f, t), z = side == 2 ? a.y + ins : side == 3 ? a.w - ins : Mathf.Lerp(a.y + 2f, a.w - 2f, t);
                    bool door = false;
                    for (int j = 0; j < Areas.Length; j++) if (j != i) { var b = Areas[j]; if (x > b.x - 3f && x < b.z + 3f && z > b.y - 3f && z < b.w + 3f) door = true; }
                    if (door || new Vector2(x - ExitLocal.x, z - ExitLocal.z).magnitude < 5f || new Vector2(x - ChestLocal.x, z - ChestLocal.z).magnitude < 5f || new Vector2(x - BossExitLocal.x, z - BossExitLocal.z).magnitude < 5f) continue;
                    var p = At(x, z);
                    float q = R();
                    if (i == 4 && q < 0.35f) { Props.Place("shroom_c", s, p, R() * 360f, 0.55f + R() * 0.3f, Color.white, 0.5f, 3f); Light(root, p + Vector3.up * 2.4f, new Color(1f, 0.75f, 0.45f), 13f, 2f); }
                    else if (q < 0.4f) { Props.Place("shroom_b", s, p, R() * 360f, 0.6f + R() * 0.5f, Color.white, 0.25f, 1.5f); if (R() < 0.5f) Light(root, p + Vector3.up * 1.6f, new Color(0.6f, 1f, 0.88f), 10f, 1.8f); }
                    else if (q < 0.65f) Props.Place("shroom_a", s, p, R() * 360f, 0.9f + R() * 0.6f, Color.white);
                    else if (q < 0.85f) Props.Place("forest_fern", s, p, R() * 360f, 0.8f + R() * 0.7f, Forest.SoulLeaf * 1.2f);
                    else Lamp(root, s, p, R() * 360f, true);
                }
                Light(root, At((a.x + a.z) / 2f, (a.y + a.w) / 2f, 7f), new Color(0.5f, 0.95f, 0.82f), Mathf.Max(w0, h0) * 0.75f, i == 12 ? 3.4f : 2.6f);
            }
            // vrchol: věnec vysokých větví kolem arény
            yield return null;
            for (int k = 0; k < 10; k++)
            {
                float a = k * 36f * Mathf.Deg2Rad + 0.3f;
                float x = BossLocal.x + Mathf.Cos(a) * 34f, z = 112f + Mathf.Sin(a) * 33f;
                if (z < 86f && Mathf.Abs(x + 80f) < 9f) continue;
                Props.Place("forest_giant_b", s, new Vector3(Origin.x + x, 32f, z), k * 47f, new Vector3(0.75f, 0.85f, 0.75f), Forest.SoulLeaf);
            }
            yield return null;
            var home = DungeonGate.Arrive(MapIndex);
            Portal.Create(root, WorldMap.GroundAt(W(ExitLocal.x, ExitLocal.z)), home, Loc.T("Východ z podzemí"));
            Portal.Create(root, WorldMap.GroundAt(W(BossExitLocal.x, BossExitLocal.z)), home, Loc.T("Východ z podzemí"));
            yield return MeshMerge.Steps(s);
            StaticBatchingUtility.Combine(s.gameObject);
        }

        static void Light(Transform root, Vector3 p, Color c, float range, float i) => VillageBuilder.AddLight(root, p, c, range, i);
        static void Lamp(Transform root, Transform s, Vector3 p, float yaw, bool light)
        {
            Props.Place("wisp_lamp", s, p, yaw, 1f, Color.white, 0.12f, 2.4f);
            if (light) Light(root, p + Vector3.up * 2.4f, Forest.Spirit, 12f, 2.2f);
        }

        /// <summary>Zužující se větev z kmene k plošině (prohnutá dolů).</summary>
        static void Bough(Transform s, Vector3 a, Vector3 b, float r0, float r1, Color c)
        {
            const int seg = 12, sides = 10;
            var v = new Vector3[(seg + 1) * sides]; var t = new int[seg * sides * 6]; int ti = 0;
            Vector3 side = Vector3.Cross(Vector3.up, b - a).normalized;
            for (int i = 0; i <= seg; i++)
            {
                float k = i / (float)seg;
                Vector3 p = Vector3.Lerp(a, b, k) - Vector3.up * Mathf.Sin(k * Mathf.PI) * 3f;
                Vector3 up = Vector3.Cross(b - a, side).normalized; float r = Mathf.Lerp(r0, r1, k);
                // nesmí prorazit žádnou podlahu, pod kterou prochází
                for (int q = -2; q <= 2; q++)
                    for (int w = -2; w <= 2; w++)
                    {
                        float f = Floor(p.x + q * r * 0.9f, p.z + w * r * 0.9f, out float od);
                        if (od < Rim + 1f) p.y = Mathf.Min(p.y, f - r * 1.2f - (od > 0f ? 5f : 2.5f));
                    }
                for (int j = 0; j < sides; j++)
                {
                    float an = j * 2f * Mathf.PI / sides;
                    v[i * sides + j] = p + (side * Mathf.Cos(an) + up * Mathf.Sin(an)) * r * (0.9f + 0.2f * Mathf.PerlinNoise(i * 0.6f, j * 1.3f));
                }
            }
            for (int i = 0; i < seg; i++)
                for (int j = 0; j < sides; j++)
                {
                    int p0 = i * sides + j, p1 = i * sides + (j + 1) % sides, q0 = p0 + sides, q1 = p1 + sides;
                    t[ti++] = p0; t[ti++] = p1; t[ti++] = q0; t[ti++] = p1; t[ti++] = q1; t[ti++] = q0;
                }
            var m = new Mesh { name = "bough", vertices = v, triangles = t }; m.RecalculateNormals(); m.RecalculateBounds();
            Res.MeshObj("bough", m, s, Origin, Vector3.one, Res.Lit(c));
        }

        /// <summary>Spodní strana větví a plošin: zaoblené dřevo, ať zespodu nejsou vidět skrz.</summary>
        static void Underside(Transform s, WorldMap map)
        {
            const float step = 2f; int n = Mathf.RoundToInt(300f / step) + 1;
            var v = new List<Vector3>(); var tr = new List<int>(); var id = new int[n * n];
            for (int z = 0; z < n; z++)
                for (int x = 0; x < n; x++)
                {
                    float lx = -150f + x * step, lz = -150f + z * step;
                    float f = Floor(lx, lz, out float od);
                    id[z * n + x] = v.Count;
                    float inset = Mathf.Clamp(Rim - od, 0f, 16f);
                    v.Add(new Vector3(lx, f - 0.42f * Rim * Rim - Mathf.Sqrt(inset) * 2.1f - Mathf.PerlinNoise(lx * 0.2f, lz * 0.2f) * inset * 0.12f, lz));
                    if (od > Rim) id[z * n + x] = -1 - id[z * n + x];
                }
            for (int z = 0; z < n - 1; z++)
                for (int x = 0; x < n - 1; x++)
                {
                    int a = id[z * n + x], b = id[z * n + x + 1], c = id[(z + 1) * n + x], d = id[(z + 1) * n + x + 1];
                    if (a < 0 && b < 0 && c < 0 && d < 0) continue;
                    int I(int k) => k < 0 ? -1 - k : k;
                    a = I(a); b = I(b); c = I(c); d = I(d);
                    tr.Add(a); tr.Add(b); tr.Add(c); tr.Add(b); tr.Add(d); tr.Add(c);
                }
            var m = new Mesh { name = "soulUnder", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            m.SetVertices(v); m.SetTriangles(tr, 0); m.RecalculateNormals(); m.RecalculateBounds();
            Res.MeshObj("soulUnder", m, s, Origin, Vector3.one, Res.Lit(new Color(0.23f, 0.17f, 0.12f)));
        }
    }
}
