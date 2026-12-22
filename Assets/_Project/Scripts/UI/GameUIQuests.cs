using UnityEngine;

namespace M2
{
    /// <summary>Část herního UI pro úkoly: dialog úkolu u NPC, značky ! a ? nad NPC, sledování úkolu vlevo nahoře, oznámení a přehled úkolů (L).</summary>
    public partial class GameUI
    {
        public bool showQuestLog;
        Rect questLogRect = new Rect(0, 0, 440, 470);
        public Rect TestQuestLogRect => questLogRect;
        public float TestQuestLogNeed => questLogNeed;
        bool questLogPlaced; float questLogNeed; Vector2 questLogScroll;
        string bannerTitle, bannerSub;
        float bannerUntil;
        public float trackerBottom = 50f;   // kde končí sledování úkolů (panel party se kreslí pod ním)

        static readonly Color QYellow = new Color(1f, 0.85f, 0.25f), QGrey = new Color(0.7f, 0.7f, 0.7f);

        // ---- pro testy
        public ItemInstance testTipItem;
        public bool TestShowQuest => showQuest;
        /// <summary>Výška textu nabídky a textu odevzdání úkolu oproti místu v dialogu (kontrola, že se text vejde).</summary>
        public (float offer, float done, float avail) TestQuestTextHeights(QuestDef q)
        {
            float w = dialogRect.width - 28;
            string reward = "<color=#aaccff>" + Loc.T("Odměna: ") + Quests.RewardText(q, player.ch.data.job) + "</color>";
            string hint = ZoneHint(q);
            float offer = UIStyle.label.CalcHeight(new GUIContent(q.text + "\n\n" + Loc.T("Cíl: ") + q.goal + "\n" + reward + (hint != null ? "\n" + hint : "")), w);
            float done = UIStyle.label.CalcHeight(new GUIContent(q.doneText + "\n\n" + reward), w);
            float avail = 176f;   // od hlavičky úkolu po řádek „Postup“ nad tlačítky (dialog 340 px)
            return (offer, done, avail);
        }

        public void QuestBanner(string title, string sub)
        {
            bannerTitle = title; bannerSub = sub; bannerUntil = Time.time + 5f;
        }

        void DrawQuestBanner()
        {
            if (Time.time > bannerUntil || string.IsNullOrEmpty(bannerTitle)) return;
            float a = Mathf.Clamp01((bannerUntil - Time.time) / 0.8f);
            var r = new Rect(W / 2 - 260, 96, 520, 52);
            var c = new Color(1f, 0.85f, 0.35f, a);
            UIStyle.Shadow(new Rect(r.x, r.y, r.width, 26), "<b>" + bannerTitle + "</b>", UIStyle.title, c);
            UIStyle.Shadow(new Rect(r.x, r.y + 26, r.width, 20), bannerSub, UIStyle.labelCenter, new Color(1f, 1f, 1f, a));
        }

        public static string MarkText(Quests.Mark m) => m == Quests.Mark.Available || m == Quests.Mark.Locked ? "!" : m == Quests.Mark.None ? "" : "?";
        public static Color MarkColor(Quests.Mark m) => m == Quests.Mark.Available || m == Quests.Mark.Ready ? QYellow : QGrey;

        /// <summary>Velké ! / ? nad hlavou NPC (do 60 m).</summary>
        void DrawQuestMarkers(Camera cam)
        {
            RefreshMarks();
            foreach (var n in World.I.npcs)
            {
                if (n == null || n.mark == Quests.Mark.None) continue;
                var mk = n.mark;
                float dist = Vector3.Distance(n.transform.position, player.transform.position);
                if (dist > 60f) continue;
                if (!WorldToGui(cam, n.transform.position + Vector3.up * 2.75f, out Vector2 sp)) continue;
                float bob = Mathf.Sin(Time.time * 3f) * 3f;
                int size = 18 + 4 * Mathf.RoundToInt(Mathf.Lerp(3, 0, dist / 60f));   // jen 4 velikosti – každá nová velikost písma znovu vykresluje znaky
                TextBatch.Add(new Vector2(sp.x, sp.y - 17 + bob), MarkText(mk), MarkColor(mk), UIStyle.title, size / (float)UIStyle.title.fontSize);   // v0.29.1: společně se jmenovkami
            }
        }

