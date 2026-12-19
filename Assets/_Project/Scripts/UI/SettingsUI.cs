using System.Collections.Generic;
using UnityEngine;

namespace M2
{
    /// <summary>
    /// Nastavení hry (Menu → Nastavení): hlasitost (celková, hudba, efekty) a obrazovka (režim, rozlišení, VSync, limit FPS).
    /// Ukládá se do PlayerPrefs. Rozlišení a režim okna si Unity pamatuje samo, při startu se proto nastavují jen zvuk a snímky.
    /// </summary>
    public static class SettingsUI
    {
        public static float Master { get => PlayerPrefs.GetFloat("vol_master", 1f); set => PlayerPrefs.SetFloat("vol_master", value); }
        public static float SfxVol { get => PlayerPrefs.GetFloat("vol_sfx", 0.6f); set => PlayerPrefs.SetFloat("vol_sfx", value); }
        public static float MusicVol { get => PlayerPrefs.GetFloat("music_volume", 0.45f); set => PlayerPrefs.SetFloat("music_volume", value); }
        public static bool VSync { get => PlayerPrefs.GetInt("vsync", 1) == 1; set => PlayerPrefs.SetInt("vsync", value ? 1 : 0); }
        public static int FpsIndex { get => PlayerPrefs.GetInt("fps_limit", 2); set => PlayerPrefs.SetInt("fps_limit", value); }
        /// <summary>Porovnání předmětů v popisku s nasazenými (výchozí vypnuto).</summary>
        public static bool CompareItems { get => PlayerPrefs.GetInt("compare_items", 0) == 1; set => PlayerPrefs.SetInt("compare_items", value ? 1 : 0); }
        /// <summary>Hráč už dostal otázku na porovnání předmětů (při první postavě).</summary>
        public static bool CompareAsked { get => PlayerPrefs.GetInt("compare_asked", 0) == 1; set => PlayerPrefs.SetInt("compare_asked", value ? 1 : 0); }
        /// <summary>v0.26.0 (K2): zelená šipka na ikoně předmětu, který je lepší než nasazený (výchozí zapnuto).</summary>
        public static bool BetterArrow { get => PlayerPrefs.GetInt("better_arrow", 1) == 1; set => PlayerPrefs.SetInt("better_arrow", value ? 1 : 0); }
        public static bool CameraShake { get => PlayerPrefs.GetInt("camera_shake", 1) == 1; set => PlayerPrefs.SetInt("camera_shake", value ? 1 : 0); }
        /// <summary>v0.18.0 (U2): kamera se při běhu pomalu natáčí za postavu (výchozí vypnuto).</summary>
        /// <summary>v0.25.1: navigace úkolu vede i k monstrům, která se mají zabít (vypnuto = jen k NPC a místům).</summary>
        public static bool QuestNavMobs { get => PlayerPrefs.GetInt("quest_nav_mobs", 1) == 1; set => PlayerPrefs.SetInt("quest_nav_mobs", value ? 1 : 0); }
        public static bool QuestArrow { get => PlayerPrefs.GetInt("quest_arrow", 1) == 1; set => PlayerPrefs.SetInt("quest_arrow", value ? 1 : 0); }
        public static bool Tips { get => PlayerPrefs.GetInt("tips", 1) == 1; set => PlayerPrefs.SetInt("tips", value ? 1 : 0); }
        public static bool CameraFollow { get => PlayerPrefs.GetInt("camera_follow", 0) == 1; set => PlayerPrefs.SetInt("camera_follow", value ? 1 : 0); }
        /// <summary>Když padne cíl označený levým klikem, hráč sám zaútočí na nejbližší monstrum, které ho napadá (výchozí vypnuto).</summary>
        public static bool AutoTarget { get => PlayerPrefs.GetInt("auto_target", 0) == 1; set => PlayerPrefs.SetInt("auto_target", value ? 1 : 0); }
        // přístupnost (v0.12.3): velikost celého rozhraní i písma, barvy úrovní monster pro barvoslepé
        static readonly float[] UiScales = { 0.9f, 1f, 1.15f, 1.3f };
        static readonly string[] UiScaleNames = { "90 %", "100 %", "115 %", "130 %" };
        public static int UiScaleIndex { get => Mathf.Clamp(PlayerPrefs.GetInt("ui_scale", 1), 0, UiScales.Length - 1); set => PlayerPrefs.SetInt("ui_scale", value); }
        public static float UiScale => UiScales[UiScaleIndex];
        // v0.25.1 (D3, D4): přístupnost
        public static readonly float[] TextScales = { 0.75f, 1f, 1.25f, 1.5f, 1.75f };
        public static int NameTagScaleIndex { get => Mathf.Clamp(PlayerPrefs.GetInt("nametag_scale", 1), 0, TextScales.Length - 1); set => PlayerPrefs.SetInt("nametag_scale", value); }
        public static int NumberScaleIndex { get => Mathf.Clamp(PlayerPrefs.GetInt("number_scale", 1), 0, TextScales.Length - 1); set => PlayerPrefs.SetInt("number_scale", value); }
        public static float NameTagScale => TextScales[NameTagScaleIndex];
        public static float NumberScale => TextScales[NumberScaleIndex];
        /// <summary>Jmenovky monster: false = jako dosud (zraněná, bossové, kameny, Alt), true = jen u monstra pod myší a u označeného cíle.</summary>
        public static bool MobNamesTargetOnly { get => PlayerPrefs.GetInt("mob_names_target", 0) == 1; set => PlayerPrefs.SetInt("mob_names_target", value ? 1 : 0); }
        public static bool SoundCuesOn { get => PlayerPrefs.GetInt("sound_cues", 0) == 1; set => PlayerPrefs.SetInt("sound_cues", value ? 1 : 0); }
        public static bool ColorBlind { get => PlayerPrefs.GetInt("color_blind", 0) == 1; set => PlayerPrefs.SetInt("color_blind", value ? 1 : 0); }
        /// <summary>Měřítko GUI podle výšky okna a volby velikosti rozhraní.</summary>
        public static float GuiScale => Mathf.Clamp(Screen.height / 860f * UiScale, 0.7f, 3f);
        public static bool PostFx { get => PlayerPrefs.GetInt("post_fx", 1) == 1; set { PlayerPrefs.SetInt("post_fx", value ? 1 : 0); PostFX.Apply(); } }

