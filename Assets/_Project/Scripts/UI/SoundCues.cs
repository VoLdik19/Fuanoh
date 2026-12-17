using System.Collections.Generic;
using UnityEngine;

namespace M2
{
    /// <summary>
    /// v0.25.1 (D4): zvuky viditelně – při důležitém zvuku se na okraji obrazovky na jeho straně na chvíli ukáže ikonka
    /// (boss se nadechuje k úderu, past, monstrum za zády). Zapíná se v Nastavení → Přístupnost. Směr se bere vodorovně od kamery:
    /// vpředu = nahoře, za zády = dole, vlevo a vpravo po stranách.
    /// </summary>
    public static class SoundCues
    {
        public enum Kind { Boss, Trap, Behind }
        struct Cue { public Kind kind; public Vector3 pos; public float t; public string key; }
        static readonly List<Cue> cues = new List<Cue>();
        const float Life = 1.8f, Range = 30f;
        static Texture2D arrowTex, ringTex;
        public static int TestAdded, TestShown;

        /// <summary>key = stejný zdroj se během života ikonky neopakuje (např. „rock3“).</summary>
        public static void Add(Kind kind, Vector3 pos, string key = null)
        {
            if (!SettingsUI.SoundCuesOn || !Application.isPlaying) return;
            var lp = World.I != null ? World.I.local : null;
            if (lp == null || lp.IsDead) return;
            if ((pos - lp.transform.position).sqrMagnitude > Range * Range) return;
            for (int i = 0; i < cues.Count; i++)
                if (cues[i].kind == kind && ((key != null && cues[i].key == key) || (key == null && (cues[i].pos - pos).sqrMagnitude < 9f)))
                { var c = cues[i]; c.pos = pos; if (key == null) c.t = Time.time; cues[i] = c; return; }
            cues.Add(new Cue { kind = kind, pos = pos, t = Time.time, key = key });
            TestAdded++;
        }

        public static void Clear() => cues.Clear();

        static Color KindColor(Kind k) => k == Kind.Boss ? new Color(1f, 0.32f, 0.22f) : k == Kind.Trap ? new Color(1f, 0.66f, 0.15f) : new Color(1f, 0.92f, 0.35f);
        static string KindLabel(Kind k) => k == Kind.Boss ? Loc.T("Úder bosse") : k == Kind.Trap ? Loc.T("Past") : Loc.T("Monstrum");
        static string KindGlyph(Kind k) => k == Kind.Boss ? "!" : k == Kind.Trap ? "" : "»";

