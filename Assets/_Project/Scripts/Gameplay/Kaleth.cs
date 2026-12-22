using System.Collections.Generic;
using UnityEngine;

namespace M2
{
    /// <summary>
    /// v0.24.0 (L2): Přístav Kaleth – pouštní přístavní město pro Lv 40+, bez monster. Na jihu moře s pláží a třemi moly
    /// (rybaření), podél pobřeží promenáda s obchodníky, za ní hliněné domy a náměstí s kašnou. Severně od městské brány
    /// duny: na severozápadě PvP aréna, na severovýchodě Doly Kalethu (lom se žílami rudy), na severu Pohřebiště kolosů
    /// se světovým bossem (písečný kolos Sahrun). Modely z Tools/blender/fuanoh_kaleth.py.
    /// </summary>
    public static class Kaleth
    {
        public const int MapIndex = 6;
        public const int MinLevel = 40;
        /// <summary>Do moře se jde nejvýš po kolena (m pod hladinou).</summary>
        public const float KneeDepth = 0.45f;
        public const float WaterLevel = -2f;
        public const float DeckH = WaterLevel + 1.1f;          // horní hrana prken mola
        public static readonly Vector2 ArenaLocal = new Vector2(-120f, 78f);
        public const float ArenaInner = 15.5f;                  // písek arény (model: vnitřní poloměr 16 m)
        public static readonly Vector2 QuarryLocal = new Vector2(140f, 112f);
        public const float QuarryFloor = 21f, QuarryRim = 36f;
        public static readonly Vector2 BossLocal = new Vector2(0f, 186f);
        public const float BossBasin = 38f;
        public const float CityNorth = 64f;                     // městská brána; jižněji je bezpečno
        public static readonly float[] PierX = { -42f, -12f, 22f, 56f, 90f, 124f };
        public static readonly float[] PierLen = { 26f, 30f, 60f, 30f, 26f, 22f };
        /// <summary>Velké molo (dvojitá šíře) s majákem na plošině na konci.</summary>
        public const int BigPier = 2;
        public static float PierHalfW(int i) => i == BigPier ? 3f : 1.5f;
        /// <summary>Střed plošiny s majákem (místní souřadnice).</summary>
        public static Vector2 LighthouseLocal => new Vector2(PierX[BigPier], PierEndZ(BigPier) - 5f);
        static readonly float[] pierEnd = new float[6];
        public static float PierEndZ(int i) => pierEnd[i];
        /// <summary>Suchá rokle na západě – kaňon v dunách se žílami rudy (dno nad hladinou moře).</summary>
        public static readonly Vector2 RavineA = new Vector2(-196f, 112f), RavineB = new Vector2(-168f, 204f);
        public const float RavineFloorW = 7f, RavineWallW = 13f;
        public static float RavineDist(float x, float z) => Seg(x, z, RavineA.x, RavineA.y, RavineB.x, RavineB.y);
        public const string BossId = "boss_sand_colossus";

        public static Vector3 Origin => new Vector3(MapIndex * WorldMap.MapSpacing, 0, 0);
        public static Vector3 W(float x, float z) => Origin + new Vector3(x, 0, z);
        public static Vector3 BossWorld => W(BossLocal.x, BossLocal.y);

        public static bool On(Vector3 world) { var m = WorldMap.At(world); return m != null && m.index == MapIndex; }

        /// <summary>Pobřeží: místní z, kde končí souš a začíná moře.</summary>
        public static float Coast(float x) => -90f + 8f * Mathf.Sin(x * 0.011f) + 4f * Mathf.Sin(x * 0.031f + 1f);

        public static bool InArena(Vector3 world)
        {
            if (!On(world)) return false;
            Vector3 l = world - Origin;
            return new Vector2(l.x - ArenaLocal.x, l.z - ArenaLocal.y).magnitude < ArenaInner;
        }

        public static bool SafeLocal(Vector3 l) => l.z < CityNorth;

        public static string AreaName(Vector3 l)
        {
            var p = new Vector2(l.x, l.z);
            if ((p - ArenaLocal).magnitude < 24f) return Loc.T("Aréna Kalethu");
            if ((p - QuarryLocal).magnitude < QuarryRim + 4f) return Loc.T("Doly Kalethu");
            if ((p - BossLocal).magnitude < BossBasin + 6f) return Loc.T("Pohřebiště kolosů");
            if (RavineDist(l.x, l.z) < RavineWallW) return Loc.T("Suchá rokle");
            float d = l.z - Coast(l.x);
            if (d < 20f && l.x < -55f) return Loc.T("Zlatá pláž");
            if (d < 16f) return Loc.T("Přístav");
            if (SafeLocal(l)) return Loc.T("Přístav Kaleth");
            return Loc.T("Pouštní duny");
        }

        // ------------------------------------------------------------------ terén
        static float Seg(float x, float z, float ax, float az, float bx, float bz)
        {
            float dx = bx - ax, dz = bz - az;
            float t = Mathf.Clamp01(((x - ax) * dx + (z - az) * dz) / (dx * dx + dz * dz));
            float px = ax + dx * t - x, pz = az + dz * t - z;
            return Mathf.Sqrt(px * px + pz * pz);
        }

        /// <summary>Cesty: promenáda podél pobřeží, hlavní třída na sever k pohřebišti, odbočky k aréně a k dolům.</summary>
        public static float PathDistance(float x, float z)
        {
            float best = Mathf.Abs(z - (Coast(x) + 30f)) + Mathf.Max(0f, Mathf.Abs(x) - 200f);
            best = Mathf.Min(best, Seg(x, z, 0f, Coast(0f) + 30f, 0f, BossLocal.y - BossBasin + 4f));
            best = Mathf.Min(best, Seg(x, z, 0f, 92f, ArenaLocal.x + 12f, ArenaLocal.y + 3f));
            best = Mathf.Min(best, Seg(x, z, 0f, 96f, QuarryLocal.x - QuarryRim + 4f, QuarryLocal.y - 6f));
            best = Mathf.Min(best, Seg(x, z, ArenaLocal.x - 14f, ArenaLocal.y + 18f, RavineA.x + 4f, RavineA.y - 4f));
            best = Mathf.Min(best, Seg(x, z, ArenaLocal.x + 12f, ArenaLocal.y + 3f, ArenaLocal.x - 14f, ArenaLocal.y + 18f));
            return best;
        }

