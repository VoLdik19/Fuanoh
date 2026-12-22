using System.Collections.Generic;
using UnityEngine;

namespace M2
{
    /// <summary>Herní UI (IMGUI) rozvržené podle Metin2: lišta HP/SP/EXP dole, rychlé sloty, minimapa, okna.</summary>
    public partial class GameUI : MonoBehaviour
    {
        public static GameUI I;
        public LocalPlayer player;

        public bool MouseOverUI { get; private set; }
        public bool ChatFocused { get; private set; }
        bool overNext;

        bool showInv, showChar, showSkills, showEsc, showHelp, showQuest;
        string chooserOpened;
        bool showSettings;
        Rect settingsRect = new Rect(0, 0, 400, 470);
        Npc shopNpc, dialogNpc, storeNpc;
        /// <summary>v0.21.0 (G2): NPC, se kterým hráč právě mluví / obchoduje (otočí se k němu).</summary>
        public Npc TalkingTo => dialogNpc ?? shopNpc ?? storeNpc ?? (showSmith ? smithNpc : null);
        Inventory storeInv;           // sklad u Skladníka (sdílený všemi postavami)
        int invTab, storeTab;         // otevřená stránka inventáře / skladu
        bool showSmith;
        ItemInstance smithItem;
        bool smithUseBless = false;
        string smithResult = ""; Color smithResultColor = Color.white; float smithResultT;

        Rect invRect, charRect, skillRect, shopRect, smithRect, dialogRect, storeRect;
        int draggingWindow = -1; Vector2 dragWinOffset;

        // drag & drop
        enum DragKind { None, Inv, Equip, Skill, Hotbar, Store }
        DragKind drag;
        InvEntry dragEntry, dragStore;
        int dragEquip, dragSkill, dragHotbar;

        // tooltip
        ItemInstance tipItem; int tipPrice; bool tipBuy;
        string tipText;

        // chat
        struct ChatLine { public string text; public Color color; public float time; }
        readonly List<ChatLine> chat = new List<ChatLine>();
        string chatInput = "";
        bool focusChatNext;

        float W, H;
        public System.Action OnLogout, OnQuit, OnMainMenu;

        // UI nepoužívá GUILayout ani GUI.Window – vypnutím layoutu odpadne jeden celý průchod OnGUI za snímek
        void Awake() { I = this; useGUILayout = false; }

        public void Bind(LocalPlayer p)
        {
            player = p;
            p.ch.OnMessage += (s, c) => AddChat(s, c);
            showComparePrompt = false; MaybeAskCompare();
            HelpOnStart();
            invRect = new Rect(0, 0, 190, 584);
            storeRect = new Rect(0, 0, 190, 400);
            charRect = new Rect(10, 70, 270, 392);   // v0.21.0: záložky Hodnoty / Statistiky
            skillRect = new Rect(260, 70, 360, 330);
            shopRect = new Rect(0, 90, 240, 330);
            smithRect = new Rect(0, 90, 250, 300);
            dialogRect = new Rect(0, 0, 400, 240);
            positioned = false;
            // v0.18.0 (U5): místo velké nápovědy při prvním vstupu úvodní tip (UpdateTips), nápověda je dál na klávese
        }
        bool positioned;

        public void AddChat(string text, Color c)
        {
            chat.Add(new ChatLine { text = text, color = c, time = Time.time });
            Debug.Log("[chat] " + text);
            if (chat.Count > 60) chat.RemoveAt(0);
        }

        public void TestClearChat() { chat.Clear(); }
        public void TestOpenInvOnly() { showInv = true; }
        public void TestShowChar(bool on) { showChar = on; }
        public void TestOpen() { showInv = true; showChar = true; showSkills = true; showHelp = false; }
        public void TestInvTab(int t) { invTab = t; }
        public void TestStorage(Npc n, int tab) { if (n == null) { storeNpc = null; return; } OpenStorage(n); storeTab = tab; }
        public void TestQuestLog(bool on) { showQuestLog = on; }
        public void TestEsc(bool on) { showEsc = on; }
        public void TestClose() { showInv = false; showChar = false; showSkills = false; showHelp = false; }

        static void WindowSound() => Sfx.Play(SfxId.WindowOpen, 0.5f);

        public void OpenNpc(Npc n)
        {
            if (n != null) WindowSound();
            dialogNpc = n; coinShopOpen = false; legendOpen = false; horseChange = false;
            changeConfirm = 0;
            shopNpc = null; showSmith = false;
            showQuest = false; questSel = null;
            if (n == null || player == null) return;
            player.OnTalkTo(n);
            var mk = Quests.MarkFor(n, player.ch);
            if (n.kind != NpcKind.Stablemaster && (mk == Quests.Mark.Available || mk == Quests.Mark.Ready)) showQuest = true;
        }

        void Update()
        {
            SettingsUI.TickConfirm();
            PostFX.Tick(Time.unscaledDeltaTime);
            if (player == null) { GameCursor.Set(GameCursor.Kind.Normal); return; }
            GameCursor.Tick(player);
            Outlines.Tick(PhotoMode.Active ? null : player);
            PhotoMode.Tick();
            { var err = SaveSystem.TakeError(); if (err != null) AddChat(err, new Color(1f, 0.5f, 0.4f)); }   // v0.28.0: ukládání na pozadí selhalo
            FriendsTick();
            { var at = GfxQuality.AutoTune(Time.unscaledDeltaTime); if (at != null) AddChat(at, UIStyle.goldC); }
            if (!ChatFocused && !Keybinds.Capturing)
            {
                if (Keybinds.Down(Act.Inventory)) { showInv = !showInv; WindowSound(); }
                if (Keybinds.Down(Act.Character)) { showChar = !showChar; WindowSound(); }
                if (Keybinds.Down(Act.Skills)) { showSkills = !showSkills; WindowSound(); }
                if (Keybinds.Down(Act.Help)) { showHelp = !showHelp; WindowSound(); }
                if (Keybinds.Down(Act.Quests)) { showQuestLog = !showQuestLog; WindowSound(); }
                if (Keybinds.Down(Act.Map)) { showBigMap = !showBigMap; WindowSound(); }
                if (Keybinds.Down(Act.PerfPanel)) ShowStats = !ShowStats;
                if (Keybinds.Down(Act.Photo)) PhotoMode.Toggle();   // v0.28.0 (K2)
                if (Keybinds.Down(Act.Screenshot)) PhotoMode.Shoot();
                if (Keybinds.Down(Act.Friends)) { showFriends = !showFriends; WindowSound(); }
                if (In.KeyDown(KeyCode.Escape) && Time.unscaledTime - chatClosedAt > 0.25f)
                {
                    if (PhotoMode.Active) PhotoMode.Exit();
                    else if (HudEdit) HudEdit = false;   // v0.27.0 (K9)
                    else if (drag != DragKind.None) drag = DragKind.None;
                    else if (Trade.Active) Trade.Cancel();
                    else if (dialogNpc != null || shopNpc != null || showSmith || storeNpc != null) { dialogNpc = null; shopNpc = null; showSmith = false; storeNpc = null; }
                    else if (showSettings) { showSettings = false; SettingsUI.ResetPending(); }
                    else if (showBigMap) showBigMap = false;
                    else if (showFriends) showFriends = false;
                    else if (showInv || showChar || showSkills || showHelp || showQuestLog) { showInv = showChar = showSkills = showHelp = showQuestLog = false; }
                    else showEsc = !showEsc;
                }
                // Enter, kterým se chat právě zavřel, ho nesmí hned znovu otevřít (IMGUI a Input System hlásí stisk v jiném snímku)
                if ((In.KeyDown(KeyCode.Return) || In.KeyDown(KeyCode.KeypadEnter)) && Time.unscaledTime - chatClosedAt > 0.25f) focusChatNext = true;
            }
            // zavřít obchod, když hráč odejde
            var near = shopNpc ?? dialogNpc;
            if (near != null && Vector3.Distance(near.transform.position, player.transform.position) > 6f) { shopNpc = null; dialogNpc = null; showSmith = false; }
            if (storeNpc != null && Vector3.Distance(storeNpc.transform.position, player.transform.position) > 6f) storeNpc = null;
            if (showSmith && (smithNpc == null || Vector3.Distance(smithNpc.transform.position, player.transform.position) > 6f)) showSmith = false;
        }

        // ---------- pomocné ----------
        void Mark(Rect r) { if (r.Contains(Event.current.mousePosition)) overNext = true; }

        int Click(Rect r)
        {
            var e = Event.current;
            if (e.type == EventType.MouseDown && r.Contains(e.mousePosition))
            {
                e.Use();
                if (DuplicateOfPickup(e)) return 0;
                return e.button == 0 ? 1 : e.button == 1 ? 2 : 0;
            }
            // přetažení se drženým tlačítkem: puštění nad jiným místem = položení (jako druhý klik)
            if (e.type == EventType.MouseUp && e.button == 0 && drag != DragKind.None && r.Contains(e.mousePosition) && DraggedAway(e))
            {
                e.Use();
                return 1;
            }
            return 0;
        }

        // ---- ochrana přetahování: na některých systémech (Linux/Wayland) přijde jedno kliknutí jako dvě události MouseDown
        // (nebo stisk i puštění), takže se předmět hned po zvednutí položil zpátky na stejné místo a nešel přesunout.
        Vector2 pickupPos; float pickupTime; DragKind lastDrag;
        void TrackDrag()
        {
            if (drag != DragKind.None && lastDrag == DragKind.None) { pickupPos = Event.current.mousePosition; pickupTime = Time.unscaledTime; }
            lastDrag = drag;
        }
        bool DuplicateOfPickup(Event e) => drag != DragKind.None && Time.unscaledTime - pickupTime < 0.3f && (MouseUI(e) - pickupPos).sqrMagnitude < 64f;
        bool DraggedAway(Event e) => (MouseUI(e) - pickupPos).sqrMagnitude > 144f;
        /// <summary>Poloha myši v jednotkách UI i uvnitř zmenšeného inventáře.</summary>
        Vector2 MouseUI(Event e) => invDrawing ? InvToUI(e.mousePosition) : e.mousePosition;
        bool invDrawing;
        public int TestDragState => (int)drag;
        public Rect TestHotbarRect(int i) => hotbarRects[i];
        public void TestCancelDrag() { drag = DragKind.None; }
        public Vector2 TestScreenUI => new Vector2(W, H);

        // ---------- v0.17.0: rozmístění oken bez překrývání HUD (minimapa, úkoly, chat, lišta) a jiných oken ----------
        readonly System.Collections.Generic.Dictionary<int, int> winSeen = new System.Collections.Generic.Dictionary<int, int>();
        readonly System.Collections.Generic.Dictionary<int, Rect> winRects = new System.Collections.Generic.Dictionary<int, Rect>();
        readonly System.Collections.Generic.HashSet<int> winMoved = new System.Collections.Generic.HashSet<int>();
        readonly System.Collections.Generic.List<Rect> layoutBlock = new System.Collections.Generic.List<Rect>();
        /// <summary>Okna, která se při otevření sama usadí na volné místo (ostatní mají vlastní polohu a jen se udrží na obrazovce).</summary>
        static bool AutoPlace(int id) => id == 1 || id == 2 || id == 4 || id == 5 || id == 11;
        /// <summary>Volný okraj kolem oken a prvků HUD (jednotky UI).</summary>
        public const float LayoutGap = 12f;
        const float MinimapBottom = 216f;
        /// <summary>Inventář je vždy vpravo dole. Když se mezi minimapu a lištu nevejde i s volným okrajem (720p, některá rozlišení),
        /// vykreslí se zmenšený (invScale), aby nic nezakrýval. invRect má polohu na obrazovce a nezmenšenou velikost.</summary>
        float invScale = 1f;
        public float TestInvScale => invScale;
        Rect InvVisual => new Rect(invRect.x, invRect.y, invRect.width * invScale, invRect.height * invScale);
        /// <summary>Bod v nezmenšených souřadnicích inventáře → bod na obrazovce (jednotky UI).</summary>
        public Vector2 InvToUI(Vector2 p) => invRect.position + (p - invRect.position) * invScale;
        void PlaceInventory()
        {
            float top = MinimapBottom + LayoutGap, bottom = H - 62 - LayoutGap;
            invScale = Mathf.Clamp((bottom - top) / invRect.height, 0.55f, 1f);
            invRect.x = W - invRect.width * invScale - LayoutGap;
            invRect.y = Mathf.Max(top, bottom - invRect.height * invScale);
        }
        public static bool SmartLayout = true;
        public static int LayoutPlaced;

        /// <summary>Plochy HUD, které okna nemají zakrývat.</summary>
        void HudZones(System.Collections.Generic.List<Rect> z)
        {
            z.Add(new Rect(W - 200, 0, 200, MinimapBottom));                                                   // minimapa (+ souřadnice pod ní)
            if (ShowStats) z.Add(new Rect(W - 380, 0, 180, 150));                                     // panel výkonu vlevo od minimapy
            float leftBottom = Mathf.Max(66f, trackerBottom) + 12f + (Social.InParty ? 40f + Social.partyIds.Count * 34f : 0f);
            z.Add(new Rect(0, 0, 350, leftBottom));                                                   // efekty, sledování úkolů, parta
            if (player != null && player.selected != null) z.Add(new Rect(W / 2 - 150, 0, 300, 62)); // cíl
            z.Add(new Rect(0, H - 62, W, 62));                                                        // spodní lišta
            z.Add(new Rect(0, H - 62 - 198, 440, 198));                                               // chat
        }

        /// <summary>Test: překrývají se otevřená okna navzájem nebo s HUD (minimapa, úkoly, chat, lišta)?</summary>
        public string TestLayout(out bool ok)
        {
            ok = true;
            var zones = new System.Collections.Generic.List<Rect>();
            HudZones(zones);
            var open = new System.Collections.Generic.List<(int, Rect)>();
            int f = Time.frameCount;
            foreach (var kv in winRects) if (winSeen.TryGetValue(kv.Key, out int seen) && seen >= f - 1) open.Add((kv.Key, kv.Value));
            var sb = new System.Text.StringBuilder("okna=" + open.Count + " (" + W.ToString("0") + "×" + H.ToString("0") + ")");
            for (int i = 0; i < open.Count; i++)
            {
                var r = open[i].Item2;
                sb.Append(" #" + open[i].Item1 + "@" + r.x.ToString("0") + "," + r.y.ToString("0"));
                var ri = new Rect(r.x - LayoutGap + 2, r.y - LayoutGap + 2, r.width + 2 * LayoutGap - 4, r.height + 2 * LayoutGap - 4);   // i s volným okrajem
                for (int j = i + 1; j < open.Count; j++) if (ri.Overlaps(open[j].Item2)) { ok = false; sb.Append(" [překryv s #" + open[j].Item1 + "]"); }
                for (int z = 0; z < zones.Count; z++) if (ri.Overlaps(zones[z])) { ok = false; sb.Append(" [zakrývá HUD " + z + "]"); }
            }
            return sb.ToString();
        }

        Vector2 PreferredSpot(int id, Rect r)
        {
            switch (id)
            {
                case 4: case 5: return new Vector2(invRect.x - r.width - LayoutGap, invRect.y);                           // obchod, kovář vlevo od inventáře
                case 1: return new Vector2(10, 120);                                                                // postava vlevo
                case 2: return new Vector2(showChar ? charRect.xMax + 10 : 10, 120);                               // dovednosti vedle postavy
                default: return new Vector2(W / 2 - r.width / 2, Mathf.Max(70, H / 2 - r.height / 2 - 40));       // ostatní uprostřed
            }
        }

        /// <summary>Nejbližší místo k preferovanému, kde okno nic nezakryje (HUD ani jiná otevřená okna); jinak to s nejmenším překryvem.</summary>
        Vector2 FindSpot(int id, Rect r)
        {
            layoutBlock.Clear();
            HudZones(layoutBlock);
            int f = Time.frameCount;
            foreach (var kv in winRects) if (kv.Key != id && winSeen.TryGetValue(kv.Key, out int seen) && seen >= f - 1) layoutBlock.Add(kv.Value);
            Vector2 pref = PreferredSpot(id, r);
            float maxX = Mathf.Max(8, W - r.width - 8), maxY = Mathf.Max(8, H - 66 - r.height);
            pref.x = Mathf.Clamp(pref.x, 8, maxX); pref.y = Mathf.Clamp(pref.y, 8, maxY);
            Vector2 best = pref; float bestScore = float.MaxValue;
            void Try(float x, float y)
            {
                var c = new Rect(x - LayoutGap, y - LayoutGap, r.width + 2 * LayoutGap, r.height + 2 * LayoutGap);
                float ov = 0f;
                foreach (var b in layoutBlock)
                {
                    float w = Mathf.Min(c.xMax, b.xMax) - Mathf.Max(c.xMin, b.xMin), h = Mathf.Min(c.yMax, b.yMax) - Mathf.Max(c.yMin, b.yMin);
                    if (w > 0 && h > 0) ov += w * h;
                }
                float d = (x - pref.x) * (x - pref.x) + (y - pref.y) * (y - pref.y);
                float score = ov > 0f ? 1e9f + ov * 100f + d : d;
                if (score < bestScore) { bestScore = score; best = new Vector2(x, y); }
            }
            Try(pref.x, pref.y);
            for (float y = 8; y <= maxY; y += 12) for (float x = 8; x <= maxX; x += 12) Try(x, y);
            Try(maxX, maxY); Try(8, maxY); Try(maxX, 8);
            return best;
        }

        Rect Window(ref Rect r, int id, string title, ref bool open)
        {
            {   // v0.17.0: při otevření volné místo, vždy celé na obrazovce
                int f = Time.frameCount;
                bool opened = !winSeen.TryGetValue(id, out int last) || last < f - 1;
                if (opened && SmartLayout && id == 3 && !winMoved.Contains(id)) { PlaceInventory(); r = invRect; }
                else if (opened && SmartLayout && AutoPlace(id) && !winMoved.Contains(id)) { r.position = FindSpot(id, r); LayoutPlaced++; }
                winSeen[id] = f;
                float sc = id == 3 ? invScale : 1f;
                r.x = Mathf.Clamp(r.x, 0, Mathf.Max(0, W - r.width * sc));
                r.y = Mathf.Clamp(r.y, 0, Mathf.Max(0, H - 62 - r.height * sc));
                winRects[id] = new Rect(r.x, r.y, r.width * sc, r.height * sc);
                GUI.color = new Color(1f, 1f, 1f, WindowAlpha(id, opened, r));   // v0.18.0 (U8)
            }
            // v0.12: stín pod oknem, titulní lišta s nadpisem a zlatou linkou s kosočtvercem, červené zavírací tlačítko
            UIStyle.DropShadow(r);
            GUI.Box(r, GUIContent.none, UIStyle.panel);
            Mark(r);
            if (Event.current.type == EventType.Repaint) GUI.Box(new Rect(r.x + 4, r.y + 4, r.width - 8, 21), GUIContent.none, UIStyle.titleBar);
            var titleR = new Rect(r.x, r.y + 4, r.width, 21);
            UIStyle.Shadow(titleR, title, UIStyle.title, UIStyle.goldC);
            UIStyle.Separator(new Rect(r.x + 10, r.y + 25, r.width - 20, 3), false);
            if (GUI.Button(new Rect(r.xMax - 24, r.y + 6, 17, 17), "×", UIStyle.buttonClose)) { open = false; Sfx.Play(SfxId.UiClose, 0.5f); }
            var e = Event.current;
            if (e.type == EventType.MouseDown && e.button == 0 && new Rect(r.x, r.y, r.width - 24, 24).Contains(e.mousePosition))
            {
                draggingWindow = id; dragWinOffset = e.mousePosition - r.position; e.Use();
            }
            if (draggingWindow == id)
            {
                if (e.type == EventType.MouseDrag)
                {
                    // zmenšený inventář: myš je v jeho nezmenšených souřadnicích (kolem levého horního rohu)
                    if (id == 3 && invScale < 1f) r.position += (e.mousePosition - r.position - dragWinOffset) * invScale;
                    else r.position = e.mousePosition - dragWinOffset;
                    e.Use();
                }
                if (e.rawType == EventType.MouseUp) { draggingWindow = -1; winMoved.Add(id); }   // ručně přesunuté okno už se samo nepřesouvá
            }
            return r;
        }

        void DrawItem(Rect r, ItemInstance it, bool arrow = false)
        {
            if (it == null || it.Def == null) return;
            if (arrow && Event.current.type == EventType.Repaint && SettingsUI.BetterArrow && IsBetter(it)) betterArrows.Add(r);
            var tex = Icons.Item(it.Def);
            GUI.DrawTexture(new Rect(r.x + 1, r.y + 1, r.width - 2, r.height - 2), tex, ScaleMode.ScaleToFit);
            if (it.count > 1) UIStyle.Shadow(new Rect(r.x, r.yMax - 15, r.width - 2, 14), it.count.ToString(), UIStyle.labelRight, Color.white);
            if (it.Def.IsEquip && it.plus > 0) UIStyle.Shadow(new Rect(r.x + 2, r.y, r.width, 14), "+" + it.plus, UIStyle.labelSmall, UIStyle.goldC);
            if (it.bonuses.Count > 0 && Event.current.type == EventType.Repaint)
            {
                UIStyle.DrawBorder(new Rect(r.x + 1, r.y + 1, r.width - 2, r.height - 2), BonusBlue);
                for (int k = 0; k < it.bonuses.Count && k < ItemInstance.MaxBonusesAncient; k++)
                {
                    var pip = new Rect(r.xMax - 6 - k * 5, r.yMax - 6, 4, 4);
                    UIStyle.Fill(new Rect(pip.x - 1, pip.y - 1, 6, 6), new Color(0, 0, 0, 0.7f));
                    UIStyle.Fill(pip, BonusBlue);
                }
            }
        }

