using UnityEngine;

namespace M2
{
    /// <summary>
    /// Vesnice Bakra (2. mapa říše Jinno): čtvercová kamenná hradba se 4 branami a věžemi v rozích,
    /// pískovcové domy s modrými a žlutými střechami, vícepatrová pagoda uprostřed, NPC.
    /// Okolí: suchá step s terasami, skalní pilíře, řídké podzimní stromy, doupě Bestiálního kapitána.
    /// </summary>
    public static class BakraBuilder
    {
        public static readonly Vector3 BoardLocal = new Vector3(7.5f, 0, 7.5f);   // v0.20.0 (Q8); v0.21.0: mimo ulice, v rohu náměstí u pagody
        static readonly Color sandstone = new Color(0.86f, 0.76f, 0.58f);
        static readonly Color wallStone = new Color(0.62f, 0.56f, 0.48f);
        static readonly Color wallDark = new Color(0.45f, 0.4f, 0.35f);
        static readonly Color roofBlue = new Color(0.2f, 0.32f, 0.55f);
        static readonly Color roofYellow = new Color(0.78f, 0.6f, 0.18f);
        static readonly Color red = new Color(0.6f, 0.16f, 0.1f);
        static readonly Color wood = new Color(0.4f, 0.26f, 0.15f);

        public static System.Collections.IEnumerator Build(Transform parent, World w, WorldMap map)
        {
            var root = new GameObject("Village Soden").transform;
            root.SetParent(parent, false);
            var statics = new GameObject("Static").transform;
            statics.SetParent(root, false);
            Vector3 o = map.origin;
            Vector3 G(float x, float z) => map.Ground(o + new Vector3(x, 0, z));

            // domy ve čtyřech čtvrtích (dveře k nejbližší ulici)
            int k = 0;
            yield return null;
            for (int qx = -1; qx <= 1; qx += 2)
                for (int qz = -1; qz <= 1; qz += 2)
                {
                    VillageBuilder.House(statics, G(qx * 30f, qz * 17f), qz > 0 ? 180f : 0f, (k++ % 2 == 0) ? roofBlue : roofYellow, 6f, 5f);
                    VillageBuilder.House(statics, G(qx * 17f, qz * 31f), qx > 0 ? 270f : 90f, (k++ % 2 == 0) ? roofYellow : roofBlue, 5.5f, 5f);
                    VillageBuilder.House(statics, G(qx * 32f, qz * 33f), qx > 0 ? 270f : 90f, (k++ % 3 == 0) ? roofYellow : roofBlue, 6.5f, 5.5f);
                }
            yield return null;
            Pagoda(statics, G(0, 0));
            yield return null;
            Wall(statics, root, map);

            // lucerny podél hlavních ulic
            yield return null;
            for (int i = 0; i < 8; i++)
            {
                float a = (i * 45f + 22.5f) * Mathf.Deg2Rad;
                VillageBuilder.Lantern(statics, root, G(Mathf.Sin(a) * 14f, Mathf.Cos(a) * 14f), i % 2 == 0);
            }
            // kovárna
            Vector3 forge = G(-14f, -11f);
            yield return null;
            VillageBuilder.Forge(statics, forge, 43f, wallDark);   // v0.21.0 (G2)
            // kovadlina před kovářem (model z Blenderu), vedle sud s vodou na kalení
            if (Props.Place("anvil", statics, map.Ground(forge + new Vector3(1.95f, 0, 2.45f)), 120f, 1.1f, Color.white, 0.35f, 1f) == null)
                Res.Prim(PrimitiveType.Cube, statics, forge + new Vector3(2.2f, 0.45f, -0.8f), new Vector3(0.9f, 0.9f, 0.5f), new Color(0.2f, 0.2f, 0.22f), true);
            yield return null;
            Props.Place("barrel", statics, map.Ground(forge + new Vector3(2.3f, 0, -0.8f)), 0f, 1f, Color.white, 0.32f, 1f);
            VillageBuilder.AddLight(root, forge + Vector3.up * 1.6f, new Color(1f, 0.5f, 0.2f), 9f, 2.5f);
            // stánky s plachtami
            // v0.11: stánky natočené stejně jako obchodník a postavené těsně za ním (pult mu kryje záda)
            void StallBehind(float x, float z, float yaw, Color cloth)
            {
                Vector3 fwd = Quaternion.Euler(0, yaw, 0) * Vector3.forward;
                Canopy(statics, G(x - fwd.x * 1.5f, z - fwd.z * 1.5f), cloth, yaw);
            }
            yield return null;
            StallBehind(11.5f, -9.5f, 300f, roofYellow);
            yield return null;
            StallBehind(11.5f, 9.5f, 240f, roofBlue);
            yield return null;
            StallBehind(-11.5f, 9.5f, 120f, red);

            // NPC
            yield return null;
            var smith = Npc.Create(root, NpcKind.Blacksmith, Loc.T("Kovář ze Sodenu"), forge + new Vector3(1.5f, 0, 1.6f), 30f, new Color(0.45f, 0.3f, 0.2f), null, "npc_soden_blacksmith");
            smith.anvilTop = map.Ground(forge + new Vector3(1.95f, 0, 2.45f)) + Vector3.up * 0.9f;   // v0.21.0 (G2)
            yield return null;
            w.npcs.Add(smith);
            yield return null;
            w.npcs.Add(Npc.Create(root, NpcKind.WeaponShop, Loc.T("Zbrojmistr"), G(11.5f, -9.5f), 300f, new Color(0.55f, 0.35f, 0.12f),
                new[] { "broad_sword", "silver_sword", "full_moon_sword", "battle_sword", "justice_sword", "round_shield", "lion_shield", "peacock_fan", "jade_bell", "phoenix_fan", "thunder_bell", "heaven_fan", "wide_dagger", "moon_dagger", "shadow_dagger", "viper_dagger", "battle_bow", "horn_bow", "crow_bow", "eagle_bow" }, "npc_soden_weapon_master"));
            yield return null;
            w.npcs.Add(Npc.Create(root, NpcKind.ArmorShop, Loc.T("Zbrojíř ze Sodenu"), G(11.5f, 9.5f), 240f, new Color(0.2f, 0.3f, 0.55f),
                new[] { "battle_plate", "tiger_plate", "lion_plate", "iron_helmet", "horned_helmet", "iron_shoes", "steel_shoes" }, "npc_soden_armorer"));
            yield return null;
            w.npcs.Add(Npc.Create(root, NpcKind.GeneralStore, Loc.T("Kupkyně"), G(-11.5f, 9.5f), 120f, new Color(0.6f, 0.45f, 0.55f),
                new[] { "red_potion_m", "red_potion_l", "blue_potion_m", "blue_potion_l", "green_potion_s", "green_potion_m", "green_potion_l", "purple_potion_s", "purple_potion_m", "purple_potion_l", "town_scroll", "blessing_scroll", "copper_bracelet", "copper_necklace", "copper_earrings", "silver_bracelet", "silver_necklace", "silver_earrings" }, "npc_soden_merchant"));
            yield return null;
            w.npcs.Add(Npc.Create(root, NpcKind.Guard, Loc.T("Strážce Sodenu"), G(-5f, -40f), 0f, new Color(0.2f, 0.28f, 0.5f), null, "npc_soden_guard"));
            yield return null;
            w.npcs.Add(Npc.Create(root, NpcKind.Guard, Loc.T("Strážce Sodenu"), G(5f, 40f), 180f, new Color(0.2f, 0.28f, 0.5f), null, "npc_soden_guard"));
            yield return null;
            w.npcs.Add(Npc.Create(root, NpcKind.Teleporter, Loc.T("Teleportér"), G(6f, -20f), 330f, new Color(0.25f, 0.3f, 0.6f), null, "npc_teleporter"));
            yield return null;
            w.npcs.Add(Npc.Create(root, NpcKind.SkillTeacher, Loc.T("Mistr dovedností"), G(-6f, 19f), 150f, new Color(0.55f, 0.45f, 0.2f), null, "npc_skill_master"));
            yield return null;
            w.npcs.Add(Npc.Create(root, NpcKind.OldWoman, Loc.T("Stařenka"), G(6f, 19f), 210f, new Color(0.35f, 0.3f, 0.4f), null, "npc_old_woman"));
            // Skladník (stejné jméno jako v Reece → stejný model)
            yield return null;
            VillageBuilder.StoreCrates(statics, map, new Vector3(-6f, 0, -20f), 17f);
            yield return null;
            w.npcs.Add(Npc.Create(root, NpcKind.Storekeeper, Loc.T("Skladník"), G(-6f, -20f), 17f, new Color(0.4f, 0.32f, 0.22f), null, "npc_storekeeper"));
            yield return null;
            w.npcs.Add(Npc.Create(root, NpcKind.Villager, Loc.T("Obyvatel Sodenu"), G(-4f, -9f), 160f, new Color(0.6f, 0.55f, 0.35f), null, "npc_soden_resident"));
            yield return null;
            w.npcs.Add(Npc.CreateBoard(root, G(BoardLocal.x, BoardLocal.z), 225f));   // v0.20.0 (Q8): nástěnka s denním úkolem

            yield return null;
            yield return Nature(statics, map);
            yield return null;
            var water = Res.Prim(PrimitiveType.Plane, root, o + new Vector3(0, map.waterLevel, 0), new Vector3(50f, 1f, 50f), Water.Material(new Color(0.36f, 0.52f, 0.52f, 0.35f), new Color(0.1f, 0.26f, 0.32f, 0.9f), new Color(0.7f, 0.74f, 0.78f)));
            water.name = Loc.T("Water Soden");
            WaterReflection.Register(water);   // v0.17.0 (G2)
            yield return MeshMerge.Steps(statics);   // v0.15.0 (O1)
            StaticBatchingUtility.Combine(statics.gameObject);
        }

