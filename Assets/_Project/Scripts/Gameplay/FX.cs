using System.Collections.Generic;
using UnityEngine;

namespace M2
{
    public struct DamageNumber
    {
        public Vector3 pos;
        public string text;
        public Color color;
        public float t;
        public float scale;
    }

    /// <summary>Jednoduché efekty: jiskry, kruhy, sek, čísla zranění (vykresluje GameUI).</summary>
    public class FX : MonoBehaviour
    {
        static FX inst;
        public static readonly List<DamageNumber> numbers = new List<DamageNumber>();

        class Particle { public Transform t; public Vector3 v; public float life, max; public Material mat; public Color c; public bool grow; public float size; public bool flat; }
        readonly List<Particle> parts = new List<Particle>();
        // v0.27.0 (O2): pooling – efekty se nevytvářejí a nemažou při každém zásahu, ale vrací se do zásobníku podle druhu
        const int SlashKind = 100, MaxPool = 160, MaxMatPool = 48;
        readonly Dictionary<int, Stack<GameObject>> pools = new Dictionary<int, Stack<GameObject>>();
        readonly Dictionary<GameObject, int> kinds = new Dictionary<GameObject, int>();
        readonly Dictionary<int, Mesh> primMesh = new Dictionary<int, Mesh>();
        readonly Stack<Material> matPool = new Stack<Material>();
        public static int Created, Reused;   // pro test výkonu

        GameObject Pop(int kind)
        {
            if (!pools.TryGetValue(kind, out var st)) return null;
            while (st.Count > 0)
            {
                var g = st.Pop();
                if (g == null) { continue; }
                g.SetActive(true);
                Reused++;
                return g;
            }
            return null;
        }

        void Release(Transform t)
        {
            var g = t.gameObject;
            if (kinds.TryGetValue(g, out int kind))
            {
                if (!pools.TryGetValue(kind, out var st)) pools[kind] = st = new Stack<GameObject>();
                if (st.Count < MaxPool) { g.SetActive(false); st.Push(g); return; }
                kinds.Remove(g);
            }
            Destroy(g);
        }

        /// <summary>Průhledný materiál efektu (z poolu, barvu nastaví volající).</summary>
        Material TMat(Color c)
        {
            while (matPool.Count > 0) { var m = matPool.Pop(); if (m != null) { Res.SetColor(m, c); return m; } }
            return Res.Transparent(c);
        }

        void ReleaseMat(Material m)
        {
            if (matPool.Count < MaxMatPool) matPool.Push(m); else Destroy(m);
        }

        // v0.27.0 (O2): texty čísel zranění z cache (dmg.ToString() při každém zásahu alokoval)
        static readonly Dictionary<int, string> numText = new Dictionary<int, string>();
        public static string Num(int v)
        {
            if (numText.TryGetValue(v, out var s)) return s;
            s = v.ToString();
            if (numText.Count < 8192) numText[v] = s;
            return s;
        }

        static FX I
        {
            get
            {
                if (inst == null) inst = new GameObject("FX").AddComponent<FX>();
                return inst;
            }
        }

        public const int MaxNumbers = 40;   // v0.12.1: víc čísel naráz stejně nejde přečíst – nejstarší zmizí
        public static void Number(Vector3 pos, string text, Color c, float scale = 1f)
        {
            if (numbers.Count >= MaxNumbers) numbers.RemoveAt(0);
            numbers.Add(new DamageNumber { pos = pos + new Vector3(Random.Range(-0.7f, 0.7f), Random.Range(0f, 0.6f), Random.Range(-0.7f, 0.7f)), text = text, color = c, t = 0, scale = scale });
        }

        GameObject Get(PrimitiveType type)
        {
            int k = (int)type;
            var g = Pop(k);
            if (g != null)
            {
                g.GetComponent<MeshFilter>().sharedMesh = primMesh[k];   // Ripple mění síť quadu
                g.transform.rotation = Quaternion.identity;
                return g;
            }
            g = GameObject.CreatePrimitive(type);
            Destroy(g.GetComponent<Collider>());
            g.transform.SetParent(transform, false);
            if (!primMesh.ContainsKey(k)) primMesh[k] = g.GetComponent<MeshFilter>().sharedMesh;
            kinds[g] = k;
            Created++;
            return g;
        }

