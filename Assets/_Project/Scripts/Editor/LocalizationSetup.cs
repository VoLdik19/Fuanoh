using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Settings;
using UnityEditor.Localization;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.Localization.Tables;

namespace M2.EditorTools
{
    /// <summary>
    /// Unity Localization pro Fuanoh: locale cs (výchozí) a en, tabulka „Fuanoh“.
    /// Zdroj překladů: Assets/_Project/Localization/strings.txt – řádek „česky ||| anglicky“ (texty jako C# literály, \n = nový řádek).
    /// Import (volá ho i Setup před každým buildem) z něj vytvoří/aktualizuje String Table Collection; klíč = „t“ + hash českého textu.
    /// Validate: prázdné překlady a texty z Loc.T("…") v kódu, které v tabulce chybí.
    /// </summary>
    public static class LocalizationSetup
    {
        public const string Dir = "Assets/_Project/Localization";
        public const string Table = "Fuanoh";
        static string Src => Path.Combine(Application.dataPath, "_Project/Localization/strings.txt");

        public static string Key(string cz)
        {
            uint h = 2166136261;
            foreach (char c in cz) { h ^= c; h *= 16777619; }
            return "t" + h.ToString("x8");
        }

        static string Unescape(string s)
        {
            var sb = new StringBuilder(s.Length);
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (c == '\\' && i + 1 < s.Length)
                {
                    char n = s[++i];
                    sb.Append(n == 'n' ? '\n' : n == 't' ? '\t' : n == 'r' ? '\r' : n);
                }
                else sb.Append(c);
            }
            return sb.ToString();
        }

        static string Lead(string s) => s.Substring(0, s.Length - s.TrimStart(' ').Length);
        static string Trail(string s) => s.Substring(s.TrimEnd(' ').Length);

        /// <summary>Dvojice čeština → angličtina ze strings.txt (stejná pravidla jako dřív make_locdata.py).</summary>
        public static List<KeyValuePair<string, string>> ReadPairs()
        {
            var d = new Dictionary<string, string>();
            var order = new List<string>();
            foreach (var raw in File.ReadAllText(Src, Encoding.UTF8).Split('\n'))
            {
                var line = raw.TrimEnd('\r');
                if (line.Trim().Length == 0 || line.StartsWith("#")) continue;
                int sep = line.IndexOf(" ||| ");
                if (sep < 0) continue;
                string k = line.Substring(0, sep), v = line.Substring(sep + 5);
                v = Lead(k) + v.Trim(' ') + Trail(k);
                if (v == k) continue;
                k = Unescape(k); v = Unescape(v);
                if (!d.ContainsKey(k)) order.Add(k);
                d[k] = v;   // duplicitní klíč: platí poslední
            }
            var res = new List<KeyValuePair<string, string>>();
            foreach (var k in order) res.Add(new KeyValuePair<string, string>(k, d[k]));
            return res;
        }

        static Locale EnsureLocale(string code)
        {
            var l = LocalizationEditorSettings.GetLocale(new LocaleIdentifier(code));
            if (l != null) return l;
            l = Locale.CreateLocale(new LocaleIdentifier(code));
            AssetDatabase.CreateAsset(l, Dir + "/Locale_" + code + ".asset");
            LocalizationEditorSettings.AddLocale(l);
            return l;
        }