        float marksAt; int marksCount = -1;
        /// <summary>v0.29.1: stav úkolů u NPC se dřív zjišťoval každý snímek dvakrát (svět a minimapa), stačí 4× za sekundu.</summary>
        void RefreshMarks()
        {
            var l = World.I.npcs;
            if (Time.unscaledTime < marksAt && l.Count == marksCount) return;
            marksAt = Time.unscaledTime + 0.25f; marksCount = l.Count;
            foreach (var n in l) if (n != null) n.mark = Quests.MarkFor(n, player.ch);
        }

        /// <summary>Sledování úkolu vlevo nahoře: příběhový úkol a úkol od Stájníka.</summary>
        void DrawQuestTracker()
        {
            var ch = player.ch; var d = ch.data;
            float y = 66f;   // pod ikonami efektů (32 px + čas pod nimi)
            var q = Quests.Current(d);
            if (q != null && Quests.Tracked(d, "main"))
            {
                if (!d.questAccepted)
                {
                    if (d.level >= q.minLevel)
                    {
                        UIStyle.Shadow(new Rect(10, y, 330, 16), "<b>! " + Loc.T("Nový úkol: ") + q.title + "</b>", UIStyle.chatLabel, QYellow);
                        UIStyle.Shadow(new Rect(10, y + 16, 330, 16), Loc.T("Jdi za: ") + Quests.NpcLabel(q.giver, q.giverMap), UIStyle.chatLabel, Color.white);
                    }
                    else UIStyle.Shadow(new Rect(10, y + 0, 330, 16), Loc.T("Další úkol od levelu ") + q.minLevel, UIStyle.chatLabel, QGrey);
                    y += d.level >= q.minLevel ? 34 : 18;
                }
                else
                {
                    bool done = Quests.Done(q, ch) || (q.type == QuestType.Talk);
                    UIStyle.Shadow(new Rect(10, y, 330, 16), "<b>" + NavMark(d, "main") + Loc.T("Úkol: ") + q.title + "</b>", UIStyle.chatLabel, new Color(0.6f, 1f, 0.6f));
                    string line = done ? (q.type == QuestType.Talk ? q.goal : Loc.T("Hotovo – jdi za: ") + Quests.NpcLabel(q.turnIn, q.turnInMap))
                                       : q.goal + (q.count > 1 ? "  " + Quests.Progress(q, ch) + " / " + q.count : "") + OutsideZone(q);
                    UIStyle.Shadow(new Rect(10, y + 16, 330, 16), line, UIStyle.chatLabel, done ? QYellow : Color.white);
                    y += 34;
                }
            }
            // v0.20.0: vedlejší a denní úkoly (jeden řádek na úkol)
            foreach (var aq in Quests.Active(d))
            {
                if (aq.kind == QuestKind.Main || !Quests.Tracked(d, Quests.Key(aq))) continue;
                bool done = Quests.Done(aq, ch);
                string line = done ? "<b>" + NavMark(d, Quests.Key(aq)) + aq.title + "</b> – " + Loc.T("hotovo, jdi za: ") + Quests.NpcLabel(aq.turnIn, aq.turnInMap)
                                   : "<b>" + NavMark(d, Quests.Key(aq)) + aq.title + "</b>  " + Quests.Progress(aq, ch) + " / " + aq.count + OutsideZone(aq);
                UIStyle.Shadow(new Rect(10, y, 420, 16), line, UIStyle.chatLabel, done ? QYellow : new Color(0.75f, 0.9f, 1f));
                y += 17;
            }
            LegendTracker(d, ref y);   // v0.28.0 (H3)
            if (d.horseQuest == 1 && Quests.Tracked(d, Quests.HorseKey))
            {
                bool done = d.horseQuestProgress >= LocalPlayer.HorseQuestCount;
                UIStyle.Shadow(new Rect(10, y, 330, 16), "<b>" + NavMark(d, Quests.HorseKey) + Loc.T("Úkol: ") + Loc.T("Kanci na pastvině") + "</b>", UIStyle.chatLabel, new Color(0.6f, 1f, 0.6f));
                UIStyle.Shadow(new Rect(10, y + 16, 330, 16), done ? Loc.T("Hotovo – jdi za: ") + Quests.NpcLabel(NpcKind.Stablemaster, 0) : Loc.T("Zabij Kančí rypáky (Vlčí pláně)") + "  " + d.horseQuestProgress + " / " + LocalPlayer.HorseQuestCount, UIStyle.chatLabel, done ? QYellow : Color.white);
                y += 34;
            }
            if (d.rideQuest == 1 && Quests.Tracked(d, LocalPlayer.RideKey))
            {
                bool done = d.rideQuestKills >= LocalPlayer.RideQuestKills && d.rideQuestMeters >= LocalPlayer.RideQuestMeters;
                UIStyle.Shadow(new Rect(10, y, 330, 16), "<b>" + NavMark(d, LocalPlayer.RideKey) + Loc.T("Úkol: ") + Loc.T("Jezdecký výcvik") + "</b>", UIStyle.chatLabel, new Color(0.6f, 1f, 0.6f));
                UIStyle.Shadow(new Rect(10, y + 16, 420, 16), done ? Loc.T("Hotovo – jdi za: ") + Quests.NpcLabel(NpcKind.Stablemaster, 0)
                    : Loc.T("Rudé tesáky (Údolí Puertono)") + "  " + d.rideQuestKills + " / " + LocalPlayer.RideQuestKills + Loc.T(",  na koni ") + Mathf.FloorToInt(d.rideQuestMeters) + " / " + LocalPlayer.RideQuestMeters + " m", UIStyle.chatLabel, done ? QYellow : Color.white);
                y += 34;
            }
            else if (d.rideQuest == 0 && d.horseQuest == 2 && d.level >= LocalPlayer.RideQuestLevel)
            {
                UIStyle.Shadow(new Rect(10, y, 330, 16), "<b>! " + Loc.T("Vedlejší úkol: ") + Loc.T("Jezdecký výcvik") + "</b>", UIStyle.chatLabel, QYellow);
                UIStyle.Shadow(new Rect(10, y + 16, 330, 16), Loc.T("Jdi za: ") + Quests.NpcLabel(NpcKind.Stablemaster, 0) + Loc.T(" – odměna: útok ze sedla"), UIStyle.chatLabel, Color.white);
                y += 34;
            }
            if (d.horseQuest == 0 && d.level >= LocalPlayer.HorseQuestLevel)
            {
                // vedlejší úkol na koně – připomínka, dokud ho hráč nepřijme
                UIStyle.Shadow(new Rect(10, y, 330, 16), "<b>! " + Loc.T("Vedlejší úkol: ") + Loc.T("Kanci na pastvině") + "</b>", UIStyle.chatLabel, QYellow);
                UIStyle.Shadow(new Rect(10, y + 16, 330, 16), Loc.T("Jdi za: ") + Quests.NpcLabel(NpcKind.Stablemaster, 0) + Loc.T(" – odměna: kůň"), UIStyle.chatLabel, Color.white);
                y += 34;
            }
            if (d.level >= 5 && d.skillGroup == 0)
            {
                UIStyle.Shadow(new Rect(10, y, 420, 16), Loc.T("Dosáhl jsi levelu 5 – zajdi za Mistrem dovedností ve vesnici a vyber si cestu."), UIStyle.chatLabel, new Color(1f, 0.85f, 0.4f));
                y += 18;
            }
            trackerBottom = y;
            DrawGatherBar();
        }

