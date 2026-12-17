using UnityEngine;

namespace M2
{
    /// <summary>
    /// Další části herního UI: velká mapa lokace (M), otázka na porovnání předmětů u nové postavy
    /// a jména všech postav v okolí při držení levého Altu.
    /// </summary>
    public partial class GameUI
    {
        // ---------- velká mapa (M) ----------
        bool showBigMap;
        public bool TestBigMap { get => showBigMap; set => showBigMap = value; }
        // ---------- přístup pro testy ----------
        public Rect TestInvRect => invRect;
        public static float TestEquipAreaH => EquipAreaH;
        public void TestOpenShop(Npc n) { shopNpc = n; showInv = n != null; }
        public void TestShowInv(bool on) { showInv = on; }
        public void TestOpenSmith(ItemInstance it, Npc smith = null) { if (smith != null) smithNpc = smith; showSmith = it != null; smithItem = it; showInv = it != null; }
        public static Rect TestEquipSlot(int i) => equipLayout[i];
        public ItemInstance TestSmithItem => smithItem;
        public bool TestSmithBless => smithUseBless;
        public void TestShowComparePrompt() { showComparePrompt = true; }
        public void TestCloseSmith() { showSmith = false; }

        /// <summary>Okno kováře: vždy prázdné políčko a vypnutý Svitek ochrany (předmět ze stejného okna nezůstává „zaseknutý“).</summary>
        public void OpenSmith(Npc n) { showSmith = true; smithNpc = n; smithItem = null; smithUseBless = false; smithResult = ""; dialogNpc = null; showInv = true; }

        /// <summary>Levý Alt: jména všech NPC a monster v okolí (do AltRange metrů).</summary>
        public const float AltRange = 40f;
        public bool AltNames => player != null && !ChatFocused && (Keybinds.Held(Act.Names) || testAltNames);
        public bool testAltNames;

