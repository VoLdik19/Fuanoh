using System.Collections.Generic;
using UnityEngine;

namespace M2
{
    /// <summary>
    /// Třpyt vylepšené zbraně a zbroje (boty, šperky, helmy ani štíty se netřpytí). Na zbrani od +1 a na zbroji od +4
    /// problikávají malé hvězdičky: čím vyšší +, tím jich je víc, jsou větší a jasnější. +1 až +3 bílé, +4 až +6 zlaté, +7 až +9 modré.
    /// Zbroj má navíc od +1 lehké odlesky: občas po ní přeběhne měkký křížek světla (jako odlesk slunce na kovu).
    /// v0.25.0 (G2): zbraň od +7 má jemnou pulzující záři čepele (průsvitný obal se zářícími okraji), od +9 z ní stoupají jiskry
    /// a stopa úderu je výraznější – obojí v barvě povolání (HumanoidRig.auraJob; monstra a NPC modře podle stupně).
    /// Přidává ho HumanoidRig.SetEquipment, takže ho mají i ostatní hráči (stupeň + se posílá se vzhledem).
    /// </summary>
    public class ItemSparkle : MonoBehaviour
    {
        public int plus;
        public bool armor;          // kolem trupu místo po zbrani
        readonly List<Renderer> targets = new List<Renderer>();
        readonly List<(Transform t, float age, float life, float size)> stars = new List<(Transform, float, float, float)>();
        readonly Stack<Transform> pool = new Stack<Transform>();
        readonly List<(Transform t, float age, float life, float size)> glints = new List<(Transform, float, float, float)>();
        readonly Stack<Transform> glintPool = new Stack<Transform>();
        float spawnAcc, glintAcc;
        Material glintMat;
        Rig rig;
        Material mat;
        // v0.25.0 (G2): záře čepele a jiskry
        readonly List<Renderer> auraR = new List<Renderer>();
        readonly List<(Transform t, float age, float life, float size, Vector3 v)> motes = new List<(Transform, float, float, float, Vector3)>();
        readonly Stack<Transform> motePool = new Stack<Transform>();
        MaterialPropertyBlock auraMpb;
        Material moteMat;
        float moteAcc;
        Color auraCol = Color.clear;
        readonly float phase = Random.value * 6.28f;
        static Material auraMat;

        /// <summary>Barva záře podle povolání (válečník, šaman, ninja, cromer).</summary>
        public static Color JobAura(int job) =>
            job == 0 ? new Color(1f, 0.42f, 0.18f) : job == 1 ? new Color(0.35f, 0.8f, 1f) : job == 2 ? new Color(0.45f, 1f, 0.5f) : job == 3 ? new Color(0.78f, 0.38f, 1f) : new Color(0.3f, 0.6f, 1f);

        public static Color ColorFor(int plus) =>
            plus >= 7 ? new Color(0.3f, 0.6f, 1f) : plus >= 4 ? new Color(1f, 0.72f, 0.2f) : new Color(0.9f, 0.9f, 0.85f);

        /// <summary>Hvězdiček za sekundu podle stupně.</summary>
        public static float RateFor(int plus) => plus <= 0 ? 0f : 1.2f * plus + 0.25f * plus * plus;

        /// <summary>Odlesků na zbroji za sekundu (od +1, lehce přibývají).</summary>
        public static float GlintRateFor(int plus) => plus <= 0 ? 0f : 0.35f + plus * 0.12f;

        public static ItemSparkle Attach(GameObject host, int plus, bool armor)
        {
            if (host == null || plus <= 0) return null;
            var s = host.AddComponent<ItemSparkle>();
            s.plus = plus; s.armor = armor;
            return s;
        }

