using UnityEngine;

namespace M2
{
    /// <summary>Část herního UI pro úkoly: dialog úkolu u NPC, značky ! a ? nad NPC, sledování úkolu vlevo nahoře, oznámení a přehled úkolů (L).</summary>
    public partial class GameUI
    {
        public bool showQuestLog;
        Rect questLogRect = new Rect(0, 0, 440, 470);
        bool questLogPlaced;
        string bannerTitle, bannerSub;
        float bannerUntil;
        public float trackerBottom = 50f;   // kde končí sledování úkolů (panel party se kreslí pod ním)

        static readonly Color QYellow = new Color(1f, 0.85f, 0.25f), QGrey = new Color(0.7f, 0.7f, 0.7f);

        // ---- pro testy
        public ItemInstance testTipItem;
        public bool TestShowQuest => showQuest;
        public bool TestDialogOpen => dialogNpc != null;
        /// <summary>Výška textu nabídky a textu odevzdání úkolu oproti místu v dialogu (kontrola, že se text vejde).</summary>
        public (float offer, float done, float avail) TestQuestTextHeights(QuestDef q)
        {
            float w = dialogRect.width - 28;
            string reward = "<color=#aaccff>" + Loc.T("Odměna: ") + Quests.RewardText(q, player.ch.data.job) + "</color>";
            float offer = UIStyle.label.CalcHeight(new GUIContent(q.text + "\n\n" + Loc.T("Cíl: ") + q.goal + "\n" + reward), w);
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
            int fs = UIStyle.title.fontSize;
            foreach (var n in World.I.npcs)
            {
                if (n == null) continue;
                var mk = Quests.MarkFor(n, player.ch);
                if (mk == Quests.Mark.None) continue;
                float dist = Vector3.Distance(n.transform.position, player.transform.position);
                if (dist > 60f) continue;
                if (!WorldToGui(cam, n.transform.position + Vector3.up * 2.75f, out Vector2 sp)) continue;
                float bob = Mathf.Sin(Time.time * 3f) * 3f;
                UIStyle.title.fontSize = 18 + 4 * Mathf.RoundToInt(Mathf.Lerp(3, 0, dist / 60f));   // jen 4 velikosti – každá nová velikost písma znovu vykresluje znaky
                UIStyle.Shadow(new Rect(sp.x - 30, sp.y - 34 + bob, 60, 34), "<b>" + MarkText(mk) + "</b>", UIStyle.title, MarkColor(mk));
            }
            UIStyle.title.fontSize = fs;
        }