        public static void Burst(Vector3 pos, Color c, int count, float speed)
        {
            if (!Application.isPlaying) return;
            var fx = I;
            var mat = Res.Emissive(c, 1.5f);
            for (int i = 0; i < count; i++)
            {
                var g = fx.Get(PrimitiveType.Cube);
                g.GetComponent<MeshRenderer>().sharedMaterial = mat;
                float s = Random.Range(0.06f, 0.16f);
                g.transform.position = pos;
                g.transform.localScale = Vector3.one * s;
                g.transform.rotation = Random.rotation;
                var v = Random.onUnitSphere * speed * Random.Range(0.4f, 1f);
                v.y = Mathf.Abs(v.y) + speed * 0.3f;
                fx.parts.Add(new Particle { t = g.transform, v = v, life = 0, max = Random.Range(0.4f, 0.8f), size = s });
            }
        }

        /// <summary>Letící šíp (jen vizuální efekt).</summary>
        public static void Arrow(Vector3 from, Vector3 to)
        {
            if (!Application.isPlaying) return;
            var go = new GameObject("arrow");
            Res.Prim(PrimitiveType.Cube, go.transform, Vector3.zero, new Vector3(0.03f, 0.03f, 0.8f), new Color(0.45f, 0.3f, 0.15f));
            Res.Prim(PrimitiveType.Cube, go.transform, new Vector3(0, 0, 0.42f), new Vector3(0.06f, 0.06f, 0.1f), new Color(0.7f, 0.7f, 0.75f));
            go.AddComponent<ArrowFly>().Init(from, to);
        }

        /// <summary>Zářící magická střela (šaman). arc = výška oblouku, delay = zpoždění startu.</summary>
        public static void Bolt(Vector3 from, Vector3 to, Color c, float size, float arc, float delay)
        {
            if (!Application.isPlaying) return;
            var go = new GameObject("bolt");
            Res.Prim(PrimitiveType.Sphere, go.transform, Vector3.zero, Vector3.one * size, Res.Emissive(c, 3f));
            var glow = c; glow.a = 0.35f;
            Res.Prim(PrimitiveType.Sphere, go.transform, Vector3.zero, Vector3.one * size * 2f, Res.Transparent(glow));
            go.AddComponent<BoltFly>().Init(from, to, c, arc, delay);
        }

        /// <summary>Úder blesku: vysoký svítící sloup, který rychle zmizí.</summary>
        public static void Lightning(Vector3 pos, Color c)
        {
            if (!Application.isPlaying) return;
            pos = WorldMap.GroundAt(pos);
            var go = new GameObject("lightning");
            go.transform.position = pos;
            var mat = Res.Emissive(c, 2.2f);
            float y = 0f;
            Vector3 prev = Vector3.zero;
            for (int i = 0; i < 5; i++)
            {
                Vector3 next = new Vector3(Random.Range(-0.4f, 0.4f), y + 2f, Random.Range(-0.4f, 0.4f));
                if (i == 4) next = new Vector3(0, 10f, 0);
                var seg = Res.Prim(PrimitiveType.Cube, go.transform, (prev + next) * 0.5f, new Vector3(0.18f, (next - prev).magnitude, 0.18f), mat);
                seg.transform.up = (next - prev).normalized;
                prev = next; y += 2f;
            }
            Burst(pos + Vector3.up * 0.5f, c, 12, 4f);
            // v0.16.0: zářící klikatý blesk, záblesk a prasklina v zemi
            SkillFX.Zap(pos + new Vector3(Random.Range(-1f, 1f), 10f, Random.Range(-1f, 1f)), pos, c, 0.35f, 0.3f, 7);
            SkillFX.Flash(pos + Vector3.up * 0.4f, Color.Lerp(c, Color.white, 0.5f), 2.4f, 0.3f);
            SkillFX.Ground(pos, c, 0.4f, 1.4f, 1.2f, 1);
            Destroy(go, 0.25f);
        }

