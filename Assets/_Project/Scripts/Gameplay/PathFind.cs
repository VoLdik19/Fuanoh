using System.Collections.Generic;
using UnityEngine;

namespace M2
{
    /// <summary>
    /// v0.18.0 (U3, U7): hledání cesty kolem domů, plotů, stromů a skal. Mřížka 0,7 m se nestaví dopředu –
    /// průchodnost políčka se zjistí až při hledání (kapsle nad terénem, která nesmí nic zasáhnout), takže funguje
    /// i na mapách postavených za běhu. A* s omezeným počtem uzlů, cesta se pak narovná (vynechá body, mezi kterými je volno).
    /// </summary>
    public static class PathFind
    {
        public const float Cell = 0.7f;
        public static bool Enabled = true;
        public static int Searches, Failed;
        /// <summary>v0.27.1: poslední Find nedošel k cíli v limitu a vrátil jen cestu k nejbližšímu bodu (často u plotu).</summary>
        public static bool LastPartial;
        public static float LastMs;

        // vrstvy: vše kromě Ignore Raycast (monstra, hráči ostatních), Water a UI
        const int Mask = ~((1 << 2) | (1 << 4) | (1 << 5));
        static readonly Collider[] buf = new Collider[8];

        static bool Solid(Collider c) => c != null && !c.isTrigger && !(c is CharacterController) && c.gameObject.layer != 2 && !c.gameObject.name.StartsWith("Terrain ");

        /// <summary>Výška země v bodě: povrch pod výškou ref + 0,6 m (schod, podlaha chrámu), jinak terén.</summary>
        public static float Ground(Vector3 p, float refY)
        {
            float t = WorldMap.HeightAt(p.x, p.z);
            if (Physics.Raycast(new Vector3(p.x, refY + 0.6f, p.z), Vector3.down, out var h, 3f, Mask, QueryTriggerInteraction.Ignore) && h.point.y > t) return h.point.y;
            return t;
        }

        /// <summary>Stojí v bodě p (p.y = výška, ze které se jde) překážka pro postavu s poloměrem r?</summary>
        public static bool Blocked(Vector3 p, float r) => Blocked(p, r, out _);
        public static bool Blocked(Vector3 p, float r, out float ground)
        {
            ground = p.y;
            var m = WorldMap.At(p);
            if (m != null && m.IsDungeon) { ground = WorldMap.HeightAt(p.x, p.z); return !Dungeon.Walkable(p, r * 0.7f); }
            float g = ground = Ground(p, p.y);
            var a = new Vector3(p.x, g + 0.45f + r, p.z); var b = new Vector3(p.x, g + 1.7f, p.z);
            int n = Physics.OverlapCapsuleNonAlloc(a, b, r, buf, Mask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++) if (Solid(buf[i])) return true;
            return false;
        }

        /// <summary>Dá se jít rovně z a do b (nic v cestě)?</summary>
        public static bool Clear(Vector3 a, Vector3 b, float r)
        {
            var m = WorldMap.At(a);
            Vector3 d = b - a; d.y = 0; float len = d.magnitude;
            if (len < 0.05f) return true;
            if (m != null && m.IsDungeon)
            {
                for (float s = 0.5f; s < len; s += 0.5f) if (!Dungeon.Walkable(a + d * (s / len), r * 0.7f)) return false;
                return true;
            }
            // v0.27.1: kapsle ve výšce pasu jde po sklonu od a do b. Dřív byla vodorovná ve výšce vyššího konce – na svahu
            // (tábor Gorthaka o 2,7 m výš) letěla nad palisádou, rovná čára vyšla volná a postava se zasekla o plot.
            Vector3 d3 = b - a; float len3 = d3.magnitude;
            var p0 = new Vector3(a.x, a.y + 0.45f + r, a.z); var p1 = new Vector3(a.x, a.y + 1.7f, a.z);
            var hits = Physics.CapsuleCastAll(p0, p1, r, d3 / len3, len3, Mask, QueryTriggerInteraction.Ignore);
            foreach (var h in hits) if (Solid(h.collider)) return false;
            return true;
        }

