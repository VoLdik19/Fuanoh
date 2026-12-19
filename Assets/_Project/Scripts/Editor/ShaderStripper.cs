using System.Collections.Generic;
using UnityEditor.Build;
using UnityEditor.Rendering;
using UnityEngine;
using UnityEngine.Rendering;

namespace M2.EditorTools
{
    /// <summary>
    /// v0.27.0 (O3): menší build – z variant shaderů se vyhodí ty, které hra nikdy nezapne. Svět se staví za běhu, takže
    /// nemá zapečené světelné mapy ani sondy (APV), nepoužívá dekály, cookies světel, vrstvy světel ani GPU Resident Drawer
    /// (DOTS instancing) a ladicí zobrazení URP. Na konci buildu se do logu vypíše, kolik variant zůstalo.
    /// </summary>
    public class ShaderStripper : IPreprocessShaders
    {
        public int callbackOrder => 10;
        public static bool Enabled = true;

        static readonly string[] Unused =
        {
            "LIGHTMAP_ON", "DIRLIGHTMAP_COMBINED", "DYNAMICLIGHTMAP_ON", "LIGHTMAP_SHADOW_MIXING", "SHADOWS_SHADOWMASK", "LIGHTMAP_BICUBIC_SAMPLING",
            "USE_LEGACY_LIGHTMAPS", "PROBE_VOLUMES_L1", "PROBE_VOLUMES_L2", "_LIGHT_COOKIES", "_LIGHT_LAYERS", "_DBUFFER_MRT1", "_DBUFFER_MRT2",
            "_DBUFFER_MRT3", "DEBUG_DISPLAY", "DOTS_INSTANCING_ON", "_WRITE_RENDERING_LAYERS",
        };
        static ShaderKeyword[] keys;
        public static int Before, After;

        public void OnProcessShader(Shader shader, ShaderSnippetData snippet, IList<ShaderCompilerData> data)
        {
            if (!Enabled) return;
            keys ??= System.Array.ConvertAll(Unused, k => new ShaderKeyword(k));
            Before += data.Count;
            for (int i = data.Count - 1; i >= 0; i--)
            {
                var ks = data[i].shaderKeywordSet;
                foreach (var k in keys)
                    if (ks.IsEnabled(k)) { data.RemoveAt(i); break; }
            }
            After += data.Count;
        }
    }

    public class ShaderStripReport : IPostprocessBuildWithReport
    {
        public int callbackOrder => 0;
        public void OnPostprocessBuild(UnityEditor.Build.Reporting.BuildReport report)
        {
            Debug.Log("[M2] Shader variants: " + ShaderStripper.Before + " -> " + ShaderStripper.After);
            ShaderStripper.Before = ShaderStripper.After = 0;
        }
    }
}
