using System.Collections.Generic;
using UnityEngine;

namespace M2
{
    /// <summary>
    /// v0.21.0 (G1): atmosféra dungeonů z částic (ParticleSystem + shader M2/FX).
    /// Nevreth: studená mlha u země a prach ve světle pochodní.
    /// Doly Černé rudy: teplý prach, občas se ze stropu sesype hlína s kamínky, z pece létají jiskry.
    /// Zapečetěný chrám: stoupající žhavé uhlíky a padající popel.
    /// U pochodní a pece stoupají drobné jiskry (jen do 28 m od hráče). Efekty běží jen na mapě, kde je hráč;
    /// částice žijí ve světě (zůstanou na místě, když hráč jde dál), emitory se drží u hráče.
    /// </summary>
    public class Atmosphere : MonoBehaviour
    {
        public static Atmosphere I;
        public static int TestPebbleFalls, TestSparkBursts;

        struct Fire { public Vector3 p; public Color c; public int map; public float rate; public bool furnace; public float acc; }
        static readonly List<Fire> fires = new List<Fire>();

        /// <summary>Pochodeň / pec: z plamene stoupají jiskry (volá se při stavění mapy).</summary>
        public static void AddFire(Vector3 p, Color c, int map, float rate = 2.2f, bool furnace = false)
        {
            fires.Add(new Fire { p = p, c = c, map = map, rate = rate, furnace = furnace, acc = Random.value });
        }

        class MapSet { public readonly List<ParticleSystem> loops = new List<ParticleSystem>(); public bool on; }
        readonly Dictionary<int, MapSet> sets = new Dictionary<int, MapSet>();
        ParticleSystem embers, sparks, pebbles, dust;
        Transform floorPlane;
        float pebbleT = 4f, burstT = 3f;
        int curMap = -1;

        public static void Ensure(Transform parent)
        {
            if (I != null) return;
            var go = new GameObject("Atmosphere");
            go.transform.SetParent(parent, false);
            I = go.AddComponent<Atmosphere>();
        }

        public static void ClearFires() { fires.Clear(); }
        void OnDestroy() { if (I == this) I = null; }