        // ---------------------------------------------------------------- v0.27.0 (O6): předpočítaná mřížka
        /// <summary>
        /// Při stavbě venkovní mapy se do bitové mřížky (0,7 m) poznačí, kde poblíž stojí nějaká pevná překážka (obrys kolizí
        /// zvětšený o GridMargin). Políčko mimo poznačená místa je určitě volné a jeho výška je výška terénu – hledání cesty pak
        /// nemusí pro většinu políček volat fyziku. Poznačená políčka se dál ověřují přesně (mosty, schody, více pater).
        /// Podzemí, chrám a doly mají vlastní průchodnost, mřížku nepotřebují.
        /// </summary>
        public const float GridMargin = 1.3f;
        public static bool UseGrid = true;
        public static int GridHits, GridMisses;
        class Grid { public float x0, z0; public int n; public System.Collections.BitArray maybe; }
        static readonly Dictionary<int, Grid> grids = new Dictionary<int, Grid>();
        public static bool HasGrid(int map) => grids.ContainsKey(map);

        public static void Prepare(WorldMap map)
        {
            if (map == null || map.IsDungeon) return;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            Physics.SyncTransforms();
            var g = new Grid { x0 = map.origin.x - map.half, z0 = map.origin.z - map.half, n = Mathf.CeilToInt(map.MapSize / Cell) + 1 };
            g.maybe = new System.Collections.BitArray(g.n * g.n);
            var cols = Physics.OverlapBox(new Vector3(map.origin.x, 0f, map.origin.z), new Vector3(map.half, 500f, map.half), Quaternion.identity, Mask, QueryTriggerInteraction.Ignore);
            int marked = 0;
            foreach (var c in cols)
            {
                if (!Solid(c)) continue;
                var b = c.bounds;
                int ax = Mathf.Max(0, Mathf.FloorToInt((b.min.x - GridMargin - g.x0) / Cell)), bx = Mathf.Min(g.n - 1, Mathf.CeilToInt((b.max.x + GridMargin - g.x0) / Cell));
                int az = Mathf.Max(0, Mathf.FloorToInt((b.min.z - GridMargin - g.z0) / Cell)), bz = Mathf.Min(g.n - 1, Mathf.CeilToInt((b.max.z + GridMargin - g.z0) / Cell));
                if ((long)(bx - ax + 1) * (bz - az + 1) > (long)g.n * g.n / 4) continue;   // obří kolize (deska přes půl mapy) – ověří se živě přes Blocked jen tam, kde je opravdu
                for (int z = az; z <= bz; z++)
                    for (int x = ax; x <= bx; x++) { int k = z * g.n + x; if (!g.maybe[k]) { g.maybe[k] = true; marked++; } }
            }
            grids[map.index] = g;
            LastPrepare = map.index + ": " + cols.Length + " kolizí, " + marked + " / " + (g.n * g.n) + " políček poblíž překážek, " + sw.ElapsedMilliseconds + " ms";
        }
        public static string LastPrepare = "";

        /// <summary>true = políčko je podle mřížky určitě volné (mřížka pro tu mapu existuje a poblíž nic nestojí).</summary>
        static bool SurelyFree(Grid g, Vector3 p)
        {
            int x = Mathf.RoundToInt((p.x - g.x0) / Cell), z = Mathf.RoundToInt((p.z - g.z0) / Cell);
            if (x < 1 || z < 1 || x >= g.n - 1 || z >= g.n - 1) return false;
            // sousední políčka taky (zaokrouhlení mezi mřížkou hledání a touto mřížkou)
            int k = z * g.n + x;
            return !g.maybe[k] && !g.maybe[k + 1] && !g.maybe[k - 1] && !g.maybe[k + g.n] && !g.maybe[k - g.n];
        }

        struct Node { public int px, pz; public float g, y; }

