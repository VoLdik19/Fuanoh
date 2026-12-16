using System.Collections.Generic;
using UnityEngine;

namespace M2
{
    /// <summary>
    /// v0.16.0: efekty dovedností. Stavební kameny (oblouk seku, rázová vlna, runový kruh, sloup světla,
    /// jiskry, dým, paprsek, záblesk) z procedurálních textur a shaderu M2/FX (sčítání světla / průhlednost).
    /// Barva a průběh se nastavují přes MaterialPropertyBlock, materiály jsou sdílené.
    /// </summary>
    public static partial class SkillFX
    {
        public static int Spawned;   // počítadlo pro test
        static Shader shader;
        static readonly Dictionary<long, Material> mats = new Dictionary<long, Material>();
        static Texture2D tGlow, tRing, tRune, tCrack, tSmoke, tSlash, tVert, tBeam, tRuneStrip, tSoft;
        static Mesh mQuad, mTube, mSphere;
        static Transform root;
        static Camera cam; static int camFrame = -1;

        public static Camera Cam
        {
            get { if (camFrame != Time.frameCount) { cam = Camera.main; camFrame = Time.frameCount; } return cam; }
        }

        static Transform Root
        {
            get { if (root == null) root = new GameObject("SkillFX").transform; return root; }
        }

        // ------------------------------------------------------------------ textury
        enum Tex { Glow, Ring, Rune, Crack, Smoke, Slash, Vert, Beam, RuneStrip, Soft }

        static Texture2D T(Tex t)
        {
            switch (t)
            {
                case Tex.Glow: return tGlow ?? (tGlow = Make(64, (u, v) => { float r = R(u, v); float a = Mathf.Clamp01(1f - r); return a * a * a; }));
                case Tex.Soft: return tSoft ?? (tSoft = Make(64, (u, v) => { float r = R(u, v); return Mathf.SmoothStep(1f, 0f, r); }));
                case Tex.Ring: return tRing ?? (tRing = Make(128, (u, v) => { float r = R(u, v); float band = Mathf.Exp(-Mathf.Pow((r - 0.86f) / 0.07f, 2f)); return Mathf.Clamp01(band + Mathf.SmoothStep(0.86f, 0f, r) * 0.12f) * (r < 1f ? 1f : 0f); }));
                case Tex.Smoke: return tSmoke ?? (tSmoke = MakeSmoke());
                case Tex.Slash: return tSlash ?? (tSlash = Make(64, (u, v) => { float e = Mathf.Pow(v, 3f); float edge = v > 0.92f ? Mathf.Lerp(1f, 0.2f, (v - 0.92f) / 0.08f) : 1f; return e * edge; }, true));
                case Tex.Vert: return tVert ?? (tVert = Make(64, (u, v) => Mathf.Pow(1f - v, 1.6f) * Mathf.Clamp01(v * 12f), true));
                case Tex.Beam: return tBeam ?? (tBeam = Make(64, (u, v) => { float d = Mathf.Abs(v - 0.5f) * 2f; return Mathf.Exp(-d * d * 6f) * Mathf.Clamp01(u * 8f) * Mathf.Clamp01((1f - u) * 8f); }, true));
                case Tex.Rune: return tRune ?? (tRune = MakeRune());
                case Tex.Crack: return tCrack ?? (tCrack = MakeCrack());
                case Tex.RuneStrip: return tRuneStrip ?? (tRuneStrip = MakeRuneStrip());
            }
            return null;
        }

        static float R(float u, float v) { float x = u * 2f - 1f, y = v * 2f - 1f; return Mathf.Sqrt(x * x + y * y); }

        static Texture2D Make(int n, System.Func<float, float, float> f, bool clampU = false)
        {
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, true) { wrapMode = clampU ? TextureWrapMode.Clamp : TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float a = Mathf.Clamp01(f((x + 0.5f) / n, (y + 0.5f) / n));
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
            tex.SetPixels32(px); tex.Apply(true, true);
            return tex;
        }