        /// <summary>Třípatrová pagoda se zlatou špicí.</summary>
        static void Pagoda(Transform parent, Vector3 c)
        {
            Res.Prim(PrimitiveType.Cube, parent, c + new Vector3(0, 0.35f, 0), new Vector3(10f, 0.7f, 10f), wallStone, true);
            Res.Prim(PrimitiveType.Cube, parent, c + new Vector3(0, 0.85f, 0), new Vector3(8.4f, 0.3f, 8.4f), wallDark, true);
            float y = 1f;
            float[] size = { 6f, 4.6f, 3.4f };
            for (int i = 0; i < 3; i++)
            {
                float s = size[i], h = i == 0 ? 3.2f : 2.4f;
                Res.Prim(PrimitiveType.Cube, parent, c + new Vector3(0, y + h / 2f, 0), new Vector3(s, h, s), i == 0 ? sandstone : new Color(0.75f, 0.2f, 0.14f), i == 0);
                for (int sx = -1; sx <= 1; sx += 2)
                    for (int sz = -1; sz <= 1; sz += 2)
                        Res.Prim(PrimitiveType.Cube, parent, c + new Vector3(sx * s / 2f, y + h / 2f, sz * s / 2f), new Vector3(0.3f, h, 0.3f), red);
                y += h;
                Res.MeshObj("proof", Res.Roof(), parent, c + new Vector3(0, y - 0.1f, 0), new Vector3(s + 3f, 1.6f, s + 3f), Res.Lit(i % 2 == 0 ? roofBlue : roofYellow, 0.35f));
                var r2 = Res.MeshObj("proof2", Res.Roof(), parent, c + new Vector3(0, y - 0.1f, 0), new Vector3(s + 3f, 1.6f, s + 3f), Res.Lit(i % 2 == 0 ? roofBlue : roofYellow, 0.35f));
                r2.transform.rotation = Quaternion.Euler(0, 90f, 0);
                y += 1.2f;
            }
            Res.Prim(PrimitiveType.Cylinder, parent, c + new Vector3(0, y + 1f, 0), new Vector3(0.18f, 1.4f, 0.18f), Res.Emissive(new Color(1f, 0.8f, 0.3f), 0.8f));
            Res.Prim(PrimitiveType.Sphere, parent, c + new Vector3(0, y + 2.5f, 0), Vector3.one * 0.5f, Res.Emissive(new Color(1f, 0.85f, 0.35f), 1.5f));
            // dveře na všechny strany
            for (int i = 0; i < 4; i++)
            {
                var q = Quaternion.Euler(0, i * 90f, 0);
                var d = Res.Prim(PrimitiveType.Cube, parent, c + q * new Vector3(0, 2.1f, 3.01f), new Vector3(1.4f, 2.2f, 0.06f), new Color(0.25f, 0.12f, 0.08f));
                d.transform.rotation = q;
            }
        }

