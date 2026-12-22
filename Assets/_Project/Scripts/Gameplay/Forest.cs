using UnityEngine;

namespace M2
{
    /// <summary>
    /// v0.29.0 (L2): Les šepotů – 8. mapa (Lv 60–75), 800 × 800 m. Cestuje se Teleportérem od levelu 60.
    /// Na jihu bezpečné tábořiště (Teleportér, hajný, bylinkářka, nástěnka), čtyři pásma kolem obřího Stromu duší uprostřed
    /// (vchod do dungeonu <see cref="SoulTree"/>). Zbytek mapy je hustý prales bez monster. Mezi stromy stojí spící Živé stromy,
    /// které vypadají jako ostatní a probudí se, když hráč projde blízko (<see cref="Monster.asleep"/>).
    /// </summary>
    public static class Forest
    {
        public const int MapIndex = 7;
        public const int MinLevel = 60;
        public const float WaterLevel = -4.6f;
        public static Vector3 Origin => new Vector3(MapIndex * WorldMap.MapSpacing, 0, 0);

        public static readonly Vector3 CampLocal = new Vector3(0, 0, -285f);
        public const float CampRadius = 20f;
        public static readonly Vector3 TeleporterLocal = new Vector3(-7f, 0, -289f);
        /// <summary>Strom duší: střed kmene. Vchod je na jižní straně (viz DungeonGate).</summary>
        public static readonly Vector3 TreeLocal = new Vector3(0, 0, 34f);

        // pásma: střed a poloměr
        public static readonly Vector2 EdgeC = new Vector2(0, -172f), GroveC = new Vector2(-190f, -20f), MarshC = new Vector2(192f, 12f), RootC = new Vector2(0, 208f);
        public const float EdgeR = 88f, GroveR = 98f, MarshR = 98f, RootR = 106f;

        public static WorldMap.Zone[] Zones() => new[]
        {
            new WorldMap.Zone { name = Loc.T("Šeptající okraj"), center = EdgeC, radius = EdgeR, mobs = new[] { "wood_wolf", "wood_wolf", "wood_sprout", "wood_ghost" }, metin = "metin_whisper", groups = 15, metins = 2 },
            new WorldMap.Zone { name = Loc.T("Houbový palouk"), center = GroveC, radius = GroveR, mobs = new[] { "wood_sporeling", "wood_boar", "wood_wisp" }, metin = "metin_whisper", groups = 16, metins = 2 },
            new WorldMap.Zone { name = Loc.T("Mlžný mokřad"), center = MarshC, radius = MarshR, mobs = new[] { "wood_wisp", "wood_drowned", "wood_drowned", "wood_treant" }, metin = "metin_roots", groups = 16, metins = 2 },
            new WorldMap.Zone { name = Loc.T("Kořenový hvozd"), center = RootC, radius = RootR, mobs = new[] { "wood_bear", "wood_treant", "wood_banshee", "wood_elder" }, metin = "metin_roots", groups = 17, metins = 3 },
        };

        public static bool On(Vector3 world) => WorldMap.At(world)?.index == MapIndex;
        public static bool InCamp(Vector3 local) => new Vector2(local.x - CampLocal.x, local.z - CampLocal.z).sqrMagnitude < CampRadius * CampRadius;

        // ------------------------------------------------------------------ terén
        static readonly Vector2[][] Paths =
        {
            new[] { new Vector2(0, -290f), new Vector2(6f, -240f), new Vector2(-8f, -190f), new Vector2(7f, -130f), new Vector2(0, -78f), new Vector2(0, -40f), new Vector2(0, 14f) },
            new[] { new Vector2(-62f, 10f), new Vector2(-110f, 2f), new Vector2(-150f, -28f), new Vector2(-200f, -14f), new Vector2(-246f, -38f) },
            new[] { new Vector2(62f, 24f), new Vector2(112f, 34f), new Vector2(150f, 4f), new Vector2(198f, 22f), new Vector2(248f, 0f) },
            new[] { new Vector2(6f, 104f), new Vector2(-10f, 150f), new Vector2(12f, 200f), new Vector2(-4f, 262f) },
        };
        public const float RingR = 66f;

