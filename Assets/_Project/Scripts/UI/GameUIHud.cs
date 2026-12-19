using UnityEngine;

namespace M2
{
    /// <summary>
    /// v0.27.0 (K9): vlastní rozložení HUD. Minimapa, přehled úkolů, chat a spodní lišta mají posun (PlayerPrefs "hud_*"),
    /// který se při kreslení přičte do GUI.matrix. Režim úprav (z Nastavení) ukáže rámečky, které jdou táhnout myší.
    /// Prvek se nikdy nedostane mimo obrazovku (posun se ořízne podle velikosti okna).
    /// </summary>
    public partial class GameUI
    {
        public const int HudMinimap = 0, HudQuests = 1, HudChat = 2, HudBar = 3;
        static readonly string[] HudIds = { "minimap", "quests", "chat", "bar" };
        static readonly string[] HudNames = { "Minimapa", "Úkoly", "Chat", "Lišta dovedností" };
        static Vector2[] hudOff;
        /// <summary>Režim úprav rozložení HUD (zapíná ho tlačítko v Nastavení).</summary>
        public static bool HudEdit;
        int hudDrag = -1; Vector2 hudGrab;
        Matrix4x4 hudSaved;

        static void HudLoad()
        {
            if (hudOff != null) return;
            hudOff = new Vector2[HudIds.Length];
            for (int i = 0; i < HudIds.Length; i++)
                hudOff[i] = new Vector2(PlayerPrefs.GetFloat("hud_" + HudIds[i] + "_x", 0f), PlayerPrefs.GetFloat("hud_" + HudIds[i] + "_y", 0f));
        }

        /// <summary>Výchozí rozložení: všechny posuny na nulu.</summary>
        public static void HudReset()
        {
            HudLoad();
            for (int i = 0; i < HudIds.Length; i++)
            {
                hudOff[i] = Vector2.zero;
                PlayerPrefs.DeleteKey("hud_" + HudIds[i] + "_x"); PlayerPrefs.DeleteKey("hud_" + HudIds[i] + "_y");
            }
        }

        public static bool HudIsDefault { get { HudLoad(); foreach (var o in hudOff) if (o != Vector2.zero) return false; return true; } }

        static void HudSave(int i)
        {
            PlayerPrefs.SetFloat("hud_" + HudIds[i] + "_x", hudOff[i].x);
            PlayerPrefs.SetFloat("hud_" + HudIds[i] + "_y", hudOff[i].y);
        }

        /// <summary>Obdélník prvku ve výchozí poloze (bez posunu).</summary>
        Rect HudRect(int i)
        {
            switch (i)
            {
                case HudMinimap: return new Rect(W - 188, 8, 180, 208);
                case HudQuests: return new Rect(6, 62, 340, 210);
                case HudChat: return new Rect(6, H - 92 - 150, 430, 176);
                default: return new Rect(0, H - 62, W, 62);
            }
        }

        /// <summary>Posun oříznutý tak, aby prvek zůstal celý na obrazovce.</summary>
        public Vector2 HudOffset(int i)
        {
            HudLoad();
            var r = HudRect(i);
            var o = hudOff[i];
            o.x = Mathf.Clamp(o.x, -r.x, Mathf.Max(-r.x, W - r.xMax));
            o.y = Mathf.Clamp(o.y, -r.y, Mathf.Max(-r.y, H - r.yMax));
            return o;
        }

        void HudBegin(int i)
        {
            hudSaved = GUI.matrix;
            var o = HudOffset(i);
            if (o != Vector2.zero) GUI.matrix = hudSaved * Matrix4x4.Translate(new Vector3(o.x, o.y, 0f));
        }

        void HudEnd() { GUI.matrix = hudSaved; }

        /// <summary>Režim úprav: ztmavení, rámečky prvků (táhnout myší), dole tlačítka Výchozí a Hotovo. Esc ho ukončí.</summary>
        void DrawHudEditor()
        {
            if (!HudEdit) return;
            HudLoad();
            var e = Event.current;
            var full = new Rect(0, 0, W, H);
            Mark(full);
            if (e.type == EventType.KeyDown && e.keyCode == KeyCode.Escape) { HudEdit = false; hudDrag = -1; e.Use(); return; }
            UIStyle.Fill(full, new Color(0f, 0f, 0f, 0.25f));
            for (int i = HudIds.Length - 1; i >= 0; i--)
            {
                var r = HudRect(i); var o = HudOffset(i);
                r.position += o;
                bool hot = hudDrag == i || (hudDrag < 0 && r.Contains(e.mousePosition));
                var c = hot ? new Color(1f, 0.82f, 0.35f, 1f) : new Color(0.85f, 0.75f, 0.55f, 0.8f);
                UIStyle.Fill(r, new Color(c.r, c.g, c.b, hot ? 0.18f : 0.08f));
                UIStyle.Fill(new Rect(r.x, r.y, r.width, 2), c); UIStyle.Fill(new Rect(r.x, r.yMax - 2, r.width, 2), c);
                UIStyle.Fill(new Rect(r.x, r.y, 2, r.height), c); UIStyle.Fill(new Rect(r.xMax - 2, r.y, 2, r.height), c);
                UIStyle.Shadow(new Rect(r.x, r.y + r.height / 2 - 10, r.width, 20), "<b>" + Loc.T(HudNames[i]) + "</b>", UIStyle.labelCenter, c);
            }
            // tlačítka uprostřed obrazovky
            var bar = new Rect(W / 2 - 170, H / 2 - 50, 340, 100);
            UIStyle.DropShadow(bar);
            GUI.Box(bar, GUIContent.none, UIStyle.panel);
            GUI.Label(new Rect(bar.x, bar.y + 10, bar.width, 20), Loc.T("Přetáhni prvky myší na nové místo."), UIStyle.labelCenter);
            if (GUI.Button(new Rect(bar.x + 20, bar.y + 50, 140, 30), Loc.T("Výchozí"), UIStyle.button)) HudReset();
            if (GUI.Button(new Rect(bar.xMax - 160, bar.y + 50, 140, 30), Loc.T("Hotovo"), UIStyle.button)) { HudEdit = false; hudDrag = -1; return; }
            if (bar.Contains(e.mousePosition) && hudDrag < 0) return;
            // tahání
            if (e.type == EventType.MouseDown && e.button == 0)
            {
                for (int i = 0; i < HudIds.Length; i++)
                {
                    var r = HudRect(i); var o = HudOffset(i); r.position += o;
                    if (r.Contains(e.mousePosition)) { hudDrag = i; hudGrab = e.mousePosition - o; e.Use(); break; }
                }
                if (hudDrag < 0) e.Use();
            }
            else if (e.type == EventType.MouseDrag && hudDrag >= 0)
            {
                hudOff[hudDrag] = e.mousePosition - hudGrab;
                hudOff[hudDrag] = HudOffset(hudDrag);
                e.Use();
            }
            else if (e.type == EventType.MouseUp && hudDrag >= 0)
            {
                HudSave(hudDrag);
                hudDrag = -1;
                e.Use();
            }
        }

        /// <summary>Pro test: nastaví posun prvku bez myši.</summary>
        public void TestHudMove(int i, Vector2 off) { HudLoad(); hudOff[i] = off; hudOff[i] = HudOffset(i); HudSave(i); }
    }
}