        static Texture2D MakeSmoke()
        {
            int n = 64; var tex = new Texture2D(n, n, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float u = (x + 0.5f) / n, v = (y + 0.5f) / n;
                    float noise = Mathf.PerlinNoise(u * 4f + 3.1f, v * 4f + 7.7f) * 0.6f + Mathf.PerlinNoise(u * 9f, v * 9f) * 0.4f;
                    float a = Mathf.SmoothStep(1f, 0f, R(u, v) * (0.75f + noise * 0.5f));
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(a) * 255));
                }
            tex.SetPixels32(px); tex.Apply(true, true);
            return tex;
        }

        // jednoduché kreslení čar do pole pixelů (intenzita = max)
        static void Line(float[] a, int n, float x0, float y0, float x1, float y1, float w, float val)
        {
            int steps = Mathf.CeilToInt(Mathf.Max(Mathf.Abs(x1 - x0), Mathf.Abs(y1 - y0)) * 2f) + 1;
            int rad = Mathf.CeilToInt(w + 1f);
            for (int s = 0; s <= steps; s++)
            {
                float px = Mathf.Lerp(x0, x1, s / (float)steps), py = Mathf.Lerp(y0, y1, s / (float)steps);
                for (int dy = -rad; dy <= rad; dy++)
                    for (int dx = -rad; dx <= rad; dx++)
                    {
                        int ix = Mathf.RoundToInt(px) + dx, iy = Mathf.RoundToInt(py) + dy;
                        if (ix < 0 || iy < 0 || ix >= n || iy >= n) continue;
                        float d = Mathf.Sqrt((ix - px) * (ix - px) + (iy - py) * (iy - py));
                        float v = Mathf.Clamp01(1f - (d - w * 0.5f) / 1.2f) * val;
                        if (v > a[iy * n + ix]) a[iy * n + ix] = v;
                    }
            }
        }

        static void Circle(float[] a, int n, float r, float w, float val)
        {
            float c = n * 0.5f;
            for (int i = 0; i < 128; i++)
            {
                float a0 = i / 128f * Mathf.PI * 2f, a1 = (i + 1) / 128f * Mathf.PI * 2f;
                Line(a, n, c + Mathf.Cos(a0) * r, c + Mathf.Sin(a0) * r, c + Mathf.Cos(a1) * r, c + Mathf.Sin(a1) * r, w, val);
            }
        }

        // runový znak do buňky (cx, cy, velikost s) – pár tahů podle semínka
        static void Glyph(float[] a, int n, float cx, float cy, float s, int seed, float w)
        {
            var rnd = new System.Random(seed);
            Vector2 P(int i) { return new Vector2(cx + ((i % 3) - 1) * s * 0.5f, cy + ((i / 3) - 1) * s * 0.5f); }
            Line(a, n, P(1).x, P(1).y, P(7).x, P(7).y, w, 1f);   // hlavní svislý tah
            int strokes = 1 + rnd.Next(3);
            for (int k = 0; k < strokes; k++)
            {
                int p0 = rnd.Next(9), p1 = rnd.Next(9);
                if (p0 == p1) p1 = (p1 + 4) % 9;
                Line(a, n, P(p0).x, P(p0).y, P(p1).x, P(p1).y, w, 1f);
            }
        }

        static Texture2D FromAlpha(float[] a, int n, int h = -1)
        {
            if (h < 0) h = n;
            var tex = new Texture2D(n, h, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[n * h];
            for (int i = 0; i < px.Length; i++) px[i] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(a[i]) * 255));
            tex.SetPixels32(px); tex.Apply(true, true);
            return tex;
        }

        static Texture2D MakeRune()
        {
            int n = 256; var a = new float[n * n]; float c = n * 0.5f;
            Circle(a, n, 124f, 2.2f, 1f);
            Circle(a, n, 116f, 1.2f, 0.8f);
            Circle(a, n, 84f, 1.6f, 0.9f);
            for (int i = 0; i < 12; i++)   // znaky mezi kruhy
            {
                float ang = (i + 0.5f) / 12f * Mathf.PI * 2f;
                Glyph(a, n, c + Mathf.Cos(ang) * 100f, c + Mathf.Sin(ang) * 100f, 14f, 17 + i * 31, 1.6f);
            }
            for (int i = 0; i < 6; i++)   // šesticípá hvězda uvnitř
            {
                float a0 = i / 6f * Mathf.PI * 2f, a1 = (i + 2) / 6f * Mathf.PI * 2f;
                Line(a, n, c + Mathf.Cos(a0) * 84f, c + Mathf.Sin(a0) * 84f, c + Mathf.Cos(a1) * 84f, c + Mathf.Sin(a1) * 84f, 1.6f, 0.85f);
            }
            Circle(a, n, 30f, 1.4f, 0.9f);
            for (int i = 0; i < a.Length; i++)   // jemná záře uvnitř
            {
                float x = (i % n) - c, y = (i / n) - c; float r = Mathf.Sqrt(x * x + y * y) / c;
                a[i] = Mathf.Max(a[i], r < 1f ? Mathf.SmoothStep(0.96f, 0.3f, r) * 0.18f : 0f);
            }
            return FromAlpha(a, n);
        }

        static Texture2D MakeCrack()
        {
            int n = 256; var a = new float[n * n]; float c = n * 0.5f;
            var rnd = new System.Random(5);
            for (int b = 0; b < 9; b++)
            {
                float ang = b / 9f * Mathf.PI * 2f + (float)rnd.NextDouble() * 0.4f;
                float x = c, y = c, w = 3.2f;
                for (int s = 0; s < 9; s++)
                {
                    ang += ((float)rnd.NextDouble() - 0.5f) * 0.9f;
                    float len = 9f + (float)rnd.NextDouble() * 8f;
                    float nx = x + Mathf.Cos(ang) * len, ny = y + Mathf.Sin(ang) * len;
                    Line(a, n, x, y, nx, ny, w, 1f - s * 0.07f);
                    if (rnd.NextDouble() < 0.35)   // odbočka
                    {
                        float ba = ang + (rnd.NextDouble() < 0.5 ? 0.8f : -0.8f);
                        Line(a, n, nx, ny, nx + Mathf.Cos(ba) * len * 0.8f, ny + Mathf.Sin(ba) * len * 0.8f, w * 0.6f, 0.7f);
                    }
                    x = nx; y = ny; w = Mathf.Max(1f, w * 0.85f);
                }
            }
            for (int i = 0; i < a.Length; i++)
            {
                float x = (i % n) - c, y = (i / n) - c; float r = Mathf.Sqrt(x * x + y * y) / c;
                a[i] = Mathf.Max(a[i] * Mathf.Clamp01(1.15f - r), r < 0.35f ? (0.35f - r) * 1.2f : 0f);
            }
            return FromAlpha(a, n);
        }

        static Texture2D MakeRuneStrip()
        {
            int w = 512, h = 64; var a = new float[w * h];
            // čáry nahoře a dole, mezi nimi 12 znaků (dlaždice se opakuje kolem dokola)
            for (int x = 0; x < w; x++) { a[6 * w + x] = 0.9f; a[7 * w + x] = 0.6f; a[57 * w + x] = 0.9f; a[56 * w + x] = 0.6f; }
            var tmp = new float[64 * 64];
            for (int g = 0; g < 12; g++)
            {
                System.Array.Clear(tmp, 0, tmp.Length);
                Glyph(tmp, 64, 32f, 32f, 30f, 101 + g * 13, 2.4f);
                int ox = Mathf.RoundToInt(g * w / 12f) + 5;
                for (int y = 0; y < 64; y++) for (int x = 0; x < 64; x++) { int tx = ox + x - 16; if (tx >= 0 && tx < w && tmp[y * 64 + x] > a[y * w + tx]) a[y * w + tx] = tmp[y * 64 + x]; }
            }
            var tex = FromAlpha(a, w, h);
            tex.wrapMode = TextureWrapMode.Repeat;
            return tex;
        }

        // ------------------------------------------------------------------ sítě a materiály
        static Mesh Quad { get { if (mQuad == null) mQuad = PrimMesh(PrimitiveType.Quad); return mQuad; } }
        static Mesh Sphere { get { if (mSphere == null) mSphere = PrimMesh(PrimitiveType.Sphere); return mSphere; } }

        static Mesh PrimMesh(PrimitiveType p)
        {
            var g = GameObject.CreatePrimitive(p);
            var m = g.GetComponent<MeshFilter>().sharedMesh;
            Object.Destroy(g);
            return m;
        }

        /// <summary>Otevřený válec: poloměr 0,5, výška 0–1, u kolem dokola (0–1), v nahoru.</summary>
        static Mesh Tube
        {
            get
            {
                if (mTube != null) return mTube;
                int seg = 40; var v = new List<Vector3>(); var uv = new List<Vector2>(); var n = new List<Vector3>(); var t = new List<int>();
                for (int i = 0; i <= seg; i++)
                {
                    float a = i / (float)seg * Mathf.PI * 2f; var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                    v.Add(d * 0.5f); v.Add(d * 0.5f + Vector3.up); n.Add(d); n.Add(d);
                    uv.Add(new Vector2(i / (float)seg, 0)); uv.Add(new Vector2(i / (float)seg, 1));
                }
                for (int i = 0; i < seg; i++) { int a = i * 2; t.Add(a); t.Add(a + 1); t.Add(a + 2); t.Add(a + 1); t.Add(a + 3); t.Add(a + 2); }
                mTube = new Mesh { name = "fx_tube" }; mTube.SetVertices(v); mTube.SetNormals(n); mTube.SetUVs(0, uv); mTube.SetTriangles(t, 0);
                return mTube;
            }
        }

        /// <summary>Oblouk (výseč mezikruží) v rovině XZ: od úhlu a0 do a1 (stupně, 0 = vpřed +Z, kladně doprava), u podél oblouku, v od vnitřku ven.</summary>
        static Mesh ArcMesh(float r, float width, float a0, float a1)
        {
            int seg = Mathf.Clamp(Mathf.CeilToInt(Mathf.Abs(a1 - a0) / 6f), 6, 120);
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            for (int i = 0; i <= seg; i++)
            {
                float k = i / (float)seg; float a = Mathf.Lerp(a0, a1, k) * Mathf.Deg2Rad;
                var d = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a));
                float wk = width * Mathf.Lerp(0.55f, 1f, Mathf.Sin(k * Mathf.PI));   // uprostřed nejširší (srpek)
                v.Add(d * (r - wk)); v.Add(d * r);
                uv.Add(new Vector2(k, 0)); uv.Add(new Vector2(k, 1));
            }
            for (int i = 0; i < seg; i++) { int a = i * 2; t.Add(a); t.Add(a + 1); t.Add(a + 2); t.Add(a + 1); t.Add(a + 3); t.Add(a + 2); }
            var m = new Mesh { name = "fx_arc" }; m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(t, 0); m.RecalculateNormals();
            return m;
        }

        /// <summary>v0.21.0 (G1): materiál pro částice atmosféry (0 = záře, 1 = měkká skvrna, 2 = dým).</summary>
        public static Material ParticleMat(int kind, bool add) => Mat(kind == 0 ? Tex.Glow : kind == 1 ? Tex.Soft : Tex.Smoke, add);

        static Material Mat(Tex tex, bool add, float fresnel = 0f)
        {
            long key = ((long)tex << 8) | (add ? 1L : 0L) | ((long)(fresnel * 10f) << 16);
            if (mats.TryGetValue(key, out var m) && m != null) return m;
            if (shader == null) shader = Shader.Find("M2/FX");
            m = new Material(shader) { name = "fx_" + tex };
            m.SetTexture("_MainTex", T(tex));
            m.SetFloat("_SrcBlend", 1f);   // shader násobí barvu alfou sám (premultiplied)
            m.SetFloat("_DstBlend", add ? 1f : 10f);
            m.SetFloat("_Fresnel", fresnel);
            m.renderQueue = 3050;
            mats[key] = m;
            return m;
        }

        // ------------------------------------------------------------------ běh efektu
        /// <summary>Jeden kus efektu: každý snímek dostane průběh k (0–1) a nastaví si barvu, velikost, odhalení.</summary>
        public class Piece : MonoBehaviour
        {
            public float life, age;
            public System.Action<Piece, float> step;
            public Transform follow; public Vector3 followOff; public bool billboard;
            public Renderer rend; public Color baseColor;
            MaterialPropertyBlock mpb;
            static readonly int idColor = Shader.PropertyToID("_Color"), idReveal = Shader.PropertyToID("_Reveal"), idTail = Shader.PropertyToID("_Tail");

            public void Set(float alpha, float reveal = -1f, float tail = 0.6f)
            {
                if (rend == null) return;
                if (mpb == null) mpb = new MaterialPropertyBlock();
                var c = baseColor; c.a *= Mathf.Clamp01(alpha);
                mpb.SetColor(idColor, c);
                mpb.SetFloat(idReveal, reveal);
                mpb.SetFloat(idTail, tail);
                rend.SetPropertyBlock(mpb);
            }

            void LateUpdate()
            {
                age += Time.deltaTime;
                float k = age / life;
                if (k >= 1f) { Destroy(gameObject); return; }
                if (follow != null) transform.position = follow.position + followOff;
                if (billboard && Cam != null) transform.rotation = Cam.transform.rotation;
                step?.Invoke(this, k);
            }

            void OnDestroy()
            {
                var mf = GetComponent<MeshFilter>();
                if (mf != null && mf.sharedMesh != null && mf.sharedMesh.name == "fx_arc") Destroy(mf.sharedMesh);
            }
        }

        static Piece Make(string name, Mesh mesh, Material mat, Color c, float life, System.Action<Piece, float> step)
        {
            Spawned++;
            var g = new GameObject("fx_" + name);
            g.transform.SetParent(Root, false);
            g.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = g.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            var p = g.AddComponent<Piece>();
            p.rend = mr; p.baseColor = c; p.life = Mathf.Max(0.05f, life); p.step = step;
            p.Set(0f);
            return p;
        }

        // časování: efekt se spustí později (podle animace), pozice se čte až v tu chvíli
        class Runner : MonoBehaviour
        {
            public readonly List<(float t, Object owner, System.Action a)> q = new List<(float, Object, System.Action)>();
            void Update()
            {
                float now = Time.time;
                for (int i = q.Count - 1; i >= 0; i--)
                {
                    if (q[i].t > now) continue;
                    var e = q[i]; q.RemoveAt(i);
                    if (e.owner == null) continue;   // postava mezitím zmizela
                    try { e.a(); } catch (System.Exception ex) { Debug.LogException(ex); }
                }
            }
        }
        static Runner runner;

        public static void At(float delay, Object owner, System.Action a)
        {
            if (!Application.isPlaying) return;
            if (delay <= 0f) { a(); return; }
            if (runner == null) runner = Root.gameObject.AddComponent<Runner>();
            runner.q.Add((Time.time + delay, owner, a));
        }

        static float Out(float k) => 1f - (1f - k) * (1f - k);
        static float Fade(float k, float fin = 0.12f) => Mathf.Clamp01(k / fin) * Mathf.Clamp01((1f - k) / 0.45f);

        /// <summary>Materiál stopy seku (jas k hrotu čepele, sčítání světla).</summary>
        public static Material TrailMat => Mat(Tex.Slash, true);

        /// <summary>Trvalý kus efektu (aura buffu): kind 0 záře, 1 runový kruh, 2 bublina, 3 pás run, 4 paprsek, 5 měkká skvrna, 6 kroužek, 7 dým.</summary>
        public static Piece Persist(string name, int kind, Color c)
        {
            Mesh mesh = kind == 2 ? Sphere : kind == 3 ? Tube : Quad;
            Material m = kind == 0 ? Mat(Tex.Glow, true) : kind == 1 ? Mat(Tex.Rune, true) : kind == 2 ? Mat(Tex.Soft, true, 2.5f)
                       : kind == 3 ? Mat(Tex.RuneStrip, true) : kind == 4 ? Mat(Tex.Beam, true) : kind == 5 ? Mat(Tex.Soft, true)
                       : kind == 6 ? Mat(Tex.Ring, true) : Mat(Tex.Smoke, false);
            var p = Make(name, mesh, m, c, 1e9f, null);
            Spawned--;
            return p;
        }

        // ------------------------------------------------------------------ stavební kameny
        /// <summary>Kulatý záblesk otočený ke kameře.</summary>
        public static void Flash(Vector3 pos, Color c, float size, float life = 0.25f, bool add = true)
        {
            if (!Application.isPlaying) return;
            var p = Make("flash", Quad, Mat(Tex.Glow, add), c, life, (q, k) =>
            {
                q.transform.localScale = Vector3.one * size * (0.6f + Out(k) * 0.6f);
                q.Set(1f - k * k);
            });
            p.transform.position = pos; p.billboard = true;
        }

        /// <summary>Plochý obrazec na zemi (runa, prasklina, kruh): roste z r0 na r1, otáčí se.</summary>
        public static void Ground(Vector3 pos, Color c, float r0, float r1, float life, int kind = 0, float spin = 0f, bool add = true, Transform follow = null)
        {
            if (!Application.isPlaying) return;
            var tex = kind == 1 ? Tex.Crack : kind == 2 ? Tex.Ring : kind == 3 ? Tex.Soft : Tex.Rune;
            var n = GroundNormal(pos, Mathf.Max(1f, r1 * 0.7f));
            pos = WorldMap.GroundAt(pos) + n * 0.1f;
            float a0 = Random.Range(0f, 360f);
            var tilt = Quaternion.FromToRotation(Vector3.up, n);   // obrazec leží na svahu, nezařízne se do něj
            var p = Make("ground", Quad, Mat(tex, add), c, life, (q, k) =>
            {
                float s = Mathf.Lerp(r0, r1, kind == 2 ? Out(k) : Out(Mathf.Clamp01(k * 2.5f))) * 2f;
                q.transform.localScale = new Vector3(s, s, 1f);
                q.transform.rotation = tilt * Quaternion.Euler(90f, a0 + spin * k * life, 0f);
                q.Set(kind == 2 ? (1f - k) : Fade(k, 0.1f));
            });
            p.transform.position = pos;
            if (follow != null) { p.follow = follow; p.followOff = pos - follow.position; }
            p.transform.rotation = tilt * Quaternion.Euler(90f, a0, 0f);
        }

        /// <summary>Normála terénu z výšek kolem bodu (rozteč d).</summary>
        public static Vector3 GroundNormal(Vector3 p, float d)
        {
            float hx0 = WorldMap.GroundAt(p - Vector3.right * d).y, hx1 = WorldMap.GroundAt(p + Vector3.right * d).y;
            float hz0 = WorldMap.GroundAt(p - Vector3.forward * d).y, hz1 = WorldMap.GroundAt(p + Vector3.forward * d).y;
            var n = new Vector3(hx0 - hx1, 2f * d, hz0 - hz1).normalized;
            return n.y < 0.5f ? Vector3.up : n;
        }

        /// <summary>Rázová vlna: nízká svítící stěna, která se rozběhne do stran.</summary>
        public static void Wall(Vector3 pos, Color c, float r0, float r1, float height, float life)
        {
            if (!Application.isPlaying) return;
            pos = WorldMap.GroundAt(pos);
            var p = Make("wall", Tube, Mat(Tex.Vert, true), c, life, (q, k) =>
            {
                float r = Mathf.Lerp(r0, r1, Out(k)) * 2f;
                q.transform.localScale = new Vector3(r, height * (1f - k * 0.6f), r);
                q.Set(0.42f * (1f - k) * (1f - k));
            });
            p.transform.position = pos;
        }

        /// <summary>Svislý sloup světla.</summary>
        public static void Pillar(Vector3 pos, Color c, float radius, float height, float life, bool fromGround = true)
        {
            if (!Application.isPlaying) return;
            if (fromGround) pos = WorldMap.GroundAt(pos);
            var p = Make("pillar", Tube, Mat(Tex.Vert, true), c, life, (q, k) =>
            {
                float w = radius * 2f * (k < 0.2f ? Out(k / 0.2f) : 1f - (k - 0.2f) * 0.7f);
                q.transform.localScale = new Vector3(w, height * (0.4f + Out(Mathf.Min(1f, k * 4f)) * 0.6f), w);
                q.Set(0.6f * (1f - k * k));
            });
            p.transform.position = pos;
            var core = Make("pillar_core", Tube, Mat(Tex.Vert, true), Color.Lerp(c, Color.white, 0.6f), life * 0.7f, (q, k) =>
            {
                float w = radius * 0.5f * (1f - k);
                q.transform.localScale = new Vector3(w, height * 1.1f, w);
                q.Set(0.6f * (1f - k));
            });
            core.transform.position = pos;
        }

        /// <summary>Sek: srpek světla, který se odhaluje ve směru pohybu čepele a za sebou nechá slábnoucí ocas.
        /// Rovina oblouku: plane = natočení (0,0,0 = vodorovně), úhly a0→a1 (0 = vpřed, kladně doprava).</summary>
        public static void Sweep(Transform owner, Vector3 localPos, Quaternion plane, float radius, float width, float a0, float a1, Color c, float life, bool follow = false, float tail = 0.55f)
        {
            if (!Application.isPlaying || owner == null) return;
            var mesh = ArcMesh(radius, width, a0, a1);
            var p = Make("sweep", mesh, Mat(Tex.Slash, true), c, life, (q, k) =>
            {
                q.Set(1f, Mathf.Lerp(0f, 1f + tail, Out(k)), tail);
            });
            p.transform.position = owner.TransformPoint(localPos);
            p.transform.rotation = owner.rotation * plane;
            if (follow) { p.follow = owner; p.followOff = p.transform.position - owner.position; }
            // druhá, širší a slabší vrstva = rozmazání pohybu
            var glow = Make("sweep_glow", mesh, Mat(Tex.Slash, true), new Color(c.r, c.g, c.b, c.a * 0.35f), life, (q, k) =>
            {
                q.Set(1f, Mathf.Lerp(0f, 1f + tail * 1.6f, Out(k)), tail * 1.6f);
            });
            glow.transform.position = p.transform.position;
            glow.transform.rotation = p.transform.rotation;
            glow.transform.localScale = new Vector3(1.06f, 1f, 1.06f);
            if (follow) { glow.follow = owner; glow.followOff = p.followOff; }
        }

        /// <summary>Paprsek mezi dvěma body (otočený ke kameře).</summary>
        public static void Beam(Vector3 a, Vector3 b, Color c, float width, float life)
        {
            if (!Application.isPlaying) return;
            var p = Make("beam", Quad, Mat(Tex.Beam, true), c, life, (q, k) =>
            {
                PlaceBeam(q.transform, a, b, width * (1f - k * 0.7f));
                q.Set(1f - k);
            });
            PlaceBeam(p.transform, a, b, width);
        }

        static void PlaceBeam(Transform t, Vector3 a, Vector3 b, float width)
        {
            var d = b - a; float len = d.magnitude;
            if (len < 1e-4f) return;
            var dn = d / len;
            var cf = Cam != null ? Cam.transform.forward : Vector3.forward;
            var f = cf - dn * Vector3.Dot(cf, dn);
            if (f.sqrMagnitude < 1e-6f) f = Vector3.Cross(dn, Vector3.up);
            f.Normalize();
            t.position = (a + b) * 0.5f;
            t.rotation = Quaternion.LookRotation(f, Vector3.Cross(f, dn));   // osa x quadu = směr paprsku, plocha ke kameře
            t.localScale = new Vector3(len, width, 1f);
        }

        /// <summary>Klikatý blesk z a do b (několik paprsků).</summary>
        public static void Zap(Vector3 a, Vector3 b, Color c, float width, float life, int segs = 6)
        {
            if (!Application.isPlaying) return;
            var prev = a; var d = b - a; var side = Vector3.Cross(d, Vector3.up).normalized; if (side.sqrMagnitude < 0.01f) side = Vector3.right;
            var up = Vector3.Cross(side, d).normalized;
            float amp = d.magnitude * 0.08f;
            for (int i = 1; i <= segs; i++)
            {
                var next = i == segs ? b : a + d * (i / (float)segs) + side * Random.Range(-amp, amp) + up * Random.Range(-amp, amp);
                Beam(prev, next, c, width, life);
                Beam(prev, next, Color.Lerp(c, Color.white, 0.7f), width * 0.35f, life * 0.8f);
                prev = next;
            }
        }

        /// <summary>Jiskry: světelné čárky letící od bodu (protažené ve směru letu), s gravitací.</summary>
        public static void Sparks(Vector3 pos, Color c, int count, float speed, float life, Vector3 dir = default, float spread = 1f, float gravity = 7f, float size = 0.07f)
        {
            if (!Application.isPlaying) return;
            for (int i = 0; i < count; i++)
            {
                Vector3 v = dir == default ? Random.onUnitSphere : Vector3.Slerp(dir.normalized, Random.onUnitSphere, spread * 0.5f).normalized;
                if (dir == default) v.y = Mathf.Abs(v.y) * 0.8f + 0.2f;
                v *= speed * Random.Range(0.5f, 1f);
                float l = life * Random.Range(0.6f, 1.1f);
                Vector3 vel = v, p0 = pos;
                var p = Make("spark", Quad, Mat(Tex.Beam, true), c, l, null);
                p.step = (q, k) =>
                {
                    float dt = Time.deltaTime;
                    vel += Vector3.down * gravity * dt; vel *= 1f - dt * 1.5f;
                    p0 += vel * dt;
                    float len = Mathf.Clamp(vel.magnitude * 0.05f, size, size * 6f);
                    PlaceBeam(q.transform, p0 - vel.normalized * len, p0, size * (1f - k * 0.5f));
                    q.Set(1f - k);
                };
                p.transform.position = pos;
            }
        }

        /// <summary>Drobná světélka: stoupají (rise > 0) nebo se stahují do středu (rise &lt; 0), kroužením kolem osy.</summary>
        public static void Motes(Vector3 center, Color c, int count, float radius, float rise, float life, Transform follow = null, float size = 0.12f, float swirl = 2.5f)
        {
            if (!Application.isPlaying) return;
            for (int i = 0; i < count; i++)
            {
                float a0 = Random.Range(0f, Mathf.PI * 2f), r = radius * Random.Range(0.5f, 1f), h0 = Random.Range(0f, 0.6f);
                float l = life * Random.Range(0.6f, 1f);
                float sz = size * Random.Range(0.6f, 1.2f);
                Vector3 off = center - (follow != null ? follow.position : Vector3.zero);
                var p = Make("mote", Quad, Mat(Tex.Glow, true), c, l, null);
                p.billboard = true;
                p.step = (q, k) =>
                {
                    float a = a0 + k * swirl;
                    float rr = rise >= 0f ? r * (1f - k * 0.3f) : r * (1f - k);
                    float h = rise >= 0f ? h0 + k * rise : h0 * (1f - k) + (-rise) * (1f - k);
                    var basePos = (follow != null ? follow.position : Vector3.zero) + off;
                    q.transform.position = basePos + new Vector3(Mathf.Cos(a) * rr, h, Mathf.Sin(a) * rr);
                    q.transform.localScale = Vector3.one * sz * (rise >= 0f ? 1f - k * 0.5f : 0.5f + k);
                    q.Set(Fade(k, 0.15f));
                };
                p.transform.position = center;
            }
        }

        /// <summary>Dým / prach (běžná průhlednost, tmavé i světlé obláčky).</summary>
        public static void Smoke(Vector3 pos, Color c, int count, float radius, float size, float life, float rise = 0.6f)
        {
            if (!Application.isPlaying) return;
            for (int i = 0; i < count; i++)
            {
                var off = Random.insideUnitSphere * radius; off.y = Mathf.Abs(off.y) * 0.5f;
                var drift = new Vector3(off.x, 0, off.z).normalized * radius * 0.5f + Vector3.up * rise;
                float l = life * Random.Range(0.7f, 1.1f), sz = size * Random.Range(0.7f, 1.3f);
                Vector3 p0 = pos + off;
                var p = Make("smoke", Quad, Mat(Tex.Smoke, false), c, l, (q, k) =>
                {
                    q.transform.position = p0 + drift * Out(k);
                    q.transform.localScale = Vector3.one * sz * (0.6f + k * 0.8f);
                    q.Set(Fade(k, 0.15f));
                });
                p.billboard = true; p.transform.position = p0;
            }
        }

        /// <summary>Průhledná bublina se zářícím okrajem (štíty), krátce se nafoukne.</summary>
        public static void Bubble(Transform follow, Vector3 off, Color c, float radius, float life)
        {
            if (!Application.isPlaying || follow == null) return;
            var p = Make("bubble", Sphere, Mat(Tex.Soft, true, 2.5f), c, life, (q, k) =>
            {
                q.transform.localScale = Vector3.one * radius * 2f * (0.5f + Out(Mathf.Min(1f, k * 3f)) * 0.5f + k * 0.08f);
                q.Set(1f - k);
            });
            p.follow = follow; p.followOff = off;
            p.transform.position = follow.position + off;
        }

        /// <summary>Svislý pás runových znaků kolem postavy (roztočí se a zmizí).</summary>
        public static void RuneBand(Transform follow, float y, Color c, float radius, float life)
        {
            if (!Application.isPlaying || follow == null) return;
            var p = Make("runeband", Tube, Mat(Tex.RuneStrip, true), c, life, (q, k) =>
            {
                q.transform.localScale = new Vector3(radius * 2f * (1.4f - Out(Mathf.Min(1f, k * 3f)) * 0.4f), 0.3f, radius * 2f * (1.4f - Out(Mathf.Min(1f, k * 3f)) * 0.4f));
                q.transform.rotation = Quaternion.Euler(0, k * 220f, 0);
                q.Set(Fade(k, 0.15f));
            });
            p.follow = follow; p.followOff = Vector3.up * y;
            p.transform.position = follow.position + Vector3.up * y;
        }

        /// <summary>
        /// v0.17.0 (G1): zásah běžným úderem – jiskry podle zbraně. kind: 0 meč (kovové jiskry + záblesk), 1 vějíř a 2 zvonek (barevné
        /// světlo), 3 dýka (rychlé drobné jiskry), 4 luk (třísky a prach), -1 pěst / monstrum (prach). dir = směr úderu (od útočníka).
        /// </summary>
        public static void HitSpark(Vector3 pos, Vector3 dir, int kind, Color weapon, bool crit)
        {
            dir.y = 0f; dir = dir.sqrMagnitude > 0.001f ? dir.normalized : Vector3.forward;
            Vector3 up = Vector3.up * 0.35f;
            float k = crit ? 1.5f : 1f;
            switch (kind)
            {
                case 0:
                    Flash(pos, new Color(1f, 0.85f, 0.55f), 0.9f * k, 0.14f);
                    Sparks(pos, new Color(1f, 0.78f, 0.35f), crit ? 16 : 9, 6f * k, 0.32f, dir + up, 0.7f, 12f, 0.05f);
                    break;
                case 3:
                    Flash(pos, new Color(0.9f, 0.95f, 1f), 0.6f * k, 0.1f);
                    Sparks(pos, new Color(0.85f, 0.92f, 1f), crit ? 12 : 6, 8f * k, 0.18f, dir, 0.45f, 4f, 0.035f);
                    break;
                case 1:
                case 2:
                    var c = Color.Lerp(weapon, new Color(0.6f, 0.9f, 1f), 0.5f);
                    Flash(pos, c, 1.1f * k, 0.22f);
                    Motes(pos, c, crit ? 10 : 6, 0.35f, 0.9f, 0.45f, null, 0.09f, 3f);
                    break;
                case 4:
                    Flash(pos, new Color(1f, 0.92f, 0.7f), 0.55f * k, 0.1f);
                    Sparks(pos, new Color(0.55f, 0.4f, 0.25f), crit ? 9 : 5, 4f, 0.35f, -dir + up, 0.8f, 9f, 0.045f);
                    break;
                default:
                    Sparks(pos, new Color(0.7f, 0.62f, 0.5f), crit ? 8 : 5, 3f, 0.35f, dir + up, 0.9f, 8f, 0.06f);
                    break;
            }
            if (crit) Ground(new Vector3(pos.x, pos.y - 0.9f, pos.z), new Color(1f, 0.5f, 0.25f), 0.3f, 1.6f, 0.3f, 2);
        }

        /// <summary>v0.17.0 (G1): poslední úder série – krátký záblesk čepele a prstenec prachu.</summary>
        public static void Finisher(Transform owner, Color c)
        {
            Vector3 p = owner.position + owner.forward * 1.4f;
            Flash(p + Vector3.up * 1.1f, Color.Lerp(c, Color.white, 0.4f), 1.6f, 0.18f);
            Ground(p, new Color(0.75f, 0.68f, 0.55f), 0.4f, 2.4f, 0.45f, 3, 0f, false);
        }
    }
}
