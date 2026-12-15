using UnityEngine;

namespace M2
{
    /// <summary>v0.18.0 (U8, U9): ztmavení při přesunu, velké nápisy, animace otevření oken, zvuk kliknutí.</summary>
    public partial class GameUI
    {
        // ---- ztmavení: obraz zčerná a plynule se rozjasní (portál, teleport, oživení)
        float fadeStart = -99f, fadeDur = 0.7f;
        public static int TestFades;
        public void FadeIn(float dur = 0.7f) { fadeStart = Time.unscaledTime; fadeDur = dur; TestFades++; }

        void DrawFade()
        {
            float t = Time.unscaledTime - fadeStart;
            if (t < 0f || t > fadeDur) return;
            float a = 1f - Mathf.SmoothStep(0f, 1f, t / fadeDur);
            if (Event.current.type == EventType.Repaint) UIStyle.Fill(new Rect(0, 0, W, H), new Color(0f, 0f, 0f, a));
        }

        // ---- velký nápis uprostřed obrazovky (nový level, nová dovednost, konec kapitoly)
        string bigTitle, bigSub; Color bigColor; float bigStart = -99f;
        const float BigLife = 3.2f;
        public static int TestBanners;
        public void BigBanner(string title, string sub, Color c)
        {
            bigTitle = title; bigSub = sub; bigColor = c; bigStart = Time.unscaledTime; TestBanners++;
            Sfx.Play(SfxId.Banner, 0.7f);
        }

        static GUIStyle bigStyle, bigSubStyle;
        void DrawBigBanner()
        {
            float t = Time.unscaledTime - bigStart;
            if (t < 0f || t > BigLife || string.IsNullOrEmpty(bigTitle) || Event.current.type != EventType.Repaint) return;
            if (bigStyle == null)
            {
                bigStyle = new GUIStyle(UIStyle.title) { fontSize = 40, alignment = TextAnchor.MiddleCenter, richText = true };
                bigSubStyle = new GUIStyle(UIStyle.labelCenter) { fontSize = 18, alignment = TextAnchor.MiddleCenter, richText = true };
            }
            float a = Mathf.Clamp01(t / 0.2f) * Mathf.Clamp01((BigLife - t) / 0.7f);
            float s = Mathf.Lerp(1.35f, 1f, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 0.3f)));
            float cy = H * 0.27f;
            // ozdobná linka pod nadpisem (bez podkladu – text má obrys)
            float lw = Mathf.Lerp(0f, 320f, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 0.1f) / 0.4f)));
            UIStyle.Fill(new Rect(W / 2 - lw, cy + 27, lw * 2, 3), new Color(0f, 0f, 0f, 0.45f * a));
            UIStyle.Fill(new Rect(W / 2 - lw, cy + 27, lw * 2, 2), new Color(bigColor.r, bigColor.g, bigColor.b, 0.85f * a));
            var old = GUI.matrix;
            GUIUtility.ScaleAroundPivot(new Vector2(s, s), new Vector2(W / 2, cy) * UIStyle.Scale);
            UIStyle.Outline(new Rect(W / 2 - 400, cy - 30, 800, 52), "<b>" + bigTitle + "</b>", bigStyle, new Color(bigColor.r, bigColor.g, bigColor.b, a), 1.5f);
            GUI.matrix = old;
            if (!string.IsNullOrEmpty(bigSub)) UIStyle.Outline(new Rect(W / 2 - 400, cy + 30, 800, 26), bigSub, bigSubStyle, new Color(1f, 1f, 1f, a), 1f);
        }

        // ---- otevírání oken: krátké zesílení z průhlednosti a zlatý záblesk rámu
        readonly System.Collections.Generic.Dictionary<int, float> winOpenAt = new System.Collections.Generic.Dictionary<int, float>();
        const float WinAnim = 0.16f;
        float WindowAlpha(int id, bool opened, Rect r)
        {
            if (opened) winOpenAt[id] = Time.unscaledTime;
            if (!winOpenAt.TryGetValue(id, out float t0)) return 1f;
            float k = Mathf.Clamp01((Time.unscaledTime - t0) / WinAnim);
            if (k < 1f && Event.current.type == EventType.Repaint)
            {
                float g = (1f - k) * 6f;
                UIStyle.DrawBorder(new Rect(r.x - g, r.y - g, r.width + 2 * g, r.height + 2 * g), new Color(1f, 0.82f, 0.4f, (1f - k) * 0.7f));
            }
            return Mathf.SmoothStep(0.25f, 1f, k);
        }

        // ---- kliknutí na jakékoli tlačítko UI = jeden sjednocený zvuk
        bool clickDown;
        void ClickSoundBegin() { clickDown = Event.current.type == EventType.MouseDown && GUIUtility.hotControl == 0; }
        void ClickSoundEnd() { if (clickDown && GUIUtility.hotControl != 0) Sfx.Play(SfxId.UiClick, 0.45f); clickDown = false; }
    }
}
