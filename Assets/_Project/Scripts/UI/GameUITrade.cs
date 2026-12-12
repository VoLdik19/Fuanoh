using UnityEngine;

namespace M2
{
    /// <summary>Okno obchodu mezi hráči (v0.12.3): moje a cizí nabídka po 4 × 5 políčkách, luny, potvrzení a odpočet.</summary>
    public partial class GameUI
    {
        Rect tradeRect = new Rect(0, 0, 330, 330);
        string tradeYangStr = "0";
        bool tradeOpenFlag;

        public void OpenTradeWindow()
        {
            tradeRect.position = new Vector2(Mathf.Max(8, invRect.x - tradeRect.width - 10), Mathf.Max(8, invRect.y + 40));
            tradeYangStr = "0";
            showInv = true;
            WindowSound();
        }

        void DrawTrade()
        {
            if (!Trade.Active) return;
            tradeOpenFlag = true;
            Window(ref tradeRect, 8, Loc.T("Obchod s hráčem ") + Trade.partnerName, ref tradeOpenFlag);
            if (!tradeOpenFlag) { Trade.Cancel(); return; }
            float cell = 32f;
            float lx = tradeRect.x + 16, rx = tradeRect.x + tradeRect.width - 16 - Trade.Cols * cell, gy = tradeRect.y + 52;
            GUI.Label(new Rect(lx, gy - 20, Trade.Cols * cell, 18), Loc.T("Ty"), UIStyle.labelSmallCenter);
            GUI.Label(new Rect(rx, gy - 20, Trade.Cols * cell, 18), Trade.partnerName, UIStyle.labelSmallCenter);
            // moje nabídka: klik = vrátit do inventáře, puštění drženého předmětu = přidat
            var myGrid = new Rect(lx, gy, Trade.Cols * cell, Trade.Rows * cell);
            for (int i = 0; i < Trade.Slots; i++)
            {
                var r = new Rect(lx + i % Trade.Cols * cell, gy + i / Trade.Cols * cell, cell, cell);
                GUI.Box(r, GUIContent.none, UIStyle.slot);
                if (i < Trade.mine.Count)
                {
                    DrawItem(r, Trade.mine[i].item);
                    if (r.Contains(Event.current.mousePosition)) Tip(Trade.mine[i].item);
                }
            }
            int c = Click(myGrid);
            if (c != 0)
            {
                if (drag == DragKind.Inv && dragEntry != null) { Trade.AddEntry(dragEntry); drag = DragKind.None; }
                else if (drag == DragKind.None)
                {
                    Vector2 mp = Event.current.mousePosition - myGrid.position;
                    int i = Mathf.Clamp((int)(mp.y / cell), 0, Trade.Rows - 1) * Trade.Cols + Mathf.Clamp((int)(mp.x / cell), 0, Trade.Cols - 1);
                    Trade.RemoveAt(i);
                }
            }
            // nabídka druhého hráče
            for (int i = 0; i < Trade.Slots; i++)
            {
                var r = new Rect(rx + i % Trade.Cols * cell, gy + i / Trade.Cols * cell, cell, cell);
                GUI.Box(r, GUIContent.none, UIStyle.slot);
                if (i < Trade.theirs.Length && Trade.theirs[i] != null)
                {
                    DrawItem(r, Trade.theirs[i]);
                    if (r.Contains(Event.current.mousePosition)) Tip(Trade.theirs[i]);
                }
            }
            // potvrzení = zelený rámeček kolem mřížky
            if (Event.current.type == EventType.Repaint)
            {
                var ok = new Color(0.45f, 1f, 0.45f, 0.9f);
                if (Trade.myOk) UIStyle.DrawBorder(new Rect(lx - 3, gy - 3, myGrid.width + 6, myGrid.height + 6), ok);
                if (Trade.theirOk) UIStyle.DrawBorder(new Rect(rx - 3, gy - 3, myGrid.width + 6, myGrid.height + 6), ok);
            }
            // luny
            float yy = gy + Trade.Rows * cell + 8;
            GUI.Label(new Rect(lx, yy, 40, 20), Loc.T("Luny") + ":", UIStyle.labelSmall);
            // pole ukazuje skutečnou nabídku (např. po oříznutí na stav lun), dokud do něj hráč zrovna nepíše
            if (GUI.GetNameOfFocusedControl() != "tradeYang") tradeYangStr = Trade.myYang.ToString();
            GUI.SetNextControlName("tradeYang");
            string ns = GUI.TextField(new Rect(lx + 40, yy, Trade.Cols * cell - 40, 20), tradeYangStr, 10, UIStyle.textField);
            if (ns != tradeYangStr)
            {
                string digits = "";
                foreach (char ch in ns) if (char.IsDigit(ch)) digits += ch;
                long.TryParse(digits, out long v);
                long y = System.Math.Min(v, player.ch.data.yang);
                tradeYangStr = digits.Length == 0 ? "" : y.ToString();
                Trade.SetYang(y);
            }
            UIStyle.Shadow(new Rect(rx, yy, Trade.Cols * cell, 20), Loc.Money(Trade.theirYang), UIStyle.labelRight, UIStyle.goldC);
            yy += 28;
            // stav a tlačítka
            string st = Trade.doneAt > 0 ? Loc.T("Výměna za ") + Mathf.Max(1, Mathf.CeilToInt(Trade.doneAt - Time.time)) + " s…"
                : Trade.myOk ? Loc.T("Čeká se na druhého hráče…")
                : Trade.theirOk ? Loc.T("Druhý hráč potvrdil.") : Loc.T("PTM v inventáři = nabídnout");
            GUI.Label(new Rect(tradeRect.x, yy, tradeRect.width, 18), st, UIStyle.labelSmallCenter);
            yy += 22;
            GUI.enabled = !Trade.myOk;
            if (GUI.Button(new Rect(tradeRect.x + 20, yy, 135, 28), Loc.T("Potvrdit"), UIStyle.button)) Trade.Confirm();
            GUI.enabled = true;
            if (GUI.Button(new Rect(tradeRect.xMax - 155, yy, 135, 28), Loc.T("Zrušit"), UIStyle.button)) Trade.Cancel();
        }
    }
}