        /// <summary>Čtvercová kamenná hradba s cimbuřím, 4 branami a věžemi v rozích.</summary>
        static void Wall(Transform parent, Transform root, WorldMap map)
        {
            float R = map.villageRadius;
            Vector3 o = map.origin;
            const float gateHalf = 5f, seg = 4f, h = 4f;
            for (int side = 0; side < 4; side++)
            {
                var rot = Quaternion.Euler(0, side * 90f, 0);
                for (float t = -R; t < R - 0.01f; t += seg)
                {
                    float mid = t + seg / 2f;
                    if (Mathf.Abs(mid) < gateHalf) continue;
                    Vector3 lp = rot * new Vector3(mid, 0, R);
                    Vector3 p = map.Ground(o + lp);
                    // v0.12.3: dílec hradby z Blenderu, barva kamene se střídá jako dřív
                    var wm = Props.Place("soden_wall", parent, p + Vector3.down * 0.3f, side * 90f, 1f, ((int)(t / seg) % 2 == 0) ? wallStone : wallStone * 0.94f);
                    if (wm != null) { Props.Box(wm, new Vector3(0, 2f, 0), new Vector3(seg + 0.05f, 4f, 1.4f)); continue; }
                    var wseg = Res.Prim(PrimitiveType.Cube, parent, p + Vector3.up * (h / 2f - 0.3f), new Vector3(seg + 0.05f, h, 1.4f), ((int)(t / seg) % 2 == 0) ? wallStone : wallStone * 0.94f, true);
                    wseg.transform.rotation = rot;
                    // cimbuří
                    for (int m = 0; m < 2; m++)
                    {
                        var mer = Res.Prim(PrimitiveType.Cube, parent, p + rot * new Vector3((m == 0 ? -1f : 1f), h + 0.1f, 0), new Vector3(1f, 0.8f, 1.5f), wallDark);
                        mer.transform.rotation = rot;
                    }
                }
                // brána
                Vector3 gc = map.Ground(o + rot * new Vector3(0, 0, R));
                var sg = Props.Place("soden_gate", parent, gc, side * 90f + 180f, 1f, roofBlue);
                if (sg != null)
                {
                    Props.Box(sg, new Vector3(-5.6f, 3f, 0), new Vector3(2f, 6f, 2.2f));
                    Props.Box(sg, new Vector3(5.6f, 3f, 0), new Vector3(2f, 6f, 2.2f));
                    continue;
                }
                var gate = new GameObject("SodenGate").transform;
                gate.SetParent(parent, false);
                gate.position = gc;
                gate.rotation = rot;
                for (int s = -1; s <= 1; s += 2)
                {
                    Res.Prim(PrimitiveType.Cube, gate, new Vector3(s * (gateHalf + 0.6f), 3f, 0), new Vector3(2f, 6f, 2.2f), wallDark, true);
                    Res.Prim(PrimitiveType.Cube, gate, new Vector3(s * (gateHalf - 0.6f), 4.6f, 0), new Vector3(1.2f, 1.2f, 1.6f), red);
                }
                Res.Prim(PrimitiveType.Cube, gate, new Vector3(0, 6f, 0), new Vector3(gateHalf * 2f + 3f, 1f, 2.4f), wallStone);
                Res.Prim(PrimitiveType.Cube, gate, new Vector3(0, 7.2f, 0), new Vector3(gateHalf * 2f, 1.6f, 1.8f), red);
                Res.MeshObj("gateRoof", Res.Roof(), gate, new Vector3(0, 7.9f, 0), new Vector3(gateHalf * 2f + 4f, 1.6f, 3.4f), Res.Lit(roofBlue, 0.35f));
                Res.Prim(PrimitiveType.Cube, gate, new Vector3(0, 6.1f, -1.22f), new Vector3(3f, 0.8f, 0.05f), new Color(0.15f, 0.1f, 0.06f));
            }
            // rohové věže
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    Vector3 p = map.Ground(o + new Vector3(sx * R, 0, sz * R));
                    var tw = Props.Place("soden_tower", parent, p, 0f, 1f, roofYellow);
                    if (tw != null) Props.Box(tw, new Vector3(0, 3.5f, 0), new Vector3(4f, 7f, 4f));
                    else
                    {
                        Res.Prim(PrimitiveType.Cube, parent, p + Vector3.up * 3.5f, new Vector3(4f, 7f, 4f), wallDark, true);
                        Res.Prim(PrimitiveType.Cube, parent, p + Vector3.up * 7.3f, new Vector3(4.6f, 0.6f, 4.6f), wallStone);
                        Res.MeshObj("towerRoof", Res.Roof(), parent, p + Vector3.up * 7.6f, new Vector3(5.6f, 2.2f, 5.6f), Res.Lit(roofYellow, 0.35f));
                    }
                    VillageBuilder.AddLight(root, p + Vector3.up * 8f, new Color(1f, 0.7f, 0.4f), 10f, 1.2f);
                }
        }

