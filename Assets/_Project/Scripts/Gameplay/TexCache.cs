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

        static string dir;
        static string Dir => dir ?? (dir = Path.Combine(Application.persistentDataPath, "cache"));
        /// <summary>Zjistí složku na hlavním vlákně (Unity ji jinde nevydá).</summary>
        public static void Init() { _ = Dir; }
        static string FilePath(string name) => Path.Combine(Dir, name + "_" + GameVersion.Number + "_g" + Gen + ".tex");

        public static Texture2D Load(string name, int size, TextureFormat fmt, bool mips) => Create(Read(name, size, fmt, mips), size, fmt, mips);

        /// <summary>v0.29.1: textura z načtených dat (hlavní vlákno); null = v cache není.</summary>
        public static Texture2D Create(byte[] data, int size, TextureFormat fmt, bool mips)
        {
            if (data == null) return null;
            var tex = new Texture2D(size, size, fmt, mips);
            try { tex.LoadRawTextureData(data); tex.Apply(false, false); }
            catch (System.Exception e) { Debug.LogWarning("[M2] Cache textury neplatná, generuji znovu: " + e.Message); Object.Destroy(tex); Hits--; Misses++; return null; }
            return tex;
        }

        /// <summary>Načte data textury ze souboru (smí běžet na pracovním vlákně).</summary>
        public static byte[] Read(string name, int size, TextureFormat fmt, bool mips)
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
                    Hits++;
                    return data;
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
            Init();
            byte[] data = tex.GetRawTextureData();
            int w = tex.width, f = (int)tex.format; bool m = tex.mipmapCount > 1;
            System.Threading.Tasks.Task.Run(() => Write(name, data, w, f, m));   // v0.29.1: zápis na disk mimo hlavní vlákno
        }

        static void Write(string name, byte[] data, int w, int f, bool m)
        {
            try
            {
                Directory.CreateDirectory(Dir);
                // staré verze stejné textury pryč
                foreach (var old in Directory.GetFiles(Dir, name + "_*.tex")) if (old != FilePath(name)) File.Delete(old);
                string tmp = FilePath(name) + ".tmp";
                using (var bw = new BinaryWriter(File.Create(tmp)))
                {
                    bw.Write(w); bw.Write(f); bw.Write(m); bw.Write(data.Length); bw.Write(data);
                }
                if (File.Exists(FilePath(name))) File.Delete(FilePath(name));
                File.Move(tmp, FilePath(name));
            }
            catch (System.Exception e) { Debug.LogWarning("[M2] Cache " + name + " se nepodařilo uložit: " + e.Message); }
        }
    }
}
