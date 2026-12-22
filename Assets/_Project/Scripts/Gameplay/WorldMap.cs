using System.Collections.Generic;
using UnityEngine;

namespace M2
{
    /// <summary>
    /// Procedurální mapa (500×500 m, Údolí orků 800×800 m). Mapy leží ve scéně vedle sebe po 1000 m:
    ///  0 = Reeka, 1 = Soden, 2 = Podzemí Nevreth, 3 = Údolí orků – Puertono (střed 3000,0), 4 = Zapečetěný chrám (4000,0).
    /// Výšky jsou deterministické (stejné na hostu i klientovi).
    /// </summary>
    public class WorldMap : MonoBehaviour
    {
        public const float Size = 500f;
        public const float Half = Size / 2f;
        public const int Res = 201;          // vrcholů na stranu (mapa 500 m)
        public const float VillageRadius = 38f;  // Jongan
        public const float MapSpacing = 1000f;

        public static WorldMap I;            // Jongan (kvůli kompatibilitě)
        public static readonly List<WorldMap> All = new List<WorldMap>();

        public int index;
        /// <summary>Velikost této mapy v metrech (Reeka a Soden 500 m, Údolí orků větší).</summary>
        public float size = Size;
        public float half => size / 2f;
        public float MapSize => size;
        int res = Res;
        public Vector3 origin;
        public string mapName, villageName;
        public float villageRadius = VillageRadius;
        public bool squareVillage;
        public Zone[] zones;
        public Vector3 townSpawn;            // světové souřadnice
        public Vector3 portalPos;            // světové souřadnice portálu na této mapě
        public float waterLevel = -3.6f;
        public Color fogColor;
        public string villageMusic, wildMusic;
        public Vector3[] bossLairs = new Vector3[0];

        float[,] heights;
        float cell;
        public Texture2D minimapTex;

        // ---------- statické pomůcky ----------
        public static WorldMap At(Vector3 p)
        {
            foreach (var m in All)
                if (Mathf.Abs(p.x - m.origin.x) <= m.half + 50f && Mathf.Abs(p.z - m.origin.z) <= m.half + 50f) return m;
            return I;
        }

        public static float HeightAt(float x, float z) => At(new Vector3(x, 0, z)).Height(x, z);
        public static Vector3 GroundAt(Vector3 p) { p.y = HeightAt(p.x, p.z); return p; }


        /// <summary>Podzemní mapa (chodby vyhloubené ve skále): Podzemí Nevreth a Zapečetěný chrám.</summary>
        public bool IsDungeon => index == Dungeon.MapIndex || index == Temple.MapIndex || index == Mine.MapIndex || index == SoulTree.MapIndex;
        /// <summary>v0.29.0 (L2): Les šepotů a Strom duší.</summary>
        public bool IsForest => index == Forest.MapIndex;
        public bool IsSoulTree => index == SoulTree.MapIndex;
        public bool IsMine => index == Mine.MapIndex;
        public bool IsTemple => index == Temple.MapIndex;
        public const int ValleyIndex = 3;
        public const int ValleyMinLevel = 30;
        public bool IsValley => index == ValleyIndex;
        /// <summary>v0.24.0 (L2): Přístav Kaleth – město řemesel bez monster.</summary>
        public bool IsKaleth => index == Kaleth.MapIndex;
        /// <summary>Výška nádvoří chrámu uprostřed údolí (chrám stojí na pahorku).</summary>
        public const float ValleyPlazaH = 6f;

        public static bool InVillage(Vector3 p)
        {
            var m = At(p);
            if (m.IsDungeon) return false;
            if (m.IsValley && OrcValleyBuilder.TeleporterCampAt(p) >= 0) return true;   // tábořiště Teleportérů – bezpečno
            if (m.IsKaleth) return Kaleth.SafeLocal(p - m.origin);
            if (m.IsForest) return Forest.InCamp(p - m.origin) || DungeonGate.SafeAt(p);
            if (DungeonGate.SafeAt(p)) return true;                                       // v0.19.0: vchody do dungeonů
            Vector3 l = p - m.origin;
            if (m.squareVillage) return Mathf.Max(Mathf.Abs(l.x), Mathf.Abs(l.z)) < m.villageRadius + 4f;
            return new Vector2(l.x, l.z).magnitude < m.villageRadius + 4f;
        }

        public static string AreaName(Vector3 p)
        {
            var m = At(p);
            if (m.IsDungeon) return Dungeon.AreaName(p);
            if (m.IsValley) { int tc = OrcValleyBuilder.TeleporterCampAt(p); if (tc >= 0) return Loc.T(OrcValleyBuilder.TeleporterNames[tc]); }
            if (m.IsKaleth) return Kaleth.AreaName(p - m.origin);
            int gd = DungeonGate.GateAt(p); if (gd >= 0) return gd == SoulTree.MapIndex ? Loc.T("Kořeny Stromu duší") : gd == Mine.MapIndex ? Loc.T("Vstup do Dolů Černé rudy") : Loc.T("Krypta Nevrethu");
            if (InVillage(p)) return m.villageName;
            var z = m.ZoneAt(p);
            return z != null ? z.name : m.mapName;
        }

        public Zone ZoneAt(Vector3 p)
        {
            Vector3 l = p - origin;
            foreach (var z in zones) if (z.InPocket(l.x, l.z)) return z;
            float r = new Vector2(l.x, l.z).magnitude;
            foreach (var z in zones) if (z.radius <= 0f && r >= z.rMin && r < z.rMax) return z;
            return null;
        }

        /// <summary>Leží bod (lokálně) v některém kruhovém pásmu mimo prstence (Popelavá pláň)?</summary>
        public bool InAnyPocket(float lx, float lz)
        {
            foreach (var z in zones) if (z.InPocket(lx, lz)) return true;
            return false;
        }

        static float SegDist(float x, float z, float ax, float az, float bx, float bz)
        {
            float dx = bx - ax, dz = bz - az;
            float t = Mathf.Clamp01(((x - ax) * dx + (z - az) * dz) / (dx * dx + dz * dz));
            float px = ax + dx * t - x, pz = az + dz * t - z;
            return Mathf.Sqrt(px * px + pz * pz);
        }