        static void Canopy(Transform parent, Vector3 pos, Color cloth, float yaw = 0f)
        {
            if (VillageBuilder.MarketStall(parent, pos, yaw, cloth)) return;   // v0.24.0: model z Blenderu
            var s = new GameObject("Canopy").transform;
            s.SetParent(parent, false);
            s.position = pos;
            s.rotation = Quaternion.Euler(0, yaw, 0);
            Res.Prim(PrimitiveType.Cube, s, new Vector3(0, 0.5f, 0), new Vector3(2.8f, 1f, 1.2f), wood, true);
            for (int i = 0; i < 4; i++)
                Res.Prim(PrimitiveType.Cube, s, new Vector3(i < 2 ? -1.5f : 1.5f, 1.5f, i % 2 == 0 ? -1.2f : 1.2f), new Vector3(0.12f, 3f, 0.12f), wood);
            Res.MeshObj("canopy", Res.Roof(), s, new Vector3(0, 3f, 0), new Vector3(3.6f, 1f, 3f), Res.Lit(cloth, 0.2f));
            for (int i = 0; i < 5; i++)
                Res.Prim(PrimitiveType.Cube, s, new Vector3(-1.1f + i * 0.55f, 1.12f, 0), new Vector3(0.3f, 0.25f, 0.3f), Color.HSVToRGB(0.05f + i * 0.12f, 0.55f, 0.8f));
        }

