using System.Collections.Generic;
using UnityEngine;

namespace M2
{
    /// <summary>
    /// v0.15.0 (O3): krátké texty nad hlavami (čísla zranění) jedním vykreslením přes GL místo dvou GUI.Label na každý text.
    /// v0.17.0 (O5): i jmenovky monster, NPC, hráčů, portálů a předmětů – libovolné znaky (diakritika), víc stylů (písmo, řez, velikost).
    /// Písmena bere z dynamické textury písma, stín i barvu v jednom průchodu. Nejdřív se vyžádají všechny znaky
    /// (vyžádání může texturu písma přestavět), teprve pak se kreslí. Volá se jen v Repaint, v GUI souřadnicích (přes GUI.matrix).
    /// </summary>
    public static class TextBatch
    {
        struct Item { public Vector2 pos; public string text; public Color c; public int size; public Font font; public FontStyle fs; }
        static readonly List<Item> items = new List<Item>();
        static readonly List<Font> fonts = new List<Font>();

        /// <summary>Text se středem v guiPos; písmo a řez z UIStyle.number (čísla zranění).</summary>
        public static void Add(Vector2 guiPos, string text, Color c, int size)
        {
            items.Add(new Item { pos = guiPos, text = text, c = c, size = size, font = null, fs = FontStyle.Bold });
        }

        /// <summary>Text se středem v guiPos ve stylu style (písmo, řez, velikost).</summary>
        public static void Add(Vector2 guiPos, string text, Color c, GUIStyle style, float scale = 1f)
        {
            if (string.IsNullOrEmpty(text)) return;
            var f = style.font != null ? style.font : GUI.skin.font;
            int sz = style.fontSize > 0 ? style.fontSize : f.fontSize;
            if (scale != 1f) sz = Mathf.Max(6, Mathf.RoundToInt(sz * scale));   // v0.25.1 (D3): velikost jmenovek
            items.Add(new Item { pos = guiPos, text = text, c = c, size = sz, font = f, fs = style.fontStyle });
        }

        public static int LastCount { get; private set; }

        /// <summary>Vykreslí a vyprázdní frontu. defaultStyle = styl pro texty přidané bez stylu (čísla).</summary>
        public static void Flush(GUIStyle defaultStyle)
        {
            LastCount = items.Count;
            if (items.Count == 0) return;
            var defFont = defaultStyle.font != null ? defaultStyle.font : GUI.skin.font;
            var defFs = defaultStyle.fontStyle;
            fonts.Clear();
            for (int i = 0; i < items.Count; i++)
            {
                var it = items[i];
                if (it.font == null) { it.font = defFont; it.fs = defFs; items[i] = it; }
                if (!fonts.Contains(it.font)) fonts.Add(it.font);
            }
            // 1) všechny znaky do textur písem (může je přestavět – proto zvlášť před kreslením)
            foreach (var it in items) it.font.RequestCharactersInTexture(it.text, it.size, it.fs);
            // 2) kreslení po písmech: stín (o 1 px), pak barva
            GL.PushMatrix();
            GL.LoadPixelMatrix(0, Screen.width, Screen.height, 0);
            GL.MultMatrix(GUI.matrix);
            foreach (var font in fonts)
            {
                font.material.SetPass(0);
                GL.Begin(GL.QUADS);
                for (int pass = 0; pass < 2; pass++)
                    foreach (var it in items)
                    {
                        if (it.font != font) continue;
                        float w = 0;
                        foreach (char ch in it.text) if (font.GetCharacterInfo(ch, out var ci, it.size, it.fs)) w += ci.advance;
                        float x = Mathf.Round(it.pos.x - w * 0.5f) + (pass == 0 ? 1f : 0f);
                        float baseY = Mathf.Round(it.pos.y + it.size * 0.36f) + (pass == 0 ? 1f : 0f);
                        GL.Color(pass == 0 ? new Color(0, 0, 0, it.c.a * 0.85f) : it.c);
                        foreach (char ch in it.text)
                        {
                            if (!font.GetCharacterInfo(ch, out var ci, it.size, it.fs)) continue;
                            float x0 = x + ci.minX, x1 = x + ci.maxX, y0 = baseY - ci.maxY, y1 = baseY - ci.minY;
                            GL.TexCoord(ci.uvTopLeft); GL.Vertex3(x0, y0, 0);
                            GL.TexCoord(ci.uvTopRight); GL.Vertex3(x1, y0, 0);
                            GL.TexCoord(ci.uvBottomRight); GL.Vertex3(x1, y1, 0);
                            GL.TexCoord(ci.uvBottomLeft); GL.Vertex3(x0, y1, 0);
                            x += ci.advance;
                        }
                    }
                GL.End();
            }
            GL.PopMatrix();
            items.Clear();
        }
    }
}
