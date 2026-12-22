using System.Collections.Generic;
using UnityEngine;

namespace M2
{
    /// <summary>
    /// v0.20.0 (Q3): sběr z mapy. Úkol „Natrhej / Najdi N“ rozmístí v pásmu svítící věci (jen pro tohoto hráče),
    /// hráč na ně klikne, dojde k nim a 2 s sbírá – pohyb, útok nebo zásah sběr přeruší.
    /// Sady: byliny (Medvědí lesy), zásoby karavany (Kaňon Popelavé mlhy), úlomky klíče (Popelavá pláň).
    /// </summary>
    public static class Gather
    {
        public const float Seconds = 2f, Range = 2.2f;
        public const int Extra = 6;   // víc věcí, než úkol chce, ať se nemusí hledat poslední

        public struct Set
        {
            public string id, zone, itemName;
            public int map, seed;
        }

        public static readonly Set[] Sets =
        {
            new Set { id = "herbs", map = 0, zone = "Medvědí lesy", itemName = "Mateřídouška", seed = 4101 },
            new Set { id = "supplies", map = 1, zone = "Kaňon Popelavé mlhy", itemName = "Bedna se zásobami", seed = 4202 },
            new Set { id = "shards", map = WorldMap.ValleyIndex, zone = "Popelavá pláň", itemName = "Úlomek klíče", seed = 4303 },
            new Set { id = "glowcaps", map = Forest.MapIndex, zone = "Houbový palouk", itemName = "Šepotka", seed = 4404 },
        };

        public static Set? Find(string id)
        {
            foreach (var s in Sets) if (s.id == id) return s;
            return null;
        }

        static readonly Dictionary<string, List<GatherNode>> nodes = new Dictionary<string, List<GatherNode>>();
        static readonly Dictionary<string, HashSet<int>> taken = new Dictionary<string, HashSet<int>>();
        public static IEnumerable<GatherNode> All { get { foreach (var l in nodes.Values) foreach (var n in l) if (n != null) yield return n; } }

        /// <summary>Volá se 2× za s: rozmístí věci pro přijaté úkoly na mapě, kde hráč je, a uklidí ostatní.</summary>
        public static void Tick(LocalPlayer p)
        {
            if (p == null || p.ch == null || World.I == null) return;
            var want = new HashSet<string>();
            int here = WorldMap.At(p.transform.position)?.index ?? -1;
            foreach (var q in Quests.Active(p.ch.data))
                if (q.type == QuestType.Gather && !Quests.Done(q, p.ch))
                {
                    var s = Find(q.target);
                    if (s.HasValue && s.Value.map == here) want.Add(q.target);
                }
            foreach (var id in new List<string>(nodes.Keys))
                if (!want.Contains(id)) Clear(id);
            foreach (var id in want)
                if (!nodes.ContainsKey(id)) Spawn(Find(id).Value);
        }

        public static void Clear(string id)
        {
            if (!nodes.TryGetValue(id, out var l)) return;
            foreach (var n in l) if (n != null) Object.Destroy(n.gameObject);
            nodes.Remove(id);
        }

        /// <summary>Nový úkol stejné sady = všechno znovu k sebrání.</summary>
        public static void ResetTaken(string id) { taken.Remove(id); Clear(id); }

        /// <summary>Body v pásmu (pro test a navigaci i bez postavené mapy).</summary>
        public static List<Vector3> Points(Set s)
        {
            var res = new List<Vector3>();
            WorldMap map = s.map < WorldMap.All.Count ? WorldMap.All[s.map] : null;
            if (map == null) return res;
            WorldMap.Zone zone = null;
            foreach (var z in map.zones) if (z.name == Loc.T(s.zone)) zone = z;
            if (zone == null) return res;
            var rng = new System.Random(s.seed);
            int n = 0;
            foreach (var q in Quests.List) if (q.type == QuestType.Gather && q.target == s.id) n = q.count;
            n += Extra;
            for (int i = 0; i < n; i++) res.Add(World.RandomPointInZone(rng, zone));
            return res;
        }

