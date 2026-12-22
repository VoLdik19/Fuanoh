using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEngine;

namespace M2
{
    /// <summary>
    /// Překlady (čeština / angličtina) přes Unity Localization: tabulka „Fuanoh“ (locale cs a en), zdroj
    /// Assets/_Project/Localization/strings.txt (import: M2/Localization/Import, dělá ho i Setup před buildem).
    /// Zdrojové texty v kódu jsou česky; Loc.T(text) vrátí anglický překlad. Chybějící překlad = původní text.
    /// Tabulky se načtou jednou při startu (Loc.Init v GameBootstrap.Awake, předem načtené – synchronní) do slovníku,
    /// takže Loc.T je dál jen hledání ve slovníku.
    /// Jazyk se volí v menu, uloží se do souboru lang.txt a přepne se hned (SetLanguage přeloží i už načtená data).
    /// Pro testy jde jazyk vnutit argumentem -lang en|cs.
    /// </summary>
    public static class Loc
    {
        static bool? english;

        static string LangFile
        {
            get
            {
                string local = System.Environment.GetFolderPath(System.Environment.SpecialFolder.LocalApplicationData);
                // Windows: vedle savů (LocalLow\SkolniProjekt\Fuanoh); Linux/macOS: ~/.local/share/Fuanoh, resp. ~/Library/Application Support/Fuanoh
                if (Path.DirectorySeparatorChar == '\\') return Path.Combine(local + "Low", "SkolniProjekt", "Fuanoh", "lang.txt");
                return Path.Combine(local, "Fuanoh", "lang.txt");
            }
        }

        public static bool English
        {
            get
            {
                if (english == null)
                {
                    var args = System.Environment.GetCommandLineArgs();
                    int i = System.Array.IndexOf(args, "-lang");
                    if (i >= 0 && i + 1 < args.Length) english = args[i + 1].ToLower().StartsWith("en");
                    else english = SavedEnglish;
                }
                return english.Value;
            }
        }

        /// <summary>Jazyk uložený v nastavení (může se lišit od běžícího, pokud byl jazyk vnucen argumentem -lang).</summary>
        public static bool SavedEnglish
        {
            get
            {
                try { return File.Exists(LangFile) && File.ReadAllText(LangFile).Trim().StartsWith("en"); }
                catch { return false; }
            }
        }

        public const string Table = "Fuanoh";
        static Dictionary<string, string> en;
        static bool loading; static int failures;
        static readonly HashSet<string> missing = new HashSet<string>();
        static readonly char[] CzechOnly = "ěščřžýůďťňĚŠČŘŽÝŮĎŤŇ".ToCharArray();

        /// <summary>Čeština → angličtina z tabulky Unity Localization (načte se při prvním použití).</summary>
        public static Dictionary<string, string> En { get { if (en == null) Init(); return en ?? new Dictionary<string, string>(); } }

        /// <summary>Načte tabulky překladů (hlavní vlákno, při startu hry) a nastaví vybraný locale.</summary>
        public static void Init()
        {
            if (en != null || loading) return;
            loading = true;
            var d = new Dictionary<string, string>();
            try
            {
                UnityEngine.Localization.Settings.LocalizationSettings.InitializationOperation.WaitForCompletion();
                var locales = UnityEngine.Localization.Settings.LocalizationSettings.AvailableLocales;
                var csL = locales.GetLocale(new UnityEngine.Localization.LocaleIdentifier("cs"));
                var enL = locales.GetLocale(new UnityEngine.Localization.LocaleIdentifier("en"));
                var db = UnityEngine.Localization.Settings.LocalizationSettings.StringDatabase;
                var csT = db.GetTable(Table, csL);
                var enT = db.GetTable(Table, enL);
                if (csT != null && enT != null)
                    foreach (var kv in csT)
                    {
                        var e = enT.GetEntry(kv.Key);
                        if (kv.Value != null && e != null && !string.IsNullOrEmpty(e.Value)) d[kv.Value.Value] = e.Value;
                    }
                var sel = English ? enL : csL;
                if (sel != null) UnityEngine.Localization.Settings.LocalizationSettings.SelectedLocale = sel;
            }
            catch (System.Exception ex)
            {
                // např. volání ze statické inicializace mimo hlavní vlákno – zkusit znovu později (max. 3×)
                Debug.LogWarning("[M2] Překlady se nepodařilo načíst: " + ex.Message);
                loading = false;
                if (++failures < 3) return;
            }
            en = d;
            loading = false;
        }

        public static string T(string cz)
        {
            if (cz == null || !English) return cz;
            if (En.TryGetValue(cz, out var e)) return e;
            // chybějící překlad jednou za běh do logu (už přeložený text v datech nemá českou diakritiku)
            if (missing.Add(cz) && cz.IndexOfAny(CzechOnly) >= 0) Debug.LogWarning("[M2] Loc missing: " + cz);
            return cz;
        }

