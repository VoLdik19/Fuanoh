using UnityEngine;

namespace M2
{
    /// <summary>
    /// v0.26.0 (G1): obloha podle mapy – barvy nebe, slunce (barva, síla, výška) a mraky.
    /// Reeka modrá s mraky, Soden teplá a jasná, Puertono oranžový opar, Kaleth čisté pouštní nebe, nad chrámem temně rudé.
    /// Při přechodu mezi mapami se vše plynule prolne. Shader M2/Sky (Resources/Shaders), bez něj zůstane původní obloha.
    /// </summary>
    public class Sky : MonoBehaviour
    {
        public static Sky I;
        public struct Profile
        {
            public Color top, horizon, ground, sun, cloud, shade;
            public float sunPower, cover, exposure;
            public Vector2 sunAngles;   // výška a azimut
        }

        static Profile P(Color top, Color hor, Color gr, Color sun, float pow, Vector2 ang, Color cl, Color sh, float cover, float exp = 1f) =>
            new Profile { top = top, horizon = hor, ground = gr, sun = sun, sunPower = pow, sunAngles = ang, cloud = cl, shade = sh, cover = cover, exposure = exp };

        public static readonly Profile Reeka = P(new Color(0.3f, 0.5f, 0.86f), new Color(0.72f, 0.8f, 0.9f), new Color(0.45f, 0.45f, 0.42f), new Color(1f, 0.95f, 0.85f), 1.25f, new Vector2(48f, -35f), Color.white, new Color(0.62f, 0.66f, 0.75f), 0.45f);
        public static readonly Profile Soden = P(new Color(0.36f, 0.54f, 0.82f), new Color(0.93f, 0.85f, 0.68f), new Color(0.55f, 0.48f, 0.38f), new Color(1f, 0.87f, 0.66f), 1.32f, new Vector2(40f, -60f), new Color(1f, 0.96f, 0.88f), new Color(0.8f, 0.7f, 0.6f), 0.26f);
        public static readonly Profile Valley = P(new Color(0.4f, 0.36f, 0.5f), new Color(0.88f, 0.6f, 0.42f), new Color(0.4f, 0.32f, 0.26f), new Color(1f, 0.7f, 0.48f), 1.12f, new Vector2(28f, -20f), new Color(0.96f, 0.74f, 0.58f), new Color(0.46f, 0.33f, 0.3f), 0.6f);
        public static readonly Profile Port = P(new Color(0.2f, 0.47f, 0.92f), new Color(0.84f, 0.88f, 0.92f), new Color(0.62f, 0.56f, 0.45f), new Color(1f, 0.97f, 0.9f), 1.4f, new Vector2(62f, -30f), Color.white, new Color(0.76f, 0.8f, 0.88f), 0.16f, 1.05f);
        public static readonly Profile TempleSky = P(new Color(0.07f, 0.02f, 0.04f), new Color(0.32f, 0.08f, 0.06f), new Color(0.08f, 0.04f, 0.04f), new Color(1f, 0.42f, 0.3f), 0.4f, new Vector2(35f, -35f), new Color(0.38f, 0.1f, 0.1f), new Color(0.08f, 0.03f, 0.04f), 0.78f);
        public static readonly Profile Under = P(new Color(0.03f, 0.03f, 0.05f), new Color(0.08f, 0.07f, 0.1f), new Color(0.03f, 0.03f, 0.04f), new Color(0.6f, 0.6f, 0.7f), 0.4f, new Vector2(48f, -35f), Color.black, Color.black, 0f);

        public static readonly Profile Woods = P(new Color(0.26f, 0.42f, 0.5f), new Color(0.6f, 0.7f, 0.64f), new Color(0.2f, 0.26f, 0.2f), new Color(0.82f, 0.94f, 0.8f), 0.82f, new Vector2(44f, -40f), new Color(0.72f, 0.8f, 0.78f), new Color(0.42f, 0.52f, 0.52f), 0.55f);
        public static readonly Profile TreeSky = P(new Color(0.02f, 0.07f, 0.11f), new Color(0.1f, 0.3f, 0.32f), new Color(0.02f, 0.06f, 0.07f), new Color(0.6f, 0.95f, 0.9f), 0.55f, new Vector2(52f, -35f), new Color(0.14f, 0.34f, 0.36f), new Color(0.06f, 0.16f, 0.2f), 0.4f);

        public static Profile For(WorldMap m)
        {
            if (m == null) return Reeka;
            if (m.IsTemple) return TempleSky;
            if (m.IsSoulTree) return TreeSky;
            if (m.IsForest) return Woods;
            if (m.IsDungeon) return Under;
            if (m.IsKaleth) return Port;
            if (m.IsValley) return Valley;
            return m.index == 0 ? Reeka : Soden;
        }

        Material mat;
        Profile cur = Reeka;
        public string TestProfile { get; private set; } = "";

        void Awake()
        {
            I = this;
            var sh = Resources.Load<Shader>("Shaders/M2Sky");
            if (sh == null || !sh.isSupported) { enabled = false; return; }
            mat = new Material(sh);
            RenderSettings.skybox = mat;
            Apply(cur, true);
        }
        void OnDestroy() { if (I == this) I = null; }

        void Update()
        {
            var w = World.I;
            var m = w != null && w.local != null ? WorldMap.At(w.local.transform.position) : null;
            var target = For(m);
            TestProfile = m == null ? "menu" : m.IsTemple ? "temple" : m.IsSoulTree ? "tree" : m.IsForest ? "forest" : m.IsDungeon ? "under" : m.IsKaleth ? "port" : m.IsValley ? "valley" : m.index == 0 ? "reeka" : "soden";
            float k = Mathf.Clamp01(Time.unscaledDeltaTime * 1.5f);
            cur = Lerp(cur, target, k);
            Apply(cur, false);
        }

        static Profile Lerp(Profile a, Profile b, float t) => new Profile
        {
            top = Color.Lerp(a.top, b.top, t), horizon = Color.Lerp(a.horizon, b.horizon, t), ground = Color.Lerp(a.ground, b.ground, t),
            sun = Color.Lerp(a.sun, b.sun, t), cloud = Color.Lerp(a.cloud, b.cloud, t), shade = Color.Lerp(a.shade, b.shade, t),
            sunPower = Mathf.Lerp(a.sunPower, b.sunPower, t), cover = Mathf.Lerp(a.cover, b.cover, t), exposure = Mathf.Lerp(a.exposure, b.exposure, t),
            sunAngles = Vector2.Lerp(a.sunAngles, b.sunAngles, t),
        };

        void Apply(Profile p, bool snap)
        {
            mat.SetColor("_Top", p.top); mat.SetColor("_Horizon", Color.Lerp(p.horizon, RenderSettings.fogColor, 0.5f));   // horizont navazuje na mlhu terénu
            mat.SetColor("_Ground", p.ground);
            mat.SetColor("_SunColor", p.sun); mat.SetColor("_CloudColor", p.cloud); mat.SetColor("_CloudShade", p.shade);
            mat.SetFloat("_Cover", p.cover); mat.SetFloat("_Exposure", p.exposure);
            var sun = RenderSettings.sun;
            var rot = Quaternion.Euler(p.sunAngles.x, p.sunAngles.y, 0f);
            mat.SetVector("_SunDir", -(rot * Vector3.forward));
            if (sun == null) return;
            sun.color = p.sun;
            sun.intensity = p.sunPower;
            sun.transform.rotation = rot;
        }
    }
}