        static void Spawn(Set s)
        {
            var l = new List<GatherNode>();
            if (!taken.TryGetValue(s.id, out var t)) taken[s.id] = t = new HashSet<int>();
            var pts = Points(s);
            var root = World.I.transform;
            for (int i = 0; i < pts.Count; i++)
            {
                if (t.Contains(i)) continue;
                l.Add(GatherNode.Create(root, s, i, pts[i]));
            }
            nodes[s.id] = l;
        }

        /// <summary>Hráč dosbíral věc: postup úkolu +1.</summary>
        public static void Collected(LocalPlayer p, GatherNode n)
        {
            if (n == null) return;
            if (!taken.TryGetValue(n.setId, out var t)) taken[n.setId] = t = new HashSet<int>();
            t.Add(n.index);
            if (nodes.TryGetValue(n.setId, out var l)) l.Remove(n);
            FX.Ring(n.transform.position, 1.2f, n.glow);
            Object.Destroy(n.gameObject);
            var d = p.ch.data;
            foreach (var q in Quests.Active(d))
            {
                if (q.type != QuestType.Gather || q.target != n.setId) continue;
                int cur = Mathf.Min(q.count, Quests.RawProgress(d, q) + 1);
                Quests.SetProgress(d, q, cur);
                p.ch.Msg(Loc.T("Úkol „") + q.title + "“: " + cur + "/" + q.count, new Color(0.6f, 1f, 0.6f));
                if (cur >= q.count) p.GatherObjectiveDone(q);
            }
            p.ch.Changed();
        }

        /// <summary>Nejbližší věc k sebrání (navigace).</summary>
        public static GatherNode Nearest(Vector3 from)
        {
            GatherNode best = null; float bd = float.MaxValue;
            foreach (var n in All)
            {
                float d = (n.transform.position - from).sqrMagnitude;
                if (d < bd) { bd = d; best = n; }
            }
            return best;
        }
    }

    /// <summary>Jedna věc ke sběru (bylina, bedna, úlomek). Kliknutí ji vybere jako cíl, sbírá se 2 s.</summary>
    public class GatherNode : MonoBehaviour
    {
        public string setId;
        public int index;
        public string label;
        public Color glow;
        Transform spin, spark;