        void DrawBigMap()
        {
            var hereMap = WorldMap.At(player.transform.position);
            if (bigMapView >= 0 && (bigMapView >= WorldMap.All.Count || WorldMap.All[bigMapView].minimapTex == null)) bigMapView = -1;
            var map = bigMapView >= 0 ? WorldMap.All[bigMapView] : hereMap;
            if (!realmView && (map == null || map.minimapTex == null)) realmView = true;
            float size = Mathf.Min(H - 190f, 620f);
            var frame = new Rect(W / 2 - size / 2 - 12, H / 2 - size / 2 - 62, size + 24, size + 146);
            bool wasOpen = showBigMap;
            Window(ref frame, 14, realmView ? Loc.T("Celá říše") : MapTitle(map.index), ref showBigMap);
            if (!showBigMap && wasOpen) { realmView = false; bigMapView = -1; }
            var r = new Rect(frame.x + 12, frame.y + 32, size, size);
            // v0.25.0: přepínač mapa lokace / celá říše
            {
                var b1 = new Rect(frame.x + 12, frame.yMax - 30, 150, 24);
                if (GUI.Button(b1, realmView ? Loc.T("Mapa lokace") : Loc.T("Celá říše"), UIStyle.buttonSmall)) { realmView = !realmView; bigMapView = -1; Sfx.Play(SfxId.UiClick, 0.5f); }
                if (!realmView && bigMapView >= 0 && GUI.Button(new Rect(b1.xMax + 8, b1.y, 170, 24), Loc.T("Zpět na mou lokaci"), UIStyle.buttonSmall)) { bigMapView = -1; Sfx.Play(SfxId.UiClick, 0.5f); }
            }
            if (realmView)
            {
                DrawRealm(r);
                GUI.Label(new Rect(r.x, r.yMax + 8, r.width, 18), "<color=#c8b48a>" + Loc.T("Hnědé čáry = cesty pěšky, modré tečky = Teleportér. Klik na lokaci = její mapa.") + "</color>", UIStyle.labelSmall);
                return;
            }
            bool own = map == hereMap;
            float mapSize = map.MapSize;
            UIStyle.Fill(r, new Color(0.1f, 0.08f, 0.06f));
            GUI.DrawTexture(r, MapOverlay.Get(map) ?? map.minimapTex);
            GUI.DrawTexture(r, MapOverlay.Vignette);
            UIStyle.DrawBorder(new Rect(r.x - 1, r.y - 1, r.width + 2, r.height + 2), new Color(0.1f, 0.07f, 0.04f));
            UIStyle.DrawBorder(r, UIStyle.goldDim);
            float k = size / mapSize;
            Vector2 ToMap(Vector3 wp) => new Vector2(r.x + (wp.x - map.origin.x + mapSize / 2f) * k, r.yMax - (wp.z - map.origin.z + mapSize / 2f) * k);
            bool repaint = Event.current.type == EventType.Repaint;
            bool blink = Mathf.Repeat(Time.unscaledTime, 0.8f) < 0.45f;

            // doupata bossů a zlomená pečeť (ikonky bez textu)
            foreach (var l in map.bossLairs) { var lp = ToMap(l); GUI.DrawTexture(new Rect(lp.x - 12, lp.y - 12, 24, 24), MapOverlay.LairIcon); }
            if (map.index == 0) { var sp = ToMap(Quests.SealPos); GUI.DrawTexture(new Rect(sp.x - 11, sp.y - 11, 22, 22), MapOverlay.SealIcon); }
            // kameny Fuanoh
            if (repaint)
                foreach (var m in World.I.monsters.Values)
                {
                    if (m == null || m.dead || !m.def.isMetin || WorldMap.At(m.transform.position) != map) continue;
                    var p = ToMap(m.transform.position);
                    UIStyle.Fill(new Rect(p.x - 4, p.y - 4, 8, 8), new Color(0.15f, 0.05f, 0.2f));
                    UIStyle.Fill(new Rect(p.x - 3, p.y - 3, 6, 6), new Color(0.8f, 0.35f, 1f));
                }
            // portály
            foreach (var po in Portal.All)
            {
                if (po == null || WorldMap.At(po.transform.position) != map) continue;
                var p = ToMap(po.transform.position);
                UIStyle.Fill(new Rect(p.x - 5, p.y - 5, 10, 10), new Color(0.5f, 0.9f, 1f));
                UIStyle.Shadow(new Rect(p.x - 90, p.y + 5, 180, 16), po.label, UIStyle.labelCenter, new Color(0.6f, 0.9f, 1f));
            }
            // NPC: tečka a jméno; NPC s úkolem, který teď můžeš dělat (! nebo ?), bliká
            foreach (var n in World.I.npcs)
            {
                if (n == null || WorldMap.At(n.transform.position) != map) continue;
                var p = ToMap(n.transform.position);
                var mk = Quests.MarkFor(n, player.ch);
                bool quest = mk == Quests.Mark.Available || mk == Quests.Mark.Ready;
                Color c = quest ? (blink ? new Color(1f, 0.9f, 0.2f) : new Color(1f, 0.55f, 0.1f)) : new Color(0.4f, 0.8f, 1f);
                float s = quest ? 8 : 6;
                UIStyle.Fill(new Rect(p.x - s / 2 - 1, p.y - s / 2 - 1, s + 2, s + 2), new Color(0, 0, 0, 0.7f));
                UIStyle.Fill(new Rect(p.x - s / 2, p.y - s / 2, s, s), c);
                if (quest) UIStyle.Shadow(new Rect(p.x - 10, p.y - 24, 20, 18), "<b>" + MarkText(mk) + "</b>", UIStyle.labelCenter, blink ? MarkColor(mk) : new Color(1f, 0.55f, 0.1f));
            }
            // jména NPC až nakonec (nad tečkami); u blízkých NPC ve vesnici se jména střídají, aby se nepřekrývala
            int idx = 0;
            foreach (var n in World.I.npcs)
            {
                if (n == null || WorldMap.At(n.transform.position) != map) continue;
                var p = ToMap(n.transform.position);
                bool up = (idx++ % 2) == 0;
                UIStyle.Shadow(new Rect(p.x - 60, up ? p.y - 17 - (Quests.MarkFor(n, player.ch) != Quests.Mark.None ? 12 : 0) : p.y + 3, 120, 14), n.npcName, UIStyle.labelSmallCenter, new Color(0.75f, 0.92f, 1f));
            }
            // v0.18.0 (U1): cíl úkolu (místo, monstrum, portál / Teleportér na cestě) s popiskem
            if (nav.valid && WorldMap.At(nav.pos) == map && !(nav.npc && !nav.travel))
            {
                var p = ToMap(nav.pos);
                NavDiamond(p, 7f);
                if (!nav.travel || nav.npc) UIStyle.Outline(new Rect(p.x - 110, p.y + 9, 220, 16), nav.label, UIStyle.labelSmallCenter, new Color(1f, 0.85f, 0.35f), 1f);   // portál má popisek svůj
            }
            // ostatní hráči
            foreach (var a in World.I.avatars)
            {
                if (a == null || a == player || WorldMap.At(a.transform.position) != map) continue;
                var p = ToMap(a.transform.position);
                UIStyle.Fill(new Rect(p.x - 3, p.y - 3, 6, 6), new Color(0.15f, 0.65f, 0.2f));
            }
            // v0.21.0 (K2): cíl chůze z mapy (zelený kroužek a tečkovaná čára)
            var md = player.MapDest;
            if (md.HasValue && WorldMap.At(md.Value) == map && repaint)
            {
                Vector2 a0 = ToMap(player.transform.position), b0 = ToMap(md.Value);
                float len = Vector2.Distance(a0, b0);
                for (float t = 10f; t < len - 6f; t += 9f)
                {
                    var q = Vector2.Lerp(a0, b0, t / len);
                    UIStyle.Fill(new Rect(q.x - 1.5f, q.y - 1.5f, 3, 3), new Color(0.6f, 1f, 0.55f, 0.85f));
                }
                DestMark(b0);
            }
            // hráč – šipka ve směru postavy
            if (own) PlayerArrow(ToMap(player.transform.position), 20f, player.transform.eulerAngles.y);
            // klik do mapy = jdi tam (hledání cesty po úsecích)
            var ev = Event.current;
            if (own && ev.type == EventType.MouseDown && ev.button == 0 && r.Contains(ev.mousePosition))
            {
                var wp = new Vector3(map.origin.x - mapSize / 2f + (ev.mousePosition.x - r.x) / k, 0f, map.origin.z - mapSize / 2f + (r.yMax - ev.mousePosition.y) / k);
                wp = WorldMap.GroundAt(wp);
                player.WalkTo(wp);
                Sfx.Play(SfxId.UiClick, 0.5f);
                ev.Use();
            }
            if (ev.type == EventType.MouseDown && ev.button == 1 && r.Contains(ev.mousePosition) && player.MapDest.HasValue)
            {
                player.StopWalk();
                ev.Use();
            }
            // legenda
            float ly = r.yMax + 8, lx = r.x;
            void Wrap(string t) { if (lx + 26 + UIStyle.labelSmall.CalcSize(new GUIContent(t)).x > r.xMax) { lx = r.x; ly += 18; } }
            void Legend(Color c, string t) { Wrap(t); UIStyle.Fill(new Rect(lx, ly + 5, 8, 8), c); GUI.Label(new Rect(lx + 12, ly, 150, 18), t, UIStyle.labelSmall); lx += 24 + UIStyle.labelSmall.CalcSize(new GUIContent(t)).x; }
            void LegendIcon(Texture2D ic, string t) { Wrap(t); GUI.DrawTexture(new Rect(lx - 2, ly + 1, 14, 14), ic); GUI.Label(new Rect(lx + 14, ly, 150, 18), t, UIStyle.labelSmall); lx += 26 + UIStyle.labelSmall.CalcSize(new GUIContent(t)).x; }
            Legend(new Color(0.55f, 1f, 0.45f), Loc.T("Ty"));
            Legend(new Color(0.4f, 0.8f, 1f), Loc.T("NPC"));
            Legend(new Color(1f, 0.85f, 0.2f), Loc.T("NPC s úkolem pro tebe"));
            Legend(new Color(0.8f, 0.35f, 1f), Loc.T("Kámen Fuanoh"));
            Legend(new Color(0.5f, 0.9f, 1f), Loc.T("Portál"));
            if (map.bossLairs.Length > 0) LegendIcon(MapOverlay.LairIcon, Loc.T("Doupě bosse"));
            if (map.index == 0) LegendIcon(MapOverlay.SealIcon, Loc.T("Zlomená pečeť"));
            GUI.Label(new Rect(r.x + 340, ly + 18, r.width - 340, 18), Keybinds.Name(Act.Map) + Loc.T(" = zavřít mapu"), UIStyle.labelSmall);
            if (own) GUI.Label(new Rect(r.x, ly + 34, r.width, 18), "<color=#9be68c>" + Loc.T("Klik do mapy = jít tam, pravé tlačítko = zastavit") + "</color>", UIStyle.labelSmall);
        }