        void Start()
        {
            if (!armor)
                foreach (var r in GetComponentsInChildren<Renderer>(true)) targets.Add(r);
            rig = GetComponentInParent<Rig>();
            // od +7 mají hvězdičky třpytu stejnou barvu jako záře (barva povolání), aby modré nepřebíjely oranžovou apod.
            mat = Res.Emissive(!armor && plus >= 7 ? Color.Lerp(AuraColor(), Color.white, 0.2f) : ColorFor(plus), 0.6f + plus * 0.12f);
            if (!armor && plus >= 7) BuildAura();
            if (armor) glintMat = Res.Emissive(Color.Lerp(Color.white, ColorFor(plus), 0.35f), 0.5f + plus * 0.06f);
        }

        /// <summary>Obal kolem každého dílu zbraně: stejný mesh, zvětšený kolem středu (tenké rozměry víc), aditivní shader se zářícími okraji.</summary>
        void BuildAura()
        {
            if (auraMat == null)
            {
                var sh = Shader.Find("M2/FX");
                if (sh == null) return;
                auraMat = new Material(sh) { name = "weapon_aura" };
                auraMat.SetFloat("_SrcBlend", 1f); auraMat.SetFloat("_DstBlend", 1f); auraMat.SetFloat("_Fresnel", 1.6f);
                auraMat.renderQueue = 3050;
            }
            auraMpb = new MaterialPropertyBlock();
            foreach (var r in targets)
            {
                var mf = r != null ? r.GetComponent<MeshFilter>() : null;
                if (mf == null || mf.sharedMesh == null) continue;
                var b = mf.sharedMesh.bounds;
                float pad = 0.022f / Mathf.Max(0.001f, r.transform.lossyScale.x);
                var sc = new Vector3(Mathf.Min(3f, 1f + pad / Mathf.Max(0.002f, b.extents.x)), Mathf.Min(3f, 1f + pad / Mathf.Max(0.002f, b.extents.y)), Mathf.Min(3f, 1f + pad / Mathf.Max(0.002f, b.extents.z)));
                var g = new GameObject("aura");
                g.transform.SetParent(r.transform, false);
                g.transform.localScale = sc;
                g.transform.localPosition = b.center - Vector3.Scale(b.center, sc);
                g.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
                var mr = g.AddComponent<MeshRenderer>();
                mr.sharedMaterial = auraMat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
                auraR.Add(mr);
            }
        }

        Color AuraColor()
        {
            if (auraCol.a > 0f) return auraCol;
            var hr = rig as HumanoidRig;
            auraCol = hr != null && hr.auraJob >= 0 ? JobAura(hr.auraJob) : ColorFor(plus);
            return auraCol;
        }

        void UpdateAura(Camera cam, bool hidden)
        {
            if (auraR.Count == 0) return;
            var c = AuraColor();
            float pulse = 0.55f + 0.25f * Mathf.Sin(Time.time * 2.6f + phase);
            float k = hidden ? 0f : pulse * (0.55f + (plus - 7) * 0.35f);
            auraMpb.SetColor("_Color", new Color(c.r, c.g, c.b, 1f) * k);
            foreach (var r in auraR) if (r != null) { r.enabled = !hidden; r.SetPropertyBlock(auraMpb); }
            if (plus < 9) return;
            // +9: jiskry stoupají z čepele
            if (!hidden) moteAcc += Time.deltaTime * 14f;
            if (moteMat == null) moteMat = Res.Emissive(c, 2.2f);
            while (moteAcc >= 1f)
            {
                moteAcc -= 1f;
                Transform t;
                if (motePool.Count > 0) { t = motePool.Pop(); t.gameObject.SetActive(true); }
                else
                {
                    var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    Destroy(g.GetComponent<Collider>());
                    g.name = "mote";
                    var mr = g.GetComponent<MeshRenderer>();
                    mr.sharedMaterial = moteMat;
                    mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    t = g.transform;
                }
                t.SetParent(null, true);
                t.position = RandomPoint();
                t.rotation = Random.rotation;
                var v = new Vector3(Random.Range(-0.15f, 0.15f), Random.Range(0.35f, 0.7f), Random.Range(-0.15f, 0.15f));
                motes.Add((t, 0f, Random.Range(0.6f, 1.1f), Random.Range(0.018f, 0.032f), v));
            }
            for (int i = motes.Count - 1; i >= 0; i--)
            {
                var (t, age, life, size, v) = motes[i];
                age += Time.deltaTime;
                if (t == null) { motes.RemoveAt(i); continue; }
                if (age >= life) { t.gameObject.SetActive(false); motePool.Push(t); motes.RemoveAt(i); continue; }
                t.position += v * Time.deltaTime;
                t.Rotate(90f * Time.deltaTime, 140f * Time.deltaTime, 0, Space.Self);
                t.localScale = Vector3.one * size * Mathf.Sin(age / life * Mathf.PI);
                motes[i] = (t, age, life, size, v);
            }
        }