        public static void Ring(Vector3 pos, float radius, Color c)
        {
            if (!Application.isPlaying) return;
            var fx = I;
            var g = fx.Get(PrimitiveType.Cylinder);
            c.a = 0.5f;
            var mat = fx.TMat(c);
            g.GetComponent<MeshRenderer>().sharedMaterial = mat;
            g.transform.position = pos + Vector3.up * 0.1f;
            g.transform.localScale = new Vector3(0.5f, 0.02f, 0.5f);
            fx.parts.Add(new Particle { t = g.transform, v = Vector3.zero, life = 0, max = 0.5f, mat = mat, c = c, grow = true, size = radius * 2f });
        }

        /// <summary>v0.18.0 (U7): varování na zemi před silným útokem bosse – červený kruh, který se do dopadu vyplní.</summary>
        public static void Telegraph(Vector3 pos, float radius, float warn)
        {
            if (!Application.isPlaying) return;
            SoundCues.Add(SoundCues.Kind.Boss, pos);   // v0.25.1 (D4)
            var g = new GameObject("telegraph");
            g.transform.position = WorldMap.GroundAt(pos) + Vector3.up * 0.07f;
            Res.MeshObj("edge", Temple.Annulus(Mathf.Max(0f, radius - 0.3f), radius), g.transform, Vector3.zero, Vector3.one, Res.Transparent(new Color(1f, 0.22f, 0.12f, 0.7f)));
            var fill = Res.MeshObj("fill", Temple.Annulus(0f, radius), g.transform, Vector3.up * 0.01f, Vector3.one, Res.Transparent(new Color(1f, 0.2f, 0.1f, 0.3f))).transform;
            g.AddComponent<TelegraphFx>().Init(fill, warn);
        }

        /// <summary>Oblouk seku meče před postavou.</summary>
        public static void Slash(Transform owner, float radius, float angle, Color c)
        {
            if (!Application.isPlaying) return;
            var fx = I;
            var g = fx.Pop(SlashKind);
            if (g == null)
            {
                g = new GameObject("slash");
                g.transform.SetParent(fx.transform, false);
                g.AddComponent<MeshFilter>().sharedMesh = ArcMesh(radius);
                g.AddComponent<MeshRenderer>();
                fx.kinds[g] = SlashKind;
                Created++;
            }
            g.transform.position = owner.position + Vector3.up * 1.1f;
            g.transform.rotation = owner.rotation * Quaternion.Euler(0, angle, 0);
            g.transform.localScale = Vector3.one;
            c.a = 0.55f;
            var mat = fx.TMat(c);
            g.GetComponent<MeshRenderer>().sharedMaterial = mat;
            fx.parts.Add(new Particle { t = g.transform, v = Vector3.zero, life = 0, max = 0.22f, mat = mat, c = c, size = 1f });
        }