        static System.Collections.IEnumerator Nature(Transform parent, WorldMap map)
        {
            var rng = new System.Random(4242);
            Vector3 o = map.origin;
            bool Free(float x, float z, float pathGap)
            {
                if (Mathf.Max(Mathf.Abs(x), Mathf.Abs(z)) < map.villageRadius + 6f) return false;
                if (map.PathDistance(x, z) < pathGap) return false;
                Vector3 wp = o + new Vector3(x, 0, z);
                if ((wp - map.portalPos).magnitude < 14f) return false;
                if (WorldMap.NearAnyLair(wp, 16f)) return false;
                return map.Height(wp.x, wp.z) > map.waterLevel + 0.4f;
            }
            // řídké podzimní stromy (víc ve vlhčích místech)
            int placed = 0;
            for (int i = 0; i < 5000 && placed < 420; i++)
            {
                if ((i & 31) == 31) yield return null;
                float x = (float)(rng.NextDouble() * 2 - 1) * (WorldMap.Half - 12f);
                float z = (float)(rng.NextDouble() * 2 - 1) * (WorldMap.Half - 12f);
                if (!Free(x, z, 5f)) continue;
                float moist = Mathf.PerlinNoise(x * 0.015f + 10f, z * 0.015f + 90f);
                if (rng.NextDouble() > moist * moist * 0.9f + 0.03f) continue;
                Vector3 p = map.Ground(o + new Vector3(x, 0, z));
                float s = 0.8f + (float)rng.NextDouble() * 0.6f;
                AutumnTree(parent, p, s, rng);
                placed++;
            }
            // skalní pilíře a balvany (rezavý kámen)
            for (int i = 0; i < 380; i++)
            {
                if ((i & 31) == 31) yield return null;
                float x = (float)(rng.NextDouble() * 2 - 1) * (WorldMap.Half - 15f);
                float z = (float)(rng.NextDouble() * 2 - 1) * (WorldMap.Half - 15f);
                if (!Free(x, z, 4.5f)) continue;
                Vector3 p = map.Ground(o + new Vector3(x, 0, z));
                Color rc = new Color(0.62f, 0.44f, 0.32f) * (0.8f + (float)rng.NextDouble() * 0.3f);
                if (rng.NextDouble() < 0.3)
                {
                    // v0.11: zvětralé skalní pilíře z Blenderu (stojící s čepicí / napůl zřícený)
                    float ph = 4f + (float)rng.NextDouble() * 7f, pw = 1.6f + (float)rng.NextDouble() * 1.6f;
                    bool fallen = rng.NextDouble() < 0.35;
                    if (Props.Place(fallen ? "pillar_b" : "pillar_a", parent, p - Vector3.up * 0.3f, (float)rng.NextDouble() * 360f,
                        new Vector3(pw * 1.6f, ph, pw * 1.6f), rc, 0.75f * pw, ph * 0.8f) != null) continue;
                    float hgt = 4f + (float)rng.NextDouble() * 7f, wdt = 1.6f + (float)rng.NextDouble() * 1.6f;
                    var pil = Res.Prim(PrimitiveType.Cube, parent, p + Vector3.up * (hgt / 2f - 0.5f), new Vector3(wdt, hgt, wdt * 1.2f), Res.Lit(rc), true);
                    pil.transform.rotation = Quaternion.Euler((float)rng.NextDouble() * 6f, (float)rng.NextDouble() * 360f, (float)rng.NextDouble() * 6f);
                    var cap = Res.Prim(PrimitiveType.Cube, parent, p + Vector3.up * (hgt - 0.3f), new Vector3(wdt * 1.3f, 0.8f, wdt * 1.4f), Res.Lit(rc * 0.9f));
                    cap.transform.rotation = pil.transform.rotation;
                }
                else
                {
                    float s = 0.5f + (float)rng.NextDouble() * 1.6f;
                    if (Props.Place(rng.Next(2) == 0 ? "rock_a" : "rock_b", parent, p - Vector3.up * 0.1f, (float)rng.NextDouble() * 360f, s, rc, s > 1f ? 0.55f * s : 0f, s) != null) continue;
                    var rock = Res.Prim(PrimitiveType.Sphere, parent, p + Vector3.up * s * 0.2f, new Vector3(s * 1.4f, s * 0.8f, s * 1.1f), Res.Lit(rc), s > 1f);
                    rock.transform.rotation = Quaternion.Euler(0, (float)rng.NextDouble() * 360f, 0);
                }
            }
            // suché keře
            for (int i = 0; i < 300; i++)
            {
                float x = (float)(rng.NextDouble() * 2 - 1) * (WorldMap.Half - 15f);
                float z = (float)(rng.NextDouble() * 2 - 1) * (WorldMap.Half - 15f);
                if (!Free(x, z, 3.5f)) continue;
                Vector3 p = map.Ground(o + new Vector3(x, 0, z));
                float s = 0.5f + (float)rng.NextDouble() * 0.5f;
                Color bc = new Color(0.55f, 0.5f, 0.25f) * (0.85f + (float)rng.NextDouble() * 0.3f);
                // v0.18.0: keř z Blenderu (větvičky + chomáče listí; suchý trnitý / s listím) místo hladké koule
                double v = rng.NextDouble();
                string bid = v < 0.5 ? "bush_dry" : v < 0.75 ? "bush_a" : "bush_b";
                if (bid != "bush_dry") bc = Color.Lerp(bc, new Color(0.42f, 0.5f, 0.24f), 0.5f);
                if (Props.Place(bid, parent, p, (float)rng.NextDouble() * 360f, 0.55f + s * 0.6f, bc * 1.35f) != null) continue;
                Res.Prim(PrimitiveType.Sphere, parent, p + Vector3.up * 0.3f * s, new Vector3(1.4f, 0.8f, 1.4f) * s, Res.Lit(bc));
            }
            // doupě Bestiálního kapitána: kruh kůlů s lebkami a ohniště
            foreach (var lair in map.bossLairs)
            {
                if (Props.Has("lair_totem")) VillageBuilder.LairDecor(parent, map, lair, 14f, new Color(0.5f, 0.46f, 0.4f), 1);
                else
                for (int i = 0; i < 12; i++)
                {
                    float a = i * 30f * Mathf.Deg2Rad;
                    Vector3 p = map.Ground(lair + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 14f);
                    var post = Res.Prim(PrimitiveType.Cube, parent, p + Vector3.up * 1.8f, new Vector3(0.5f, 3.6f + (i % 3) * 0.6f, 0.5f), new Color(0.3f, 0.2f, 0.12f), true);
                    post.transform.rotation = Quaternion.Euler(6f, i * 30f, 0);
                    Res.Prim(PrimitiveType.Sphere, parent, p + Vector3.up * (3.9f + (i % 3) * 0.6f), new Vector3(0.45f, 0.5f, 0.5f), new Color(0.85f, 0.82f, 0.7f));
                }
                Vector3 fire = map.Ground(lair + new Vector3(0, 0, -6f));
                if (Props.Place("lair_firepit", parent, fire, 0f, 1.15f, Color.white, 0.9f, 0.5f) == null)   // v0.18.0: ohniště z kamenů a polen místo koule
                {
                    Res.Prim(PrimitiveType.Cylinder, parent, fire + Vector3.up * 0.15f, new Vector3(1.6f, 0.15f, 1.6f), new Color(0.25f, 0.22f, 0.2f));
                    Res.Prim(PrimitiveType.Sphere, parent, fire + Vector3.up * 0.5f, new Vector3(0.9f, 0.7f, 0.9f), Res.Emissive(new Color(1f, 0.45f, 0.1f), 3f));
                }
                VillageBuilder.AddLight(parent.parent, fire + Vector3.up * 1.5f, new Color(1f, 0.5f, 0.2f), 12f, 2.5f);
            }
        }

