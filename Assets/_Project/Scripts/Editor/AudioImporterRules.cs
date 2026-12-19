using UnityEditor;
using UnityEngine;

namespace M2.EditorTools
{
    /// <summary>
    /// v0.15.0 (O10): hudba a zvuky se do buildu ukládají komprimované (WAV v projektu zůstávají kvůli generátorům).
    /// Hudba (Resources/BGM): Vorbis 30 % (v0.27.0, dřív 45 %), streamování z disku – v paměti není celá skladba.
    /// Smyčky prostředí (Resources/Ambience): Vorbis 40 %, komprimované v paměti.
    /// Krátké efekty (Resources/SFX): ADPCM, rozbalené při načtení (bez zpoždění při přehrání).
    /// </summary>
    public class AudioImporterRules : AssetPostprocessor
    {
        public override uint GetVersion() => 5;   // v0.27.0 (O3): hudba Vorbis 30 %, smyčky prostředí mono = menší build
        void OnPreprocessAudio()
        {
            string p = assetPath.Replace('\\', '/');
            var ai = (AudioImporter)assetImporter;
            var s = ai.defaultSampleSettings;
            if (p.Contains("/Resources/BGM/"))
            {
                s.compressionFormat = AudioCompressionFormat.Vorbis; s.quality = 0.3f; s.loadType = AudioClipLoadType.Streaming;
                s.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
                ai.loadInBackground = true;
            }
            else if (p.Contains("/Resources/Ambience/"))
            {
                s.compressionFormat = AudioCompressionFormat.Vorbis; s.quality = 0.3f; s.loadType = AudioClipLoadType.CompressedInMemory;
                s.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
                ai.forceToMono = true;   // v0.27.0 (O3): smyčky prostředí stačí mono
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
        public override uint GetVersion() => 5;

        void OnPreprocessModel()
        {
            string p = assetPath.Replace('\\', '/');
            var mi = (UnityEditor.ModelImporter)assetImporter;
            if (p.Contains("/Resources/Models/Props/")) mi.isReadable = true;
            // v0.27.0 (O3): komprese sítí (kvantizace vrcholů) – modely jsou stylizované, rozdíl není vidět, build je menší
            if (p.Contains("/Resources/Models/"))
                mi.meshCompression = p.Contains("/Models/Props/") || p.Contains("/Models/Stones/") ? UnityEditor.ModelImporterMeshCompression.Low   // velké stavby: jemnější
                                                                                                    : UnityEditor.ModelImporterMeshCompression.Medium;
            // v0.27.0 (O3): modely nemají normálové mapy (ta je jen na terénu z kódu) – tangenty jsou zbytečná data
            if (p.Contains("/Resources/Models/")) mi.importTangents = UnityEditor.ModelImporterTangents.None;
            // v0.16.0 (G2): monstra, zvířata, NPC, postavy, kameny Fuanoh, zbraně a výbava dostanou zjednodušené úrovně (Mesh LOD)
            foreach (var f in new[] { "/Models/Animals/", "/Models/Humans/", "/Models/Stones/", "/Models/Weapons/", "/Models/Gear/" })
                if (p.Contains("/Resources" + f)) { mi.generateMeshLods = true; break; }
        }
    }
}