        /// <summary>Zelený kroužek cíle chůze (velká mapa i minimapa).</summary>
        void DestMark(Vector2 c, float s = 9f)
        {
            if (Event.current.type != EventType.Repaint) return;
            float pulse = 1f + 0.18f * Mathf.Sin(Time.unscaledTime * 6f);
            float o = s * pulse;
            UIStyle.Fill(new Rect(c.x - o - 1.5f, c.y - 1.5f, 2 * o + 3, 3), new Color(0, 0, 0, 0.7f));
            UIStyle.Fill(new Rect(c.x - 1.5f, c.y - o - 1.5f, 3, 2 * o + 3), new Color(0, 0, 0, 0.7f));
            UIStyle.Fill(new Rect(c.x - o, c.y - 0.75f, 2 * o, 1.5f), new Color(0.55f, 1f, 0.5f));
            UIStyle.Fill(new Rect(c.x - 0.75f, c.y - o, 1.5f, 2 * o), new Color(0.55f, 1f, 0.5f));
            UIStyle.Fill(new Rect(c.x - 3, c.y - 3, 6, 6), new Color(0.1f, 0.3f, 0.1f));
            UIStyle.Fill(new Rect(c.x - 2, c.y - 2, 4, 4), new Color(0.6f, 1f, 0.55f));
        }

