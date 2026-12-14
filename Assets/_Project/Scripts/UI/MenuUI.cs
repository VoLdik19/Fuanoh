using UnityEngine;

namespace M2
{
    public enum GameMode { Single, Host, Client }

    /// <summary>Přihlašovací obrazovka (režim hry) a výběr postavy se 4 sloty jako v Metin2.</summary>
    public class MenuUI : MonoBehaviour
    {
        public enum Screen2 { Login, CharSelect, Create, Server, Hidden }
        public Screen2 screen = Screen2.Login;
        public GameMode mode = GameMode.Single;
        string ip = "127.0.0.1", portStr = "7777";
        /// <summary>Hra přes internet (relay server s kódem místnosti, v0.13.0).</summary>
        public bool relay;
        public string relayUrl = Net.DefaultRelay, roomCode = "";
        string newName = "";
        int newJob, newGender;
        int selected = -1;
        readonly PlayerData[] slots = new PlayerData[SaveSystem.Slots];
        string error = "";
        bool confirmDelete;
        float W, H;
        public System.Action<int, PlayerData, GameMode, string, int> OnStart;
        public System.Action OnQuit;
        public System.Action<int> OnPreview;   // zobraz model postavy (slot nebo -1)
        public System.Action<int, int> OnPreviewNew;   // náhled nové postavy (povolání, pohlaví)
        public string serverStatus = "";

        void Start()
        {
            useGUILayout = false;
            ip = PlayerPrefs.GetString("last_ip", "127.0.0.1");
            relayUrl = PlayerPrefs.GetString("relay_url", Net.DefaultRelay);
            roomCode = PlayerPrefs.GetString("last_room", "");
        }

        public void Show(Screen2 s)
        {
            screen = s;
            error = "";
            confirmDelete = false;
            if (s == Screen2.CharSelect)
            {
                Reload();
                if (selected < 0 || slots[selected] == null) selected = FirstUsed();
                OnPreview?.Invoke(selected);
                Music.I?.Play("fuanoh_heroes");
            }
            if (s == Screen2.Login) { Music.I?.Play("fuanoh_title"); OnPreview?.Invoke(-1); }
        }

        void Reload() { for (int i = 0; i < slots.Length; i++) slots[i] = SaveSystem.Load(i); }
        int FirstUsed() { for (int i = 0; i < slots.Length; i++) if (slots[i] != null) return i; return -1; }
        public PlayerData Slot(int i) => i >= 0 && i < slots.Length ? slots[i] : null;