        /// <summary>Nativní rozlišení monitoru – vyšší rozlišení nenabízíme (okno větší než monitor rozbilo klikání, hlavně na Linuxu).</summary>
        public static Vector2Int Native
        {
            get
            {
                int w = 0, h = 0;
                try { var di = Screen.mainWindowDisplayInfo; w = di.width; h = di.height; } catch { }
                if (w <= 0 || h <= 0) { var d = Display.main; w = d != null ? d.systemWidth : 0; h = d != null ? d.systemHeight : 0; }
                if (w <= 0 || h <= 0) { w = Screen.currentResolution.width; h = Screen.currentResolution.height; }
                return new Vector2Int(w, h);
            }
        }

        static readonly int[] FpsValues = { 30, 60, 144, -1 };
        // exkluzivní celá obrazovka jen na Windows (Linux a macOS ji nepodporují a chovají se nepředvídatelně)
        static readonly FullScreenMode[] Modes = Application.platform == RuntimePlatform.WindowsPlayer || Application.platform == RuntimePlatform.WindowsEditor
            ? new[] { FullScreenMode.Windowed, FullScreenMode.FullScreenWindow, FullScreenMode.ExclusiveFullScreen }
            : new[] { FullScreenMode.Windowed, FullScreenMode.FullScreenWindow };

        /// <summary>Při startu hry: hlasitosti a snímková frekvence.</summary>
        public static void ApplyStartup()
        {
            GfxQuality.AutoDetectOnce();   // v0.15.0 (O11): první spuštění = kvalita podle hardwaru
            AudioListener.volume = Master;
            Sfx.volume = SfxVol;
            if (Music.I != null) Music.I.volume = MusicVol;
            QualitySettings.vSyncCount = VSync ? 1 : 0;
            Application.targetFrameRate = FpsValues[Mathf.Clamp(FpsIndex, 0, FpsValues.Length - 1)];
            // uložený monitor (při více monitorech)
            string mon = PlayerPrefs.GetString("monitor_name", "");
            if (!Application.isEditor && mon != "")
            {
                var l = Displays();
                int ci = CurrentDisplay(l);
                for (int i = 0; i < l.Count; i++) if (i != ci && l[i].name == mon) { Screen.MoveMainWindowTo(l[i], Vector2Int.zero); break; }
            }
            // pojistka: okno větší než monitor (uložené z dřívějška) – vrátit na nativní rozlišení
            var n = Native;
            if (!Application.isEditor && n.x > 0 && (Screen.width > n.x || Screen.height > n.y))
                Screen.SetResolution(n.x, n.y, FullScreenMode.FullScreenWindow);
        }

