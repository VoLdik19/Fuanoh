using UnityEngine;

namespace M2
{
    /// <summary>
    /// v0.16.0 (G1): voda. Materiál hladiny se shaderem M2/Water (vlnky, odraz oblohy, odlesk slunce, barva podle hloubky,
    /// pěna u břehu) a šplouchání: kdo jde vodou, rozstřikuje kapky a dělá kruhy na hladině (se zvukem).
    /// Když shader chybí (starší grafika), vrátí se původní průhledný materiál.
    /// </summary>
    public static class Water
    {
        static Shader shader;
        public static int Splashes;

        public static Material Material(Color shallow, Color deep, Color sky, float waveScale = 0.45f)
        {
            if (shader == null) shader = Resources.Load<Shader>("Shaders/M2Water");
            if (shader == null || !shader.isSupported)
            {
                var c = Color.Lerp(shallow, deep, 0.6f); c.a = 0.7f;
                return Res.Transparent(c);
            }
            var m = new Material(shader) { name = "Water" };
            m.SetColor("_ShallowColor", shallow);
            m.SetColor("_DeepColor", deep);
            m.SetColor("_SkyColor", sky);
            m.SetFloat("_WaveScale", waveScale);
            return m;
        }

        /// <summary>Hloubka vody v místě (0 = sucho). Podzemní mapy vodu nemají.</summary>
        public static float DepthAt(Vector3 p)
        {
            var map = WorldMap.At(p);
            if (map == null || map.waterLevel < -40f) return 0f;
            return Mathf.Max(0f, map.waterLevel - map.Height(p.x, p.z));
        }

        public static float LevelAt(Vector3 p) { var m = WorldMap.At(p); return m != null ? m.waterLevel : -99f; }

        /// <summary>
        /// Šplouchání pod nohama: volá se každý snímek pro postavu. speed = rychlost pohybu (m/s).
        /// Při chůzi vodou cákne zhruba na každý krok, ve stoje jen občas zvlní hladinu.
        /// </summary>
        public static void Step(Transform who, float speed, ref float timer, bool sound)
        {
            timer -= Time.deltaTime;
            if (timer > 0f) return;
            Vector3 p = who.position;
            float d = DepthAt(p);
            if (d < 0.05f) { timer = 0.25f; return; }
            float lvl = LevelAt(p);
            Vector3 at = new Vector3(p.x, lvl, p.z);
            if (speed > 0.6f)
            {
                timer = Mathf.Clamp(1.6f / speed, 0.22f, 0.45f);
                Color drop = new Color(0.75f, 0.88f, 0.95f);
                FX.Splash(at, drop, Mathf.Clamp01(d / 0.8f));
                if (sound) Sfx.Play(SfxId.Splash, 0.35f + 0.25f * Mathf.Clamp01(d), p);
                Splashes++;
            }
            else
            {
                timer = 1.4f;
                FX.Ripple(at, 0.9f);
            }
        }
    }
}
