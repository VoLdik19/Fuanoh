using UnityEngine;

namespace M2
{
    /// <summary>v0.28.0: výběr obtížnosti chrámu, hlasování o kořisti a okno legendární zbraně u kováře.</summary>
    public partial class GameUI
    {
        // ------------------------------------------------------------------ obtížnost
        Vector3? templeAsk;
        public bool TempleAsking => templeAsk.HasValue;
        /// <summary>Hráč stojí v kruhu před chrámem a má odemčenou těžkou verzi.</summary>
        public void AskTemple(Vector3 ring) { if (!templeAsk.HasValue) { templeAsk = ring; Sfx.Play(SfxId.Equip, 0.5f); } }

        void DrawTempleAsk()
        {
            if (!templeAsk.HasValue) return;
            Vector3 v = player.transform.position - templeAsk.Value; v.y = 0;
            if (v.magnitude > 8f || player.IsDead) { templeAsk = null; return; }
            var r = new Rect(W / 2 - 200, H / 2 - 150, 400, 170);
            UIStyle.DropShadow(r);
            GUI.Box(r, GUIContent.none, UIStyle.panel);
            Mark(r);
            GUI.Label(new Rect(r.x + 14, r.y + 10, r.width - 28, 22), "<b>" + Loc.T("Zapečetěný chrám") + "</b>", UIStyle.labelCenter);
            GUI.Label(new Rect(r.x + 14, r.y + 38, r.width - 28, 70), HardMode.Describe(Temple.MapIndex), UIStyle.label);
            float by = r.yMax - 42;
            var p = player;
            if (UIStyle.PressButton(new Rect(r.x + 14, by, 118, 28), Loc.T("Normální"))) { templeAsk = null; HardMode.Request(p, Temple.MapIndex, false, () => Temple.Enter(p)); }
            else if (UIStyle.PressButton(new Rect(r.x + 141, by, 118, 28), "<color=#ff8866>" + Loc.T("Těžká") + "</color>")) { templeAsk = null; HardMode.Request(p, Temple.MapIndex, true, () => Temple.Enter(p)); }
            else if (UIStyle.PressButton(new Rect(r.xMax - 132, by, 118, 28), Loc.T("Zrušit"))) templeAsk = null;
        }

        // ------------------------------------------------------------------ hlasování o kořisti (M3)
        void DrawLootRolls()
        {
            LootRoll.Offers.RemoveAll(o => Time.time > o.until);
            const float w = 330f, h = 92f;
            for (int i = 0; i < LootRoll.Offers.Count && i < 4; i++)
            {
                var o = LootRoll.Offers[i];
                var r = new Rect(W / 2 - w / 2, H - 190 - (i + 1) * (h + 6), w, h);
                UIStyle.DropShadow(r);
                GUI.Box(r, GUIContent.none, UIStyle.panel);
                Mark(r);
                int cells = Mathf.Clamp(o.it.Def.height, 1, 2);
                var ir = new Rect(r.x + 10, r.y + 10, 32, 32 * cells);
                GUI.Box(ir, GUIContent.none, UIStyle.slot);
                DrawItem(ir, o.it);
                if (r.Contains(Event.current.mousePosition) && Event.current.mousePosition.y < r.y + 46) Tip(o.it);
                string col = o.it.Def.IsEquip ? "#88c8ff" : "#f2cc73";
                GUI.Label(new Rect(r.x + 52, r.y + 8, w - 100, 22), "<b><color=" + col + ">" + o.it.DisplayName + "</color></b>" + (o.it.count > 1 ? " ×" + o.it.count : ""), UIStyle.label);
                float left = o.until - Time.time;
                GUI.Label(new Rect(r.xMax - 46, r.y + 8, 36, 20), Mathf.CeilToInt(left) + " s", UIStyle.labelRight);
                UIStyle.Bar(new Rect(r.x + 52, r.y + 32, w - 64, 7), left / LootRoll.Seconds, UIStyle.gold, null);
                float bw = (w - 64 - 12) / 3f, bx = r.x + 52, by = r.yMax - 38;
                bool en = GUI.enabled;
                GUI.enabled = en && o.canNeed;
                bool need = UIStyle.PressButton(new Rect(bx, by, bw, 28), Loc.T("Chci"));
                GUI.enabled = en;
                if (need) { LootRoll.Answer(o, LootRoll.Need); return; }
                if (UIStyle.PressButton(new Rect(bx + bw + 6, by, bw, 28), Loc.T("Na prodej"))) { LootRoll.Answer(o, LootRoll.Greed); return; }
                if (UIStyle.PressButton(new Rect(bx + 2 * (bw + 6), by, bw, 28), Loc.T("Nechci"))) { LootRoll.Answer(o, LootRoll.Pass); return; }
                if (!o.canNeed && new Rect(bx, by, bw, 28).Contains(Event.current.mousePosition)) tipText = Loc.T("Tvoje povolání tento předmět neunese.");
            }
        }

