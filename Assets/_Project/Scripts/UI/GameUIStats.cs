using Unity.Profiling;
using UnityEngine;

namespace M2
{
    /// <summary>Panel výkonu (F3): FPS, čas snímku (průměr a nejhorší za 1 s), monstra, volání kreslení, kvalita a ping.</summary>
    public partial class GameUI
    {
        public static bool ShowStats
        {
            get => PlayerPrefs.GetInt("show_stats", 0) == 1;
            set { PlayerPrefs.SetInt("show_stats", value ? 1 : 0); if (!value) DisposeStats(); }
        }

        static ProfilerRecorder recDraws;
        float stAcc, stWorst, stNext; int stFrames;
        string stText = "";

        static void DisposeStats() { if (recDraws.Valid) recDraws.Dispose(); }

        void DrawStats()
        {
            if (!ShowStats || player == null) return;
            if (Event.current.type == EventType.Repaint)
            {
                if (!recDraws.Valid) recDraws = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count");
                float dt = Time.unscaledDeltaTime * 1000f;
                stAcc += dt; stFrames++; if (dt > stWorst) stWorst = dt;
                if (Time.unscaledTime >= stNext)
                {
                    stNext = Time.unscaledTime + 1f;
                    float avg = stFrames > 0 ? stAcc / stFrames : 0f;
                    int total = 0, vis = 0;
                    foreach (var m in World.I.monsters.Values)
                        if (m != null && !m.dead) { total++; if (m.rig != null && m.rig.lodLevel < 2) vis++; }
                    string ping = Net.I != null && Net.I.role != NetRole.None
                        ? "\n" + Loc.T("Ping: ") + (Net.I.PingMs >= 0 ? Mathf.RoundToInt(Net.I.PingMs) + " ms" : "…")
                          + "\n" + Loc.T("Síť: ") + "↑" + Net.I.NetOutKBs.ToString("0.0") + " ↓" + Net.I.NetInKBs.ToString("0.0") + " kB/s" + (Net.I.NetSaving > 0.5f ? Loc.T(" (komprese −") + Mathf.RoundToInt(Net.I.NetSaving) + " %)" : "") : "";
                    stText = (avg > 0 ? Mathf.RoundToInt(1000f / avg) : 0) + " FPS   " + avg.ToString("0.0") + " ms (max " + stWorst.ToString("0.0") + ")"
                        + "\n" + Loc.T("Monstra: ") + vis + " / " + total
                        + "\n" + Loc.T("Kreslení: ") + recDraws.LastValue
                        + "\n" + Loc.T("Kvalita: ") + GfxQuality.Name(GfxQuality.Level) + ping;
                    stAcc = 0; stFrames = 0; stWorst = 0;
                }
            }
            int lines = 1; foreach (char ch in stText) if (ch == '\n') lines++;
            var r = new Rect(W - 150 - 12 - 4 - 8 - 158, 8, 158, 14 + lines * 15);   // vlevo od minimapy, ať ho nepřekrývají okna
            UIStyle.DropShadow(r);
            GUI.Box(r, GUIContent.none, UIStyle.panel);
            UIStyle.Shadow(new Rect(r.x + 7, r.y + 5, r.width - 10, r.height - 8), stText, UIStyle.labelSmall, new Color(0.75f, 1f, 0.75f));
        }
    }
}