        // po změně rozlišení: když hráč do 12 s nepotvrdí, vrátí se původní (pro případ, že klikání přestane fungovat)
        static float confirmUntil = -1f;
        static Vector2Int prevRes; static FullScreenMode prevMode;
        public static void TickConfirm()
        {
            if (confirmUntil > 0f && Time.unscaledTime > confirmUntil)
            {
                confirmUntil = -1f;
                Screen.SetResolution(prevRes.x, prevRes.y, prevMode);
            }
        }

        static List<Vector2Int> resolutions;
        static List<Vector2Int> Resolutions()
        {
            if (resolutions != null) return resolutions;
            resolutions = new List<Vector2Int>();
            var n = Native;
            foreach (var r in Screen.resolutions)
            {
                var v = new Vector2Int(r.width, r.height);
                if (v.x >= 800 && v.x <= n.x && v.y <= n.y && !resolutions.Contains(v)) resolutions.Add(v);
            }
            if (!resolutions.Contains(n)) resolutions.Add(n);
            var cur = new Vector2Int(Screen.width, Screen.height);
            if (!resolutions.Contains(cur) && cur.x <= n.x && cur.y <= n.y) resolutions.Add(cur);
            resolutions.Sort((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));
            return resolutions;
        }

        static string ModeName(FullScreenMode m) =>
            m == FullScreenMode.Windowed ? Loc.T("V okně") : m == FullScreenMode.FullScreenWindow ? Loc.T("Celá obrazovka (bez okrajů)") : Loc.T("Celá obrazovka (exkluzivní)");

        static float Slider(ref float y, float x, float w, string label, float v)
        {
            GUI.Label(new Rect(x, y, 130, 20), label, UIStyle.label);
            float nv = GUI.HorizontalSlider(new Rect(x + 135, y + 5, w - 185, 14), v, 0f, 1f);
            GUI.Label(new Rect(x + w - 44, y, 44, 20), Mathf.RoundToInt(nv * 100) + " %", UIStyle.labelRight);
            y += 26;
            return nv;
        }

        static bool Arrows(ref float y, float x, float w, string label, string value, out int dir)
        {
            dir = 0;
            GUI.Label(new Rect(x, y, 130, 22), label, UIStyle.label);
            if (GUI.Button(new Rect(x + 135, y, 24, 22), "<", UIStyle.buttonSmall)) dir = -1;
            GUI.Label(new Rect(x + 162, y + 1, w - 192, 22), value, UIStyle.labelCenter);
            if (GUI.Button(new Rect(x + w - 26, y, 24, 22), ">", UIStyle.buttonSmall)) dir = 1;
            y += 28;
            return dir != 0;
        }

        // výběr, který se použije až tlačítkem „Použít“ (změna rozlišení musí jít najednou)
        static int pendingRes = -1, pendingMode = -1;

        static int tab;   // 0 = Zvuk a hra, 1 = Grafika, 2 = Ovládání
        public static void TestTab(int t) { tab = t; }
        static float contentH = 420f;
        static readonly List<DisplayInfo> displays = new List<DisplayInfo>();
        static List<DisplayInfo> Displays() { displays.Clear(); try { Screen.GetDisplayLayout(displays); } catch { } return displays; }
        static int CurrentDisplay(List<DisplayInfo> l)
        {
            var cur = Screen.mainWindowDisplayInfo;
            for (int i = 0; i < l.Count; i++) if (l[i].name == cur.name && l[i].width == cur.width && l[i].height == cur.height) return i;
            return 0;
        }

        static bool Toggle(ref float y, float x, float w, string label, bool v) => Arrows(ref y, x, w, label, v ? Loc.T("zapnuto") : Loc.T("vypnuto"), out _);