        static Mesh arc;
        static Mesh ArcMesh(float r)
        {
            if (arc != null) return arc;
            var v = new List<Vector3>(); var t = new List<int>();
            int seg = 14;
            for (int i = 0; i <= seg; i++)
            {
                float a = Mathf.Lerp(-65f, 65f, i / (float)seg) * Mathf.Deg2Rad;
                v.Add(new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)) * 0.55f);
                v.Add(new Vector3(Mathf.Sin(a), 0.05f, Mathf.Cos(a)) * 1f);
            }
            for (int i = 0; i < seg; i++)
            {
                int a = i * 2;
                t.Add(a); t.Add(a + 1); t.Add(a + 2); t.Add(a + 1); t.Add(a + 3); t.Add(a + 2);
                t.Add(a); t.Add(a + 2); t.Add(a + 1); t.Add(a + 1); t.Add(a + 2); t.Add(a + 3);
            }
            arc = new Mesh(); arc.SetVertices(v); arc.SetTriangles(t, 0); arc.RecalculateNormals();
            return arc;
        }

        static Material dropMat;

        /// <summary>v0.16.0 (G1): cáknutí vody – kapky vyletí nahoru a padají zpět, na hladině se rozběhne kruh. strength 0–1 podle hloubky.</summary>
        public static void Splash(Vector3 surface, Color c, float strength)
        {
            if (!Application.isPlaying) return;
            var fx = I;
            if (dropMat == null) dropMat = Res.Lit(c, 0.9f);
            int n = 5 + Mathf.RoundToInt(strength * 7f);
            for (int i = 0; i < n; i++)
            {
                var g = fx.Get(PrimitiveType.Sphere);
                g.GetComponent<MeshRenderer>().sharedMaterial = dropMat;
                float s = Random.Range(0.035f, 0.075f);
                var dir = Random.insideUnitCircle * (0.9f + strength);
                g.transform.position = surface + new Vector3(dir.x * 0.25f, 0.03f, dir.y * 0.25f);
                g.transform.localScale = Vector3.one * s;
                var v = new Vector3(dir.x, Random.Range(1.6f, 2.6f) + strength * 1.2f, dir.y);
                fx.parts.Add(new Particle { t = g.transform, v = v, life = 0, max = Random.Range(0.35f, 0.55f), size = s });
            }
            Ripple(surface, 0.7f + strength * 0.6f);
        }

        /// <summary>Kruh na hladině, který se rozšíří a zmizí.</summary>
        public static void Ripple(Vector3 surface, float radius)
        {
            if (!Application.isPlaying) return;
            var fx = I;
            var g = fx.Get(PrimitiveType.Quad);
            g.GetComponent<MeshFilter>().sharedMesh = RingMesh();   // kruh na hladině = tenké mezikruží, ne plný kotouč
            var c = new Color(0.85f, 0.93f, 1f, 0.55f);
            var mat = fx.TMat(c);
            g.GetComponent<MeshRenderer>().sharedMaterial = mat;
            g.transform.position = surface + Vector3.up * 0.015f;
            g.transform.localScale = new Vector3(0.3f, 0.005f, 0.3f);
            fx.parts.Add(new Particle { t = g.transform, v = Vector3.zero, life = 0, max = 0.9f, mat = mat, c = c, grow = true, size = radius * 2f, flat = true });
        }

        static Mesh ringMesh;
        /// <summary>Mezikruží v rovině XZ (průměr 1, šířka okraje 12 %), lícem nahoru.</summary>
        static Mesh RingMesh()
        {
            if (ringMesh != null) return ringMesh;
            const int n = 40; const float ro = 0.5f, ri = 0.44f;
            var v = new Vector3[n * 2]; var tri = new int[n * 6]; var nr = new Vector3[n * 2];
            for (int i = 0; i < n; i++)
            {
                float a = i * Mathf.PI * 2f / n;
                var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                v[i * 2] = d * ri; v[i * 2 + 1] = d * ro; nr[i * 2] = nr[i * 2 + 1] = Vector3.up;
                int j = (i + 1) % n;
                tri[i * 6] = i * 2; tri[i * 6 + 1] = j * 2; tri[i * 6 + 2] = i * 2 + 1;
                tri[i * 6 + 3] = i * 2 + 1; tri[i * 6 + 4] = j * 2; tri[i * 6 + 5] = j * 2 + 1;
            }
            ringMesh = new Mesh { name = "Ripple", vertices = v, triangles = tri, normals = nr };
            ringMesh.RecalculateBounds();
            return ringMesh;
        }

        public static void LevelUp(Vector3 pos)
        {
            Ring(pos, 4f, new Color(1f, 0.85f, 0.3f));
            Burst(pos + Vector3.up, new Color(1f, 0.85f, 0.3f), 40, 5f);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            for (int i = parts.Count - 1; i >= 0; i--)
            {
                var p = parts[i];
                p.life += dt;
                float k = p.life / p.max;
                if (k >= 1f || p.t == null)
                {
                    if (p.t != null) Release(p.t);
                    if (p.mat != null) ReleaseMat(p.mat);
                    parts.RemoveAt(i);
                    continue;
                }
                if (p.grow)
                {
                    float s = Mathf.Lerp(0.5f, p.size, Mathf.Sqrt(k));
                    p.t.localScale = new Vector3(s, p.flat ? 0.005f : 0.02f, s);
                }
                else if (p.mat == null)
                {
                    p.v += Vector3.down * 12f * dt;
                    p.t.position += p.v * dt;
                    p.t.localScale = Vector3.one * p.size * (1f - k);
                }
                if (p.mat != null)
                {
                    var c = p.c; c.a *= 1f - k;
                    Res.SetColor(p.mat, c);
                }
            }
            for (int i = numbers.Count - 1; i >= 0; i--)
            {
                var n = numbers[i];
                n.t += dt;
                n.pos += Vector3.up * dt * 1.2f;
                if (n.t > 1.1f) numbers.RemoveAt(i); else numbers[i] = n;
            }
        }
    }
}