        void OnDestroy()
        {
            foreach (var m in motes) if (m.t != null) Destroy(m.t.gameObject);
            foreach (var t in motePool) if (t != null) Destroy(t.gameObject);
        }

        /// <summary>Počet jisker +9 (autotest).</summary>
        public int ActiveMotes => motes.Count;
        public bool HasAura => auraR.Count > 0;

        // obal zbroje v prostoru trupu
        static readonly Vector3 ArmorMin = new Vector3(-0.3f, -0.12f, -0.19f), ArmorMax = new Vector3(0.3f, 0.66f, 0.19f);

        /// <summary>Bod na povrchu zbroje z té strany, kterou vidí kamera (aby se neschoval v těle).</summary>
        Vector3 ArmorSurfacePoint(Camera cam)
        {
            var p = new Vector3(Random.Range(ArmorMin.x, ArmorMax.x), Random.Range(ArmorMin.y, ArmorMax.y), Random.Range(ArmorMin.z, ArmorMax.z));
            Vector3 dir = cam != null ? transform.InverseTransformDirection(cam.transform.position - transform.position) : Vector3.forward;
            dir.y = 0;
            if (dir.sqrMagnitude < 1e-6f) dir = Vector3.forward;
            dir.Normalize();
            // posun z bodu uvnitř ke stěně obalu ve směru kamery
            float t = float.MaxValue;
            if (Mathf.Abs(dir.x) > 1e-4f) t = Mathf.Min(t, ((dir.x > 0 ? ArmorMax.x : ArmorMin.x) - p.x) / dir.x);
            if (Mathf.Abs(dir.z) > 1e-4f) t = Mathf.Min(t, ((dir.z > 0 ? ArmorMax.z : ArmorMin.z) - p.z) / dir.z);
            return transform.TransformPoint(p + dir * (t + 0.02f));
        }

        /// <summary>Odlesk: dva tenké svítící pruhy do křížku, natočené ke kameře.</summary>
        Transform NewGlint()
        {
            if (glintPool.Count > 0) { var t = glintPool.Pop(); t.gameObject.SetActive(true); return t; }
            var root = new GameObject("glint").transform;
            for (int i = 0; i < 2; i++)
            {
                var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(g.GetComponent<Collider>());
                g.transform.SetParent(root, false);
                g.transform.localScale = i == 0 ? new Vector3(1f, 0.12f, 0.05f) : new Vector3(0.12f, 1f, 0.05f);
                var mr = g.GetComponent<MeshRenderer>();
                mr.sharedMaterial = glintMat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            return root;
        }

        Vector3 RandomPoint()
        {
            if (armor) return ArmorSurfacePoint(Camera.main);
            if (targets.Count == 0) return transform.position;
            var r = targets[Random.Range(0, targets.Count)];
            if (r == null) return transform.position;
            var mf = r.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) return r.bounds.center;
            // bod uvnitř obalu meshe v jeho vlastním prostoru: modely zbraní leží podél os, takže body padají na čepel
            var b = mf.sharedMesh.bounds;
            var p = new Vector3(Random.Range(b.min.x, b.max.x), Random.Range(b.min.y, b.max.y), Random.Range(b.min.z, b.max.z));
            return r.transform.TransformPoint(p);
        }