        /// <summary>Kreslí GameUI v Repaint, v GUI souřadnicích (W × H).</summary>
        public static void Draw(Camera cam, float W, float H)
        {
            if (cues.Count == 0) { TestShown = 0; return; }
            if (!SettingsUI.SoundCuesOn || cam == null) { cues.Clear(); return; }
            if (arrowTex == null) BuildTex();
            // elipsa u okrajů: nahoře pod oznámeními, dole nad spodní lištou a tipy
            float top = 130f, bottom = H - 235f;
            float cx = W / 2f, cy = (top + bottom) / 2f, rx = W / 2f - 90f, ry = (bottom - top) / 2f;
            var ct = cam.transform;
            Vector3 fwd = ct.forward; fwd.y = 0; if (fwd.sqrMagnitude < 1e-4f) fwd = ct.up; fwd.Normalize();
            Vector3 right = new Vector3(fwd.z, 0, -fwd.x);
            var lp = World.I != null ? World.I.local : null;
            Vector3 from = lp != null ? lp.transform.position : ct.position;
            TestShown = 0;
            for (int i = cues.Count - 1; i >= 0; i--)
            {
                var c = cues[i];
                float age = Time.time - c.t;
                if (age > Life) { cues.RemoveAt(i); continue; }
                Vector3 d = c.pos - from; d.y = 0;
                float a = d.sqrMagnitude < 0.25f ? Mathf.PI : Mathf.Atan2(Vector3.Dot(d, right), Vector3.Dot(d, fwd));
                var p = new Vector2(cx + Mathf.Sin(a) * rx, cy - Mathf.Cos(a) * ry);
                float alpha = Mathf.Clamp01(age / 0.12f) * Mathf.Clamp01((Life - age) / 0.4f);
                float pulse = 1f + 0.12f * Mathf.Sin(age * 14f);
                var col = KindColor(c.kind);
                // šipka ven z obrazovky
                var m = GUI.matrix;
                float arrowR = 47f * pulse;
                var ap = p + new Vector2(Mathf.Sin(a), -Mathf.Cos(a)) * arrowR;
                // otočení kolem hrotu ručně – RotateAroundPivot se škálovanou GUI maticí (velikost UI) uhýbá mimo obrazovku
                GUI.matrix = m * Matrix4x4.Translate(new Vector3(ap.x, ap.y, 0)) * Matrix4x4.Rotate(Quaternion.Euler(0, 0, a * Mathf.Rad2Deg)) * Matrix4x4.Translate(new Vector3(-ap.x, -ap.y, 0));
                GUI.color = new Color(col.r, col.g, col.b, alpha);
                GUI.DrawTexture(new Rect(ap.x - 14, ap.y - 11, 28, 22), arrowTex);
                GUI.matrix = m;
                // kruh s ikonkou
                float s = 70f * pulse;
                var r = new Rect(p.x - s / 2, p.y - s / 2, s, s);
                GUI.color = new Color(0.08f, 0.06f, 0.05f, 0.85f * alpha);
                GUI.DrawTexture(r, UIStyle.circleMask);
                GUI.color = new Color(col.r, col.g, col.b, alpha);
                GUI.DrawTexture(r, ringTex);
                GUI.color = Color.white;
                if (c.kind == Kind.Trap)
                {
                    GUI.color = new Color(col.r, col.g, col.b, alpha);
                    GUI.DrawTexture(new Rect(p.x - 13, p.y - 20, 26, 22), arrowTex);
                    GUI.color = Color.white;
                }
                else UIStyle.Shadow(new Rect(r.x, r.y + 4, r.width, r.height - 26), "<size=22><b>" + KindGlyph(c.kind) + "</b></size>", UIStyle.labelCenter, new Color(col.r, col.g, col.b, alpha));
                UIStyle.Shadow(new Rect(p.x - 70, r.yMax - 30, 140, 20), "<b>" + KindLabel(c.kind) + "</b>", UIStyle.labelSmallCenter, new Color(1f, 1f, 1f, alpha));
                TestShown++;
            }
            GUI.color = Color.white;
        }

        static void BuildTex()
        {
            const int N = 64;
            arrowTex = new Texture2D(N, N, TextureFormat.RGBA32, false) { hideFlags = HideFlags.DontSave, wrapMode = TextureWrapMode.Clamp };
            ringTex = new Texture2D(N, N, TextureFormat.RGBA32, false) { hideFlags = HideFlags.DontSave, wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    // trojúhelník hrotem nahoru (GUI: horní řádek textury je y = N-1)
                    float u = (x + 0.5f) / N, v = (y + 0.5f) / N;   // v: 0 dole, 1 nahoře
                    float half = 0.5f * (1f - v);
                    float e = Mathf.Min(u - (0.5f - half), (0.5f + half) - u, v - 0.05f) * N;
                    arrowTex.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(e)));
                    float dr = Mathf.Sqrt((u - 0.5f) * (u - 0.5f) + (v - 0.5f) * (v - 0.5f)) * N;
                    float ring = Mathf.Clamp01(1f - (Mathf.Abs(dr - 29f) - 1.6f) / 1.2f);
                    ringTex.SetPixel(x, y, new Color(1, 1, 1, ring));
                }
            arrowTex.Apply(); ringTex.Apply();
        }
    }
}