namespace M2
{
    public class ArrowFly : UnityEngine.MonoBehaviour
    {
        UnityEngine.Vector3 a, b; float t, dur;
        public void Init(UnityEngine.Vector3 from, UnityEngine.Vector3 to)
        {
            a = from; b = to; dur = UnityEngine.Mathf.Max(0.08f, (to - from).magnitude / 30f);
            transform.position = from;
            if ((to - from).sqrMagnitude > 0.001f) transform.rotation = UnityEngine.Quaternion.LookRotation(to - from);
        }
        void Update()
        {
            t += UnityEngine.Time.deltaTime / dur;
            var p = UnityEngine.Vector3.Lerp(a, b, t);
            p.y += UnityEngine.Mathf.Sin(UnityEngine.Mathf.Clamp01(t) * UnityEngine.Mathf.PI) * 0.6f;
            transform.position = p;
            if (t >= 1f) Destroy(gameObject);
        }
    }
}

namespace M2
{
    public class BoltFly : UnityEngine.MonoBehaviour
    {
        UnityEngine.Vector3 a, b; UnityEngine.Color c; float t, dur, arc, delay, trailT; UnityEngine.Vector3 side;
        public void Init(UnityEngine.Vector3 from, UnityEngine.Vector3 to, UnityEngine.Color col, float arcH, float wait)
        {
            a = from; b = to; c = col; arc = arcH; delay = wait;
            dur = UnityEngine.Mathf.Max(0.1f, (to - from).magnitude / 24f);
            transform.position = from;
            side = UnityEngine.Vector3.Cross(to - from, UnityEngine.Vector3.up).normalized * UnityEngine.Random.Range(-0.5f, 0.5f) * arcH;
            gameObject.SetActive(true);
            if (delay > 0f) transform.localScale = UnityEngine.Vector3.zero;
        }
        void Update()
        {
            if (delay > 0f) { delay -= UnityEngine.Time.deltaTime; if (delay <= 0f) transform.localScale = UnityEngine.Vector3.one; return; }
            t += UnityEngine.Time.deltaTime / dur;
            float s = UnityEngine.Mathf.Sin(UnityEngine.Mathf.Clamp01(t) * UnityEngine.Mathf.PI);
            transform.position = UnityEngine.Vector3.Lerp(a, b, t) + UnityEngine.Vector3.up * s * arc + side * s;
            // v0.16.0: svítící stopa za střelou a záblesk při dopadu
            trailT -= UnityEngine.Time.deltaTime;
            if (trailT <= 0f) { trailT = 0.025f; SkillFX.Motes(transform.position, c, 1, 0.03f, 0f, 0.28f, null, 0.22f, 0f); }
            if (t >= 1f) { FX.Burst(b, c, 6, 3f); SkillFX.Flash(b, c, 1.3f, 0.25f); SkillFX.Sparks(b, c, 6, 4f, 0.35f); Destroy(gameObject); }
        }
    }
}

