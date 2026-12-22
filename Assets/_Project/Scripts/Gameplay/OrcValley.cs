using System.Collections.Generic;
using UnityEngine;

namespace M2
{
    /// <summary>
    /// Údolí orků – Puertono (4. mapa, 800×800 m, Lv 30–55). Uprostřed na pahorku nádvoří s velkým zapečetěným chrámem
    /// (budoucí vstup do další mapy) a Teleportérem – jediné NPC v údolí. Kolem 4 pásma: čím blíž k chrámu, tím silnější orkové.
    /// V pásmech stojí orčí tábory (palisády, stany, totemy, ohniště), na severovýchodě tábor vojevůdce Gorthaka.
    /// </summary>
    public static class OrcValleyBuilder
    {
        static readonly Color basalt = new Color(0.27f, 0.25f, 0.26f);
        static readonly Color basaltDark = new Color(0.18f, 0.17f, 0.18f);
        static readonly Color bone = new Color(0.86f, 0.8f, 0.64f);
        static readonly Color blood = new Color(0.48f, 0.1f, 0.08f);
        static readonly Color bronze = new Color(0.7f, 0.5f, 0.2f);
        static readonly Color hide = new Color(0.52f, 0.4f, 0.28f);
        static readonly Color wood = new Color(0.32f, 0.22f, 0.14f);

        /// <summary>Tábory (lokální souřadnice mapy) – kolem nich se nespawnují skupiny monster.</summary>
        public static readonly List<Vector3> Camps = new List<Vector3>();
        /// <summary>Úpatí schodů chrámu (cíl úkolu „Brána chrámu“), světové souřadnice.</summary>
        public static Vector3 TempleStairs;
        public const float TempleRadius = 10f;

        // pevné rozmístění táborů: (poloměr, úhel ve stupních)
        static readonly Vector2[] CampPolar =
        {
            new Vector2(170f, 150f), new Vector2(172f, 222f), new Vector2(168f, 305f),
            new Vector2(250f, 28f), new Vector2(252f, 102f), new Vector2(248f, 168f), new Vector2(250f, 238f), new Vector2(255f, 318f),
            new Vector2(330f, 18f), new Vector2(325f, 66f), new Vector2(330f, 118f), new Vector2(328f, 160f),
            new Vector2(330f, 205f), new Vector2(325f, 250f), new Vector2(330f, 296f), new Vector2(328f, 340f),
        };

        /// <summary>Čtyři tábořiště s Teleportérem ve vnějším pásmu údolí (lokálně): jih (příchod), východ, západ, sever (v0.11). Stojí kousek vedle hlavních cest.</summary>
        public static readonly Vector3[] TeleporterLocal = { new Vector3(12f, 0, -322f), new Vector3(322f, 0, 6f), new Vector3(-322f, 0, -6f), new Vector3(-12f, 0, 322f) };
        public static readonly string[] TeleporterNames = { "Jižní tábořiště", "Východní tábořiště", "Západní tábořiště", "Severní tábořiště" };
        /// <summary>Bezpečný kruh kolem Teleportéra: monstra sem nevstoupí a nespawnují se do 30 m.</summary>
        public const float TeleporterSafeRadius = 12f;

        public static Vector3 TeleporterWorld(int i) => new Vector3(WorldMap.ValleyIndex * WorldMap.MapSpacing, 0, 0) + TeleporterLocal[i];

        /// <summary>Index tábořiště, v jehož bezpečném kruhu bod (světově) leží, jinak -1.</summary>
        public static int TeleporterCampAt(Vector3 world, float extra = 0f)
        {
            for (int i = 0; i < TeleporterLocal.Length; i++)
            {
                Vector3 d = world - TeleporterWorld(i); d.y = 0;
                if (d.magnitude < TeleporterSafeRadius + extra) return i;
            }
            return -1;
        }

        /// <summary>Nejbližší tábořiště s Teleportérem (oživení po smrti v údolí, návrat z chrámu).</summary>
        public static int NearestTeleporter(Vector3 world)
        {
            int best = 0; float bd = float.MaxValue;
            for (int i = 0; i < TeleporterLocal.Length; i++)
            {
                Vector3 d = world - TeleporterWorld(i); d.y = 0;
                if (d.sqrMagnitude < bd) { bd = d.sqrMagnitude; best = i; }
            }
            return best;
        }

        public static bool NearCamp(Vector3 local, float extra)
        {
            foreach (var c in Camps)
                if (new Vector2(local.x - c.x, local.z - c.z).magnitude < 11f + extra) return true;
            foreach (var t in TeleporterLocal)
                if (new Vector2(local.x - t.x, local.z - t.z).magnitude < TeleporterSafeRadius + 4f + extra * 2f) return true;
            Vector3 b = WorldMap.BossWarlordLocal;
            return new Vector2(local.x - b.x, local.z - b.z).magnitude < 18f + extra;
        }

        /// <summary>v0.17.0 (O2): poloha schodů chrámu a tábořišť i před stavbou údolí (respawn z chrámu, úkoly, testy).</summary>
        public static void Precompute(WorldMap map)
        {
            TempleStairs = map.Ground(map.origin + new Vector3(0f, 0, -18f));
            Camps.Clear();
            foreach (var cp in CampPolar)
            {
                float a = cp.y * Mathf.Deg2Rad;
                Camps.Add(new Vector3(Mathf.Cos(a) * cp.x, 0, Mathf.Sin(a) * cp.x));
            }
        }

        public static System.Collections.IEnumerator Build(Transform parent, World w, WorldMap map)
        {
            var root = new GameObject("Orc Valley Puertono").transform;
            root.SetParent(parent, false);
            var statics = new GameObject("Static").transform;
            statics.SetParent(root, false);
            Vector3 o = map.origin;
            Vector3 G(float x, float z) => map.Ground(o + new Vector3(x, 0, z));

            Camps.Clear();
            yield return null;
            foreach (var cp in CampPolar)
            {
                float a = cp.y * Mathf.Deg2Rad;
                Camps.Add(new Vector3(Mathf.Cos(a) * cp.x, 0, Mathf.Sin(a) * cp.x));
            }

            yield return null;
            Temple(statics, root, map);
            yield return null;
            Plaza(statics, root, map);
            TempleStairs = G(0f, -18f);

            // Teleportéři – jediná NPC v údolí, čtyřikrát ve vnějším pásmu (tábořiště u cest na jihu, východě, západě a severu)
            yield return null;
            for (int i = 0; i < TeleporterLocal.Length; i++) TeleporterCamp(statics, root, w, map, i);

            int ci = 0;
            yield return null;
            foreach (var c in Camps) Camp(statics, map, c, ci++);
            yield return null;
            WarlordCamp(statics, root, map);
            yield return null;
            yield return Nature(statics, map);

            yield return null;
            var water = Res.Prim(PrimitiveType.Plane, root, o + new Vector3(0, map.waterLevel, 0), new Vector3(80f, 1f, 80f), Water.Material(new Color(0.34f, 0.4f, 0.3f, 0.45f), new Color(0.12f, 0.18f, 0.13f, 0.92f), new Color(0.72f, 0.66f, 0.56f)));
            water.name = "Water Puertono";
            WaterReflection.Register(water);   // v0.17.0 (G2)
            yield return null;
            var seal = new GameObject("TempleSeal").AddComponent<TempleSeal>();
            seal.transform.SetParent(root, false);
            seal.transform.position = TempleStairs;
            yield return MeshMerge.Steps(statics);   // v0.15.0 (O1)
            StaticBatchingUtility.Combine(statics.gameObject);
        }