        // ------------------------------------------------------------------ legendární zbraň (H3)
        bool legendOpen;
        public void CloseAllForTest() { dialogNpc = null; shopNpc = null; showSmith = false; storeNpc = null; showInv = showChar = false; legendOpen = false; templeAsk = null; }
        public void TestOpenLegend(Npc smith) { OpenNpc(smith); showQuest = false; legendOpen = true; }

        void DrawLegend(float x, float y, float w, float by)
        {
            var ch = player.ch; var d = ch.data;
            int n = Legend.Next(d);
            var have = Legend.Find(d);
            string kind = have != null ? have.id.Substring(0, have.id.Length - 1) : Legend.DefaultKind(d);
            // tři stupně vedle sebe
            for (int i = 0; i < Legend.MaxTier; i++)
            {
                var it = new ItemInstance(kind + (i + 1));
                bool mine = i < d.legendTier;
                var r = new Rect(x + i * (w / 3f), y, w / 3f - 6, 96);
                GUI.Box(r, GUIContent.none, UIStyle.slot);
                if (i == n && Event.current.type == EventType.Repaint) UIStyle.DrawBorder(r, UIStyle.goldC);
                float ih = 32 * Mathf.Clamp(it.Def.height, 1, 2);
                var old = GUI.color;
                if (!mine) GUI.color = new Color(1f, 1f, 1f, 0.55f);
                DrawItem(new Rect(r.center.x - 16, r.y + 6 + (64 - ih) / 2, 32, ih), it);
                GUI.color = old;
                GUI.Label(new Rect(r.x, r.yMax - 24, r.width, 20), (mine ? "<color=#88dd88>" : "<color=#bbbbbb>") + "Lv " + Legend.Steps[i].level + (mine ? " ✓" : "") + "</color>", UIStyle.labelCenter);
                if (r.Contains(Event.current.mousePosition)) Tip(it);
            }
            y += 104;
            if (n < 0)
            {
                GUI.Label(new Rect(x, y, w, 60), Loc.T("Lepší zbraň už ukovat neumím. Nos ji se ctí."), UIStyle.label);
                y += 40;
            }
            else
            {
                var s = Legend.Steps[n];
                if (!d.legendActive)
                {
                    string txt = n == 0
                        ? Loc.T("Pro každého bojovníka umím ukovat jednu zbraň, která s ním poroste. Není o moc silnější než ty nejlepší z obchodu, ale má vlastní moc a nikdo jiný ji neunese. Nejdřív mi ukaž, že si ji zasloužíš.")
                        : Loc.T("Tvoje zbraň může zesílit. Vylepšení, bonusy i drahokamy jí zůstanou.");
                    float h = UIStyle.label.CalcHeight(new GUIContent(txt), w);
                    GUI.Label(new Rect(x, y, w, h), txt, UIStyle.label); y += h + 6;
                }
                void Row(string what, int have2, int need) { if (need <= 0) return; GUI.Label(new Rect(x, y, w, 20), (have2 >= need ? "<color=#88dd88>" : "<color=#ffffff>") + what + ":  " + Mathf.Min(have2, need) + " / " + need + "</color>", UIStyle.label); y += 20; }
                Row(string.Format(Loc.T("Bossové (Lv {0}+)"), s.minMob), d.legendActive ? d.legendBoss : 0, s.bosses);
                Row(string.Format(Loc.T("Kameny Fuanoh (Lv {0}+)"), s.minMob), d.legendActive ? d.legendMetin : 0, s.metins);
                Row(Loc.T("Truhly z těžkých dungeonů"), d.legendActive ? d.legendHard : 0, s.hard);
                Row(DB.Item("mat_black_ore").name, ch.inv.Count("mat_black_ore"), s.ore);
                Row(DB.Item(s.extra).name, ch.inv.Count(s.extra), s.extraN);
                GUI.Label(new Rect(x, y, w, 20), (d.yang >= s.yang ? "<color=#88dd88>" : "<color=#ffffff>") + Loc.T("Cena: ") + Loc.Money(s.yang) + "</color>", UIStyle.label); y += 20;
            }
            string why = null; bool ok = true;
            if (n >= 0 && !d.legendActive)
            {
                bool lv = d.level >= Legend.Steps[n].level;
                bool en = GUI.enabled; GUI.enabled = en && lv;
                if (GUI.Button(new Rect(x, by, 150, 28), lv ? Loc.T("Přijmout úkol") : Loc.T("Od levelu ") + Legend.Steps[n].level, UIStyle.button)) Legend.Accept(player);
                GUI.enabled = en;
            }
            else if (n >= 0)
            {
                bool en = GUI.enabled; GUI.enabled = en && Legend.KillsDone(d);
                if (GUI.Button(new Rect(x, by, 150, 28), n == 0 ? Loc.T("Ukovat zbraň") : Loc.T("Zesílit zbraň"), UIStyle.button)) ok = Legend.Forge(player, out why);
                GUI.enabled = en;
            }
            if (d.legendTier > 0 && have == null)
            { if (GUI.Button(new Rect(x + 156, by, 200, 28), Loc.T("Ukovat znovu: ") + Loc.Money(Legend.ReforgeCost), UIStyle.button)) ok = Legend.Reforge(player, out why); }
            else if (d.legendTier > 0 && d.job == DB.JobNinja)
            { if (GUI.Button(new Rect(x + 156, by, 200, 28), Loc.T("Dýky / luk: ") + Loc.Money(Legend.SwapCost), UIStyle.button)) ok = Legend.Swap(player, out why); }
            if (!ok && why != null) ch.Msg(why, new Color(1f, 0.6f, 0.4f));
            if (GUI.Button(new Rect(dialogRect.xMax - 94, by, 80, 28), Loc.T("Zpět"), UIStyle.button)) legendOpen = false;
        }