namespace M2
{
    /// <summary>Jedovatý mrak ninji: každou sekundu zraní monstra uvnitř (počítá hráč, který ho seslal).</summary>
    public class PoisonCloud : UnityEngine.MonoBehaviour
    {
        LocalPlayer owner; float mul, life, tick; UnityEngine.Color c;
        const float Radius = 4f;

        public static void Create(UnityEngine.Vector3 pos, LocalPlayer owner, float mul, float duration, UnityEngine.Color c)
        {
            var go = new UnityEngine.GameObject("PoisonCloud");
            go.transform.position = WorldMap.GroundAt(pos);
            var col = c; col.a = 0.16f;
            var mat = Res.Transparent(col);
            for (int i = 0; i < 7; i++)
            {
                float a = i * 51f * UnityEngine.Mathf.Deg2Rad;
                float r = i == 0 ? 0f : 2.2f;
                Res.Prim(UnityEngine.PrimitiveType.Sphere, go.transform, new UnityEngine.Vector3(UnityEngine.Mathf.Cos(a) * r, 0.6f + (i % 2) * 0.4f, UnityEngine.Mathf.Sin(a) * r), new UnityEngine.Vector3(3f, 1.6f, 3f), mat);
            }
            var pc = go.AddComponent<PoisonCloud>();
            pc.owner = owner; pc.mul = mul; pc.life = duration; pc.c = c; pc.tick = 0.5f;
        }

        void Update()
        {
            float dt = UnityEngine.Time.deltaTime;
            life -= dt;
            transform.Rotate(0, 25f * dt, 0);
            float s = 1f + UnityEngine.Mathf.Sin(UnityEngine.Time.time * 3f) * 0.05f;
            transform.localScale = new UnityEngine.Vector3(s, s, s);
            if (life <= 0f) { Destroy(gameObject); return; }
            tick -= dt;
            if (tick > 0f) return;
            tick = 1f;
            SkillFX.Smoke(transform.position + UnityEngine.Vector3.up * 0.4f, new UnityEngine.Color(c.r * 0.6f, c.g * 0.8f, c.b * 0.5f, 0.35f), 4, 2.2f, 1.7f, 1.6f, 0.4f);   // v0.16.0: valící se jedovatý dým
            if (owner == null || World.I == null) return;
            foreach (var m in World.I.MonstersInArc(transform.position, UnityEngine.Vector3.forward, Radius, 180f))
                owner.HitOne(m, mul, 0f, c, 0);
            owner.DuelHits(transform.position, Radius, 180f, mul);
        }
    }
}

namespace M2
{
    /// <summary>Duch plamene (sura, černá magie): ohnivé koule kolem hráče, které periodicky zasáhnou nejbližší monstrum.</summary>
    public class FlameSpirit : UnityEngine.MonoBehaviour
    {
        static readonly List<FlameSpirit> All = new List<FlameSpirit>();
        LocalPlayer owner; float mul, life, tick; UnityEngine.Color c;
        UnityEngine.Transform[] orbs;
        void Awake() { All.Add(this); }
        void OnDestroy() { All.Remove(this); }

        public static void Create(LocalPlayer owner, float mul, float duration, UnityEngine.Color c)
        {
            foreach (var old in All.ToArray())
                if (old != null && old.owner == owner) Destroy(old.gameObject);
            var go = new UnityEngine.GameObject("FlameSpirit");
            var fs = go.AddComponent<FlameSpirit>();
            fs.owner = owner; fs.mul = mul; fs.life = duration; fs.c = c; fs.tick = 0.6f;
            fs.orbs = new UnityEngine.Transform[3];
            var mat = Res.Emissive(c, 3f);
            for (int i = 0; i < 3; i++)
                fs.orbs[i] = Res.Prim(UnityEngine.PrimitiveType.Sphere, go.transform, UnityEngine.Vector3.zero, UnityEngine.Vector3.one * 0.35f, mat).transform;
            fs.Place();
        }

