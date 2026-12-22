using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using UnityEngine;

namespace M2
{
    /// <summary>
    /// v0.28.0: ukládání postav (4 sloty) a společného skladu.
    /// Soubor .sav = zabalený a zašifrovaný JSON s podpisem (HMAC). Ručně upravený soubor podpis nesedí a hra ho odmítne;
    /// vezme pak poslední platnou zálohu. Podpis je vázaný na jméno souboru, takže nejde zkopírovat jeden slot do druhého.
    /// Klíč je součástí hry – zastaví to přepisování souborů v editoru, ne někoho, kdo rozebere samotnou hru.
    ///
    /// JSON se skládá na hlavním vlákně, zbytek (balení, šifra, disk) dělá jedno vlákno na pozadí. Flush počká na dokončení.
    /// Staré čitelné savy (.json) se převedou jednou při prvním spuštění; potom se .json ignorují.
    /// Testy (argumenty -featuretest, -mptest…) mají vlastní složku i vlastní podpis a na savy hráče nesahají.
    /// </summary>
    public static class SaveSystem
    {
        public const int Slots = 4;
        public const int Backups = 3;
        const double BackupEveryMinutes = 10;
        const string Marker = "prevod";
        const string PrefMarker = "saves_converted";

        // ---------- složka ----------
        static string dir;
        static bool test;