        // ---------- otázka na porovnání předmětů (první postava) ----------
        bool showComparePrompt;
        public bool TestComparePrompt => showComparePrompt;

        public void MaybeAskCompare()
        {
            if (!SettingsUI.CompareAsked && player != null && player.ch.data.playTimeSeconds < 5) showComparePrompt = true;
        }

        void DrawComparePrompt()
        {
            var r = new Rect(W / 2 - 210, H / 2 - 110, 420, 190);
            UIStyle.DropShadow(r);
            GUI.Box(r, GUIContent.none, UIStyle.panel);
            Mark(r);
            GUI.Label(new Rect(r.x, r.y + 8, r.width, 22), Loc.T("Porovnání předmětů"), UIStyle.title);
            GUI.Label(new Rect(r.x + 18, r.y + 40, r.width - 36, 90),
                Loc.T("Chceš u předmětů v popisku vidět, o kolik jsou lepší nebo horší než to, co máš nasazené? (zeleně lepší, červeně horší)\n\nKdykoliv to můžeš změnit v Menu → Nastavení."), UIStyle.label);
            if (GUI.Button(new Rect(r.x + 40, r.yMax - 44, 150, 30), Loc.T("Ano, zapnout"), UIStyle.button)) AnswerCompare(true);
            if (GUI.Button(new Rect(r.xMax - 190, r.yMax - 44, 150, 30), Loc.T("Ne, děkuji"), UIStyle.button)) AnswerCompare(false);
        }

        public void AnswerCompare(bool yes)
        {
            SettingsUI.CompareItems = yes;
            SettingsUI.CompareAsked = true;
            PlayerPrefs.Save();
            showComparePrompt = false;
            if (helpOnStart) { showHelp = true; helpOnStart = false; }
            player.ch.Msg(yes ? Loc.T("Porovnání předmětů je zapnuté.") : Loc.T("Porovnání předmětů je vypnuté."), new Color(0.8f, 0.95f, 1f));
        }

        /// <summary>v0.25.0 (E5): Runa zaostření – výběr bonusu, který se přehodí.</summary>
        void DrawFocusChooser()
        {
            var ch = player.ch; var it = ch.focusTarget;
            if (it == null) return;
            int n = it.bonuses.Count;
            var r = new Rect(W / 2 - 190, H / 2 - 70 - n * 17, 380, 108 + n * 34);
            UIStyle.DropShadow(r);
            GUI.Box(r, GUIContent.none, UIStyle.panel);
            Mark(r);
            GUI.Label(new Rect(r.x, r.y + 8, r.width, 22), Loc.T("Runa zaostření"), UIStyle.title);
            GUI.Label(new Rect(r.x + 18, r.y + 34, r.width - 36, 20), it.DisplayName + Loc.T(" – vyber bonus, který se přehodí:"), UIStyle.labelSmallCenter);
            for (int k = 0; k < n; k++)
            {
                var br = new Rect(r.x + 30, r.y + 60 + k * 34, r.width - 60, 28);
                if (GUI.Button(br, "<color=#88c8ff>" + DB.BonusText(it.bonuses[k]) + "</color>", UIStyle.button)) { ch.FocusReroll(k); return; }
            }
            if (GUI.Button(new Rect(r.center.x - 70, r.yMax - 40, 140, 28), Loc.T("Zrušit"), UIStyle.button)) { ch.focusScroll = null; ch.focusTarget = null; }
        }
    }
}
