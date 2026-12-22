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
        /// <summary>Propagační snímky: nejvyšší kvalita jen v paměti, uložené nastavení hráče se nečte ani nemění.</summary>
        public static bool ForceMax;
        public static int Level { get => ForceMax ? 2 : Mathf.Clamp(PlayerPrefs.GetInt("gfx_quality", 2), 0, 2); set { PlayerPrefs.SetInt("gfx_quality", Mathf.Clamp(value, 0, 2)); Apply(); } }
        /// <summary>Vyhlazování hran: 0 vypnuto, 1 FXAA, 2 SMAA (výchozí), 3 MSAA 4×.</summary>
        public static int AA { get => ForceMax ? 2 : Mathf.Clamp(PlayerPrefs.GetInt("gfx_aa", 2), 0, 3); set { PlayerPrefs.SetInt("gfx_aa", Mathf.Clamp(value, 0, 3)); Apply(); } }
        public static string AAName(int a) => a == 0 ? Loc.T("vypnuto") : a == 1 ? "FXAA" : a == 2 ? "SMAA" : "MSAA 4×";
        /// <summary>Bloom: 0 vypnuto, 1 jemný (výchozí), 2 výrazný.</summary>
        public static int Bloom { get => ForceMax ? 1 : Mathf.Clamp(PlayerPrefs.GetInt("gfx_bloom", 1), 0, 2); set { PlayerPrefs.SetInt("gfx_bloom", Mathf.Clamp(value, 0, 2)); Apply(); } }
        public static string BloomName(int b) => b == 0 ? Loc.T("vypnuto") : b == 1 ? Loc.T("jemný") : Loc.T("výrazný");
        /// <summary>Ambient occlusion (SSAO z PC_Renderer), výchozí zapnuto.</summary>
        public static bool AO { get => ForceMax || PlayerPrefs.GetInt("gfx_ao", 1) == 1; set { PlayerPrefs.SetInt("gfx_ao", value ? 1 : 0); Apply(); } }

        static void SetAO(UniversalRenderPipelineAsset urp, bool on)
        {
            var f = typeof(UniversalRenderPipelineAsset).GetField("m_RendererDataList", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            if (!(f?.GetValue(urp) is ScriptableRendererData[] list)) return;
            foreach (var d in list)
                if (d != null)
                    foreach (var feat in d.rendererFeatures)
                        if (feat != null && feat.GetType().Name == "ScreenSpaceAmbientOcclusion") feat.SetActive(on);
        }

        // ---------- v0.15.0 (O11): automatická volba kvality při prvním spuštění ----------
        public static string AutoReason = "";
        /// <summary>Integrovaná grafika podle jména (Intel UHD/Iris, AMD Radeon Graphics/Vega v APU, Apple ne – ta je rychlá).</summary>
        public static bool IsIntegrated(string gpu)
        {
            gpu = (gpu ?? "").ToLowerInvariant();
            return gpu.Contains("intel") || gpu.Contains("uhd") || gpu.Contains("iris") || gpu.Contains("vega") || gpu.Contains("radeon(tm) graphics") || gpu.Contains("radeon graphics") || gpu.Contains("llvmpipe") || gpu.Contains("microsoft basic");
        }

        /// <summary>Odhad z hardwaru: 0 nízká, 1 střední, 2 vysoká.</summary>
        public static int Guess(string gpu, int vramMB, int cpus, int ramMB)
        {
            if (gpu != null && (gpu.ToLowerInvariant().Contains("llvmpipe") || gpu.ToLowerInvariant().Contains("microsoft basic"))) return 0;
            if (IsIntegrated(gpu)) return vramMB >= 2048 && cpus >= 8 ? 1 : 0;
            if (vramMB < 2000 || ramMB < 6000 || cpus < 4) return 1;
            return 2;
        }

        /// <summary>Při startu: pokud hráč kvalitu ještě nikdy nevybíral, zvolit ji podle hardwaru.</summary>
        public static void AutoDetectOnce()
        {
            if (PlayerPrefs.HasKey("gfx_quality")) return;
            int l = Guess(SystemInfo.graphicsDeviceName, SystemInfo.graphicsMemorySize, SystemInfo.processorCount, SystemInfo.systemMemorySize);
            PlayerPrefs.SetInt("gfx_quality", l);
            PlayerPrefs.SetInt("gfx_auto", 1);   // po prvních sekundách hry se ještě ověří podle skutečných snímků
            if (l == 0) PlayerPrefs.SetInt("gfx_ao", 0);
            AutoReason = SystemInfo.graphicsDeviceName + ", " + SystemInfo.graphicsMemorySize + " MB → " + Name(l);
        }

        static float autoT, autoSum; static int autoN;
        /// <summary>Ve hře (první spuštění): 8 s měří snímky; průměr nad 25 ms (pod 40 FPS) sníží kvalitu o stupeň a vypne AO. Jednorázově.</summary>
        public static string AutoTune(float dt)
        {
            if (ForceMax || PlayerPrefs.GetInt("gfx_auto", 0) != 1) return null;
            autoT += dt;
            if (autoT < 3f) return null;          // načítání a první snímky nepočítat
            autoSum += dt; autoN++;
            if (autoT < 11f) return null;
            PlayerPrefs.SetInt("gfx_auto", 0);
            float avg = autoSum / Mathf.Max(1, autoN) * 1000f;
            if (avg > 25f && Level > 0)
            {
                PlayerPrefs.SetInt("gfx_ao", 0);
                Level = Level - 1;
                return Loc.T("Hra běžela pomalu (") + avg.ToString("0") + Loc.T(" ms na snímek), kvalita grafiky snížena na: ") + Name(Level) + Loc.T(". Změníš ji v Nastavení → Grafika.");
            }
            return null;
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
            foreach (var t in world.GetComponentsInChildren<Transform>(true))
            {
                if (t.name != "Static" && t.name != "NevrethStatic") continue;
                foreach (var r in t.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (!r.enabled || r.transform.parent != null && r.transform.parent.name == "Merged") continue;   // sloučené kusy už mají vrstvu (MeshMerge)
                    var s = r.bounds.size;
                    float big = Mathf.Max(s.x, s.y, s.z);
                    if (big < 0.7f) { r.shadowCastingMode = ShadowCastingMode.Off; noShadow++; }
                    if (big < 1.6f) { r.gameObject.layer = DecorSmall; small++; if (r.shadowCastingMode != ShadowCastingMode.Off) smallShadow.Add(r); }
                    else if (big < 4.5f) { r.gameObject.layer = DecorMid; mid++; if (r.shadowCastingMode != ShadowCastingMode.Off) midShadow.Add(r); }
                }
            }
            TagCounts = "decorSmall=" + small + " decorMid=" + mid + " noShadow=" + noShadow;
        }
        static int small, mid, noShadow;   // v0.17.0: součet přes postupně stavěné mapy
        public static string TagCounts = "";

        // v0.15.0 (O7): stíny drobností podle kvality – nízká: drobné ani střední dekorace (sudy, seno, kameny, keře) stín nevrhají,
        // střední: jen drobné ne, vysoká: jako dřív
        static readonly List<Renderer> smallShadow = new List<Renderer>(), midShadow = new List<Renderer>();
        /// <summary>Sloučené kusy drobností (MeshMerge): vrstva pro dohled a stín podle kvality.</summary>
        public static void RegisterMergedDecor(Renderer r, int size)
        {
            if (size == 0) { r.gameObject.layer = DecorSmall; if (r.shadowCastingMode != ShadowCastingMode.Off) smallShadow.Add(r); }
            else if (size == 1) { r.gameObject.layer = DecorMid; if (r.shadowCastingMode != ShadowCastingMode.Off) midShadow.Add(r); }
        }

        static void ApplyDecorShadows(int l)
        {
            foreach (var r in smallShadow) if (r != null) r.shadowCastingMode = l >= 2 ? ShadowCastingMode.On : ShadowCastingMode.Off;
            foreach (var r in midShadow) if (r != null) r.shadowCastingMode = l >= 1 ? ShadowCastingMode.On : ShadowCastingMode.Off;
        }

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
            ApplyDecorShadows(l);
            terrainMats.RemoveAll(m => m == null);
            foreach (var m in terrainMats) ApplyTerrain(m);
        }
    }
}