        public static GatherNode Create(Transform parent, Gather.Set s, int index, Vector3 pos)
        {
            var go = new GameObject("Gather " + s.id + " " + index);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0, (index * 67) % 360, 0);
            var n = go.AddComponent<GatherNode>();
            n.setId = s.id; n.index = index; n.label = Loc.T(s.itemName);
            var t = go.transform;
            switch (s.id)
            {
                case "herbs":
                    {
                        // trs bylin: stonky a drobné světlé květy
                        n.glow = new Color(0.55f, 1f, 0.6f);
                        var stem = new Color(0.25f, 0.5f, 0.2f);
                        for (int i = 0; i < 6; i++)
                        {
                            float a = i * 60f * Mathf.Deg2Rad, r = 0.12f + (i % 2) * 0.08f;
                            var st = Res.Prim(PrimitiveType.Cylinder, t, new Vector3(Mathf.Cos(a) * r, 0.2f, Mathf.Sin(a) * r), new Vector3(0.035f, 0.2f, 0.035f), stem);
                            st.transform.localRotation = Quaternion.Euler(Mathf.Cos(a) * 14f, 0, Mathf.Sin(a) * 14f);
                            Res.Prim(PrimitiveType.Sphere, t, new Vector3(Mathf.Cos(a) * r * 1.4f, 0.42f + (i % 3) * 0.04f, Mathf.Sin(a) * r * 1.4f), Vector3.one * 0.1f, Res.Emissive(new Color(0.75f, 0.55f, 0.95f), 1.2f));
                        }
                        Res.Prim(PrimitiveType.Sphere, t, new Vector3(0, 0.08f, 0), new Vector3(0.55f, 0.16f, 0.55f), new Color(0.22f, 0.42f, 0.18f));
                        break;
                    }
                case "supplies":
                    {
                        // bedna s modrou plachtou a provazem
                        n.glow = new Color(0.45f, 0.7f, 1f);
                        var wood = new Color(0.45f, 0.3f, 0.16f);
                        var box = Res.Prim(PrimitiveType.Cube, t, new Vector3(0, 0.36f, 0), new Vector3(0.9f, 0.72f, 0.65f), wood);
                        box.transform.rotation = t.rotation;
                        var cloth = Res.Prim(PrimitiveType.Cube, t, new Vector3(0, 0.74f, 0), new Vector3(0.96f, 0.06f, 0.7f), Res.Emissive(new Color(0.2f, 0.38f, 0.8f), 0.35f));
                        cloth.transform.rotation = t.rotation * Quaternion.Euler(0, 0, 4f);
                        var rope = Res.Prim(PrimitiveType.Cube, t, new Vector3(0, 0.4f, 0), new Vector3(0.08f, 0.76f, 0.68f), new Color(0.7f, 0.6f, 0.4f));
                        rope.transform.rotation = t.rotation;
                        var small = Res.Prim(PrimitiveType.Cube, t, new Vector3(0.62f, 0.18f, 0.1f), new Vector3(0.36f, 0.36f, 0.36f), wood * 0.85f);
                        small.transform.rotation = t.rotation * Quaternion.Euler(0, 25f, 0);
                        break;
                    }
                case "glowcaps":
                    {
                        n.glow = new Color(1f, 0.8f, 0.4f);
                        Props.Place("shroom_c", t, pos, index * 67f, 0.3f, Color.white);
                        break;
                    }
                default:
                    {
                        // úlomek klíče z černé rudy se žhnoucím znakem, napůl v popelu
                        n.glow = new Color(1f, 0.35f, 0.2f);
                        Res.Prim(PrimitiveType.Sphere, t, new Vector3(0, 0.03f, 0), new Vector3(0.8f, 0.1f, 0.8f), new Color(0.2f, 0.19f, 0.18f));
                        var sh = Res.Prim(PrimitiveType.Cube, t, new Vector3(0, 0.3f, 0), new Vector3(0.26f, 0.55f, 0.1f), new Color(0.12f, 0.1f, 0.12f));
                        sh.transform.rotation = t.rotation * Quaternion.Euler(12f, 0, 18f);
                        var rune = Res.Prim(PrimitiveType.Cube, t, new Vector3(0, 0.32f, 0), new Vector3(0.12f, 0.22f, 0.11f), Res.Emissive(new Color(1f, 0.3f, 0.15f), 2.2f));
                        rune.transform.rotation = sh.transform.rotation;
                        n.spin = sh.transform;
                        break;
                    }
            }
            // svítící jiskra nad věcí, ať je vidět i v trávě a z dálky
            var spark = Res.Prim(PrimitiveType.Sphere, t, new Vector3(0, 1.15f, 0), Vector3.one * 0.16f, Res.Emissive(n.glow, 2.4f));
            spark.transform.localRotation = Quaternion.Euler(45f, 0, 45f);
            n.spark = spark.transform;
            var halo = Res.Prim(PrimitiveType.Cylinder, t, new Vector3(0, 0.02f, 0), new Vector3(1.4f, 0.01f, 1.4f), Res.Emissive(n.glow * 0.6f, 0.8f));
            halo.name = "halo";
            var bc = go.AddComponent<BoxCollider>();
            bc.isTrigger = true; bc.center = new Vector3(0, 0.5f, 0); bc.size = new Vector3(1.3f, 1.1f, 1.3f);
            go.layer = 2;
            return n;
        }

        float t0;
        void Update()
        {
            // jemné „dýchání“, ať se věc v trávě dá najít
            t0 += Time.deltaTime;
            float k = 1f + Mathf.Sin(t0 * 2.4f + index) * 0.04f;
            transform.localScale = new Vector3(k, k, k);
            if (spark != null)
            {
                spark.localPosition = new Vector3(0, 1.15f + Mathf.Sin(t0 * 2f + index) * 0.12f, 0);
                spark.localRotation = Quaternion.Euler(45f, t0 * 90f, 45f);
            }
        }
    }
}
