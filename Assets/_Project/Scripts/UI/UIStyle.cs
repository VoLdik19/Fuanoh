using UnityEngine;

namespace M2
{
    /// <summary>
    /// Vzhled IMGUI (v0.12 – nový design): tmavý lakovaný kov a dřevo, zaoblené rohy, dvojitý zlatý lem,
    /// jemný šum a vnitřní stín. Všechny textury se kreslí procedurálně (9-slice), takže drží ostrost v každém měřítku.
    /// </summary>
    public static class UIStyle
    {
        public static GUIStyle labelSmallCenter;
        public static GUIStyle barStyle, panel, panelFlat, title, label, labelSmall, labelCenter, labelRight, button, buttonSmall, buttonClose, tab, tabOn, slot, tooltip, textField, chatLabel, bigTitle, nameTag, number, shadow, titleBar, header;
        public static Texture2D white, slotTex, slotHover, hpTex, spTex, expTex, barBg, barGloss, ballEmpty, ballFull, circleMask, gold, divider, diamond;
        public static Color goldC = new Color(0.96f, 0.8f, 0.46f);
        public static Color goldDim = new Color(0.62f, 0.48f, 0.26f);
        public static Color textC = new Color(0.93f, 0.89f, 0.81f);
        static bool init;
        public static float Scale = 1f;