        /// <summary>Obsah okna nastavení v daném obdélníku (pod titulkem). Dva taby: Zvuk a hra / Grafika.</summary>
        public static void Draw(Rect r)
        {
            float x = r.x + 16, w = r.width - 32, y = r.y;
            float tw = (w - 18) / 4f;
            string[] tabs = { Loc.T("Zvuk a hra"), Loc.T("Grafika"), Loc.T("Ovládání"), Loc.T("Přístupnost") };
            for (int i = 0; i < 4; i++)
            {
                var tr = new Rect(x + i * (tw + 6), y, tw, 26);
                if (GUI.Button(tr, tabs[i], tab == i ? UIStyle.tabOn : UIStyle.tab)) { tab = i; Keybinds.CancelCapture(); }
            }
            y += 36;
            if (tab == 0) DrawGeneral(ref y, x, w); else if (tab == 1) DrawGraphics(ref y, x, w); else if (tab == 2) DrawControls(ref y, x, w); else DrawAccess(ref y, x, w);
            contentH = y - r.y + 46f;
        }

        // ---------- Ovládání (v0.12.4): přebindování kláves ----------
        static Vector2 bindScroll;
        static string bindMsg = "";
        public static int CaptureEndFrame = -1;
        public static bool EscapeUsedByCapture => Keybinds.Capturing || Time.frameCount == CaptureEndFrame;

        static void DrawControls(ref float y, float x, float w)
        {
            if (Keybinds.Capturing && Keybinds.PollCapture(out Act clash))
            {
                CaptureEndFrame = Time.frameCount;
                bindMsg = clash != Act.Count ? Loc.T("Klávesu měla akce „") + Keybinds.Label(clash) + Loc.T("“, ta teď žádnou nemá.") : "";
                if (Event.current.type == EventType.KeyDown) Event.current.Use();
            }
            if (Keybinds.Capturing && Event.current.type == EventType.KeyDown) Event.current.Use();   // klávesa nesmí udělat nic jiného
            GUI.Label(new Rect(x, y, w, 30), "<color=#aaa>" + Loc.T("Klikni na klávesu a stiskni novou (i s Ctrl, Shift nebo Alt). Esc = zrušit.") + "</color>", UIStyle.labelSmall);
            y += 30;
            const float rowH = 25f;
            int n = (int)Act.Count;
            float viewH = 330f;
            var view = new Rect(x, y, w, viewH);
            var inner = new Rect(0, 0, w - 18, n * rowH + 4);
            if (Event.current.type == EventType.Repaint) UIStyle.Fill(view, new Color(0f, 0f, 0f, 0.22f));
            bindScroll = GUI.BeginScrollView(view, bindScroll, inner);
            for (int i = 0; i < n; i++)
            {
                var a = (Act)i;
                float ry = 2 + i * rowH;
                if (i % 2 == 0 && Event.current.type == EventType.Repaint) UIStyle.Fill(new Rect(0, ry, inner.width, rowH), new Color(1f, 1f, 1f, 0.03f));
                GUI.Label(new Rect(8, ry + 2, inner.width - 150, 22), Keybinds.Label(a), UIStyle.label);
                bool cap = Keybinds.CaptureTarget == a;
                var b = Keybinds.Get(a);
                string txt = cap ? "<color=#ffd76a>" + Loc.T("Stiskni klávesu…") + "</color>"
                    : b.None ? "<color=#ff8866>—</color>"
                    : (b.Same(Keybinds.Default(a)) ? "" : "<color=#9fe08a>") + Keybinds.Name(b) + (b.Same(Keybinds.Default(a)) ? "" : "</color>");
                if (GUI.Button(new Rect(inner.width - 138, ry + 1, 134, 22), txt, cap ? UIStyle.tabOn : UIStyle.buttonSmall))
                {
                    if (cap) Keybinds.CancelCapture(); else { Keybinds.StartCapture(a); bindMsg = ""; }
                }
            }
            GUI.EndScrollView();
            y += viewH + 6;
            if (bindMsg.Length > 0) { GUI.Label(new Rect(x, y, w, 30), "<color=#ffb070>" + bindMsg + "</color>", UIStyle.labelSmall); }
            y += 30;
            if (GUI.Button(new Rect(x, y, 170, 26), Loc.T("Výchozí klávesy"), UIStyle.button)) { Keybinds.CancelCapture(); Keybinds.ResetAll(); bindMsg = ""; }
            GUI.Label(new Rect(x + 180, y + 2, w - 180, 30), "<color=#999>" + Loc.T("Gamepad má pevné rozložení (viz nápověda).") + "</color>", UIStyle.labelSmall);
            y += 34;
        }

