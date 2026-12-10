using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace M2
{
    /// <summary>
    /// Základní post-processing pro stylizovaný vzhled: jemný bloom (záře kamenů Fuanoh, třpyt, kouzla),
    /// trochu sytější barvy a kontrast, lehká vinětace. Při zásahu hráče krátce zčervenají okraje obrazu.
    /// Vypíná se v Nastavení → Efekty obrazu.
    /// </summary>
    public static class PostFX
    {
        static Volume volume;
        static Vignette vignette;
        static ColorAdjustments color;
        static Bloom bloom;
        static float hurt;
        const float BaseVignette = 0.22f;

        public static void Ensure()
        {
            if (volume != null) return;
            var go = new GameObject("PostFX");
            Object.DontDestroyOnLoad(go);
            volume = go.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 10;
            var p = ScriptableObject.CreateInstance<VolumeProfile>();
            bloom = p.Add<Bloom>(true);
            bloom.intensity.Override(0.8f);
            bloom.threshold.Override(0.75f);
            bloom.scatter.Override(0.7f);
            color = p.Add<ColorAdjustments>(true);
            color.contrast.Override(9f);
            color.saturation.Override(12f);
            color.postExposure.Override(0.05f);
            vignette = p.Add<Vignette>(true);
            vignette.intensity.Override(BaseVignette);
            vignette.smoothness.Override(0.45f);
            vignette.color.Override(Color.black);
            var tone = p.Add<Tonemapping>(true);
            tone.mode.Override(TonemappingMode.Neutral);
            volume.profile = p;
            ApplyBloom();
            Apply();
        }

        /// <summary>Zapne/vypne post-processing na kameře podle nastavení.</summary>
        public static void Apply()
        {
            bool on = SettingsUI.PostFx;
            if (volume != null) volume.enabled = on;
            foreach (var cam in Camera.allCameras)
            {
                var data = cam.GetUniversalAdditionalCameraData();
                if (data != null) data.renderPostProcessing = on || GfxQuality.AA == 1 || GfxQuality.AA == 2;   // FXAA/SMAA běží v post-processingu
            }
        }

        /// <summary>Síla bloomu podle Nastavení → Grafika (vypnuto / jemný / výrazný).</summary>
        public static void ApplyBloom()
        {
            if (bloom == null) return;
            int b = GfxQuality.Bloom;
            bloom.active = b > 0;
            // v0.12.2: práh pod 1, aby zářily pochodně, kameny Fuanoh, třpyt a kouzla (dřív 1,05 = skoro nic)
            bloom.intensity.value = b == 2 ? 1.3f : 0.8f;
            bloom.threshold.value = b == 2 ? 0.65f : 0.75f;
            bloom.scatter.value = b == 2 ? 0.75f : 0.7f;
        }

        /// <summary>Autotest: libovolné hodnoty bloomu (intensity &lt;= 0 = vypnuto).</summary>
        public static void TestBloom(float intensity, float threshold, float scatter)
        {
            if (bloom == null) return;
            bloom.active = intensity > 0f;
            bloom.intensity.value = intensity; bloom.threshold.value = threshold; bloom.scatter.value = scatter;
        }

        /// <summary>Hráč dostal zásah: okraje obrazu krátce zčervenají (síla 0–1).</summary>
        public static void Hurt(float amount) { hurt = Mathf.Max(hurt, Mathf.Clamp01(amount)); }

        public static void Tick(float dt)
        {
            if (vignette == null) return;
            hurt = Mathf.MoveTowards(hurt, 0f, dt * 1.6f);
            vignette.intensity.value = BaseVignette + hurt * 0.25f;
            vignette.color.value = Color.Lerp(Color.black, new Color(0.55f, 0f, 0f), hurt);
        }

        public static bool Active => volume != null && volume.enabled;
    }
}