        /// <summary>v0.26.0 (K1): zaškrtávátko sledování a tlačítko šipky u úkolu v knize úkolů.</summary>
        void QuestCtl(PlayerData d, string key, float x, float y)
        {
            bool tr = Quests.Tracked(d, key);
            bool nt = UIStyle.CheckBox(new Rect(x, y, 22, 20), tr, "");
            if (nt != tr) Quests.SetTracked(d, key, nt);
            bool on = d.navQuest == key;
            if (GUI.Button(new Rect(x + 26, y, 36, 20), "▶", on ? UIStyle.tabOn : UIStyle.buttonSmall)) { Quests.ToggleNav(d, key); navNext = 0f; }
        }

        /// <summary>v0.26.0 (K1): šipka před úkolem, ke kterému hráč nastavil navigaci.</summary>
        static string NavMark(PlayerData d, string key) => d.navQuest == key ? "▶ " : "";

        /// <summary>„(mimo pásmo)“ u úkolu v pásmu / dungeonu, když tam hráč zrovna není.</summary>
        string OutsideZone(QuestDef q)
        {
            if (!q.IsZone && !q.IsMapKill) return "";
            var map = WorldMap.At(player.transform.position);
            bool inside = q.IsMapKill ? map != null && map.index == Quests.MapOf(q)
                                      : map != null && !map.IsDungeon && map.ZoneAt(player.transform.position)?.name == Loc.T(Quests.ZoneName(q));
            return inside ? "" : "  <color=#ff9977>(" + (q.IsMapKill ? Loc.T("mimo dungeon") : Loc.T("mimo pásmo")) + ")</color>";
        }