        /// <summary>Částka v lunách se správným tvarem: 1 luna, 2 luny, 5 lun / 1 luna, 5 lunas.</summary>
        public static string Money(long n)
        {
            string num = n.ToString("N0");
            long a = n < 0 ? -n : n;
            if (English) return num + (a == 1 ? " luna" : " lunas");
            return num + (a == 1 ? " luna" : a >= 2 && a <= 4 ? " luny" : " lun");
        }

        /// <summary>Uloží jazyk a hned ho přepne – bez restartu. Texty uložené v datech hry (předměty, monstra,
        /// dovednosti, NPC, oblasti…) se přeloží na místě, zbytek UI se překládá při každém vykreslení.</summary>
        public static void SetLanguage(bool toEnglish, bool save = true)
        {
            if (save) try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(LangFile));
                File.WriteAllText(LangFile, toEnglish ? "en" : "cs");
            }
            catch (System.Exception e) { Debug.LogWarning("Nelze uložit jazyk: " + e.Message); }
            if (English == toEnglish) return;
            english = toEnglish;
            try
            {
                var l = UnityEngine.Localization.Settings.LocalizationSettings.AvailableLocales.GetLocale(new UnityEngine.Localization.LocaleIdentifier(toEnglish ? "en" : "cs"));
                if (l != null) UnityEngine.Localization.Settings.LocalizationSettings.SelectedLocale = l;
            }
            catch { }
            Retranslate(toEnglish);
        }

        static Dictionary<string, string> czOf;

        /// <summary>Projde statická data a živé objekty hry (namespace M2) a vymění texty za druhý jazyk.</summary>
        static void Retranslate(bool toEnglish)
        {
            if (czOf == null)
            {
                czOf = new Dictionary<string, string>();
                foreach (var kv in En) czOf[kv.Value] = kv.Key;
            }
            var map = toEnglish ? En : czOf;
            var seen = new HashSet<object>(RefEq.I);
            foreach (var type in typeof(Loc).Assembly.GetTypes())
            {
                if (type.Namespace != "M2" || type == typeof(Loc) || Skip(type)) continue;
                if (type.IsGenericTypeDefinition) continue;
                foreach (var f in type.GetFields(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                {
                    if (f.IsLiteral) continue;
                    try
                    {
                        // pokud se tím teprve spustí statický init třídy, proběhne už v novém jazyce
                        object v = f.GetValue(null);
                        object nv = Swap(v, f.FieldType, map, seen);
                        if (!ReferenceEquals(nv, v) && !f.IsInitOnly) f.SetValue(null, nv);
                    }
                    catch { }
                }
            }
            foreach (var mb in Object.FindObjectsByType<MonoBehaviour>())
                if (mb != null && mb.GetType().Namespace == "M2") Swap(mb, mb.GetType(), map, seen);
        }

        static bool Skip(System.Type t) =>
            t == typeof(PlayerData) || t.Name.EndsWith("Msg") || typeof(Object).IsAssignableFrom(t) && !typeof(MonoBehaviour).IsAssignableFrom(t);

        static bool Ours(System.Type t) => t != null && t.Namespace == "M2" && !Skip(t);

        /// <summary>Vrátí přeložený řetězec, jinak projde objekt a jeho pole (vrací stejný objekt, u struktur upravenou kopii).</summary>
        static object Swap(object v, System.Type declared, Dictionary<string, string> map, HashSet<object> seen)
        {
            if (v == null) return null;
            if (v is string s) return map.TryGetValue(s, out var r) ? r : s;
            var t = v.GetType();
            if (t.IsPrimitive || t.IsEnum || v is Object && !(v is MonoBehaviour)) return v;
            if (!t.IsValueType && !seen.Add(v)) return v;

            if (v is IDictionary dict)
            {
                var keys = new List<object>();
                foreach (var k in dict.Keys) keys.Add(k);
                foreach (var k in keys)
                {
                    var old = dict[k]; var nv = Swap(old, null, map, seen);
                    if (!ReferenceEquals(old, nv) || old != null && old.GetType().IsValueType) dict[k] = nv;
                }
                return v;
            }
            if (v is IList list)
            {
                if (list.IsFixedSize && !(v is System.Array)) return v;
                for (int i = 0; i < list.Count; i++)
                {
                    var old = list[i]; var nv = Swap(old, null, map, seen);
                    if (!ReferenceEquals(old, nv) || old != null && old.GetType().IsValueType) list[i] = nv;
                }
                return v;
            }
            if (!Ours(t)) return v;
            for (var ct = t; ct != null && Ours(ct); ct = ct.BaseType)
                foreach (var f in ct.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                {
                    var ft = f.FieldType;
                    if (ft.IsPrimitive || ft.IsEnum) continue;
                    try
                    {
                        var old = f.GetValue(v); var nv = Swap(old, ft, map, seen);
                        if (!ReferenceEquals(old, nv) || old != null && old.GetType().IsValueType) f.SetValue(v, nv);
                    }
                    catch { }
                }
            return v;
        }

        sealed class RefEq : IEqualityComparer<object>
        {
            public static readonly RefEq I = new RefEq();
            public new bool Equals(object a, object b) => ReferenceEquals(a, b);
            public int GetHashCode(object o) => System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(o);
        }
    }
}
