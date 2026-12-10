using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace M2
{
    /// <summary>
    /// Kvalita grafiky (Nastavení → Kvalita grafiky): 0 = nízká, 1 = střední, 2 = vysoká (výchozí, vzhled jako dřív).
    /// Mění stíny (kaskády, vzdálenost), dohled drobností a monster a detailní texturu země. Ukládá se do PlayerPrefs.
    /// Drobné statické objekty (kamínky, květiny, ploty…) leží ve vrstvě DecorSmall, střední (keře, sudy, malé stromy) v DecorMid –
    /// kamera je od určité vzdálenosti nekreslí; nejmenší z nich nevrhají stín.
    /// </summary>
    public static class GfxQuality
    {
        public const int DecorSmall = 20, DecorMid = 21;
        public static int Level { get => Mathf.Clamp(PlayerPrefs.GetInt("gfx_quality", 2), 0, 2); set { PlayerPrefs.SetInt("gfx_quality", Mathf.Clamp(value, 0, 2)); Apply(); } }
        /// <summary>Vyhlazování hran: 0 vypnuto, 1 FXAA, 2 SMAA (výchozí), 3 MSAA 4×.</summary>
        public static int AA { get => Mathf.Clamp(PlayerPrefs.GetInt("gfx_aa", 2), 0, 3); set { PlayerPrefs.SetInt("gfx_aa", Mathf.Clamp(value, 0, 3)); Apply(); } }
        public static string AAName(int a) => a == 0 ? Loc.T("vypnuto") : a == 1 ? "FXAA" : a == 2 ? "SMAA" : "MSAA 4×";
        /// <summary>Bloom: 0 vypnuto, 1 jemný (výchozí), 2 výrazný.</summary>
        public static int Bloom { get => Mathf.Clamp(PlayerPrefs.GetInt("gfx_bloom", 1), 0, 2); set { PlayerPrefs.SetInt("gfx_bloom", Mathf.Clamp(value, 0, 2)); Apply(); } }
        public static string BloomName(int b) => b == 0 ? Loc.T("vypnuto") : b == 1 ? Loc.T("jemný") : Loc.T("výrazný");
        /// <summary>Ambient occlusion (SSAO z PC_Renderer), výchozí zapnuto.</summary>
        public static bool AO { get => PlayerPrefs.GetInt("gfx_ao", 1) == 1; set { PlayerPrefs.SetInt("gfx_ao", value ? 1 : 0); Apply(); } }

        static void SetAO(UniversalRenderPipelineAsset urp, bool on)
        {
            var f = typeof(UniversalRenderPipelineAsset).GetField("m_RendererDataList", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            if (!(f?.GetValue(urp) is ScriptableRendererData[] list)) return;
            foreach (var d in list)
                if (d != null)
                    foreach (var feat in d.rendererFeatures)
                        if (feat != null && feat.GetType().Name == "ScreenSpaceAmbientOcclusion") feat.SetActive(on);
        }

        public static string Name(int l) => l == 0 ? Loc.T("nízká") : l == 1 ? Loc.T("střední") : Loc.T("vysoká");

        /// <summary>Vzdálenost, za kterou se monstra skryjí (World.UpdateLod).</summary>
        public static float MonsterFar => Level == 0 ? 120f : Level == 1 ? 150f : 180f;

        static readonly List<Material> terrainMats = new List<Material>();
        public static void RegisterTerrain(Material m) { if (m != null) terrainMats.Add(m); ApplyTerrain(m); }

        static void ApplyTerrain(Material m)
        {
            if (m == null || !m.HasProperty("_DetailAlbedoMap")) return;
            if (Level == 0) { m.DisableKeyword("_DETAIL_MULX2"); m.DisableKeyword("_NORMALMAP"); }
            else { m.EnableKeyword("_DETAIL_MULX2"); m.EnableKeyword("_NORMALMAP"); }
        }

        /// <summary>Po stavbě světa: drobné statické díly do vrstev pro dohled, nejmenším vypnout stíny.</summary>
        public static void TagDecor(Transform world)
        {
            int small = 0, mid = 0, noShadow = 0;
            foreach (var t in world.GetComponentsInChildren<Transform>(true))
            {
                if (t.name != "Static" && t.name != "NevrethStatic") continue;
                foreach (var r in t.GetComponentsInChildren<MeshRenderer>(true))
                {
                    var s = r.bounds.size;
                    float big = Mathf.Max(s.x, s.y, s.z);
                    if (big < 0.7f) { r.shadowCastingMode = ShadowCastingMode.Off; noShadow++; }
                    if (big < 1.6f) { r.gameObject.layer = DecorSmall; small++; }
                    else if (big < 4.5f) { r.gameObject.layer = DecorMid; mid++; }
                }
            }
            TagCounts = "decorSmall=" + small + " decorMid=" + mid + " noShadow=" + noShadow;
        }
        public static string TagCounts = "";

        public static void Apply()
        {
            int l = Level;
            if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp)
            {
                urp.shadowCascadeCount = l == 0 ? 1 : l == 1 ? 2 : 4;
                urp.shadowDistance = l == 0 ? 30f : l == 1 ? 42f : 50f;
                urp.renderScale = l == 0 ? 0.85f : 1f;
                urp.msaaSampleCount = AA == 3 ? 4 : 1;
                SetAO(urp, AO);
            }
            foreach (var c in Camera.allCameras)
            {
                var data = c.GetUniversalAdditionalCameraData();
                if (data == null) continue;
                data.antialiasing = AA == 1 ? AntialiasingMode.FastApproximateAntialiasing : AA == 2 ? AntialiasingMode.SubpixelMorphologicalAntiAliasing : AntialiasingMode.None;
                data.antialiasingQuality = AntialiasingQuality.High;
            }
            PostFX.ApplyBloom();
            PostFX.Apply();
            var cam = Camera.main;
            if (cam != null)
            {
                var d = new float[32];
                d[DecorSmall] = l == 0 ? 70f : l == 1 ? 100f : 150f;   // vysoká: drobnosti zmizí až v mlze
                d[DecorMid] = l == 0 ? 130f : l == 1 ? 180f : 0f;      // 0 = až k zadní ořezové rovině
                cam.layerCullDistances = d;
                cam.layerCullSpherical = true;
            }
            terrainMats.RemoveAll(m => m == null);
            foreach (var m in terrainMats) ApplyTerrain(m);
        }
    }
}