        /// <summary>v0.20.0 (Q3): ukazatel sběru nad hotbarem.</summary>
        void DrawGatherBar()
        {
            float p = player.GatherProgress;
            if (p < 0f) return;
            var r = new Rect(W / 2 - 110, H - 150, 220, 14);
            GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, new Color(0, 0, 0, 0.6f), 0, 0);
            GUI.DrawTexture(new Rect(r.x + 2, r.y + 2, (r.width - 4) * p, r.height - 4), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, new Color(0.55f, 0.95f, 0.5f), 0, 0);
            UIStyle.Shadow(new Rect(r.x, r.y - 18, r.width, 16), Loc.T("Sbírám: ") + player.GatherLabel, UIStyle.labelCenter, Color.white);
        }

        // ---------- dialog úkolu u NPC ----------
        QuestDef questSel;   // v0.20.0: vybraný úkol, když jich má NPC víc

        /// <summary>Vysvětlení pásma u úkolů „v pásmu“ (Q2) – kde pásmo je a co se počítá.</summary>
        public static string ZoneHint(QuestDef q)
        {
            if (q.IsZone) return "<color=#bbbbbb><size=11>" + Loc.T("Pásmo = oblast mapy s vlastními monstry (název vidíš u minimapy). Počítá se každé monstrum, které v něm zabiješ, kámen Fuanoh za ") + Quests.MetinZoneValue + ".</size></color>";
            if (q.IsMapKill) return "<color=#bbbbbb><size=11>" + Loc.T("Počítá se každé monstrum v dungeonu – stačí jeden průchod. Když dungeon všichni opustí, obnoví se.") + "</size></color>";
            if (q.type == QuestType.Fish) return "<color=#bbbbbb><size=11>" + Loc.T("Prut a návnadu prodává rybář Omar. Postav se čelem k vodě a použij prut z inventáře nebo z lišty.") + "</size></color>";
            if (q.type == QuestType.Mine) return "<color=#bbbbbb><size=11>" + Loc.T("Krumpáč prodává horník Bahir. S krumpáčem v inventáři klikni na žílu rudy.") + "</size></color>";
            if (q.type == QuestType.Gather) return "<color=#bbbbbb><size=11>" + Loc.T("Klikni na svítící věc a chvíli ji sbírej. Pohyb nebo zásah sběr přeruší.") + "</size></color>";
            return null;
        }