        /// <summary>Cesta z from do to (body na zemi). Null, když cesta není (nebo je moc dlouhá).</summary>
        public static List<Vector3> Find(Vector3 from, Vector3 to, float r, int maxNodes = 5000)
        {
            LastPartial = false;
            if (!Enabled) return null;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            Searches++;
            try
            {
                // cíl v překážce (klik na dům) → nejbližší volné políčko k cíli
                Vector3 goal = to;
                goal.y = Ground(goal, to.y + 0.3f);
                if (Blocked(goal, r))
                {
                    bool found = false;
                    for (float rad = Cell; rad <= 6f && !found; rad += Cell)
                        for (int k = 0; k < 12 && !found; k++)
                        {
                            float ang = k / 12f * Mathf.PI * 2f;
                            var c = to + new Vector3(Mathf.Cos(ang), 0, Mathf.Sin(ang)) * rad;
                            if (!Blocked(c, r, out float cy)) { goal = c; goal.y = cy; found = true; }
                        }
                    if (!found) { Failed++; return null; }
                }
                Vector3 origin = from;
                int Gx(Vector3 p) => Mathf.RoundToInt((p.x - origin.x) / Cell);
                int Gz(Vector3 p) => Mathf.RoundToInt((p.z - origin.z) / Cell);
                Vector3 W(int x, int z) => new Vector3(origin.x + x * Cell, origin.y, origin.z + z * Cell);
                int gx = Gx(goal), gz = Gz(goal);
                long Key(int x, int z) => ((long)x << 32) ^ (uint)z;
                var walk = new Dictionary<long, bool>();
                var gy = new Dictionary<long, float>();
                float refY = from.y;
                var fm = WorldMap.At(from);
                grids.TryGetValue(fm != null ? fm.index : -1, out var grid);
                if (!UseGrid || r > GridMargin - Cell) grid = null;
                bool Free(int x, int z)
                {
                    long k = Key(x, z);
                    if (walk.TryGetValue(k, out bool f)) return f;
                    var w = W(x, z); w.y = refY;
                    if (grid != null && SurelyFree(grid, w)) { GridHits++; gy[k] = WorldMap.HeightAt(w.x, w.z); walk[k] = true; return true; }
                    if (grid != null) GridMisses++;
                    f = !Blocked(w, r, out float yy) || (x == 0 && z == 0);
                    gy[k] = yy; walk[k] = f; return f;
                }
                float Y(int x, int z) => gy.TryGetValue(Key(x, z), out float v) ? v : refY;
                var open = new SortedSet<(float f, int id)>();
                var nodes = new List<Node>();
                var parent = new List<int>();
                var best = new Dictionary<long, int>();
                float H(int x, int z) { float dx = Mathf.Abs(x - gx), dz = Mathf.Abs(z - gz); return (Mathf.Max(dx, dz) + 0.414f * Mathf.Min(dx, dz)) * Cell; }
                nodes.Add(new Node { px = 0, pz = 0, g = 0, y = from.y }); parent.Add(-1); best[Key(0, 0)] = 0;
                open.Add((H(0, 0), 0));
                int goalId = -1, closest = 0; float closestH = H(0, 0);
                var closed = new HashSet<int>();
                while (open.Count > 0 && nodes.Count < maxNodes)
                {
                    var cur = open.Min; open.Remove(cur);
                    int id = cur.id;
                    if (!closed.Add(id)) continue;
                    var n = nodes[id];
                    refY = n.y;
                    if (n.px == gx && n.pz == gz) { goalId = id; break; }
                    float h0 = H(n.px, n.pz);
                    if (h0 < closestH) { closestH = h0; closest = id; }
                    for (int dx = -1; dx <= 1; dx++)
                        for (int dz = -1; dz <= 1; dz++)
                        {
                            if (dx == 0 && dz == 0) continue;
                            int x = n.px + dx, z = n.pz + dz;
                            if (!Free(x, z)) continue;
                            if (dx != 0 && dz != 0 && (!Free(n.px + dx, n.pz) || !Free(n.px, n.pz + dz))) continue;   // neřezat rohy
                            // prudký svah = nedá se projít
                            if (Mathf.Abs(Y(x, z) - n.y) > Cell * 1.2f) continue;
                            float g = n.g + ((dx != 0 && dz != 0) ? 1.414f : 1f) * Cell;
                            long k = Key(x, z);
                            if (best.TryGetValue(k, out int ex) && nodes[ex].g <= g) continue;
                            nodes.Add(new Node { px = x, pz = z, g = g, y = Y(x, z) }); parent.Add(id);
                            int nid = nodes.Count - 1; best[k] = nid;
                            open.Add((g + H(x, z), nid));
                        }
                }
                LastPartial = goalId < 0;
                if (goalId < 0)
                {
                    // cíl nedosažen v limitu – dojít aspoň co nejblíž, když je to blíž než start
                    if (closest == 0) { Failed++; return null; }
                    goalId = closest;
                }
                var pts = new List<Vector3>();
                for (int i = goalId; i >= 0; i = parent[i]) { var w = W(nodes[i].px, nodes[i].pz); w.y = nodes[i].y; pts.Add(w); }
                pts.Reverse();
                pts[0] = from;
                if (best.TryGetValue(Key(gx, gz), out int gid) && gid == goalId) pts[pts.Count - 1] = goal;
                // narovnat: z každého bodu skočit na nejvzdálenější, na který je volno
                var outp = new List<Vector3>();
                int a = 0;
                while (a < pts.Count - 1)
                {
                    int b = pts.Count - 1;
                    while (b > a + 1 && !Clear(pts[a], pts[b], r * 0.9f)) b--;
                    outp.Add(pts[b]); a = b;
                }
                return outp;
            }
            finally { LastMs = (float)sw.Elapsed.TotalMilliseconds; }
        }
    }
}