        // ---------- v0.26.0 (K2): zelená šipka u předmětu lepšího než nasazený ----------
        readonly System.Collections.Generic.List<Rect> betterArrows = new System.Collections.Generic.List<Rect>();
        readonly System.Collections.Generic.Dictionary<string, ItemInstance> shopSample = new System.Collections.Generic.Dictionary<string, ItemInstance>();

        /// <summary>Hrubá síla předmětu: útok zbraně / obrana + základní bonus + polovina náhodných bonusů.</summary>
        static float ItemScore(ItemInstance x)
        {
            var d = x?.Def;
            if (d == null) return 0f;
            float s = d.type == ItemType.Weapon ? (x.AtkMin + x.AtkMax) / 2f : d.def > 0 ? x.DefValue : 0f;
            if (d.baseBonus != BonusType.None) s += x.BaseBonusValue;
            foreach (var b in x.bonuses) s += b.value * 0.5f;
            return s;
        }

        /// <summary>Předmět, který postava může nosit hned teď a je silnější než to, co má v daném slotu.</summary>
        public bool IsBetter(ItemInstance it)
        {
            var d = it.Def;
            if (d == null || !d.IsEquip || player == null || player.ch == null) return false;
            var pd = player.ch.data;
            if (d.level > pd.level || !d.AllowsJob(pd.job)) return false;
            int slot = (int)d.Slot;
            if (slot < 0 || slot >= pd.equipment.Length) return false;
            var cur = pd.equipment[slot];
            if (cur == it) return false;
            return ItemScore(it) > ItemScore(cur) + 0.01f;
        }

        ItemInstance ShopSample(ItemDef d)
        {
            if (!shopSample.TryGetValue(d.id, out var it)) shopSample[d.id] = it = new ItemInstance(d.id);
            return it;
        }

        /// <summary>Šipky se kreslí až nad ikonami (po celé mřížce), aby je nepřekryl vyšší předmět.</summary>
        void FlushBetterArrows()
        {
            foreach (var r in betterArrows)
            {
                float x = r.xMax - 11, y = r.y + 2;
                var g = new Color(0.35f, 1f, 0.35f);
                UIStyle.Fill(new Rect(x - 1, y - 1, 11, 12), new Color(0f, 0f, 0f, 0.55f));
                UIStyle.Fill(new Rect(x + 4, y, 1, 1), g);
                UIStyle.Fill(new Rect(x + 3, y + 1, 3, 1), g);
                UIStyle.Fill(new Rect(x + 2, y + 2, 5, 1), g);
                UIStyle.Fill(new Rect(x + 1, y + 3, 7, 1), g);
                UIStyle.Fill(new Rect(x, y + 4, 9, 1), g);
                UIStyle.Fill(new Rect(x + 3, y + 5, 3, 5), g);
            }
            betterArrows.Clear();
        }
        public int TestBetterCount(bool shop)
        {
            int n = 0;
            if (shop && shopNpc != null) { foreach (var id in shopNpc.shopItems) { var d = DB.Item(id); if (d != null && IsBetter(ShopSample(d))) n++; } }
            else foreach (var e in player.ch.data.inventory) if (IsBetter(e.item)) n++;
            return n;
        }

        /// <summary>Barva rámečku předmětů s bonusy (stejná jako barva bonusů v popisku).</summary>
        public static readonly Color BonusBlue = new Color(0.45f, 0.75f, 1f, 0.95f);

        void Tip(ItemInstance it, int price = 0, bool buy = false)
        {
            tipItem = it; tipPrice = price; tipBuy = buy;
        }

        // ---------- OnGUI ----------
        /// <summary>Testy: umělé události myši (souřadnice v jednotkách UI), zpracují se po jedné za snímek.</summary>
        public readonly System.Collections.Generic.Queue<(EventType type, Vector2 pos)> testEvents = new System.Collections.Generic.Queue<(EventType, Vector2)>();

        void OnGUI()
        {
            GUIPass(null);
            if (testEvents.Count > 0 && Event.current.type == EventType.Repaint)
            {
                var saved = new Event(Event.current);
                var (t, pos) = testEvents.Dequeue();
                try { var ev = new Event(saved) { type = t, button = 0, clickCount = 1 };
                if (t == EventType.KeyDown) { ev.keyCode = testKey; ev.character = '\0'; } GUIPass(ev, pos); } finally { Event.current = saved; }
            }
        }

        // testovací události: poloha myši se u nich po kreslení některých prvků (scroll view chatu) vynuluje – nastaví se znovu před okny
        bool fakeActive; Vector2 fakePosUI;
        void FakePos() { if (fakeActive && Event.current.type != EventType.Used) Event.current.mousePosition = fakePosUI; }

        // měření částí UI pro test výkonu (GameUI.ProfOn): čas v tikách Stopwatch, ProfCalls = počet průchodů OnGUI
        public static bool ProfOn;
        public static readonly long[] Prof = new long[20];
        public static long ProfCalls, ProfTotal;
        public static readonly string[] ProfNames = { "WorldLabels", "Taskbar", "Chat", "Minimap", "Target", "Buffs", "PartyPanel", "QuestBanner", "DuelBanner", "MountButton" , "wl.mobs", "wl.npcs", "wl.quest", "wl.portals", "wl.players", "wl.drops", "wl.numbers" };
        static readonly System.Diagnostics.Stopwatch profSw = System.Diagnostics.Stopwatch.StartNew();

        void GUIPass(Event fake, Vector2 fakePos = default)
        {
            long pt0 = ProfOn ? profSw.ElapsedTicks : 0;
            try { GUIPassInner(fake, fakePos); }
            finally { if (ProfOn) { ProfCalls++; ProfTotal += profSw.ElapsedTicks - pt0; } }
        }

        float lastGuiScale = -1f;
        int lastScreenW, lastScreenH;

        // v0.12.4: slot rychlé lišty puštěný kamkoliv mimo lištu (do světa i na okno) se vyprázdní
        readonly Rect[] hotbarRects = new Rect[8];
        void HotbarDropOutside()
        {
            var e = Event.current;
            if (drag != DragKind.Hotbar || e.button != 0) return;
            bool drop = (e.type == EventType.MouseDown && !DuplicateOfPickup(e)) || (e.type == EventType.MouseUp && DraggedAway(e));
            if (!drop) return;
            var hbo = HudOffset(HudBar);   // v0.27.0: lišta může být posunutá
            foreach (var hr in hotbarRects) if (new Rect(hr.position + hbo, hr.size).Contains(e.mousePosition)) return;   // na jiný slot = prohození (řeší lišta)
            if (dragHotbar >= 0 && dragHotbar < player.ch.data.hotbar.Length) player.ch.data.hotbar[dragHotbar] = null;
            drag = DragKind.None;
            e.Use();
        }
        void GUIPassInner(Event fake, Vector2 fakePos)
        {
            if (player == null) return;
            UIStyle.Init();
            float scale = SettingsUI.GuiScale;
            UIStyle.Scale = scale;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            fakeActive = fake != null; fakePosUI = fakePos;
            if (fake != null) { Event.current = fake; Event.current.mousePosition = fakePos; }
            W = Screen.width / scale; H = Screen.height / scale;
            if (PhotoMode.Active)   // v0.28.0 (K2): celé UI pryč
            {
                if (player.IsDead) PhotoMode.Exit();   // tlačítka po smrti musí být vidět
                overNext = false; MouseOverUI = false;
                PhotoMode.DrawHint(W, H);
                return;
            }
            if (!Mathf.Approximately(scale, lastGuiScale) || Screen.width != lastScreenW || Screen.height != lastScreenH)
            { lastGuiScale = scale; lastScreenW = Screen.width; lastScreenH = Screen.height; positioned = false; winMoved.Clear(); winSeen.Clear(); }   // změna velikosti UI = okna znovu na výchozí místa
            if (!positioned)
            {
                positioned = true;
                PlaceInventory();
                shopRect.x = invRect.x - shopRect.width - 10;
                smithRect.x = invRect.x - smithRect.width - 10;
                dialogRect.x = W / 2 - dialogRect.width / 2; dialogRect.y = H / 2 - dialogRect.height / 2 - 60;
            }
            ClickSoundBegin();   // v0.18.0 (U9)
            HotbarDropOutside();
            if (Event.current.type == EventType.Repaint) { tipItem = null; tipText = null; }   // bez GUILayout (useGUILayout = false) není událost Layout
            TrackDrag();

            { long t0 = ProfOn ? profSw.ElapsedTicks : 0; DrawWorldLabels(); if (ProfOn) Prof[0] += profSw.ElapsedTicks - t0; }
            if (Event.current.type == EventType.Repaint && player.cam != null) SoundCues.Draw(player.cam.cam, W, H);   // v0.25.1 (D4)
            { long t0 = ProfOn ? profSw.ElapsedTicks : 0; HudBegin(HudBar); DrawTaskbar(); HudEnd(); if (ProfOn) Prof[1] += profSw.ElapsedTicks - t0; }
            { long t0 = ProfOn ? profSw.ElapsedTicks : 0; HudBegin(HudChat); DrawChat(); HudEnd(); if (ProfOn) Prof[2] += profSw.ElapsedTicks - t0; }
            { long t0 = ProfOn ? profSw.ElapsedTicks : 0; HudBegin(HudMinimap); DrawMinimapCached(); HudEnd(); if (ProfOn) Prof[3] += profSw.ElapsedTicks - t0; }
            { long t0 = ProfOn ? profSw.ElapsedTicks : 0; DrawTarget(); if (ProfOn) Prof[4] += profSw.ElapsedTicks - t0; }
            { long t0 = ProfOn ? profSw.ElapsedTicks : 0; DrawBuffs(); if (ProfOn) Prof[5] += profSw.ElapsedTicks - t0; }
            { long t0 = ProfOn ? profSw.ElapsedTicks : 0; DrawPartyPanel(); if (ProfOn) Prof[6] += profSw.ElapsedTicks - t0; }
            { long t0 = ProfOn ? profSw.ElapsedTicks : 0; DrawQuestBanner(); if (ProfOn) Prof[7] += profSw.ElapsedTicks - t0; }
            { long t0 = ProfOn ? profSw.ElapsedTicks : 0; DrawDuelBanner(); if (ProfOn) Prof[8] += profSw.ElapsedTicks - t0; }
            { long t0 = ProfOn ? profSw.ElapsedTicks : 0; DrawMountButton(); if (ProfOn) Prof[9] += profSw.ElapsedTicks - t0; }
            DrawStats();
            DrawLifeSkills();   // v0.24.0
            if (showChar) { charBody ??= DrawCharWindow; Cached(charCache, 1, charRect, CharKey(), charBody); }   // v0.27.0 (O4)
            // použitá kniha / drahokam otevře okno dovedností; zavřením okna se výběr zruší
            if (player != null)
            {
                if (player.ch.chooseSkillItem != null && chooserOpened != player.ch.chooseSkillItem) { showSkills = true; chooserOpened = player.ch.chooseSkillItem; }
                if (player.ch.chooseSkillItem == null) chooserOpened = null;
                else if (!showSkills) player.ch.chooseSkillItem = chooserOpened = null;
            }
            if (showSkills) DrawSkillWindow();
            FakePos();
            if (showInv) { invBody ??= DrawInventory; Cached(invCache, 3, InvVisual, InvKey(), invBody); }
            DrawTrade();
            if (storeNpc != null) { storeBody ??= DrawStorage; Cached(storeCache, 7, storeRect, StoreKey(), storeBody); }
            if (shopNpc != null) DrawShop();
            FakePos();
            if (showSmith) DrawSmith();
            if (dialogNpc != null) DrawDialog();
            if (showHelp) DrawHelp();
            if (showQuestLog) DrawQuestLog();
            if (showBigMap) DrawBigMap();
            if (showComparePrompt) DrawComparePrompt();
            DrawFocusChooser();   // v0.25.0 (E5)
            if (player.IsDead) DrawDeath();
            if (showEsc) DrawEsc();
            if (showSettings) DrawSettings();
            GUI.color = Color.white;   // v0.18.0 (U8): průhlednost otevíraného okna nepřenášet dál
            DrawFriends();
            DrawPlayerMenu();
            DrawInvitePrompt();
            DrawLootRolls();   // v0.28.0 (M3)
            DrawTempleAsk();
            UpdateTips();
            DrawTip();
            DrawMineTimer();
            DrawBigBanner();
            DrawDragged();
            ShopDragTick();
            if (CameraRig.Rotating)
            {
                // ikona otáčení kamerou na místě, kde je zamčený kurzor
                var rp = CameraRig.RotateCursorPos;
                var gp = new Vector2(rp.x / UIStyle.Scale, (Screen.height - rp.y) / UIStyle.Scale);
                GUI.DrawTexture(new Rect(gp.x - 16 / UIStyle.Scale, gp.y - 16 / UIStyle.Scale, 32 / UIStyle.Scale, 32 / UIStyle.Scale), GameCursor.Tex(GameCursor.Kind.Rotate));
            }
            if (testTipItem != null) { tipItem = testTipItem; tipPrice = 0; tipBuy = false; }
            DrawHudEditor();   // v0.27.0 (K9)
            DrawTooltip();
            DrawFade();
            ClickSoundEnd();

            // klik mimo UI při přetahování: předmět z inventáře se vyhodí na zem, jinak se přetahování zruší
            FakePos();
            var e = Event.current;
            bool outsideUp = e.type == EventType.MouseUp && e.button == 0 && drag != DragKind.None && !overNext && DraggedAway(e);
            if (drag != DragKind.None && (e.type == EventType.MouseDown || outsideUp) && !overNext)
            {
                if (e.type == EventType.MouseDown && DuplicateOfPickup(e)) e.Use();
                else
                {
                    if (drag == DragKind.Inv && dragEntry != null && e.button == 0) player.DropItem(dragEntry);
                    drag = DragKind.None; e.Use();
                }
            }
            TrackDrag();
            if (e.type == EventType.Repaint)
            {
                MouseOverUI = overNext || drag != DragKind.None || draggingWindow >= 0;
                overNext = false;
            }
        }

        // ---------- Jmenovky a čísla ve světě ----------
        void DrawWorldLabels()
        {
            if (Event.current.type != EventType.Repaint) return;   // jen kreslení, žádné ovládání – ostatní události (Layout, myš) přeskočit
            var cam = player.cam.cam;
            if (cam == null) return;
            var w = World.I;
            bool alt = AltNames;
            // monstra
            long wl = ProfOn ? profSw.ElapsedTicks : 0;
            Vector3 pp = player.transform.position;
            float maxShow = alt ? Mathf.Max(AltRange, 40f) : 40f;
            var hov = player.hovered; var sel = player.selected;
            if (hov != null && !w.nearCam.Contains(hov)) w.nearCam.Add(hov);
            if (sel != null && !w.nearCam.Contains(sel)) w.nearCam.Add(sel);
            foreach (var m in w.nearCam)
            {
                if (m == null || m.dead) continue;
                Vector3 mp = m.transform.position;
                float d2 = (mp.x - pp.x) * (mp.x - pp.x) + (mp.z - pp.z) * (mp.z - pp.z);
                if (d2 > maxShow * maxShow && !ReferenceEquals(m, hov) && !ReferenceEquals(m, sel)) continue;   // rychlé vyřazení vzdálených
                float d = Vector3.Distance(mp, pp);
                bool isTarget = m == player.hovered || m == player.selected;
                bool show = isTarget || (m.HP01 < 1f && d < 25f) || (m.def.isBoss && d < 40f) || (m.def.isMetin && d < 35f) || (alt && d < AltRange);
                if (!show) continue;
                float h = m.def.isMetin ? 5.2f : 1.9f * m.def.scale + 0.3f;
                if (!WorldToGui(cam, m.transform.position + Vector3.up * h, out Vector2 sp)) continue;
                // v0.25.1 (D3): „jen u cíle“ – ostatní monstra bez jména (lišta HP zůstává)
                if (isTarget || alt || !SettingsUI.MobNamesTargetOnly)
                {
                    Color nc = LevelColor(m.def.level);
                    string txt = "Lv." + m.def.level + " " + m.def.name;
                    Tag(new Rect(sp.x - 100, sp.y - 26 - TagLift, 200, 18), txt, UIStyle.nameTag, m.def.isBoss ? new Color(1f, 0.4f, 0.3f) : nc);
                }
                if (m.HP01 < 1f || m == player.selected)
                {
                    var br = new Rect(sp.x - 30, sp.y - 8, 60, 6);
                    UIStyle.Bar(br, m.HP01, UIStyle.hpTex, null);
                }
            }
            if (ProfOn) { long tn = profSw.ElapsedTicks; Prof[10] += tn - wl; wl = tn; }
            // NPC
            foreach (var n in w.npcs)
            {
                if (n == null) continue;
                if (Vector3.Distance(n.transform.position, player.transform.position) > (alt ? AltRange + 15f : 30f)) continue;
                if (!WorldToGui(cam, n.transform.position + Vector3.up * 2.3f, out Vector2 sp)) continue;
                Tag(new Rect(sp.x - 100, sp.y - 18 - TagLift, 200, 18), n.npcName, UIStyle.nameTag, new Color(0.6f, 0.9f, 1f));
            }
            // v0.27.0: jména koní ve výběhu (vybraný vzhled zlatě)
            foreach (var (ht, look) in VillageBuilder.PaddockHorses)
            {
                if (ht == null || (ht.position - pp).sqrMagnitude > 22f * 22f) continue;
                if (!WorldToGui(cam, ht.position + Vector3.up * 2.4f, out Vector2 sp)) continue;
                bool mine = player.ch.data.horsePicked && player.ch.data.horseLook == look;
                Tag(new Rect(sp.x - 100, sp.y - 18 - TagLift, 200, 18), Loc.T(HumanoidRig.HorseLookNames[look]), UIStyle.nameTag, mine ? UIStyle.goldC : new Color(0.85f, 0.8f, 0.7f));
            }
            if (ProfOn) { long tn = profSw.ElapsedTicks; Prof[11] += tn - wl; wl = tn; }
            DrawQuestMarkers(cam);
            UpdateNav();
            DrawNavArrow(cam);
            if (ProfOn) { long tn = profSw.ElapsedTicks; Prof[12] += tn - wl; wl = tn; }
            // portály
            foreach (var po in Portal.All)
            {
                if (po == null || Vector3.Distance(po.transform.position, player.transform.position) > 40f) continue;
                if (!WorldToGui(cam, po.transform.position + Vector3.up * 5.4f, out Vector2 sp)) continue;
                Tag(new Rect(sp.x - 120, sp.y - 18 - TagLift, 240, 18), po.label, UIStyle.nameTag, new Color(0.55f, 0.85f, 1f));
            }
            if (ProfOn) { long tn = profSw.ElapsedTicks; Prof[13] += tn - wl; wl = tn; }
            // hráči
            LastPlayerLabels = 0;
            var myMap = WorldMap.At(pp);
            foreach (var a in w.avatars)
            {
                if (a == null || (a != player && WorldMap.At(a.transform.position) != myMap)) continue;   // v0.29.1: hráč na jiné mapě nemá jméno ani lištu HP vidět přes půl světa
                LastPlayerLabels++;
                if (!WorldToGui(cam, a.transform.position + Vector3.up * 2.3f, out Vector2 sp)) continue;
                Color c = a == player ? new Color(0.85f, 1f, 0.6f) : a.playerId == Social.duelWith ? new Color(1f, 0.35f, 0.3f)
                    : Social.InPartyWith(a.playerId) ? new Color(0.55f, 0.85f, 1f) : new Color(1f, 1f, 1f);
                string tag = "Lv." + a.level + " " + a.playerName + (a != player && a.playerId == Social.duelWith ? "  [PvP]" : "");
                Tag(new Rect(sp.x - 100, sp.y - 18 - TagLift, 200, 18), tag, UIStyle.nameTag, c);
                if (a != player)
                    UIStyle.Bar(new Rect(sp.x - 25, sp.y, 50, 5), a.HP01, UIStyle.hpTex, null);
            }
            if (ProfOn) { long tn = profSw.ElapsedTicks; Prof[14] += tn - wl; wl = tn; }
            // předměty na zemi
            foreach (var g in w.drops.Values)
            {
                if (g == null) continue;
                if (Vector3.Distance(g.transform.position, player.transform.position) > 18f) continue;
                if (!WorldToGui(cam, g.transform.position + Vector3.up * 0.6f, out Vector2 sp)) continue;
                var c = g.LabelColor;
                if (!g.CanPick(player.playerId)) c = new Color(0.6f, 0.6f, 0.6f);
                var r = new Rect(sp.x - 90, sp.y - 9, 180, 18);
                Tag(r, g.Label, UIStyle.labelCenter, c);
            }
            if (ProfOn) { long tn = profSw.ElapsedTicks; Prof[15] += tn - wl; wl = tn; }
            // čísla zranění
            Vector3 camPos = cam.transform.position;
            foreach (var n in FX.numbers)
            {
                if ((n.pos - camPos).sqrMagnitude > 45f * 45f) continue;   // v0.12.1: daleká čísla nejsou čitelná
                if (!WorldToGui(cam, n.pos, out Vector2 sp)) continue;
                var c = n.color; c.a = Mathf.Clamp01(1.3f - n.t);
                // styl pro každou velikost zvlášť (sudé velikosti) – změna fontSize sdíleného stylu je drahá
                int size = 2 * Mathf.RoundToInt(9 * n.scale * SettingsUI.NumberScale * (n.t < 0.1f ? 1.4f : 1f));   // v0.25.1 (D3)
                if (!BatchNumbers)
                {
                    if (!numberStyles.TryGetValue(size, out var st)) numberStyles[size] = st = new GUIStyle(UIStyle.number) { fontSize = size };
                    UIStyle.Shadow(new Rect(sp.x - 60, sp.y - 15, 120, 30), n.text, st, c);
                }
                else if (Event.current.type == EventType.Repaint) TextBatch.Add(sp, n.text, c, size);   // v0.15.0 (O3): jedno vykreslení pro všechna čísla
            }
            if (Event.current.type == EventType.Repaint) TextBatch.Flush(UIStyle.number);
            if (ProfOn) Prof[16] += profSw.ElapsedTicks - wl;
        }