        static void DrawGeneral(ref float y, float x, float w)
        {
            UIStyle.SectionHeader(new Rect(x, y, w, 20), Loc.T("Zvuk")); y += 26;
            float m = Slider(ref y, x, w, Loc.T("Celková hlasitost"), Master);
            if (!Mathf.Approximately(m, Master)) { Master = m; AudioListener.volume = m; }
            float mu = Slider(ref y, x, w, Loc.T("Hudba"), MusicVol);
            if (!Mathf.Approximately(mu, MusicVol)) { MusicVol = mu; if (Music.I != null) Music.I.SetVolume(mu); }
            float sf = Slider(ref y, x, w, Loc.T("Zvukové efekty"), SfxVol);
            if (!Mathf.Approximately(sf, SfxVol)) { SfxVol = sf; Sfx.volume = sf; }
            float am = Slider(ref y, x, w, Loc.T("Zvuky prostředí"), Ambience.volume);
            if (!Mathf.Approximately(am, Ambience.volume)) Ambience.SetVolume(am);
            y += 8;
            UIStyle.SectionHeader(new Rect(x, y, w, 20), Loc.T("Hra")); y += 26;
            // v0.26.0: jazyk se přepíná jen tady (přepne se hned)
            if (Arrows(ref y, x, w, Loc.T("Jazyk / Language"), Loc.English ? "English" : "Čeština", out _)) Loc.SetLanguage(!Loc.English);
            if (Toggle(ref y, x, w, Loc.T("Porovnání předmětů"), CompareItems)) CompareItems = !CompareItems;
            if (Toggle(ref y, x, w, Loc.T("Šipka lepší výbavy"), BetterArrow)) BetterArrow = !BetterArrow;
            if (Toggle(ref y, x, w, Loc.T("Kamera se natáčí za postavou"), CameraFollow)) CameraFollow = !CameraFollow;
            if (Toggle(ref y, x, w, Loc.T("Tipy v pravou chvíli"), Tips)) Tips = !Tips;
            if (Toggle(ref y, x, w, Loc.T("Další cíl sám"), AutoTarget)) AutoTarget = !AutoTarget;
            GUI.Label(new Rect(x, y - 4, w, 30), "<color=#999>" + Loc.T("Když padne cíl označený levým klikem, zaútočíš na nejbližší monstrum, které tě napadá.") + "</color>", UIStyle.labelSmall);
            y += 30;
            // v0.27.0 (K9): vlastní rozložení HUD
            UIStyle.SectionHeader(new Rect(x, y, w, 20), Loc.T("Rozložení HUD")); y += 26;
            float bw = (w - 8) / 2f;
            if (GUI.Button(new Rect(x, y, bw, 26), Loc.T("Upravit rozložení"), UIStyle.button)) HudEditRequest = true;
            GUI.enabled = !GameUI.HudIsDefault;
            if (GUI.Button(new Rect(x + bw + 8, y, bw, 26), Loc.T("Výchozí rozložení"), UIStyle.button)) GameUI.HudReset();
            GUI.enabled = true;
            y += 32;
            GUI.Label(new Rect(x, y - 4, w, 18), "<color=#999>" + Loc.T("Minimapu, úkoly, chat a lištu přetáhneš myší kamkoliv.") + "</color>", UIStyle.labelSmall);
            y += 18;
        }

        /// <summary>v0.27.0 (K9): tlačítko „Upravit rozložení“ – GameUI zavře nastavení a zapne režim úprav.</summary>
        public static bool HudEditRequest;