        void OnGUI()
        {
            if (screen == Screen2.Hidden) return;
            UIStyle.Init();
            float scale = SettingsUI.GuiScale;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1));
            W = UnityEngine.Screen.width / scale; H = UnityEngine.Screen.height / scale;
            if (showSettings) { DrawMenuSettings(); return; }
            switch (screen)
            {
                case Screen2.Login: Login(); break;
                case Screen2.CharSelect: CharSelect(); break;
                case Screen2.Create: Create(); break;
                case Screen2.Server: Server(); break;
            }
            // nastavení a verze jsou dostupné na všech obrazovkách menu
            if (GUI.Button(new Rect(W - 146, H - 52, 130, 28), Loc.T("Nastavení"), UIStyle.button)) showSettings = true;
            GUI.Label(new Rect(W - 146, H - 74, 130, 20), "v" + GameVersion.Number, UIStyle.labelRight);
        }

        bool showSettings;
        void DrawMenuSettings()
        {
            float h = SettingsUI.ContentHeight;
            var r = new Rect(W / 2 - 200, H / 2 - h / 2, 400, h);
            UIStyle.DropShadow(r);
            GUI.Box(r, GUIContent.none, UIStyle.panel);
            GUI.Label(new Rect(r.x, r.y + 2, r.width, 22), Loc.T("Nastavení"), UIStyle.title);
            UIStyle.Fill(new Rect(r.x + 8, r.y + 24, r.width - 16, 1), new Color(0.55f, 0.42f, 0.22f, 0.8f));
            SettingsUI.Draw(new Rect(r.x, r.y + 34, r.width, r.height - 40));
            if (GUI.Button(new Rect(r.xMax - 22, r.y + 4, 18, 18), "x", UIStyle.buttonSmall)
                || GUI.Button(new Rect(r.x + r.width / 2 - 60, r.yMax + 8, 120, 28), Loc.T("Zavřít"), UIStyle.button)
                || (Event.current.type == EventType.KeyDown && Event.current.keyCode == KeyCode.Escape && !SettingsUI.EscapeUsedByCapture))
            { showSettings = false; SettingsUI.ResetPending(); }
        }
        public void TestMenuSettings(bool open) { showSettings = open; }

        void Title(float y)
        {
            UIStyle.Shadow(new Rect(0, y, W, 50), "FUANOH", UIStyle.bigTitle, UIStyle.goldC);
            UIStyle.Shadow(new Rect(0, y + 48, W, 20), Loc.T("školní projekt • Unity"), UIStyle.labelCenter, new Color(0.85f, 0.8f, 0.7f));
        }

        void Login()
        {
            Title(H * 0.14f);
            var r = new Rect(W / 2 - 170, Mathf.Min(H * 0.33f, H - 470), 340, 452);
            UIStyle.DropShadow(r);
            GUI.Box(r, GUIContent.none, UIStyle.panel);
            float x = r.x + 20, y = r.y + 18, w = r.width - 40;
            GUI.Label(new Rect(x, y, w, 20), Loc.T("Vyber režim hry"), UIStyle.title); y += 34;
            if (GUI.Button(new Rect(x, y, w, 34), Loc.T("Hrát sám (singleplayer)"), UIStyle.button)) { mode = GameMode.Single; relay = false; Show(Screen2.CharSelect); }
            y += 42;
            if (GUI.Button(new Rect(x, y, w, 34), Loc.T("Založit lokální server a hrát"), UIStyle.button)) { mode = GameMode.Host; relay = false; Show(Screen2.CharSelect); }
            y += 46;
            GUI.Label(new Rect(x, y, 60, 22), "IP:", UIStyle.label);
            ip = GUI.TextField(new Rect(x + 40, y, 150, 22), ip, 40, UIStyle.textField);
            GUI.Label(new Rect(x + 200, y, 40, 22), Loc.T("Port:"), UIStyle.label);
            portStr = GUI.TextField(new Rect(x + 240, y, w - 240, 22), portStr, 5, UIStyle.textField);
            y += 28;
            if (GUI.Button(new Rect(x, y, w, 34), Loc.T("Připojit se k serveru"), UIStyle.button)) { mode = GameMode.Client; relay = false; PlayerPrefs.SetString("last_ip", ip); Show(Screen2.CharSelect); }
            y += 44;
            // přes internet: relay server + kód místnosti (bez veřejné IP a přesměrování portů)
            GUI.Label(new Rect(x, y, w, 20), Loc.T("Přes internet (kód místnosti)"), UIStyle.title); y += 26;
            GUI.Label(new Rect(x, y, 60, 22), Loc.T("Relay:"), UIStyle.label);
            relayUrl = GUI.TextField(new Rect(x + 60, y, w - 60, 22), relayUrl, 120, UIStyle.textField);
            y += 28;
            float hw = w / 2 - 4;
            if (GUI.Button(new Rect(x, y, hw, 30), Loc.T("Hostovat"), UIStyle.button)) { mode = GameMode.Host; relay = true; PlayerPrefs.SetString("relay_url", relayUrl); Show(Screen2.CharSelect); }
            GUI.Label(new Rect(x + hw + 8, y + 4, 40, 22), Loc.T("Kód:"), UIStyle.label);
            roomCode = GUI.TextField(new Rect(x + hw + 48, y + 4, w - hw - 48, 22), roomCode, 6, UIStyle.textField).ToUpperInvariant();
            y += 34;
            if (GUI.Button(new Rect(x, y, w, 30), Loc.T("Připojit se kódem"), UIStyle.button))
            {
                if (roomCode.Trim().Length != 6) error = Loc.T("Kód místnosti má 6 znaků.");
                else { mode = GameMode.Client; relay = true; PlayerPrefs.SetString("relay_url", relayUrl); PlayerPrefs.SetString("last_room", roomCode); Show(Screen2.CharSelect); }
            }
            y += 40;
            if (GUI.Button(new Rect(x + w / 2 - 60, y, 120, 28), Loc.T("Ukončit"), UIStyle.button)) OnQuit?.Invoke();
            // volba jazyka (přepne se hned)
            GUI.Label(new Rect(16, H - 74, 200, 20), "Jazyk / Language", UIStyle.label);
            bool savedEn = Loc.English;
            var csR = new Rect(16, H - 52, 96, 26); var enR = new Rect(118, H - 52, 96, 26);
            if (GUI.Button(csR, "Čeština", UIStyle.button) && savedEn) Loc.SetLanguage(false);
            if (GUI.Button(enR, "English", UIStyle.button) && !savedEn) Loc.SetLanguage(true);
            UIStyle.DrawBorder(savedEn ? enR : csR, UIStyle.goldC);
            if (!string.IsNullOrEmpty(error)) UIStyle.Shadow(new Rect(0, r.yMax + 10, W, 20), error, UIStyle.labelCenter, new Color(1f, 0.5f, 0.4f));
            UIStyle.Shadow(new Rect(0, H - 24, W, 20), Loc.T("Fuanoh – školní projekt. Hudba, grafika i zvuky jsou vlastní (procedurálně generované)."), UIStyle.labelCenter, new Color(0.7f, 0.7f, 0.7f, 0.8f));
        }

        public void SetError(string e) { error = e; }

        void CharSelect()
        {
            Title(20);
            string modeName = mode == GameMode.Single ? Loc.T("Singleplayer")
                : relay ? (mode == GameMode.Host ? Loc.T("Hostitel přes internet (kód dostaneš po startu)") : Loc.T("Připojení do místnosti ") + roomCode)
                : mode == GameMode.Host ? Loc.T("Server (host) na portu ") + portStr : Loc.T("Připojení k ") + ip + ":" + portStr;
            UIStyle.Shadow(new Rect(0, 92, W, 20), modeName, UIStyle.labelCenter, new Color(0.7f, 0.9f, 1f));
            // seznam slotů vlevo
            var lr = new Rect(30, H * 0.2f, 260, 4 * 70 + 50);
            UIStyle.DropShadow(lr);
            GUI.Box(lr, GUIContent.none, UIStyle.panel);
            GUI.Label(new Rect(lr.x, lr.y + 6, lr.width, 20), Loc.T("Postavy"), UIStyle.title);
            for (int i = 0; i < slots.Length; i++)
            {
                var sr = new Rect(lr.x + 12, lr.y + 34 + i * 70, lr.width - 24, 62);
                var d = slots[i];
                bool sel = i == selected;
                GUI.Box(sr, GUIContent.none, UIStyle.slot);
                if (sel) UIStyle.DrawBorder(sr, UIStyle.goldC);
                if (d != null)
                {
                    GUI.Label(new Rect(sr.x + 10, sr.y + 8, sr.width, 20), "<b>" + d.name + "</b>", UIStyle.label);
                    GUI.Label(new Rect(sr.x + 10, sr.y + 30, sr.width, 20), DB.JobName(d.job) + " • Lv. " + d.level, UIStyle.labelSmall);
                }
                else GUI.Label(new Rect(sr.x + 10, sr.y + 20, sr.width, 20), Loc.T("<color=#888>— prázdný slot —</color>"), UIStyle.label);
                if (GUI.Button(sr, GUIContent.none, GUIStyle.none)) { selected = i; confirmDelete = false; OnPreview?.Invoke(d != null ? i : -1); }
            }
            // detail vpravo
            var rr = new Rect(W - 330, H * 0.2f, 300, 330);
            UIStyle.DropShadow(rr);
            GUI.Box(rr, GUIContent.none, UIStyle.panel);
            float x = rr.x + 16, y = rr.y + 14, w = rr.width - 32;
            var sd = Slot(selected);
            if (sd != null)
            {
                GUI.Label(new Rect(x, y, w, 22), sd.name, UIStyle.title); y += 30;
                var ch = new Character(sd);
                GUI.Label(new Rect(x, y, w, 120),
                    Loc.T("Povolání: ") + DB.JobName(sd.job) + Loc.T("\nLevel: ") + sd.level + "\nHP: " + ch.stats.maxHP + "   SP: " + ch.stats.maxSP +
                    "\nSTR " + sd.str + "  VIT " + sd.vit + "  DEX " + sd.dex + "  INT " + sd.intel +
                    "\n" + Loc.T("Luny") + ": " + sd.yang.ToString("N0") + Loc.T("\nOdehráno: ") + (sd.playTimeSeconds / 60) + " min", UIStyle.label);
                y += 130;
                if (GUI.Button(new Rect(x, y, w, 36), Loc.T("Vstoupit do hry"), UIStyle.button)) StartSelected();
                y += 44;
                if (!confirmDelete) { if (GUI.Button(new Rect(x, y, w, 26), Loc.T("Smazat postavu"), UIStyle.buttonSmall)) confirmDelete = true; }
                else
                {
                    GUI.Label(new Rect(x, y, w, 20), Loc.T("<color=#ff8866>Opravdu smazat ") + sd.name + "?</color>", UIStyle.label);
                    if (GUI.Button(new Rect(x, y + 22, w / 2 - 4, 24), Loc.T("Ano, smazat"), UIStyle.buttonSmall)) { SaveSystem.Delete(selected); Reload(); confirmDelete = false; OnPreview?.Invoke(-1); }
                    if (GUI.Button(new Rect(x + w / 2 + 4, y + 22, w / 2 - 4, 24), "Ne", UIStyle.buttonSmall)) confirmDelete = false;
                }
            }
            else if (selected >= 0)
            {
                GUI.Label(new Rect(x, y, w, 22), Loc.T("Prázdný slot"), UIStyle.title); y += 40;
                if (GUI.Button(new Rect(x, y, w, 36), Loc.T("Vytvořit postavu"), UIStyle.button)) { newName = ""; screen = Screen2.Create; OnPreviewNew?.Invoke(newJob, newGender); }
            }
            else GUI.Label(new Rect(x, y + 40, w, 40), Loc.T("Vyber slot vlevo."), UIStyle.labelCenter);
            if (GUI.Button(new Rect(30, H - 60, 120, 30), Loc.T("Zpět"), UIStyle.button)) Show(Screen2.Login);
            if (!string.IsNullOrEmpty(error)) UIStyle.Shadow(new Rect(0, H - 90, W, 20), error, UIStyle.labelCenter, new Color(1f, 0.5f, 0.4f));
            if (Event.current.type == EventType.KeyDown && Event.current.keyCode == KeyCode.Return && sd != null) StartSelected();
            if (Event.current.type == EventType.KeyDown && Event.current.keyCode == KeyCode.Escape) { Event.current.Use(); Show(Screen2.Login); }
        }

        void StartSelected()
        {
            var sd = Slot(selected);
            if (sd == null) return;
            int.TryParse(portStr, out int port);
            if (port <= 0) port = Net.DefaultPort;
            OnStart?.Invoke(selected, sd, mode, ip, port);
        }

        void Create()
        {
            Title(20);
            // panel vpravo, vlevo je vidět náhled postavy
            var r = new Rect(Mathf.Max(W / 2 - 200, W - 440), H * 0.18f, 400, 430);
            UIStyle.DropShadow(r);
            GUI.Box(r, GUIContent.none, UIStyle.panel);
            float x = r.x + 20, y = r.y + 16, w = r.width - 40;
            GUI.Label(new Rect(x, y, w, 22), Loc.T("Nová postava"), UIStyle.title); y += 34;
            GUI.Label(new Rect(x, y, w, 20), Loc.T("Povolání:"), UIStyle.label); y += 22;
            string[] jobBtn = { Loc.T("Válečník"), Loc.T("Šaman"), Loc.T("Ninja"), Loc.T("Cromer") };
            for (int j = 0; j < DB.JobCount; j++)
            {
                var br = new Rect(x + (j % 2) * (w / 2 + 4), y + (j / 2) * 34, w / 2 - 4, 30);
                if (GUI.Button(br, jobBtn[j], UIStyle.button) && newJob != j) { newJob = j; OnPreviewNew?.Invoke(newJob, newGender); }
                if (newJob == j) UIStyle.DrawBorder(br, UIStyle.goldC);
            }
            y += 72;
            GUI.Label(new Rect(x, y, w, 20), Loc.T("Pohlaví:"), UIStyle.label); y += 22;
            string[] genderBtn = { Loc.T("Muž"), Loc.T("Žena") };
            for (int g = 0; g < 2; g++)
            {
                var br = new Rect(x + g * (w / 2 + 4), y, w / 2 - 4, 30);
                if (GUI.Button(br, genderBtn[g], UIStyle.button) && newGender != g) { newGender = g; OnPreviewNew?.Invoke(newJob, newGender); }
                if (newGender == g) UIStyle.DrawBorder(br, UIStyle.goldC);
            }
            y += 40;
            string[] jobInfos =
            {
                Loc.T("Bojuje mečem zblízka, síla roste se STR. Hodně HP. Na levelu 5 si u Mistra dovedností vybere cestu: Cesta Čepele, nebo Cesta Ducha."),
                Loc.T("Útočí na dálku vějířem nebo zvonkem, síla roste s INT. Méně HP, víc SP. Na levelu 5 si vybere cestu: Cesta Plamene, nebo Cesta Bouře."),
                Loc.T("Rychlé údery dvěma dýkami, síla z DEX, častější kritické zásahy. Na levelu 5 si vybere cestu: Cesta Stínu (dýky), nebo Cesta Šípu (luk)."),
                Loc.T("Bojový mág s mečem, síla ze STR i INT. Na levelu 5 si vybere cestu: Cesta Run, nebo Cesta Popela."),
            };
            string jobInfo = jobInfos[Mathf.Clamp(newJob, 0, jobInfos.Length - 1)];
            GUI.Label(new Rect(x, y, w, 52), "<color=#ccc>" + jobInfo + "</color>", UIStyle.labelSmall); y += 56;
            GUI.Label(new Rect(x, y, w, 20), Loc.T("Jméno:"), UIStyle.label); y += 22;
            GUI.SetNextControlName("name");
            newName = GUI.TextField(new Rect(x, y, w, 26), newName, 16, UIStyle.textField);
            GUI.FocusControl("name");
            y += 40;
            bool ok = newName.Trim().Length >= 2;
            GUI.enabled = ok;
            bool enter = Event.current.type == EventType.KeyDown && Event.current.keyCode == KeyCode.Return;
            if (GUI.Button(new Rect(x, y, w / 2 - 6, 32), Loc.T("Vytvořit"), UIStyle.button) || (enter && ok))
            {
                var d = PlayerData.CreateNew(newName.Trim(), newJob, newGender);
                SaveSystem.Save(selected, d);
                Show(Screen2.CharSelect);
            }
            GUI.enabled = true;
            if (GUI.Button(new Rect(x + w / 2 + 6, y, w / 2 - 6, 32), Loc.T("Zrušit"), UIStyle.button)) Show(Screen2.CharSelect);
            if (Event.current.type == EventType.KeyDown && Event.current.keyCode == KeyCode.Escape) { Event.current.Use(); Show(Screen2.CharSelect); }
        }

        void Server()
        {
            var r = new Rect(20, 20, 460, 120);
            UIStyle.DropShadow(r);
            GUI.Box(r, GUIContent.none, UIStyle.panel);
            GUI.Label(new Rect(r.x + 14, r.y + 10, r.width - 28, 100), Loc.T("<b>Dedikovaný server Fuanoh</b>\n") + serverStatus, UIStyle.label);
        }
    }
}