        void Place()
        {
            if (owner == null) return;
            transform.position = owner.transform.position + UnityEngine.Vector3.up * 1.3f;
            for (int i = 0; i < orbs.Length; i++)
            {
                float a = UnityEngine.Time.time * 3f + i * 2.094f;
                orbs[i].localPosition = new UnityEngine.Vector3(UnityEngine.Mathf.Cos(a), UnityEngine.Mathf.Sin(a * 2f) * 0.2f, UnityEngine.Mathf.Sin(a)) * 1.2f;
            }
        }

        void Update()
        {
            if (owner == null || owner.IsDead || World.I == null) { Destroy(gameObject); return; }
            Place();
            life -= UnityEngine.Time.deltaTime;
            if (life <= 0f) { Destroy(gameObject); return; }
            tick -= UnityEngine.Time.deltaTime;
            if (tick > 0f) return;
            tick = 1.2f;
            var m = World.I.NearestMonster(owner.transform.position, 8f);
            if (m == null)
            {
                var o = owner.DuelOpponent(8f);
                if (o == null) return;
                FX.Bolt(transform.position, o.Pos + UnityEngine.Vector3.up, c, 0.3f, 0.6f, 0f);
                owner.HitPlayer(o, mul);
                return;
            }
            FX.Bolt(transform.position, m.transform.position + UnityEngine.Vector3.up, c, 0.3f, 0.6f, 0f);
            owner.HitOne(m, mul, 0f, c, 4);
        }
    }

    /// <summary>Koule prázdnoty (sura): letí rovně a zasáhne každé monstrum na cestě jednou.</summary>
    public class DarkOrb : UnityEngine.MonoBehaviour
    {
        LocalPlayer owner; float mul, dist; UnityEngine.Color c; UnityEngine.Vector3 dir;
        readonly HashSet<Monster> hit = new HashSet<Monster>();
        bool hitPlayer;
        const float Range = 12f, Speed = 8f;

        public static void Create(LocalPlayer owner, UnityEngine.Vector3 from, UnityEngine.Vector3 forward, float mul, UnityEngine.Color c)
        {
            var go = new UnityEngine.GameObject("DarkOrb");
            go.transform.position = from;
            Res.Prim(UnityEngine.PrimitiveType.Sphere, go.transform, UnityEngine.Vector3.zero, UnityEngine.Vector3.one * 0.7f, Res.Emissive(c, 2.5f));
            var glow = c; glow.a = 0.3f;
            Res.Prim(UnityEngine.PrimitiveType.Sphere, go.transform, UnityEngine.Vector3.zero, UnityEngine.Vector3.one * 1.4f, Res.Transparent(glow));
            var o = go.AddComponent<DarkOrb>();
            forward.y = 0;
            o.owner = owner; o.mul = mul; o.c = c; o.dir = forward.sqrMagnitude > 0.01f ? forward.normalized : UnityEngine.Vector3.forward;
        }

        void Update()
        {
            float step = Speed * UnityEngine.Time.deltaTime;
            transform.position += dir * step;
            transform.Rotate(0, 360f * UnityEngine.Time.deltaTime, 0);
            dist += step;
            if (owner != null && World.I != null)
                foreach (var m in World.I.MonstersInArc(transform.position, dir, 1.6f, 180f))
                    if (hit.Add(m)) owner.HitOne(m, mul, 0.5f, c, 6);
            if (owner != null && World.I != null && !hitPlayer && owner.DuelHits(transform.position, 1.6f, 180f, mul)) hitPlayer = true;
            if (dist >= Range) { FX.Burst(transform.position, c, 14, 4f); Destroy(gameObject); }
        }
    }

    /// <summary>Vyplňování kruhu varování (FX.Telegraph), po dopadu zmizí.</summary>
    public class TelegraphFx : MonoBehaviour
    {
        Transform fill; float t, warn;
        public void Init(Transform f, float w) { fill = f; warn = Mathf.Max(0.1f, w); fill.localScale = new Vector3(0.05f, 1f, 0.05f); }
        void Update()
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / warn);
            if (fill != null) fill.localScale = new Vector3(Mathf.Max(0.05f, k), 1f, Mathf.Max(0.05f, k));
            if (t > warn + 0.15f) Destroy(gameObject);
        }
    }
}
