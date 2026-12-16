using System.IO;
using UnityEngine;

namespace M2
{
    /// <summary>
    /// Cache procedurálních textur (terén, minimapa) na disku: persistentDataPath/cache/&lt;jméno&gt;_&lt;verze&gt;.tex.
    /// Klíč obsahuje verzi hry a verzi generátoru – po změně generátoru zvednout Gen, staré soubory se ignorují a smažou.
    /// Soubor: hlavička (šířka, formát, mipmapy, délka dat) + surová data včetně mipmap.
    /// </summary>
    public static class TexCache
    {
        public const int Gen = 2;   // zvýšit při změně vzhledu terénu (GroundColor, BuildTexture, výšky)
        public static bool Enabled = true;
        public static int Hits, Misses;

        static string Dir => Path.Combine(Application.persistentDataPath, "cache");
        static string FilePath(string name) => Path.Combine(Dir, name + "_" + GameVersion.Number + "_g" + Gen + ".tex");

        public static Texture2D Load(string name, int size, TextureFormat fmt, bool mips)
        {
            if (!Enabled) return null;
            string p = FilePath(name);
            try
            {
                if (!File.Exists(p)) { Misses++; return null; }
                using (var br = new BinaryReader(File.OpenRead(p)))
                {
                    int w = br.ReadInt32(), f = br.ReadInt32(); bool m = br.ReadBoolean(); int len = br.ReadInt32();
                    if (w != size || f != (int)fmt || m != mips || len <= 0) throw new IOException("jiná textura");
                    var data = br.ReadBytes(len);
                    if (data.Length != len) throw new IOException("zkrácený soubor");
                    var tex = new Texture2D(size, size, fmt, mips);
                    tex.LoadRawTextureData(data);
                    tex.Apply(false, false);
                    Hits++;
                    return tex;
                }
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("[M2] Cache " + name + " neplatná, generuji znovu: " + e.Message);
                try { File.Delete(p); } catch { }
                Misses++;
                return null;
            }
        }

        public static void Save(string name, Texture2D tex)
        {
            if (!Enabled) return;
            try
            {
                Directory.CreateDirectory(Dir);
                // staré verze stejné textury pryč
                foreach (var old in Directory.GetFiles(Dir, name + "_*.tex")) if (old != FilePath(name)) File.Delete(old);
                var data = tex.GetRawTextureData();
                string tmp = FilePath(name) + ".tmp";
                using (var bw = new BinaryWriter(File.Create(tmp)))
                {
                    bw.Write(tex.width); bw.Write((int)tex.format); bw.Write(tex.mipmapCount > 1); bw.Write(data.Length); bw.Write(data);
                }
                if (File.Exists(FilePath(name))) File.Delete(FilePath(name));
                File.Move(tmp, FilePath(name));
            }
            catch (System.Exception e) { Debug.LogWarning("[M2] Cache " + name + " se nepodařilo uložit: " + e.Message); }
        }
    }
}