        static bool IsTestRun()
        {
            foreach (var a in Environment.GetCommandLineArgs())
                if (a.StartsWith("-") && a.EndsWith("test", StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        public static string Dir
        {
            get
            {
                if (dir != null) return dir;
                test = IsTestRun();
                // každý testovací proces má vlastní složku (hostitel a klient testu běží najednou)
                string d = test ? Path.Combine(Application.temporaryCachePath, "saves_test_" + System.Diagnostics.Process.GetCurrentProcess().Id)
                                : Path.Combine(Application.persistentDataPath, "saves");
                Directory.CreateDirectory(d);
                dir = d;
                Application.quitting += Flush;
                Convert();
                return dir;
            }
        }

        static string SlotName(int slot) => "slot" + slot;
        static string PathOf(string name) => Path.Combine(Dir, name + ".sav");
        static string BackupOf(string name, int i) => Path.Combine(Dir, name + ".zaloha" + i);
        static string DeletedOf(string name) => Path.Combine(Dir, name + ".smazana");

        // ---------- formát souboru ----------
        static readonly byte[] Magic = { (byte)'F', (byte)'U', (byte)'A', 1 };
        static byte[] keyEnc, keyMac;

        static void Keys()
        {
            if (keyEnc != null) return;
            using (var h = SHA512.Create())
            {
                var b = h.ComputeHash(Encoding.UTF8.GetBytes("Fuanoh/ulozene-postavy/1/" + (test ? "test" : "hra")));
                var e = new byte[32]; var m = new byte[32];
                Buffer.BlockCopy(b, 0, e, 0, 32); Buffer.BlockCopy(b, 32, m, 0, 32);
                keyMac = m; keyEnc = e;
            }
        }

        static byte[] Mac(string name, byte[] data, int count)
        {
            using (var h = new HMACSHA256(keyMac))
            {
                var n = Encoding.UTF8.GetBytes(name + "\n");
                h.TransformBlock(n, 0, n.Length, null, 0);
                h.TransformFinalBlock(data, 0, count);
                return h.Hash;
            }
        }

        /// <summary>hlavička (4) + IV (16) + šifra + podpis (32)</summary>
        static byte[] Pack(string name, string json)
        {
            byte[] zip;
            using (var ms = new MemoryStream())
            {
                using (var gz = new GZipStream(ms, System.IO.Compression.CompressionLevel.Fastest, true)) { var raw = Encoding.UTF8.GetBytes(json); gz.Write(raw, 0, raw.Length); }
                zip = ms.ToArray();
            }
            using (var aes = new AesManaged { KeySize = 256, Mode = CipherMode.CBC, Padding = PaddingMode.PKCS7, Key = keyEnc })
            {
                aes.GenerateIV();
                byte[] enc;
                using (var t = aes.CreateEncryptor()) enc = t.TransformFinalBlock(zip, 0, zip.Length);
                var o = new byte[Magic.Length + 16 + enc.Length + 32];
                Buffer.BlockCopy(Magic, 0, o, 0, Magic.Length);
                Buffer.BlockCopy(aes.IV, 0, o, Magic.Length, 16);
                Buffer.BlockCopy(enc, 0, o, Magic.Length + 16, enc.Length);
                Buffer.BlockCopy(Mac(name, o, o.Length - 32), 0, o, o.Length - 32, 32);
                return o;
            }
        }

        /// <summary>null = soubor není náš, je poškozený nebo ho někdo upravil.</summary>
        static string Unpack(string name, byte[] f)
        {
            int head = Magic.Length + 16;
            if (f == null || f.Length < head + 16 + 32) return null;
            for (int i = 0; i < Magic.Length; i++) if (f[i] != Magic[i]) return null;
            var mac = Mac(name, f, f.Length - 32);
            int diff = 0;
            for (int i = 0; i < 32; i++) diff |= mac[i] ^ f[f.Length - 32 + i];
            if (diff != 0) return null;
            var iv = new byte[16];
            Buffer.BlockCopy(f, Magic.Length, iv, 0, 16);
            using (var aes = new AesManaged { KeySize = 256, Mode = CipherMode.CBC, Padding = PaddingMode.PKCS7, Key = keyEnc, IV = iv })
            using (var t = aes.CreateDecryptor())
            {
                var zip = t.TransformFinalBlock(f, head, f.Length - head - 32);
                using (var gz = new GZipStream(new MemoryStream(zip), CompressionMode.Decompress))
                using (var r = new StreamReader(gz, Encoding.UTF8)) return r.ReadToEnd();
            }
        }

        static string ReadFile(string name, string path)
        {
            try
            {
                if (!File.Exists(path)) return null;
                Keys();
                return Unpack(name, File.ReadAllBytes(path));
            }
            catch (Exception e) { Debug.LogWarning("Nelze načíst " + Path.GetFileName(path) + ": " + e.Message); return null; }
        }

        static void WriteFile(string path, byte[] data)
        {
            string tmp = path + ".tmp";
            using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None)) { fs.Write(data, 0, data.Length); fs.Flush(true); }
            if (!File.Exists(path)) { File.Move(tmp, path); return; }
            try { File.Replace(tmp, path, null); }   // výměna v jednom kroku: pád uprostřed nikdy nenechá slot prázdný
            catch (Exception e) when (e is IOException || e is PlatformNotSupportedException || e is UnauthorizedAccessException) { File.Delete(path); File.Move(tmp, path); }
        }

        // ---------- zápis na pozadí ----------
        static readonly object gate = new object();
        static readonly Dictionary<string, string> queue = new Dictionary<string, string>();   // jméno → nejnovější JSON (starší čekající se přepíše)
        static readonly HashSet<string> backedUp = new HashSet<string>();                      // záloha udělaná v tomto spuštění
        static bool working;
        static volatile string lastError;
        /// <summary>Kolik zápisů skutečně proběhlo (pro test).</summary>
        public static int Writes { get; private set; }

        static void Enqueue(string name, string json)
        {
            string d = Dir;   // složku zjistit na hlavním vlákně
            Keys();
            lock (gate)
            {
                queue[name] = json;
                if (working) return;
                working = true;
            }
            ThreadPool.QueueUserWorkItem(_ => Work());
        }

        static void Work()
        {
            while (true)
            {
                string name = null, json = null;
                lock (gate)
                {
                    foreach (var kv in queue) { name = kv.Key; json = kv.Value; break; }
                    if (name == null) { working = false; Monitor.PulseAll(gate); return; }
                    queue.Remove(name);
                }
                for (int attempt = 0; attempt < 3; attempt++)
                {
                    try
                    {
                        var data = Pack(name, json);
                        Rotate(name);
                        WriteFile(Path.Combine(dir, name + ".sav"), data);
                        Writes++;
                        lastError = null;
                        break;
                    }
                    catch (Exception e)
                    {
                        lastError = e.Message;   // plný disk, soubor drží antivir… zkusit ještě dvakrát
                        Thread.Sleep(100);
                    }
                }
                if (lastError != null) Debug.LogWarning("Uložení " + name + " selhalo: " + lastError);
            }
        }

        /// <summary>Počká, až se všechno zapíše (před načtením, smazáním a při ukončení hry).</summary>
        public static void Flush()
        {
            lock (gate)
            {
                var until = DateTime.UtcNow.AddSeconds(10);
                while (working)
                {
                    var left = until - DateTime.UtcNow;
                    if (left <= TimeSpan.Zero || !Monitor.Wait(gate, left)) { if (working) Debug.LogWarning("Ukládání se nestihlo dokončit."); return; }
                }
            }
        }

        /// <summary>Text poslední chyby zápisu; po přečtení se smaže. GameUI ho ukáže hráči.</summary>
        public static string TakeError() { var e = lastError; if (e != null) lastError = null; return e; }

        /// <summary>Při prvním uložení po spuštění a pak nejvýš jednou za 10 minut odloží dosavadní platný soubor mezi 3 zálohy.</summary>
        static void Rotate(string name)
        {
            string p = Path.Combine(dir, name + ".sav");
            if (!File.Exists(p)) return;
            string first = Path.Combine(dir, name + ".zaloha1");
            if (backedUp.Contains(name) && File.Exists(first) && (DateTime.UtcNow - File.GetLastWriteTimeUtc(first)).TotalMinutes < BackupEveryMinutes) return;
            if (Unpack(name, File.ReadAllBytes(p)) == null) return;   // poškozený soubor mezi zálohy nepatří
            for (int i = Backups; i > 1; i--)
            {
                string from = Path.Combine(dir, name + ".zaloha" + (i - 1)), to = Path.Combine(dir, name + ".zaloha" + i);
                if (!File.Exists(from)) continue;
                if (File.Exists(to)) File.Delete(to);
                File.Move(from, to);
            }
            File.Copy(p, first, true);
            File.SetLastWriteTimeUtc(first, DateTime.UtcNow);
            backedUp.Add(name);
        }

        /// <summary>Platný obsah: hlavní soubor, jinak nejnovější platná záloha (recovered = true).</summary>
        static string ReadBest(string name, out bool recovered)
        {
            recovered = false;
            Flush();
            string p = PathOf(name);
            string json = ReadFile(name, p);
            if (json != null) return json;
            bool had = File.Exists(p);
            for (int i = 1; i <= Backups; i++)
            {
                json = ReadFile(name, BackupOf(name, i));
                if (json == null) continue;
                recovered = true;
                break;
            }
            if (had)
            {
                Debug.LogWarning("Soubor " + name + ".sav je poškozený nebo upravený" + (recovered ? ", použita záloha." : " a žádná záloha není."));
                try { File.Copy(p, Path.Combine(Dir, name + ".vadny"), true); } catch { }
            }
            return json;
        }

        // ---------- postavy ----------
        /// <summary>Sloty, které se při posledním načtení musely vzít ze zálohy (menu to hráči řekne).</summary>
        public static readonly HashSet<int> Recovered = new HashSet<int>();
        /// <summary>Slot obsahuje soubor, který nejde přečíst ani obnovit.</summary>
        public static readonly HashSet<int> Broken = new HashSet<int>();

        static PlayerData Parse(string json)
        {
            if (json == null) return null;
            try { var d = JsonUtility.FromJson<PlayerData>(json); d?.Sanitize(); return d; }
            catch (Exception e) { Debug.LogWarning("Nelze přečíst postavu: " + e.Message); return null; }
        }

        public static PlayerData Load(int slot)
        {
            string name = SlotName(slot);
            var d = Parse(ReadBest(name, out bool rec));
            if (rec && d != null) Recovered.Add(slot); else Recovered.Remove(slot);
            if (d == null && File.Exists(PathOf(name))) Broken.Add(slot); else Broken.Remove(slot);
            return d;
        }

        public static void Save(int slot, PlayerData d)
        {
            if (slot < 0 || d == null) return;
            Enqueue(SlotName(slot), JsonUtility.ToJson(d));
        }

        /// <summary>Nová postava do slotu: zálohy předchozí postavy už k ní nepatří.</summary>
        public static void Create(int slot, PlayerData d)
        {
            Flush();
            ClearBackups(SlotName(slot));
            string p = PathOf(SlotName(slot));
            if (File.Exists(p)) File.Delete(p);
            Save(slot, d);
        }

        static void ClearBackups(string name)
        {
            for (int i = 1; i <= Backups; i++) { string b = BackupOf(name, i); if (File.Exists(b)) File.Delete(b); }
            lock (gate) backedUp.Remove(name);
        }

        /// <summary>Smazaná postava se odloží v posledním stavu a jde vrátit, dokud je slot prázdný (<see cref="RestoreDeleted"/>).</summary>
        public static void Delete(int slot)
        {
            string name = SlotName(slot);
            string json = ReadBest(name, out _);
            if (json != null) WriteFile(DeletedOf(name), Pack(name, json));
            string p = PathOf(name);
            if (File.Exists(p)) File.Delete(p);
            ClearBackups(name);
        }

        /// <summary>Naposledy smazaná postava slotu (null = žádná).</summary>
        public static PlayerData Deleted(int slot) => Parse(ReadFile(SlotName(slot), DeletedOf(SlotName(slot))));

        public static bool RestoreDeleted(int slot)
        {
            string name = SlotName(slot);
            Flush();
            if (File.Exists(PathOf(name)) || Deleted(slot) == null) return false;
            File.Move(DeletedOf(name), PathOf(name));
            return true;
        }

        // ---------- Sklad (Skladník ve vesnici) – sdílený všemi postavami na účtu (v tomto počítači) ----------
        const string StorageName = "sklad";
        static StorageData storage;

        /// <summary>Sklad přímo ze souboru (bez paměti hry).</summary>
        public static StorageData ReadStorage()
        {
            StorageData s = null;
            string json = ReadBest(StorageName, out _);
            try { if (json != null) s = JsonUtility.FromJson<StorageData>(json); }
            catch (Exception e) { Debug.LogWarning("Nelze načíst sklad: " + e.Message); }
            if (s == null) s = new StorageData();
            if (s.items == null) s.items = new List<InvEntry>();
            s.items.RemoveAll(e => e == null || e.item == null || e.item.Def == null);
            foreach (var e in s.items) e.item.Clamp();
            return s;
        }

        public static StorageData Storage => storage ?? (storage = ReadStorage());

        public static void SaveStorage()
        {
            if (storage != null) Enqueue(StorageName, JsonUtility.ToJson(storage));
        }

        // ---------- převod starých savů ----------
        /// <summary>
        /// Jednou převede čitelné .json z verzí do 0.27.1 (originály zůstanou ve složce pred_0.28.0). Pak se zapíše značka
        /// (podepsaný soubor i registr) a žádný další .json už hra nevezme, takže si postavu nejde podstrčit zvenku.
        /// </summary>
        static void Convert()
        {
            Keys();
            string mark = Path.Combine(dir, Marker + ".sav");
            bool done = ReadFile(Marker, mark) != null || (!test && PlayerPrefs.GetInt(PrefMarker, 0) == 1);
            if (!done)
            {
                bool ok = true;
                try
                {
                    // savy ze starého názvu hry (před přejmenováním na Fuanoh)
                    if (!test && Directory.GetFiles(dir, "*.json").Length == 0)
                    {
                        string old = Path.Combine(Path.GetDirectoryName(Application.persistentDataPath), "Metin2 Remake", "saves");
                        if (Directory.Exists(old)) foreach (var f in Directory.GetFiles(old, "*.json")) File.Copy(f, Path.Combine(dir, Path.GetFileName(f)), false);
                    }
                    for (int i = 0; i < Slots; i++) ok &= ConvertFile("slot" + i + ".json", SlotName(i), j => JsonUtility.FromJson<PlayerData>(j) != null);
                    ok &= ConvertFile("storage.json", StorageName, j => JsonUtility.FromJson<StorageData>(j) != null);
                }
                catch (Exception e) { ok = false; Debug.LogWarning("Převod savů selhal: " + e.Message); }
                if (!ok) return;   // zkusí se znovu při dalším spuštění
            }
            try { if (!File.Exists(mark)) WriteFile(mark, Pack(Marker, "{}")); } catch (Exception e) { Debug.LogWarning(e.Message); }
            if (!test && PlayerPrefs.GetInt(PrefMarker, 0) != 1) { PlayerPrefs.SetInt(PrefMarker, 1); PlayerPrefs.Save(); }
        }

        static bool ConvertFile(string file, string name, Func<string, bool> valid)
        {
            string src = Path.Combine(dir, file), dst = Path.Combine(dir, name + ".sav");
            if (!File.Exists(src) || File.Exists(dst)) return true;
            string json = File.ReadAllText(src);
            bool readable;
            try { readable = valid(json); } catch { readable = false; }
            if (!readable) { Debug.LogWarning("Starý save " + file + " nejde přečíst, zůstává na místě."); return true; }
            WriteFile(dst, Pack(name, json));
            if (Unpack(name, File.ReadAllBytes(dst)) != json) { File.Delete(dst); return false; }   // originál odložit až po ověření
            string keep = Path.Combine(dir, "pred_0.28.0");
            Directory.CreateDirectory(keep);
            File.Copy(src, Path.Combine(keep, file), true);
            File.Delete(src);
            return true;
        }

        // ---------- test ----------
        public static bool TestMode { get { var _ = Dir; return test; } }
        /// <summary>Jen test: znovu spustí převod bez značky (umí jen testovací složka).</summary>
        public static void TestReconvert(bool forgetMarker)
        {
            if (!TestMode) return;
            Flush();
            if (forgetMarker) File.Delete(Path.Combine(dir, Marker + ".sav"));
            storage = null;
            Convert();
        }
        /// <summary>Jen test: další uložení udělá zálohu, jako by hra běžela nově.</summary>
        public static void TestNewSession() { if (TestMode) lock (gate) backedUp.Clear(); }
    }

    /// <summary>Obsah skladu (5 stránek 5×9). Ukládá se zvlášť, takže ho vidí všechny postavy.</summary>
    [Serializable]
    public class StorageData
    {
        public List<InvEntry> items = new List<InvEntry>();
    }
}