        /// <summary>Kolik hráčů na této mapě mělo nárok na jmenovku (testy).</summary>
        public int LastPlayerLabels { get; private set; }

        /// <summary>v0.17.0 (O5): jmenovka – dávkou přes TextBatch (střed obdélníku), s -noopt postaru přes GUI.Label.</summary>
        static void Tag(Rect r, string text, GUIStyle style, Color c)
        {
            // v0.25.1 (D3): jmenovky (styl nameTag) ve vlastní velikosti nezávisle na velikosti UI
            float k = ReferenceEquals(style, UIStyle.nameTag) ? SettingsUI.NameTagScale : 1f;
            if (BatchNumbers) TextBatch.Add(r.center, text, c, style, k);
            else UIStyle.Shadow(r, text, style, c);
        }

        /// <summary>Větší jmenovka se zvedne, aby nepřekrývala lištu HP pod sebou.</summary>
        static float TagLift => (SettingsUI.NameTagScale - 1f) * 9f;

        readonly System.Collections.Generic.Dictionary<int, GUIStyle> numberStyles = new System.Collections.Generic.Dictionary<int, GUIStyle>();

        Color LevelColor(int mobLevel)
        {
            int d = mobLevel - player.ch.data.level;
            if (SettingsUI.ColorBlind)
            {
                // paleta bez rozlišování červené a zelené: fialová – oranžová – bílá – modrá – šedá
                if (d >= 6) return new Color(0.85f, 0.45f, 1f);
                if (d >= 3) return new Color(1f, 0.62f, 0.1f);
                if (d >= -3) return new Color(1f, 1f, 0.9f);
                if (d >= -9) return new Color(0.4f, 0.75f, 1f);
                return new Color(0.65f, 0.65f, 0.65f);
            }
            if (d >= 6) return new Color(1f, 0.3f, 0.25f);
            if (d >= 3) return new Color(1f, 0.65f, 0.3f);
            if (d >= -3) return new Color(1f, 1f, 0.85f);
            if (d >= -9) return new Color(0.6f, 1f, 0.6f);
            return new Color(0.65f, 0.65f, 0.65f);
        }

        bool WorldToGui(Camera cam, Vector3 wp, out Vector2 gp)
        {
            Vector3 s = cam.WorldToScreenPoint(wp);
            gp = Vector2.zero;
            if (s.z <= 0.1f) return false;
            float sc = UIStyle.Scale;
            gp = new Vector2(s.x / sc, (Screen.height - s.y) / sc);
            return gp.x > -100 && gp.x < W + 100 && gp.y > -50 && gp.y < H + 50;
        }

        // ---------- Spodní lišta ----------
        // v0.15.0 (O4): statická část spodní lišty (podklad, linky, rámečky slotů, klávesy, prázdné kuličky EXP) se kreslí jednou
        // do textury velikosti obrazovky a pak se jen přikreslí; přestaví se při změně rozlišení, zvětšení UI, jazyka nebo kláves.
        RenderTexture barRT;
        string barKey, barKeyNames;
        float barKeyT;
        public static bool BarCache = true, BatchNumbers = true;

        void BarStatic(Rect bar, float ex, float qx, float rx, float by)
        {
            void VSep(float sx)
            {
                UIStyle.Fill(new Rect(sx, bar.y + 10, 1, bar.height - 18), new Color(0f, 0f, 0f, 0.55f));
                UIStyle.Fill(new Rect(sx + 1, bar.y + 10, 1, bar.height - 18), new Color(UIStyle.goldDim.r, UIStyle.goldDim.g, UIStyle.goldDim.b, 0.6f));
            }
            GUI.Box(new Rect(-6, bar.y, W + 12, bar.height + 8), GUIContent.none, UIStyle.panel);
            UIStyle.Separator(new Rect(0, bar.y - 1, W, 3));
            VSep(ex - 9); VSep(qx - 7); VSep(qx + 8 * 38 + 8 + 4); VSep(rx - 88);
            for (int i = 0; i < 4; i++) GUI.DrawTexture(new Rect(ex + i * 30, by + 4, 26, 26), UIStyle.ballEmpty);
            for (int i = 0; i < 8; i++)
            {
                var r = new Rect(qx + i * 38 + (i >= 4 ? 8 : 0), by, 36, 36);
                GUI.Box(r, GUIContent.none, UIStyle.slot);
                UIStyle.Shadow(new Rect(r.x + 2, r.y, 34, 12), Keybinds.Name(Act.Slot1 + i), UIStyle.labelSmall, new Color(0.8f, 0.8f, 0.7f));
            }
        }

        /// <summary>true = statická vrstva je v textuře (nekreslit ji znovu).</summary>
        bool BarCached(Rect bar, float ex, float qx, float rx, float by)
        {
            if (!BarCache || Event.current.type != EventType.Repaint) return BarCache && barRT != null && barKey != null;
            if (Time.unscaledTime > barKeyT || barKeyNames == null)
            {
                barKeyT = Time.unscaledTime + 1f;
                var sb = new System.Text.StringBuilder();
                for (int i = 0; i < 8; i++) sb.Append(Keybinds.Name(Act.Slot1 + i)).Append('|');
                barKeyNames = sb.ToString();
            }
            string key = Screen.width + "x" + Screen.height + "@" + UIStyle.Scale + (Loc.English ? "en" : "cz") + barKeyNames;
            if (barRT == null || key != barKey || !barRT.IsCreated())
            {
                if (barRT == null || barRT.width != Screen.width || barRT.height != Screen.height)
                {
                    if (barRT != null) barRT.Release();
                    barRT = new RenderTexture(Screen.width, Screen.height, 0, RenderTextureFormat.ARGB32) { name = "TaskbarCache" };
                }
                var prev = RenderTexture.active;
                RenderTexture.active = barRT;
                GL.Clear(true, true, new Color(0, 0, 0, 0));
                var gm = GUI.matrix; GUI.matrix = hudSaved;   // v0.27.0 (K9): do textury bez posunu lišty (posune se až při kreslení textury)
                BarStatic(bar, ex, qx, rx, by);
                GUI.matrix = gm;
                RenderTexture.active = prev;
                barKey = key;
            }
            GUI.DrawTexture(new Rect(0, 0, W, H), barRT, ScaleMode.StretchToFill, true);
            return true;
        }

        int expLevel = -1; long expExp = -1; float expFrac, expNext; string expLabel = "";

        void DrawTaskbar()
        {
            var ch = player.ch;
            var bar = new Rect(0, H - 62, W, 62);
            // v0.12: lišta přes celou šířku, nahoře zlatá linka s kosočtvercem, oddíly oddělené svislými linkami
            float bx0 = 12, by0 = H - 54, ex0 = bx0 + 226, qx0 = ex0 + 132, rx0 = W - 4 * 80 - 10;
            bool cached = BarCached(bar, ex0, qx0, rx0, by0);
            if (!cached && Event.current.type == EventType.Repaint) BarStatic(bar, ex0, qx0, rx0, by0);
            Mark(bar);
            // HP/SP
            float bx = 12, by = H - 54;
            UIStyle.Bar(new Rect(bx, by, 210, 20), ch.hp / Mathf.Max(1, ch.stats.maxHP), UIStyle.hpTex, Mathf.CeilToInt(ch.hp) + " / " + ch.stats.maxHP);
            UIStyle.Bar(new Rect(bx, by + 24, 210, 18), ch.sp / Mathf.Max(1, ch.stats.maxSP), UIStyle.spTex, Mathf.FloorToInt(ch.sp) + " / " + ch.stats.maxSP);
            // EXP kuličky
            float ex = bx + 226;
            // EXP se přepočítá jen při změně levelu, když je myš nad kuličkami, nebo jednou za 2 s (ne při každé GUI události)
            var expArea = new Rect(ex, by, 120, 48);
            bool expHover = expArea.Contains(Event.current.mousePosition);
            if (expLevel != ch.data.level || expHover || Time.unscaledTime >= expNext)
            {
                expNext = Time.unscaledTime + 2f;
                if (expLevel != ch.data.level || expExp != ch.data.exp)
                {
                    expLevel = ch.data.level; expExp = ch.data.exp;
                    long need = ch.ExpNeeded;
                    expFrac = need > 0 ? Mathf.Clamp01(ch.data.exp / (float)need) : 0f;
                    expLabel = "Lv. " + expLevel + "  " + (expFrac * 100f).ToString("0.0") + " %";
                }
            }
            float frac = expFrac;
            for (int i = 0; i < 4; i++)
            {
                var r = new Rect(ex + i * 30, by + 4, 26, 26);
                float f = Mathf.Clamp01(frac * 4f - i);
                if (f > 0f)
                {
                    float hh = r.height * f;
                    GUI.DrawTextureWithTexCoords(new Rect(r.x, r.yMax - hh, r.width, hh), UIStyle.ballFull, new Rect(0, 0, 1, f));
                }
            }
            UIStyle.Shadow(new Rect(ex, by + 30, 120, 16), expLabel, UIStyle.labelCenter, UIStyle.goldC);
            if (expHover) tipText = ch.data.exp.ToString("N0") + " / " + ch.ExpNeeded.ToString("N0") + " EXP";
            // rychlé sloty
            float qx = ex + 132;
            for (int i = 0; i < 8; i++)
            {
                hotbarRects[i] = new Rect(qx + i * 38 + (i >= 4 ? 8 : 0), by, 36, 36);
                var r = new Rect(qx + i * 38 + (i >= 4 ? 8 : 0), by, 36, 36);
                var h = ch.data.hotbar[i];
                if (h != null && h.kind == 1)
                {
                    GUI.DrawTexture(new Rect(r.x + 2, r.y + 2, 32, 32), Icons.Skill((SkillId)h.skill));
                    float cd = player.skillCd[h.skill];
                    if (cd > 0f)
                    {
                        float k = cd / DB.Skills[h.skill].cooldown;
                        UIStyle.Fill(new Rect(r.x + 2, r.y + 2, 32, 32 * k), new Color(0, 0, 0, 0.65f));
                        UIStyle.Shadow(r, Mathf.CeilToInt(cd).ToString(), UIStyle.labelCenter, Color.white);
                    }
                    if (r.Contains(Event.current.mousePosition)) tipText = DB.Skills[h.skill].name;
                }
                else if (h != null && h.kind == 2)
                {
                    var def = DB.Item(h.itemId);
                    if (def != null)
                    {
                        GUI.DrawTexture(new Rect(r.x + 2, r.y + 2, 32, 32), Icons.Item(def), ScaleMode.ScaleToFit);
                        int cnt = ch.inv.Count(def.id);
                        UIStyle.Shadow(new Rect(r.x, r.yMax - 15, r.width - 3, 14), cnt.ToString(), UIStyle.labelRight, cnt > 0 ? Color.white : Color.red);
                        if (r.Contains(Event.current.mousePosition)) tipText = def.name;
                    }
                }
                int c = Click(r);
                if (c == 1)
                {
                    if (drag == DragKind.Skill) { ch.data.hotbar[i] = new HotbarEntry { kind = 1, skill = dragSkill }; drag = DragKind.None; }
                    else if (drag == DragKind.Inv && dragEntry != null) { ch.data.hotbar[i] = new HotbarEntry { kind = 2, itemId = dragEntry.item.id }; drag = DragKind.None; }
                    else if (drag == DragKind.Hotbar) { var t = ch.data.hotbar[i]; ch.data.hotbar[i] = ch.data.hotbar[dragHotbar]; ch.data.hotbar[dragHotbar] = t; drag = DragKind.None; }
                    else if (h != null && h.kind != 0) { drag = DragKind.Hotbar; dragHotbar = i; }
                }
                else if (c == 2)
                {
                    if (Event.current.shift) ch.data.hotbar[i] = null;
                    else player.UseHotbar(i);
                }
            }
            // tlačítka
            float rx = W - 4 * 80 - 10;
            if (GUI.Button(new Rect(rx - 80, by + 4, 76, 30), Loc.T("Úkoly"), UIStyle.button)) showQuestLog = !showQuestLog;
            if (GUI.Button(new Rect(rx, by + 4, 76, 30), Loc.T("Postava"), UIStyle.button)) showChar = !showChar;
            if (GUI.Button(new Rect(rx + 80, by + 4, 76, 30), Loc.T("Inventář"), UIStyle.button)) showInv = !showInv;
            if (GUI.Button(new Rect(rx + 160, by + 4, 76, 30), Loc.T("Dovednosti"), UIStyle.button)) showSkills = !showSkills;
            if (GUI.Button(new Rect(rx + 240, by + 4, 76, 30), Loc.T("Menu"), UIStyle.button)) showEsc = !showEsc;
            // v0.12: volné body jako štítek celý NAD spodní lištou; jen když se dají ještě někam dát
            if (ch.StatPointsUsable) PointsBadge(new Rect(rx, bar.y - 24, 76, 20), ch.data.statPoints);
            if (ch.SkillPointsUsable) PointsBadge(new Rect(rx + 160, bar.y - 24, 76, 20), ch.data.skillPoints);
        }

        /// <summary>Zlatý štítek „+N bodů“ s tmavým podkladem a lehkým pulzováním.</summary>
        static void PointsBadge(Rect r, int n)
        {
            if (Event.current.type != EventType.Repaint) return;
            float pulse = 0.75f + 0.25f * Mathf.PingPong(Time.unscaledTime * 1.6f, 1f);
            UIStyle.Fill(r, new Color(0.08f, 0.06f, 0.04f, 0.88f));
            UIStyle.DrawBorder(r, new Color(UIStyle.goldC.r, UIStyle.goldC.g, UIStyle.goldC.b, pulse));
            UIStyle.Shadow(r, "+" + n + Loc.T(" bodů"), UIStyle.labelCenter, UIStyle.goldC);
        }

        // ---------- Chat ----------
        void DrawChat()
        {
            float x = 10, y = H - 62 - 8 - 22, w = 420;
            int lines = 9;
            int start = Mathf.Max(0, chat.Count - lines);
            float ly = y - 4;
            for (int i = chat.Count - 1; i >= start; i--)
            {
                var l = chat[i];
                float age = Time.time - l.time;
                float a = ChatFocused ? 1f : Mathf.Clamp01(12f - age);
                if (a <= 0f) continue;
                ly -= 16;
                var c = l.color; c.a = a;
                UIStyle.Shadow(new Rect(x, ly, w, 16), l.text, UIStyle.chatLabel, c);
            }
            if (focusChatNext && Event.current.type == EventType.Repaint)
            {
                focusChatNext = false;
                ChatFocused = true;
                chatOpenedAt = Time.unscaledTime;
            }
            if (ChatFocused)
            {
                var r = new Rect(x, y, w, 22);
                Mark(r);
                GUI.SetNextControlName("chat");
                var e = Event.current;
                if (e.type == EventType.KeyDown && (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter))
                {
                    // Enter, který chat otevřel, může do IMGUI dorazit o snímek později – ten chat hned nezavře
                    if (Time.unscaledTime - chatOpenedAt > 0.15f) SubmitChat();
                    e.Use();
                    return;
                }
                if (e.type == EventType.KeyDown && e.keyCode == KeyCode.Escape) { ChatFocused = false; chatInput = ""; chatClosedAt = Time.unscaledTime; e.Use(); return; }
                chatInput = UIStyle.TextField(r, chatInput, 120);
                GUI.FocusControl("chat");
            }
        }

        float chatClosedAt = -1f;
        bool helpOnStart;
        float chatOpenedAt = -1f;
        public void TestOpenChat() { focusChatNext = true; }
        public KeyCode testKey = KeyCode.Return;

        /// <summary>Nápověda s ovládáním při prvním vstupu postavy do hry (až po případné otázce na porovnání předmětů).</summary>
        public void HelpOnStart()
        {
            helpOnStart = false;   // v0.18.0 (U5): nahrazeno úvodním tipem
            tipCheck = 0f;
        }
        public bool TestHelpShown => showHelp;
        void SubmitChat()
        {
            string t = Net.Plain(chatInput.Trim());
            chatInput = "";
            ChatFocused = false;
            chatClosedAt = Time.unscaledTime;
            GUI.FocusControl(null);
            if (t.Length == 0) return;
            if (t.StartsWith("/"))
            {
                Command(t);
                return;
            }
            if (Net.I != null && Net.I.role != NetRole.None) Net.I.SendChat(t, player);
            else AddChat(player.playerName + ": " + t, Color.white);
        }

        void Command(string t)
        {
            var parts = t.Split(' ');
            switch (parts[0].ToLower())
            {
                case "/help": AddChat(Loc.T("Příkazy: /help, /pos, /save, /online, /w jméno text (soukromá zpráva), /r text (odpověď), /pritel jméno"), UIStyle.goldC); break;
                case "/w":
                case "/whisper":
                case "/š":
                    if (parts.Length < 3) AddChat(Loc.T("Použití: /w jméno text"), UIStyle.goldC);
                    else
                    {
                        string rest = t.Substring(t.IndexOf(' ') + 1).Trim(), who = null;
                        // jméno může mít mezeru – vybrat nejdelší jméno hráče ve hře nebo z přátel, kterým zpráva začíná
                        void Try(string n) { if (n.Length > (who?.Length ?? 0) && rest.StartsWith(n + " ", System.StringComparison.OrdinalIgnoreCase)) who = n; }
                        foreach (var n in onlineNames) Try(n);
                        if (Friends != null) foreach (var n in Friends) Try(n);
                        if (who == null) who = rest.IndexOf(' ') > 0 ? rest.Substring(0, rest.IndexOf(' ')) : rest;
                        string text = rest.Substring(who.Length).Trim();
                        if (text.Length == 0) AddChat(Loc.T("Použití: /w jméno text"), UIStyle.goldC);
                        else Social.Whisper(who, text);
                    }
                    break;
                case "/r":
                    if (string.IsNullOrEmpty(Social.lastWhisper)) AddChat(Loc.T("Zatím ti nikdo nepsal."), UIStyle.goldC);
                    else if (parts.Length < 2) AddChat(Loc.T("Použití: /r text"), UIStyle.goldC);
                    else Social.Whisper(Social.lastWhisper, t.Substring(t.IndexOf(' ') + 1).Trim());
                    break;
                case "/pritel":
                case "/friend":
                    if (parts.Length < 2) { showFriends = true; break; }
                    AddFriend(t.Substring(t.IndexOf(' ') + 1));
                    break;
                case "/pos": var p = player.transform.position; AddChat(Loc.T("Pozice: ") + p.x.ToString("0") + ", " + p.z.ToString("0") + " (" + WorldMap.AreaName(p) + ")", UIStyle.goldC); break;
                case "/save": player.Save(); AddChat(Loc.T("Postava uložena."), UIStyle.goldC); break;
                case "/online": AddChat(Net.I != null && Net.I.role != NetRole.None ? Loc.T("Hráčů online: ") + Net.I.PlayerCount : Loc.T("Hraješ sám (singleplayer)."), UIStyle.goldC); break;
                default: AddChat(Loc.T("Neznámý příkaz. Napiš /help."), new Color(1f, 0.5f, 0.4f)); break;
            }
        }

        Npc smithNpc;

        // ---------- Minimapa ----------
        const float MinimapSize = 168f;
        RenderTexture miniRT; float miniNext; int miniKey; bool miniValid;
        public static int MinimapDraws;