        /// <summary>v0.25.1: záložka Přístupnost – velikosti textů, jmenovky, barvy, otřesy kamery a ukazatele zvuků.</summary>
        static void DrawAccess(ref float y, float x, float w)
        {
            UIStyle.SectionHeader(new Rect(x, y, w, 20), Loc.T("Texty")); y += 26;
            if (Arrows(ref y, x, w, Loc.T("Velikost UI a písma"), UiScaleNames[UiScaleIndex], out int sd) && sd != 0)
                UiScaleIndex = (UiScaleIndex + sd + UiScales.Length) % UiScales.Length;
            if (Arrows(ref y, x, w, Loc.T("Velikost jmenovek"), Mathf.RoundToInt(NameTagScale * 100) + " %", out int nd) && nd != 0)
                NameTagScaleIndex = Mathf.Clamp(NameTagScaleIndex + nd, 0, TextScales.Length - 1);
            if (Arrows(ref y, x, w, Loc.T("Velikost čísel zranění"), Mathf.RoundToInt(NumberScale * 100) + " %", out int dd) && dd != 0)
                NumberScaleIndex = Mathf.Clamp(NumberScaleIndex + dd, 0, TextScales.Length - 1);
            GUI.Label(new Rect(x, y - 4, w, 18), "<color=#999>" + Loc.T("Jmenovky a čísla nad hlavami nezávisle na velikosti UI.") + "</color>", UIStyle.labelSmall);
            y += 16;
            if (Arrows(ref y, x, w, Loc.T("Jmenovky monster"), MobNamesTargetOnly ? Loc.T("jen u cíle") : Loc.T("zobrazit"), out _)) MobNamesTargetOnly = !MobNamesTargetOnly;
            GUI.Label(new Rect(x, y - 4, w, 18), "<color=#999>" + Loc.T("„Jen u cíle“: jméno jen pod myší a u označeného monstra, ostatní mají jen lištu HP.") + "</color>", UIStyle.labelSmall);
            y += 22;
            UIStyle.SectionHeader(new Rect(x, y, w, 20), Loc.T("Obraz")); y += 26;
            if (Toggle(ref y, x, w, Loc.T("Barvy pro barvoslepé"), ColorBlind)) ColorBlind = !ColorBlind;
            if (Toggle(ref y, x, w, Loc.T("Otřesy kamery"), CameraShake)) CameraShake = !CameraShake;
            y += 8;
            UIStyle.SectionHeader(new Rect(x, y, w, 20), Loc.T("Navigace úkolů")); y += 26;
            if (Toggle(ref y, x, w, Loc.T("Šipka k cíli úkolu"), QuestArrow)) QuestArrow = !QuestArrow;
            if (Toggle(ref y, x, w, Loc.T("Navigace k monstrům"), QuestNavMobs)) QuestNavMobs = !QuestNavMobs;
            GUI.Label(new Rect(x, y - 4, w, 18), "<color=#999>" + Loc.T("Vypnuto: šipka a značky vedou jen k NPC a místům, monstra si najdeš sám.") + "</color>", UIStyle.labelSmall);
            y += 22;
            UIStyle.SectionHeader(new Rect(x, y, w, 20), Loc.T("Zvuky viditelně")); y += 26;
            if (Toggle(ref y, x, w, Loc.T("Ukazatele zvuků"), SoundCuesOn)) SoundCuesOn = !SoundCuesOn;
            GUI.Label(new Rect(x, y - 4, w, 32), "<color=#999>" + Loc.T("Na okraji obrazovky ukáže, odkud jde nebezpečí: boss se nadechuje k úderu, past, monstrum za zády.") + "</color>", UIStyle.labelSmall);
            y += 30;
        }