        public static void Init()
        {
            if (init && panel != null && panel.normal.background != null) return;
            init = true;
            white = Res.Solid(Color.white);

            // --- rámy (9-slice): okno, plochý panel, tlačítka, sloty, tooltip, pole, záložky
            var panelTex = Frame(48, 7, new Color(0.15f, 0.12f, 0.1f, 0.96f), new Color(0.07f, 0.055f, 0.05f, 0.97f), goldDim, 2, true);
            var flatTex = Frame(32, 5, new Color(0.1f, 0.085f, 0.07f, 0.9f), new Color(0.06f, 0.05f, 0.045f, 0.92f), new Color(0.42f, 0.33f, 0.2f), 1, false);
            var btnTex = Frame(32, 5, new Color(0.38f, 0.27f, 0.15f), new Color(0.2f, 0.13f, 0.07f), new Color(0.72f, 0.56f, 0.3f), 1, false, 0.18f);
            var btnHover = Frame(32, 5, new Color(0.52f, 0.38f, 0.2f), new Color(0.28f, 0.19f, 0.1f), goldC, 1, false, 0.25f);
            var btnActive = Frame(32, 5, new Color(0.16f, 0.11f, 0.06f), new Color(0.26f, 0.18f, 0.1f), goldC, 1, false);
            var btnOff = Frame(32, 5, new Color(0.2f, 0.18f, 0.16f), new Color(0.12f, 0.11f, 0.1f), new Color(0.35f, 0.32f, 0.28f), 1, false);
            var closeTex = Frame(24, 5, new Color(0.5f, 0.16f, 0.12f), new Color(0.28f, 0.07f, 0.05f), new Color(0.8f, 0.5f, 0.32f), 1, false, 0.2f);
            var closeHover = Frame(24, 5, new Color(0.72f, 0.22f, 0.16f), new Color(0.42f, 0.1f, 0.07f), goldC, 1, false, 0.25f);
            slotTex = Frame(24, 4, new Color(0.035f, 0.03f, 0.028f, 0.96f), new Color(0.075f, 0.065f, 0.055f, 0.96f), new Color(0.3f, 0.25f, 0.18f), 1, false, 0f, true);
            slotHover = Frame(24, 4, new Color(0.12f, 0.1f, 0.06f, 0.96f), new Color(0.17f, 0.13f, 0.07f, 0.96f), goldC, 1, false, 0f, true);
            var tipTex = Frame(32, 6, new Color(0.06f, 0.055f, 0.07f, 0.97f), new Color(0.025f, 0.022f, 0.03f, 0.97f), new Color(0.66f, 0.54f, 0.32f), 1, false);
            var fieldTex = Frame(24, 4, new Color(0.02f, 0.02f, 0.02f, 0.9f), new Color(0.06f, 0.055f, 0.05f, 0.9f), new Color(0.48f, 0.38f, 0.22f), 1, false, 0f, true);
            var tabTex = Frame(32, 5, new Color(0.17f, 0.13f, 0.09f), new Color(0.1f, 0.075f, 0.05f), new Color(0.45f, 0.35f, 0.2f), 1, false);
            var tabOnTex = Frame(32, 5, new Color(0.46f, 0.33f, 0.17f), new Color(0.26f, 0.17f, 0.08f), goldC, 1, false, 0.22f);
            var titleTex = Frame(32, 5, new Color(0.24f, 0.17f, 0.1f, 0.95f), new Color(0.11f, 0.08f, 0.05f, 0.95f), new Color(0.5f, 0.39f, 0.22f), 1, false, 0.1f);
            var shadowTex = SoftShadow(48, 14);

            // --- lišty a doplňky
            hpTex = BarFill(new Color(1f, 0.34f, 0.26f), new Color(0.72f, 0.08f, 0.07f), new Color(0.35f, 0.02f, 0.03f));
            spTex = BarFill(new Color(0.42f, 0.62f, 1f), new Color(0.12f, 0.28f, 0.82f), new Color(0.04f, 0.08f, 0.35f));
            expTex = BarFill(new Color(1f, 0.92f, 0.5f), new Color(0.86f, 0.62f, 0.16f), new Color(0.45f, 0.28f, 0.05f));
            barBg = Frame(16, 3, new Color(0.03f, 0.025f, 0.025f, 0.95f), new Color(0.07f, 0.06f, 0.055f, 0.95f), new Color(0.38f, 0.3f, 0.18f), 1, false, 0f, true);
            barGloss = Gloss();
            ballEmpty = Orb(32, new Color(0.13f, 0.11f, 0.09f), new Color(0.05f, 0.04f, 0.035f), new Color(0.45f, 0.36f, 0.22f));
            ballFull = Orb(32, new Color(1f, 0.9f, 0.5f), new Color(0.85f, 0.55f, 0.12f), goldC);
            circleMask = Res.Circle(64, Color.white, 2f);
            gold = Res.Solid(goldC);
            divider = Divider();
            diamond = Diamond(12);

            // --- styly
            barStyle = new GUIStyle { normal = { background = barBg }, border = new RectOffset(4, 4, 4, 4) };
            panel = new GUIStyle { normal = { background = panelTex }, border = new RectOffset(12, 12, 12, 12), padding = new RectOffset(10, 10, 8, 10) };
            panelFlat = new GUIStyle { normal = { background = flatTex }, border = new RectOffset(8, 8, 8, 8), padding = new RectOffset(6, 6, 4, 6) };
            shadow = new GUIStyle { normal = { background = shadowTex }, border = new RectOffset(20, 20, 20, 20) };
            titleBar = new GUIStyle { normal = { background = titleTex }, border = new RectOffset(8, 8, 8, 8) };
            title = new GUIStyle { fontSize = 14, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, normal = { textColor = goldC } };
            header = new GUIStyle { fontSize = 12, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft, normal = { textColor = goldC }, richText = true };
            bigTitle = new GUIStyle(title) { fontSize = 40 };
            label = new GUIStyle { fontSize = 12, wordWrap = true, normal = { textColor = textC }, richText = true };
            labelSmall = new GUIStyle(label) { fontSize = 10 };
            labelCenter = new GUIStyle(label) { alignment = TextAnchor.MiddleCenter, wordWrap = false };
            labelSmallCenter = new GUIStyle(labelSmall) { alignment = TextAnchor.MiddleCenter, wordWrap = false };
            labelRight = new GUIStyle(label) { alignment = TextAnchor.MiddleRight, wordWrap = false };
            chatLabel = new GUIStyle(label) { fontSize = 12, wordWrap = false };
            nameTag = new GUIStyle(labelCenter) { fontSize = 12, fontStyle = FontStyle.Bold };
            number = new GUIStyle(labelCenter) { fontSize = 18, fontStyle = FontStyle.Bold };
            button = new GUIStyle
            {
                normal = { background = btnTex, textColor = new Color(0.97f, 0.9f, 0.74f) },
                hover = { background = btnHover, textColor = Color.white },
                active = { background = btnActive, textColor = goldC },
                focused = { background = btnTex, textColor = new Color(0.97f, 0.9f, 0.74f) },
                onNormal = { background = btnActive, textColor = goldC },
                border = new RectOffset(7, 7, 7, 7),
                alignment = TextAnchor.MiddleCenter, fontSize = 12, fontStyle = FontStyle.Bold,
                padding = new RectOffset(6, 6, 2, 3), richText = true
            };
            buttonSmall = new GUIStyle(button) { fontSize = 11, padding = new RectOffset(2, 2, 1, 2) };
            buttonClose = new GUIStyle(button) { normal = { background = closeTex, textColor = new Color(1f, 0.88f, 0.8f) }, hover = { background = closeHover, textColor = Color.white }, active = { background = closeTex, textColor = goldC }, fontSize = 12, padding = new RectOffset(0, 0, 0, 2) };
            tab = new GUIStyle(button) { normal = { background = tabTex, textColor = new Color(0.78f, 0.7f, 0.56f) }, hover = { background = btnHover, textColor = Color.white }, fontStyle = FontStyle.Normal };
            tabOn = new GUIStyle(button) { normal = { background = tabOnTex, textColor = goldC }, hover = { background = tabOnTex, textColor = Color.white } };
            slot = new GUIStyle { normal = { background = slotTex }, hover = { background = slotHover }, border = new RectOffset(5, 5, 5, 5) };
            tooltip = new GUIStyle { normal = { background = tipTex }, border = new RectOffset(8, 8, 8, 8), padding = new RectOffset(10, 10, 7, 8) };
            textField = new GUIStyle { normal = { background = fieldTex, textColor = Color.white }, focused = { background = fieldTex, textColor = Color.white }, border = new RectOffset(5, 5, 5, 5), padding = new RectOffset(6, 6, 4, 3), fontSize = 13, clipping = TextClipping.Clip };
            _ = btnOff;
        }

