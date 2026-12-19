using UnityEditor;
using UnityEngine;

namespace M2.EditorTools
{
    /// <summary>Ikony předmětů z Blenderu (Resources/Icons): bez mipmap, ostré a s průhledností. v0.27.0 (O3): komprese BC7
    /// (vysoká kvalita, 4× menší než nekomprimované RGBA) – na pohled stejné.</summary>
    public class IconImporter : AssetPostprocessor
    {
        public override uint GetVersion() => 2;

        void OnPreprocessTexture()
        {
            if (!assetPath.Replace('\\', '/').Contains("/Resources/Icons/")) return;
            var ti = (TextureImporter)assetImporter;
            ti.textureType = TextureImporterType.Default;
            ti.mipmapEnabled = false;
            ti.alphaIsTransparency = true;
            ti.textureCompression = TextureImporterCompression.CompressedHQ;
            ti.filterMode = FilterMode.Bilinear;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.npotScale = TextureImporterNPOTScale.None;
        }
    }
}