        static string KindLabel(QuestDef q) => q.kind == QuestKind.Side ? Loc.T("Vedlejší úkol") : q.kind == QuestKind.Daily ? Loc.T("Denní úkol") : Quests.Chapters[q.chapter];

        void DrawQuestDialog(float x, float y, float w)
        {
            var ch = player.ch; var d = ch.data;
            float by = dialogRect.yMax - 40;
            var n = dialogNpc;
            var list = Quests.AtNpc(n, ch);
            if (questSel != null && !list.Contains(questSel)) questSel = null;
            var main = Quests.Current(d);
            QuestDef q = questSel ?? (list.Count == 1 ? list[0] : null);
            bool board = n != null && n.kind == NpcKind.NoticeBoard;
            // v0.21.0 (K10): na nástěnce vždy odpočet do nového denního úkolu
            if (board) GUI.Label(new Rect(x + 90, y, w - 90, 18), "<color=#aaccff>" + Loc.T("Nový denní úkol za: ") + "<b>" + Quests.DailyLeftText() + "</b></color>", UIStyle.labelRight);   // vpravo nahoře, mimo tlačítka
            if (list.Count == 0 && board)
                GUI.Label(new Rect(x, y, w, 120), Loc.T("Dnešní úkol z nástěnky máš splněný. Rada vesnice děkuje – zítra tu bude viset nový vzkaz.") + "\n\n<color=#aaaaaa>" + Loc.T("Odměna za denní úkol: runy a zkušenosti podle tvého levelu.") + "</color>", UIStyle.label);
            else if (list.Count == 0)
            {
                if (main == null) GUI.Label(new Rect(x, y, w, 90), Loc.T("Splnil jsi všechny úkoly příběhu. Celá říše ti děkuje, hrdino!"), UIStyle.label);
                else
                {
                    string who = d.questAccepted ? Quests.NpcLabel(main.turnIn, main.turnInMap) : Quests.NpcLabel(main.giver, main.giverMap);
                    GUI.Label(new Rect(x, y, w, 120), Loc.T("Teď pro tebe nemám žádný úkol.") + "\n\n<color=#aaccff>" +
                        (d.questAccepted ? Loc.T("Tvůj úkol: ") + main.title + " – " + main.goal + "\n" + Loc.T("Odevzdáš ho: ") + who
                                         : Loc.T("Další úkol ti dá: ") + who + (d.level < main.minLevel ? " (" + Loc.T("od levelu ") + main.minLevel + ")" : "")) + "</color>", UIStyle.label);
                }
            }
            else if (q == null)
            {
                // víc úkolů u jednoho NPC: seznam
                GUI.Label(new Rect(x, y, w, 20), "<b><color=#f2cc73>" + Loc.T("Vyber úkol:") + "</color></b>", UIStyle.label);
                float ly = y + 26;
                foreach (var lq in list)
                {
                    var mk = Quests.MarkOf(lq, n, ch);
                    string mark = mk == Quests.Mark.Ready ? "<color=#ffd94a>?</color>" : mk == Quests.Mark.Available ? "<color=#ffd94a>!</color>" : mk == Quests.Mark.Locked ? "<color=#999999>!</color>" : "<color=#999999>?</color>";
                    if (GUI.Button(new Rect(x, ly, w, 28), "", UIStyle.button)) questSel = lq;
                    GUI.Label(new Rect(x + 8, ly + 5, w - 16, 20), "<b>" + mark + "</b>  " + lq.title + "  <color=#999999><size=11>(" + KindLabel(lq) + ")</size></color>", UIStyle.label);
                    ly += 32;
                }
            }
            else
            {
                bool acc = Quests.Accepted(d, q);
                string reward = "<color=#aaccff>" + Loc.T("Odměna: ") + Quests.RewardText(q, d.job) + "</color>";
                string hint = ZoneHint(q);
                GUI.Label(new Rect(x, y, w, 18), "<color=#999999>" + KindLabel(q) + "</color>", UIStyle.labelSmall);
                GUI.Label(new Rect(x, y + 16, w, 20), "<b><color=#f2cc73>" + q.title + "</color></b>", UIStyle.label);
                float ty = y + 40;
                if (!acc)
                {
                    GUI.Label(new Rect(x, ty, w, 210), q.text + "\n\n<color=#ffffff>" + Loc.T("Cíl: ") + q.goal + "</color>\n" + reward + (hint != null ? "\n" + hint : ""), UIStyle.label);
                    if (d.level < q.minLevel) GUI.Label(new Rect(x, by - 22, w, 20), Loc.T("<color=#ff8866>Potřebuješ level ") + q.minLevel + ".</color>", UIStyle.label);
                    else if (GUI.Button(new Rect(x, by, 110, 28), Loc.T("Přijmout"), UIStyle.button)) { player.AcceptQuest(q); if (q.kind == QuestKind.Daily || list.Count > 1) questSel = null; }
                }
                else if (Quests.Done(q, ch))
                {
                    GUI.Label(new Rect(x, ty, w, 200), q.doneText + "\n\n" + reward, UIStyle.label);
                    if (GUI.Button(new Rect(x, by, 140, 28), Loc.T("Odevzdat úkol"), UIStyle.button) && player.TurnInQuest(q))
                    {
                        questSel = null;
                        // další úkol od stejného NPC rovnou nabídnout
                        var mk = Quests.MarkFor(n, ch);
                        showQuest = mk == Quests.Mark.Available || mk == Quests.Mark.Ready;
                    }
                }
                else
                {
                    GUI.Label(new Rect(x, ty, w, 200), q.text + "\n\n<color=#ffffff>" + Loc.T("Cíl: ") + q.goal + "</color>" + (hint != null ? "\n" + hint : ""), UIStyle.label);
                    GUI.Label(new Rect(x, by - 22, w, 20), Loc.T("Postup: ") + Quests.Progress(q, ch) + " / " + q.count, UIStyle.label);
                }
            }
            if (GUI.Button(new Rect(dialogRect.xMax - 124, by, 110, 28), Loc.T("Zpět"), UIStyle.button))
            {
                if (questSel != null && list.Count > 1) questSel = null;
                else showQuest = false;
            }
        }