        static void DrawGraphics(ref float y, float x, float w)
        {
            UIStyle.SectionHeader(new Rect(x, y, w, 20), Loc.T("Obrazovka")); y += 26;
            var mons = Displays();
            if (mons.Count >= 2)
            {
                int ci = CurrentDisplay(mons);
                if (Arrows(ref y, x, w, Loc.T("Monitor"), (ci + 1) + ": " + mons[ci].name + " (" + mons[ci].width + "×" + mons[ci].height + ")", out int dm))
                {
                    int ni = (ci + dm + mons.Count) % mons.Count;
                    var target = mons[ni];
                    Screen.MoveMainWindowTo(target, Vector2Int.zero);
                    resolutions = null; pendingRes = -1;
                    PlayerPrefs.SetString("monitor_name", target.name);
                }
            }
            var res = Resolutions();
            if (pendingRes < 0) pendingRes = Mathf.Max(0, res.IndexOf(new Vector2Int(Screen.width, Screen.height)));
            if (pendingMode < 0) pendingMode = Mathf.Max(0, System.Array.IndexOf(Modes, Screen.fullScreenMode));
            if (pendingRes >= res.Count) pendingRes = res.Count - 1;
            if (Arrows(ref y, x, w, Loc.T("Režim"), ModeName(Modes[pendingMode]), out int d1))
                pendingMode = (pendingMode + d1 + Modes.Length) % Modes.Length;
            if (Arrows(ref y, x, w, Loc.T("Rozlišení"), res[pendingRes].x + " × " + res[pendingRes].y, out int d2))
                pendingRes = Mathf.Clamp(pendingRes + d2, 0, res.Count - 1);
            bool changed = res[pendingRes] != new Vector2Int(Screen.width, Screen.height) || Modes[pendingMode] != Screen.fullScreenMode;
            GUI.enabled = changed;
            if (GUI.Button(new Rect(x + 135, y, w - 135, 24), Loc.T("Použít rozlišení a režim"), UIStyle.button))
            {
                prevRes = new Vector2Int(Screen.width, Screen.height); prevMode = Screen.fullScreenMode;
                Screen.SetResolution(res[pendingRes].x, res[pendingRes].y, Modes[pendingMode]);
                confirmUntil = Time.unscaledTime + 12f;
            }
            GUI.enabled = true;
            y += 32;
            if (confirmUntil > 0f)
            {
                y -= 4;
                int left = Mathf.CeilToInt(confirmUntil - Time.unscaledTime);
                if (GUI.Button(new Rect(x, y, w, 24), Loc.T("Ponechat nové rozlišení (vrátí se za ") + left + " s)", UIStyle.button)) confirmUntil = -1f;
                y += 30;
            }
            if (Toggle(ref y, x, w, Loc.T("VSync"), VSync))
            {
                VSync = !VSync;
                QualitySettings.vSyncCount = VSync ? 1 : 0;
            }
            int fi = Mathf.Clamp(FpsIndex, 0, FpsValues.Length - 1);
            if (Arrows(ref y, x, w, Loc.T("Limit snímků"), FpsValues[fi] < 0 ? Loc.T("bez limitu") : FpsValues[fi] + " FPS", out int d3))
            {
                FpsIndex = fi = (fi + d3 + FpsValues.Length) % FpsValues.Length;
                Application.targetFrameRate = FpsValues[fi];
            }
            if (VSync) { GUI.Label(new Rect(x, y - 4, w, 18), "<color=#999>" + Loc.T("Se zapnutým VSync řídí snímky monitor.") + "</color>", UIStyle.labelSmall); y += 16; }
            y += 6;
            UIStyle.SectionHeader(new Rect(x, y, w, 20), Loc.T("Kvalita")); y += 26;
            if (Arrows(ref y, x, w, Loc.T("Kvalita grafiky"), GfxQuality.Name(GfxQuality.Level), out int d4))
                GfxQuality.Level = (GfxQuality.Level + d4 + 3) % 3;
            GUI.Label(new Rect(x, y - 4, w, 18), "<color=#999>" + Loc.T("Stíny, dohled drobností a monster, detail země.") + "</color>", UIStyle.labelSmall);
            y += 16;
            if (Arrows(ref y, x, w, Loc.T("Vyhlazování hran"), GfxQuality.AAName(GfxQuality.AA), out int d5))
                GfxQuality.AA = (GfxQuality.AA + d5 + 4) % 4;
            if (Arrows(ref y, x, w, Loc.T("Bloom (záře)"), GfxQuality.BloomName(GfxQuality.Bloom), out int d6))
                GfxQuality.Bloom = (GfxQuality.Bloom + d6 + 3) % 3;
            if (Toggle(ref y, x, w, Loc.T("Ambient occlusion"), GfxQuality.AO)) GfxQuality.AO = !GfxQuality.AO;
            GUI.Label(new Rect(x, y - 4, w, 18), "<color=#999>" + Loc.T("Jemné stíny v rozích a pod předměty.") + "</color>", UIStyle.labelSmall);
            y += 16;
            if (Toggle(ref y, x, w, Loc.T("Efekty obrazu"), PostFx)) PostFx = !PostFx;
            GUI.Label(new Rect(x, y - 4, w, 18), "<color=#999>" + Loc.T("Barvy, vinětace; bez nich se vypne i bloom.") + "</color>", UIStyle.labelSmall);
            y += 16;
        }

        /// <summary>Výška obsahu okna nastavení (pro velikost okna ve hře i v menu) – podle naposledy kresleného tabu.</summary>
        public static float ContentHeight => contentH;

        /// <summary>Po zavření okna se nepoužitý výběr rozlišení zahodí.</summary>
        public static void ResetPending() { pendingRes = pendingMode = -1; Keybinds.CancelCapture(); PlayerPrefs.Save(); }
    }
}