        // ------------------------------------------------------------------ chrám
        /// <summary>
        /// Velký chrám na trojstupňové plošině: sloupová předsíň, hlavní síň, dvě patra střech a věž se svítící koulí.
        /// Brána je zapečetěná (fialová pečeť) – až bude další mapa, povede tudy vstup.
        /// </summary>
        static void Temple(Transform s, Transform root, WorldMap map)
        {
            Vector3 c = map.origin + new Vector3(0, WorldMap.ValleyPlazaH, 10f);
            // v0.11: stupňovitá plošina – 9 nízkých stupňů (0,4 m, hráč je vyleze z každé strany, skákat se nedá),
            // vzadu prodloužená, takže se dá chrám obejít dokola; hlavní schodiště navazuje přímo na horní plochu
            const float step = 0.4f, inset = 0.667f;
            for (int i = 0; i < 9; i++)
            {
                float half = 22f - i * inset, back = 26f - i * inset, topY = step * (i + 1) - 0.3f;
                Color col = (i / 3) % 2 == 0 ? basalt : basaltDark;
                Res.Prim(PrimitiveType.Cube, s, c + new Vector3(0, (topY - 3f) / 2f, (back - half) / 2f), new Vector3(half * 2f, topY + 3f, back + half), col, true);
                if (i % 3 == 2)   // kostěná lišta po obvodu každého třetího stupně
                    Res.Prim(PrimitiveType.Cube, s, c + new Vector3(0, topY - 0.02f, (back - half) / 2f), new Vector3(half * 2f + 0.3f, 0.12f, back + half + 0.3f), bone * 0.8f);
            }
            float top = 3.6f - 0.3f, front = 22f - 8 * inset;
            // hlavní schodiště na jih: 11 stupňů po 0,3 m, každý sahá až pod horní plochu (žádná mezera)
            for (int k = 0; k < 11; k++)
            {
                float y = top - k * 0.3f, z0 = -front - 0.6f * (k + 1), z1 = -front + 0.5f;
                Res.Prim(PrimitiveType.Cube, s, c + new Vector3(0, (y - 3f) / 2f, (z0 + z1) / 2f), new Vector3(12f, y + 3f, z1 - z0), k % 2 == 0 ? basalt * 1.1f : basalt, true);
            }
            // schodnice s kly
            for (int sx = -1; sx <= 1; sx += 2)
            {
                Res.Prim(PrimitiveType.Cube, s, c + new Vector3(sx * 6.8f, 1.6f, -front - 3.4f), new Vector3(1.4f, 3.6f, 7f), basaltDark, true);
                var tusk = Res.MeshObj("tusk", Res.Cone(), s, c + new Vector3(sx * 6.8f, 3.3f, -front - 6.2f), new Vector3(1.1f, 5.5f, 1.1f), Res.Lit(bone));
                tusk.transform.localRotation = Quaternion.Euler(-25f, 0, sx * -18f);
            }
            // hlavní síň
            Vector3 hall = c + new Vector3(0, top, 6f);
            Res.Prim(PrimitiveType.Cube, s, hall + new Vector3(0, 4.5f, 0), new Vector3(24f, 9f, 20f), basalt, true);
            // pilastry na bocích
            for (int k = -2; k <= 2; k++)
                for (int sx = -1; sx <= 1; sx += 2)
                    Res.Prim(PrimitiveType.Cube, s, hall + new Vector3(sx * 12.2f, 4.5f, k * 4f), new Vector3(0.8f, 9f, 1.2f), basaltDark);
            // sloupová předsíň (portikus)
            for (int k = 0; k < 6; k++)
            {
                float x = -10f + k * 4f;
                Vector3 b = hall + new Vector3(x, 0, -13.5f);
                Res.Prim(PrimitiveType.Cylinder, s, b + new Vector3(0, 0.3f, 0), new Vector3(1.8f, 0.3f, 1.8f), bone * 0.75f);
                Res.Prim(PrimitiveType.Cylinder, s, b + new Vector3(0, 4.3f, 0), new Vector3(1.2f, 4f, 1.2f), blood * 0.9f, true);
                Res.Prim(PrimitiveType.Cylinder, s, b + new Vector3(0, 8.4f, 0), new Vector3(1.7f, 0.25f, 1.7f), bronze);
            }
            Res.Prim(PrimitiveType.Cube, s, hall + new Vector3(0, 9f, -12.5f), new Vector3(26f, 1.1f, 6f), basaltDark);
            Res.Prim(PrimitiveType.Cube, s, hall + new Vector3(0, 9.65f, -12.5f), new Vector3(26.4f, 0.2f, 6.4f), bronze);
            // brána s pečetí
            Vector3 gate = hall + new Vector3(0, 0, -10.05f);
            Res.Prim(PrimitiveType.Cube, s, gate + new Vector3(-4f, 3.8f, -0.2f), new Vector3(1.3f, 7.6f, 0.9f), bone * 0.85f);
            Res.Prim(PrimitiveType.Cube, s, gate + new Vector3(4f, 3.8f, -0.2f), new Vector3(1.3f, 7.6f, 0.9f), bone * 0.85f);
            Res.Prim(PrimitiveType.Cube, s, gate + new Vector3(0, 7.9f, -0.2f), new Vector3(9.6f, 1.2f, 1f), bone * 0.85f);
            Res.Prim(PrimitiveType.Cube, s, gate + new Vector3(0, 3.6f, -0.1f), new Vector3(6.8f, 7.2f, 0.3f), new Color(0.1f, 0.08f, 0.09f));
            var ring = Res.Prim(PrimitiveType.Cylinder, s, gate + new Vector3(0, 3.8f, -0.3f), new Vector3(4.6f, 0.05f, 4.6f), Res.Emissive(new Color(0.6f, 0.25f, 1f), 2.2f));
            ring.transform.localRotation = Quaternion.Euler(90f, 0, 0);
            var inner = Res.Prim(PrimitiveType.Cylinder, s, gate + new Vector3(0, 3.8f, -0.33f), new Vector3(3.9f, 0.05f, 3.9f), new Color(0.12f, 0.08f, 0.14f));
            inner.transform.localRotation = Quaternion.Euler(90f, 0, 0);
            var core = Res.Prim(PrimitiveType.Cube, s, gate + new Vector3(0, 3.8f, -0.36f), new Vector3(1.3f, 1.3f, 0.05f), Res.Emissive(new Color(0.75f, 0.4f, 1f), 3f));
            core.transform.localRotation = Quaternion.Euler(0, 0, 45f);
            for (int k = 0; k < 4; k++)
            {
                var bar = Res.Prim(PrimitiveType.Cube, s, gate + new Vector3(0, 3.8f, -0.35f), new Vector3(0.18f, 4.2f, 0.04f), Res.Emissive(new Color(0.6f, 0.25f, 1f), 1.6f));
                bar.transform.localRotation = Quaternion.Euler(0, 0, k * 45f);
            }
            VillageBuilder.AddLight(root, gate + new Vector3(0, 3.5f, -3f), new Color(0.65f, 0.35f, 1f), 14f, 2.2f);
            // lebka nad branou
            Res.Prim(PrimitiveType.Sphere, s, gate + new Vector3(0, 9.2f, -0.9f), new Vector3(2.2f, 2f, 1.6f), bone);
            Res.Prim(PrimitiveType.Cube, s, gate + new Vector3(-0.5f, 9.3f, -1.65f), new Vector3(0.5f, 0.4f, 0.2f), Color.black);
            Res.Prim(PrimitiveType.Cube, s, gate + new Vector3(0.5f, 9.3f, -1.65f), new Vector3(0.5f, 0.4f, 0.2f), Color.black);
            // střechy: dolní velká, horní menší, věž s koulí
            var roofMat = Res.Lit(blood * 0.85f);
            Res.Prim(PrimitiveType.Cube, s, hall + new Vector3(0, 9.4f, 0), new Vector3(25f, 0.8f, 21f), basaltDark);
            Res.MeshObj("roof1", Res.Roof(), s, hall + new Vector3(0, 9.8f, 0), new Vector3(31f, 6f, 27f), roofMat);
            Res.Prim(PrimitiveType.Cube, s, hall + new Vector3(0, 15f, 0), new Vector3(12f, 4f, 10f), basalt);
            Res.MeshObj("roof2", Res.Roof(), s, hall + new Vector3(0, 16.8f, 0), new Vector3(17f, 5f, 15f), roofMat);
            Res.Prim(PrimitiveType.Cylinder, s, hall + new Vector3(0, 22.5f, 0), new Vector3(1.2f, 1.2f, 1.2f), bronze);
            Res.MeshObj("spire", Res.Cone(), s, hall + new Vector3(0, 23.6f, 0), new Vector3(1.3f, 5f, 1.3f), Res.Lit(bronze));
            Res.Prim(PrimitiveType.Sphere, s, hall + new Vector3(0, 29f, 0), new Vector3(1.6f, 1.6f, 1.6f), Res.Emissive(new Color(0.7f, 0.35f, 1f), 3f));
            // rohy střech: kly
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    var t = Res.MeshObj("rtusk", Res.Cone(), s, hall + new Vector3(sx * 15.2f, 10.4f, sz * 13.2f), new Vector3(0.6f, 3f, 0.6f), Res.Lit(bone));
                    t.transform.localRotation = Quaternion.Euler(sz * 30f, 0, -sx * 30f);
                }
            // sochy orčích válečníků u schodů
            for (int sx = -1; sx <= 1; sx += 2) Statue(s, map.Ground(map.origin + new Vector3(sx * 11f, 0, -16f)), sx);
            // velké ohňové mísy na plošině
            for (int sx = -1; sx <= 1; sx += 2)
            {
                Vector3 bp = c + new Vector3(sx * 13f, top, -14f);
                Brazier(s, bp, 1.3f);
                VillageBuilder.AddLight(root, bp + Vector3.up * 3f, new Color(1f, 0.5f, 0.2f), 16f, 2.4f);
            }
        }