        // ================================================================= procedurální textury
        static Texture2D NewTex(int w, int h) => new Texture2D(w, h, TextureFormat.RGBA32, false) { hideFlags = HideFlags.DontSave, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };

        /// <summary>Vzdálenost od okraje zaobleného obdélníku (kladné = uvnitř).</summary>
        static float Inside(float x, float y, float w, float h, float r)
        {
            float qx = Mathf.Abs(x - w / 2f) - (w / 2f - r), qy = Mathf.Abs(y - h / 2f) - (h / 2f - r);
            float outside = new Vector2(Mathf.Max(qx, 0), Mathf.Max(qy, 0)).magnitude + Mathf.Min(Mathf.Max(qx, qy), 0f);
            return r - outside;
        }

        static float Hash(int x, int y) { unchecked { int h = x * 374761393 + y * 668265263; h = (h ^ (h >> 13)) * 1274126177; return ((h ^ (h >> 16)) & 0xffff) / 65535f; } }

        /// <summary>
        /// Rám: tmavý vnější okraj, zlatá linka (bw px, nahoře světlejší), tmavá vnitřní linka, výplň s gradientem shora dolů,
        /// jemný šum a vnitřní stín. inset = prohloubený slot (stín nahoře). gloss = lesk v horní polovině (tlačítka).
        /// </summary>
        static Texture2D Frame(int size, float radius, Color top, Color bottom, Color line, int bw, bool ornate, float gloss = 0f, bool inset = false)
        {
            var t = NewTex(size, size);
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float di = Inside(x + 0.5f, y + 0.5f, size, size, radius);
                    float v = y / (float)(size - 1);   // 0 dole, 1 nahoře
                    Color c;
                    if (di < 1f) c = new Color(0.015f, 0.012f, 0.01f, Mathf.Clamp01(di + 0.5f) * Mathf.Max(top.a, 0.85f));
                    else if (di < 1f + bw)
                    {
                        c = Color.Lerp(line * 0.7f, line * 1.15f, v); c.a = 1f;
                    }
                    else if (di < 2f + bw) c = new Color(0.02f, 0.015f, 0.012f, 1f);
                    else
                    {
                        c = Color.Lerp(bottom, top, v);
                        float n = (Hash(x, y) - 0.5f) * 0.035f;
                        c.r += n; c.g += n; c.b += n;
                        float e = di - (2f + bw);
                        float shade = inset ? (0.45f * Mathf.Exp(-e / 2.2f) * (0.4f + 0.6f * v)) : (0.25f * Mathf.Exp(-e / 3f));
                        c.r *= 1f - shade; c.g *= 1f - shade; c.b *= 1f - shade;
                        if (gloss > 0f && v > 0.5f) { float g = gloss * (v - 0.5f) * 2f; c.r += g * 0.6f; c.g += g * 0.5f; c.b += g * 0.35f; }
                        if (ornate && e < 1.2f) { var gl = line * 0.55f; c = Color.Lerp(c, new Color(gl.r, gl.g, gl.b, c.a), 0.35f); }
                    }
                    px[y * size + x] = c;
                }
            t.SetPixels(px);
            t.Apply();
            return t;
        }