        /// <summary>Sledování úkolu vlevo nahoře: příběhový úkol a úkol od Stájníka.</summary>
        void DrawQuestTracker()
        {
            var ch = player.ch; var d = ch.data;
            float y = 66f;   // pod ikonami efektů (32 px + čas pod nimi)
            var q = Quests.Current(d);
            if (q != null)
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
                    UIStyle.Shadow(new Rect(10, y, 330, 16), "<b>" + Loc.T("Úkol: ") + q.title + "</b>", UIStyle.chatLabel, new Color(0.6f, 1f, 0.6f));
                    string line = done ? (q.type == QuestType.Talk ? q.goal : Loc.T("Hotovo – jdi za: ") + Quests.NpcLabel(q.turnIn, q.turnInMap))
                                       : q.goal + (q.count > 1 ? "  " + Quests.Progress(q, ch) + " / " + q.count : "");
                    UIStyle.Shadow(new Rect(10, y + 16, 330, 16), line, UIStyle.chatLabel, done ? QYellow : Color.white);
                    y += 34;
                }
            }
            if (d.horseQuest == 1)
            {
                bool done = d.horseQuestProgress >= LocalPlayer.HorseQuestCount;
                UIStyle.Shadow(new Rect(10, y, 330, 16), "<b>" + Loc.T("Úkol: ") + Loc.T("Kanci na pastvině") + "</b>", UIStyle.chatLabel, new Color(0.6f, 1f, 0.6f));
                UIStyle.Shadow(new Rect(10, y + 16, 330, 16), done ? Loc.T("Hotovo – jdi za: ") + Quests.NpcLabel(NpcKind.Stablemaster, 0) : Loc.T("Zabij Kančí rypáky (Vlčí pláně)") + "  " + d.horseQuestProgress + " / " + LocalPlayer.HorseQuestCount, UIStyle.chatLabel, done ? QYellow : Color.white);
                y += 34;
            }
            else if (d.horseQuest == 0 && d.level >= LocalPlayer.HorseQuestLevel)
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
        }

        // ---------- dialog úkolu u NPC ----------
        void DrawQuestDialog(float x, float y, float w)
        {
            var ch = player.ch; var d = ch.data;
            float by = dialogRect.yMax - 40;
            var n = dialogNpc;
            var q = Quests.Current(d);
            bool here = q != null && ((!d.questAccepted && Quests.IsGiver(q, n)) || (d.questAccepted && Quests.IsTurnIn(q, n)));
            if (q == null)
            {
                GUI.Label(new Rect(x, y, w, 90), Loc.T("Splnil jsi všechny úkoly příběhu. Celá říše ti děkuje, hrdino!"), UIStyle.label);
            }
            else if (!here)
            {
                string who = d.questAccepted ? Quests.NpcLabel(q.turnIn, q.turnInMap) : Quests.NpcLabel(q.giver, q.giverMap);
                GUI.Label(new Rect(x, y, w, 120), Loc.T("Teď pro tebe nemám žádný úkol.") + "\n\n<color=#aaccff>" +
                    (d.questAccepted ? Loc.T("Tvůj úkol: ") + q.title + " – " + q.goal + "\n" + Loc.T("Odevzdáš ho: ") + who
                                     : Loc.T("Další úkol ti dá: ") + who + (d.level < q.minLevel ? " (" + Loc.T("od levelu ") + q.minLevel + ")" : "")) + "</color>", UIStyle.label);
            }
            else
            {
                string reward = "<color=#aaccff>" + Loc.T("Odměna: ") + Quests.RewardText(q, d.job) + "</color>";
                GUI.Label(new Rect(x, y, w, 18), "<color=#999999>" + Quests.Chapters[q.chapter] + "</color>", UIStyle.labelSmall);
                GUI.Label(new Rect(x, y + 16, w, 20), "<b><color=#f2cc73>" + q.title + "</color></b>", UIStyle.label);
                float ty = y + 40;
                if (!d.questAccepted)
                {
                    GUI.Label(new Rect(x, ty, w, 200), q.text + "\n\n<color=#ffffff>" + Loc.T("Cíl: ") + q.goal + "</color>\n" + reward, UIStyle.label);
                    if (d.level < q.minLevel) GUI.Label(new Rect(x, by - 22, w, 20), Loc.T("<color=#ff8866>Potřebuješ level ") + q.minLevel + ".</color>", UIStyle.label);
                    else if (GUI.Button(new Rect(x, by, 110, 28), Loc.T("Přijmout"), UIStyle.button)) player.AcceptQuest();
                }
                else if (Quests.Done(q, ch))
                {
                    GUI.Label(new Rect(x, ty, w, 200), q.doneText + "\n\n" + reward, UIStyle.label);
                    if (GUI.Button(new Rect(x, by, 140, 28), Loc.T("Odevzdat úkol"), UIStyle.button) && player.TurnInQuest())
                    {
                        showQuest = false;
                        // další úkol od stejného NPC rovnou nabídnout
                        if (Quests.MarkFor(n, ch) == Quests.Mark.Available) showQuest = true;
                    }
                }
                else
                {
                    GUI.Label(new Rect(x, ty, w, 200), q.text + "\n\n<color=#ffffff>" + Loc.T("Cíl: ") + q.goal + "</color>", UIStyle.label);
                    GUI.Label(new Rect(x, by - 22, w, 20), Loc.T("Postup: ") + Quests.Progress(q, ch) + " / " + q.count, UIStyle.label);
                }
            }
            if (GUI.Button(new Rect(dialogRect.xMax - 124, by, 110, 28), Loc.T("Zpět"), UIStyle.button)) showQuest = false;
        }

        // ---------- přehled úkolů (L) ----------
        void DrawQuestLog()
        {
            if (!questLogPlaced) { questLogPlaced = true; questLogRect.position = new Vector2(W / 2 - questLogRect.width / 2, 70); }
            Window(ref questLogRect, 11, Loc.T("Úkoly"), ref showQuestLog);
            if (!showQuestLog) return;
            var ch = player.ch; var d = ch.data;
            float x = questLogRect.x + 14, y = questLogRect.y + 34, w = questLogRect.width - 28;
            var q = Quests.Current(d);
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
                float h = UIStyle.label.CalcHeight(new GUIContent(body), w);
                GUI.Label(new Rect(x, y, w, h), body, UIStyle.label); y += h + 8;
            }
            GUI.Label(new Rect(x, y, w, 20), "<b><color=#f2cc73>" + Loc.T("Vedlejší úkoly") + "</color></b>", UIStyle.label); y += 22;
            string horse = d.horseQuest == 2 ? "<color=#88dd88>" + Loc.T("Kanci na pastvině – splněno") + "</color>"
                : d.horseQuest == 1 ? Loc.T("Kanci na pastvině") + ": " + d.horseQuestProgress + " / " + LocalPlayer.HorseQuestCount + (d.horseQuestProgress >= LocalPlayer.HorseQuestCount ? " – <color=#ffd94a>" + Loc.T("jdi za: ") + Quests.NpcLabel(NpcKind.Stablemaster, 0) + "</color>" : "")
                : d.level >= LocalPlayer.HorseQuestLevel ? "<color=#ffd94a>" + Loc.T("Kanci na pastvině – nový úkol u Stájníka (Reeka)") + "</color>"
                : "<color=#aaaaaa>" + Loc.T("Kanci na pastvině – od levelu ") + LocalPlayer.HorseQuestLevel + "</color>";
            GUI.Label(new Rect(x, y, w, 36), horse, UIStyle.label); y += 30;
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
            if (Event.current.type == EventType.Repaint) questLogRect.height = Mathf.Max(200, need);
        }
    }
}