        /// <summary>v0.29.1: minimapa se překresluje 15× za sekundu do textury, mezi tím se jen vykreslí její výřez.
        /// Pod myší a při úpravě rozložení je živá; kliky běží v ostatních událostech vždy.</summary>
        void DrawMinimapCached()
        {
            var e = Event.current;
            var area = new Rect(W - MinimapSize - 90f, 0f, MinimapSize + 90f, MinimapSize + 72f);   // rámeček, stín a řádek se serverem pod ním
            if (!WindowCache || e.type != EventType.Repaint || HudEdit || area.Contains(e.mousePosition)) { miniValid = false; DrawMinimap(); return; }
            Vector2 p0 = GUI.matrix.MultiplyPoint(new Vector3(area.x, area.y)), p1 = GUI.matrix.MultiplyPoint(new Vector3(area.xMax, area.yMax));
            int key = Hx(Hx(Hx(Hx(Screen.width * 10000 + Screen.height, p0.x), p0.y), p1.x), minimapZoom + (Loc.English ? 8 : 0));
            if (miniRT == null || !miniRT.IsCreated() || miniRT.width != Screen.width || miniRT.height != Screen.height)
            {
                if (miniRT != null) miniRT.Release();
                miniRT = new RenderTexture(Screen.width, Screen.height, 0, RenderTextureFormat.ARGB32) { name = "MinimapCache" };
                miniValid = false;
            }
            if (!miniValid || key != miniKey || Time.unscaledTime >= miniNext)
            {
                var prev = RenderTexture.active;
                RenderTexture.active = miniRT;
                GL.Clear(true, true, Color.clear);
                try { DrawMinimap(); }
                finally { RenderTexture.active = prev; }
                miniKey = key; miniValid = true; miniNext = Time.unscaledTime + 1f / 15f;
                MinimapDraws++;
            }
            float sw = Screen.width, sh = Screen.height;
            GUI.DrawTextureWithTexCoords(area, miniRT, new Rect(p0.x / sw, 1f - p1.y / sh, (p1.x - p0.x) / sw, (p1.y - p0.y) / sh), true);
        }

        void DrawMinimap()
        {
            var map = WorldMap.At(player.transform.position);
            if (map == null || map.minimapTex == null) return;
            var mtex = MapOverlay.Get(map) ?? map.minimapTex;
            const float size = MinimapSize;
            var r = new Rect(W - size - 14, 14, size, size);
            var frame = new Rect(r.x - 6, r.y - 6, r.width + 12, r.height + 32);
            UIStyle.DropShadow(frame);
            GUI.Box(frame, GUIContent.none, UIStyle.panel);
            Mark(frame);
            var pp = player.transform.position;
            float view = MinimapViews[minimapZoom]; // metrů na šířku
            float u = (pp.x - map.origin.x + map.half) / map.MapSize, v = (pp.z - map.origin.z + map.half) / map.MapSize;
            float uw = view / map.MapSize;
            UIStyle.Fill(r, new Color(0.1f, 0.08f, 0.06f));
            GUI.DrawTextureWithTexCoords(r, mtex, new Rect(u - uw / 2, v - uw / 2, uw, uw));
            GUI.DrawTexture(r, MapOverlay.Vignette);
            // body
            float k = size / view;
            void Dot(Vector3 wp, Color c, float s)
            {
                float dx = (wp.x - pp.x) * k, dz = (wp.z - pp.z) * k;
                if (Mathf.Abs(dx) > size / 2 - 2 || Mathf.Abs(dz) > size / 2 - 2) return;
                UIStyle.Fill(new Rect(r.center.x + dx - s / 2, r.center.y - dz - s / 2, s, s), c);
            }
            bool repaint = Event.current.type == EventType.Repaint;
            // doupata bossů a zlomená pečeť – jen ikonky, bez textu
            void IconAt(Vector3 wp, Texture2D ic, float s)
            {
                float dx = (wp.x - pp.x) * k, dz = (wp.z - pp.z) * k;
                if (Mathf.Abs(dx) > size / 2 - s / 3 || Mathf.Abs(dz) > size / 2 - s / 3) return;
                GUI.DrawTexture(new Rect(r.center.x + dx - s / 2, r.center.y - dz - s / 2, s, s), ic);
            }
            foreach (var l in map.bossLairs) IconAt(l, MapOverlay.LairIcon, 18);
            if (map.index == 0) IconAt(Quests.SealPos, MapOverlay.SealIcon, 16);
            if (repaint) GUI.DrawTexture(r, MinimapDots(pp, k, size));   // monstra: jedna průhledná textura místo stovek čtverečků
            foreach (var n in World.I.npcs) if (n != null) Dot(n.transform.position, new Color(0.4f, 0.8f, 1f), 4);
            // značky úkolů (! / ?) a cíl „dojdi na místo“
            foreach (var n in World.I.npcs)
            {
                if (n == null || n.mark == Quests.Mark.None) continue;
                var mk = n.mark;
                if (WorldMap.At(n.transform.position) != map) continue;
                float dx = Mathf.Clamp((n.transform.position.x - pp.x) * k, -size / 2 + 6, size / 2 - 6), dz = Mathf.Clamp((n.transform.position.z - pp.z) * k, -size / 2 + 8, size / 2 - 8);
                UIStyle.Shadow(new Rect(r.center.x + dx - 10, r.center.y - dz - 11, 20, 20), "<b>" + MarkText(mk) + "</b>", UIStyle.labelCenter, MarkColor(mk));
            }
            DestOnMinimap(r, pp, k, size, map);   // v0.21.0 (K2)
            NavOnMinimap(r, pp, k, size, map);   // v0.18.0 (U1): cíl úkolu (monstra, místo, portál) – dřív jen „X“ u pečeti
            foreach (var a in World.I.avatars) if (a != null && a != player) Dot(a.transform.position, new Color(0.15f, 0.65f, 0.2f), 5);
            foreach (var po in Portal.All) if (po != null) Dot(po.transform.position, new Color(0.5f, 0.9f, 1f), 6);
            // hráč – šipka ve směru pohledu
            PlayerArrow(r.center, 16f, player.transform.eulerAngles.y);
            UIStyle.DrawBorder(new Rect(r.x - 1, r.y - 1, r.width + 2, r.height + 2), new Color(0.1f, 0.07f, 0.04f));
            UIStyle.DrawBorder(r, UIStyle.goldDim);
            // přiblížení minimapy
            var zr = new Rect(r.x + 3, r.yMax - 21, 18, 18);
            if (GUI.Button(zr, "+", UIStyle.buttonSmall) && minimapZoom > 0) minimapZoom--;
            if (GUI.Button(new Rect(zr.x + 20, zr.y, 18, 18), "−", UIStyle.buttonSmall) && minimapZoom < MinimapViews.Length - 1) minimapZoom++;
            UIStyle.Shadow(new Rect(frame.x, r.yMax + 4, frame.width, 18), WorldMap.AreaName(pp) + "  (" + (pp.x - map.origin.x).ToString("0") + ", " + (pp.z - map.origin.z).ToString("0") + ")", UIStyle.labelCenter, UIStyle.goldC);
            if (Net.I != null && Net.I.role != NetRole.None)
                UIStyle.Shadow(new Rect(frame.x - 60, frame.yMax + 2, frame.width + 60, 16), (Net.I.role == NetRole.Host ? Loc.T("Server") : Loc.T("Klient")) + Loc.T(" • hráčů: ") + Net.I.PlayerCount, UIStyle.labelRight, new Color(0.6f, 1f, 0.6f));
        }

        static readonly float[] MinimapViews = { 70f, 120f, 200f };
        int minimapZoom = 1;

        /// <summary>Hráč na mapě: šipka natočená podle směru postavy (sever nahoře).</summary>
        public static void PlayerArrow(Vector2 c, float size, float yaw)
        {
            // otočení kolem středu v souřadnicích UI (RotateAroundPivot ignoruje zvětšení UI a šipka pak ujížděla)
            var m = GUI.matrix;
            GUI.matrix = m * Matrix4x4.TRS(c, Quaternion.Euler(0, 0, yaw), Vector3.one) * Matrix4x4.TRS(-c, Quaternion.identity, Vector3.one);
            var rr = new Rect(c.x - size / 2f, c.y - size / 2f, size, size);
            GUI.color = new Color(0, 0, 0, 0.55f);
            GUI.DrawTexture(new Rect(rr.x + 1, rr.y + 1, size, size), MapOverlay.ArrowIcon);
            GUI.color = Color.white;
            GUI.DrawTexture(rr, MapOverlay.ArrowIcon);
            GUI.matrix = m;
        }

