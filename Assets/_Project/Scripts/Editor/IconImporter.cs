using UnityEditor;
using UnityEngine;

namespace M2.EditorTools
{
    /// <summary>Ikony předmětů z Blenderu (Resources/Icons): bez komprese a mipmap, aby byly v inventáři ostré a s průhledností.</summary>
    public class IconImporter : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            if (!assetPath.Replace('\\', '/').Contains("/Resources/Icons/")) return;
            var ti = (TextureImporter)assetImporter;
            ti.textureType = TextureImporterType.Default;
            ti.mipmapEnabled = false;
            ti.alphaIsTransparency = true;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.filterMode = FilterMode.Bilinear;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.npotScale = TextureImporterNPOTScale.None;
        }
    }
}