        static float Seg(float x, float z, Vector2 a, Vector2 b)
        {
            Vector2 p = new Vector2(x, z), ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
            return (p - (a + ab * t)).magnitude;
        }

        public static float PathDistance(float x, float z)
        {
            float best = 9999f;
            float wx = x + (Mathf.PerlinNoise(x * 0.04f + 3f, z * 0.04f + 7f) - 0.5f) * 7f, wz = z + (Mathf.PerlinNoise(x * 0.04f + 13f, z * 0.04f + 27f) - 0.5f) * 7f;
            foreach (var p in Paths) for (int i = 0; i < p.Length - 1; i++) best = Mathf.Min(best, Seg(wx, wz, p[i], p[i + 1]));
            // okruh kolem Stromu duší
            float r = Mathf.Sqrt((wx - TreeLocal.x) * (wx - TreeLocal.x) + (wz - TreeLocal.z) * (wz - TreeLocal.z));
            return Mathf.Min(best, Mathf.Abs(r - RingR));
        }

        static float Soft(float a, float b, float v) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, v));

        public static float Height(WorldMap map, float x, float z)
        {
            float hills = Mathf.PerlinNoise(x * 0.01f + 63.1f, z * 0.01f + 17.7f) * 13f + Mathf.PerlinNoise(x * 0.034f + 8.7f, z * 0.034f + 2.4f) * 3.6f
                        + Mathf.PerlinNoise(x * 0.12f + 1.5f, z * 0.12f + 6.9f) * 0.5f - 6.5f;
            hills = Mathf.Max(hills, -2.6f + hills * 0.15f);   // mimo mokřad žádná jezera
            // Mlžný mokřad: rovina kousek nad hladinou s tůněmi
            float dm = Mathf.Sqrt((x - MarshC.x) * (x - MarshC.x) + (z - MarshC.y) * (z - MarshC.y));
            float marsh = 1f - Soft(MarshR - 24f, MarshR + 26f, dm);
            if (marsh > 0f)
            {
                float pool = Mathf.PerlinNoise(x * 0.055f + 41f, z * 0.055f + 23f);
                float mh = WaterLevel + 0.75f + (Mathf.PerlinNoise(x * 0.09f, z * 0.09f) - 0.4f) * 0.9f - Soft(0.55f, 0.66f, pool) * 3.4f;
                hills = Mathf.Lerp(hills, mh, marsh);
            }
            float p = PathDistance(x, z);
            float onPath = Mathf.Max(hills * 0.45f, WaterLevel + 0.7f);
            float n = Mathf.Lerp(onPath, hills, Soft(3f, 13f, p));
            // rovina kolem Stromu duší a tábořiště
            float dt = Mathf.Sqrt((x - TreeLocal.x) * (x - TreeLocal.x) + (z - TreeLocal.z) * (z - TreeLocal.z));
            n = Mathf.Lerp(1.2f, n, Soft(44f, 78f, dt));
            float dc = Mathf.Sqrt((x - CampLocal.x) * (x - CampLocal.x) + (z - CampLocal.z) * (z - CampLocal.z));
            n = Mathf.Lerp(0.6f, n, Soft(17f, 38f, dc));
            float edge = Mathf.Max(Mathf.Abs(x), Mathf.Abs(z));
            float m = Mathf.InverseLerp(map.half - 60f, map.half - 5f, edge);
            return n + m * m * 48f * (0.7f + 0.6f * Mathf.PerlinNoise(x * 0.03f, z * 0.03f));
        }

        public static Color GroundColor(WorldMap map, float lx, float lz, float h, float noise, float pathA)
        {
            Color moss = Color.Lerp(new Color(0.17f, 0.3f, 0.15f), new Color(0.26f, 0.4f, 0.18f), noise);
            Color litter = Color.Lerp(new Color(0.29f, 0.24f, 0.15f), new Color(0.38f, 0.31f, 0.19f), noise);   // jehličí a listí
            Color dirt = Color.Lerp(new Color(0.36f, 0.29f, 0.2f), new Color(0.46f, 0.37f, 0.26f), noise);
            Color mud = Color.Lerp(new Color(0.2f, 0.2f, 0.13f), new Color(0.28f, 0.29f, 0.17f), noise);
            Color c = Color.Lerp(moss, litter, Mathf.InverseLerp(0.42f, 0.68f, Mathf.PerlinNoise(lx * 0.03f + 12f, lz * 0.03f + 55f)));
            // houbový palouk do fialova, kořenový hvozd tmavší
            float dg = new Vector2(lx - GroveC.x, lz - GroveC.y).magnitude, dr = new Vector2(lx - RootC.x, lz - RootC.y).magnitude, dm = new Vector2(lx - MarshC.x, lz - MarshC.y).magnitude;
            c = Color.Lerp(c, Color.Lerp(new Color(0.27f, 0.3f, 0.3f), new Color(0.36f, 0.36f, 0.38f), noise), Mathf.InverseLerp(GroveR + 8f, GroveR - 30f, dg) * 0.6f);
            c = Color.Lerp(c, c * 0.72f, Mathf.InverseLerp(RootR + 8f, RootR - 30f, dr));
            c = Color.Lerp(c, mud, Mathf.InverseLerp(MarshR + 14f, MarshR - 20f, dm) * 0.85f);
            c = Color.Lerp(c, dirt, pathA * 0.9f);
            // kolem Stromu duší tyrkysový nádech země
            float dt = new Vector2(lx - TreeLocal.x, lz - TreeLocal.z).magnitude;
            c = Color.Lerp(c, new Color(0.2f, 0.42f, 0.38f), Mathf.InverseLerp(56f, 14f, dt) * 0.55f);
            c = Color.Lerp(c, Color.Lerp(new Color(0.33f, 0.34f, 0.32f), new Color(0.44f, 0.45f, 0.42f), noise), Mathf.InverseLerp(13f, 26f, h));
            c.a = 1f;
            return c;
        }

        // ------------------------------------------------------------------ stavba
        static readonly Color[] Leaves = { new Color(0.2f, 0.38f, 0.2f), new Color(0.25f, 0.42f, 0.19f), new Color(0.17f, 0.34f, 0.24f), new Color(0.3f, 0.4f, 0.17f) };
        public static Color LeafColor(int seed) => Leaves[(seed & 0x7fffffff) % Leaves.Length];
        public static readonly Color SoulLeaf = new Color(0.2f, 0.46f, 0.38f), Spirit = new Color(0.45f, 1f, 0.86f);

        public static System.Collections.IEnumerator Build(Transform parent, World w, WorldMap map)
        {
            var root = new GameObject("WhisperForest").transform; root.SetParent(parent, false);
            var statics = new GameObject("ForestStatic").transform; statics.SetParent(root, false);
            Vector3 o = map.origin;
            Vector3 G(float x, float z) => map.Ground(o + new Vector3(x, 0, z));

            yield return null;
            Camp(root, statics, w, G);
            yield return null;
            Props.Place("soul_tree", statics, G(TreeLocal.x, TreeLocal.z) - Vector3.up * 0.5f, 180f, 1f, SoulLeaf, 9.4f, 34f);
            // kořeny Stromu duší: zábrany, ať se jimi neprochází
            yield return null;
            for (int i = 0; i < 13; i++)
            {
                float a = 2f * Mathf.PI * i / 13f;
                var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                if (d.z < -0.93f) continue;   // volný vchod na jihu
                var go = new GameObject("root"); go.transform.SetParent(statics, false);
                go.transform.position = G(TreeLocal.x + d.x * 13.5f, TreeLocal.z + d.z * 13.5f) + Vector3.up * 1.2f;
                go.transform.rotation = Quaternion.LookRotation(d) * Quaternion.Euler(24f, 0, 0);
                go.AddComponent<BoxCollider>().size = new Vector3(3f, 3.4f, 9f);
            }
            VillageBuilder.AddLight(root, G(0, 12f) + Vector3.up * 3.5f, Spirit, 24f, 3.2f);
            VillageBuilder.AddLight(root, G(20f, 36f) + Vector3.up * 6f, Spirit, 22f, 2.2f);
            VillageBuilder.AddLight(root, G(-20f, 36f) + Vector3.up * 6f, Spirit, 22f, 2.2f);
            yield return null;
            yield return Nature(root, statics, map);

            yield return null;
            var water = Res.Prim(PrimitiveType.Plane, root, o + new Vector3(0, map.waterLevel, 0), new Vector3(80f, 1f, 80f),
                Water.Material(new Color(0.26f, 0.42f, 0.34f, 0.5f), new Color(0.06f, 0.14f, 0.12f, 0.94f), new Color(0.5f, 0.66f, 0.6f)));
            water.name = "Water Forest";
            WaterReflection.Register(water);
            yield return MeshMerge.Steps(statics);
            StaticBatchingUtility.Combine(statics.gameObject);
        }

        /// <summary>Tábořiště na jižním okraji: platforma Teleportéra, dva srubky, oheň, nástěnka a tři NPC.</summary>
        static void Camp(Transform root, Transform s, World w, System.Func<float, float, Vector3> G)
        {
            Vector3 tc = G(TeleporterLocal.x, TeleporterLocal.z);
            float top = 0f;
            var dais = Props.Place("tele_dais", s, tc - Vector3.up * 0.04f, 22.5f, 0.8f, Color.white);
            if (dais != null) { top = 0.15f; Props.Box(dais, new Vector3(0, 0.1f, 0), new Vector3(8.2f, 0.2f, 8.2f)); }
            for (int k = 0; k < 6; k++)
            {
                float a = (k * 60f + 30f) * Mathf.Deg2Rad;
                Props.Place("tele_stone", s, G(TeleporterLocal.x + Mathf.Cos(a) * 4.7f, TeleporterLocal.z + Mathf.Sin(a) * 4.7f), -a * Mathf.Rad2Deg - 90f, 0.9f, Color.white, 0.3f, 1.4f);
            }
            w.npcs.Add(Npc.Create(root, NpcKind.Teleporter, Loc.T("Teleportér"), tc + Vector3.up * top, 10f, new Color(0.25f, 0.3f, 0.6f), null, "npc_teleporter"));

            var guard = Npc.Create(root, NpcKind.Guard, Loc.T("Hajný Borek"), G(4.5f, -279f), 190f, new Color(0.25f, 0.36f, 0.2f), null, "npc_soden_guard");
            guard.rig.SetEquipment(null, 0, null, 0, null, null);
            HumanoidRig.PrimitiveBow(guard.rig.BowMount, Res.Lit(new Color(0.42f, 0.28f, 0.15f)), new Color(0.42f, 0.28f, 0.15f));
            w.npcs.Add(guard);
            w.npcs.Add(Npc.Create(root, NpcKind.GeneralStore, Loc.T("Bylinkářka Vesna"), G(9.5f, -286f), 270f, new Color(0.36f, 0.5f, 0.3f),
                new[] { "red_potion_l", "blue_potion_l", "green_potion_l", "purple_potion_l", "town_scroll", "blessing_scroll", "amber_bracelet", "amber_necklace", "amber_earrings" }, "npc_general_store"));
            w.npcs.Add(Npc.CreateBoard(root, G(-3.5f, -275f), 170f));

            VillageBuilder.House(s, G(14.5f, -289f), 270f, new Color(0.24f, 0.34f, 0.2f), 5f, 4.2f);
            VillageBuilder.House(s, G(10f, -299f), 330f, new Color(0.24f, 0.34f, 0.2f), 4.4f, 4f);
            // oheň s kmeny na sezení
            var f = G(1.5f, -287.5f);
            for (int k = 0; k < 8; k++)
            {
                float a = k * 45f * Mathf.Deg2Rad;
                Res.Prim(PrimitiveType.Sphere, s, f + new Vector3(Mathf.Cos(a) * 0.75f, 0.08f, Mathf.Sin(a) * 0.75f), new Vector3(0.34f, 0.26f, 0.34f), new Color(0.4f, 0.4f, 0.38f));
            }
            for (int k = 0; k < 4; k++)
            {
                var lg = Res.Prim(PrimitiveType.Cylinder, s, f + Vector3.up * 0.2f, new Vector3(0.13f, 0.5f, 0.13f), new Color(0.3f, 0.2f, 0.12f)).transform;
                lg.rotation = Quaternion.Euler(0, k * 45f, 74f);
            }
            Res.MeshObj("flame", Res.Cone(), root, f + Vector3.up * 0.1f, new Vector3(0.55f, 0.95f, 0.55f), Res.Emissive(new Color(1f, 0.5f, 0.15f), 2.4f));
            Res.MeshObj("flameIn", Res.Cone(), root, f + Vector3.up * 0.1f, new Vector3(0.3f, 0.65f, 0.3f), Res.Emissive(new Color(1f, 0.85f, 0.4f), 2.6f));
            VillageBuilder.AddLight(root, f + Vector3.up * 1.3f, new Color(1f, 0.6f, 0.3f), 15f, 2.6f);
            Atmosphere.AddFire(f + Vector3.up * 0.7f, new Color(1f, 0.6f, 0.25f), MapIndex);
            for (int k = 0; k < 3; k++)
            {
                float a = (200f + k * 70f) * Mathf.Deg2Rad;
                var lg = Res.Prim(PrimitiveType.Cylinder, s, f + new Vector3(Mathf.Cos(a) * 2.3f, 0.24f, Mathf.Sin(a) * 2.3f), new Vector3(0.46f, 0.8f, 0.46f), new Color(0.36f, 0.25f, 0.15f), true).transform;
                lg.rotation = Quaternion.Euler(0, -a * Mathf.Rad2Deg + 90f, 0) * Quaternion.Euler(0, 0, 90f);
            }
            foreach (var p in new[] { new Vector2(6f, -266f), new Vector2(-6f, -267f), new Vector2(-13f, -281f) })
            {
                Props.Place("wisp_lamp", s, G(p.x, p.y), p.x > 0 ? 180f : 0f, 1.1f, Color.white, 0.15f, 2.4f);
                VillageBuilder.AddLight(root, G(p.x, p.y) + Vector3.up * 2.4f, Spirit, 9f, 1.6f);
            }
        }

        static System.Collections.IEnumerator Nature(Transform root, Transform s, WorldMap map)
        {
            var rng = new System.Random(7070);
            float R() => (float)rng.NextDouble();
            Vector3 o = map.origin;
            float lim = map.half - 12f;
            float TreeD(float x, float z) => Mathf.Sqrt((x - TreeLocal.x) * (x - TreeLocal.x) + (z - TreeLocal.z) * (z - TreeLocal.z));
            float CampD(float x, float z) => Mathf.Sqrt((x - CampLocal.x) * (x - CampLocal.x) + (z - CampLocal.z) * (z - CampLocal.z));
            var herbs = Gather.Points(Gather.Find("glowcaps").Value);   // u šepotek nic nestojí
            bool Herb(float x, float z) { foreach (var h in herbs) if ((h.x - o.x - x) * (h.x - o.x - x) + (h.z - o.z - z) * (h.z - o.z - z) < 25f) return true; return false; }
            bool Free(float x, float z, float gap) => !Herb(x, z) && map.PathDistance(x, z) >= gap && TreeD(x, z) > 34f + gap && CampD(x, z) > CampRadius + 1f + gap * 0.4f && map.Height(o.x + x, o.z + z) > map.waterLevel + 0.25f;
            float In(float x, float z, Vector2 c, float r) => Mathf.InverseLerp(r + 6f, r - 24f, new Vector2(x - c.x, z - c.y).magnitude);

            // obří prastaré stromy: řidší v pásmech (dá se bojovat), husté mimo ně
            var giants = new System.Collections.Generic.List<Vector2>();
            for (int i = 0; i < 6000 && giants.Count < 300; i++)
            {
                if ((i & 31) == 31) yield return null;
                float x = (R() * 2 - 1) * lim, z = (R() * 2 - 1) * lim;
                if (!Free(x, z, 7f)) continue;
                bool pocket = map.InAnyPocket(x, z);
                if (pocket && R() > 0.3f) continue;
                float min = pocket ? 21f : 13f; bool ok = true;
                foreach (var g in giants) if ((g - new Vector2(x, z)).sqrMagnitude < min * min) { ok = false; break; }
                if (!ok) continue;
                giants.Add(new Vector2(x, z));
                float sc = 0.85f + R() * 0.5f;
                Props.Place(rng.Next(2) == 0 ? "forest_giant_a" : "forest_giant_b", s, map.Ground(o + new Vector3(x, 0, z)) - Vector3.up * 0.25f, R() * 360f, new Vector3(sc, sc * (0.85f + R() * 0.3f), sc), LeafColor(rng.Next(99)), 1.55f * sc, 12f);
            }
            // obyčejné pokroucené stromy a pařezy – přesně takhle vypadají i spící Živé stromy
            for (int i = 0, n = 0; i < 6000 && n < 330; i++)
            {
                if ((i & 31) == 31) yield return null;
                float x = (R() * 2 - 1) * lim, z = (R() * 2 - 1) * lim;
                if (!Free(x, z, 4.5f)) continue;
                n++;
                bool stump = R() < 0.3f;
                float sc = stump ? 0.8f + R() * 0.5f : 0.9f + R() * 0.55f;
                Props.Place(stump ? "forest_stump" : "forest_sleeper", s, map.Ground(o + new Vector3(x, 0, z)), R() * 360f, sc, LeafColor(rng.Next(99)), 0.42f * sc, 2.4f);
            }
            // svítící houby: hlavně na palouku, jinak u kořenů
            int glow = 0;
            for (int i = 0, n = 0; i < 5000 && n < 330; i++)
            {
                if ((i & 31) == 31) yield return null;
                float x = (R() * 2 - 1) * lim, z = (R() * 2 - 1) * lim;
                float grove = In(x, z, GroveC, GroveR);
                if (R() > 0.12f + grove * 0.88f || !Free(x, z, 2.5f)) continue;
                n++;
                Vector3 p = map.Ground(o + new Vector3(x, 0, z));
                float q = R();
                if (grove > 0.4f && q < 0.09f && Free(x, z, 6f)) { Props.Place("shroom_c", s, p, R() * 360f, 0.7f + R() * 0.6f, Color.white, 0.7f, 4f); if (glow++ < 12) VillageBuilder.AddLight(root, p + Vector3.up * 3f, new Color(1f, 0.75f, 0.45f), 13f, 1.9f); }
                else if (grove > 0.15f && q < 0.4f) { Props.Place("shroom_b", s, p, R() * 360f, 0.7f + R() * 0.6f, Color.white, 0.3f, 1.8f); if (glow++ < 12) VillageBuilder.AddLight(root, p + Vector3.up * 1.6f, new Color(0.6f, 1f, 0.88f), 10f, 1.7f); }
                else Props.Place("shroom_a", s, p, R() * 360f, 0.7f + R() * 0.8f, Color.white);
            }
            // kapradí a kořenové oblouky
            for (int i = 0, n = 0; i < 4000 && n < 620; i++)
            {
                if ((i & 31) == 31) yield return null;
                float x = (R() * 2 - 1) * lim, z = (R() * 2 - 1) * lim;
                if (!Free(x, z, 2.6f)) continue;
                n++;
                Props.Place("forest_fern", s, map.Ground(o + new Vector3(x, 0, z)), R() * 360f, 0.7f + R() * 0.9f, LeafColor(rng.Next(99)) * 1.15f);
            }
            for (int i = 0, n = 0; i < 800 && n < 26; i++)
            {
                if ((i & 31) == 31) yield return null;
                float a = R() * Mathf.PI * 2f, r = Mathf.Sqrt(R()) * (RootR - 8f);
                var c = n < 18 ? RootC : EdgeC;
                float x = c.x + Mathf.Cos(a) * r, z = c.y + Mathf.Sin(a) * r;
                if (!Free(x, z, 7f)) continue;
                n++;
                var p = map.Ground(o + new Vector3(x, 0, z));
                float yaw = R() * 360f, sc = 0.8f + R() * 0.7f;
                Props.Place("root_arch", s, p - Vector3.up * 0.6f, yaw, sc, Color.white);
                foreach (int side in new[] { -1, 1 })
                {
                    var go = new GameObject("archFoot"); go.transform.SetParent(s, false);
                    go.transform.position = map.Ground(p + Quaternion.Euler(0, yaw, 0) * new Vector3(4.4f * sc * side, 0, 0)) + Vector3.up;
                    var cc = go.AddComponent<CapsuleCollider>(); cc.radius = 0.7f * sc; cc.height = 3f;
                }
            }
            // balvany s mechem
            for (int i = 0; i < 260; i++)
            {
                if ((i & 31) == 31) yield return null;
                float x = (R() * 2 - 1) * lim, z = (R() * 2 - 1) * lim;
                if (!Free(x, z, 4f)) continue;
                float sc = 0.5f + R() * 1.7f;
                Props.Place(rng.Next(2) == 0 ? "rock_a" : "rock_b", s, map.Ground(o + new Vector3(x, 0, z)) - Vector3.up * 0.1f, R() * 360f, sc, Color.Lerp(new Color(0.36f, 0.38f, 0.35f), new Color(0.3f, 0.42f, 0.24f), R() * 0.7f), sc > 1f ? 0.6f * sc : 0f, sc);
            }
            // lucerny s bludičkami podél cest
            int lamp = 0;
            foreach (var path in Paths)
                for (int i = 1; i < path.Length; i++)
                {
                    Vector2 dir = (path[i] - path[i - 1]).normalized, side = new Vector2(-dir.y, dir.x) * (i % 2 == 0 ? 1f : -1f);
                    for (float gap = 3.4f; gap < 9f; gap += 0.6f)
                    {
                        var q = path[i] - dir * 6f + side * gap;
                        float pd = map.PathDistance(q.x, q.y);
                        if (pd < 2.8f || pd > 6f || TreeD(q.x, q.y) < 22f || CampD(q.x, q.y) < CampRadius || map.Height(o.x + q.x, o.z + q.y) < map.waterLevel + 0.2f) continue;
                        var p = map.Ground(o + new Vector3(q.x, 0, q.y));
                        Props.Place("wisp_lamp", s, p, Mathf.Atan2(side.y, -side.x) * Mathf.Rad2Deg, 1f, Color.white, 0.15f, 2.4f);
                        if (lamp++ < 18) VillageBuilder.AddLight(root, p + Vector3.up * 2.3f, Spirit, 11f, 1.7f);
                        break;
                    }
                }
        }
    }
}