        void Awake()
        {
            embers = Make("torchEmbers", SkillFX.ParticleMat(0, true), 400);
            {
                var m = embers.main; m.gravityModifier = -0.05f;
                var n = embers.noise; n.enabled = true; n.strength = 0.35f; n.frequency = 0.9f; n.scrollSpeed = 0.6f; n.quality = ParticleSystemNoiseQuality.Low;
                Fade(embers, 0.05f, 0.6f);
                var sz = embers.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, 1f), new Keyframe(1, 0.3f)));
            }
            sparks = Make("sparks", SkillFX.ParticleMat(0, true), 200);
            {
                var m = sparks.main; m.gravityModifier = 0.9f;
                var r = sparks.GetComponent<ParticleSystemRenderer>(); r.renderMode = ParticleSystemRenderMode.Stretch; r.velocityScale = 0.06f; r.lengthScale = 1.2f;
                Fade(sparks, 0.01f, 0.5f);
            }
            dust = Make("dustPuff", SkillFX.ParticleMat(1, false), 300);
            {
                var m = dust.main; m.gravityModifier = 0.04f;
                var rot = dust.rotationOverLifetime; rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(-0.6f, 0.6f);
                var sz = dust.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, 0.4f), new Keyframe(1, 1.4f)));
                var vl = dust.limitVelocityOverLifetime; vl.enabled = true; vl.limit = 0.25f; vl.dampen = 0.08f;
                Fade(dust, 0.12f, 0.45f);
            }
            pebbles = Make("pebbles", Res.Lit(new Color(0.24f, 0.2f, 0.18f)), 80);
            {
                var m = pebbles.main; m.gravityModifier = 1f; m.startRotation3D = true;
                var r = pebbles.GetComponent<ParticleSystemRenderer>(); r.renderMode = ParticleSystemRenderMode.Mesh; r.mesh = PebbleMesh(); r.alignment = ParticleSystemRenderSpace.World;
                var rot = pebbles.rotationOverLifetime; rot.enabled = true; rot.separateAxes = true;
                rot.x = new ParticleSystem.MinMaxCurve(-4f, 4f); rot.y = new ParticleSystem.MinMaxCurve(-4f, 4f); rot.z = new ParticleSystem.MinMaxCurve(-4f, 4f);
                floorPlane = new GameObject("pebbleFloor").transform; floorPlane.SetParent(transform, false);
                var col = pebbles.collision; col.enabled = true; col.type = ParticleSystemCollisionType.Planes; col.SetPlane(0, floorPlane);
                col.bounce = new ParticleSystem.MinMaxCurve(0.15f, 0.35f); col.dampen = new ParticleSystem.MinMaxCurve(0.45f, 0.7f); col.lifetimeLoss = 0f;
                var sz = pebbles.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, 1f), new Keyframe(0.8f, 1f), new Keyframe(1f, 0f)));
            }
        }

        /// <summary>Nepravidelný kamínek (zkosený osmistěn, ostré hrany).</summary>
        static Mesh PebbleMesh()
        {
            var rnd = new System.Random(7);
            float J(float v) => v * (0.75f + (float)rnd.NextDouble() * 0.5f);
            var c = new[] { new Vector3(J(0.6f), 0, 0), new Vector3(-J(0.55f), 0, 0), new Vector3(0, J(0.4f), 0), new Vector3(0, -J(0.35f), 0), new Vector3(0, 0, J(0.5f)), new Vector3(0, 0, -J(0.5f)) };
            int[] f = { 0, 2, 4, 4, 2, 1, 1, 2, 5, 5, 2, 0, 0, 4, 3, 4, 1, 3, 1, 5, 3, 5, 0, 3 };
            var v = new Vector3[f.Length]; var t = new int[f.Length];
            for (int i = 0; i < f.Length; i++) { v[i] = c[f[i]]; t[i] = i; }
            var m = new Mesh { name = "pebble" }; m.vertices = v; m.triangles = t; m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }

        // ------------------------------------------------------------------ stavební kameny
        ParticleSystem Make(string name, Material mat, int max)
        {
            var go = new GameObject(name);
            go.SetActive(false);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var m = ps.main;
            m.loop = true; m.playOnAwake = true; m.duration = 5f;
            m.simulationSpace = ParticleSystemSimulationSpace.World;
            m.maxParticles = max; m.startSpeed = 0f;
            m.scalingMode = ParticleSystemScalingMode.Shape;
            var em = ps.emission; em.rateOverTime = 0f;
            var sh = ps.shape; sh.enabled = false;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.sortMode = ParticleSystemSortMode.Distance;
            go.SetActive(true);
            ps.Play();
            return ps;
        }

        /// <summary>Plynulé objevení a zmizení (alfa přes barvu během života).</summary>
        static void Fade(ParticleSystem ps, float inT, float outT)
        {
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, Mathf.Max(0.01f, inT)), new GradientAlphaKey(1f, 1f - outT), new GradientAlphaKey(0f, 1f) });
            col.color = g;
        }

        /// <summary>Částice v kvádru kolem hráče (emitor se drží u hráče, částice zůstávají ve světě).</summary>
        ParticleSystem Volume(MapSet set, string name, Material mat, int max, float rate, Vector3 box, float yOff,
            Vector2 life, Vector2 size, Color c0, Color c1, Vector3 vel, Vector3 velRand, float noise, float inT, float outT,
            ParticleSystemRenderMode mode = ParticleSystemRenderMode.Billboard, bool spin = false)
        {
            var ps = Make(name, mat, max);
            var m = ps.main;
            m.startLifetime = new ParticleSystem.MinMaxCurve(life.x, life.y);
            m.startSize = new ParticleSystem.MinMaxCurve(size.x, size.y);
            m.startColor = new ParticleSystem.MinMaxGradient(c0, c1);
            if (spin) m.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            var em = ps.emission; em.rateOverTime = rate * QualityMul;
            var sh = ps.shape; sh.enabled = true; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = box; sh.position = new Vector3(0, yOff, 0);
            var v = ps.velocityOverLifetime; v.enabled = true; v.space = ParticleSystemSimulationSpace.World;
            v.x = new ParticleSystem.MinMaxCurve(vel.x - velRand.x, vel.x + velRand.x);
            v.y = new ParticleSystem.MinMaxCurve(vel.y - velRand.y, vel.y + velRand.y);
            v.z = new ParticleSystem.MinMaxCurve(vel.z - velRand.z, vel.z + velRand.z);
            if (noise > 0f) { var n = ps.noise; n.enabled = true; n.strength = noise; n.frequency = 0.35f; n.scrollSpeed = 0.15f; n.quality = ParticleSystemNoiseQuality.Low; }
            if (spin) { var rot = ps.rotationOverLifetime; rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(-0.25f, 0.25f); }
            Fade(ps, inT, outT);
            var r = ps.GetComponent<ParticleSystemRenderer>(); r.renderMode = mode;
            if (mode == ParticleSystemRenderMode.HorizontalBillboard) r.sortMode = ParticleSystemSortMode.OldestInFront;
            set.loops.Add(ps);
            return ps;
        }

        static float QualityMul => GfxQuality.Level == 0 ? 0.5f : GfxQuality.Level == 1 ? 0.8f : 1f;

        MapSet Build(int map)
        {
            var set = new MapSet();
            if (map == Dungeon.MapIndex)
            {
                // Nevreth: studená mlha při zemi (ploché chuchvalce, pomalu se sunou) a prach ve vzduchu
                Volume(set, "nevrethFog", SkillFX.ParticleMat(2, false), 120, 7f, new Vector3(30f, 0.5f, 30f), 0.45f,
                    new Vector2(10f, 15f), new Vector2(3.5f, 6.5f), new Color(0.55f, 0.6f, 0.72f, 0.1f), new Color(0.42f, 0.46f, 0.6f, 0.07f),
                    new Vector3(0.12f, 0f, 0.05f), new Vector3(0.12f, 0f, 0.12f), 0f, 0.3f, 0.35f, ParticleSystemRenderMode.HorizontalBillboard, true);
                Volume(set, "nevrethMotes", SkillFX.ParticleMat(0, true), 160, 14f, new Vector3(20f, 3f, 20f), 1.8f,
                    new Vector2(6f, 10f), new Vector2(0.03f, 0.07f), new Color(0.75f, 0.8f, 1f, 0.5f), new Color(0.9f, 0.85f, 0.7f, 0.35f),
                    new Vector3(0f, -0.02f, 0f), new Vector3(0.05f, 0.03f, 0.05f), 0.12f, 0.2f, 0.3f);
            }
            else if (map == Mine.MapIndex)
            {
                // Doly: teplý prach v tlumeném světle luceren, nízký opar
                Volume(set, "mineMotes", SkillFX.ParticleMat(0, true), 220, 20f, new Vector3(20f, 3f, 20f), 1.6f,
                    new Vector2(6f, 10f), new Vector2(0.025f, 0.06f), new Color(1f, 0.85f, 0.6f, 0.45f), new Color(0.85f, 0.7f, 0.5f, 0.3f),
                    new Vector3(0.03f, -0.03f, 0f), new Vector3(0.05f, 0.03f, 0.05f), 0.1f, 0.2f, 0.3f);
                Volume(set, "mineHaze", SkillFX.ParticleMat(2, false), 70, 3.5f, new Vector3(26f, 1.2f, 26f), 1.2f,
                    new Vector2(12f, 16f), new Vector2(4f, 7f), new Color(0.55f, 0.46f, 0.36f, 0.1f), new Color(0.45f, 0.38f, 0.3f, 0.08f),
                    new Vector3(0.05f, 0f, 0f), new Vector3(0.06f, 0.01f, 0.06f), 0f, 0.35f, 0.35f, ParticleSystemRenderMode.Billboard, true);
            }
            else if (map == Temple.MapIndex)
            {
                // Chrám: žhavé uhlíky stoupají z puklin, shora se snáší popel
                Volume(set, "templeEmbers", SkillFX.ParticleMat(0, true), 320, 24f, new Vector3(22f, 0.4f, 22f), 0.25f,
                    new Vector2(4f, 7f), new Vector2(0.06f, 0.13f), new Color(2.2f, 1.1f, 0.3f, 1f), new Color(2f, 0.6f, 0.15f, 0.9f),
                    new Vector3(0f, 0.45f, 0f), new Vector3(0.08f, 0.2f, 0.08f), 0.45f, 0.08f, 0.45f);
                Volume(set, "templeAsh", SkillFX.ParticleMat(1, false), 200, 12f, new Vector3(22f, 0.5f, 22f), 5.5f,
                    new Vector2(7f, 11f), new Vector2(0.06f, 0.12f), new Color(0.7f, 0.66f, 0.62f, 0.85f), new Color(0.85f, 0.8f, 0.75f, 0.7f),
                    new Vector3(0.05f, -0.45f, 0.02f), new Vector3(0.08f, 0.1f, 0.08f), 0.25f, 0.15f, 0.25f);
                Volume(set, "templeHeat", SkillFX.ParticleMat(2, false), 60, 3f, new Vector3(26f, 0.6f, 26f), 0.5f,
                    new Vector2(10f, 14f), new Vector2(4f, 6.5f), new Color(0.45f, 0.18f, 0.1f, 0.07f), new Color(0.3f, 0.12f, 0.08f, 0.06f),
                    new Vector3(0f, 0.03f, 0f), new Vector3(0.08f, 0.02f, 0.08f), 0f, 0.35f, 0.35f, ParticleSystemRenderMode.HorizontalBillboard, true);
            }
            else if (map == Forest.MapIndex)
            {
                // Les šepotů: chuchvalce mlhy mezi kmeny, světlušky a padající listí
                Volume(set, "forestMist", SkillFX.ParticleMat(2, false), 110, 6f, new Vector3(46f, 0.8f, 46f), 0.7f,
                    new Vector2(11f, 16f), new Vector2(5f, 9f), new Color(0.7f, 0.86f, 0.82f, 0.09f), new Color(0.5f, 0.7f, 0.68f, 0.06f),
                    new Vector3(0.15f, 0f, 0.08f), new Vector3(0.15f, 0.01f, 0.15f), 0f, 0.35f, 0.35f, ParticleSystemRenderMode.HorizontalBillboard, true);
                Volume(set, "forestFireflies", SkillFX.ParticleMat(0, true), 220, 20f, new Vector3(34f, 3.4f, 34f), 1.9f,
                    new Vector2(5f, 9f), new Vector2(0.05f, 0.11f), new Color(0.7f, 1.9f, 1.3f, 1f), new Color(1.6f, 1.5f, 0.6f, 0.9f),
                    new Vector3(0f, 0.03f, 0f), new Vector3(0.16f, 0.1f, 0.16f), 0.5f, 0.25f, 0.35f);
                Volume(set, "forestLeaves", SkillFX.ParticleMat(1, false), 70, 5f, new Vector3(34f, 1f, 34f), 9f,
                    new Vector2(8f, 12f), new Vector2(0.09f, 0.17f), new Color(0.42f, 0.55f, 0.22f, 0.9f), new Color(0.7f, 0.5f, 0.2f, 0.9f),
                    new Vector3(0.25f, -0.85f, 0.1f), new Vector3(0.25f, 0.2f, 0.25f), 0.5f, 0.1f, 0.15f, ParticleSystemRenderMode.Billboard, true);
            }
            else if (map == SoulTree.MapIndex)
            {
                // Strom duší: světlo stoupá z propasti a duše se vznášejí kolem větví
                Volume(set, "soulMotes", SkillFX.ParticleMat(0, true), 380, 34f, new Vector3(44f, 12f, 44f), 1f,
                    new Vector2(7f, 11f), new Vector2(0.05f, 0.13f), new Color(0.5f, 1.9f, 1.6f, 1f), new Color(0.9f, 1.4f, 2f, 0.9f),
                    new Vector3(0f, 0.4f, 0f), new Vector3(0.12f, 0.2f, 0.12f), 0.4f, 0.2f, 0.35f);
                Volume(set, "soulMist", SkillFX.ParticleMat(2, false), 70, 4f, new Vector3(50f, 3f, 50f), -5f,
                    new Vector2(12f, 17f), new Vector2(7f, 12f), new Color(0.3f, 0.7f, 0.66f, 0.07f), new Color(0.2f, 0.45f, 0.5f, 0.05f),
                    new Vector3(0.1f, 0.04f, 0.05f), new Vector3(0.15f, 0.03f, 0.15f), 0f, 0.35f, 0.35f, ParticleSystemRenderMode.Billboard, true);
            }
            foreach (var ps in set.loops) ps.gameObject.SetActive(false);
            return set;
        }

        // ------------------------------------------------------------------ běh
        void Update()
        {
            var w = World.I;
            var pl = w != null ? w.local : null;
            int map = -1;
            if (pl != null) { var wm = WorldMap.At(pl.transform.position); map = wm != null ? wm.index : -1; }
            if (map != curMap)
            {
                foreach (var kv in sets) if (kv.Value.on) { foreach (var ps in kv.Value.loops) ps.gameObject.SetActive(false); kv.Value.on = false; }
                curMap = map;
                if (map == Dungeon.MapIndex || map == Mine.MapIndex || map == Temple.MapIndex || map == Forest.MapIndex || map == SoulTree.MapIndex)
                {
                    if (!sets.TryGetValue(map, out var set)) sets[map] = set = Build(map);
                    foreach (var ps in set.loops) ps.gameObject.SetActive(true);
                    set.on = true;
                    Prewarm(set);
                }
            }
            if (pl == null || map < 0) return;
            Vector3 pp = pl.transform.position;
            if (sets.TryGetValue(map, out var cur) && cur.on)
                foreach (var ps in cur.loops) ps.transform.position = pp;

            float dt = Time.deltaTime;
            // jiskry z pochodní a pece v okolí
            for (int i = 0; i < fires.Count; i++)
            {
                var f = fires[i];
                if (f.map != map || (f.p - pp).sqrMagnitude > 28f * 28f) continue;
                f.acc += f.rate * dt * QualityMul;
                while (f.acc >= 1f)
                {
                    f.acc -= 1f;
                    var ep = new ParticleSystem.EmitParams
                    {
                        // výheň / pec: širší ohniště, jiskry nízko a krátce (nad výhní je digestoř – nesmí jí proletět)
                        position = f.p + (f.furnace ? new Vector3(Random.Range(-0.5f, 0.5f), Random.Range(0f, 0.05f), Random.Range(-0.3f, 0.3f))
                                                    : new Vector3(Random.Range(-0.08f, 0.08f), Random.Range(0f, 0.15f), Random.Range(-0.08f, 0.08f))),
                        velocity = new Vector3(Random.Range(-0.12f, 0.12f), f.furnace ? Random.Range(0.3f, 0.6f) : Random.Range(0.5f, 1.1f), Random.Range(-0.12f, 0.12f)),
                        startSize = Random.Range(0.025f, 0.055f),
                        startLifetime = f.furnace ? Random.Range(0.5f, 0.9f) : Random.Range(0.8f, 1.7f),
                        startColor = Color.Lerp(f.c, new Color(1f, 0.92f, 0.6f), Random.Range(0.2f, 0.7f)),
                        applyShapeToPosition = false
                    };
                    embers.Emit(ep, 1);
                }
                fires[i] = f;
            }
            if (map == Mine.MapIndex)
            {
                pebbleT -= dt;
                if (pebbleT <= 0f) { pebbleT = Random.Range(5f, 10f); PebbleFall(pp, -1f); }
                burstT -= dt;
                if (burstT <= 0f) { burstT = Random.Range(2.5f, 5f); FurnaceCrackle(pp); }
            }
        }

        /// <summary>Po vstupu na mapu rovnou naplnit okolí (ne až za pár sekund).</summary>
        static void Prewarm(MapSet set)
        {
            foreach (var ps in set.loops)
            {
                ps.Clear(true);
                ps.Simulate(6f, true, true, false);
                ps.Play();
            }
        }

        /// <summary>Doly: ze stropu se sesype hlína a pár kamínků (kousek od hráče, ne ve zdi).</summary>
        public void PebbleFall(Vector3 near, float dist)
        {
            Vector3 spot = near;
            bool found = false;
            for (int t = 0; t < 10 && !found; t++)
            {
                float a = Random.value * Mathf.PI * 2f, d = dist > 0f ? dist : Random.Range(4f, 10f);
                spot = near + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * d;
                found = !PathFind.Blocked(spot, 0.6f) && PathFind.Clear(near, spot, 0.2f);
            }
            if (!found) return;
            float floor = near.y;
            if (Physics.Raycast(spot + Vector3.up * 2.5f, Vector3.down, out var hit, 6f, ~0, QueryTriggerInteraction.Ignore)) floor = hit.point.y;
            spot.y = floor;
            floorPlane.position = spot + Vector3.up * 0.02f;
            floorPlane.rotation = Quaternion.identity;
            float top = floor + 3.4f;
            TestPebbleFalls++;
            // proud hlíny ze stropu
            for (int i = 0; i < 26; i++)
                dust.Emit(new ParticleSystem.EmitParams
                {
                    position = new Vector3(spot.x + Random.Range(-0.2f, 0.2f), top - Random.Range(0f, 1.2f), spot.z + Random.Range(-0.2f, 0.2f)),
                    velocity = new Vector3(Random.Range(-0.08f, 0.08f), Random.Range(-1.8f, -0.7f), Random.Range(-0.08f, 0.08f)),
                    startSize = Random.Range(0.35f, 0.7f),
                    startLifetime = Random.Range(1.6f, 2.6f),
                    startColor = new Color(0.5f, 0.42f, 0.33f, Random.Range(0.16f, 0.26f)),
                    rotation = Random.Range(0f, 360f),
                    applyShapeToPosition = false
                }, 1);
            int n = Random.Range(4, 8);
            for (int i = 0; i < n; i++)
                pebbles.Emit(new ParticleSystem.EmitParams
                {
                    position = new Vector3(spot.x + Random.Range(-0.3f, 0.3f), top - Random.Range(0f, 0.3f), spot.z + Random.Range(-0.3f, 0.3f)),
                    velocity = new Vector3(Random.Range(-0.4f, 0.4f), Random.Range(-1.5f, -0.3f), Random.Range(-0.4f, 0.4f)),
                    startSize = Random.Range(0.06f, 0.13f),
                    startLifetime = Random.Range(3f, 4.5f),
                    rotation3D = new Vector3(Random.Range(0f, 360f), Random.Range(0f, 360f), Random.Range(0f, 360f)),
                    startColor = Color.Lerp(new Color(0.75f, 0.7f, 0.65f), Color.white, Random.value),
                    applyShapeToPosition = false
                }, 1);
            // obláček prachu, kde hlína dopadne (asi za 0,8 s)
            StartCoroutine(Impact(spot, 0.8f));
        }

        System.Collections.IEnumerator Impact(Vector3 spot, float delay)
        {
            yield return new WaitForSeconds(delay);
            Sfx.Play(SfxId.HitStone, 0.12f, spot);
            for (int i = 0; i < 18; i++)
            {
                float a = Random.value * Mathf.PI * 2f;
                dust.Emit(new ParticleSystem.EmitParams
                {
                    position = spot + new Vector3(Mathf.Cos(a) * 0.2f, 0.15f, Mathf.Sin(a) * 0.2f),
                    velocity = new Vector3(Mathf.Cos(a), 0.25f, Mathf.Sin(a)) * Random.Range(0.4f, 0.9f),
                    startSize = Random.Range(0.5f, 0.95f),
                    startLifetime = Random.Range(1.8f, 2.8f),
                    startColor = new Color(0.52f, 0.44f, 0.35f, Random.Range(0.14f, 0.24f)),
                    rotation = Random.Range(0f, 360f),
                    applyShapeToPosition = false
                }, 1);
            }
        }

        /// <summary>Doly: z pece občas vylétne hrst jisker (padají obloukem, svítí jako čárky).</summary>
        void FurnaceCrackle(Vector3 pp)
        {
            for (int i = 0; i < fires.Count; i++)
            {
                var f = fires[i];
                if (!f.furnace || f.map != Mine.MapIndex || (f.p - pp).sqrMagnitude > 30f * 30f) continue;
                SparkBurst(f.p, Random.Range(8, 16));
            }
        }

        public void SparkBurst(Vector3 p, int count)
        {
            TestSparkBursts++;
            for (int k = 0; k < count; k++)
            {
                float a = Random.value * Mathf.PI * 2f;
                sparks.Emit(new ParticleSystem.EmitParams
                {
                    position = p + new Vector3(Random.Range(-0.3f, 0.3f), Random.Range(-0.1f, 0.2f), Random.Range(-0.3f, 0.3f)),
                    velocity = new Vector3(Mathf.Cos(a) * Random.Range(0.4f, 1.6f), Random.Range(1.2f, 3.2f), Mathf.Sin(a) * Random.Range(0.4f, 1.6f)),
                    startSize = Random.Range(0.02f, 0.04f),
                    startLifetime = Random.Range(0.6f, 1.2f),
                    startColor = Color.Lerp(new Color(1f, 0.55f, 0.15f), new Color(1f, 0.9f, 0.55f), Random.value),
                    applyShapeToPosition = false
                }, 1);
            }
        }

        /// <summary>Testy: počet živých částic atmosféry na aktuální mapě.</summary>
        public int LiveParticles()
        {
            int n = 0;
            if (sets.TryGetValue(curMap, out var s) && s.on) foreach (var ps in s.loops) n += ps.particleCount;
            return n + embers.particleCount + sparks.particleCount + dust.particleCount + pebbles.particleCount;
        }

        public int EmberCount => embers.particleCount;
    }
}