        [MenuItem("M2/Localization/Import strings.txt")]
        public static void Import()
        {
            Directory.CreateDirectory(Dir + "/Tables");
            var settings = LocalizationEditorSettings.ActiveLocalizationSettings;
            if (settings == null)   // asset už může existovat, jen není zaregistrovaný (např. zkopírovaný z jiné kopie projektu)
            {
                settings = AssetDatabase.LoadAssetAtPath<LocalizationSettings>(Dir + "/LocalizationSettings.asset");
                if (settings != null) LocalizationEditorSettings.ActiveLocalizationSettings = settings;
            }
            if (settings == null)
            {
                settings = ScriptableObject.CreateInstance<LocalizationSettings>();
                AssetDatabase.CreateAsset(settings, Dir + "/LocalizationSettings.asset");
                LocalizationEditorSettings.ActiveLocalizationSettings = settings;
            }
            var cs = EnsureLocale("cs");
            var en = EnsureLocale("en");
            var col = LocalizationEditorSettings.GetStringTableCollection(Table)
                      ?? LocalizationEditorSettings.CreateStringTableCollection(Table, Dir + "/Tables", new List<Locale> { cs, en });
            var csT = (StringTable)col.GetTable(cs.Identifier);
            var enT = (StringTable)col.GetTable(en.Identifier);
            var pairs = ReadPairs();
            var keep = new HashSet<string>();
            var seen = new Dictionary<string, string>();
            foreach (var kv in pairs)
            {
                string key = Key(kv.Key);
                if (seen.TryGetValue(key, out var other) && other != kv.Key) { Debug.LogError("[M2] Kolize klíče " + key + ": „" + other + "“ / „" + kv.Key + "“"); continue; }
                seen[key] = kv.Key; keep.Add(key);
                if (col.SharedData.GetEntry(key) == null) col.SharedData.AddKey(key);
                csT.AddEntry(key, kv.Key);
                enT.AddEntry(key, kv.Value);
            }
            var remove = new List<string>();
            foreach (var e in col.SharedData.Entries) if (!keep.Contains(e.Key)) remove.Add(e.Key);
            foreach (var k in remove) col.SharedData.RemoveKey(k);
            foreach (var t in new[] { csT, enT })
            {
                LocalizationEditorSettings.SetPreloadTableFlag(t, true);   // tabulky načtené při startu – Loc.T je pak synchronní
                EditorUtility.SetDirty(t);
            }
            EditorUtility.SetDirty(col.SharedData);
            EditorUtility.SetDirty(settings);
            // Addressables: obsah se sestaví ručně před buildem hráče (ProjectSetup.Build)
            var aa = AddressableAssetSettingsDefaultObject.Settings;
            if (aa != null) { aa.BuildAddressablesWithPlayerBuild = AddressableAssetSettings.PlayerBuildOption.DoNotBuildWithPlayer; EditorUtility.SetDirty(aa); }
            AssetDatabase.SaveAssets();
            Debug.Log("[M2] Localization: " + keep.Count + " textů v tabulce " + Table + (remove.Count > 0 ? ", odstraněno " + remove.Count : ""));
        }

        /// <summary>Sestaví obsah Addressables (tabulky překladů) pro aktuální cíl buildu.</summary>
        public static bool BuildContent()
        {
            AddressableAssetSettings.BuildPlayerContent(out var result);
            if (!string.IsNullOrEmpty(result.Error)) { Debug.LogError("[M2] Addressables: " + result.Error); return false; }
            return true;
        }

        [MenuItem("M2/Localization/Validate")]
        public static void Validate()
        {
            var pairs = ReadPairs();
            var have = new HashSet<string>();
            int empty = 0;
            foreach (var kv in pairs) { have.Add(kv.Key); if (string.IsNullOrWhiteSpace(kv.Value)) { empty++; Debug.LogWarning("[M2] Prázdný překlad: „" + kv.Key + "“"); } }
            int missing = 0;
            var rx = new Regex("Loc\\.T\\(\"((?:[^\"\\\\]|\\\\.)*)\"\\)");
            foreach (var f in Directory.GetFiles(Path.Combine(Application.dataPath, "_Project/Scripts"), "*.cs", SearchOption.AllDirectories))
                foreach (Match m in rx.Matches(File.ReadAllText(f)))
                {
                    string cz = Unescape(m.Groups[1].Value);
                    if (have.Contains(cz) || !Regex.IsMatch(cz, "[A-Za-zÁ-ž]")) continue;
                    missing++; have.Add(cz);
                    Debug.LogWarning("[M2] Chybí překlad (" + Path.GetFileName(f) + "): „" + cz + "“");
                }
            Debug.Log("[M2] Validate: " + pairs.Count + " překladů, prázdných " + empty + ", chybějících " + missing);
        }

        public static void ValidateBatch() { Import(); Validate(); }
    }
}