        /// <summary>Řádky úkolu na legendární zbraň vlevo nahoře.</summary>
        void LegendTracker(PlayerData d, ref float y)
        {
            int n = Legend.Next(d);
            if (n < 0 || !d.legendActive || !Quests.Tracked(d, Legend.Key)) return;
            var s = Legend.Steps[n];
            bool done = Legend.KillsDone(d);
            UIStyle.Shadow(new Rect(10, y, 330, 16), "<b>" + NavMark(d, Legend.Key) + Loc.T("Úkol: ") + Loc.T("Legendární zbraň") + "</b>", UIStyle.chatLabel, new Color(0.6f, 1f, 0.6f));
            UIStyle.Shadow(new Rect(10, y + 16, 420, 16), done ? Loc.T("Hotovo – jdi za: ") + Quests.NpcLabel(NpcKind.Blacksmith, 0) : LegendProgress(d, s), UIStyle.chatLabel, done ? QYellow : Color.white);
            y += 34;
        }

        static string LegendProgress(PlayerData d, Legend.Step s) => Loc.T("bossové") + " " + d.legendBoss + " / " + s.bosses + ",  " + Loc.T("kameny Fuanoh") + " " + d.legendMetin + " / " + s.metins
            + (s.hard > 0 ? ",  " + Loc.T("těžká truhla") + " " + d.legendHard + " / " + s.hard : "") + "  (Lv " + s.minMob + "+)";

        /// <summary>Řádek v knize úkolů.</summary>
        void LegendLog(PlayerData d, float x, float w, float cw, ref float y)
        {
            int n = Legend.Next(d);
            string t = n < 0 ? "<color=#88dd88>" + Loc.T("Legendární zbraň – hotovo") + "</color>"
                : d.legendActive ? Loc.T("Legendární zbraň") + ": " + (Legend.KillsDone(d) ? "<color=#ffd94a>" + Loc.T("jdi za: ") + Quests.NpcLabel(NpcKind.Blacksmith, 0) + "</color>" : LegendProgress(d, Legend.Steps[n]))
                : d.level >= Legend.Steps[n].level ? "<color=#ffd94a>" + (n == 0 ? Loc.T("Legendární zbraň – úkol u Kováře") : Loc.T("Legendární zbraň – může zesílit u Kováře")) + "</color>"
                : "<color=#aaaaaa>" + Loc.T("Legendární zbraň – od levelu ") + Legend.Steps[n].level + "</color>";
            if (d.legendActive) QuestCtl(d, Legend.Key, x + w - 62, y);
            GUI.Label(new Rect(x, y, cw, 36), t, UIStyle.label); y += 30;
        }
    }
}
