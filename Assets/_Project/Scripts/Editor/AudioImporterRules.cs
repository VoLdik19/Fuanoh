using UnityEditor;
using UnityEngine;

namespace M2.EditorTools
{
    /// <summary>
    /// v0.15.0 (O10): hudba a zvuky se do buildu ukládají komprimované (WAV v projektu zůstávají kvůli generátorům).
    /// Hudba (Resources/BGM): Vorbis 45 %, streamování z disku – v paměti není celá skladba.
    /// Smyčky prostředí (Resources/Ambience): Vorbis 40 %, komprimované v paměti.
    /// Krátké efekty (Resources/SFX): ADPCM, rozbalené při načtení (bez zpoždění při přehrání).
    /// </summary>
    public class AudioImporterRules : AssetPostprocessor
    {
        void OnPreprocessAudio()
        {
            string p = assetPath.Replace('\\', '/');
            var ai = (AudioImporter)assetImporter;
            var s = ai.defaultSampleSettings;
            if (p.Contains("/Resources/BGM/"))
            {
                s.compressionFormat = AudioCompressionFormat.Vorbis; s.quality = 0.45f; s.loadType = AudioClipLoadType.Streaming;
                ai.loadInBackground = true;
            }
            else if (p.Contains("/Resources/Ambience/"))
            {
                s.compressionFormat = AudioCompressionFormat.Vorbis; s.quality = 0.4f; s.loadType = AudioClipLoadType.CompressedInMemory;
                ai.loadInBackground = true;
            }
            else if (p.Contains("/Resources/SFX/"))
            {
                s.compressionFormat = AudioCompressionFormat.ADPCM; s.loadType = AudioClipLoadType.DecompressOnLoad;
            }
            else return;
            s.preloadAudioData = s.loadType != AudioClipLoadType.Streaming;
            ai.defaultSampleSettings = s;
        }
    }
}

namespace M2.EditorTools
{
    /// <summary>v0.15.0 (O1): modely prostředí musí být čitelné z kódu, aby je šlo za běhu sloučit (MeshMerge).</summary>
    public class PropModelRules : UnityEditor.AssetPostprocessor
    {
        // v0.16.0: vyšší verze = Unity modely jednou znovu naimportuje (jinak by staré importy zůstaly bez Mesh LOD)
        public override uint GetVersion() => 2;

        void OnPreprocessModel()
        {
            string p = assetPath.Replace('\\', '/');
            var mi = (UnityEditor.ModelImporter)assetImporter;
            if (p.Contains("/Resources/Models/Props/")) mi.isReadable = true;
            // v0.16.0 (G2): monstra, zvířata, NPC, postavy, kameny Fuanoh, zbraně a výbava dostanou zjednodušené úrovně (Mesh LOD)
            foreach (var f in new[] { "/Models/Animals/", "/Models/Humans/", "/Models/Stones/", "/Models/Weapons/", "/Models/Gear/" })
                if (p.Contains("/Resources" + f)) { mi.generateMeshLods = true; break; }
        }
    }
}