        static void Statue(Transform s, Vector3 p, int side)
        {
            // v0.15.0: socha orčího válečníka ze Sculpty (sokl s runami, nárameníky s hroty, kly, sekera opřená o sokl)
            var m = Props.Place("orc_statue", s, p, 180f + side * 8f, 1f, new Color(0.56f, 0.58f, 0.53f));
            if (m != null) { Props.Box(m, new Vector3(0, 1f, 0), new Vector3(3.4f, 2f, 3.4f)); return; }
            Res.Prim(PrimitiveType.Cube, s, p + new Vector3(0, 1f, 0), new Vector3(3.2f, 2f, 3.2f), basaltDark, true);
            Color st = new Color(0.4f, 0.42f, 0.38f);
            Vector3 b = p + new Vector3(0, 2f, 0);
            Res.Prim(PrimitiveType.Cube, s, b + new Vector3(-0.5f, 1.4f, 0), new Vector3(0.8f, 2.8f, 0.9f), st);
            Res.Prim(PrimitiveType.Cube, s, b + new Vector3(0.5f, 1.4f, 0), new Vector3(0.8f, 2.8f, 0.9f), st);
            Res.Prim(PrimitiveType.Cube, s, b + new Vector3(0, 4.1f, 0), new Vector3(2.6f, 2.8f, 1.5f), st);
            Res.Prim(PrimitiveType.Sphere, s, b + new Vector3(-1.6f, 5.3f, 0), new Vector3(1.3f, 1f, 1.3f), st * 0.9f);
            Res.Prim(PrimitiveType.Sphere, s, b + new Vector3(1.6f, 5.3f, 0), new Vector3(1.3f, 1f, 1.3f), st * 0.9f);
            Res.Prim(PrimitiveType.Sphere, s, b + new Vector3(0, 6.2f, 0), new Vector3(1.3f, 1.4f, 1.3f), st);
            for (int k = -1; k <= 1; k += 2)
            {
                var t = Res.MeshObj("stusk", Res.Cone(), s, b + new Vector3(k * 0.3f, 5.9f, -0.55f), new Vector3(0.22f, 0.6f, 0.22f), Res.Lit(bone));
                t.transform.localRotation = Quaternion.Euler(-20f, 0, k * -12f);
            }
            // obouruční sekera opřená před sebou
            Res.Prim(PrimitiveType.Cylinder, s, b + new Vector3(0, 2.6f, -1.1f), new Vector3(0.22f, 2.6f, 0.22f), wood);
            Res.Prim(PrimitiveType.Cube, s, b + new Vector3(0, 4.6f, -1.1f), new Vector3(2.2f, 1.2f, 0.15f), new Color(0.35f, 0.35f, 0.38f));
            // ruce na topůrku
            Res.Prim(PrimitiveType.Cube, s, b + new Vector3(-0.9f, 3.6f, -0.6f), new Vector3(0.6f, 0.6f, 1.2f), st);
            Res.Prim(PrimitiveType.Cube, s, b + new Vector3(0.9f, 3.6f, -0.6f), new Vector3(0.6f, 0.6f, 1.2f), st);
        }