        /// <summary>Vzdálenost k nejbližší cestě (lokální souřadnice mapy).</summary>
        public float PathDistance(float x, float z)
        {
            // u vesnice vedou cesty rovně, aby procházely přesně středem bran; zatáčet začnou až dál od hradeb
            float Straight(float c) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(villageRadius + 2f, villageRadius + 40f, Mathf.Abs(c)));
            float best = 9999f;
            if (IsDungeon) return best;
            if (IsKaleth) return Kaleth.PathDistance(x, z);
            if (IsForest) return Forest.PathDistance(x, z);
            if (index == ValleyIndex)
            {
                // Údolí orků: 4 cesty z nádvoří chrámu ke krajům (mírně se vlní) a dvě okružní cesty na hranicích pásem
                float wob = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(villageRadius, villageRadius + 60f, Mathf.Sqrt(x * x + z * z)));
                if (z > 0) best = Mathf.Min(best, Mathf.Abs(x - Mathf.Sin(z * 0.017f) * 14f * wob));
                if (z < 0) best = Mathf.Min(best, Mathf.Abs(x + Mathf.Sin(z * 0.021f) * 12f * wob));
                if (x > 0) best = Mathf.Min(best, Mathf.Abs(z - Mathf.Sin(x * 0.019f) * 13f * wob));
                if (x < 0) best = Mathf.Min(best, Mathf.Abs(z + Mathf.Sin(x * 0.015f) * 15f * wob));
                float rr = Mathf.Sqrt(x * x + z * z);
                best = Mathf.Min(best, Mathf.Abs(rr - 130f - Mathf.Sin(Mathf.Atan2(z, x) * 3f) * 6f));
                best = Mathf.Min(best, Mathf.Abs(rr - 290f - Mathf.Sin(Mathf.Atan2(z, x) * 5f) * 8f));
                return best;
            }
            if (index == 0)
            {
                // 4 mírně zakřivené cesty z vesnice + okružní cesta + cesta k portálu do JV rohu
                float dN = Mathf.Abs(x - Mathf.Sin(z * 0.02f) * 12f * Straight(z)); if (z > 0) best = Mathf.Min(best, dN);
                float dS = Mathf.Abs(x + Mathf.Sin(z * 0.025f) * 14f * Straight(z)); if (z < 0) best = Mathf.Min(best, dS);
                float dE = Mathf.Abs(z - Mathf.Sin(x * 0.02f) * 10f * Straight(x)); if (x > 0) best = Mathf.Min(best, dE);
                float dW = Mathf.Abs(z + Mathf.Sin(x * 0.03f) * 12f * Straight(x)); if (x < 0) best = Mathf.Min(best, dW);
                float r = Mathf.Sqrt(x * x + z * z);
                best = Mathf.Min(best, Mathf.Abs(r - 120f));
                best = Mathf.Min(best, SegDist(x, z, 85f, -85f, 192f, -192f));
            }
            else
            {
                // Bakra: rovné cesty ze 4 bran (čtvercová vesnice) a cesta k portálu na jihu
                if (z > 0) best = Mathf.Min(best, Mathf.Abs(x - Mathf.Sin(z * 0.015f) * 8f * Straight(z)));
                if (z < 0) best = Mathf.Min(best, Mathf.Abs(x));
                if (x > 0) best = Mathf.Min(best, Mathf.Abs(z + Mathf.Sin(x * 0.02f) * 9f * Straight(x)));
                if (x < 0) best = Mathf.Min(best, Mathf.Abs(z - Mathf.Sin(x * 0.018f) * 10f * Straight(x)));
                // „kaňonová“ cesta ve tvaru čtverce
                float sq = Mathf.Max(Mathf.Abs(x), Mathf.Abs(z));
                best = Mathf.Min(best, Mathf.Abs(sq - 135f));
            }
            return best;
        }

        /// <summary>v0.19.0: výška s vyrovnaným okolím vchodů do dungeonů (DungeonGate).</summary>
        float RawHeight(float x, float z)
        {
            float h = RawHeight0(x, z);
            if (index == 1 || index == ValleyIndex) h = DungeonGate.Flatten(index, x, z, h, RawHeight0);
            return h;
        }

        float RawHeight0(float x, float z)
        {
            if (IsSoulTree) return SoulTree.Height(x, z);
            if (IsForest) return Forest.Height(this, x, z);
            // podzemí: rovná podlaha v chodbách a síních, všude jinde skála (chodby jsou do ní vyhloubené)
            if (IsDungeon)
            {
                float od = Dungeon.OutsideDistance(Dungeon.AreasOf(index), x, z);
                float rough = Mathf.PerlinNoise(x * 0.3f + 7f, z * 0.3f + 3f) * 0.12f;
                if (od <= 0f) return rough;
                return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 2.6f, od)) * (Dungeon.RockHeight + Mathf.PerlinNoise(x * 0.15f, z * 0.15f) * 3f) + rough;
            }
            if (IsKaleth) return Kaleth.Height(this, x, z);
            float r = Mathf.Sqrt(x * x + z * z);
            float n;
            float village;
            if (index == ValleyIndex)
            {
                // tábořiště Teleportérů: rovná plošina (výška středu), do okolí plynule přechází
                float h = ValleyHeight(x, z, r);
                foreach (var t in OrcValleyBuilder.TeleporterLocal)
                {
                    float d = Mathf.Sqrt((x - t.x) * (x - t.x) + (z - t.z) * (z - t.z));
                    if (d >= 24f) continue;
                    float hc = ValleyHeight(t.x, t.z, Mathf.Sqrt(t.x * t.x + t.z * t.z));
                    h = Mathf.Lerp(hc, h, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(9f, 24f, d)));
                }
                return h;
            }
            if (index == 0)
            {
                n = Mathf.PerlinNoise(x * 0.012f + 31.7f, z * 0.012f + 11.3f) * 14f
                  + Mathf.PerlinNoise(x * 0.04f + 5.1f, z * 0.04f + 7.9f) * 3f
                  + Mathf.PerlinNoise(x * 0.11f + 1.3f, z * 0.11f + 2.2f) * 0.6f;
                n -= 6f;
                village = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(villageRadius + 6f, villageRadius + 30f, r));
            }
            else
            {
                // Bakra: terasovité náhorní plošiny a kaňony
                float raw = Mathf.PerlinNoise(x * 0.01f + 71.3f, z * 0.01f + 19.9f) * 24f
                          + Mathf.PerlinNoise(x * 0.035f + 3.3f, z * 0.035f + 8.1f) * 4f;
                float step = 5f;
                float fl = Mathf.Floor(raw / step);
                float fr = raw / step - fl;
                n = (fl + Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.55f, 0.95f, fr))) * step;
                n += Mathf.PerlinNoise(x * 0.12f, z * 0.12f) * 0.7f;
                n -= 9f;
                float sq = Mathf.Max(Mathf.Abs(x), Mathf.Abs(z));
                village = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(villageRadius + 6f, villageRadius + 30f, sq));
            }
            n *= village;
            float p = PathDistance(x, z);
            float pathF = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(3f, 12f, p));
            n = Mathf.Lerp(n * 0.25f, n, pathF);
            // okolí portálu je rovné
            Vector3 lp = portalPos - origin;
            float dp = new Vector2(x - lp.x, z - lp.z).magnitude;
            n *= Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(8f, 20f, dp));
            // hory na okraji
            float edge = Mathf.Max(Mathf.Abs(x), Mathf.Abs(z));
            float m = Mathf.InverseLerp(half - 40f, half - 5f, edge);
            n += m * m * 45f * (0.7f + 0.6f * Mathf.PerlinNoise(x * 0.03f, z * 0.03f));
            if (index == 0) n = CarveCreek(x, z, n);
            return n;
        }

        // ------------------------------------------------------------------ v0.16.0 (G1): potok a jezírko v Reece
        /// <summary>Potok stéká ze severozápadních hor a vlévá se do jezírka (místní souřadnice mapy Reeka).</summary>
        public static readonly Vector2[] CreekPath =
        {
            new Vector2(-236f, 214f), new Vector2(-214f, 196f), new Vector2(-196f, 186f), new Vector2(-182f, 166f),
            new Vector2(-170f, 150f), new Vector2(-156f, 140f),
        };
        public static readonly Vector2 PondCenter = new Vector2(-146f, 130f);
        public const float PondRadius = 13f;

        static float SegDist(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
            return (p - (a + ab * t)).magnitude;
        }

        /// <summary>
        /// Vyhloubí koryto potoka (dno 0,55 m pod hladinou, mírné břehy) a mísu jezírka (uprostřed asi 1 m),
        /// takže se dá brodit. Hladina je společná voda mapy (waterLevel), proto voda koryto sama vyplní.
        /// </summary>
        float CarveCreek(float x, float z, float n)
        {
            var p = new Vector2(x, z);
            // mírné vlnění břehu, ať koryto není jak podle pravítka
            float wob = (Mathf.PerlinNoise(x * 0.09f + 3.1f, z * 0.09f + 8.4f) - 0.5f) * 1.6f;
            float dc = 999f;
            for (int i = 0; i < CreekPath.Length - 1; i++) dc = Mathf.Min(dc, SegDist(p, CreekPath[i], CreekPath[i + 1]));
            dc = Mathf.Min(dc, SegDist(p, CreekPath[CreekPath.Length - 1], PondCenter));
            float creekBed = waterLevel - 0.55f;
            float cw = 1.9f + wob * 0.4f;                       // polovina šířky dna
            float creek = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(cw, cw + 5f, dc));
            float dp = (p - PondCenter).magnitude + wob;
            float pondBed = waterLevel - Mathf.Lerp(1.05f, 0.35f, Mathf.Clamp01(dp / PondRadius));
            float pond = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(PondRadius, PondRadius + 7f, dp));
            float h = n;
            if (creek > 0f) h = Mathf.Lerp(h, Mathf.Min(h, creekBed), creek);
            if (pond > 0f) h = Mathf.Lerp(h, Mathf.Min(h, pondBed), pond);
            return h;
        }

        /// <summary>
        /// Údolí orků: zvlněné dno údolí se skalnatými hřbety, uprostřed pahorek s nádvořím chrámu (výška ValleyPlazaH),
        /// k okrajům hory. Cesty jsou zahlazené, aby se po nich dalo dojít z nádvoří až na kraj.
        /// </summary>
        float ValleyHeight(float x, float z, float r)
        {
            float hills = Mathf.PerlinNoise(x * 0.008f + 13.1f, z * 0.008f + 47.7f) * 16f
                        + Mathf.PerlinNoise(x * 0.03f + 2.7f, z * 0.03f + 9.4f) * 4f
                        + Mathf.PerlinNoise(x * 0.11f + 5.5f, z * 0.11f + 1.9f) * 0.6f - 8f;
            // ostré skalnaté hřbety (ridged noise) ve vnějších pásmech
            float ridge = 1f - Mathf.Abs(Mathf.PerlinNoise(x * 0.012f + 91f, z * 0.012f + 33f) * 2f - 1f);
            hills += Mathf.Pow(ridge, 10f) * 6.5f * Mathf.InverseLerp(170f, 280f, r) * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(6f, 22f, PathDistance(x, z)));
            float p = PathDistance(x, z);
            float pathF = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(3f, 12f, p));
            hills = Mathf.Lerp(hills * 0.2f, hills, pathF);
            // nádvoří je rovné, kolem něj pahorek pozvolna klesá
            float plaza = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(villageRadius + 4f, villageRadius + 26f, r));
            float mound = ValleyPlazaH * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(villageRadius, 150f, r)));
            float n = hills * plaza + Mathf.Lerp(ValleyPlazaH, mound, plaza);
            float edge = Mathf.Max(Mathf.Abs(x), Mathf.Abs(z));
            float m = Mathf.InverseLerp(half - 50f, half - 5f, edge);
            n += m * m * 55f * (0.7f + 0.6f * Mathf.PerlinNoise(x * 0.025f, z * 0.025f));
            return n;
        }

        /// <summary>Výška terénu ve světových souřadnicích.</summary>
        public float Height(float x, float z)
        {
            x -= origin.x; z -= origin.z;
            if (heights == null) return RawHeight(x, z);   // v0.17.0 (O2): mapa ještě není postavená
            float fx = (x + half) / cell, fz = (z + half) / cell;
            int ix = Mathf.Clamp((int)fx, 0, res - 2), iz = Mathf.Clamp((int)fz, 0, res - 2);
            float tx = Mathf.Clamp01(fx - ix), tz = Mathf.Clamp01(fz - iz);
            float h00 = heights[ix, iz], h10 = heights[ix + 1, iz], h01 = heights[ix, iz + 1], h11 = heights[ix + 1, iz + 1];
            if (tx + tz <= 1f) return h00 + (h10 - h00) * tx + (h01 - h00) * tz;
            return h11 + (h01 - h11) * (1f - tx) + (h10 - h11) * (1f - tz);
        }

        public Vector3 Ground(Vector3 p) { p.y = Height(p.x, p.z); return p; }

        void Configure(int idx)
        {
            index = idx;
            origin = new Vector3(idx * MapSpacing, 0, 0);
            if (idx == Dungeon.MapIndex)
            {
                mapName = Loc.T("Podzemí Nevreth"); villageName = Loc.T("Podzemí Nevreth");
                villageRadius = -100f; squareVillage = false;
                townSpawn = origin + Dungeon.EntranceLocal;
                portalPos = origin + new Vector3(0, 0, -9999f);
                waterLevel = -50f;
                fogColor = new Color(0.09f, 0.08f, 0.12f);
                villageMusic = "nevreth_mystery"; wildMusic = "nevreth_mystery";
                bossLairs = new[] { origin + Dungeon.BossLocal };
                zones = new Zone[0];
                return;
            }
            if (idx == Mine.MapIndex)
            {
                mapName = Loc.T("Doly Černé rudy"); villageName = Loc.T("Doly Černé rudy");
                villageRadius = -100f; squareVillage = false;
                townSpawn = origin + Mine.EntranceLocal;
                portalPos = origin + new Vector3(0, 0, -9999f);
                waterLevel = -50f;
                fogColor = new Color(0.1f, 0.08f, 0.09f);
                villageMusic = "nevreth_mystery"; wildMusic = "nevreth_mystery";
                bossLairs = new[] { origin + Mine.BossLocal };
                zones = new Zone[0];
                return;
            }
            if (idx == Temple.MapIndex)
            {
                mapName = Loc.T("Zapečetěný chrám"); villageName = Loc.T("Zapečetěný chrám");
                villageRadius = -100f; squareVillage = false;
                townSpawn = origin + Temple.EntranceLocal;
                portalPos = origin + new Vector3(0, 0, -9999f);
                waterLevel = -50f;
                fogColor = new Color(0.12f, 0.06f, 0.06f);
                villageMusic = "temple_rock"; wildMusic = "temple_rock";
                bossLairs = new[] { origin + Temple.BossLocal };
                zones = new Zone[0];
                return;
            }
            if (idx == Forest.MapIndex)
            {
                size = 800f; res = 321;
                mapName = Loc.T("Les šepotů"); villageName = Loc.T("Tábořiště hajných");
                villageRadius = -100f; squareVillage = false;
                townSpawn = origin + Forest.CampLocal + new Vector3(-1f, 0, 3.5f);
                portalPos = origin + new Vector3(0, 0, -9999f);   // jen Teleportér
                waterLevel = Forest.WaterLevel;
                fogColor = new Color(0.42f, 0.54f, 0.5f);
                villageMusic = "forest_camp"; wildMusic = "forest_whispers";
                bossLairs = new Vector3[0];
                zones = Forest.Zones();
                foreach (var zz in zones) zz.map = this;
                return;
            }
            if (idx == SoulTree.MapIndex)
            {
                size = 300f; res = 241;
                mapName = Loc.T("Strom duší"); villageName = Loc.T("Strom duší");
                villageRadius = -100f; squareVillage = false;
                townSpawn = origin + SoulTree.EntranceLocal;
                portalPos = origin + new Vector3(0, 0, -9999f);
                waterLevel = -200f;
                fogColor = new Color(0.05f, 0.15f, 0.16f);
                villageMusic = "soul_tree"; wildMusic = "soul_tree";
                bossLairs = new[] { origin + SoulTree.BossLocal };
                zones = new Zone[0];
                return;
            }
            if (idx == Kaleth.MapIndex)
            {
                mapName = Loc.T("Přístav Kaleth"); villageName = Loc.T("Přístav Kaleth");
                villageRadius = 60f; squareVillage = false;
                townSpawn = origin + Kaleth.TeleporterLocal + new Vector3(0, 0, -4f);
                portalPos = origin + new Vector3(0, 0, -9999f);   // portál tu není, jen Teleportér
                waterLevel = Kaleth.WaterLevel;
                fogColor = new Color(0.8f, 0.8f, 0.78f);   // světlejší než písek, ať duny v dálce nesplývají s oblohou
                villageMusic = "kaleth_harbour"; wildMusic = "kaleth_dunes";
                bossLairs = new[] { Kaleth.BossWorld };
                zones = new Zone[0];
                return;
            }
            if (idx == ValleyIndex)
            {
                size = 800f; res = 321;
                mapName = Loc.T("Údolí orků – Puertono"); villageName = Loc.T("Chrám Puertono");
                villageRadius = 56f; squareVillage = false;
                townSpawn = origin + OrcValleyBuilder.TeleporterLocal[0] + new Vector3(0, 0, 3f);   // příchod: Jižní tábořiště (vnější pásmo)
                portalPos = origin + new Vector3(0, 0, -9999f);   // portál tu není, jen Teleportéři
                waterLevel = -6.5f;
                fogColor = new Color(0.66f, 0.6f, 0.52f);
                villageMusic = "valley_mix_camp"; wildMusic = "valley_mix_war";
                bossLairs = new[] { origin + BossWarlordLocal };
                zones = new[]
                {
                    new Zone { name = Loc.T("Chrámové předhůří"), rMin = 64, rMax = 130, mobs = new[] { "orc_templar", "orc_templar", "orc_blood_priest", "orc_doombringer" }, metin = "metin_curse", groups = 14, metins = 3 },
                    new Zone { name = Loc.T("Tábořiště Krvavých klů"), rMin = 130, rMax = 210, mobs = new[] { "orc_veteran", "orc_raider", "orc_brute" }, metin = "metin_ruin", groups = 20, metins = 4 },
                    new Zone { name = Loc.T("Totemová rokle"), rMin = 210, rMax = 290, mobs = new[] { "orc_hunter", "orc_berserker", "orc_shaman" }, metin = "metin_blood", groups = 24, metins = 4 },
                    new Zone { name = Loc.T("Okraj údolí"), rMin = 290, rMax = 560, mobs = new[] { "orc_scout", "orc_scout", "orc_slinger", "orc_warrior" }, metin = "metin_war", groups = 26, metins = 4 },
                    // v0.10: přechodové pásmo Lv 50–55 na SZ okraji údolí (tady hráč doroste na vstup do chrámu)
                    new Zone { name = Loc.T("Popelavá pláň"), center = AshPlainLocal, radius = AshPlainRadius, mobs = new[] { "orc_ash_guard", "orc_ash_guard", "orc_ash_archer", "orc_ravager" }, metin = "metin_ash", groups = 10, metins = 2 },
                };
                foreach (var zz in zones) zz.map = this;
                return;
            }
            if (idx == 0)
            {
                mapName = Loc.T("Reeka"); villageName = Loc.T("Vesnice Reeka");
                villageRadius = VillageRadius; squareVillage = false;
                townSpawn = new Vector3(0, 0, -8f);
                portalPos = new Vector3(192f, 0, -192f);
                waterLevel = -3.6f;
                fogColor = new Color(0.72f, 0.78f, 0.82f);
                villageMusic = "reeka_calm_village"; wildMusic = "reeka_calm_fields";
                bossLairs = new[] { BossWolfLair, BossApeLair };
                zones = new[]
                {
                    new Zone { name = Loc.T("Okolí vesnice"), rMin = 50, rMax = 95, mobs = new[] { "wild_dog", "wild_dog", "wolf", "alpha_wolf" }, metin = "metin_sorrow", groups = 16, metins = 3 },
                    new Zone { name = Loc.T("Vlčí pláně"), rMin = 95, rMax = 140, mobs = new[] { "blue_wolf", "wild_boar", "alpha_blue_wolf" }, metin = "metin_combat", groups = 16, metins = 3 },
                    new Zone { name = Loc.T("Medvědí lesy"), rMin = 140, rMax = 185, mobs = new[] { "red_boar", "bear", "grey_wolf" }, metin = "metin_battle", groups = 16, metins = 3 },
                    new Zone { name = Loc.T("Tygří hory"), rMin = 185, rMax = 228, mobs = new[] { "grizzly", "tiger", "oath_soldier", "white_tiger", "oath_general" }, metin = "metin_greed", groups = 16, metins = 3 },
                };
            }
            else
            {
                mapName = Loc.T("Soden"); villageName = Loc.T("Vesnice Soden");
                villageRadius = 44f; squareVillage = true;
                townSpawn = origin + new Vector3(0, 0, -30f);
                portalPos = origin + new Vector3(0, 0, -200f);   // brána do Reeky na jihu mapy, na konci jižní cesty
                waterLevel = -7.5f;
                fogColor = new Color(0.86f, 0.78f, 0.62f);
                villageMusic = "soden_rock_village"; wildMusic = "soden_rock_steppe";
                bossLairs = new[] { origin + new Vector3(150f, 0, 150f) };
                zones = new[]
                {
                    new Zone { name = Loc.T("Pláně Rudých tesáků"), rMin = 70, rMax = 120, mobs = new[] { "savage_minion", "savage_minion", "savage_infantry", "savage_archer" }, metin = "metin_black", groups = 16, metins = 3 },
                    new Zone { name = Loc.T("Kaňon Popelavé mlhy"), rMin = 120, rMax = 175, mobs = new[] { "savage_general", "blackwind_soldier", "blackwind_archer" }, metin = "metin_darkness", groups = 16, metins = 3 },
                    new Zone { name = Loc.T("Výšiny Kostěného klanu"), rMin = 175, rMax = 228, mobs = new[] { "bestial_soldier", "bestial_archer", "bestial_maniac" }, metin = "metin_jealousy", groups = 15, metins = 3 },
                };
            }
            foreach (var z in zones) z.map = this;
        }

        /// <summary>v0.17.0 (O2): jen popis mapy (jméno, spawn, zóny, výška z RawHeight) – levné, dělá se pro všechny mapy při startu.</summary>
        public void Prepare(int idx)
        {
            Configure(idx);
            if (idx == 0) I = this;
            if (!All.Contains(this)) All.Add(this);
            All.Sort((a, b) => a.index.CompareTo(b.index));
            cell = size / (res - 1);
        }

        /// <summary>Terén je postavený (mesh, textura, kolize, minimapa).</summary>
        public bool Built => heights != null;

        /// <summary>v0.17.0 (O3): pole terénu spočítaná mimo hlavní vlákno.</summary>
        public class TerrainArrays { public float[,] heights; public Vector3[] verts; public Vector2[] uvs; public int[] tris; }

        /// <summary>Výšky, vrcholy a trojúhelníky terénu – čistá matematika, smí běžet na pracovním vlákně (řádky paralelně).</summary>
        public TerrainArrays ComputeTerrain()
        {
            int n = res;
            var d = new TerrainArrays { heights = new float[n, n], verts = new Vector3[n * n], uvs = new Vector2[n * n], tris = new int[(n - 1) * (n - 1) * 6] };
            System.Threading.Tasks.Parallel.For(0, n, StepRunner.Threads, z =>
            {
                for (int x = 0; x < n; x++)
                {
                    float lx = -half + x * cell, lz = -half + z * cell;
                    float h = RawHeight(lx, lz);
                    d.heights[x, z] = h;
                    d.verts[z * n + x] = new Vector3(lx, h, lz);
                    d.uvs[z * n + x] = new Vector2(x / (float)(n - 1), z / (float)(n - 1));
                }
            });
            int ti = 0;
            for (int z = 0; z < n - 1; z++)
                for (int x = 0; x < n - 1; x++)
                {
                    int a = z * n + x, b = a + 1, c = a + n, e = c + 1;
                    // Strom duší: mezi větvemi je propast – trojúhelníky dál než okraj větve se vynechají
                    if (IsSoulTree && SoulTree.Void(d.verts[a]) && SoulTree.Void(d.verts[b]) && SoulTree.Void(d.verts[c]) && SoulTree.Void(d.verts[e])) continue;
                    d.tris[ti++] = a; d.tris[ti++] = c; d.tris[ti++] = b;
                    d.tris[ti++] = b; d.tris[ti++] = c; d.tris[ti++] = e;
                }
            if (ti < d.tris.Length) System.Array.Resize(ref d.tris, ti);
            return d;
        }

        public void Build(int idx)
        {
            if (All.Count == 0 || !All.Contains(this) || index != idx) Prepare(idx);
            StepRunner.RunAll(TerrainSteps(ComputeTerrain()));
            AddCollider();
        }

        GameObject terrainGo;
        public Mesh TerrainMesh { get; private set; }
        /// <summary>Kolize terénu (mesh už upečený jinde, např. na pracovním vlákně přes Physics.BakeMesh).</summary>
        public void AddCollider() { if (terrainGo != null && terrainGo.GetComponent<MeshCollider>() == null) terrainGo.AddComponent<MeshCollider>().sharedMesh = TerrainMesh; }

        /// <summary>Hlavní vlákno: mesh, textura, materiál, minimapa (kolize zvlášť přes AddCollider).</summary>
        public System.Collections.IEnumerator TerrainSteps(TerrainArrays d)
        {
            int idx = index;
            var verts = d.verts; var uvs = d.uvs; var tris = d.tris;
            var mesh = new Mesh { name = Loc.T("Terrain") + idx, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.vertices = verts; mesh.uv = uvs; mesh.triangles = tris;
            yield return null;
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            yield return null;

            TerrainMesh = mesh;
            var go = terrainGo = new GameObject("Terrain " + mapName);
            go.transform.SetParent(transform, false);
            go.transform.position = origin;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            heights = d.heights;   // teprve teď je terén „postavený“ (Built)
            int tsz = size > Size ? 1536 : 1024;
            TexCache.Init();
            var read = System.Threading.Tasks.Task.Run(() => TexCache.Read("terrain" + idx, tsz, TextureFormat.RGB24, true));
            yield return read;
            var tsw = System.Diagnostics.Stopwatch.StartNew();
            var tex = TexCache.Create(read.Result, tsz, TextureFormat.RGB24, true);
            if (tex == null)
            {
                // první spuštění verze: barvy spočítat na pracovních vláknech
                var paint = System.Threading.Tasks.Task.Run(() => TexturePixels(tsz));
                yield return paint;
                tex = new Texture2D(tsz, tsz, TextureFormat.RGB24, true);
                tex.SetPixels32(paint.Result); tex.Apply(true);
                yield return null;
                TexCache.Save("terrain" + idx, tex);
            }
            tex.wrapMode = TextureWrapMode.Clamp; tex.filterMode = FilterMode.Trilinear; tex.anisoLevel = 4;
            TexMs += tsw.ElapsedMilliseconds;
            yield return null;
            int kind = IsDungeon ? 2 : index == 0 || IsForest ? 0 : IsKaleth ? 3 : 1;
            if (!detailCache.TryGetValue(kind, out var det) || det.Item1 == null)
            {
                var pix = System.Threading.Tasks.Task.Run(() => DetailPixels(kind));   // v0.29.1: 100–170 ms, proto mimo hlavní vlákno
                yield return pix;
                var ta = DetailTexture(pix.Result.Item1, false);
                yield return null;
                det = (ta, DetailTexture(pix.Result.Item2, true));
                detailCache[kind] = det;
                yield return null;
            }
            var (detail, detailN) = det;
            go.AddComponent<MeshRenderer>().sharedMaterial = M2.Res.Terrain(tex, detail, detailN, size / (IsDungeon ? 5f : 6.4f));
            yield return null;
            minimapTex = TexCache.Load("minimap" + idx, 256, TextureFormat.RGB24, false);
            if (minimapTex == null)
            {
                var mini = System.Threading.Tasks.Task.Run(() => MinimapPixels(256));
                yield return mini;
                minimapTex = MinimapTexture(mini.Result, 256);
                TexCache.Save("minimap" + idx, minimapTex);
            }
            minimapTex.wrapMode = TextureWrapMode.Clamp; minimapTex.hideFlags = HideFlags.DontSave;
        }

        Color GroundColor(float lx, float lz, float h, float noise)
        {
            float r = Mathf.Sqrt(lx * lx + lz * lz);
            float p = PathDistance(lx, lz);
            float pathA = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(2.2f, 4.2f + noise, p));
            Color c;
            if (IsDungeon)
            {
                // tmavý kámen, podlaha s dlažbou
                float od = Dungeon.OutsideDistance(Dungeon.AreasOf(index), lx, lz);
                if (IsSoulTree) return SoulTree.GroundColor(lx, lz, noise);
                if (IsMine)
                {
                    // doly: udusaná hlína a štěrk, stěny tmavá skála s fialovými žilkami Černé rudy
                    Color mf = Color.Lerp(new Color(0.27f, 0.21f, 0.16f), new Color(0.36f, 0.29f, 0.22f), noise);
                    if (Mathf.PerlinNoise(lx * 0.9f, lz * 0.9f) > 0.68f) mf *= 0.82f;
                    Color mw = Color.Lerp(new Color(0.13f, 0.11f, 0.12f), new Color(0.22f, 0.19f, 0.19f), noise);
                    float vein = Mathf.PerlinNoise(lx * 0.35f + 11f, lz * 0.35f + 5f);
                    if (vein > 0.7f) mw = Color.Lerp(mw, new Color(0.4f, 0.2f, 0.6f), (vein - 0.7f) * 2.2f);
                    c = Color.Lerp(mf, mw, Mathf.InverseLerp(-0.2f, 1.2f, od));
                    c.a = 1f;
                    return c;
                }
                if (IsTemple)
                {
                    // chrám: tmavé čedičové desky (3 m), mezi nimi rudé spáry; stěny černé s nádechem do ruda
                    Color tf = Color.Lerp(new Color(0.19f, 0.16f, 0.17f), new Color(0.26f, 0.22f, 0.22f), noise);
                    float gx = Mathf.Abs(Mathf.Repeat(lx, 4f) - 2f), gz = Mathf.Abs(Mathf.Repeat(lz, 4f) - 2f);
                    if (Mathf.Max(gx, gz) > 1.72f) tf = Color.Lerp(tf, new Color(0.42f, 0.1f, 0.08f), 0.55f);
                    else if ((Mathf.FloorToInt(lx / 4f) + Mathf.FloorToInt(lz / 4f)) % 2 == 0) tf *= 0.92f;
                    Color tw = Color.Lerp(new Color(0.11f, 0.09f, 0.1f), new Color(0.2f, 0.15f, 0.15f), noise);
                    c = Color.Lerp(tf, tw, Mathf.InverseLerp(-0.2f, 1.2f, od));
                    c.a = 1f;
                    return c;
                }
                Color floor = Color.Lerp(new Color(0.24f, 0.22f, 0.24f), new Color(0.32f, 0.3f, 0.3f), noise);
                bool tile = (Mathf.FloorToInt(lx / 2f) + Mathf.FloorToInt(lz / 2f)) % 2 == 0;
                if (tile) floor *= 0.9f;
                Color wall = Color.Lerp(new Color(0.16f, 0.15f, 0.19f), new Color(0.26f, 0.24f, 0.28f), noise);
                c = Color.Lerp(floor, wall, Mathf.InverseLerp(-0.2f, 1.2f, od));
                c.a = 1f;
                return c;
            }
            if (IsKaleth) return Kaleth.GroundColor(this, lx, lz, h, noise, pathA);
            if (IsForest) return Forest.GroundColor(this, lx, lz, h, noise, pathA);
            if (index == ValleyIndex)
            {
                // vyprahlá olivová tráva na okraji, k chrámu spálená rudohnědá zem, skály šedé; nádvoří z tmavých kamenných desek
                Color grass = Color.Lerp(new Color(0.4f, 0.42f, 0.22f), new Color(0.5f, 0.48f, 0.26f), noise);
                Color dry = Color.Lerp(new Color(0.52f, 0.44f, 0.3f), new Color(0.6f, 0.5f, 0.34f), noise);
                Color scorched = Color.Lerp(new Color(0.34f, 0.26f, 0.22f), new Color(0.42f, 0.32f, 0.26f), noise);
                Color dirt = Color.Lerp(new Color(0.48f, 0.38f, 0.27f), new Color(0.56f, 0.45f, 0.32f), noise);
                Color rock = Color.Lerp(new Color(0.4f, 0.39f, 0.38f), new Color(0.52f, 0.5f, 0.48f), noise);
                float patch = Mathf.PerlinNoise(lx * 0.018f + 7f, lz * 0.018f + 70f);
                c = Color.Lerp(grass, dry, Mathf.InverseLerp(0.35f, 0.7f, patch));
                c = Color.Lerp(c, scorched, Mathf.InverseLerp(230f, 90f, r) * 0.85f);
                // Popelavá pláň: šedý popel a spálená zem
                float ashD = new Vector2(lx - AshPlainLocal.x, lz - AshPlainLocal.y).magnitude;
                c = Color.Lerp(c, Color.Lerp(new Color(0.3f, 0.28f, 0.27f), new Color(0.38f, 0.35f, 0.33f), noise), Mathf.InverseLerp(AshPlainRadius + 14f, AshPlainRadius - 10f, ashD) * 0.9f);
                c = Color.Lerp(c, dirt, pathA);
                if (r < villageRadius + 1f)
                {
                    bool tile = (Mathf.FloorToInt(lx / 3f) + Mathf.FloorToInt(lz / 3f)) % 2 == 0;
                    Color slab = Color.Lerp(new Color(0.42f, 0.4f, 0.4f), new Color(0.5f, 0.48f, 0.46f), noise) * (tile ? 0.93f : 1f);
                    // runový kruh kolem chrámu
                    slab = Color.Lerp(slab, new Color(0.5f, 0.24f, 0.17f), (1f - Mathf.InverseLerp(0.15f, 0.6f, Mathf.Abs(r - 44f))) * 0.85f);
                    c = Color.Lerp(c, slab, Mathf.InverseLerp(villageRadius + 1f, villageRadius - 3f, r));
                }
                float slope = Mathf.Abs(Height(origin.x + lx + 1.5f, origin.z + lz) - h) + Mathf.Abs(Height(origin.x + lx, origin.z + lz + 1.5f) - h);
                c = Color.Lerp(c, rock, Mathf.Clamp01(slope * 0.5f - 0.35f));
                c = Color.Lerp(c, rock, Mathf.InverseLerp(14f, 26f, h));
                c.a = 1f;
                return c;
            }
            if (index == 0)
            {
                Color grass = Color.Lerp(new Color(0.30f, 0.46f, 0.18f), new Color(0.42f, 0.55f, 0.22f), noise);
                Color dark = new Color(0.22f, 0.36f, 0.14f);
                Color dirt = Color.Lerp(new Color(0.52f, 0.42f, 0.28f), new Color(0.6f, 0.5f, 0.34f), noise);
                Color rock = Color.Lerp(new Color(0.42f, 0.40f, 0.38f), new Color(0.55f, 0.53f, 0.5f), noise);
                Color sand = new Color(0.68f, 0.6f, 0.45f);
                float forest = Mathf.PerlinNoise(lx * 0.02f + 50f, lz * 0.02f + 50f);
                c = Color.Lerp(grass, dark, Mathf.InverseLerp(0.5f, 0.75f, forest));
                float zone = Mathf.InverseLerp(130f, 230f, r);
                c = Color.Lerp(c, new Color(0.45f, 0.45f, 0.2f), zone * 0.35f);
                c = Color.Lerp(c, dirt, pathA);
                if (r < villageRadius + 2f) c = Color.Lerp(c, Color.Lerp(sand, dirt, 0.5f), Mathf.InverseLerp(villageRadius + 2f, villageRadius - 6f, r) * 0.75f);
                c = Color.Lerp(c, rock, Mathf.InverseLerp(10f, 22f, h));
            }
            else
            {
                // suchá step, okrová hlína, rezavé skály
                Color dry = Color.Lerp(new Color(0.58f, 0.52f, 0.3f), new Color(0.66f, 0.6f, 0.36f), noise);
                Color greenish = new Color(0.42f, 0.46f, 0.24f);
                Color dirt = Color.Lerp(new Color(0.62f, 0.44f, 0.28f), new Color(0.7f, 0.52f, 0.33f), noise);
                Color rock = Color.Lerp(new Color(0.6f, 0.42f, 0.3f), new Color(0.72f, 0.55f, 0.4f), noise);
                Color stoneFloor = new Color(0.66f, 0.62f, 0.55f);
                float moist = Mathf.PerlinNoise(lx * 0.015f + 10f, lz * 0.015f + 90f);
                c = Color.Lerp(dry, greenish, Mathf.InverseLerp(0.55f, 0.8f, moist));
                c = Color.Lerp(c, dirt, pathA);
                float sq = Mathf.Max(Mathf.Abs(lx), Mathf.Abs(lz));
                if (sq < villageRadius + 1f) c = Color.Lerp(c, stoneFloor, 0.8f);
                // terasy: svahy skalnaté
                float slope = Mathf.Abs(Height(origin.x + lx + 1.5f, origin.z + lz) - h) + Mathf.Abs(Height(origin.x + lx, origin.z + lz + 1.5f) - h);
                c = Color.Lerp(c, rock, Mathf.Clamp01(slope * 0.6f - 0.3f));
                c = Color.Lerp(c, rock, Mathf.InverseLerp(12f, 24f, h));
            }
            return c;
        }

        /// <summary>Součet času generování textur terénu (ms) – pro test výkonu.</summary>
        public static long TexMs;

        Color32[] TexturePixels(int tsize)
        {
            var px = new Color32[tsize * tsize];
            // řádky textury se počítají paralelně na všech jádrech (barva země je čistá funkce polohy)
            System.Threading.Tasks.Parallel.For(0, tsize, StepRunner.Threads, y =>
            {
                for (int x = 0; x < tsize; x++)
                {
                    float lx = -half + (x + 0.5f) / tsize * size, lz = -half + (y + 0.5f) / tsize * size;
                    float n = Mathf.PerlinNoise(lx * 0.3f, lz * 0.3f) * 0.6f + Mathf.PerlinNoise(lx * 1.3f, lz * 1.3f) * 0.4f;
                    float h = Height(origin.x + lx, origin.z + lz);
                    var c = GroundColor(lx, lz, h, n);
                    if (!IsDungeon)
                    {
                        // velké skvrny světlejší/tmavší a teplejší/chladnější – země nepůsobí jednolitě
                        float macro = Mathf.PerlinNoise(lx * 0.045f + 31f, lz * 0.045f + 17f);
                        float hue = Mathf.PerlinNoise(lx * 0.08f + 3f, lz * 0.08f + 91f) - 0.5f;
                        c *= 0.88f + macro * 0.24f;
                        c.r += hue * 0.05f; c.b -= hue * 0.04f;
                        // prohlubně tmavší (jednoduché zastínění podle okolí)
                        float around = (Height(origin.x + lx + 3f, origin.z + lz) + Height(origin.x + lx - 3f, origin.z + lz)
                                      + Height(origin.x + lx, origin.z + lz + 3f) + Height(origin.x + lx, origin.z + lz - 3f)) * 0.25f;
                        c *= Mathf.Clamp(1f + (h - around) * 0.12f, 0.82f, 1.08f);
                    }
                    c.a = 1f;
                    px[y * tsize + x] = c;
                }
            });
            return px;
        }

        // ---------- detailní textura země (opakuje se po 6,4 m, na okrajích navazuje) ----------
        static readonly Dictionary<int, (Texture2D, Texture2D)> detailCache = new Dictionary<int, (Texture2D, Texture2D)>();

        static float Hash(int x, int y, int seed)
        {
            uint h = (uint)(x * 374761393 + y * 668265263 + seed * 144665);
            h = (h ^ (h >> 13)) * 1274126177u;
            return ((h ^ (h >> 16)) & 0xffff) / 65535f;
        }

        /// <summary>Hladký šum opakující se s periodou p buněk (textura navazuje na okrajích).</summary>
        static float TileNoise(float u, float v, int p, int seed)
        {
            float fx = u * p, fy = v * p;
            int x0 = Mathf.FloorToInt(fx), y0 = Mathf.FloorToInt(fy);
            float tx = fx - x0, ty = fy - y0;
            tx = tx * tx * (3 - 2 * tx); ty = ty * ty * (3 - 2 * ty);
            int ax = ((x0 % p) + p) % p, ay = ((y0 % p) + p) % p, bx = (ax + 1) % p, by = (ay + 1) % p;
            return Mathf.Lerp(Mathf.Lerp(Hash(ax, ay, seed), Hash(bx, ay, seed), tx), Mathf.Lerp(Hash(ax, by, seed), Hash(bx, by, seed), tx), ty);
        }

        /// <summary>
        /// Šedá detailní mapa (0,5 = beze změny barvy) a její normálová mapa. kind 0 = tráva (Reeka),
        /// 1 = suchá tráva se štěrkem (Soden, údolí), 2 = kamenná dlažba (podzemí).
        /// </summary>
        static (Color[], Color[]) DetailPixels(int kind)
        {
            // 512 px na 6,4 m (podzemí 5 m): perioda 2× delší než dřív, aby opakování nebylo vidět
            const int S = 512;
            var hgt = new float[S * S];
            var rnd = new System.Random(1234 + kind);
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float u = x / (float)S, v = y / (float)S;
                    // jen jemný šum (≤ 13 cm) – velké skvrny by se opakovaly v pravidelné mřížce; ty dává textura mapy, která se neopakuje
                    float n = TileNoise(u, v, 48, kind) * 0.45f + TileNoise(u, v, 128, kind + 5) * 0.35f + TileNoise(u, v, 256, kind + 9) * 0.2f;
                    hgt[y * S + x] = n;
                }
            if (kind == 3)
            {
                // písek (Kaleth): jemná zrnitost a vlnky čeřené větrem (perioda 16 vln na dlaždici → bez švu)
                for (int y = 0; y < S; y++)
                    for (int x = 0; x < S; x++)
                    {
                        float u = x / (float)S, v = y / (float)S;
                        float wob = (TileNoise(u, v, 16, 41) - 0.5f) * 0.9f;
                        float rip = Mathf.Sin((v * 16f + wob + u * 2f) * Mathf.PI * 2f) * 0.5f + 0.5f;
                        hgt[y * S + x] = hgt[y * S + x] * 0.45f + rip * rip * 0.3f + Hash(x, y, 13) * 0.12f;
                    }
            }
            else if (kind == 2)
            {
                // dlažba: 8 × 8 kamenů s mírně nepravidelnými spárami (index kamene se na okraji zacyklí → bez švu)
                for (int y = 0; y < S; y++)
                    for (int x = 0; x < S; x++)
                    {
                        float u = x / (float)S * 8f, v = y / (float)S * 8f;
                        float wob = (TileNoise(x / (float)S, y / (float)S, 32, 77) - 0.5f) * 0.18f;
                        float gx = Mathf.Abs(Mathf.Repeat(u + wob, 1f) - 0.5f), gy = Mathf.Abs(Mathf.Repeat(v + (Mathf.FloorToInt(u) % 2) * 0.5f - wob, 1f) - 0.5f);
                        float edge = Mathf.Max(gx, gy);
                        float joint = Mathf.InverseLerp(0.44f, 0.49f, edge);
                        int col = Mathf.FloorToInt(u) & 7, row = Mathf.FloorToInt(v + (Mathf.FloorToInt(u) % 2) * 0.5f) & 7;
                        hgt[y * S + x] = hgt[y * S + x] * 0.35f + 0.45f + Hash(col, row, 5) * 0.15f - joint * 0.55f;
                    }
            }
            else
            {
                // stébla: krátké tahy (světlé a tmavé), u suché trávy řidší a s kamínky
                int blades = kind == 0 ? 10400 : 5200;   // stejná hustota jako dřív na 4× větší ploše
                for (int i = 0; i < blades; i++)
                {
                    float bx = (float)rnd.NextDouble() * S, by = (float)rnd.NextDouble() * S;
                    float ang = (float)(rnd.NextDouble() * Mathf.PI * 2), len = 4f + (float)rnd.NextDouble() * 7f;
                    float val = (float)rnd.NextDouble() < 0.55f ? 0.22f : -0.2f;
                    for (float t = 0; t < len; t += 0.5f)
                    {
                        int px = ((int)(bx + Mathf.Cos(ang) * t) % S + S) % S, py = ((int)(by + Mathf.Sin(ang) * t) % S + S) % S;
                        hgt[py * S + px] += val * (1f - t / len * 0.6f);
                    }
                }
                if (kind == 1)
                    for (int i = 0; i < 1040; i++)
                    {
                        int cx = rnd.Next(S), cy = rnd.Next(S), r = 1 + rnd.Next(3);
                        float val = 0.25f + (float)rnd.NextDouble() * 0.2f;
                        for (int dy = -r; dy <= r; dy++)
                            for (int dx = -r; dx <= r; dx++)
                                if (dx * dx + dy * dy <= r * r)
                                    hgt[((cy + dy + S) % S) * S + (cx + dx + S) % S] = Mathf.Max(hgt[((cy + dy + S) % S) * S + (cx + dx + S) % S], 0.55f + val * (1f - (dx * dx + dy * dy) / (float)(r * r + 1)));
                    }
            }
            // průměr na 0,5 a mírný kontrast, aby detail barvu jen oživil, ne změnil
            float avg = 0f; foreach (var h in hgt) avg += h; avg /= hgt.Length;
            float contrast = kind == 2 ? 0.75f : 0.6f;
            var alb = new Color[S * S];
            var nrm = new Color[S * S];
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float g = Mathf.Clamp01(0.5f + (hgt[y * S + x] - avg) * contrast);
                    alb[y * S + x] = new Color(g, g, g, 1f);
                    float dx = hgt[y * S + (x + 1) % S] - hgt[y * S + (x + S - 1) % S];
                    float dy = hgt[((y + 1) % S) * S + x] - hgt[((y + S - 1) % S) * S + x];
                    var n = new Vector3(-dx * 2.2f, -dy * 2.2f, 1f).normalized;
                    nrm[y * S + x] = new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f);
                }
            return (alb, nrm);
        }

        static Texture2D DetailTexture(Color[] px, bool linear)
        {
            int s = Mathf.RoundToInt(Mathf.Sqrt(px.Length));
            var t = new Texture2D(s, s, TextureFormat.RGBA32, true, linear) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 4, hideFlags = HideFlags.DontSave };
            t.SetPixels(px); t.Apply(true);
            return t;
        }

        Texture2D realmThumb;
        /// <summary>v0.25.0: náhled mapy pro mapu celé říše (minimapa, nebo z výšek, když mapa ještě není postavená).</summary>
        public Texture2D RealmThumb()
        {
            if (minimapTex != null) return minimapTex;
            if (realmThumb == null) realmThumb = TexCache.Load("minimap" + index, 256, TextureFormat.RGB24, false) ?? MinimapTexture(MinimapPixels(96), 96);
            return realmThumb;
        }

        static Texture2D MinimapTexture(Color[] px, int tsize)
        {
            var tex = new Texture2D(tsize, tsize, TextureFormat.RGB24, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        /// <summary>Barvy minimapy – čistý výpočet, smí běžet na pracovním vlákně.</summary>
        Color[] MinimapPixels(int tsize)
        {
            var px = new Color[tsize * tsize];
            for (int y = 0; y < tsize; y++)
                for (int x = 0; x < tsize; x++)
                {
                    float lx = -half + (x + 0.5f) / tsize * size, lz = -half + (y + 0.5f) / tsize * size;
                    float h = Height(origin.x + lx, origin.z + lz);
                    var c = GroundColor(lx, lz, h, 0.5f);
                    float shade = 0.85f + Mathf.Clamp((Height(origin.x + lx + 2, origin.z + lz + 2) - h) * -0.08f, -0.2f, 0.2f);
                    px[y * tsize + x] = c * shade;
                }
            return px;
        }

        // ---------- Zóny monster ----------
        public class Zone
        {
            public string name;
            public float rMin, rMax;
            /// <summary>Kruhové pásmo mimo prstence kolem středu mapy (radius &gt; 0), např. Popelavá pláň v údolí.</summary>
            public Vector2 center;
            public float radius;
            public bool InPocket(float lx, float lz) => radius > 0f && new Vector2(lx - center.x, lz - center.y).magnitude < radius;
            public string[] mobs;
            public string metin;
            public int groups;
            public int metins;
            public WorldMap map;
        }

        public static readonly Vector3 BossWolfLair = new Vector3(112f, 0, 108f);
        public static readonly Vector3 BossApeLair = new Vector3(-165f, 0, -160f);
        public static Vector3 BossCaptainLair => new Vector3(MapSpacing + 150f, 0, 150f);
        /// <summary>Tábor Gorthaka, vojevůdce orků (Údolí orků, pásmo Krvavých klů, severovýchod).</summary>
        public static readonly Vector3 BossWarlordLocal = new Vector3(128f, 0, 118f);
        public static Vector3 BossWarlordLair => new Vector3(ValleyIndex * MapSpacing, 0, 0) + BossWarlordLocal;

        /// <summary>Popelavá pláň (přechodové pásmo Lv 50–55) na SZ okraji Údolí orků.</summary>
        public static readonly Vector2 AshPlainLocal = new Vector2(-285f, 285f);
        public const float AshPlainRadius = 62f;

        public static bool NearAnyLair(Vector3 p, float r)
        {
            foreach (var m in All) foreach (var l in m.bossLairs) if (new Vector2(p.x - l.x, p.z - l.z).magnitude < r) return true;
            return false;
        }
    }
}