        public static float Height(WorldMap map, float x, float z)
        {
            float d = z - Coast(x);
            float n = Mathf.PerlinNoise(x * 0.05f + 11f, z * 0.05f + 3f) * 0.35f;
            float h;
            if (d < 0f) h = WaterLevel - 0.4f - Mathf.Min(7f, -d * 0.18f) + n * 0.6f;                       // mořské dno
            else if (d < 22f) h = Mathf.Lerp(WaterLevel - 0.4f, 0.9f, Mathf.SmoothStep(0f, 1f, d / 22f)) + n * 0.15f;   // pláž
            else h = 0.9f + n * 0.4f;                                                                            // město
            // duny severně od města (hřbety táhlé od západu k východu, zvlněné šumem)
            float desert = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(CityNorth - 4f, CityNorth + 40f, z));
            if (desert > 0f)
            {
                float warp = Mathf.PerlinNoise(x * 0.008f + 5f, z * 0.008f + 9f) * 6f;
                float ridge = 1f - Mathf.Abs(Mathf.Sin(z * 0.045f + warp + x * 0.006f));
                float dune = ridge * ridge * 5.5f + Mathf.PerlinNoise(x * 0.02f + 40f, z * 0.02f + 20f) * 4f;
                float pf = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(4f, 16f, PathDistance(x, z)));
                h += dune * desert * Mathf.Lerp(0.15f, 1f, pf);
            }
            // aréna: rovná plocha
            h = Flatten(h, x, z, ArenaLocal, 22f, 34f, 1.6f);
            // pohřebiště: mělká mísa obklopená dunami
            float db = new Vector2(x - BossLocal.x, z - BossLocal.y).magnitude;
            if (db < BossBasin + 16f) h = Mathf.Lerp(1.2f + n, h, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(BossBasin - 4f, BossBasin + 16f, db)));
            // lom: rovné dno 4 m pod okolím, šikmé stěny, sjezd od jihozápadu
            float dq = new Vector2(x - QuarryLocal.x, z - QuarryLocal.y).magnitude;
            if (dq < QuarryRim + 10f)
            {
                float rim = Mathf.Lerp(6.2f, h, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(QuarryRim, QuarryRim + 10f, dq)));
                float floor = 0.6f + n * 0.3f;   // dno nad hladinou moře (jinak by lom zatopila voda)
                float wall = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(QuarryFloor, QuarryRim, dq));
                float ramp = Seg(x, z, QuarryLocal.x - QuarryRim - 6f, QuarryLocal.y - 10f, QuarryLocal.x - QuarryFloor + 2f, QuarryLocal.y - 4f);
                wall = Mathf.Min(wall, Mathf.Lerp(wall, Mathf.InverseLerp(QuarryFloor, QuarryRim + 6f, dq), 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(3f, 7f, ramp))));
                h = dq < QuarryRim ? Mathf.Lerp(floor, rim, wall) : rim;
            }
            // suchá rokle: rovné dno, strmé stěny a vyvýšené okraje; jižní konec se otevírá k cestě
            {
                float dr = RavineDist(x, z);
                if (dr < RavineWallW + 18f)
                {
                    var ab = RavineB - RavineA;
                    float tr = Mathf.Clamp01(Vector2.Dot(new Vector2(x, z) - RavineA, ab) / ab.sqrMagnitude);
                    float open = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.02f, 0.22f, tr));   // u vchodu nižší stěny
                    float top = Mathf.Max(h, 2f) + 7f * open + n * 2f;
                    float floor = 0.9f + n * 0.4f;
                    if (dr < RavineFloorW) h = floor;
                    else if (dr < RavineWallW) h = Mathf.Lerp(floor, top, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(RavineFloorW, RavineWallW, dr)));
                    else h = Mathf.Lerp(top, h, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(RavineWallW, RavineWallW + 18f, dr)));
                }
            }
            // hory na severu, východě a západě (moře na jihu zůstává otevřené)
            float edge = Mathf.Max(Mathf.Abs(x), z);
            float m = Mathf.InverseLerp(map.half - 40f, map.half - 5f, edge) * Mathf.InverseLerp(Coast(x) + 30f, Coast(x) + 80f, z);
            h += m * m * 40f * (0.7f + 0.6f * Mathf.PerlinNoise(x * 0.03f, z * 0.03f));
            return h;
        }

        static float Flatten(float h, float x, float z, Vector2 c, float r0, float r1, float level)
        {
            float d = new Vector2(x - c.x, z - c.y).magnitude;
            if (d >= r1) return h;
            return Mathf.Lerp(level, h, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(r0, r1, d)));
        }

        public static Color GroundColor(WorldMap map, float lx, float lz, float h, float noise, float pathA)
        {
            Color sand = Color.Lerp(new Color(0.84f, 0.74f, 0.54f), new Color(0.9f, 0.8f, 0.6f), noise);
            Color dune = Color.Lerp(new Color(0.86f, 0.7f, 0.46f), new Color(0.92f, 0.76f, 0.5f), noise);
            Color wet = new Color(0.62f, 0.54f, 0.4f);
            Color sea = new Color(0.36f, 0.58f, 0.58f);
            Color paving = Color.Lerp(new Color(0.74f, 0.66f, 0.52f), new Color(0.8f, 0.72f, 0.58f), noise);
            Color rock = Color.Lerp(new Color(0.62f, 0.48f, 0.34f), new Color(0.72f, 0.58f, 0.42f), noise);
            float d = lz - Coast(lx);
            Color c = Color.Lerp(sand, dune, Mathf.InverseLerp(CityNorth, CityNorth + 40f, lz));
            if (d < 6f) c = Color.Lerp(c, wet, Mathf.InverseLerp(6f, 0f, d) * 0.8f);
            if (h < WaterLevel) c = Color.Lerp(wet, sea, Mathf.Clamp01((WaterLevel - h) / 3f));
            // dlažba ve městě (čtverce 2 m) a cesty
            if (d > 22f && lz < CityNorth)
            {
                bool tile = (Mathf.FloorToInt(lx / 2f) + Mathf.FloorToInt(lz / 2f)) % 2 == 0;
                c = Color.Lerp(c, paving * (tile ? 0.95f : 1f), 0.55f);
            }
            c = Color.Lerp(c, paving, pathA * 0.8f);
            // náměstí s kašnou: kruh tmavších dlaždic
            float dp = new Vector2(lx - PlazaLocal.x, lz - PlazaLocal.y).magnitude;
            if (dp < 15f) c = Color.Lerp(c, new Color(0.62f, 0.52f, 0.4f), (1f - Mathf.InverseLerp(0.2f, 0.9f, Mathf.Abs(dp - 12f))) * 0.7f);
            // aréna: světlý písek a tmavší kruh
            float da = new Vector2(lx - ArenaLocal.x, lz - ArenaLocal.y).magnitude;
            if (da < 16f) c = Color.Lerp(c, new Color(0.9f, 0.82f, 0.64f), 0.7f);
            if (Mathf.Abs(da - 7f) < 0.35f) c *= 0.85f;
            // lom: kámen a štěrk
            float dq = new Vector2(lx - QuarryLocal.x, lz - QuarryLocal.y).magnitude;
            if (dq < QuarryRim) c = Color.Lerp(c, rock, Mathf.InverseLerp(QuarryRim, QuarryFloor, dq) * 0.85f + 0.1f);
            float slope = Mathf.Abs(map.Height(map.origin.x + lx + 1.5f, map.origin.z + lz) - h) + Mathf.Abs(map.Height(map.origin.x + lx, map.origin.z + lz + 1.5f) - h);
            c = Color.Lerp(c, rock, Mathf.Clamp01(slope * 0.45f - 0.4f));
            c = Color.Lerp(c, rock, Mathf.InverseLerp(14f, 26f, h));
            c.a = 1f;
            return c;
        }

        // ------------------------------------------------------------------ stavba
        public static readonly Vector2 PlazaLocal = new Vector2(0f, -30f);
        public static readonly Vector3 TeleporterLocal = new Vector3(7f, 0, -22f);
        static readonly Color Blue = new Color(0.22f, 0.46f, 0.68f), Teal = new Color(0.2f, 0.55f, 0.55f), Ochre = new Color(0.8f, 0.55f, 0.2f),
            Red = new Color(0.66f, 0.2f, 0.14f), Purple = new Color(0.45f, 0.25f, 0.5f);

        public static readonly List<OreNode> Veins = new List<OreNode>();

        public static System.Collections.IEnumerator Build(Transform parent, World w, WorldMap map)
        {
            var root = new GameObject("Kaleth").transform;
            root.SetParent(parent, false);
            var statics = new GameObject("Static").transform;
            statics.SetParent(root, false);
            var rng = new System.Random(2424);
            Vector3 G(float x, float z) => map.Ground(Origin + new Vector3(x, 0, z));

            // --- náměstí, brána, kašna
            Vector3 plaza = G(PlazaLocal.x, PlazaLocal.y);
            yield return null;
            Props.Place("kaleth_fountain", statics, plaza, 0f, 1f, Color.white, 2.9f, 1f);
            yield return null;
            Props.Place("kaleth_gate", statics, G(0f, CityNorth), 0f, 1f, Blue);
            yield return null;
            foreach (float sx in new[] { -1f, 1f }) GateBlock(statics, G(sx * 6f, CityNorth));

            // --- domy: bloky mezi promenádou a branou, ulice na x = 0 a příčné ulice
            yield return null;
            var houseSpots = new List<(float x, float z, float yaw)>();
            yield return null;
            for (int row = 0; row < 4; row++)
            {
                float z0 = new[] { -46f, -22f, 8f, 36f }[row];
                for (float x = -182f; x <= 182f; x += 17f)
                {
                    float jx = x + (float)(rng.NextDouble() - 0.5) * 3f;
                    float z = z0 + (float)(rng.NextDouble() - 0.5) * 3f;
                    if (Mathf.Abs(jx) < 13f) continue;                                         // hlavní třída
                    if (new Vector2(jx - PlazaLocal.x, z - PlazaLocal.y).magnitude < 22f) continue;
                    if (z - Coast(jx) < 36f) continue;                                          // promenáda
                    if (PathDistance(jx, z) < 8f) continue;
                    if (row == 3 && Mathf.Abs(jx) < 20f) continue;
                    if ((row % 2 == 1) && Mathf.Abs(Mathf.Repeat(jx + 8f, 68f) - 34f) < 6f) continue; // příčné uličky
                    float yaw = row % 2 == 0 ? 0f : 180f;   // dveře k nejbližší ulici
                    houseSpots.Add((jx, z, yaw));
                }
            }
            int hi = 0;
            yield return null;
            foreach (var (x, z, yaw) in houseSpots)
            {
                if ((hi & 7) == 7) yield return null;
                double r = rng.NextDouble();
                string id = r < 0.12 ? "kaleth_tower" : r < 0.55 ? "kaleth_house_a" : "kaleth_house_b";
                Color tint = new[] { Blue, Teal, Ochre, Red, Blue, Purple }[hi++ % 6];
                var go = Props.Place(id, statics, G(x, z), yaw + (float)(rng.NextDouble() - 0.5) * 6f, 1f, tint);
                if (go != null) HouseBlock(go, id);
            }

            // --- promenáda s obchodníky (čelem k moři) a stánky za nimi
            Npc Merchant(NpcKind kind, string name, float x, Color c, string[] shop, string model, Color cloth)
            {
                float z = Coast(x) + 33f;
                Vector3 p = G(x, z);
                const float yaw = 180f;   // čelem k moři (k -Z)
                VillageBuilder.MarketStall(statics, G(x, z + 1.7f), yaw, cloth);
                var n = Npc.Create(root, kind, name, p, yaw, c, shop, model);
                w.npcs.Add(n);
                return n;
            }
            yield return null;
            Merchant(NpcKind.WeaponShop, Loc.T("Zbrojmistr Haridan"), -96f, new Color(0.25f, 0.4f, 0.6f),
                new[] { "battle_sword", "justice_sword", "dragon_sword", "thunder_bell", "heaven_fan", "dragon_bell", "shadow_dagger", "viper_dagger", "dragon_dagger", "storm_bow", "heaven_bow", "dragon_bow" }, "npc_kaleth_trader", Red);
            yield return null;
            Merchant(NpcKind.ArmorShop, Loc.T("Zbrojíř Samir"), -60f, new Color(0.3f, 0.5f, 0.55f),
                new[] { "lion_plate", "dragon_plate", "horned_helmet", "lion_shield", "steel_shoes", "silver_bracelet", "silver_necklace", "silver_earrings" }, "npc_kaleth_trader", Teal);
            yield return null;
            Merchant(NpcKind.GeneralStore, Loc.T("Obchodnice Leilah"), 52f, new Color(0.6f, 0.3f, 0.45f),
                new[] { "red_potion_m", "red_potion_l", "blue_potion_m", "blue_potion_l", "green_potion_m", "green_potion_l", "purple_potion_m", "purple_potion_l", "town_scroll", "blessing_scroll", "silver_bracelet", "silver_necklace", "silver_earrings" }, "npc_kaleth_merchant", Purple);
            yield return null;
            Merchant(NpcKind.Storekeeper, Loc.T("Skladník"), 96f, new Color(0.4f, 0.32f, 0.22f), null, "npc_storekeeper", Ochre);
            // kovář s výhní (stejná výheň jako v Sodenu)
            {
                float x = -128f, z = Coast(x) + 34f;
                Vector3 forge = G(x, z + 1.5f);
                VillageBuilder.Forge(statics, forge, 180f, new Color(0.55f, 0.45f, 0.35f));
                Vector3 anvil = map.Ground(forge + new Vector3(1.6f, 0, -2.2f));
                Props.Place("anvil", statics, anvil, 60f, 1.1f, Color.white, 0.35f, 1f);
                Props.Place("barrel", statics, map.Ground(forge + new Vector3(-2.3f, 0, -1.2f)), 0f, 1f, Color.white, 0.32f, 1f);
                VillageBuilder.AddLight(root, forge + Vector3.up * 1.6f, new Color(1f, 0.5f, 0.2f), 9f, 2.5f);
                var smith = Npc.Create(root, NpcKind.Blacksmith, Loc.T("Kovář Tarik"), map.Ground(forge + new Vector3(1.1f, 0, -3.0f)), 200f, new Color(0.45f, 0.3f, 0.2f), null, "npc_kaleth_smith");
                smith.anvilTop = anvil + Vector3.up * 0.9f;
                w.npcs.Add(smith);
            }
            // Teleportér na náměstí
            yield return null;
            w.npcs.Add(Npc.Create(root, NpcKind.Teleporter, Loc.T("Teleportér"), G(TeleporterLocal.x, TeleporterLocal.z), 200f, new Color(0.25f, 0.3f, 0.6f), null, "npc_teleporter"));
            // stráže u brány a na náměstí, obyvatelé
            yield return null;
            foreach (var (x, z, yaw) in new[] { (-3.2f, CityNorth - 4f, 180f), (3.2f, CityNorth - 4f, 180f), (-9f, -26f, 90f) })
                w.npcs.Add(Npc.Create(root, NpcKind.Guard, Loc.T("Strážce Kalethu"), G(x, z), yaw, new Color(0.7f, 0.6f, 0.35f), null, "npc_kaleth_guard"));
            yield return null;
            foreach (var (x, z, yaw, f) in new[] { (-6f, -40f, 30f, false), (14f, -36f, 250f, true), (-30f, -58f, 160f, true), (120f, -58f, 200f, false) })
                w.npcs.Add(Npc.Create(root, NpcKind.Villager, f ? Loc.T("Obyvatelka Kalethu") : Loc.T("Obyvatel Kalethu"), G(x, z), yaw, f ? new Color(0.55f, 0.35f, 0.4f) : new Color(0.3f, 0.45f, 0.6f), null, f ? "npc_kaleth_merchant" : "npc_kaleth_trader"));

            // --- přístav: mola, lodě, rybář
            yield return null;
            for (int i = 0; i < PierX.Length; i++) Pier(statics, root, map, i);
            {
                float x = PierX[0] + 5f, z = Coast(PierX[0]) + 16f;
                var fisher = Npc.Create(root, NpcKind.Fisherman, Loc.T("Rybář Omar"), G(x, z), 200f, new Color(0.35f, 0.5f, 0.6f), new[] { "fishing_rod", "bait" }, "npc_fisherman");
                w.npcs.Add(fisher);
                Props.Place("fish_rack", statics, G(x + 3.5f, z + 2.5f), 10f, 1f, Color.white);
                Props.Place("net_rack", statics, G(x - 4f, z + 3f), -15f, 1f, Color.white);
                Props.Place("barrel", statics, G(x + 1.6f, z + 1.4f), 0f, 1f, Color.white, 0.32f, 1f);
                Props.Place("crate", statics, G(x - 1.5f, z + 1.6f), 20f, 1f, Color.white, 0.4f, 0.8f);
                // v0.27.0 (E6): kuchařka vedle rybáře – kotel na ohni
                var cook = Npc.Create(root, NpcKind.Cook, Loc.T("Kuchařka Leila"), G(x + 8f, z + 1f), 200f, new Color(0.7f, 0.45f, 0.3f), null, "npc_kaleth_merchant");
                w.npcs.Add(cook);
                Props.Place("barrel", statics, G(x + 10f, z + 2.4f), 0f, 1f, Color.white, 0.32f, 1f);
                CookPot(statics, G(x + 8.6f, z - 1.4f));
            }
            yield return null;
            var boats = new GameObject("Boats").transform;   // nepatří do statických (houpou se)
            boats.SetParent(root, false);
            void Boat(string id, float x, float z, float yaw, Color sail)
            {
                var go = Props.Place(id, boats, Origin + new Vector3(x, WaterLevel, z), yaw, 1f, sail);
                if (go != null) go.AddComponent<Bobber>();
            }
            Color[] sails = { new Color(0.85f, 0.55f, 0.4f), new Color(0.9f, 0.85f, 0.7f), new Color(0.7f, 0.5f, 0.6f), new Color(0.5f, 0.65f, 0.8f) };
            yield return null;
            for (int i = 0; i < PierX.Length; i++)
            {
                if (i == BigPier) continue;
                float zc = Coast(PierX[i]) + 6f, hw = PierHalfW(i) + 1.8f;
                Boat("boat_row", PierX[i] + hw, zc - PierLen[i] * 0.4f, 8f + i * 5f, Color.white);
                if (i % 2 == 0) Boat("boat_row", PierX[i] - hw, zc - PierLen[i] * 0.7f, -6f, Color.white);
                else Boat("boat_fish", PierX[i] - hw - 2.2f, zc - PierLen[i] * 0.75f, -4f + i * 3f, sails[i % sails.Length]);
            }
            // u velkého mola kotví loď
            yield return null;
            Boat("ship", PierX[BigPier] + 3f + 4f, Coast(PierX[BigPier]) - 30f, 2f, new Color(0.95f, 0.9f, 0.8f));
            yield return null;
            Boat("boat_fish", PierX[BigPier] - 9f, Coast(PierX[BigPier]) - 44f, -8f, sails[1]);
            yield return null;
            Boat("boat_fish", -90f, Coast(-90f) - 40f, -20f, sails[0]);
            yield return null;
            Boat("boat_fish", 165f, Coast(165f) - 45f, 110f, sails[2]);
            yield return null;
            Boat("boat_row", 70f, Coast(70f) - 75f, 70f, Color.white);
            // loďky vytažené na pláži
            yield return null;
            foreach (var (x, yaw) in new[] { (-150f, 80f), (-118f, 100f) })
                Props.Place("boat_row", statics, Origin + new Vector3(x, Height(map, x, Coast(x) + 7f) + 0.35f, Coast(x) + 7f), yaw, 1f, Color.white);
            // maják na plošině na konci velkého mola
            {
                var lp = LighthouseLocal;
                Vector3 lw = Origin + new Vector3(lp.x, DeckH, lp.y);
                Props.Place("lighthouse", statics, lw, 0f, 1f, Color.white, 2.6f, 4f);
                VillageBuilder.AddLight(root, lw + Vector3.up * 14.6f, new Color(1f, 0.75f, 0.4f), 22f, 3f);
            }

            // --- palmy, skály a drobnosti
            int palms = 0;
            yield return null;
            for (int i = 0; i < 900 && palms < 150; i++)
            {
                if ((i & 31) == 31) yield return null;
                float x = (float)(rng.NextDouble() * 2 - 1) * 225f, z = (float)(rng.NextDouble() * 2 - 1) * 225f;
                float d = z - Coast(x);
                if (d < 4f) continue;
                bool beach = d < 22f, city = z < CityNorth;
                if (city && !beach && rng.NextDouble() > 0.25) continue;                       // ve městě jen tu a tam
                if (!city && rng.NextDouble() > 0.12) continue;                                  // v poušti oázy řídce
                if (PathDistance(x, z) < 5f || NearFeature(x, z, 8f) || NearPier(x, z, 5f)) continue;
                if (city && NearHouse(houseSpots, x, z, 7f)) continue;
                if (new Vector2(x - PlazaLocal.x, z - PlazaLocal.y).magnitude < 16f) continue;
                string id = new[] { "palm_a", "palm_b", "palm_c" }[rng.Next(3)];
                Props.Place(id, statics, G(x, z), (float)rng.NextDouble() * 360f, 0.85f + (float)rng.NextDouble() * 0.35f,
                    Color.Lerp(new Color(0.36f, 0.62f, 0.26f), new Color(0.55f, 0.6f, 0.28f), (float)rng.NextDouble()), 0.25f, 3f);
                palms++;
            }
            yield return null;
            for (int i = 0, n = 0; i < 600 && n < 40; i++)
            {
                float x = (float)(rng.NextDouble() * 2 - 1) * 225f, z = 70f + (float)rng.NextDouble() * 160f;
                if (PathDistance(x, z) < 8f || NearFeature(x, z, 14f)) continue;
                Props.Place("sand_rock", statics, G(x, z), (float)rng.NextDouble() * 360f, 0.8f + (float)rng.NextDouble() * 1.2f, Color.white, 1.2f, 3f);
                n++;
            }
            // sudy a bedny u molů a na promenádě
            yield return null;
            for (int i = 0; i < 14; i++)
            {
                float x = -170f + i * 26f + (float)rng.NextDouble() * 6f;
                float z = Coast(x) + 24f + (float)rng.NextDouble() * 3f;
                if (NearPier(x, z, 4f)) continue;
                Props.Place(i % 2 == 0 ? "barrel" : "crate", statics, G(x, z), (float)rng.NextDouble() * 90f, 1f, Color.white, 0.35f, 1f);
            }

            yield return null;
            Arena(statics, root, w, map);
            yield return null;
            Quarry(statics, root, w, map, rng);
            yield return null;
            Ravine(statics, root, map, rng);
            yield return null;
            BossLair(statics, root, map, rng);

            yield return null;
            var water = Res.Prim(PrimitiveType.Plane, root, Origin + new Vector3(0, WaterLevel, -40f), new Vector3(100f, 1f, 100f),
                Water.Material(new Color(0.3f, 0.64f, 0.62f, 0.36f), new Color(0.04f, 0.26f, 0.4f, 0.92f), new Color(0.78f, 0.84f, 0.9f)));
            water.name = "Water Kaleth";
            WaterReflection.Register(water);
            yield return MeshMerge.Steps(statics);
            StaticBatchingUtility.Combine(statics.gameObject);
        }

        static bool NearFeature(float x, float z, float pad)
        {
            var p = new Vector2(x, z);
            return (p - ArenaLocal).magnitude < 26f + pad || (p - QuarryLocal).magnitude < QuarryRim + pad || (p - BossLocal).magnitude < BossBasin + pad
                || Mathf.Abs(x) < 10f + pad && Mathf.Abs(z - CityNorth) < 6f + pad
                || RavineDist(x, z) < RavineWallW + pad;
        }

        static bool NearPier(float x, float z, float pad)
        {
            for (int i = 0; i < PierX.Length; i++)
            {
                float hw = i == BigPier ? 8f : PierHalfW(i) + 1.5f;
                if (Mathf.Abs(x - PierX[i]) < hw + pad && z < Coast(PierX[i]) + 14f + pad && z > Coast(PierX[i]) - PierLen[i] - 20f) return true;
            }
            return false;
        }

        static bool NearHouse(List<(float x, float z, float yaw)> hs, float x, float z, float r)
        {
            foreach (var h in hs) if (Mathf.Abs(h.x - x) < r + 2f && Mathf.Abs(h.z - z) < r) return true;
            return false;
        }

        static void Box(Transform parent, Vector3 center, Vector3 size, float yaw)
        {
            var g = new GameObject("col");
            g.transform.SetParent(parent, false);
            g.transform.position = center;
            g.transform.rotation = Quaternion.Euler(0, yaw, 0);
            g.AddComponent<BoxCollider>().size = size;
        }

        static void HouseBlock(GameObject go, string id)
        {
            float yaw = go.transform.eulerAngles.y;
            Vector3 p = go.transform.position;
            if (id == "kaleth_tower") Box(go.transform.parent, p + Vector3.up * 5f, new Vector3(5f, 10f, 5f), yaw);
            else if (id == "kaleth_house_a") Box(go.transform.parent, p + Vector3.up * 2f, new Vector3(7.4f, 4f, 6.4f), yaw);
            else Box(go.transform.parent, p + Vector3.up * 2f, new Vector3(8.4f, 4f, 6.4f), yaw);
        }

        static void GateBlock(Transform parent, Vector3 p) => Box(parent, p + Vector3.up * 5f, new Vector3(4.2f, 10f, 4.2f), 0f);

        /// <summary>Molo kolmo od pláže do moře: úseky po 4 m (velké molo dva pruhy vedle sebe), na konci plošina
        /// (u velkého mola 15 × 15 m s majákem). Prkna mají kolizi, aby se po nich dalo chodit.</summary>
        /// <summary>v0.27.0 (E6): kotel kuchařky na trojnožce nad ohněm (oheň svítí).</summary>
        static void CookPot(Transform statics, Vector3 p)
        {
            var go = new GameObject("CookPot"); go.transform.SetParent(statics, false); go.transform.position = p;
            var t = go.transform;
            for (int k = 0; k < 3; k++)
            {
                float a = k * 120f;
                var leg = Res.Prim(PrimitiveType.Cylinder, t, Quaternion.Euler(0, a, 0) * new Vector3(0, 0.6f, 0.38f), new Vector3(0.05f, 0.62f, 0.05f), new Color(0.2f, 0.18f, 0.17f));
                leg.transform.localRotation = Quaternion.Euler(0, a, 0) * Quaternion.Euler(-18f, 0, 0);
            }
            Res.Prim(PrimitiveType.Sphere, t, new Vector3(0, 0.62f, 0), new Vector3(0.7f, 0.5f, 0.7f), new Color(0.16f, 0.15f, 0.15f));
            Res.Prim(PrimitiveType.Cylinder, t, new Vector3(0, 0.83f, 0), new Vector3(0.56f, 0.02f, 0.56f), new Color(0.55f, 0.4f, 0.2f));   // polévka
            for (int k = 0; k < 6; k++)
            {
                var log = Res.Prim(PrimitiveType.Cylinder, t, Quaternion.Euler(0, k * 60f, 0) * new Vector3(0, 0.06f, 0.22f), new Vector3(0.08f, 0.25f, 0.08f), new Color(0.3f, 0.2f, 0.12f));
                log.transform.localRotation = Quaternion.Euler(0, k * 60f, 0) * Quaternion.Euler(80f, 0, 0);
            }
            Res.Prim(PrimitiveType.Sphere, t, new Vector3(0, 0.15f, 0), new Vector3(0.3f, 0.25f, 0.3f), Res.Emissive(new Color(1f, 0.5f, 0.15f), 2.5f));
            var lg = new GameObject("fire"); lg.transform.SetParent(t, false); lg.transform.localPosition = new Vector3(0, 0.5f, 0);
            var l = lg.AddComponent<Light>(); l.type = LightType.Point; l.range = 5f; l.intensity = 1.2f; l.color = new Color(1f, 0.55f, 0.2f);
        }

        static void Pier(Transform statics, Transform root, WorldMap map, int pi)
        {
            float x = PierX[pi], len = PierLen[pi];
            bool big = pi == BigPier;
            float hw = PierHalfW(pi);
            // začátek tam, kde pláž dosahuje výšky prken
            float zStart = Coast(x) + 12f;
            for (float z = Coast(x) + 22f; z > Coast(x) - 5f; z -= 0.5f)
                if (Height(map, x, z) < DeckH - 0.05f) { zStart = z + 0.5f; break; }
            int n = Mathf.CeilToInt(len / 4f);
            float[] strips = big ? new[] { -1.5f, 1.5f } : new[] { 0f };
            for (int i = 0; i < n; i++)
            {
                float z = zStart - 2f - i * 4f;
                foreach (float sx in strips) Props.Place("pier", statics, Origin + new Vector3(x + sx, DeckH, z), 0f, 1f, Color.white);
                Box(statics, Origin + new Vector3(x, DeckH - 0.15f, z), new Vector3(hw * 2f, 0.3f, 4.05f), 0f);
                if (i % 2 == 1)
                    foreach (float sx in new[] { -hw + 0.15f, hw - 0.15f }) Props.Place("bollard", statics, Origin + new Vector3(x + sx, DeckH, z), 0f, 1f, Color.white);
                if (big && i % 3 == 2) VillageBuilder.AddLight(root, Origin + new Vector3(x + hw, DeckH + 2.4f, z), new Color(1f, 0.75f, 0.4f), 7f, 1.2f);
            }
            float zEdge = zStart - n * 4f;   // konec úseků
            if (big)
            {
                // plošina 3 × 3 dílů pier_end (15 × 15 m)
                for (int ix = -1; ix <= 1; ix++)
                    for (int iz = 0; iz < 3; iz++)
                        Props.Place("pier_end", statics, Origin + new Vector3(x + ix * 5f, DeckH, zEdge - 2.5f - iz * 5f), (ix + iz) % 2 * 90f, 1f, Color.white);
                Box(statics, Origin + new Vector3(x, DeckH - 0.15f, zEdge - 7.5f), new Vector3(15f, 0.3f, 15f), 0f);
                pierEnd[pi] = zEdge - 15f;
                foreach (var (dx, dz) in new[] { (-6.5f, -1f), (6.5f, -1f), (-6.5f, -14f), (6.5f, -14f) })
                    VillageBuilder.AddLight(root, Origin + new Vector3(x + dx, DeckH + 2.4f, zEdge + dz), new Color(1f, 0.75f, 0.4f), 8f, 1.4f);
                foreach (var (dx, dz) in new[] { (-6.8f, -5f), (6.8f, -9f), (-3f, -14.6f), (4f, -14.6f) })
                    Props.Place("bollard", statics, Origin + new Vector3(x + dx, DeckH, zEdge + dz), 0f, 1f, Color.white);
                Props.Place("barrel", statics, Origin + new Vector3(x - 5.5f, DeckH, zEdge - 12.5f), 0f, 1f, Color.white, 0.32f, 1f);
                Props.Place("crate", statics, Origin + new Vector3(x + 5.6f, DeckH, zEdge - 2.5f), 15f, 1f, Color.white, 0.4f, 0.8f);
                Props.Place("net_rack", statics, Origin + new Vector3(x - 5.2f, DeckH, zEdge - 2.6f), 90f, 1f, Color.white);
            }
            else
            {
                float ze = zEdge - 2.5f;
                Props.Place("pier_end", statics, Origin + new Vector3(x, DeckH, ze), 0f, 1f, Color.white);
                Box(statics, Origin + new Vector3(x, DeckH - 0.15f, ze), new Vector3(5f, 0.3f, 5f), 0f);
                pierEnd[pi] = zEdge - 5f;
                VillageBuilder.AddLight(root, Origin + new Vector3(x + 1.6f, DeckH + 2.5f, ze - 2f), new Color(1f, 0.75f, 0.4f), 8f, 1.6f);
            }
            // náběh z pláže na prkna (šikmá rampa – ať se na molo nemusí skákat)
            float zr = zStart + 1.2f;
            var ramp = new GameObject("ramp");
            ramp.transform.SetParent(statics, false);
            float hz = Height(map, x, zr + 1.5f);
            ramp.transform.position = Origin + new Vector3(x, (hz + DeckH) * 0.5f - 0.15f, zr);
            ramp.transform.rotation = Quaternion.Euler(Mathf.Atan2(DeckH - hz, 3f) * Mathf.Rad2Deg, 0, 0);
            ramp.AddComponent<BoxCollider>().size = new Vector3(hw * 2f, 0.3f, 3.4f);
        }

        // ------------------------------------------------------------------ aréna
        static void Arena(Transform statics, Transform root, World w, WorldMap map)
        {
            Vector3 c = Origin + new Vector3(ArenaLocal.x, 1.6f, ArenaLocal.y);
            Props.Place("arena", statics, c, 0f, 1f, Red);
            // kolize hlediště a zdí po obvodu (mimo brány na jihu a severu)
            for (int i = 0; i < 36; i++)
            {
                float a = (i + 0.5f) * 10f;
                float ad = Mathf.DeltaAngle(a, 90f), ad2 = Mathf.DeltaAngle(a, 270f);
                if (Mathf.Abs(ad) < 10f || Mathf.Abs(ad2) < 10f) continue;
                float rad = a * Mathf.Deg2Rad;
                // model: úhel 0 = +X, roste k +Y Blenderu (= -Z v Unity po importu → zrcadlení osy Z)
                Vector3 dir = new Vector3(Mathf.Cos(rad), 0, -Mathf.Sin(rad));
                Box(statics, c + dir * 18.4f + Vector3.up * 1.4f, new Vector3(5.4f, 2.8f, 3.8f), a + 90f);
            }
            var master = Npc.Create(root, NpcKind.ArenaMaster, Loc.T("Mistr arény Darius"), map.Ground(c + new Vector3(4.5f, 0, -21.5f)), 180f, new Color(0.6f, 0.15f, 0.12f), null, "npc_arena_master");
            w.npcs.Add(master);
            VillageBuilder.AddLight(root, c + new Vector3(0, 8f, -19f), new Color(1f, 0.6f, 0.3f), 14f, 2f);
            VillageBuilder.AddLight(root, c + new Vector3(0, 8f, 19f), new Color(1f, 0.6f, 0.3f), 14f, 2f);
        }

        // ------------------------------------------------------------------ doly (lom)
        public struct VeinKind { public string id, name, ore; public int minLvl, exp; public Color tint; public bool black; }
        public static readonly VeinKind[] VeinKinds =
        {
            new VeinKind { id = "copper", name = "Měděná žíla", ore = "ore_copper", minLvl = 1, exp = 10, tint = new Color(0.85f, 0.45f, 0.25f) },
            new VeinKind { id = "silver", name = "Stříbrná žíla", ore = "ore_silver", minLvl = 5, exp = 18, tint = new Color(0.8f, 0.84f, 0.9f) },
            new VeinKind { id = "black", name = "Žíla Černé rudy", ore = "mat_black_ore", minLvl = 10, exp = 28, black = true, tint = Color.white },
            new VeinKind { id = "gold", name = "Zlatá žíla", ore = "ore_gold", minLvl = 15, exp = 40, tint = new Color(0.95f, 0.75f, 0.25f) },
        };

        public static IEnumerable<Vector3> VeinSpots()
        {
            int n = 22;
            for (int i = 0; i < n; i++)
            {
                float a = i * Mathf.PI * 2f / n + (i % 3) * 0.13f;
                float r = i % 2 == 0 ? QuarryFloor - 3.5f : QuarryFloor - 10f + (i % 4) * 1.5f;
                // sjezd na jihozápadě nechat volný
                float deg = Mathf.Repeat(a * Mathf.Rad2Deg, 360f);
                if (deg > 190f && deg < 225f) continue;
                yield return W(QuarryLocal.x + Mathf.Cos(a) * r, QuarryLocal.y + Mathf.Sin(a) * r);
            }
        }

        static void Quarry(Transform statics, Transform root, World w, WorldMap map, System.Random rng)
        {
            Veins.Clear();
            Vector3 c = W(QuarryLocal.x, QuarryLocal.y);
            // vstup do štoly ve skalní stěně na severu lomu, vozíky a koleje
            Vector3 me = map.Ground(c + new Vector3(0f, 0, QuarryFloor + 3f));
            Props.Place("mine_entrance", statics, me, 180f, 1.2f, Color.white, 4f, 5f);
            Props.Place("mine_cart", statics, map.Ground(c + new Vector3(0.5f, 0, QuarryFloor - 3f)), 0f, 1f, Color.white, 0.5f, 1f);
            Props.Place("mine_cart", statics, map.Ground(c + new Vector3(-6f, 0, QuarryFloor - 9f)), 70f, 1f, Color.white, 0.5f, 1f);
            VillageBuilder.AddLight(root, me + new Vector3(2.1f, 2.6f, -1.8f), new Color(1f, 0.7f, 0.35f), 10f, 2f);
            for (int i = 0; i < 8; i++)
            {
                float a = 0.9f + i * 0.5f;
                Props.Place(i % 3 == 0 ? "barrel" : "crate", statics, map.Ground(c + new Vector3(Mathf.Cos(a) * (QuarryFloor - 1f), 0, Mathf.Sin(a) * (QuarryFloor - 1f))), i * 37f, 1f, Color.white, 0.4f, 1f);
            }
            // žíly: druh podle polohy (u štoly vzácnější)
            int k = 0;
            foreach (var p in VeinSpots())
            {
                var lp = p - c;
                int kind = lp.z > 8f ? (k % 2 == 0 ? 3 : 2) : lp.z > -4f ? (k % 2 == 0 ? 1 : 2) : (k % 3 == 2 ? 1 : 0);
                Veins.Add(OreNode.Create(root, map.Ground(p), VeinKinds[kind], k, (float)rng.NextDouble() * 360f));
                k++;
            }
            // horník u sjezdu do lomu
            Vector3 mp = map.Ground(c + new Vector3(-QuarryRim + 4f, 0, -9f));
            w.npcs.Add(Npc.Create(root, NpcKind.Miner, Loc.T("Horník Bahir"), mp, 60f, new Color(0.5f, 0.42f, 0.3f), new[] { "pickaxe" }, "npc_miner"));
            Props.Place("mine_cart", statics, map.Ground(mp + new Vector3(-2.2f, 0, 2f)), 30f, 1f, Color.white, 0.5f, 1f);
        }

        // ------------------------------------------------------------------ suchá rokle
        static void Ravine(Transform statics, Transform root, WorldMap map, System.Random rng)
        {
            var ab = RavineB - RavineA;
            var dir = ab.normalized;
            var side = new Vector2(dir.y, -dir.x);
            int k = 0;
            for (int i = 0; i < 16; i++)
            {
                float t = 0.24f + i * 0.047f;
                float sgn = i % 2 == 0 ? 1f : -1f;
                Vector2 c = RavineA + ab * t + side * sgn * (RavineFloorW - 1.1f);
                int kind = t < 0.45f ? (i % 3 == 0 ? 1 : 0) : t < 0.7f ? (i % 2 == 0 ? 1 : 2) : (i % 2 == 0 ? 3 : 2);
                Veins.Add(OreNode.Create(root, map.Ground(W(c.x, c.y)), VeinKinds[kind], 100 + k++, (float)rng.NextDouble() * 360f));
            }
            // vozíky, bedny a lucerny podél dna, štola na konci rokle
            for (int i = 0; i < 5; i++)
            {
                float t = 0.3f + i * 0.15f;
                Vector2 c = RavineA + ab * t + side * ((i % 2 == 0 ? -1f : 1f) * 2.5f);
                Props.Place(i % 2 == 0 ? "mine_cart" : "crate", statics, map.Ground(W(c.x, c.y)), Mathf.Atan2(dir.x, dir.y) * Mathf.Rad2Deg + i * 20f, 1f, Color.white, 0.45f, 1f);
                VillageBuilder.AddLight(root, map.Ground(W(c.x, c.y)) + Vector3.up * 2.2f, new Color(1f, 0.7f, 0.35f), 9f, 1.3f);
            }
            Vector2 endP = RavineB - dir * 3.5f;
            Props.Place("mine_entrance", statics, map.Ground(W(endP.x, endP.y)), Mathf.Atan2(-dir.x, -dir.y) * Mathf.Rad2Deg, 1.1f, Color.white, 3.5f, 5f);
            for (int i = 0; i < 12; i++)
            {
                float t = (float)rng.NextDouble() * 0.9f + 0.05f, sgn = rng.NextDouble() < 0.5 ? 1f : -1f;
                Vector2 c = RavineA + ab * t + side * sgn * (RavineWallW + 2f + (float)rng.NextDouble() * 6f);
                Props.Place("sand_rock", statics, map.Ground(W(c.x, c.y)), (float)rng.NextDouble() * 360f, 1.2f + (float)rng.NextDouble(), Color.white, 1.4f, 3f);
            }
        }

        // ------------------------------------------------------------------ pohřebiště kolosů
        static void BossLair(Transform statics, Transform root, WorldMap map, System.Random rng)
        {
            Vector3 c = W(BossLocal.x, BossLocal.y);
            Props.Place("ruin_head", statics, map.Ground(c + new Vector3(-24f, 0, 14f)), 140f, 1.6f, Color.white, 3.2f, 4f);
            Props.Place("ruin_hand", statics, map.Ground(c + new Vector3(26f, 0, 12f)), -30f, 1.8f, Color.white, 1.5f, 4f);
            Props.Place("ruin_hand", statics, map.Ground(c + new Vector3(-18f, 0, -24f)), 200f, 1.3f, Color.white, 1.2f, 3f);
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI / 4f + 0.2f;
                if (i == 6) continue;   // průchod od jihu
                Props.Place("obelisk", statics, map.Ground(c + new Vector3(Mathf.Cos(a) * (BossBasin - 4f), 0, Mathf.Sin(a) * (BossBasin - 4f))), i * 45f, 1f, Color.white, 0.9f, 4f);
            }
            for (int i = 0; i < 10; i++)
            {
                float a = (float)rng.NextDouble() * Mathf.PI * 2f, r = BossBasin + 2f + (float)rng.NextDouble() * 10f;
                if (Mathf.Abs(Mathf.DeltaAngle(a * Mathf.Rad2Deg, 270f)) < 25f) continue;
                Props.Place("sand_rock", statics, map.Ground(c + new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r)), (float)rng.NextDouble() * 360f, 1.2f + (float)rng.NextDouble(), Color.white, 1.5f, 3f);
            }
            VillageBuilder.AddLight(root, c + Vector3.up * 6f, new Color(0.5f, 0.85f, 1f), 26f, 1.4f);
        }
    }

    /// <summary>Loďka na vodě: jemné houpání a naklánění (každá jinak).</summary>
    public class Bobber : MonoBehaviour
    {
        Vector3 basePos; Quaternion baseRot; float seed, amp;
        void Start()
        {
            basePos = transform.position; baseRot = transform.rotation;
            seed = (basePos.x * 0.37f + basePos.z * 0.11f) % 10f;
            amp = name.StartsWith("ship") ? 0.5f : 1f;
        }
        void Update()
        {
            float t = Time.time;
            transform.position = basePos + Vector3.up * Mathf.Sin(t * 0.9f + seed) * 0.08f * amp;
            transform.rotation = baseRot * Quaternion.Euler(Mathf.Sin(t * 0.7f + seed) * 2f * amp, 0, Mathf.Sin(t * 0.9f + seed * 1.3f) * 3f * amp);
        }
    }
}
