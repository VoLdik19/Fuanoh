using System.Collections.Generic;
using UnityEngine;

namespace M2
{
    /// <summary>
    /// v0.25.0 (X7): drobný život kolem hráče – hejna ptáků na obloze (v Kalethu bílí rackové), motýli nad trávou, ryby pod hladinou
    /// (občas vyskočí) a kouř z komínů domů. Vše jen kolem hráče, mimo dungeony, počty podle kvality grafiky. Nic se neposílá po síti.
    /// </summary>
    public class Wildlife : MonoBehaviour
    {
        public static Wildlife I;
        static readonly List<(Vector3 p, int map)> chimneys = new List<(Vector3, int)>();

        /// <summary>Komín domu (volá VillageBuilder.House při stavění mapy).</summary>
        public static void AddChimney(Vector3 top, int map) => chimneys.Add((top, map));
        public static void ClearChimneys() => chimneys.Clear();
        public static int ChimneyCount => chimneys.Count;

        public static void Ensure(Transform parent)
        {
            if (I != null) return;
            var go = new GameObject("Wildlife");
            go.transform.SetParent(parent, false);
            I = go.AddComponent<Wildlife>();
        }
        void OnDestroy() { if (I == this) I = null; }

        class Bird { public Transform t, wl, wr; public Vector3 center; public float radius, angle, speed, height, flap, phase, glide; }
        class Fly { public Transform t, wl, wr; public Vector3 pos, target; public float flap, retarget; }
        class Fish { public Transform t, tail; public Vector3 pos, dir; public float speed, turn, jumpT = -1f, jumpCd; public Vector3 jumpFrom; }

        readonly List<Bird> birds = new List<Bird>();
        readonly List<Fly> flies = new List<Fly>();
        readonly List<Fish> fishes = new List<Fish>();
        ParticleSystem smoke;
        float smokeAcc, fishCheck;
        int curMap = -1;
        Material birdMat, gullMat, fishMat, flyMatA, flyMatB, flyMatC, flyBody;

        static float QualityMul => GfxQuality.Level == 0 ? 0.4f : GfxQuality.Level == 1 ? 0.7f : 1f;
        public int TestBirds => birds.Count;
        public int TestFlies => flies.Count;
        public int TestFish => fishes.Count;
        public int TestSmoke => smoke != null ? smoke.particleCount : 0;
        public string TestSmokeInfo()
        {
            var arr = new ParticleSystem.Particle[4];
            int n = smoke.GetParticles(arr);
            var sb = new System.Text.StringBuilder("chimney0=" + (chimneys.Count > 0 ? chimneys[0].p.ToString("F1") : "-"));
            for (int i = 0; i < n; i++) sb.Append(" p=" + arr[i].position.ToString("F1") + " s=" + arr[i].GetCurrentSize(smoke).ToString("F2") + " c=" + arr[i].GetCurrentColor(smoke));
            var r = smoke.GetComponent<ParticleSystemRenderer>();
            sb.Append(" mat=" + (r.sharedMaterial != null ? r.sharedMaterial.shader.name : "null") + " en=" + r.enabled + " vis=" + r.isVisible);
            return sb.ToString();
        }