        // ---------- přehled úkolů (L) ----------
        void DrawQuestLog()
        {
            if (!questLogPlaced) { questLogPlaced = true; questLogRect.position = new Vector2(W / 2 - questLogRect.width / 2, 70); }
            Window(ref questLogRect, 11, Loc.T("Úkoly"), ref showQuestLog);
            if (!showQuestLog) return;
            var ch = player.ch; var d = ch.data;
            float x = questLogRect.x + 14, y = questLogRect.y + 34, w = questLogRect.width - 28;
            // v0.29.1: hodně přijatých úkolů se nevešlo na obrazovku – delší kniha se posouvá
            bool scroll = questLogNeed > questLogRect.height + 1f;
            if (scroll)
            {
                var view = new Rect(questLogRect.x + 4, questLogRect.y + 30, questLogRect.width - 8, questLogRect.height - 38);
                questLogScroll = GUI.BeginScrollView(view, questLogScroll, new Rect(view.x, view.y, view.width - 18, questLogNeed - 38));
                w -= 14;
            }
            else questLogScroll = Vector2.zero;
            var q = Quests.Current(d);
            // v0.26.0 (K1): u každého úkolu zaškrtnutí = ukazovat vlevo nahoře, ▶ = šipka vede sem
            GUI.Label(new Rect(x, y, w, 18), "<color=#999>" + Loc.T("Zaškrtnuté úkoly se ukazují na obrazovce, ▶ = šipka vede k tomuto úkolu.") + "</color>", UIStyle.labelSmall); y += 22;
            float cw = w - 68;   // místo pro ovládání vpravo
            GUI.Label(new Rect(x, y, w, 20), "<b><color=#f2cc73>" + Loc.T("Příběh") + "</color></b>", UIStyle.label); y += 22;
            if (q == null)
            {
                GUI.Label(new Rect(x, y, w, 40), Loc.T("Příběh je dokončen.") + (d.heroTitle ? " " + Loc.T("Jsi Hrdina Reeky!") : ""), UIStyle.label); y += 40;
            }
            else
            {
                string state;
                if (!d.questAccepted) state = d.level >= q.minLevel ? "<color=#ffd94a>" + Loc.T("Nový úkol – jdi za: ") + Quests.NpcLabel(q.giver, q.giverMap) + "</color>"
                                                               : "<color=#aaaaaa>" + Loc.T("Dostupný od levelu ") + q.minLevel + " – " + Quests.NpcLabel(q.giver, q.giverMap) + "</color>";
                else if (Quests.Done(q, ch) || q.type == QuestType.Talk) state = "<color=#ffd94a>" + (q.type == QuestType.Talk ? q.goal : Loc.T("Hotovo – jdi za: ") + Quests.NpcLabel(q.turnIn, q.turnInMap)) + "</color>";
                else state = Loc.T("Postup: ") + Quests.Progress(q, ch) + " / " + q.count;
                string body = "<color=#999999>" + Quests.Chapters[q.chapter] + "</color>\n<b>" + q.title + "</b>\n" + Loc.T("Cíl: ") + q.goal + "\n" + state +
                              "\n<color=#aaccff>" + Loc.T("Odměna: ") + Quests.RewardText(q, d.job) + "</color>";
                float h = UIStyle.label.CalcHeight(new GUIContent(body), cw);
                QuestCtl(d, "main", x + w - 62, y);
                GUI.Label(new Rect(x, y, cw, h), body, UIStyle.label); y += h + 8;
            }
            GUI.Label(new Rect(x, y, w, 20), "<b><color=#f2cc73>" + Loc.T("Vedlejší úkoly") + "</color></b>", UIStyle.label); y += 22;
            string horse = d.horseQuest == 2 ? "<color=#88dd88>" + Loc.T("Kanci na pastvině – splněno") + "</color>"
                : d.horseQuest == 1 ? Loc.T("Kanci na pastvině") + ": " + d.horseQuestProgress + " / " + LocalPlayer.HorseQuestCount + (d.horseQuestProgress >= LocalPlayer.HorseQuestCount ? " – <color=#ffd94a>" + Loc.T("jdi za: ") + Quests.NpcLabel(NpcKind.Stablemaster, 0) + "</color>" : "")
                : d.level >= LocalPlayer.HorseQuestLevel ? "<color=#ffd94a>" + Loc.T("Kanci na pastvině – nový úkol u Stájníka (Reeka)") + "</color>"
                : "<color=#aaaaaa>" + Loc.T("Kanci na pastvině – od levelu ") + LocalPlayer.HorseQuestLevel + "</color>";
            if (d.horseQuest == 1) QuestCtl(d, Quests.HorseKey, x + w - 62, y);
            GUI.Label(new Rect(x, y, cw, 36), horse, UIStyle.label); y += 30;
            if (d.horseQuest == 2)
            {
                string ride = d.rideQuest == 2 ? "<color=#88dd88>" + Loc.T("Jezdecký výcvik – splněno (útok ze sedla)") + "</color>"
                    : d.rideQuest == 1 ? Loc.T("Jezdecký výcvik") + ": " + d.rideQuestKills + " / " + LocalPlayer.RideQuestKills + ", " + Mathf.FloorToInt(d.rideQuestMeters) + " / " + LocalPlayer.RideQuestMeters + " m"
                    : d.level >= LocalPlayer.RideQuestLevel ? "<color=#ffd94a>" + Loc.T("Jezdecký výcvik – nový úkol u Stájníka (Reeka)") + "</color>"
                    : "<color=#aaaaaa>" + Loc.T("Jezdecký výcvik – od levelu ") + LocalPlayer.RideQuestLevel + "</color>";
                if (d.rideQuest == 1) QuestCtl(d, LocalPlayer.RideKey, x + w - 62, y);
                GUI.Label(new Rect(x, y, cw, 36), ride, UIStyle.label); y += 30;
            }
            if (d.level >= 35) LegendLog(d, x, w, cw, ref y);
            int sideDone = 0, sideOpen = 0;
            foreach (var sq in Quests.Sides)
            {
                var st = Quests.SideState(d, sq.id);
                if (st != null && st.state == 2) { sideDone++; continue; }
                if (st != null && st.state == 1)
                {
                    bool dn = Quests.Done(sq, ch);
                    string line = sq.title + ": " + (dn ? "<color=#ffd94a>" + Loc.T("hotovo – jdi za: ") + Quests.NpcLabel(sq.turnIn, sq.turnInMap) + "</color>" : sq.goal + "  " + Quests.Progress(sq, ch) + " / " + sq.count);
                    float h = Mathf.Max(22f, UIStyle.label.CalcHeight(new GUIContent(line), cw));
                    QuestCtl(d, sq.id, x + w - 62, y);
                    GUI.Label(new Rect(x, y, cw, h), line, UIStyle.label); y += h + 2;
                }
                else if (d.level >= sq.minLevel && Quests.AfterDone(d, sq)) sideOpen++;
            }
            GUI.Label(new Rect(x, y, w, 20), "<color=#aaaaaa>" + Loc.T("Splněno: ") + sideDone + " / " + Quests.Sides.Length + (sideOpen > 0 ? "   <color=#ffd94a>" + Loc.T("Nepřijaté: ") + sideOpen + "</color>" : "") + "</color>", UIStyle.label); y += 24;
            var dq = Quests.Daily(d);
            GUI.Label(new Rect(x, y, w, 20), "<b><color=#f2cc73>" + Loc.T("Denní úkol (nástěnka v Reece a Sodenu)") + "</color></b>", UIStyle.label); y += 22;
            string daily = d.dailyState == 2 ? "<color=#88dd88>" + Loc.T("Dnes splněno – nový za ") + Quests.DailyLeftText() + ".</color>"
                : d.dailyState == 1 ? dq.goal + ": " + Quests.Progress(dq, ch) + " / " + dq.count + (Quests.Done(dq, ch) ? " – <color=#ffd94a>" + Loc.T("odevzdej na nástěnce") + "</color>" : "")
                : "<color=#ffd94a>" + Loc.T("Na nástěnce čeká nový úkol.") + "</color>";
            if (d.dailyState == 1) QuestCtl(d, "daily", x + w - 62, y);
            GUI.Label(new Rect(x, y, cw, 36), daily, UIStyle.label); y += 28;
            GUI.Label(new Rect(x, y, w, 20), "<b><color=#f2cc73>" + Loc.T("Kapitoly") + "</color></b>", UIStyle.label); y += 22;
            for (int c = 0; c < Quests.Chapters.Length; c++)
            {
                int total = 0, done = 0;
                for (int i = 0; i < Quests.List.Length; i++) if (Quests.List[i].chapter == c) { total++; if (i < d.questStage) done++; }
                string col = done == total ? "#88dd88" : done > 0 || (q != null && q.chapter == c) ? "#ffffff" : "#888888";
                GUI.Label(new Rect(x, y, w - 60, 20), "<color=" + col + ">" + Quests.Chapters[c] + "</color>", UIStyle.label);
                GUI.Label(new Rect(x + w - 60, y, 60, 20), "<color=" + col + ">" + done + " / " + total + "</color>", UIStyle.labelRight);
                y += 22;
            }
            float need = y - questLogRect.y + 10;
            if (scroll) GUI.EndScrollView();
            if (Event.current.type == EventType.Repaint) { questLogNeed = need; questLogRect.height = Mathf.Clamp(need, 200, Mathf.Max(260, H - questLogRect.y - 70)); }
        }
    }
}
