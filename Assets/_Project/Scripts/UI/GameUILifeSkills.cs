using UnityEngine;

namespace M2
{
    /// <summary>v0.24.0: okénko rybaření (čekání, záběr, zdolávání) a ukazatel těžby nad rychlou lištou.</summary>
    public partial class GameUI
    {
        void DrawLifeSkills()
        {
            if (player == null || !LifeSkills.Active) return;
            if (LifeSkills.mode == LifeSkills.Mode.Mining)
            {
                float p = LifeSkills.MineProgress;
                var r = new Rect(W / 2 - 110, H - 150, 220, 14);
                UIStyle.Fill(r, new Color(0, 0, 0, 0.6f));
                UIStyle.Fill(new Rect(r.x + 2, r.y + 2, (r.width - 4) * p, r.height - 4), new Color(0.95f, 0.75f, 0.35f));
                UIStyle.Shadow(new Rect(r.x - 40, r.y - 18, r.width + 80, 16), Loc.T("Těžím: ") + LifeSkills.MineLabel, UIStyle.labelCenter, Color.white);
                return;
            }
            var d = player.ch.data;
            var box = new Rect(W / 2 - 170, H - 236, 340, LifeSkills.phase == LifeSkills.Phase.Reel ? 104 : 58);
            UIStyle.Fill(box, new Color(0.05f, 0.07f, 0.09f, 0.72f));
            UIStyle.Fill(new Rect(box.x, box.y, box.width, 2), new Color(0.35f, 0.7f, 0.85f, 0.9f));
            Mark(box);
            string head = Loc.T("Rybaření") + "  " + Loc.T("úr. ") + LifeSkills.FishLvl(d);
            UIStyle.Shadow(new Rect(box.x + 10, box.y + 5, box.width - 20, 18), "<b>" + head + "</b>", UIStyle.labelSmall, new Color(0.7f, 0.9f, 1f));
            float y = box.y + 26;
            switch (LifeSkills.phase)
            {
                case LifeSkills.Phase.Cast:
                case LifeSkills.Phase.Wait:
                    UIStyle.Shadow(new Rect(box.x, y, box.width, 20), Loc.T("Čekej, až se splávek potopí…  (pohyb = konec)"), UIStyle.labelCenter, Color.white);
                    break;
                case LifeSkills.Phase.Bite:
                    {
                        bool blink = Mathf.Repeat(Time.time, 0.3f) < 0.15f;
                        UIStyle.Shadow(new Rect(box.x, y - 2, box.width, 24), "<size=17><b>" + Loc.T("ZÁBĚR! Klikni / mezerník!") + "</b></size>", UIStyle.labelCenter, blink ? new Color(1f, 0.9f, 0.3f) : new Color(1f, 0.55f, 0.3f));
                        break;
                    }
                case LifeSkills.Phase.Reel:
                    {
                        UIStyle.Shadow(new Rect(box.x, y - 2, box.width, 18), Loc.T("Drž levé tlačítko / mezerník – udrž rybu v zeleném poli"), UIStyle.labelSmallCenter, Color.white);
                        var bar = new Rect(box.x + 14, y + 20, box.width - 28, 24);
                        UIStyle.Fill(bar, new Color(0.08f, 0.2f, 0.28f, 0.95f));
                        float inner = bar.width - 4;
                        var zone = new Rect(bar.x + 2 + inner * LifeSkills.zonePos, bar.y + 2, inner * LifeSkills.zoneWidth, bar.height - 4);
                        bool inside = LifeSkills.fishPos >= LifeSkills.zonePos && LifeSkills.fishPos <= LifeSkills.zonePos + LifeSkills.zoneWidth;
                        UIStyle.Fill(zone, inside ? new Color(0.4f, 0.95f, 0.45f, 0.85f) : new Color(0.35f, 0.7f, 0.4f, 0.6f));
                        // ryba: ikona úlovku (nebo kosočtverec, když ikona chybí)
                        float fx = bar.x + 2 + inner * LifeSkills.fishPos;
                        var def = DB.Item(LifeSkills.fishId);
                        var ic = def != null ? Icons.Item(def) : null;
                        var fr = new Rect(fx - 14, bar.y - 4, 28, 32);
                        if (ic != null) GUI.DrawTexture(fr, ic, ScaleMode.ScaleToFit);
                        else UIStyle.Fill(new Rect(fx - 4, bar.y + 4, 8, bar.height - 8), new Color(1f, 0.85f, 0.4f));
                        // postup zdolávání
                        var pr = new Rect(box.x + 14, bar.yMax + 8, box.width - 28, 8);
                        UIStyle.Fill(pr, new Color(0, 0, 0, 0.6f));
                        float p = Mathf.Clamp01(LifeSkills.progress);
                        UIStyle.Fill(new Rect(pr.x + 1, pr.y + 1, (pr.width - 2) * p, pr.height - 2), Color.Lerp(new Color(1f, 0.4f, 0.3f), new Color(0.5f, 1f, 0.5f), p));
                        break;
                    }
            }
            if (Event.current.type == EventType.Repaint) LifeSkills.MouseOverBox = box.Contains(Event.current.mousePosition);
        }
    }
}