        static void AutumnTree(Transform parent, Vector3 p, float s, System.Random rng)
        {
            {   // v0.11: listnatý model z Blenderu s podzimním odstínem
                float hue0 = 0.03f + (float)rng.NextDouble() * 0.1f;
                Color c0 = Color.HSVToRGB(hue0, 0.75f, 0.6f + (float)rng.NextDouble() * 0.25f);
                if (rng.NextDouble() < 0.25) c0 = new Color(0.45f, 0.46f, 0.22f);
                if (Props.Place(rng.Next(2) == 0 ? "tree_broad_a" : "tree_broad_b", parent, p, (float)rng.NextDouble() * 360f, s * 0.95f, c0, 0.33f * s, 3f * s) != null) return;
            }
            Res.Prim(PrimitiveType.Cylinder, parent, p + new Vector3(0, 1.4f * s, 0), new Vector3(0.32f * s, 1.4f * s, 0.32f * s), new Color(0.32f, 0.22f, 0.14f), true);
            float hue = 0.03f + (float)rng.NextDouble() * 0.1f;  // červená → oranžová → žlutá
            Color c = Color.HSVToRGB(hue, 0.75f, 0.55f + (float)rng.NextDouble() * 0.25f);
            if (rng.NextDouble() < 0.25) c = new Color(0.4f, 0.42f, 0.2f);
            var m = Res.Lit(c);
            Res.Prim(PrimitiveType.Sphere, parent, p + new Vector3(0, 3.3f * s, 0), new Vector3(3f, 2.2f, 3f) * s, m);
            Res.Prim(PrimitiveType.Sphere, parent, p + new Vector3(0.7f * s, 2.9f * s, 0.3f * s), new Vector3(2f, 1.5f, 2f) * s, m);
        }
    }
}