        void Update()
        {
            if (plus <= 0) return;
            if (rig == null) rig = GetComponentInParent<Rig>();
            // kamufláž nebo daleko od kamery (vojáci s meči +7 po celé mapě): nic nového nerozsvěcovat
            var cam = Camera.main;
            bool hidden = (rig != null && rig.ghost) || (cam != null && (cam.transform.position - transform.position).sqrMagnitude > 35f * 35f);
            UpdateAura(cam, hidden);
            if (hidden) { spawnAcc = 0f; glintAcc = 0f; }
            else
            {
                // hvězdičky na zbroji až od +4, odlesky od +1
                if (!armor || plus >= 4) spawnAcc += Time.deltaTime * RateFor(plus) * (armor ? 0.5f : 1f);
                if (armor) glintAcc += Time.deltaTime * GlintRateFor(plus);
            }
            while (glintAcc >= 1f)
            {
                glintAcc -= 1f;
                var t = NewGlint();
                t.SetParent(transform, true);
                t.position = ArmorSurfacePoint(cam);
                float size = (0.11f + plus * 0.012f) * Random.Range(0.8f, 1.2f);
                glints.Add((t, 0f, Random.Range(0.5f, 0.8f), size));
            }
            for (int i = glints.Count - 1; i >= 0; i--)
            {
                var (t, age, life, size) = glints[i];
                age += Time.deltaTime;
                if (t == null) { glints.RemoveAt(i); continue; }
                if (age >= life) { t.gameObject.SetActive(false); glintPool.Push(t); glints.RemoveAt(i); continue; }
                // rychle se rozzáří a pomalu pohasne, mírně se pootočí
                float x = age / life;
                float k = x < 0.2f ? x / 0.2f : 1f - (x - 0.2f) / 0.8f;
                if (cam != null) t.rotation = Quaternion.LookRotation(t.position - cam.transform.position) * Quaternion.Euler(0, 0, 20f + x * 40f);
                t.localScale = Vector3.one * size * k / Mathf.Max(0.001f, transform.lossyScale.x);
                glints[i] = (t, age, life, size);
            }
            while (spawnAcc >= 1f)
            {
                spawnAcc -= 1f;
                Transform t;
                if (pool.Count > 0) { t = pool.Pop(); t.gameObject.SetActive(true); }
                else
                {
                    var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    Destroy(g.GetComponent<Collider>());
                    g.name = "sparkle";
                    var mr = g.GetComponent<MeshRenderer>();
                    mr.sharedMaterial = mat;
                    mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    t = g.transform;
                }
                t.SetParent(transform, true);
                t.position = RandomPoint();
                t.rotation = Quaternion.Euler(45f, 45f, Random.Range(0f, 90f));
                float size = (0.022f + plus * 0.004f) * Random.Range(0.7f, 1.3f);
                stars.Add((t, 0f, Random.Range(0.35f, 0.6f), size));
            }
            for (int i = stars.Count - 1; i >= 0; i--)
            {
                var (t, age, life, size) = stars[i];
                age += Time.deltaTime;
                if (t == null) { stars.RemoveAt(i); continue; }
                if (age >= life) { t.gameObject.SetActive(false); pool.Push(t); stars.RemoveAt(i); continue; }
                // rozsvítí se a zhasne (sinus), mírně se otáčí
                float k = Mathf.Sin(age / life * Mathf.PI);
                t.localScale = Vector3.one * size * k / Mathf.Max(0.001f, transform.lossyScale.x);
                t.Rotate(0, 0, 220f * Time.deltaTime, Space.Self);
                stars[i] = (t, age, life, size);
            }
        }

        /// <summary>Počet právě svítících hvězdiček (pro autotest).</summary>
        public int Active => stars.Count;

        /// <summary>Počet právě viditelných odlesků na zbroji (pro autotest).</summary>
        public int ActiveGlints => glints.Count;
    }
}