        // tečky monster na minimapě: překreslí se 10× za sekundu do malé textury
        Texture2D dotTex; Color32[] dotPx; float dotT;
        const int DotRes = 150;
        Texture2D MinimapDots(Vector3 pp, float k, float size)
        {
            if (dotTex == null)
            {
                dotTex = new Texture2D(DotRes, DotRes, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
                dotPx = new Color32[DotRes * DotRes];
                dotT = 0f;
            }
            if (Time.unscaledTime < dotT) return dotTex;
            dotT = Time.unscaledTime + 0.1f;
            System.Array.Clear(dotPx, 0, dotPx.Length);
            float half = size / 2f - 2f, px = DotRes / size;
            foreach (var m in World.I.monsters.Values)
            {
                if (m == null || m.dead || m.asleep) continue;
                Vector3 wp = m.transform.position;
                float dx = (wp.x - pp.x) * k, dz = (wp.z - pp.z) * k;
                if (Mathf.Abs(dx) > half || Mathf.Abs(dz) > half) continue;
                bool big = m.def.isMetin || m.def.isBoss;
                Color32 c = m.def.isMetin ? new Color32(204, 77, 255, 255) : m.def.isBoss ? new Color32(255, 0, 0, 255) : new Color32(255, 102, 77, 255);
                int cx = Mathf.RoundToInt((dx + size / 2f) * px), cy = Mathf.RoundToInt((dz + size / 2f) * px), rad = big ? 2 : 1;
                for (int y = cy - rad; y <= cy + rad; y++)
                    for (int x = cx - rad; x <= cx + rad; x++)
                        if (x >= 0 && y >= 0 && x < DotRes && y < DotRes) dotPx[y * DotRes + x] = c;
            }
            dotTex.SetPixels32(dotPx);
            dotTex.Apply(false);
            return dotTex;
        }

        // ---------- Cíl ----------
        void DrawTarget()
        {
            var m = player.selected;
            if (m == null || m.dead) return;
            var r = new Rect(W / 2 - 140, 10, 280, 46);
            UIStyle.DropShadow(r);
            GUI.Box(r, GUIContent.none, UIStyle.panel);
            Mark(r);
            UIStyle.Shadow(new Rect(r.x, r.y + 4, r.width, 18), "Lv." + m.def.level + "  " + m.def.name, UIStyle.labelCenter, m.def.isBoss ? new Color(1f, 0.4f, 0.3f) : LevelColor(m.def.level));
            UIStyle.Bar(new Rect(r.x + 10, r.y + 24, r.width - 20, 14), m.HP01, UIStyle.hpTex, Mathf.RoundToInt(m.HP01 * 100f) + " %");
        }

        void DrawBuffs()
        {
            var ch = player.ch;
            float x = 10, y = 10;
            string A(string t) => Loc.T(t);
            if (ch.auraTime > 0) { BuffIcon(new Rect(x, y, 32, 32), SkillId.SwordAura, ch.auraTime, A("Útočná hodnota") + " +" + ch.auraBonus); x += 36; }
            if (ch.berserkTime > 0) { BuffIcon(new Rect(x, y, 32, 32), SkillId.Berserk, ch.berserkTime, A("Rychlost útoku") + " +" + ch.berserkBonus + " %\n" + A("Rychlost pohybu") + " +" + ch.berserkBonus / 2 + " %"); x += 36; }
            if (ch.blessTime > 0) { BuffIcon(new Rect(x, y, 32, 32), SkillId.Blessing, ch.blessTime, A("Obrana") + " +" + ch.blessBonus); x += 36; }
            if (ch.reflectTime > 0) { BuffIcon(new Rect(x, y, 32, 32), SkillId.Reflect, ch.reflectTime, A("Odraz zranění") + " " + ch.reflectPct + " %"); x += 36; }
            if (ch.dragonAidTime > 0) { BuffIcon(new Rect(x, y, 32, 32), SkillId.DragonAid, ch.dragonAidTime, A("Šance na kritický úder") + " +" + ch.dragonAidBonus + " %"); x += 36; }
            if (ch.stealthTime > 0) { BuffIcon(new Rect(x, y, 32, 32), SkillId.Stealth, ch.stealthTime, A("Neviditelnost pro monstra")); x += 36; }
            if (ch.bladeTime > 0) { BuffIcon(new Rect(x, y, 32, 32), SkillId.EnchantedBlade, ch.bladeTime, A("Útočná hodnota") + " +" + ch.bladeBonus + "\n" + A("Krádež HP") + " " + ch.bladeSteal + " %"); x += 36; }
            if (ch.fearTime > 0) { BuffIcon(new Rect(x, y, 32, 32), SkillId.Fear, ch.fearTime, A("Menší přijaté zranění") + " " + ch.fearPct + " %"); x += 36; }
            if (ch.armorTime > 0) { BuffIcon(new Rect(x, y, 32, 32), SkillId.EnchantedArmor, ch.armorTime, A("Obrana") + " +" + ch.armorBonus); x += 36; }
            if (ch.agilityTime > 0) { ItemBuffIcon(new Rect(x, y, 32, 32), "green_potion_s", ch.agilityTime, A("Rychlost útoku") + " +" + ch.agilityPct + " %"); x += 36; }
            { var fm = ch.Food; if (fm != null) { ItemBuffIcon(new Rect(x, y, 32, 32), fm.id, ch.data.foodTime, Cooking.Effects(fm, false)); x += 36; } }   // v0.27.0 (E6)
            if (ch.mobilityTime > 0) { ItemBuffIcon(new Rect(x, y, 32, 32), "purple_potion_s", ch.mobilityTime, A("Rychlost pohybu") + " +" + ch.mobilityPct + " %"); x += 36; }
            foreach (var bf in ch.buffs)
            {
                string eff = bf.stat == Character.BuffStat.Attack ? A("Útočná hodnota") + " +" + bf.value
                    : bf.stat == Character.BuffStat.Defense ? A("Obrana") + " +" + bf.value
                    : bf.stat == Character.BuffStat.MoveSpeed ? A("Rychlost pohybu") + " +" + bf.value + " %"
                    : A("Menší přijaté zranění") + " " + bf.value + " %";
                BuffIcon(new Rect(x, y, 32, 32), bf.skill, bf.time, eff); x += 36;
            }
            HudBegin(HudQuests); DrawQuestTracker(); HudEnd();
        }

        /// <summary>Ikona aktivního efektu; po najetí myší popisek: název, co dává a kolik sekund zbývá.</summary>
        void BuffIcon(Rect r, SkillId s, float t, string effect)
        {
            GUI.DrawTexture(r, Icons.Skill(s));
            UIStyle.Shadow(new Rect(r.x, r.yMax, r.width, 14), Mathf.CeilToInt(t) + "s", UIStyle.labelCenter, Color.white);
            Mark(r);
            if (r.Contains(Event.current.mousePosition) || (testBuffTip && r.x < 20))
                tipText = "<b><color=#f2cc73>" + DB.Skills[(int)s].name + "</color></b>\n" + effect + "\n<color=#aaaaaa>" + Loc.T("Zbývá: ") + Mathf.CeilToInt(t) + " s</color>";
        }

        void ItemBuffIcon(Rect r, string itemId, float t, string effect)
        {
            var def = DB.Item(itemId);
            UIStyle.Fill(r, new Color(0, 0, 0, 0.45f));
            GUI.DrawTexture(new Rect(r.x + 2, r.y + 2, r.width - 4, r.height - 4), Icons.Item(def), ScaleMode.ScaleToFit);
            UIStyle.Shadow(new Rect(r.x, r.yMax, r.width, 14), t >= 60f ? Mathf.CeilToInt(t / 60f) + "m" : Mathf.CeilToInt(t) + "s", UIStyle.labelCenter, Color.white);
            Mark(r);
            if (r.Contains(Event.current.mousePosition))
                tipText = "<b><color=#f2cc73>" + def.name.Replace(" (M)", "") + "</color></b>\n" + effect + "\n<color=#aaaaaa>" + Loc.T("Zbývá: ") + Mathf.CeilToInt(t) + " s</color>";
        }

        // autotest: popisek prvního efektu bez skutečné myši
        public bool testBuffTip;

        // ---------- Okno postavy ----------
        void DrawCharWindow()
        {
            charRect.height = charTab == 1 ? 592 : 392;
            Window(ref charRect, 1, Loc.T("Postava"), ref showChar);
            var ch = player.ch; var d = ch.data; var s = ch.stats;
            float x = charRect.x + 12, y = charRect.y + 32, w = charRect.width - 24;
            // v0.21.0 (K8): záložky Hodnoty / Statistiky
            for (int t = 0; t < 2; t++)
            {
                var tr = new Rect(x + t * (w / 2f + 2), y, w / 2f - 2, 22);
                if (GUI.Button(tr, t == 0 ? Loc.T("Hodnoty") : Loc.T("Statistiky"), charTab == t ? UIStyle.tabOn : UIStyle.tab)) charTab = t;
            }
            y += 26;
            if (charTab == 1) { DrawCharStats(x, y, w); return; }
            GUI.Label(new Rect(x, y, w, 18), "<b>" + d.name + "</b>   " + DB.JobName(d.job) + "   Lv. " + d.level, UIStyle.label); y += 20;
            GUI.Label(new Rect(x, y, w, 18), "EXP: " + d.exp.ToString("N0") + " / " + ch.ExpNeeded.ToString("N0"), UIStyle.labelSmall); y += 16;
            GUI.Label(new Rect(x, y, w, 18), Loc.T("Luny") + ": " + d.yang.ToString("N0") + Loc.T("     Zabito: ") + d.kills + Loc.T("  (Fuanohů: ") + d.metinKills + ")", UIStyle.labelSmall); y += 22;   // podrobnosti v záložce Statistiky
            GUI.Label(new Rect(x, y, w, 18), Loc.T("Statusové body: <color=#f2cc73>") + d.statPoints + "</color>", UIStyle.label); y += 22;
            string[] names = { Loc.T("Síla (STR)"), Loc.T("Vitalita (VIT)"), Loc.T("Obratnost (DEX)"), Loc.T("Inteligence (INT)") };
            int[] baseV = { d.str, d.vit, d.dex, d.intel };
            int[] totV = { s.str, s.vit, s.dex, s.intel };
            for (int i = 0; i < 4; i++)
            {
                GUI.Label(new Rect(x, y, 130, 20), names[i], UIStyle.label);
                string v = totV[i] != baseV[i] ? baseV[i] + " <color=#88c8ff>(+" + (totV[i] - baseV[i]) + ")</color>" : baseV[i].ToString();
                GUI.Label(new Rect(x + 130, y, 60, 20), v, UIStyle.label);
                GUI.enabled = d.statPoints > 0 && baseV[i] < DB.MaxStat;
                if (GUI.Button(new Rect(x + w - 22, y, 22, 18), "+", UIStyle.buttonSmall)) ch.AddStat(i);
                GUI.enabled = true;
                y += 22;
            }
            y += 6;
            UIStyle.Fill(new Rect(x, y, w, 1), new Color(0.55f, 0.42f, 0.22f, 0.6f)); y += 6;
            void Row(string a, string b) { GUI.Label(new Rect(x, y, 140, 18), a, UIStyle.labelSmall); GUI.Label(new Rect(x + 140, y, w - 140, 18), b, UIStyle.labelSmall); y += 16; }
            Row(Loc.T("Max. HP / SP"), s.maxHP + " / " + s.maxSP);
            Row(Loc.T("Útočná hodnota"), s.atkMin + " – " + s.atkMax);
            Row(Loc.T("Obrana"), s.def.ToString());
            Row(Loc.T("Rychlost útoku"), s.attackSpeed + " %");
            Row(Loc.T("Rychlost pohybu"), s.moveSpeed + " %");
            Row(Loc.T("Kritický / průrazný"), s.crit + " % / " + s.pierce + " %");
            if (s.vsAnimals > 0) Row(Loc.T("Silný proti zvířatům"), s.vsAnimals + " %");
            if (s.vsMetin > 0) Row(Loc.T("Silný proti kamenům Fuanoh"), s.vsMetin + " %");
            if (s.expBonus > 0) Row(Loc.T("Bonus EXP"), s.expBonus + " %");
        }

        public int charTab;

        /// <summary>v0.21.0 (K8): statistiky postavy.</summary>
        void DrawCharStats(float x, float y, float w)
        {
            var d = player.ch.data;
            void Head(string t) { GUI.Label(new Rect(x, y, w, 18), "<color=#f2cc73><b>" + t + "</b></color>", UIStyle.labelSmall); y += 17; }
            void Row(string a, string b) { GUI.Label(new Rect(x + 6, y, 160, 18), a, UIStyle.labelSmall); GUI.Label(new Rect(x + 162, y, w - 162, 18), b, UIStyle.labelSmall); y += 15; }
            void Gap() { y += 3; UIStyle.Fill(new Rect(x, y, w, 1), new Color(0.55f, 0.42f, 0.22f, 0.45f)); y += 4; }
            long secs = d.playTimeSeconds;
            float sess = Character.SessionStart < 0f ? 0f : Time.realtimeSinceStartup - Character.SessionStart;
            Head(Loc.T("Čas a postup"));
            Row(Loc.T("Odehraný čas"), (secs / 3600) + " h " + (secs / 60 % 60) + " min");
            Row(Loc.T("EXP za hodinu"), sess < 120f ? Loc.T("měří se…") : ((long)(Character.SessionExp * 3600f / sess)).ToString("N0"));
            Row(Loc.T("EXP celkem"), d.stExpTotal.ToString("N0"));
            Row(Loc.T("Ušlá vzdálenost"), (d.stDistance / 1000f).ToString("0.0") + " km");
            int sides = 0; foreach (var q in d.sideQuests) if (q.state == 2) sides++;
            Row(Loc.T("Příběhové úkoly"), Mathf.Min(d.questStage, Quests.List.Length) + " / " + Quests.List.Length);
            Row(Loc.T("Vedlejší úkoly"), sides + " / " + Quests.Sides.Length);
            Row(Loc.T("Denní úkoly"), d.stDailyDone.ToString());
            Gap();
            Head(Loc.T("Boj"));
            Row(Loc.T("Zabito monster"), d.kills.ToString("N0"));
            Row(Loc.T("Kameny Fuanoh / elity"), d.metinKills + " / " + d.stEliteKills);
            Row(Loc.T("Poražení bossové"), d.stBossKills.ToString());
            Row(Loc.T("Nejsilnější zásah"), d.stBestHit.ToString("N0"));
            Row(Loc.T("Kritické zásahy"), d.stCrits.ToString("N0"));
            Row(Loc.T("Smrti"), d.stDeaths.ToString());
            Row(Loc.T("Souboje: výhry / prohry"), d.stDuelWin + " / " + d.stDuelLost);
            Gap();
            Head(Loc.T("Dungeony"));
            Row(Loc.T("Nevreth / Doly / Chrám / Strom"), d.stNevreth + " / " + d.stMine + " / " + d.stTemple + " / " + d.stTree);
            Row(Loc.T("Truhly z těžkých dungeonů"), d.stHard.ToString());
            Gap();
            Head(Loc.T("Předměty"));
            Row(Loc.T("Získané luny"), d.stYangEarned.ToString("N0"));
            Row(Loc.T("Vylepšení: povedla / nepovedla"), d.stRefineOk + " / " + d.stRefineFail);
            Row(Loc.T("Nejvyšší vylepšení"), d.stBestPlus > 0 ? "+" + d.stBestPlus : "–");
            Row(Loc.T("Vypité lektvary"), d.stPotions.ToString("N0"));
            Gap();
            // v0.24.0: řemesla (Přístav Kaleth)
            Head(Loc.T("Řemesla"));
            string Skill(int lvl, int exp) => lvl >= LifeSkills.MaxLevel ? lvl + " (max.)" : lvl + "  (" + exp + " / " + LifeSkills.Need(lvl) + ")";
            Row(Loc.T("Rybaření"), Skill(LifeSkills.FishLvl(d), d.fishExp));
            Row(Loc.T("Hornictví"), Skill(LifeSkills.MineLvl(d), d.mineExp));
            Row(Loc.T("Ulovené ryby / ruda"), d.stFish + " / " + d.stOre);
        }

        // ---------- Dovednosti ----------
        void DrawSkillWindow()
        {
            var jobSk = DB.SkillsOf(player.ch.data.job, player.ch.data.skillGroup);
            skillRect.height = jobSk.Length == 0 ? 130 : 66 + jobSk.Length * 54;
            Window(ref skillRect, 2, Loc.T("Dovednosti – ") + (player.ch.data.skillGroup == 0 ? DB.JobName(player.ch.data.job) : DB.GroupName(player.ch.data.job, player.ch.data.skillGroup)), ref showSkills);
            var ch = player.ch; var d = ch.data;
            float x = skillRect.x + 12, y = skillRect.y + 32, w = skillRect.width - 24;
            if (jobSk.Length == 0)
            {
                GUI.Label(new Rect(x, y, w, 90), d.level < 5
                    ? Loc.T("Dovednosti se odemknou na levelu 5. Pak zajdi za <b>Mistrem dovedností</b> ve vesnici a vyber si jednu ze dvou cest:\n") + DB.GroupName(d.job, 1) + Loc.T(" nebo ") + DB.GroupName(d.job, 2) + "."
                    : Loc.T("<color=#f2cc73>Ještě sis nevybral cestu!</color> Zajdi za <b>Mistrem dovedností</b> ve vesnici a vyber si: ") + DB.GroupName(d.job, 1) + Loc.T(" nebo ") + DB.GroupName(d.job, 2) + Loc.T(".\nBody dovedností: ") + d.skillPoints, UIStyle.label);
                return;
            }
            string trainItem = ch.chooseSkillItem;
            if (trainItem != null && ch.FindItem(trainItem) == null) ch.chooseSkillItem = trainItem = null;
            if (trainItem != null)
            {
                // výběr dovednosti pro knihu / Cenný drahokam
                UIStyle.Fill(new Rect(x - 4, y - 2, w + 8, 20), new Color(0.35f, 0.25f, 0.05f, 0.6f));
                GUI.Label(new Rect(x, y, w - 70, 18), "<color=#f2cc73>" + DB.Item(trainItem).name + ":</color> " + Loc.T("vyber dovednost (▲)"), UIStyle.labelSmall);
                if (GUI.Button(new Rect(x + w - 64, y, 64, 17), Loc.T("Zrušit"), UIStyle.buttonSmall)) ch.chooseSkillItem = trainItem = null;
            }
            else GUI.Label(new Rect(x, y, w, 18), d.level < 5 ? Loc.T("Dovednosti se odemknou na levelu 5.") : Loc.T("Body dovedností: <color=#f2cc73>") + d.skillPoints + Loc.T("</color>   (přetáhni ikonu na rychlý slot)"), UIStyle.labelSmall);
            y += 22;
            foreach (int i in jobSk)
            {
                var sd = DB.Skills[i];
                int lv = d.skillLevels[i];
                var ir = new Rect(x, y, 36, 36);
                GUI.Box(ir, GUIContent.none, UIStyle.slot);
                GUI.DrawTexture(new Rect(ir.x + 2, ir.y + 2, 32, 32), Icons.Skill((SkillId)i));
                if (lv <= 0) UIStyle.Fill(new Rect(ir.x + 2, ir.y + 2, 32, 32), new Color(0, 0, 0, 0.6f));
                if (Click(ir) == 1 && lv > 0) { drag = DragKind.Skill; dragSkill = i; }
                // úroveň: odznak na ikoně a barevný text (základní bílá, S modrá, G zlatá, P rudá)
                string tier = DB.SkillTierLabel(lv);
                string tierCol = DB.SkillTierColor(lv);
                if (lv > 0)
                {
                    UIStyle.Fill(new Rect(ir.xMax - 20, ir.yMax - 13, 20, 13), new Color(0, 0, 0, 0.75f));
                    GUI.Label(new Rect(ir.xMax - 20, ir.yMax - 14, 20, 14), "<b><color=" + tierCol + ">" + tier + "</color></b>", UIStyle.labelCenter);
                }
                GUI.Label(new Rect(x + 44, y, w - 80, 18), "<b>" + sd.name + "</b>  " + (lv > 0
                    ? Loc.T("Úr. ") + "<b><color=" + tierCol + ">" + tier + "</color></b>" + (lv >= DB.SkillMax ? " <color=#ff6a8a>MAX</color>" : "")
                    : Loc.T("<color=#888>nenaučeno</color>")), UIStyle.label);
                // 29 dílků: 10 základních, 10 S, 6 G, 3 P (mezera mezi tiery)
                for (int k = 0; k < DB.SkillMax; k++)
                {
                    int tierIx = k < DB.SkillBasicMax ? 0 : k < DB.SkillSMax ? 1 : k < DB.SkillGMax ? 2 : 3;
                    Color pc = tierIx == 0 ? new Color(0.9f, 0.9f, 0.9f) : tierIx == 1 ? new Color(0.4f, 0.7f, 1f) : tierIx == 2 ? new Color(1f, 0.8f, 0.27f) : new Color(1f, 0.42f, 0.54f);
                    if (k >= lv) pc = new Color(pc.r * 0.25f, pc.g * 0.25f, pc.b * 0.25f, 0.9f);
                    UIStyle.Fill(new Rect(x + 44 + k * 6 + tierIx * 5, y + 18, 4, 4), pc);
                }
                string next = DB.SkillUpgradeItem(lv);
                string how = next == null ? "" : next == "" ? "" : "  <color=#aaa>" + Loc.T("dál: ") + DB.Item(next).name + "</color>";
                GUI.Label(new Rect(x + 44, y + 23, w - 72, 30), sd.desc + "  <color=#88aaff>SP " + ch.SkillSP((SkillId)i) + "</color>, " + sd.cooldown + " s" + how, UIStyle.labelSmall);
                var br = new Rect(x + w - 24, y + 8, 22, 20);
                if (trainItem != null)
                {
                    GUI.enabled = ch.CanTrainSkill(i, trainItem);
                    if (GUI.Button(br, "▲", UIStyle.buttonSmall)) ch.TrainSkill(i, trainItem);
                }
                else if (next == null)
                {
                    GUI.enabled = d.skillPoints > 0 && d.level >= 5;
                    if (GUI.Button(br, "+", UIStyle.buttonSmall) && ch.AddSkill(i) && ch.data.skillLevels[i] == 1)
                BigBanner(Loc.T("Nová dovednost"), DB.Skills[i].name, new Color(0.55f, 0.85f, 1f));   // v0.18.0 (U8)
                }
                GUI.enabled = true;
                y += 54;
            }
        }

        // ---------- Inventář ----------
        static readonly Rect[] equipLayout =
        {
            new Rect(20, 58, 32, 64),   // zbraň (max. 2 × 1 políčka – delší zbraně se zmenší)
            new Rect(79, 100, 32, 64),  // zbroj
            new Rect(79, 50, 32, 32),   // helma
            new Rect(138, 50, 32, 32),  // štít (1 políčko)
            new Rect(79, 182, 32, 32),  // boty
            new Rect(20, 166, 32, 32),  // náramek
            new Rect(138, 100, 32, 32), // náhrdelník
            new Rect(138, 150, 32, 32), // náušnice
        };
        /// <summary>Předmět, jehož obrys se ukáže v prázdném slotu (aby bylo vidět, co tam patří).</summary>
        static readonly string[] equipHint = { "sword", "monk_plate", "trad_helmet", "battle_shield", "leather_shoes", "wood_bracelet", "wood_necklace", "wood_earrings" };
        /// <summary>Výška části s vybavením (pod ní jsou stránky inventáře).</summary>
        const float EquipAreaH = 232f;
        static readonly string[] equipNames = { Loc.T("Zbraň"), Loc.T("Zbroj"), Loc.T("Helma"), Loc.T("Štít"), Loc.T("Boty"), Loc.T("Náramek"), Loc.T("Náhrdelník"), Loc.T("Náušnice") };

        void DrawInventory()
        {
            var oldM = GUI.matrix;
            var ev = Event.current; Vector2 mp = ev.mousePosition;
            if (invScale < 1f)
            {
                GUIUtility.ScaleAroundPivot(new Vector2(invScale, invScale), invRect.position);
                ev.mousePosition = invRect.position + (mp - invRect.position) / invScale;   // výslovně – Unity přepočítá jen skutečnou myš, ne umělé události
            }
            invDrawing = invScale < 1f;
            try { DrawInventoryBody(); }
            finally { GUI.matrix = oldM; ev.mousePosition = mp; invDrawing = false; }
        }

        void DrawInventoryBody()
        {
            Window(ref invRect, 3, Loc.T("Inventář"), ref showInv);
            var ch = player.ch;
            // vybavení – tmavší podklad s nadpisem, každý slot má pod sebou popisek
            var eqBg = new Rect(invRect.x + 8, invRect.y + 28, invRect.width - 16, EquipAreaH - 32);
            if (Event.current.type == EventType.Repaint)
            {
                UIStyle.Fill(eqBg, new Color(0f, 0f, 0f, 0.28f));
                UIStyle.DrawBorder(eqBg, new Color(0.45f, 0.35f, 0.2f, 0.8f));
            }
            GUI.Label(new Rect(eqBg.x, eqBg.y + 2, eqBg.width, 16), Loc.T("Vybavení"), UIStyle.labelSmallCenter);
            var dragDef = drag == DragKind.Inv && dragEntry != null ? dragEntry.item.Def : null;
            for (int i = 0; i < (int)EquipSlot.Count; i++)
            {
                // v0.12: povolání, které nemůže nosit nic z tohoto slotu (např. ninja štít), slot vůbec nemá
                if (ch.data.equipment[i] == null && !DB.SlotUsable(ch.data.job, (EquipSlot)i)) continue;
                var lr = equipLayout[i];
                var r = new Rect(invRect.x + lr.x, invRect.y + lr.y, lr.width, lr.height);
                GUI.Box(r, GUIContent.none, UIStyle.slot);
                var it = ch.data.equipment[i];
                bool fits = dragDef != null && dragDef.IsEquip && (int)dragDef.Slot == i;
                if (it != null && !(drag == DragKind.Equip && dragEquip == i)) DrawItem(r, it);
                else if (it == null && Event.current.type == EventType.Repaint)
                {
                    // obrys předmětu, který do slotu patří
                    var hint = DB.Item(equipHint[i]);
                    if (hint != null)
                    {
                        var old = GUI.color;
                        GUI.color = new Color(0.35f, 0.3f, 0.25f, 0.45f);
                        GUI.DrawTexture(new Rect(r.x + 3, r.y + 3, r.width - 6, r.height - 6), Icons.Item(hint), ScaleMode.ScaleToFit);
                        GUI.color = old;
                    }
                }
                // držíš předmět, který sem patří → slot se rozsvítí
                if (fits && Event.current.type == EventType.Repaint) UIStyle.DrawBorder(r, new Color(0.5f, 1f, 0.45f, 0.5f + 0.4f * Mathf.PingPong(Time.unscaledTime * 2f, 1f)));
                GUI.Label(new Rect(r.center.x - 30, r.yMax + 1, 60, 13), equipNames[i], UIStyle.labelSmallCenter);
                if (it != null && r.Contains(Event.current.mousePosition)) Tip(it);
                int c = Click(r);
                if (c == 1)
                {
                    if (drag == DragKind.Inv && dragEntry != null)
                    {
                        var dd = dragEntry.item.Def;
                        if ((dd.type == ItemType.Scroll || dd.type == ItemType.Gem) && it != null) { ch.ApplyScrollTo(dragEntry, it); drag = DragKind.None; }
                        else if (dd.IsEquip && (int)dd.Slot == i) { ch.Equip(dragEntry); drag = DragKind.None; }
                        else ch.Msg(Loc.T("Sem tento předmět nepatří."));
                    }
                    else if (drag == DragKind.None && it != null) { drag = DragKind.Equip; dragEquip = i; }
                    else if (drag == DragKind.Equip) drag = DragKind.None;
                }
                else if (c == 2 && it != null && drag == DragKind.None) ch.Unequip((EquipSlot)i);
            }
            // stránky inventáře (I, II) – dohromady jeden inventář
            float gx = invRect.x + 15, ty = invRect.y + EquipAreaH;
            invTab = Mathf.Clamp(invTab, 0, ch.inv.pages - 1);
            PageTabs(gx, ty, 160, ch.inv.pages, ref invTab);
            float gy = ty + 26;
            int pageBase = invTab * Inventory.PageSize;
            for (int row = 0; row < Inventory.Rows; row++)
                for (int col = 0; col < Inventory.Cols; col++)
                    GUI.Box(new Rect(gx + col * 32, gy + row * 32, 32, 32), GUIContent.none, UIStyle.slot);
            foreach (var e in ch.data.inventory.ToArray())
            {
                if (drag == DragKind.Inv && dragEntry == e) continue;
                if (Inventory.PageOf(e.slot) != invTab) continue;
                int col = Inventory.ColOf(e.slot), row = Inventory.RowOf(e.slot);
                var r = new Rect(gx + col * 32, gy + row * 32, 32, 32 * e.item.Def.height);
                DrawItem(r, e.item, true);
                if (e.item.locked && Event.current.type == EventType.Repaint) DrawLock(new Rect(r.xMax - 11, r.y + 2, 9, 11));
                if (Trade.Offered(e) && Event.current.type == EventType.Repaint) { UIStyle.Fill(r, new Color(0f, 0f, 0f, 0.55f)); UIStyle.DrawBorder(r, new Color(0.45f, 1f, 0.45f, 0.8f)); }
                if (r.Contains(Event.current.mousePosition)) Tip(e.item, shopNpc != null ? e.item.Def.SellPrice * e.item.count : 0, false);
            }
            FlushBetterArrows();
            // kliky do mřížky
            var gridR = new Rect(gx, gy, 32 * Inventory.Cols, 32 * Inventory.Rows);
            int cl = Click(gridR);
            if (cl != 0)
            {
                Vector2 mp = Event.current.mousePosition - gridR.position;
                int col = Mathf.Clamp((int)(mp.x / 32), 0, Inventory.Cols - 1), row = Mathf.Clamp((int)(mp.y / 32), 0, Inventory.Rows - 1);
                int cell = pageBase + row * Inventory.Cols + col;
                var at = ch.inv.EntryAtCell(cell);
                if (cl == 1)
                {
                    if (drag == DragKind.Store && dragStore != null)
                    {
                        // ze skladu do inventáře
                        if (storeInv.TransferTo(ch.inv, dragStore, at != null && at.item.id == dragStore.item.id ? at.slot : cell))
                        { drag = DragKind.None; SaveSystem.SaveStorage(); ch.Changed(); }
                        else ch.Msg(Loc.T("Sem se předmět nevejde."));
                    }
                    else
                    if (drag == DragKind.Inv && dragEntry != null)
                    {
                        if (at != null && at != dragEntry && (dragEntry.item.Def.type == ItemType.Scroll || dragEntry.item.Def.type == ItemType.Gem) && at.item.Def.IsEquip)
                        { ch.ApplyScrollTo(dragEntry, at.item); drag = DragKind.None; }
                        else if (ch.inv.Move(dragEntry, at != null && at != dragEntry && at.item.id == dragEntry.item.id ? at.slot : cell)) drag = DragKind.None;
                        else ch.Msg(Loc.T("Sem se předmět nevejde."));
                        ch.Changed();
                    }
                    else if (drag == DragKind.Equip)
                    {
                        if (ch.Unequip((EquipSlot)dragEquip, cell)) drag = DragKind.None;
                    }
                    else if (drag == DragKind.None && at != null) { drag = DragKind.Inv; dragEntry = at; }
                }
                else if (cl == 2 && at != null && drag == DragKind.None && Event.current.control)
                {
                    // v0.18.0 (U6): Ctrl + PTM = zamknout / odemknout
                    at.item.locked = !at.item.locked;
                    ch.Msg(at.item.locked ? Loc.T("Předmět zamčen: ") + at.item.DisplayName : Loc.T("Předmět odemčen: ") + at.item.DisplayName, new Color(0.85f, 0.95f, 1f));
                    Sfx.Play(SfxId.UiClick, 0.6f);
                    ch.Changed();
                }
                else if (cl == 2 && at != null && drag == DragKind.None)
                {
                    if (Trade.Active) { if (Trade.Offered(at)) Trade.RemoveAt(Trade.mine.IndexOf(at)); else Trade.AddEntry(at); }
                    else if (storeNpc != null)
                    {
                        if (Legend.Bound(at.item)) ch.Msg(Loc.T("Legendární zbraň patří jen tobě."), new Color(1f, 0.75f, 0.4f));
                        else if (ch.inv.TransferAuto(storeInv, at)) { SaveSystem.SaveStorage(); ch.Changed(); }
                        else ch.Msg(Loc.T("Sklad je plný."), new Color(1f, 0.5f, 0.4f));
                    }
                    else if (shopNpc != null) Sell(at);
                    else if (showSmith && at.item.Def.IsEquip) smithItem = at.item;
                    else player.UseItem(at);
                }
            }
            UIStyle.Shadow(new Rect(invRect.x + 10, invRect.yMax - 24, invRect.width - 20, 18), Loc.Money(player.ch.data.yang), UIStyle.labelRight, UIStyle.goldC);
            GUI.Label(new Rect(invRect.x + 12, invRect.yMax - 24, 100, 18), Trade.Active ? Loc.T("PTM = nabídnout") : storeNpc != null ? Loc.T("PTM = do skladu") : Loc.T("PTM = použít"), UIStyle.labelSmall);
        }

        static readonly string[] Roman = { "I", "II", "III", "IV", "V", "VI" };

        /// <summary>Záložky stránek nad mřížkou (inventář I–II, sklad I–V).</summary>
        void PageTabs(float x, float y, float width, int count, ref int current)
        {
            float tw = (width - (count - 1) * 3) / count;
            for (int t = 0; t < count; t++)
            {
                var tr = new Rect(x + t * (tw + 3), y, tw, 22);
                if (GUI.Button(tr, Roman[t], current == t ? UIStyle.tabOn : UIStyle.tab)) current = t;
            }
        }

        // ---------- Sklad (Skladník) ----------
        public void OpenStorage(Npc n)
        {
            storeNpc = n;
            dialogNpc = null; shopNpc = null; showSmith = false;
            showInv = true;
            if (storeInv == null) storeInv = new Inventory(() => SaveSystem.Storage.items, DB.StoragePages);
            storeRect.x = Mathf.Max(8, invRect.x - storeRect.width - 8);
            storeRect.y = invRect.y;
        }

        void DrawStorage()
        {
            bool open = true;
            Window(ref storeRect, 7, Loc.T("Sklad"), ref open);
            if (!open) { storeNpc = null; return; }
            var ch = player.ch;
            float gx = storeRect.x + 15, ty = storeRect.y + 32;
            PageTabs(gx, ty, 160, storeInv.pages, ref storeTab);
            float gy = ty + 26;
            int pageBase = storeTab * Inventory.PageSize;
            for (int row = 0; row < Inventory.Rows; row++)
                for (int col = 0; col < Inventory.Cols; col++)
                    GUI.Box(new Rect(gx + col * 32, gy + row * 32, 32, 32), GUIContent.none, UIStyle.slot);
            foreach (var e in storeInv.Entries.ToArray())
            {
                if (drag == DragKind.Store && dragStore == e) continue;
                if (Inventory.PageOf(e.slot) != storeTab) continue;
                var r = new Rect(gx + Inventory.ColOf(e.slot) * 32, gy + Inventory.RowOf(e.slot) * 32, 32, 32 * e.item.Def.height);
                DrawItem(r, e.item);
                if (r.Contains(Event.current.mousePosition)) Tip(e.item);
            }
            var gridR = new Rect(gx, gy, 32 * Inventory.Cols, 32 * Inventory.Rows);
            int cl = Click(gridR);
            if (cl != 0)
            {
                Vector2 mp = Event.current.mousePosition - gridR.position;
                int col = Mathf.Clamp((int)(mp.x / 32), 0, Inventory.Cols - 1), row = Mathf.Clamp((int)(mp.y / 32), 0, Inventory.Rows - 1);
                int cell = pageBase + row * Inventory.Cols + col;
                var at = storeInv.EntryAtCell(cell);
                if (cl == 1)
                {
                    if (drag == DragKind.Inv && dragEntry != null)
                    {
                        // z inventáře do skladu
                        if (Legend.Bound(dragEntry.item)) ch.Msg(Loc.T("Legendární zbraň patří jen tobě."), new Color(1f, 0.75f, 0.4f));
                        else if (InTrade(dragEntry)) { }
                        else if (ch.inv.TransferTo(storeInv, dragEntry, at != null && at != dragEntry && at.item.id == dragEntry.item.id ? at.slot : cell))
                        { drag = DragKind.None; SaveSystem.SaveStorage(); ch.Changed(); }
                        else ch.Msg(Loc.T("Sem se předmět nevejde."));
                    }
                    else if (drag == DragKind.Store && dragStore != null)
                    {
                        if (storeInv.Move(dragStore, at != null && at != dragStore && at.item.id == dragStore.item.id ? at.slot : cell)) { drag = DragKind.None; SaveSystem.SaveStorage(); }
                        else ch.Msg(Loc.T("Sem se předmět nevejde."));
                    }
                    else if (drag == DragKind.Equip) ch.Msg(Loc.T("Nejdřív předmět sundej do inventáře."));
                    else if (drag == DragKind.None && at != null) { drag = DragKind.Store; dragStore = at; }
                }
                else if (cl == 2 && at != null && drag == DragKind.None)
                {
                    if (storeInv.TransferAuto(ch.inv, at)) { SaveSystem.SaveStorage(); ch.Changed(); }
                    else ch.Msg(Loc.T("V inventáři není místo."), new Color(1f, 0.5f, 0.4f));
                }
            }
            GUI.Label(new Rect(storeRect.x + 12, storeRect.yMax - 40, storeRect.width - 24, 34),
                "<color=#bbb>" + Loc.T("Sdílený všemi postavami. PTM = do inventáře") + "</color>", UIStyle.labelSmall);
        }

        /// <summary>Malý zámek v rohu políčka (zamčený předmět).</summary>
        static void DrawLock(Rect r)
        {
            var gold = new Color(1f, 0.82f, 0.35f);
            UIStyle.Fill(new Rect(r.x - 1, r.y + r.height * 0.42f - 1, r.width + 2, r.height * 0.58f + 2), new Color(0f, 0f, 0f, 0.8f));
            UIStyle.Fill(new Rect(r.x, r.y + r.height * 0.42f, r.width, r.height * 0.58f), gold);
            UIStyle.DrawBorder(new Rect(r.x + r.width * 0.2f, r.y, r.width * 0.6f, r.height * 0.5f), gold);
        }

        /// <summary>v0.18.0 (U6): odpad = výbava bez vylepšení a bonusů, kterou postava nemůže nosit nebo je o 15+ levelů slabší; nezamčená.</summary>
        public static bool IsJunk(ItemInstance it, PlayerData pd)
        {
            var d = it?.Def;
            if (d == null || !d.IsEquip || it.locked || Legend.Bound(it) || it.plus > 0 || it.bonuses.Count > 0 || (it.gems != null && it.gems.Count > 0)) return false;
            return !d.AllowsJob(pd.job) || !DB.SlotUsable(pd.job, d.Slot) || d.level + 15 <= pd.level;
        }

        float junkConfirmUntil;
        void SellJunk()
        {
            var ch = player.ch;
            var list = new List<InvEntry>();
            foreach (var e in ch.data.inventory) if (IsJunk(e.item, ch.data) && !Trade.Offered(e)) list.Add(e);
            if (list.Count == 0) { ch.Msg(Loc.T("Nemáš žádný odpad k prodeji."), new Color(0.85f, 0.85f, 0.85f)); return; }
            long sum = 0;
            foreach (var e in list) { sum += (long)e.item.Def.SellPrice * e.item.count; ch.inv.RemoveEntry(e); }
            ch.data.yang += sum;
            ch.Msg(Loc.T("Prodán odpad: ") + list.Count + Loc.T(" ks za ") + Loc.Money(sum) + ".", UIStyle.goldC);
            Sfx.Play(SfxId.Coin, 0.7f);
            ch.Changed();
        }

        // v0.18.0 (U6): Shift + klik na zboží = okno s množstvím
        ItemDef qtyItem; int qtyN = 1; string qtyText = "1";
        public static int TestJunkCount(PlayerData pd) { int n = 0; foreach (var e in pd.inventory) if (IsJunk(e.item, pd)) n++; return n; }
        public void TestSellJunk() => SellJunk();

        void DrawQtyDialog()
        {
            if (qtyItem == null || shopNpc == null) { qtyItem = null; return; }
            var ch = player.ch;
            int max = Mathf.Max(1, Mathf.Min(qtyItem.maxStack, qtyItem.price > 0 ? (int)System.Math.Min(int.MaxValue, ch.data.yang / qtyItem.price) : qtyItem.maxStack));
            var r = new Rect(shopRect.x + shopRect.width / 2 - 120, shopRect.y + 120, 240, 132);
            UIStyle.DropShadow(r);
            GUI.Box(r, GUIContent.none, UIStyle.panel);
            Mark(r);
            GUI.Label(new Rect(r.x + 10, r.y + 8, r.width - 20, 20), qtyItem.name, UIStyle.labelSmallCenter);
            int before = qtyN;
            if (GUI.Button(new Rect(r.x + 14, r.y + 34, 30, 24), "−", UIStyle.buttonSmall)) qtyN--;
            string nt = UIStyle.TextField(new Rect(r.x + 50, r.y + 34, 80, 24), qtyText, 4, GUI.skin.textField);
            if (nt != qtyText) { qtyText = nt; if (int.TryParse(nt, out int typed)) qtyN = typed; }
            if (GUI.Button(new Rect(r.x + 136, r.y + 34, 30, 24), "+", UIStyle.buttonSmall)) qtyN++;
            if (GUI.Button(new Rect(r.x + 172, r.y + 34, 54, 24), Loc.T("Max"), UIStyle.buttonSmall)) qtyN = max;
            qtyN = Mathf.Clamp(qtyN, 1, Mathf.Max(1, qtyItem.maxStack));
            if (qtyN != before && nt == qtyText) qtyText = qtyN.ToString();
            long cost = (long)qtyItem.price * qtyN;
            UIStyle.Shadow(new Rect(r.x + 10, r.y + 64, r.width - 20, 20), Loc.T("Cena: ") + Loc.Money(cost), UIStyle.labelSmallCenter, cost <= ch.data.yang ? UIStyle.goldC : new Color(1f, 0.5f, 0.4f));
            if (GUI.Button(new Rect(r.x + 14, r.y + 94, 100, 26), Loc.T("Koupit"), UIStyle.button)) { Buy(qtyItem, qtyN); qtyItem = null; }
            if (GUI.Button(new Rect(r.xMax - 114, r.y + 94, 100, 26), Loc.T("Zrušit"), UIStyle.button)) qtyItem = null;
        }

        /// <summary>v0.29.1: předmět nabídnutý druhému hráči nejde mezitím prodat ani uložit do skladu.</summary>
        bool InTrade(InvEntry e)
        {
            if (!Trade.Offered(e)) return false;
            player.ch.Msg(Loc.T("Předmět právě nabízíš druhému hráči."), new Color(1f, 0.75f, 0.4f));
            return true;
        }

        void Sell(InvEntry e)
        {
            if (InTrade(e)) return;
            if (Legend.Bound(e.item)) { player.ch.Msg(Loc.T("Legendární zbraň patří jen tobě."), new Color(1f, 0.75f, 0.4f)); return; }
            if (e.item.locked) { player.ch.Msg(Loc.T("Předmět je zamčený (Ctrl + PTM odemkne)."), new Color(1f, 0.75f, 0.4f)); return; }
            var d = e.item.Def;
            int price = d.SellPrice * e.item.count;
            player.ch.inv.RemoveEntry(e);
            player.ch.data.yang += price;
            player.ch.Msg(Loc.T("Prodáno: ") + e.item.DisplayName + Loc.T(" za ") + Loc.Money(price) + ".", UIStyle.goldC);
            player.ch.Changed();
        }

        // ---------- Obchod: mřížka jako inventář (5 sloupců, předměty 1–3 políčka), stránky po 9 řádcích ----------
        const int ShopCols = 5, ShopRows = 9;
        int shopPage; Npc shopPageNpc; float shopW = 190;
        ItemDef shopDrag; Vector2 shopDragFrom; static GUIStyle shopHint;

        /// <summary>Rozmístí zboží do mřížky (po sloupcích shora, jako v inventáři). Vrací (stránka, buňka) pro každý předmět.</summary>
        static List<(int page, int cell)> ShopLayout(string[] items)
        {
            var res = new List<(int, int)>();
            var used = new List<bool[]>();
            foreach (var id in items)
            {
                var d = DB.Item(id);
                int h = d != null ? Mathf.Clamp(d.height, 1, ShopRows) : 1;
                bool placed = false;
                for (int pg = 0; !placed; pg++)
                {
                    if (pg >= used.Count) used.Add(new bool[ShopCols * ShopRows]);
                    var u = used[pg];
                    for (int cell = 0; cell < u.Length && !placed; cell++)
                    {
                        int c = cell % ShopCols, r = cell / ShopCols;
                        if (r + h > ShopRows) continue;
                        bool free = true;
                        for (int k = 0; k < h; k++) if (u[(r + k) * ShopCols + c]) { free = false; break; }
                        if (!free) continue;
                        for (int k = 0; k < h; k++) u[(r + k) * ShopCols + c] = true;
                        res.Add((pg, cell)); placed = true;
                    }
                }
            }
            return res;
        }

        void DrawShop()
        {
            bool open = true;
            var items = shopNpc.shopItems;
            var layout = ShopLayout(items);
            int pages = 1; foreach (var l in layout) pages = Mathf.Max(pages, l.page + 1);
            if (shopPageNpc != shopNpc)
            {
                shopPage = 0; shopPageNpc = shopNpc;
                // okno je široké jako mřížka, ale delší jméno obchodníka se musí vejít vedle křížku
                shopW = Mathf.Max(ShopCols * 32 + 30, UIStyle.title.CalcSize(new GUIContent(shopNpc.npcName)).x + 52);
            }
            shopPage = Mathf.Clamp(shopPage, 0, pages - 1);
            shopRect.width = shopW;
            shopRect.height = 84 + ShopRows * 32 + (pages > 1 ? 28 : 0) + 32;
            Window(ref shopRect, 4, shopNpc.npcName, ref open);
            if (!open) { shopNpc = null; shopDrag = null; return; }
            float gx = shopRect.x + Mathf.Round((shopRect.width - ShopCols * 32) / 2), gy = shopRect.y + 62;
            if (shopHint == null) shopHint = new GUIStyle(UIStyle.labelSmallCenter) { wordWrap = true };
            GUI.Label(new Rect(shopRect.x + 8, shopRect.y + 28, shopRect.width - 16, 32), Loc.T("LTM = koupit (Shift = počet kusů), přetáhni předmět sem = prodat"), shopHint);
            if (Event.current.type == EventType.Repaint)
                for (int cell = 0; cell < ShopCols * ShopRows; cell++)
                    GUI.Box(new Rect(gx + cell % ShopCols * 32, gy + cell / ShopCols * 32, 32, 32), GUIContent.none, UIStyle.slot);
            for (int i = 0; i < items.Length; i++)
            {
                var d = DB.Item(items[i]);
                if (d == null || layout[i].page != shopPage) continue;
                int cell = layout[i].cell;
                var r = new Rect(gx + cell % ShopCols * 32, gy + cell / ShopCols * 32, 32, 32 * Mathf.Clamp(d.height, 1, ShopRows));
                if (Event.current.type == EventType.Repaint)
                {
                    GUI.DrawTexture(new Rect(r.x + 1, r.y + 1, r.width - 2, r.height - 2), Icons.Item(d), ScaleMode.ScaleToFit);
                    if (SettingsUI.BetterArrow && d.IsEquip && IsBetter(ShopSample(d))) betterArrows.Add(r);
                }
                if (r.Contains(Event.current.mousePosition) && shopDrag == null) Tip(new ItemInstance(d.id), d.price, true);
                var e = Event.current;
                if (e.type == EventType.MouseDown && e.button == 0 && r.Contains(e.mousePosition) && drag == DragKind.None && qtyItem == null)
                {
                    shopDrag = d; shopDragFrom = e.mousePosition; e.Use();
                }
            }
            FlushBetterArrows();
            if (pages > 1)
            {
                float py = gy + ShopRows * 32 + 4;
                for (int p = 0; p < pages; p++)
                    if (GUI.Button(new Rect(shopRect.center.x - pages * 17 + p * 34, py, 30, 22), p == shopPage ? "<b>" + (p + 1) + "</b>" : (p + 1).ToString(), UIStyle.buttonSmall)) shopPage = p;
            }
            {   // v0.18.0 (U6): prodej odpadu – druhý klik do 3 s potvrdí
                int junk = 0; long junkSum = 0;
                foreach (var je in player.ch.data.inventory) if (IsJunk(je.item, player.ch.data) && !Trade.Offered(je)) { junk++; junkSum += (long)je.item.Def.SellPrice * je.item.count; }
                var jr = new Rect(shopRect.x + 10, shopRect.yMax - 36, shopRect.width - 20, 26);
                bool confirm = Time.unscaledTime < junkConfirmUntil;
                string jl = junk == 0 ? Loc.T("Žádný odpad") : confirm ? Loc.T("Opravdu? ") + Loc.Money(junkSum) : Loc.T("Prodat odpad") + " (" + junk + ")";
                GUI.enabled = junk > 0 && qtyItem == null;
                if (GUI.Button(jr, jl, UIStyle.buttonSmall))
                {
                    if (confirm) { SellJunk(); junkConfirmUntil = 0f; }
                    else junkConfirmUntil = Time.unscaledTime + 3f;
                }
                GUI.enabled = true;
                if (jr.Contains(Event.current.mousePosition) && junk > 0) tipText = Loc.T("Výbava bez vylepšení a bonusů, kterou nemůžeš nosit nebo je o 15+ levelů slabší. Zamčené předměty (Ctrl + PTM) se neprodají.");
            }
            if (drag == DragKind.Inv && dragEntry != null && Click(shopRect) == 1) { Sell(dragEntry); drag = DragKind.None; }
            DrawQtyDialog();
        }

        /// <summary>Nákup z obchodu: klik (bez pohybu myši) nebo přetažení do inventáře. Volá se na konci průchodu UI.</summary>
        void ShopDragTick()
        {
            if (shopDrag == null) return;
            var e = Event.current;
            if (e.type == EventType.Repaint)
            {
                var mp = e.mousePosition;
                GUI.DrawTexture(new Rect(mp.x - 16, mp.y - 16, 32, 32 * Mathf.Min(3, shopDrag.height)), Icons.Item(shopDrag), ScaleMode.ScaleToFit);
            }
            if (e.type == EventType.MouseUp && e.button == 0)
            {
                bool click = (e.mousePosition - shopDragFrom).sqrMagnitude < 36f;
                if (click && e.shift && shopDrag.Stackable) { qtyItem = shopDrag; qtyN = 10; qtyText = "10"; }
                else if (click || (showInv && InvVisual.Contains(e.mousePosition))) Buy(shopDrag, 1);
                shopDrag = null; e.Use();
            }
            if (shopNpc == null) shopDrag = null;
        }

        void Buy(ItemDef d, int n)
        {
            var ch = player.ch;
            long cost = (long)d.price * n;
            if (ch.data.yang < cost) { ch.Msg(Loc.T("Nemáš dost lun."), new Color(1f, 0.5f, 0.4f)); return; }
            var it = new ItemInstance(d.id, n);
            if (!ch.inv.HasSpaceFor(it)) { ch.Msg(Loc.T("Inventář je plný."), new Color(1f, 0.5f, 0.4f)); return; }
            ch.data.yang -= cost;
            ch.inv.Add(it);
            ch.Msg(Loc.T("Koupeno: ") + d.name + (n > 1 ? " ×" + n : "") + Loc.T(" za ") + Loc.Money(cost) + ".", UIStyle.goldC);
            ch.Changed();
        }

        bool CheckBox(Rect r, bool v, string text) => UIStyle.CheckBox(r, v, text);

        // ---------- Kovář ----------
        void DrawSmith()
        {
            Window(ref smithRect, 5, Loc.T("Kovář – vylepšení"), ref showSmith);
            var ch = player.ch;
            float x = smithRect.x + 12, y = smithRect.y + 32, w = smithRect.width - 24;
            var slotR = new Rect(x + w / 2 - 16, y, 32, 64);   // mřížka 2 × 1
            GUI.Box(slotR, GUIContent.none, UIStyle.slot);
            bool exists = smithItem != null && (ch.data.inventory.Exists(e => e.item == smithItem) || System.Array.IndexOf(ch.data.equipment, smithItem) >= 0);
            if (!exists) smithItem = null;
            if (smithItem != null)
            {
                DrawItem(new Rect(slotR.x, slotR.y, 32, 32 * Mathf.Min(2, smithItem.Def.height)), smithItem);
                if (slotR.Contains(Event.current.mousePosition)) Tip(smithItem);
            }
            int sc = Click(slotR);
            if (sc == 1 || sc == 2)
            {
                if (drag == DragKind.Inv && dragEntry != null && dragEntry.item.Def.IsEquip) { smithItem = dragEntry.item; drag = DragKind.None; }
                else if (drag == DragKind.Equip) { smithItem = ch.data.equipment[dragEquip]; drag = DragKind.None; }
                else if (smithItem != null) { smithItem = null; smithResult = ""; }   // klik na obsazené políčko předmět vyndá
            }
            if (Event.current.type == EventType.Repaint) UIStyle.Fill(new Rect(slotR.x + 1, slotR.center.y, 30, 1), new Color(0f, 0f, 0f, 0.35f));   // dělení na 2 políčka
            y += 70;
            if (smithItem == null)
            {
                GUI.Label(new Rect(x, y, w, 40), Loc.T("Přetáhni sem zbraň nebo zbroj (nebo PTM na předmět v inventáři)."), UIStyle.labelSmall);
            }
            else
            {
                var d = smithItem.Def;
                if (smithItem.plus >= DB.MaxPlus) GUI.Label(new Rect(x, y, w, 20), smithItem.DisplayName + Loc.T(" je už na maximu."), UIStyle.label);
                else
                {
                    int cost = DB.RefineCost(d, smithItem.plus);
                    int chance = DB.RefineChance[smithItem.plus];
                    string mat = DB.RefineMaterial(d);
                    int matN = DB.RefineMaterialCount(smithItem.plus);
                    string up = smithItem.DisplayName + "  →  <color=#f2cc73>" + d.name + "+" + (smithItem.plus + 1) + "</color>";
                    float uh = Mathf.Max(18, UIStyle.label.CalcHeight(new GUIContent(up), w));   // dlouhé jméno se zalomí na 2 řádky
                    GUI.Label(new Rect(x, y, w, uh), up, UIStyle.label); y += uh + 2;
                    GUI.Label(new Rect(x, y, w, 18), Loc.T("Šance na úspěch: <b>") + chance + " %</b>", UIStyle.label); y += 18;
                    GUI.Label(new Rect(x, y, w, 18), Loc.T("Cena: ") + Loc.Money(cost) + (ch.data.yang < cost ? Loc.T(" <color=#ff6655>(málo)</color>") : ""), UIStyle.label); y += 18;
                    if (matN > 0)
                    {
                        int have = ch.inv.Count(mat);
                        GUI.Label(new Rect(x, y, w, 18), Loc.T("Materiál: ") + DB.Item(mat).name + " ×" + matN + Loc.T(" (máš ") + have + ")", UIStyle.label); y += 18;
                    }
                    int bless = ch.inv.Count("blessing_scroll");
                    if (bless > 0) { smithUseBless = CheckBox(new Rect(x, y, w, 20), smithUseBless, Loc.T("Použít Svitek ochrany (") + bless + ")"); y += 24; }
                    else if (Legend.Bound(smithItem)) { GUI.Label(new Rect(x, y, w, 18), "<color=#f2cc73>" + Loc.T("Při neúspěchu zbraň ztratí jen 1 stupeň.") + "</color>", UIStyle.labelSmall); y += 18; }
                    else { GUI.Label(new Rect(x, y, w, 18), Loc.T("<color=#ff9977>Při neúspěchu se předmět zničí!</color>"), UIStyle.labelSmall); y += 18; }
                    if (GUI.Button(new Rect(x + w / 2 - 50, y + 4, 100, 26), Loc.T("Vylepšit"), UIStyle.button))
                    {
                        var res = ch.Refine(smithItem, smithUseBless && bless > 0);
                        switch (res)
                        {
                            case RefineResult.Success: smithResult = Loc.T("Vylepšení se podařilo! ") + smithItem.DisplayName; smithResultColor = new Color(0.5f, 1f, 0.5f); FX.Burst(player.transform.position + Vector3.up, UIStyle.goldC, 20, 3f); Sfx.Play(SfxId.Refine); break;
                            case RefineResult.FailDowngraded: Sfx.Play(SfxId.RefineFail); smithResult = Legend.Bound(smithItem) ? Loc.T("Nepovedlo se… Zbraň ztratila 1 stupeň.") : Loc.T("Nepovedlo se… Svitek ochránil předmět (−1)."); smithResultColor = new Color(1f, 0.8f, 0.4f); break;
                            case RefineResult.FailDestroyed: Sfx.Play(SfxId.RefineFail); smithResult = Loc.T("Nepovedlo se! Předmět se rozpadl."); smithResultColor = new Color(1f, 0.4f, 0.3f); smithItem = null; break;
                            case RefineResult.NotEnoughYang: smithResult = Loc.T("Nemáš dost lun."); smithResultColor = new Color(1f, 0.5f, 0.4f); break;
                            case RefineResult.NotEnoughMaterial: smithResult = Loc.T("Chybí materiál."); smithResultColor = new Color(1f, 0.5f, 0.4f); break;
                            default: smithResult = Loc.T("Nelze vylepšit."); smithResultColor = Color.white; break;
                        }
                        smithResultT = Time.time;
                        ch.Msg(smithResult, smithResultColor);
                    }
                }
            }
            if (Time.time - smithResultT < 5f && smithResult != "")
                UIStyle.Shadow(new Rect(smithRect.x, smithRect.yMax - 26, smithRect.width, 20), smithResult, UIStyle.labelCenter, smithResultColor);
        }

        // ---------- Dialog s NPC ----------
        float teleDialogH = 260f;   // výška dialogu Teleportéra podle počtu cílů (z minulého snímku)
        void DrawDialog()
        {
            bool open = true;
            var n = dialogNpc;
            dialogRect.height = showQuest ? 340 : legendOpen ? 420 : n.kind == NpcKind.Stablemaster ? (player.ch.data.horseQuest == 2 && player.ch.data.level >= LocalPlayer.RideQuestLevel ? 430 : 300) : n.kind == NpcKind.SkillTeacher || n.kind == NpcKind.OldWoman ? 300 : n.kind == NpcKind.Teleporter ? teleDialogH : n.kind == NpcKind.DungeonGuard ? 390 : n.kind == NpcKind.Fisherman || n.kind == NpcKind.Miner || n.kind == NpcKind.ArenaMaster ? 300 : n.kind == NpcKind.Cook ? 480 : 240;
            dialogRect.width = n.kind == NpcKind.Cook ? 560 : n.kind == NpcKind.Stablemaster ? 460 : 400;   // v0.27.0: recepty potřebují širší okno
            Window(ref dialogRect, 6, n.npcName, ref open);
            if (!open) { dialogNpc = null; return; }
            float x = dialogRect.x + 14, y = dialogRect.y + 34, w = dialogRect.width - 28;
            if (showQuest) { DrawQuestDialog(x, y, w); return; }
            float by = dialogRect.yMax - 40;
            if (n.kind == NpcKind.SkillTeacher) { DrawSkillTeacher(x, y, w, by); return; }
            if (n.kind == NpcKind.OldWoman) { DrawOldWoman(x, y, w, by); return; }
            if (n.kind == NpcKind.Stablemaster) { DrawStablemaster(x, y, w, by); return; }
            if (n.kind == NpcKind.DungeonGuard) { DrawDungeonGuard(n, x, y, w, by); return; }
            if (legendOpen) { DrawLegend(x, y, w, by); return; }   // v0.28.0 (H3)
            if (n.kind == NpcKind.Cook) { DrawCook(n, x, y, w, by); return; }   // v0.27.0 (E6)
            GUI.Label(new Rect(x, y, w, by - y - 8), n.Greeting, UIStyle.label);
            if (n.kind == NpcKind.NoticeBoard)   // v0.21.0 (K10)
                GUI.Label(new Rect(x, by - 30, w, 20), "<color=#aaccff>" + (player.ch.data.dailyState == 2 && player.ch.data.dailyDay == Quests.Today ? Loc.T("Dnešní úkol máš splněný. ") : "") + Loc.T("Nový denní úkol za: ") + "<b>" + Quests.DailyLeftText() + "</b></color>", UIStyle.label);
            // v0.20.0: tlačítka vedle sebe (dřív se „Obchod“ a „Úkoly“ u obchodníků překrývaly)
            float bx = x;
            if (n.shopItems != null) { if (GUI.Button(new Rect(bx, by, 110, 28), Loc.T("Obchod"), UIStyle.button)) { shopNpc = n; dialogNpc = null; showInv = true; return; } bx += 116; }
            if (n.kind == NpcKind.Blacksmith && GUI.Button(new Rect(x, by - 34, 166, 28), Loc.T("Legendární zbraň"), UIStyle.button)) { legendOpen = true; return; }
            if (n.kind == NpcKind.Blacksmith) { if (GUI.Button(new Rect(bx, by, 130, 28), Loc.T("Vylepšit předmět"), UIStyle.button)) { OpenSmith(n); return; } bx += 136; }
            bool questNpc = n.kind == NpcKind.Guard || Quests.MarkFor(n, player.ch) != Quests.Mark.None;
            if (questNpc) { if (GUI.Button(new Rect(bx, by, 110, 28), Loc.T("Úkoly"), UIStyle.button)) { questSel = null; showQuest = true; return; } bx += 116; }
            if (n.kind == NpcKind.Storekeeper && GUI.Button(new Rect(bx, by, 130, 28), Loc.T("Otevřít sklad"), UIStyle.button)) { OpenStorage(n); return; }
            if (n.kind == NpcKind.Teleporter)
            {
                var here = WorldMap.At(n.transform.position);
                // cíle hned pod textem: 1. sloupec vesnice / Údolí orků / Podzemí Nevreth, 2. sloupec (v údolí) ostatní tábořiště
                float textH = UIStyle.label.CalcHeight(new GUIContent(n.Greeting), w);
                float top = y + textH + 10, ty = top;
                bool twoCol = here.IsValley;
                float bw = twoCol ? (w - 6) / 2f : 230f;
                foreach (var m in WorldMap.All)
                {
                    if (m == here || m.IsDungeon) continue;
                    bool locked = m.IsValley && player.ch.data.level < WorldMap.ValleyMinLevel || m.IsKaleth && player.ch.data.level < Kaleth.MinLevel || m.IsForest && player.ch.data.level < Forest.MinLevel;
                    string label = m.IsValley ? (locked ? Loc.T("Údolí Puertono (od Lv 30)") : Loc.T("Do: Údolí Puertono (Lv 30+)"))
                                 : m.IsForest ? (locked ? Loc.T("Les šepotů (od Lv 60)") : Loc.T("Do: Les šepotů (Lv 60+)"))
                                 : m.IsKaleth ? (locked ? Loc.T("Přístav Kaleth (od Lv 40)") : Loc.T("Do: Přístav Kaleth (Lv 40+)")) : Loc.T("Do: ") + m.villageName;
                    if (GUI.Button(new Rect(x, ty, bw, 28), label, UIStyle.button))
                    {
                        if (locked) { player.ch.Msg(m.IsForest ? Loc.T("Do Lesa šepotů tě pustím až od levelu 60. Stromy tam nespí.") : m.IsKaleth ? Loc.T("Do Přístavu Kaleth tě pustím až od levelu 40.") : Loc.T("Do Údolí Puertono tě pustím až od levelu 30. Orkové tam nikoho nešetří."), new Color(1f, 0.6f, 0.4f)); return; }
                        player.TeleportTo(m.townSpawn + new Vector3(Random.Range(-2f, 2f), 0, Random.Range(-2f, 2f)), 0f);
                        player.ch.Msg(Loc.T("Teleportován do: ") + (m.IsValley || m.IsForest ? m.mapName : m.villageName), new Color(0.6f, 0.9f, 1f));
                        if (m.IsKaleth) player.ch.Msg(Loc.T("Přístav Kaleth: u moře rybaření (rybář Omar u západního mola), na severovýchodě Doly Kalethu, na severozápadě aréna a na severu Pohřebiště kolosů se světovým bossem."), new Color(1f, 0.85f, 0.5f));
                        if (m.IsForest) player.ch.Msg(Loc.T("Drž se cest. Některé stromy a pařezy jen spí a probudí se, když projdeš blízko. Uprostřed lesa stojí Strom duší."), new Color(0.65f, 1f, 0.85f));
                        if (m.IsValley) player.ch.Msg(Loc.T("Jsi na okraji údolí, tady jsou orkové nejslabší. Nejsilnější jsou uprostřed u chrámu. Další Teleportéři stojí na severu, východě a západě."), new Color(1f, 0.85f, 0.5f));
                        Sfx.Play(SfxId.Teleport);
                        dialogNpc = null; return;
                    }
                    ty += 32;
                }
                float vy = top;
                if (twoCol)
                {
                    int cur = OrcValleyBuilder.NearestTeleporter(n.transform.position);
                    for (int i = 0; i < OrcValleyBuilder.TeleporterLocal.Length; i++)
                    {
                        if (i == cur) continue;
                        if (GUI.Button(new Rect(x + bw + 6, vy, bw, 28), Loc.T("Do: ") + Loc.T(OrcValleyBuilder.TeleporterNames[i]), UIStyle.button))
                        {
                            player.TeleportTo(WorldMap.GroundAt(OrcValleyBuilder.TeleporterWorld(i) + new Vector3(Random.Range(-2f, 2f), 0, 3f)), 0f);
                            player.ch.Msg(Loc.T("Teleportován do: ") + Loc.T(OrcValleyBuilder.TeleporterNames[i]), new Color(0.6f, 0.9f, 1f));
                            Sfx.Play(SfxId.Teleport);
                            dialogNpc = null; return;
                        }
                        vy += 32;
                    }
                }
                teleDialogH = Mathf.Max(ty, vy) - dialogRect.y + 44;
            }
            if (GUI.Button(new Rect(dialogRect.xMax - 124, by, 110, 28), Loc.T("Sbohem"), UIStyle.button)) dialogNpc = null;
        }

        /// <summary>Strážce podzemí (Soden) → Podzemí Nevreth: od levelu 20 a po úkolu „Co je pod námi“.</summary>
        public bool TryEnterDungeon()
        {
            if (DungeonGate.TryEnter(player, Dungeon.MapIndex, out string why)) return true;
            player.ch.Msg(why, new Color(1f, 0.6f, 0.4f));
            return false;
        }

        /// <summary>v0.19.0: strážce vchodu do dungeonu – popis, level a otázka, zda vstoupit.</summary>
        void DrawDungeonGuard(Npc n, float x, float y, float w, float by)
        {
            if (coinShopOpen) { DrawCoinShop(x, y, w, by); return; }
            int d = n.gateDungeon;
            string txt = DungeonGate.Description(d);
            if (d == Mine.MapIndex && Mine.State == Mine.RunState.Running) txt += Loc.T("\n\nV dolech právě probíhá výprava – můžeš se k ní připojit.");
            GUI.Label(new Rect(x, y, w, by - y - 100), txt, UIStyle.label);
            // v0.28.0 (H1): těžká verze
            bool tree = d == SoulTree.MapIndex; string hardWhy = "";
            bool hardOk = !tree && HardMode.Unlocked(player, d, out hardWhy);
            if (HardMode.On(d)) hardWhy = null;
            GUI.Label(new Rect(x, by - 98, w, 36), "<color=" + (hardOk ? "#ff9977" : "#999999") + ">" + (tree ? "" : hardOk ? HardMode.Describe(d) : hardWhy ?? HardMode.Describe(d)) + "</color>", UIStyle.labelSmall);
            bool gen = GUI.enabled; GUI.enabled = gen && hardOk;
            bool goHard = !tree && GUI.Button(new Rect(x, by - 60, 220, 26), Loc.T("Vstoupit do těžké verze"), UIStyle.button);
            GUI.enabled = gen;
            if (goHard)
            {
                if (DungeonGate.TryEnter(player, d, out string whyH, true)) dialogNpc = null;
                else player.ch.Msg(whyH, new Color(1f, 0.6f, 0.4f));
                return;
            }
            UIStyle.Shadow(new Rect(x, by - 28, w, 22), "<b>" + DungeonGate.Question(d) + "</b>", UIStyle.label, UIStyle.goldC);
            if (GUI.Button(new Rect(x, by, 150, 28), Loc.T("Ano, vstoupit"), UIStyle.button))
            {
                if (DungeonGate.TryEnter(player, d, out string why)) dialogNpc = null;
                else player.ch.Msg(why, new Color(1f, 0.6f, 0.4f));
                return;
            }
            if (GUI.Button(new Rect(x + 156, by, 100, 28), Loc.T("Mince (") + player.ch.inv.Count(CoinShop.CoinId) + ")", UIStyle.button)) { coinShopOpen = true; return; }   // v0.27.0 (E5)
            if (GUI.Button(new Rect(dialogRect.xMax - 124, by, 110, 28), Loc.T("Ne, sbohem"), UIStyle.button)) dialogNpc = null;
        }

        // v0.27.0 (E5): obchod za dungeonové mince u strážce dungeonu
        bool coinShopOpen;
        Vector2 coinScroll;
        void DrawCoinShop(float x, float y, float w, float by)
        {
            int have = player.ch.inv.Count(CoinShop.CoinId);
            UIStyle.Shadow(new Rect(x, y, w, 20), "<b>" + Loc.T("Dungeonové mince: ") + have + "</b>", UIStyle.label, UIStyle.goldC);
            var offers = CoinShop.Offers(player.ch.data);
            var view = new Rect(x, y + 26, w, by - y - 34);
            var content = new Rect(0, 0, w - 18, offers.Count * 30);
            coinScroll = GUI.BeginScrollView(view, coinScroll, content);
            for (int i = 0; i < offers.Count; i++)
            {
                var o = offers[i];
                var it = new ItemInstance(o.id, o.count, o.plus);
                var def = it.Def;
                if (def == null) continue;
                var row = new Rect(0, i * 30, content.width, 28);
                DrawItem(new Rect(row.x, row.y, 26, 26), it);
                if (new Rect(row.x, row.y, 26, 26).Contains(Event.current.mousePosition) && Event.current.type == EventType.Repaint) { tipItem = it; tipPrice = 0; tipBuy = false; }
                GUI.Label(new Rect(row.x + 32, row.y + 3, row.width - 150, 22), def.name + (o.plus > 0 ? " +" + o.plus : "") + (o.count > 1 ? " ×" + o.count : ""), UIStyle.label);
                GUI.enabled = have >= o.cost;
                if (GUI.Button(new Rect(row.xMax - 110, row.y, 110, 26), o.cost + " " + Loc.T("mincí"), UIStyle.buttonSmall))
                {
                    string err = CoinShop.Buy(player, o);
                    if (err != null) player.ch.Msg(err, new Color(1f, 0.6f, 0.4f));
                    else player.ch.Msg(Loc.T("Koupeno: ") + def.name, UIStyle.goldC);
                }
                GUI.enabled = true;
            }
            GUI.EndScrollView();
            if (GUI.Button(new Rect(x, by, 110, 28), Loc.T("Zpět"), UIStyle.button)) coinShopOpen = false;
            if (GUI.Button(new Rect(dialogRect.xMax - 124, by, 110, 28), Loc.T("Sbohem"), UIStyle.button)) { dialogNpc = null; coinShopOpen = false; }
        }
        public void TestCoinShop(bool on) { coinShopOpen = on; }

        // v0.27.0 (E6): kuchařka – seznam receptů, suroviny (zeleně = máš), tlačítko Uvařit
        Vector2 cookScroll;
        void DrawCook(Npc n, float x, float y, float w, float by)
        {
            var ch = player.ch;
            float th = UIStyle.label.CalcHeight(new GUIContent(n.Greeting), w);
            GUI.Label(new Rect(x, y, w, th), n.Greeting, UIStyle.label);
            y += th + 6;
            var view = new Rect(x, y, w, by - y - 8);
            var content = new Rect(0, 0, w - 18, Cooking.Meals.Length * 62);
            cookScroll = GUI.BeginScrollView(view, cookScroll, content);
            for (int i = 0; i < Cooking.Meals.Length; i++)
            {
                var m = Cooking.Meals[i];
                var it = new ItemInstance(m.id, 1);
                float ry = i * 62;
                var ir = new Rect(0, ry + 8, 30, 30);
                DrawItem(ir, it);
                if (ir.Contains(Event.current.mousePosition) && Event.current.type == EventType.Repaint) { tipItem = it; tipPrice = 0; tipBuy = false; }
                GUI.Label(new Rect(36, ry, content.width - 108, 20), "<b>" + Loc.T(m.name) + "</b>", UIStyle.label);
                GUI.Label(new Rect(36, ry + 19, content.width - 108, 20), "<size=11><color=#9fd89f>" + Cooking.Effects(m) + "</color></size>", UIStyle.label);
                var sb = new System.Text.StringBuilder();
                foreach (var (id, c) in m.need)
                {
                    int have = ch.inv.Count(id);
                    sb.Append(have >= c ? "<color=#8fd88f>" : "<color=#ff8866>").Append(DB.Item(id)?.name ?? id).Append(" ").Append(have).Append("/").Append(c).Append("</color>, ");
                }
                sb.Append(ch.data.yang >= m.yang ? "<color=#f2cc73>" : "<color=#ff8866>").Append(m.yang.ToString("N0")).Append(Loc.T(" Lun")).Append("</color>");
                GUI.Label(new Rect(36, ry + 37, content.width - 108, 20), "<size=11>" + sb + "</size>", UIStyle.label);
                GUI.enabled = Cooking.CanCook(ch, m);
                if (GUI.Button(new Rect(content.width - 104, ry + 14, 100, 28), Loc.T("Uvařit"), UIStyle.button))
                {
                    string err = Cooking.Cook(player, m);
                    player.ch.Msg(err ?? Loc.T("Uvařeno: ") + Loc.T(m.name), err != null ? new Color(1f, 0.6f, 0.4f) : UIStyle.goldC);
                }
                GUI.enabled = true;
            }
            GUI.EndScrollView();
            if (GUI.Button(new Rect(dialogRect.xMax - 124, by, 110, 28), Loc.T("Sbohem"), UIStyle.button)) dialogNpc = null;
        }

        /// <summary>Mistr dovedností: na levelu 5 si hráč vybere jednu ze dvou skupin dovedností svého povolání.</summary>
        void DrawSkillTeacher(float x, float y, float w, float by)
        {
            var ch = player.ch; var d = ch.data;
            if (GUI.Button(new Rect(dialogRect.xMax - 124, by, 110, 28), Loc.T("Sbohem"), UIStyle.button)) { dialogNpc = null; return; }
            if (d.skillGroup != 0)
            {
                GUI.Label(new Rect(x, y, w, 120), Loc.T("Už sis vybral cestu: <b><color=#f2cc73>") + DB.GroupName(d.job, d.skillGroup) + "</color></b>.\n\n" +
                    DB.GroupInfo[d.job][d.skillGroup - 1] + Loc.T("\n\nCvič své dovednosti v okně K."), UIStyle.label);
                return;
            }
            if (d.level < 5)
            {
                GUI.Label(new Rect(x, y, w, 120), dialogNpc.Greeting + Loc.T("\n\n<color=#ff8866>Vrať se, až dosáhneš levelu 5.</color>"), UIStyle.label);
                return;
            }
            GUI.Label(new Rect(x, y, w, 40), Loc.T("Vyber si svou cestu (volba je trvalá):"), UIStyle.label);
            float cw = (w - 10) / 2f;
            for (int g = 1; g <= 2; g++)
            {
                float cx = x + (g - 1) * (cw + 10);
                GUI.Label(new Rect(cx, y + 30, cw, 20), "<b><color=#f2cc73>" + DB.GroupName(d.job, g) + "</color></b>", UIStyle.label);
                string names = "";
                foreach (var s in DB.SkillsOf(d.job, g)) names += "• " + DB.Skills[(int)s].name + "\n";
                GUI.Label(new Rect(cx, y + 50, cw, 110), "<size=11>" + DB.GroupInfo[d.job][g - 1] + "\n<color=#bbbbbb>" + names + "</color></size>", UIStyle.label);
                if (GUI.Button(new Rect(cx, by - 36, cw, 28), Loc.T("Zvolit: ") + DB.GroupName(d.job, g), UIStyle.button))
                {
                    d.skillGroup = g;
                    ch.Msg(Loc.T("Zvolil sis cestu: ") + DB.GroupName(d.job, g) + Loc.T(". Body dovedností rozděluj v okně K."), new Color(1f, 0.85f, 0.4f));
                    FX.LevelUp(player.transform.position);
                    Sfx.Play(SfxId.LevelUp);
                    ch.Changed();
                }
            }
        }

        int changeConfirm; // 0 nic, jinak skupina čekající na potvrzení

        /// <summary>Stařenka: za Yangy změní cestu dovedností, body se vrátí.</summary>
        void DrawOldWoman(float x, float y, float w, float by)
        {
            var ch = player.ch; var d = ch.data;
            if (GUI.Button(new Rect(dialogRect.xMax - 124, by, 110, 28), Loc.T("Sbohem"), UIStyle.button)) { dialogNpc = null; return; }
            GUI.Label(new Rect(x, y, w, 70), dialogNpc.Greeting, UIStyle.label);
            y += 74;
            if (d.skillGroup == 0)
            {
                GUI.Label(new Rect(x, y, w, 60), Loc.T("<color=#ff8866>Ty ještě žádnou cestu nemáš. Nejdřív si ji vyber u Mistra dovedností") + (d.level < 5 ? Loc.T(" (od levelu 5)") : "") + ".</color>", UIStyle.label);
                return;
            }
            int other = d.skillGroup == 1 ? 2 : 1;
            int refund = 0;
            foreach (int s in DB.SkillsOf(d.job, d.skillGroup)) refund += Mathf.Min(d.skillLevels[s], DB.SkillBasicMax);
            long cost = ch.SkillGroupChangeCost;
            GUI.Label(new Rect(x, y, w, 80),
                Loc.T("Tvá cesta: <b><color=#f2cc73>") + DB.GroupName(d.job, d.skillGroup) + "</color></b>\n" +
                Loc.T("Nová cesta: <b><color=#f2cc73>") + DB.GroupName(d.job, other) + "</color></b> – " + DB.GroupInfo[d.job][other - 1] + "\n" +
                Loc.T("Cena: <color=") + (d.yang >= cost ? "#f2cc73" : "#ff6644") + ">" + Loc.Money(cost) + Loc.T("</color>   Vrácené body dovedností: ") + refund + "\n" +
                Loc.T("<color=#bbbbbb><size=11>Všechny dovednosti současné cesty zapomeneš a rychlé sloty s dovednostmi se vyprázdní.</size></color>"), UIStyle.label);
            if (changeConfirm != other)
            {
                GUI.enabled = d.yang >= cost;
                if (GUI.Button(new Rect(x, by - 36, 240, 28), Loc.T("Změnit cestu na: ") + DB.GroupName(d.job, other), UIStyle.button)) changeConfirm = other;
                GUI.enabled = true;
            }
            else
            {
                GUI.Label(new Rect(x, by - 58, w, 20), Loc.T("<color=#ff8866>Opravdu? Tohle nejde vzít zpět (jen další platbou).</color>"), UIStyle.label);
                if (GUI.Button(new Rect(x, by - 36, 140, 28), Loc.T("Ano, změnit"), UIStyle.button))
                {
                    if (ch.ChangeSkillGroup(other)) { FX.LevelUp(player.transform.position); Sfx.Play(SfxId.LevelUp); }
                    changeConfirm = 0;
                }
                if (GUI.Button(new Rect(x + 146, by - 36, 100, 28), Loc.T("Ne"), UIStyle.button)) changeConfirm = 0;
            }
        }

        // ---------- Smrt, menu, nápověda ----------
        void DrawDeath()
        {
            var r = new Rect(W / 2 - 170, H / 2 - 75, 340, 150);
            UIStyle.DropShadow(r);
            GUI.Box(r, GUIContent.none, UIStyle.panel);
            Mark(r);
            GUI.Label(new Rect(r.x, r.y + 12, r.width, 24), Loc.T("Byl jsi poražen"), UIStyle.title);
            // v0.19.0: co která volba stojí
            GUI.Label(new Rect(r.x + 16, r.y + 98, 150, 46), Loc.T("5 % životů, krátká ochrana, 40% šance na ztrátu kousku EXP"), UIStyle.labelSmall);
            GUI.Label(new Rect(r.xMax - 166, r.y + 98, 150, 46), Loc.T("Bez ztráty EXP"), UIStyle.labelSmall);
            GUI.enabled = player.deadTime > 3f;
            if (GUI.Button(new Rect(r.x + 20, r.y + 60, 130, 32), player.deadTime > 3f ? Loc.T("Oživit zde") : Loc.T("Oživit zde (") + Mathf.CeilToInt(3f - player.deadTime) + ")", UIStyle.button)) player.Respawn(false);
            GUI.enabled = true;
            if (GUI.Button(new Rect(r.xMax - 150, r.y + 60, 130, 32), Loc.T("Oživit ve vesnici"), UIStyle.button)) player.Respawn(true);
        }

        void DrawEsc()
        {
            var r = new Rect(W / 2 - 120, H / 2 - 150, 240, 292);
            UIStyle.DropShadow(r);
            GUI.Box(r, GUIContent.none, UIStyle.panel);
            Mark(r);
            GUI.Label(new Rect(r.x, r.y + 8, r.width, 22), Loc.T("Menu"), UIStyle.title);
            float y = r.y + 40;
            if (GUI.Button(new Rect(r.x + 30, y, 180, 30), Loc.T("Pokračovat"), UIStyle.button)) showEsc = false; y += 36;
            if (GUI.Button(new Rect(r.x + 30, y, 180, 30), Loc.T("Uložit"), UIStyle.button)) { player.Save(); AddChat(Loc.T("Postava uložena."), UIStyle.goldC); showEsc = false; }
            y += 36;
            if (GUI.Button(new Rect(r.x + 30, y, 180, 30), Loc.T("Nastavení"), UIStyle.button)) { OpenSettings(); showEsc = false; }
            y += 36;
            if (GUI.Button(new Rect(r.x + 30, y, 180, 30), Loc.T("Výběr postavy"), UIStyle.button)) { showEsc = false; OnLogout?.Invoke(); return; }
            y += 36;
            if (GUI.Button(new Rect(r.x + 30, y, 180, 30), Loc.T("Návrat do menu"), UIStyle.button)) { showEsc = false; OnMainMenu?.Invoke(); return; }
            y += 36;
            if (GUI.Button(new Rect(r.x + 30, y, 180, 30), Loc.T("Ukončit hru"), UIStyle.button)) { OnQuit?.Invoke(); }
        }

        void OpenSettings()
        {
            showSettings = true;
            settingsRect.position = new Vector2(W / 2 - settingsRect.width / 2, H / 2 - settingsRect.height / 2);
        }

        public void TestSettings(bool open) { if (open) OpenSettings(); else { showSettings = false; SettingsUI.ResetPending(); } }

        void DrawSettings()
        {
            bool open = true;
            Window(ref settingsRect, 12, Loc.T("Nastavení"), ref open);
            settingsRect.height = SettingsUI.ContentHeight;
            SettingsUI.Draw(new Rect(settingsRect.x, settingsRect.y + 34, settingsRect.width, settingsRect.height - 40));
            if (SettingsUI.HudEditRequest) { SettingsUI.HudEditRequest = false; HudEdit = true; open = false; showEsc = false; }   // v0.27.0 (K9)
            if (!open) { showSettings = false; SettingsUI.ResetPending(); }
        }

        static string K(Act a) => Keybinds.Name(a);

        void DrawHelp()
        {
            var r = new Rect(W / 2 - 250, 50, 500, 528);
            Window(ref r, 13, Loc.T("Ovládání"), ref showHelp);
            string t =
                string.Format(Loc.T("<b>Pohyb:</b> {0} (podle kamery) nebo klik / držení levého tlačítka myši\n"), K(Act.MoveUp) + "/" + K(Act.MoveLeft) + "/" + K(Act.MoveDown) + "/" + K(Act.MoveRight)) +
                string.Format(Loc.T("<b>Útok:</b> {0} (držením combo 4 úderů) nebo klik na monstrum\n"), K(Act.Attack)) +
                string.Format(Loc.T("<b>Kamera:</b> pravé tlačítko + myš, kolečko nebo {0}/{1} = zoom, {2}/{3} = otočit, {4}/{5} = náklon\n"), K(Act.ZoomIn), K(Act.ZoomOut), K(Act.CamLeft), K(Act.CamRight), K(Act.TiltUp), K(Act.TiltDown)) +
                string.Format(Loc.T("<b>Sebrat předmět:</b> {0} nebo ~ (nebo klik na předmět)\n"), K(Act.Pickup)) +
                string.Format(Loc.T("<b>Rychlé sloty:</b> {0} (PTM na slot = použít, Shift+PTM nebo přetažení mimo lištu = vyprázdnit)\n"), K(Act.Slot1) + " " + K(Act.Slot2) + " " + K(Act.Slot3) + " " + K(Act.Slot4) + " " + K(Act.SlotF1) + " " + K(Act.SlotF2) + " " + K(Act.SlotF3) + " " + K(Act.SlotF4)) +
                string.Format(Loc.T("<b>Okna:</b> {0} = inventář, {1} = postava, {2} = dovednosti, {3} = úkoly, {4} = mapa, {5} = tato nápověda, {6} = panel výkonu, Esc = menu\n"), K(Act.Inventory), K(Act.Character), K(Act.Skills), K(Act.Quests), K(Act.Map), K(Act.Help), K(Act.PerfPanel)) +
                string.Format(Loc.T("<b>{0}</b> (držet) = jména všech postav a monster v okolí\n"), K(Act.Names)) +
                string.Format(Loc.T("<b>Kůň:</b> {0} nebo PTM na Stříbrnou medaili. <b>Parta a souboj:</b> PTM na hráče\n"), K(Act.Mount)) +
                string.Format(Loc.T("<b>Fotky:</b> {0} = skrýt celé UI, {1} = uložit snímek do složky Snimky\n"), K(Act.Photo), K(Act.Screenshot)) +
                Loc.T("<b>Klávesy</b> si můžeš změnit v Menu → Nastavení → Ovládání.\n") +
                Loc.T("<b>Inventář:</b> LTM = vzít/položit předmět (nebo přetáhnout), PTM = použít / nasadit / prodat\n") +
                Loc.T("<b>Chat:</b> Enter (příkazy /help, /pos, /save, /online)\n") +
                Loc.T("<b>Obchod:</b> PTM na hráče → Obchodovat, v inventáři PTM = nabídnout předmět\n") +
                Loc.T("<b>Gamepad:</b> levá páčka = chůze, pravá = kamera (s RT zoom), A = útok, B = sebrat,\n  X/Y/LB/RB = sloty 1–4 (s LT F1–F4), Start = menu, Select = inventář, R3 = kůň\n\n") +
                Loc.T("<b>Rady:</b>\n") +
                Loc.T("• Kolem vesnice jsou slabá monstra, čím dál, tím silnější (4 pásma).\n") +
                Loc.T("• Kameny Fuanoh vyvolávají monstra a dropují knihy dovedností a materiály.\n") +
                Loc.T("• Statusové body dostaneš za každou čtvrtinu EXP lišty (3 za level).\n") +
                Loc.T("• U kováře vylepšuješ +0 až +9. Při neúspěchu se předmět zničí,\n  pokud nepoužiješ Svitek ochrany.\n") +
                string.Format(Loc.T("• Úkoly dávají NPC s <b>!</b> nad hlavou, <b>?</b> = odevzdat úkol. Přehled úkolů: {0}.\n"), K(Act.Quests)) +
                Loc.T("• Bossové: Stříbrohřbet, pán smečky (SV) a Skalní kolos (JZ).");
            GUI.Label(new Rect(r.x + 14, r.y + 32, r.width - 28, r.height - 40), t, UIStyle.label);
        }

        void DrawDragged()
        {
            if (drag == DragKind.None) return;
            var mp = Event.current.mousePosition;
            if (drag == DragKind.Inv && dragEntry != null && dragEntry.item.Def != null)
                DrawItem(new Rect(mp.x - 16, mp.y - 16, 32, 32 * dragEntry.item.Def.height), dragEntry.item);
            else if (drag == DragKind.Equip)
            {
                var it = player.ch.data.equipment[dragEquip];
                if (it != null) DrawItem(new Rect(mp.x - 16, mp.y - 16, 32, 32 * it.Def.height), it);
                else drag = DragKind.None;
            }
            else if (drag == DragKind.Skill) GUI.DrawTexture(new Rect(mp.x - 16, mp.y - 16, 32, 32), Icons.Skill((SkillId)dragSkill));
            else if (drag == DragKind.Hotbar)
            {
                var h = player.ch.data.hotbar[dragHotbar];
                if (h != null && h.kind == 1) GUI.DrawTexture(new Rect(mp.x - 16, mp.y - 16, 32, 32), Icons.Skill((SkillId)h.skill));
                else if (h != null && h.kind == 2 && DB.Item(h.itemId) != null) GUI.DrawTexture(new Rect(mp.x - 16, mp.y - 16, 32, 32), Icons.Item(DB.Item(h.itemId)), ScaleMode.ScaleToFit);
            }
            else if (drag == DragKind.Store && dragStore != null && dragStore.item.Def != null)
                DrawItem(new Rect(mp.x - 16, mp.y - 16, 32, 32 * dragStore.item.Def.height), dragStore.item);
            if (drag == DragKind.Inv && (dragEntry == null || !player.ch.data.inventory.Contains(dragEntry))) drag = DragKind.None;
            if (drag == DragKind.Store && (storeNpc == null || dragStore == null || !storeInv.Entries.Contains(dragStore))) drag = DragKind.None;
        }

        void DrawTooltip()
        {
            var mp = testBuffTip ? new Vector2(26, 30) : testTipItem != null ? new Vector2(W / 2 - 120, 120) : Event.current.mousePosition;
            if (tipItem == null && string.IsNullOrEmpty(tipText)) return;
            if (drag != DragKind.None) return;
            string text;
            if (tipItem != null) text = ItemTooltip(tipItem, tipPrice, tipBuy);
            else text = tipText;
            var content = new GUIContent(text);
            float w = 230;
            float h = UIStyle.label.CalcHeight(content, w - 16) + 14;
            float x = mp.x + 18, y = mp.y + 10;
            if (x + w > W) x = mp.x - w - 10;
            if (y + h > H) y = H - h;
            var r = new Rect(x, y, w, h);
            GUI.Box(r, GUIContent.none, UIStyle.tooltip);
            GUI.Label(new Rect(r.x + 8, r.y + 6, w - 16, h - 10), text, UIStyle.label);
        }

        /// <summary>Porovnání s nasazeným předmětem ve stejném slotu (Nastavení → Porovnání předmětů): zelená = lepší, červená = horší.</summary>
        void AppendCompare(System.Text.StringBuilder sb, ItemInstance it)
        {
            var d = it.Def;
            var eq = player.ch.data.equipment;
            int slot = (int)d.Slot;
            if (slot < 0 || slot >= eq.Length) return;
            var cur = eq[slot];
            if (cur == it) return;                      // nasazený předmět sám se sebou neporovnávat
            var diffs = new System.Collections.Generic.List<(string name, float v, bool pct)>();
            void Add(string n, float a, float b, bool pct = false) { if (!Mathf.Approximately(a, b)) diffs.Add((n, a - b, pct)); }
            if (d.type == ItemType.Weapon)
            {
                Add(Loc.T("Útočná hodnota"), (it.AtkMin + it.AtkMax) / 2f, cur != null ? (cur.AtkMin + cur.AtkMax) / 2f : 0f);
                Add(Loc.T("Rychlost útoku"), d.AttackSpeed, cur != null ? cur.Def.AttackSpeed : 100, true);
            }
            Add(Loc.T("Obrana"), d.def > 0 ? it.DefValue : 0, cur != null && cur.Def.def > 0 ? cur.DefValue : 0);
            // bonusy (základní i náhodné) sečtené podle typu
            var sum = new System.Collections.Generic.Dictionary<BonusType, int>();
            void Collect(ItemInstance x, int sign)
            {
                if (x == null) return;
                if (x.Def.baseBonus != BonusType.None) { sum.TryGetValue(x.Def.baseBonus, out int v); sum[x.Def.baseBonus] = v + sign * x.BaseBonusValue; }
                foreach (var b in x.bonuses) { sum.TryGetValue(b.type, out int v); sum[b.type] = v + sign * b.value; }
            }
            Collect(it, 1); Collect(cur, -1);
            foreach (var kv in sum) if (kv.Value != 0) diffs.Add((DB.BonusName(kv.Key), kv.Value, DB.BonusIsPercent(kv.Key)));
            sb.Append("<color=#999999>" + (cur != null ? Loc.T("Oproti nasazenému: ") + cur.DisplayName : Loc.T("Ve slotu nic nemáš nasazeno.")) + "</color>\n");
            if (diffs.Count == 0) { sb.Append("<color=#999999>" + Loc.T("Stejné vlastnosti") + "</color>\n"); return; }
            foreach (var (n, v, pct) in diffs)
            {
                string num = (v > 0 ? "+" : "") + (Mathf.Approximately(v, Mathf.Round(v)) ? Mathf.RoundToInt(v).ToString() : v.ToString("0.0")) + (pct ? " %" : "");
                sb.Append("<color=" + (v > 0 ? "#66dd66" : "#ff6655") + ">" + n + " " + num + "</color>\n");
            }
        }

        string ItemTooltip(ItemInstance it, int price, bool buy)
        {
            var d = it.Def;
            var sb = new System.Text.StringBuilder();
            string nameColor = d.IsEquip && it.bonuses.Count > 0 ? "#88c8ff" : d.IsEquip && it.plus >= 7 ? "#f2cc73" : "#ffffff";
            sb.Append("<b><color=" + nameColor + ">" + it.DisplayName + "</color></b>\n");
            if (d.level > 0) sb.Append(d.level > player.ch.data.level ? Loc.T("<color=#ff6655>Od levelu ") + d.level + "</color>\n" : Loc.T("Od levelu ") + d.level + "\n");
            if (d.type == ItemType.Weapon) sb.Append(Loc.T("Útočná hodnota ") + it.AtkMin + " – " + it.AtkMax + "\n");
            if (d.type == ItemType.Weapon) sb.Append(Loc.T("Rychlost útoku ") + d.AttackSpeed + " %\n");
            if (d.def > 0) sb.Append(Loc.T("Obrana ") + it.DefValue + "\n");
            if (d.baseBonus != BonusType.None) sb.Append(DB.BonusName(d.baseBonus) + " +" + it.BaseBonusValue + "\n");
            foreach (var b in it.bonuses) sb.Append("<color=#88c8ff>" + DB.BonusName(b.type) + " +" + b.value + (DB.BonusIsPercent(b.type) ? " %" : "") + "</color>\n");
            if (d.Sockets > 0)   // v0.26.0 (E4): otvory na drahokamy
                for (int k = 0; k < d.Sockets; k++)
                {
                    var gd = it.gems != null && k < it.gems.Count ? DB.Item(it.gems[k]) : null;
                    sb.Append(gd != null ? "<color=#" + ColorUtility.ToHtmlStringRGB(gd.color) + ">• " + gd.name + ": " + DB.BonusName(gd.baseBonus) + " +" + gd.baseBonusValue + (DB.BonusIsPercent(gd.baseBonus) ? " %" : "") + "</color>\n"
                                         : "<color=#777777>• " + Loc.T("prázdný otvor") + "</color>\n");
                }
            if (!string.IsNullOrEmpty(d.desc)) sb.Append("<color=#cccccc>" + d.desc + "</color>\n");
            if (d.IsEquip)
            {
                if (d.jobs == 0) sb.Append(Loc.T("<color=#999999>[Všechna povolání]</color>\n"));
                else
                {
                    var names = new System.Collections.Generic.List<string>();
                    for (int j = 0; j < DB.JobCount; j++) if (d.AllowsJob(j)) names.Add(DB.JobName(j));
                    sb.Append((d.AllowsJob(player.ch.data.job) ? "<color=#999999>[" : "<color=#ff6655>[") + string.Join(", ", names) + "]</color>\n");
                }
            }
            if (SettingsUI.CompareItems && d.IsEquip) AppendCompare(sb, it);
            if (buy) sb.Append(Loc.T("<color=#f2cc73>Cena: ") + Loc.Money(price) + "</color>");
            else if (price > 0) sb.Append(Loc.T("<color=#f2cc73>Prodejní cena: ") + Loc.Money(price) + "</color>");
            return sb.ToString().TrimEnd('\n');
        }
    }
}
