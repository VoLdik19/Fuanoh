using UnityEngine;

namespace M2
{
    /// <summary>v0.19.0 (H2): ukazatel výpravy do Dolů Černé rudy – čas, hranice truhel a výsledek.</summary>
    public partial class GameUI
    {
        void DrawMineTimer()
        {
            if (player == null || !Mine.In(player.transform.position)) return;
            var st = Mine.State;
            var r = new Rect(W / 2 - 150, 62, 300, 50);
            UIStyle.Fill(r, new Color(0.05f, 0.04f, 0.06f, 0.55f));
            UIStyle.Fill(new Rect(r.x, r.y, r.width, 2), new Color(0.85f, 0.65f, 0.3f, 0.8f));
            Mark(r);
            string head; Color hc;
            float t = Mine.Elapsed;
            if (st == Mine.RunState.Running)
            {
                int tier = Mine.TierFor(t);
                head = Loc.T("Doly Černé rudy  ") + Mine.Clock(t) + " / " + Mine.Clock(Mine.TimeLimit);
                hc = Mine.Remaining < 60f && Mathf.Repeat(Time.time, 1f) < 0.5f ? new Color(1f, 0.4f, 0.3f) : Mine.TierColor(tier);
            }
            else if (st == Mine.RunState.Done) { head = Loc.T("Hotovo za ") + Mine.Clock(Mine.FinishTime) + " – " + Mine.TierName(Mine.Tier) + Loc.T(" truhla"); hc = Mine.TierColor(Mine.Tier); }
            else if (st == Mine.RunState.Failed) { head = Loc.T("Čas vypršel"); hc = new Color(1f, 0.45f, 0.35f); }
            else { head = Loc.T("Doly Černé rudy"); hc = new Color(0.9f, 0.85f, 0.75f); }
            UIStyle.Shadow(new Rect(r.x, r.y + 5, r.width, 20), "<b>" + head + "</b>", UIStyle.labelCenter, hc);
            // hranice truhel: aktuální stupeň svítí, propadlé jsou šedé
            float cw = r.width / 3f;
            for (int i = 0; i < 3; i++)
            {
                bool past = st == Mine.RunState.Running ? t > Mine.TierTimes[i] : (st == Mine.RunState.Done ? i < Mine.Tier : true);
                bool cur = st == Mine.RunState.Running ? Mine.TierFor(t) == i : st == Mine.RunState.Done && Mine.Tier == i;
                Color c = past ? new Color(0.5f, 0.5f, 0.5f) : Mine.TierColor(i);
                if (!cur) c.a = 0.75f;
                string txt = Mine.TierName(i) + " " + Mine.Clock(Mine.TierTimes[i]);
                UIStyle.Shadow(new Rect(r.x + i * cw, r.y + 27, cw, 18), cur ? "<b>" + txt + "</b>" : txt, UIStyle.labelCenter, c);
            }
        }
    }
}