        void Awake()
        {
            birdMat = Res.Lit(new Color(0.16f, 0.14f, 0.14f));
            gullMat = Res.Lit(new Color(0.95f, 0.95f, 0.92f));
            fishMat = Res.Lit(new Color(0.3f, 0.38f, 0.42f));
            flyMatA = Res.Lit(new Color(1f, 0.75f, 0.2f)); flyMatB = Res.Lit(new Color(0.55f, 0.75f, 1f)); flyMatC = Res.Lit(new Color(1f, 0.95f, 0.9f));
            flyBody = Res.Lit(new Color(0.15f, 0.12f, 0.1f));
            // kouř: jeden systém, částice se vypouštějí u komínů poblíž hráče
            var go = new GameObject("chimneySmoke");
            go.SetActive(false);
            go.transform.SetParent(transform, false);
            smoke = go.AddComponent<ParticleSystem>();
            smoke.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var m = smoke.main; m.loop = true; m.playOnAwake = true; m.simulationSpace = ParticleSystemSimulationSpace.World; m.maxParticles = 600; m.startSpeed = 0f; m.gravityModifier = -0.02f;
            var em = smoke.emission; em.rateOverTime = 0f;
            var sh = smoke.shape; sh.enabled = false;
            var n = smoke.noise; n.enabled = true; n.strength = 0.25f; n.frequency = 0.4f; n.scrollSpeed = 0.2f; n.quality = ParticleSystemNoiseQuality.Low;
            var sz = smoke.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, 0.35f), new Keyframe(1, 1.8f)));
            var rot = smoke.rotationOverLifetime; rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(-0.4f, 0.4f);
            var col = smoke.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.95f, 0.1f), new GradientAlphaKey(0.6f, 0.55f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = SkillFX.ParticleMat(1, false);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            r.sortMode = ParticleSystemSortMode.Distance;
            go.SetActive(true);
            smoke.Play();
        }

        // ------------------------------------------------------------------ modely (pár trojúhelníků)
        static Mesh tri, quad;
        static Mesh Tri()
        {
            if (tri != null) return tri;
            tri = new Mesh { name = "wing" };
            tri.vertices = new[] { new Vector3(0, 0, 0.12f), new Vector3(0, 0, -0.12f), new Vector3(1f, 0, -0.05f), new Vector3(0, 0, 0.12f), new Vector3(1f, 0, -0.05f), new Vector3(0, 0, -0.12f) };
            tri.triangles = new[] { 0, 2, 1, 3, 5, 4 };
            tri.RecalculateNormals(); tri.RecalculateBounds();
            return tri;
        }
        static Mesh Quad()
        {
            if (quad != null) return quad;
            quad = new Mesh { name = "flywing" };
            var v = new[] { new Vector3(0, 0, 0.5f), new Vector3(1f, 0, 0.8f), new Vector3(1f, 0, -0.6f), new Vector3(0, 0, -0.5f) };
            quad.vertices = new[] { v[0], v[1], v[2], v[3], v[0], v[1], v[2], v[3] };
            quad.triangles = new[] { 0, 1, 2, 0, 2, 3, 4, 6, 5, 4, 7, 6 };
            quad.RecalculateNormals(); quad.RecalculateBounds();
            return quad;
        }

        GameObject Part(string name, Transform parent, Mesh mesh, Material mat, Vector3 pos, Vector3 scale)
        {
            var g = new GameObject(name);
            g.transform.SetParent(parent, false);
            g.transform.localPosition = pos; g.transform.localScale = scale;
            g.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = g.AddComponent<MeshRenderer>(); mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mr.receiveShadows = false;
            return g;
        }

        Bird NewBird(Material m, float s)
        {
            var b = new Bird { t = new GameObject("bird").transform };
            b.t.SetParent(transform, false);
            var body = GameObject.CreatePrimitive(PrimitiveType.Capsule); Destroy(body.GetComponent<Collider>());
            body.transform.SetParent(b.t, false); body.transform.localRotation = Quaternion.Euler(90, 0, 0); body.transform.localScale = new Vector3(0.12f, 0.2f, 0.12f) * s;
            var br = body.GetComponent<MeshRenderer>(); br.sharedMaterial = m; br.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            b.wr = Part("wr", b.t, Tri(), m, new Vector3(0.04f * s, 0, 0), Vector3.one * 0.45f * s).transform;
            b.wl = Part("wl", b.t, Tri(), m, new Vector3(-0.04f * s, 0, 0), new Vector3(-0.45f, 0.45f, 0.45f) * s).transform;
            return b;
        }

        Fly NewFly(int k)
        {
            var f = new Fly { t = new GameObject("butterfly").transform };
            f.t.SetParent(transform, false);
            var m = k == 0 ? flyMatA : k == 1 ? flyMatB : flyMatC;
            var body = GameObject.CreatePrimitive(PrimitiveType.Capsule); Destroy(body.GetComponent<Collider>());
            body.transform.SetParent(f.t, false); body.transform.localRotation = Quaternion.Euler(90, 0, 0); body.transform.localScale = new Vector3(0.012f, 0.03f, 0.012f);
            body.GetComponent<MeshRenderer>().sharedMaterial = flyBody;
            f.wr = Part("wr", f.t, Quad(), m, Vector3.zero, Vector3.one * 0.07f).transform;
            f.wl = Part("wl", f.t, Quad(), m, Vector3.zero, new Vector3(-0.07f, 0.07f, 0.07f)).transform;
            return f;
        }

        Fish NewFish()
        {
            var f = new Fish { t = new GameObject("fish").transform };
            f.t.SetParent(transform, false);
            var body = GameObject.CreatePrimitive(PrimitiveType.Sphere); Destroy(body.GetComponent<Collider>());
            body.transform.SetParent(f.t, false); body.transform.localScale = new Vector3(0.12f, 0.09f, 0.42f);
            var mr = body.GetComponent<MeshRenderer>(); mr.sharedMaterial = fishMat; mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            f.tail = Part("tail", f.t, Tri(), fishMat, new Vector3(0, 0, -0.18f), new Vector3(0.18f, 0.18f, 0.18f)).transform;
            f.tail.localRotation = Quaternion.Euler(0, 90, 90);
            return f;
        }

        void ClearAll()
        {
            foreach (var b in birds) if (b.t) Destroy(b.t.gameObject);
            foreach (var f in flies) if (f.t) Destroy(f.t.gameObject);
            foreach (var f in fishes) if (f.t) Destroy(f.t.gameObject);
            birds.Clear(); flies.Clear(); fishes.Clear();
        }

        // ------------------------------------------------------------------ běh
        void Update()
        {
            var lp = World.I != null ? World.I.local : null;
            if (lp == null) return;
            Vector3 pp = lp.transform.position;
            var map = WorldMap.At(pp);
            int mi = map != null ? map.index : -1;
            bool outdoor = map != null && !map.IsDungeon;
            if (mi != curMap) { curMap = mi; ClearAll(); }
            float dt = Time.deltaTime;
            if (!outdoor) return;
            bool kaleth = map.IsKaleth;

            // --- ptáci: hejna kroužící vysoko nad krajinou kolem hráče
            int wantBirds = Mathf.RoundToInt((kaleth ? 10 : 12) * QualityMul);
            while (birds.Count < wantBirds)
            {
                int flock = Mathf.Min(wantBirds - birds.Count, Random.Range(3, 6));
                Vector3 c = pp + new Vector3(Random.Range(-60f, 60f), 0, Random.Range(-60f, 60f));
                float h = (kaleth ? 14f : 22f) + Random.Range(0f, 10f), rad = Random.Range(14f, 30f), sp = Random.Range(0.25f, 0.4f) * (Random.value < 0.5f ? -1 : 1);
                float a0 = Random.value * Mathf.PI * 2f;
                for (int i = 0; i < flock; i++)
                {
                    var b = NewBird(kaleth ? gullMat : birdMat, kaleth ? 1.3f : 1f);
                    b.center = c; b.radius = rad + i * 1.4f; b.angle = a0 - i * 0.09f * Mathf.Sign(sp); b.speed = sp; b.height = h + Random.Range(-1.5f, 1.5f);
                    b.phase = Random.value * 6f; b.flap = kaleth ? 6f : 9f;
                    birds.Add(b);
                }
            }
            for (int i = birds.Count - 1; i >= 0; i--)
            {
                var b = birds[i];
                b.angle += b.speed * dt * 12f / b.radius;
                b.center += new Vector3(Mathf.Sin(Time.time * 0.05f + b.phase * 0.1f), 0, Mathf.Cos(Time.time * 0.04f)) * dt * 1.2f;
                var p = b.center + new Vector3(Mathf.Cos(b.angle), 0, Mathf.Sin(b.angle)) * b.radius;
                float gy = map.Height(p.x, p.z);
                p.y = Mathf.Max(gy, map.waterLevel) + b.height + Mathf.Sin(Time.time * 0.6f + b.phase) * 1.2f;
                var dir = new Vector3(-Mathf.Sin(b.angle), 0, Mathf.Cos(b.angle)) * Mathf.Sign(b.speed);
                b.t.position = p;
                b.t.rotation = Quaternion.LookRotation(dir) * Quaternion.Euler(0, 0, -18f * Mathf.Sign(b.speed));
                // mávání s občasným plachtěním
                b.glide -= dt;
                if (b.glide < -3f) b.glide = Random.Range(1f, 2.5f);
                float w = b.glide > 0f ? 8f : Mathf.Sin(Time.time * b.flap + b.phase) * 38f;
                b.wr.localRotation = Quaternion.Euler(0, 0, w); b.wl.localRotation = Quaternion.Euler(0, 0, -w);
                if ((b.center - pp).sqrMagnitude > 130f * 130f) { Destroy(b.t.gameObject); birds.RemoveAt(i); }
            }

            // --- motýli nad trávou (ne v poušti Kalethu, ne ve vodě)
            int wantFlies = kaleth ? 0 : Mathf.RoundToInt(8 * QualityMul);
            int tries = 0;
            while (flies.Count < wantFlies && tries++ < 6)
            {
                Vector3 p = pp + new Vector3(Random.Range(-14f, 14f), 0, Random.Range(-14f, 14f));
                float gy = map.Height(p.x, p.z);
                if (gy < map.waterLevel + 0.2f) continue;
                var f = NewFly(Random.Range(0, 3));
                f.pos = new Vector3(p.x, gy + Random.Range(0.5f, 1.4f), p.z); f.target = f.pos; f.flap = Random.Range(14f, 20f);
                f.t.position = f.pos;
                flies.Add(f);
            }
            for (int i = flies.Count - 1; i >= 0; i--)
            {
                var f = flies[i];
                f.retarget -= dt;
                if (f.retarget <= 0f || (f.target - f.pos).sqrMagnitude < 0.04f)
                {
                    f.retarget = Random.Range(0.6f, 2f);
                    var tp = f.pos + new Vector3(Random.Range(-1.6f, 1.6f), 0, Random.Range(-1.6f, 1.6f));
                    tp.y = map.Height(tp.x, tp.z) + Random.Range(0.35f, 1.5f);
                    f.target = tp;
                }
                var d = f.target - f.pos;
                f.pos += d.normalized * Mathf.Min(d.magnitude, 1.1f * dt) + Vector3.up * Mathf.Sin(Time.time * 7f + i) * 0.25f * dt;
                f.t.position = f.pos;
                if (d.sqrMagnitude > 0.001f) f.t.rotation = Quaternion.Slerp(f.t.rotation, Quaternion.LookRotation(new Vector3(d.x, 0, d.z).normalized + Vector3.up * 0.01f), 4f * dt);
                float w = 15f + Mathf.Abs(Mathf.Sin(Time.time * f.flap + i)) * 70f;
                f.wr.localRotation = Quaternion.Euler(0, 0, w); f.wl.localRotation = Quaternion.Euler(0, 0, -w);
                if ((f.pos - pp).sqrMagnitude > 26f * 26f) { Destroy(f.t.gameObject); flies.RemoveAt(i); }
            }

            // --- ryby: jen kde je voda aspoň 0,7 m hluboko
            fishCheck -= dt;
            int wantFish = Mathf.RoundToInt((kaleth ? 14 : 6) * QualityMul);
            if (fishCheck <= 0f && fishes.Count < wantFish)
            {
                fishCheck = 0.25f;
                for (int k = 0; k < 4 && fishes.Count < wantFish; k++)
                {
                    Vector3 p = pp + new Vector3(Random.Range(-30f, 30f), 0, Random.Range(-30f, 30f));
                    float depth = map.waterLevel - map.Height(p.x, p.z);
                    if (depth < 0.7f) continue;
                    var f = NewFish();
                    f.pos = new Vector3(p.x, map.waterLevel - Mathf.Min(depth * 0.5f, 0.6f), p.z);
                    float a = Random.value * Mathf.PI * 2f; f.dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                    f.speed = Random.Range(0.6f, 1.4f); f.jumpCd = Random.Range(4f, 14f);
                    f.t.localScale = Vector3.one * Random.Range(0.8f, 1.4f) * (kaleth ? 1.2f : 1f);
                    fishes.Add(f);
                }
            }
            for (int i = fishes.Count - 1; i >= 0; i--)
            {
                var f = fishes[i];
                if (f.jumpT >= 0f)
                {
                    // výskok nad hladinu obloukem a šplouchnutí
                    f.jumpT += dt / 0.7f;
                    float k = Mathf.Clamp01(f.jumpT);
                    var jp = f.jumpFrom + f.dir * k * 1.4f; jp.y = map.waterLevel - 0.2f + Mathf.Sin(k * Mathf.PI) * 0.9f;
                    f.t.position = jp;
                    f.t.rotation = Quaternion.LookRotation(f.dir) * Quaternion.Euler(Mathf.Lerp(-55f, 55f, k), 0, 0);
                    if (f.jumpT >= 1f) { f.jumpT = -1f; f.pos = jp; f.pos.y = map.waterLevel - 0.35f; FX.Splash(new Vector3(jp.x, map.waterLevel, jp.z), new Color(0.85f, 0.92f, 1f), 0.5f); }
                    continue;
                }
                f.turn -= dt;
                if (f.turn <= 0f) { f.turn = Random.Range(1.5f, 4f); f.dir = Quaternion.Euler(0, Random.Range(-70f, 70f), 0) * f.dir; }
                var next = f.pos + f.dir * f.speed * dt;
                if (map.waterLevel - map.Height(next.x, next.z) < 0.6f) { f.dir = -f.dir; next = f.pos; }   // mělčina: otočit
                f.pos = next;
                f.t.position = f.pos;
                f.t.rotation = Quaternion.LookRotation(f.dir);
                f.tail.localRotation = Quaternion.Euler(0, 90 + Mathf.Sin(Time.time * 8f + i) * 25f, 90);
                f.jumpCd -= dt;
                if (f.jumpCd <= 0f && (f.pos - pp).sqrMagnitude < 25f * 25f) { f.jumpCd = Random.Range(8f, 20f); f.jumpT = 0f; f.jumpFrom = f.pos; FX.Splash(new Vector3(f.pos.x, map.waterLevel, f.pos.z), new Color(0.85f, 0.92f, 1f), 0.35f); }
                if ((f.pos - pp).sqrMagnitude > 45f * 45f) { Destroy(f.t.gameObject); fishes.RemoveAt(i); }
            }

            // --- kouř z komínů do 70 m
            smokeAcc += dt * 3.2f * QualityMul;
            if (smokeAcc >= 1f)
            {
                int n = (int)smokeAcc; smokeAcc -= n;
                for (int c = 0; c < chimneys.Count; c++)
                {
                    var ch = chimneys[c];
                    if (ch.map != mi || (ch.p - pp).sqrMagnitude > 70f * 70f) continue;
                    for (int k = 0; k < n; k++)
                    {
                        var ep = new ParticleSystem.EmitParams
                        {
                            position = ch.p + new Vector3(Random.Range(-0.1f, 0.1f), 0, Random.Range(-0.1f, 0.1f)),
                            velocity = new Vector3(0.18f + Random.Range(-0.05f, 0.1f), Random.Range(0.45f, 0.7f), Random.Range(-0.08f, 0.08f)),
                            startLifetime = Random.Range(3.5f, 5f), startSize = Random.Range(1.5f, 2.1f),
                            startColor = new Color(0.62f, 0.6f, 0.58f, 1f), rotation = Random.Range(0f, 360f),
                        };
                        smoke.Emit(ep, 1);
                    }
                }
            }
        }
    }
}