        static Texture2D SoftShadow(int size, float blur)
        {
            var t = NewTex(size, size);
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float di = Inside(x + 0.5f, y + 0.5f, size, size, 10f);
                    float a = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(di / blur)) * 0.55f;
                    t.SetPixel(x, y, new Color(0, 0, 0, a));
                }
            t.Apply();
            return t;
        }

        /// <summary>Výplň lišty: světlý horní okraj, sytý střed, tmavý spodek.</summary>
        static Texture2D BarFill(Color hi, Color mid, Color lo)
        {
            var t = NewTex(1, 32);
            for (int y = 0; y < 32; y++)
            {
                float v = y / 31f;
                Color c = v > 0.72f ? Color.Lerp(mid, hi, (v - 0.72f) / 0.28f) : Color.Lerp(lo, mid, v / 0.72f);
                t.SetPixel(0, y, c);
            }
            t.Apply();
            return t;
        }

        static Texture2D Gloss()
        {
            var t = NewTex(1, 32);
            for (int y = 0; y < 32; y++)
            {
                float v = y / 31f;
                t.SetPixel(0, y, new Color(1, 1, 1, v > 0.55f ? (v - 0.55f) * 0.32f : 0f));
            }
            t.Apply();
            return t;
        }

        static Texture2D Orb(int size, Color hi, Color lo, Color rim)
        {
            var t = NewTex(size, size);
            float r = size / 2f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = x + 0.5f - r, dy = y + 0.5f - r, d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(r - d);
                    Color c;
                    if (d > r - 2f) c = rim * 0.9f;
                    else
                    {
                        float k = Mathf.Clamp01(0.5f + dy / (2f * r) * 0.9f - dx / (6f * r));
                        c = Color.Lerp(lo, hi, k);
                        float spec = Mathf.Clamp01(1f - new Vector2(dx + r * 0.28f, dy - r * 0.35f).magnitude / (r * 0.38f));
                        c += Color.white * spec * 0.45f;
                    }
                    c.a = a;
                    t.SetPixel(x, y, c);
                }
            t.Apply();
            return t;
        }

        static Texture2D Divider()
        {
            var t = NewTex(128, 3);
            for (int x = 0; x < 128; x++)
            {
                float k = 1f - Mathf.Abs(x - 63.5f) / 64f;
                k = Mathf.SmoothStep(0, 1, k);
                t.SetPixel(x, 0, new Color(0, 0, 0, 0.5f * k));
                t.SetPixel(x, 1, new Color(goldC.r, goldC.g, goldC.b, 0.85f * k));
                t.SetPixel(x, 2, new Color(0, 0, 0, 0.3f * k));
            }
            t.Apply();
            return t;
        }

        static Texture2D Diamond(int size)
        {
            var t = NewTex(size, size);
            float r = size / 2f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = Mathf.Abs(x + 0.5f - r) + Mathf.Abs(y + 0.5f - r);
                    float a = Mathf.Clamp01(r - d);
                    var c = d < r - 2f ? Color.Lerp(goldC, new Color(1f, 0.95f, 0.75f), (y / (float)size)) : new Color(0.1f, 0.07f, 0.04f);
                    c.a = a;
                    t.SetPixel(x, y, c);
                }
            t.Apply();
            return t;
        }

        // ================================================================= kreslení
        public static void Shadow(Rect r, string text, GUIStyle s, Color c)
        {
            var old = s.normal.textColor;
            s.normal.textColor = new Color(0, 0, 0, c.a * 0.85f);
            GUI.Label(new Rect(r.x + 1, r.y + 1, r.width, r.height), text, s);
            s.normal.textColor = c;
            GUI.Label(r, text, s);
            s.normal.textColor = old;
        }

        /// <summary>v0.18.0: text s jemným černým obrysem (8 posunů o w bodů) – velké nápisy bez podkladu.</summary>
        public static void Outline(Rect r, string text, GUIStyle s, Color c, float w = 1.2f)
        {
            var old = s.normal.textColor;
            s.normal.textColor = new Color(0, 0, 0, c.a * 0.75f);
            for (int i = 0; i < 8; i++)
            {
                float an = i * Mathf.PI / 4f;
                GUI.Label(new Rect(r.x + Mathf.Cos(an) * w, r.y + Mathf.Sin(an) * w, r.width, r.height), text, s);
            }
            s.normal.textColor = c;
            GUI.Label(r, text, s);
            s.normal.textColor = old;
        }

        /// <summary>Lišta (HP, SP, EXP…): zapuštěný podklad, výplň s gradientem a leskem, světlá hrana na konci výplně.</summary>
        public static void Bar(Rect r, float v, Texture2D fill, string text)
        {
            if (Event.current.type == EventType.Repaint)
            {
                GUI.Box(r, GUIContent.none, barStyle);
                var f = new Rect(r.x + 2, r.y + 2, (r.width - 4) * Mathf.Clamp01(v), r.height - 4);
                if (f.width > 0.5f)
                {
                    GUI.DrawTexture(f, fill);
                    GUI.DrawTexture(f, barGloss);
                    Fill(new Rect(f.xMax - 1, f.y, 1, f.height), new Color(1f, 1f, 1f, 0.35f));
                }
            }
            if (!string.IsNullOrEmpty(text)) Shadow(r, text, labelCenter, Color.white);
        }

        /// <summary>Stín pod oknem (kreslí se před panelem).</summary>
        public static void DropShadow(Rect r)
        {
            if (Event.current.type != EventType.Repaint) return;
            GUI.Box(new Rect(r.x - 8, r.y - 4, r.width + 16, r.height + 16), GUIContent.none, shadow);
        }

        /// <summary>Zlatá dělicí linka s kosočtvercem uprostřed.</summary>
        public static void Separator(Rect r, bool gem = true)
        {
            if (Event.current.type != EventType.Repaint) return;
            GUI.DrawTexture(new Rect(r.x, r.y, r.width, 3), divider);
            if (gem) GUI.DrawTexture(new Rect(r.center.x - 5, r.y - 4, 10, 10), diamond);
        }

        /// <summary>Nadpis sekce uvnitř okna: zlatý text a jemná linka pod ním.</summary>
        public static void SectionHeader(Rect r, string text)
        {
            GUI.Label(r, text, header);
            if (Event.current.type == EventType.Repaint) GUI.DrawTexture(new Rect(r.x, r.yMax - 2, r.width, 3), divider);
        }

        public static void DrawBorder(Rect r, Color c)
        {
            var old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(new Rect(r.x, r.y, r.width, 1), white);
            GUI.DrawTexture(new Rect(r.x, r.yMax - 1, r.width, 1), white);
            GUI.DrawTexture(new Rect(r.x, r.y, 1, r.height), white);
            GUI.DrawTexture(new Rect(r.xMax - 1, r.y, 1, r.height), white);
            GUI.color = old;
        }

        /// <summary>v0.27.1: textové pole s vlastním blikajícím kurzorem (vestavěný kurzor IMGUI ve vlastním stylu nebylo vidět).</summary>
        public static string TextField(Rect r, string s, int max, GUIStyle st = null)
        {
            st = st ?? textField;
            string res = GUI.TextField(r, s ?? "", max, st);
            if (Event.current.type != EventType.Repaint) return res;
            int id = GUIUtility.keyboardControl;
            if (id == 0) return res;
            var te = GUIUtility.GetStateObject(typeof(TextEditor), id) as TextEditor;
            if (te == null || te.controlID != id || te.position != r) return res;
            if (te.hasSelection && te.cursorIndex != te.selectIndex) return res;
            if (te.cursorIndex != caretIdx || id != caretId) { caretIdx = te.cursorIndex; caretId = id; lastCaretMove = Time.unscaledTime; }
            if (Mathf.Repeat(Time.unscaledTime - lastCaretMove, 1.06f) > 0.53f) return res;   // blikání, po pohybu hned viditelný
            Vector2 p = st.GetCursorPixelPosition(r, new GUIContent(res), Mathf.Clamp(te.cursorIndex, 0, res.Length)) - te.scrollOffset;
            float h = st.lineHeight > 0 ? st.lineHeight : st.fontSize + 3;
            float x = Mathf.Clamp(p.x, r.x + 2, r.xMax - 3);
            Fill(new Rect(x, p.y, 1.5f, h), goldC);
            return res;
        }
        static int caretIdx = -1, caretId; static float lastCaretMove;

        /// <summary>v0.27.1: tlačítko, které reaguje už na stisk myši. Klasické GUI.Button potřebuje stisk i puštění na stejném
        /// ovládacím prvku – když mezitím zmizí jiné tlačítko (zavřené menu, okno z cache), klik se ztratí a musí se klikat dvakrát.</summary>
        public static bool PressButton(Rect r, string text, GUIStyle st = null)
        {
            var e = Event.current;
            bool hit = e.type == EventType.MouseDown && e.button == 0 && GUI.enabled && r.Contains(e.mousePosition);
            if (hit) { e.Use(); Sfx.Play(SfxId.UiClick, 0.45f); }
            GUI.Button(r, text, st ?? button);
            return hit;
        }

        public static void Fill(Rect r, Color c)
        {
            var old = GUI.color; GUI.color = c; GUI.DrawTexture(r, white); GUI.color = old;
        }

        /// <summary>Zaškrtávací políčko s viditelným rámečkem (výchozí GUI.Toggle bez skinu skoro není vidět).</summary>
        public static bool CheckBox(Rect r, bool v, string text)
        {
            var box = new Rect(r.x, r.y + (r.height - 16) / 2, 16, 16);
            bool hover = r.Contains(Event.current.mousePosition);
            UIStyle.Fill(box, hover ? new Color(0.95f, 0.8f, 0.45f) : new Color(0.75f, 0.6f, 0.32f));
            UIStyle.Fill(new Rect(box.x + 2, box.y + 2, 12, 12), new Color(0.08f, 0.06f, 0.04f));
            if (v) UIStyle.Fill(new Rect(box.x + 4, box.y + 4, 8, 8), new Color(0.45f, 0.95f, 0.45f));
            GUI.Label(new Rect(r.x + 22, r.y, r.width - 22, r.height), (v ? "<color=#99ff99>" : "<color=#dddddd>") + text + "</color>", UIStyle.label);
            if (Event.current.type == EventType.MouseDown && Event.current.button == 0 && r.Contains(Event.current.mousePosition)) { Event.current.Use(); Sfx.Play(SfxId.Click, 0.5f); return !v; }
            return v;
        }

    }
}