        static void Brazier(Transform s, Vector3 p, float k)
        {
            if (Props.Place("tele_brazier", s, p, 0f, k * 1.15f, Color.white, 0.45f * k, 1.2f * k) != null) return;   // v0.18.0: kamenná mísa místo „hříbku“
            Res.Prim(PrimitiveType.Cylinder, s, p + new Vector3(0, 0.6f * k, 0), new Vector3(0.35f, 0.6f, 0.35f) * k, bronze * 0.7f);
            Res.Prim(PrimitiveType.Cylinder, s, p + new Vector3(0, 1.3f * k, 0), new Vector3(1.4f, 0.2f, 1.4f) * k, bronze);
            Res.Prim(PrimitiveType.Sphere, s, p + new Vector3(0, 1.6f * k, 0), new Vector3(1.1f, 0.8f, 1.1f) * k, Res.Emissive(new Color(1f, 0.45f, 0.12f), 3f));
        }

        // ------------------------------------------------------------------ nádvoří
        static void Plaza(Transform s, Transform root, WorldMap map)
        {
            Vector3 o = map.origin;
            Vector3 G(float x, float z) => map.Ground(o + new Vector3(x, 0, z));
            // ohňové mísy po obvodu (mimo výstupy cest)
            for (int i = 0; i < 8; i++)
            {
                float a = (22.5f + i * 45f) * Mathf.Deg2Rad;
                Vector3 p = G(Mathf.Cos(a) * 50f, Mathf.Sin(a) * 50f);
                Brazier(s, p, 1f);
                Res.Prim(PrimitiveType.Cube, s, p + new Vector3(0, -0.2f, 0), new Vector3(2f, 0.5f, 2f), basaltDark, true);
            }
            // praporce s lebkami u výstupů cest
            for (int i = 0; i < 4; i++)
            {
                float a = i * 90f * Mathf.Deg2Rad;
                Vector3 dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)), side = new Vector3(-dir.z, 0, dir.x);
                for (int k = -1; k <= 1; k += 2)
                {
                    Vector3 p = map.Ground(o + dir * 56f + side * (k * 6f));
                    Banner(s, p, Quaternion.LookRotation(dir).eulerAngles.y);
                }
            }
            // kamenné lavice a hromady kostí na okrajích nádvoří
            var rng = new System.Random(777);
            for (int i = 0; i < 10; i++)
            {
                float a = (float)rng.NextDouble() * Mathf.PI * 2f, r = 40f + (float)rng.NextDouble() * 10f;
                Vector3 p = G(Mathf.Cos(a) * r, Mathf.Sin(a) * r);
                if (map.PathDistance(p.x - o.x, p.z - o.z) < 5f) continue;
                if (p.z - o.z > -14f && Mathf.Abs(p.x - o.x) < 25f) continue;   // chrám
                Bones(s, p, rng);
            }
        }

        static void Banner(Transform s, Vector3 p, float rotY)
        {
            Res.Prim(PrimitiveType.Cylinder, s, p + new Vector3(0, 2.5f, 0), new Vector3(0.18f, 2.5f, 0.18f), wood, true);
            var cloth = Res.Prim(PrimitiveType.Cube, s, p + new Vector3(0, 3.4f, 0), new Vector3(1.2f, 2.2f, 0.06f), blood);
            cloth.transform.rotation = Quaternion.Euler(0, rotY + 90f, 0);
            Res.Prim(PrimitiveType.Sphere, s, p + new Vector3(0, 5.2f, 0), new Vector3(0.42f, 0.46f, 0.46f), bone);
        }

        static void Bones(Transform s, Vector3 p, System.Random rng)
        {
            if (Props.Place("lair_bones", s, p, (float)rng.NextDouble() * 360f, 0.8f + (float)rng.NextDouble() * 0.3f, Color.white) != null) return;   // v0.18.0
            for (int k = 0; k < 4; k++)
            {
                var b = Res.Prim(PrimitiveType.Capsule, s, p + new Vector3((float)rng.NextDouble() - 0.5f, 0.08f, (float)rng.NextDouble() - 0.5f), new Vector3(0.12f, 0.45f, 0.12f), bone * 0.9f);
                b.transform.rotation = Quaternion.Euler(90f, (float)rng.NextDouble() * 360f, 0);
            }
            Res.Prim(PrimitiveType.Sphere, s, p + new Vector3(0, 0.22f, 0), new Vector3(0.38f, 0.34f, 0.36f), bone);
        }

        // ------------------------------------------------------------------ tábory
        /// <summary>Tábořiště Teleportéra: kamenný kruh s modrou září, kamenné patníky, dva ohně a prapor.</summary>
        static void TeleporterCamp(Transform s, Transform root, World w, WorldMap map, int i)
        {
            Vector3 l = TeleporterLocal[i];
            Vector3 G(float x, float z) => map.Ground(map.origin + new Vector3(x, 0, z));
            Vector3 c = G(l.x, l.z);
            float face = Mathf.Atan2(-l.x, -l.z) * Mathf.Rad2Deg;   // čelem do údolí (k chrámu)
            var rot = Quaternion.Euler(0, face, 0);
            // v0.18.0: osmiboká kamenná platforma s dlažbou a runovým kruhem, runové sloupky a kamenné mísy s ohněm (modely z Blenderu)
            float top = 0f;
            var dais = Props.Place("tele_dais", s, c - Vector3.up * 0.04f, face + 22.5f, 1f, Color.white);
            if (dais != null)
            {
                top = 0.18f;
                Props.Box(dais, new Vector3(0, 0.1f, 0), new Vector3(8.2f, 0.2f, 8.2f));
                for (int k = 0; k < 8; k++)
                {
                    float a = (k * 45f + 22.5f) * Mathf.Deg2Rad;
                    var p = G(l.x + Mathf.Cos(a) * 5.3f, l.z + Mathf.Sin(a) * 5.3f);
                    Props.Place("tele_stone", s, p, -a * Mathf.Rad2Deg - 90f, 1f, Color.white, 0.32f, 1.6f);
                }
                for (int sx = -1; sx <= 1; sx += 2)
                {
                    var p = c + rot * new Vector3(sx * 3.0f, 0, 2.0f);
                    p.y = c.y + top;
                    Props.Place("tele_brazier", s, p, face, 1f, Color.white, 0.4f, 1f);
                    VillageBuilder.AddLight(root, p + Vector3.up * 1.7f, new Color(1f, 0.6f, 0.3f), 11f, 1.8f);
                }
            }
            else
            {
                Res.Prim(PrimitiveType.Cylinder, s, c + Vector3.up * 0.02f, new Vector3(9f, 0.05f, 9f), new Color(0.34f, 0.32f, 0.3f));
                Res.Prim(PrimitiveType.Cylinder, s, c + Vector3.up * 0.07f, new Vector3(3.2f, 0.04f, 3.2f), Res.Emissive(new Color(0.35f, 0.55f, 1f), 0.8f));
            }
            var pole = map.Ground(c + rot * new Vector3(0, 0, -3.6f));
            pole.y = Mathf.Max(pole.y, c.y + top);
            Res.Prim(PrimitiveType.Cylinder, s, pole + Vector3.up * 2.2f, new Vector3(0.12f, 2.2f, 0.12f), new Color(0.35f, 0.24f, 0.14f));
            var flag = Res.Prim(PrimitiveType.Cube, s, pole + Vector3.up * 3.6f + rot * new Vector3(0.6f, 0, 0), new Vector3(1.1f, 1.4f, 0.04f), new Color(0.22f, 0.32f, 0.7f));
            flag.transform.rotation = rot;
            var npc = Npc.Create(root, NpcKind.Teleporter, Loc.T("Teleportér"), c + rot * new Vector3(0, 0, -1.2f) + Vector3.up * top, face, new Color(0.25f, 0.3f, 0.6f), null, "npc_teleporter");
            w.npcs.Add(npc);
        }

        static void Camp(Transform s, WorldMap map, Vector3 local, int idx)
        {
            Vector3 o = map.origin;
            var rng = new System.Random(900 + idx);
            Vector3 c = map.Ground(o + local);
            // vstup do tábora míří ke středu údolí
            float face = Mathf.Atan2(-local.x, -local.z) * Mathf.Rad2Deg;
            // palisáda z kůlů (mezera = vstup)
            for (int i = 0; i < 22; i++)
            {
                float ang = face + 30f + i * 14.5f;
                if (ang > face + 330f) break;
                float a = ang * Mathf.Deg2Rad;
                Vector3 p = map.Ground(c + new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)) * 9.5f);
                float h = 2.4f + (float)rng.NextDouble() * 0.9f;
                Color wc = wood * (0.85f + (float)rng.NextDouble() * 0.3f);
                float tx = (float)rng.NextDouble() * 8f - 4f, tz = (float)rng.NextDouble() * 8f - 4f;
                // v0.15.0: kůl ze Sculpty (osekaný kmen, ostrý opálený hrot, provazové vazby); stejné rozmístění, výška i náklon
                var stake = Props.Place("palisade_stake", s, p, (float)rng.NextDouble() * 360f, new Vector3(0.95f, (h + 0.2f) / 2.72f, 0.95f), wc * 1.15f, 0.2f, h);
                if (stake != null)
                {
                    stake.transform.rotation = Quaternion.Euler(tx, 0, tz) * stake.transform.rotation;
                    continue;   // v0.18.0: bez kostěné „tečky“ na hrotu

                }
                var st = Res.Prim(PrimitiveType.Cylinder, s, p + Vector3.up * (h / 2f - 0.2f), new Vector3(0.36f, h / 2f, 0.36f), wood * (0.85f + (float)rng.NextDouble() * 0.3f), true);
                st.transform.rotation = Quaternion.Euler(tx, 0, tz);
                Res.MeshObj("tip", Res.Cone(), s, p + Vector3.up * (h - 0.2f), new Vector3(0.36f, 0.5f, 0.36f), Res.Lit(wood * 0.8f));
                if (i % 5 == 2) Res.Prim(PrimitiveType.Sphere, s, p + Vector3.up * (h + 0.25f), new Vector3(0.34f, 0.38f, 0.36f), bone);
            }
            // stany z kůží
            int tents = 3 + idx % 2;
            for (int i = 0; i < tents; i++)
            {
                float a = (face + 120f + i * (240f / tents)) * Mathf.Deg2Rad;
                Vector3 p = map.Ground(c + new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)) * 5.6f);
                float k = 0.9f + (float)rng.NextDouble() * 0.3f;
                // v0.18.0: šestiboký stan z kůží (tyče nad vrcholem, švy, vchod s chlopní ke středu tábora)
                if (Props.Place("orc_tent", s, p, a * Mathf.Rad2Deg + 180f + (float)rng.NextDouble() * 20f - 10f, k * 0.92f, hide * (0.95f + (float)rng.NextDouble() * 0.35f), 1.5f * k, 2.4f) != null) continue;
                Res.MeshObj("tent", Res.Cone(), s, p - Vector3.up * 0.1f, new Vector3(3.6f, 3.4f, 3.6f) * k, Res.Lit(hide * (0.8f + (float)rng.NextDouble() * 0.3f)));
                Res.Prim(PrimitiveType.Cylinder, s, p + Vector3.up * 1.4f * k, new Vector3(1.6f, 1.4f, 1.6f) * k, hide * 0.75f, true).GetComponent<Renderer>().enabled = false;
                for (int q = -1; q <= 1; q += 2)
                {
                    var pole = Res.Prim(PrimitiveType.Cylinder, s, p + new Vector3(q * 0.18f, 3.5f * k, 0), new Vector3(0.08f, 0.5f, 0.08f), wood);
                    pole.transform.rotation = Quaternion.Euler(0, 0, q * 18f);
                }
            }
            // v0.18.0: ohniště, totem, stojan na oštěpy a kosti jako modely z Blenderu (kosti leží na zemi, hroty sedí na ratištích)
            float Face(Vector3 at) { Vector3 d = c - at; return Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg; }
            if (Props.Has("orc_totem"))
            {
                Props.Place("lair_firepit", s, c, (float)rng.NextDouble() * 360f, 1.15f, Color.white, 1f, 0.5f);
                Vector3 tp = map.Ground(c + Quaternion.Euler(0, face, 0) * new Vector3(2.6f, 0, 3.2f));
                Props.Place("orc_totem", s, tp, Face(tp), 1.05f, Color.white, 0.4f, 3.5f);
                Vector3 rp = map.Ground(c + Quaternion.Euler(0, face, 0) * new Vector3(-3.2f, 0, 2.6f));
                Props.Place("spear_rack", s, rp, Face(rp), 1f, Color.white, 0.5f, 1.4f);
                Vector3 bp = map.Ground(c + Quaternion.Euler(0, face, 0) * new Vector3(0.5f, 0, -3.4f));
                Props.Place("lair_bones", s, bp, (float)rng.NextDouble() * 360f, 0.8f, Color.white);
                return;
            }
            // ohniště
            Res.Prim(PrimitiveType.Cylinder, s, c + Vector3.up * 0.1f, new Vector3(1.8f, 0.12f, 1.8f), new Color(0.22f, 0.2f, 0.19f));
            Res.Prim(PrimitiveType.Sphere, s, c + Vector3.up * 0.4f, new Vector3(0.9f, 0.6f, 0.9f), Res.Emissive(new Color(1f, 0.42f, 0.1f), 2.6f));
            // totem
            Totem(s, map.Ground(c + Quaternion.Euler(0, face, 0) * new Vector3(2.4f, 0, 3f)), rng);
            // stojan se zbraněmi
            Vector3 rack = map.Ground(c + Quaternion.Euler(0, face, 0) * new Vector3(-3f, 0, 2.4f));
            Res.Prim(PrimitiveType.Cube, s, rack + new Vector3(0, 0.9f, 0), new Vector3(1.8f, 0.12f, 0.12f), wood);
            for (int q = 0; q < 3; q++)
            {
                var sp = Res.Prim(PrimitiveType.Cylinder, s, rack + new Vector3(-0.6f + q * 0.6f, 0.9f, 0.1f), new Vector3(0.06f, 0.9f, 0.06f), wood * 0.8f);
                sp.transform.rotation = Quaternion.Euler(-12f, 0, 0);
                Res.MeshObj("spear", Res.Cone(), s, rack + new Vector3(-0.6f + q * 0.6f, 1.8f, 0.3f), new Vector3(0.12f, 0.35f, 0.12f), Res.Lit(new Color(0.4f, 0.4f, 0.42f)));
            }
            Bones(s, map.Ground(c + new Vector3(1.5f, 0, -2f)), rng);
        }

        static void Totem(Transform s, Vector3 p, System.Random rng)
        {
            Color[] cols = { blood, new Color(0.25f, 0.35f, 0.2f), new Color(0.6f, 0.45f, 0.18f), basaltDark };
            float y = 0f;
            for (int i = 0; i < 4; i++)
            {
                float h = 0.9f + (float)rng.NextDouble() * 0.3f;
                Res.Prim(PrimitiveType.Cube, s, p + new Vector3(0, y + h / 2f, 0), new Vector3(0.75f - i * 0.05f, h, 0.75f - i * 0.05f), cols[(i + rng.Next(4)) % 4], i == 0);
                // oči a zuby
                Res.Prim(PrimitiveType.Cube, s, p + new Vector3(-0.17f, y + h * 0.68f, -0.36f + i * 0.025f), new Vector3(0.14f, 0.1f, 0.05f), bone);
                Res.Prim(PrimitiveType.Cube, s, p + new Vector3(0.17f, y + h * 0.68f, -0.36f + i * 0.025f), new Vector3(0.14f, 0.1f, 0.05f), bone);
                Res.Prim(PrimitiveType.Cube, s, p + new Vector3(0, y + h * 0.25f, -0.36f + i * 0.025f), new Vector3(0.4f, 0.08f, 0.05f), bone);
                y += h;
            }
            // křídla a rohy na vrcholu
            Res.Prim(PrimitiveType.Cube, s, p + new Vector3(0, y - 0.3f, 0), new Vector3(2f, 0.25f, 0.2f), blood * 0.8f);
            for (int k = -1; k <= 1; k += 2)
            {
                var h = Res.MeshObj("horn", Res.Cone(), s, p + new Vector3(k * 0.25f, y, 0), new Vector3(0.2f, 0.7f, 0.2f), Res.Lit(bone));
                h.transform.localRotation = Quaternion.Euler(0, 0, -k * 28f);
            }
        }

        /// <summary>Tábor vojevůdce Gorthaka: dvojitá palisáda s lebkami, trůn z kostí, válečné bubny a velké ohně.</summary>
        static void WarlordCamp(Transform s, Transform root, WorldMap map)
        {
            Vector3 c = map.Ground(map.origin + WorldMap.BossWarlordLocal);
            var rng = new System.Random(31337);
            float face = Mathf.Atan2(-WorldMap.BossWarlordLocal.x, -WorldMap.BossWarlordLocal.z) * Mathf.Rad2Deg;
            // v0.18.0: palisáda z úseků (7 osekaných kůlů s opálenými hroty, vázané příčky, kly) místo kvádrů s koulemi
            if (Props.Has("orc_palisade"))
            {
                for (float ang = face + 22f; ang <= face + 338f; ang += 11.6f)
                {
                    float a = ang * Mathf.Deg2Rad;
                    Vector3 p = map.Ground(c + new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)) * 16f);
                    var seg = Props.Place("orc_palisade", s, p, ang + (float)rng.NextDouble() * 4f - 2f, new Vector3(1f, 0.95f + (float)rng.NextDouble() * 0.15f, 1f), Color.white);
                    Props.Box(seg, new Vector3(0, 1.8f, 0), new Vector3(3.3f, 3.6f, 0.45f));
                }
            }
            else
            for (int i = 0; i < 26; i++)
            {
                float ang = face + 25f + i * 12.4f;
                if (ang > face + 335f) break;
                float a = ang * Mathf.Deg2Rad;
                Vector3 p = map.Ground(c + new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)) * 16f);
                float h = 3.6f + (i % 3) * 0.6f;
                var post = Res.Prim(PrimitiveType.Cube, s, p + Vector3.up * (h / 2f - 0.2f), new Vector3(0.55f, h, 0.55f), wood * 0.9f, true);
                post.transform.rotation = Quaternion.Euler(6f, ang, 0);
                Res.Prim(PrimitiveType.Sphere, s, p + Vector3.up * (h + 0.1f), new Vector3(0.5f, 0.55f, 0.55f), bone);
            }
            // trůn z kostí (za místem bosse)
            Vector3 th = map.Ground(c + Quaternion.Euler(0, face, 0) * new Vector3(0, 0, -8f));
            Res.Prim(PrimitiveType.Cube, s, th + new Vector3(0, 0.5f, 0), new Vector3(4f, 1f, 3f), basaltDark, true);
            var back = Res.Prim(PrimitiveType.Cube, s, th + new Vector3(0, 3f, 0), new Vector3(3.4f, 4f, 0.6f), bone * 0.85f);
            back.transform.rotation = Quaternion.Euler(0, face, 0);
            for (int k = -2; k <= 2; k++)
            {
                var t = Res.MeshObj("ttusk", Res.Cone(), s, th + Quaternion.Euler(0, face, 0) * new Vector3(k * 0.75f, 4.8f, -0.2f), new Vector3(0.3f, 1.4f - Mathf.Abs(k) * 0.2f, 0.3f), Res.Lit(bone));
                t.transform.rotation = Quaternion.Euler(0, 0, -k * 10f);
            }
            // bubny a ohně
            for (int k = -1; k <= 1; k += 2)
            {
                Vector3 d = map.Ground(c + Quaternion.Euler(0, face, 0) * new Vector3(k * 6f, 0, -5f));
                Res.Prim(PrimitiveType.Cylinder, s, d + new Vector3(0, 0.8f, 0), new Vector3(1.6f, 0.8f, 1.6f), blood * 0.7f, true);
                Res.Prim(PrimitiveType.Cylinder, s, d + new Vector3(0, 1.62f, 0), new Vector3(1.65f, 0.03f, 1.65f), hide * 1.2f);
                Vector3 f = map.Ground(c + Quaternion.Euler(0, face, 0) * new Vector3(k * 7f, 0, 4f));
                Brazier(s, f, 1.2f);
            }
            VillageBuilder.AddLight(root, c + Vector3.up * 4f, new Color(1f, 0.45f, 0.2f), 22f, 2.6f);
            for (int i = 0; i < 4; i++)
            {
                float a = (face + 60f + i * 70f) * Mathf.Deg2Rad;
                Banner(s, map.Ground(c + new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)) * 12f), face);
            }
            Bones(s, map.Ground(c + new Vector3(3f, 0, 2f)), rng);
            Bones(s, map.Ground(c + new Vector3(-4f, 0, -1f)), rng);
        }

        // ------------------------------------------------------------------ příroda
        static System.Collections.IEnumerator Nature(Transform s, WorldMap map)
        {
            var rng = new System.Random(5150);
            Vector3 o = map.origin;
            float lim = map.half - 14f;
            bool Free(float x, float z, float gap)
            {
                if (Mathf.Sqrt(x * x + z * z) < map.villageRadius + 10f) return false;
                if (map.PathDistance(x, z) < gap) return false;
                if (NearCamp(new Vector3(x, 0, z), 2f)) return false;
                return map.Height(o.x + x, o.z + z) > map.waterLevel + 0.4f;
            }
            // suché, holé stromy a tmavé jehličnany (víc na okraji)
            int placed = 0;
            for (int i = 0; i < 9000 && placed < 620; i++)
            {
                if ((i & 31) == 31) yield return null;
                float x = (float)(rng.NextDouble() * 2 - 1) * lim, z = (float)(rng.NextDouble() * 2 - 1) * lim;
                if (!Free(x, z, 5f)) continue;
                float r = Mathf.Sqrt(x * x + z * z);
                float dens = Mathf.PerlinNoise(x * 0.012f + 40f, z * 0.012f + 4f) * Mathf.InverseLerp(80f, 300f, r);
                if (rng.NextDouble() > dens * 0.9f + 0.04f) continue;
                Vector3 p = map.Ground(o + new Vector3(x, 0, z));
                float sc = 0.8f + (float)rng.NextDouble() * 0.6f;
                if (r > 240f && rng.NextDouble() < 0.55) VillageBuilder.Tree(s, p, sc, true, rng);
                else DeadTree(s, p, sc, rng);
                placed++;
            }
            // šedé balvany a skalní jehly
            for (int i = 0; i < 520; i++)
            {
                if ((i & 31) == 31) yield return null;
                float x = (float)(rng.NextDouble() * 2 - 1) * lim, z = (float)(rng.NextDouble() * 2 - 1) * lim;
                if (!Free(x, z, 4.5f)) continue;
                Vector3 p = map.Ground(o + new Vector3(x, 0, z));
                Color rc = new Color(0.44f, 0.42f, 0.4f) * (0.8f + (float)rng.NextDouble() * 0.3f);
                if (rng.NextDouble() < 0.22 && map.PathDistance(x, z) > 9f)
                {
                    float h = 4f + (float)rng.NextDouble() * 8f;
                    float wsp = 2.4f + (float)rng.NextDouble() * 1.5f;
                    // v0.11: skalní jehla z Blenderu (zubatá, zkroucená) místo hladkého kužele
                    if (Props.Place("rock_spire", s, p - Vector3.up * 0.3f, (float)rng.NextDouble() * 360f, new Vector3(wsp, h, wsp * (0.85f + (float)rng.NextDouble() * 0.3f)), rc, 0.35f * wsp, h * 0.6f) != null) continue;
                    var sp = Res.MeshObj("spire", Res.Cone(), s, p - Vector3.up * 0.4f, new Vector3(2.4f + (float)rng.NextDouble() * 1.5f, h, 2.4f + (float)rng.NextDouble() * 1.5f), Res.Lit(rc));
                    sp.transform.rotation = Quaternion.Euler((float)rng.NextDouble() * 10f - 5f, (float)rng.NextDouble() * 360f, (float)rng.NextDouble() * 10f - 5f);
                    var col = sp.AddComponent<CapsuleCollider>(); col.radius = 0.35f; col.height = 1f; col.center = new Vector3(0, 0.5f, 0);
                }
                else
                {
                    float sc = 0.5f + (float)rng.NextDouble() * 1.8f;
                    // v0.11: dva modely balvanů z Blenderu, náhodně
                    if (Props.Place(rng.Next(2) == 0 ? "rock_a" : "rock_b", s, p - Vector3.up * 0.1f, (float)rng.NextDouble() * 360f, sc * 1.1f, rc, sc > 1f ? 0.6f * sc : 0f, sc) != null) continue;
                    var rock = Res.Prim(PrimitiveType.Sphere, s, p + Vector3.up * sc * 0.2f, new Vector3(sc * 1.5f, sc * 0.9f, sc * 1.2f), Res.Lit(rc), sc > 1f);
                    rock.transform.rotation = Quaternion.Euler(0, (float)rng.NextDouble() * 360f, 0);
                }
            }
            // trsy suché trávy a kosti
            for (int i = 0; i < 380; i++)
            {
                if ((i & 31) == 31) yield return null;
                float x = (float)(rng.NextDouble() * 2 - 1) * lim, z = (float)(rng.NextDouble() * 2 - 1) * lim;
                if (!Free(x, z, 3.5f)) continue;
                Vector3 p = map.Ground(o + new Vector3(x, 0, z));
                if (rng.NextDouble() < 0.18) { Bones(s, p, rng); continue; }
                float sc = 0.5f + (float)rng.NextDouble() * 0.5f;
                Res.Prim(PrimitiveType.Sphere, s, p + Vector3.up * 0.25f * sc, new Vector3(1.3f, 0.7f, 1.3f) * sc, Res.Lit(new Color(0.5f, 0.46f, 0.26f) * (0.85f + (float)rng.NextDouble() * 0.3f)));
            }
            // kůly s lebkami podél cest (varování: „orčí území“)
            for (int i = 0; i < 4; i++)
            {
                float a = i * 90f * Mathf.Deg2Rad;
                Vector3 dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)), side = new Vector3(-dir.z, 0, dir.x);
                for (int k = 1; k <= 3; k++)
                {
                    Vector3 lp = dir * (k * 95f) + side * 9f;
                    if (map.PathDistance(lp.x, lp.z) < 4f) lp += side * 5f;
                    Banner(s, map.Ground(o + lp), a * Mathf.Rad2Deg);
                }
            }
        }

        static void DeadTree(Transform s, Vector3 p, float sc, System.Random rng)
        {
            {   // v0.11: 2 modely suchých stromů z Blenderu
                Color bk = Color.white * (0.85f + (float)rng.NextDouble() * 0.3f);
                if (Props.Place(rng.Next(2) == 0 ? "tree_dead_a" : "tree_dead_b", s, p, (float)rng.NextDouble() * 360f, sc, bk, 0.36f * sc, 3f * sc) != null) return;
            }
            Color bark = new Color(0.3f, 0.25f, 0.2f) * (0.85f + (float)rng.NextDouble() * 0.3f);
            var m = Res.Lit(bark);
            var trunk = Res.Prim(PrimitiveType.Cylinder, s, p + new Vector3(0, 1.8f * sc, 0), new Vector3(0.36f * sc, 1.8f * sc, 0.36f * sc), m, true);
            trunk.transform.rotation = Quaternion.Euler((float)rng.NextDouble() * 6f - 3f, 0, (float)rng.NextDouble() * 6f - 3f);
            int br = 3 + rng.Next(3);
            for (int i = 0; i < br; i++)
            {
                float a = (float)rng.NextDouble() * 360f, h = (1.8f + (float)rng.NextDouble() * 1.6f) * sc, len = (0.7f + (float)rng.NextDouble() * 0.7f) * sc;
                var b = Res.Prim(PrimitiveType.Cylinder, s, Vector3.zero, new Vector3(0.12f * sc, len, 0.12f * sc), m);
                b.transform.rotation = Quaternion.Euler(0, a, 50f + (float)rng.NextDouble() * 20f);
                b.transform.position = p + Vector3.up * h + b.transform.up * len;
            }
            // tu a tam trs rudého listí
            if (rng.NextDouble() < 0.25)
                Res.Prim(PrimitiveType.Sphere, s, p + new Vector3(0, 3.6f * sc, 0), new Vector3(1.8f, 1.2f, 1.8f) * sc, new Color(0.5f, 0.2f, 0.12f));
        }
    }

    /// <summary>Pečeť u schodů chrámu: rudý kruh. Kdo v něm stojí (Lv 50+, pečeť otevřená úkolem kapitoly 6), vstoupí do Zapečetěného chrámu.</summary>
    public class TempleSeal : MonoBehaviour
    {
        float t, stand;
        bool near;
        Transform ring; Light glow;
        public const float EnterRadius = 3f;

        void Start()
        {
            transform.position = WorldMap.GroundAt(transform.position);
            ring = Res.MeshObj("sealRing", Temple.Annulus(2.6f, 3f), transform, Vector3.up * 0.08f, Vector3.one, Res.Emissive(new Color(1f, 0.25f, 0.18f), 1.6f)).transform;
            Res.MeshObj("sealInner", Temple.Annulus(1.2f, 1.4f), ring, Vector3.zero, Vector3.one, Res.Emissive(new Color(1f, 0.25f, 0.18f), 1.2f));
            for (int i = 0; i < 6; i++)
            {
                float a = i * 60f * Mathf.Deg2Rad;
                var r = Res.Prim(PrimitiveType.Cube, ring, new Vector3(Mathf.Cos(a) * 2.05f, 0.01f, Mathf.Sin(a) * 2.05f), new Vector3(0.14f, 0.02f, 0.6f), Res.Emissive(new Color(1f, 0.3f, 0.2f), 1.4f));
                r.transform.localRotation = Quaternion.Euler(0, -a * Mathf.Rad2Deg, 0);
            }
            var lg = new GameObject("sealLight"); lg.transform.SetParent(transform, false); lg.transform.localPosition = Vector3.up * 1.5f;
            glow = lg.AddComponent<Light>(); glow.type = LightType.Point; glow.range = 9f; glow.color = new Color(1f, 0.3f, 0.2f); glow.shadows = LightShadows.None;
        }

        void Update()
        {
            var w = World.I;
            bool open = w != null && w.local != null && w.local.ch.data.templeUnlocked;
            ring.Rotate(0, Time.deltaTime * (open ? 25f : 6f), 0);
            glow.intensity = open ? 2.2f + Mathf.Sin(Time.time * 3f) * 0.5f : 0.6f;
            t -= Time.deltaTime;
            if (t > 0f) return;
            t = 0.25f;
            if (w == null || w.local == null || w.local.IsDead) return;
            Vector3 d = w.local.transform.position - transform.position; d.y = 0;
            bool now = d.magnitude < OrcValleyBuilder.TempleRadius;
            if (now && !near)
                w.local.ch.Msg(open ? Loc.T("Pečeť chrámu pulzuje rudým světlem. Vstup do kruhu u schodů tě vtáhne dovnitř.")
                                    : Loc.T("Brána chrámu Puertono je zapečetěná. Zevnitř je slyšet vzdálené bubny… Tudy jednou povede cesta dál."), new Color(0.78f, 0.6f, 1f));
            near = now;
            // stání v kruhu 0,5 s = vstup; po odmítnutí 3 s pauza, ať hláška nebliká
            if (stand < 0f) { stand = Mathf.Min(0f, stand + 0.25f); return; }
            if (d.magnitude >= EnterRadius) { stand = 0f; return; }
            stand += 0.25f;
            if (stand < 0.5f) return;
            stand = -3f;
            if (Temple.CanEnter(w.local, out string why))
            {
                // v0.28.0 (H1): kdo má odemčenou těžkou verzi, vybere si obtížnost
                var me = w.local;
                if (HardMode.Unlocked(me, Temple.MapIndex, out _) && GameUI.I != null) GameUI.I.AskTemple(transform.position);
                else HardMode.Request(me, Temple.MapIndex, false, () => Temple.Enter(me));
            }
            else w.local.ch.Msg(why, new Color(1f, 0.55f, 0.4f));
        }
    }
}
