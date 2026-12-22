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
        struct Item { public Vector2 pos; public string text; public Color c; public int size; public Font font; public FontStyle fs; public Layout lay; }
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
            // 1) rozložení písmen každého textu – z paměti; nové si vyžádají znaky, a když se přitom textura písma přestaví, začne se znovu
            for (int round = 0; round < 3; round++)
            {
                int v = version;
                for (int i = 0; i < items.Count; i++) { var it = items[i]; it.lay = LayoutOf(it); items[i] = it; }
                if (v == version) break;
            }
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
                        float x = Mathf.Round(it.pos.x - it.lay.width * 0.5f) + (pass == 0 ? 1f : 0f);
                        float y = Mathf.Round(it.pos.y + it.size * 0.36f) + (pass == 0 ? 1f : 0f);
                        GL.Color(pass == 0 ? new Color(0, 0, 0, it.c.a * 0.85f) : it.c);
                        foreach (var g in it.lay.glyphs)
                        {
                            float x0 = x + g.x0, x1 = x + g.x1, y0 = y + g.y0, y1 = y + g.y1;
                            GL.TexCoord(g.tl); GL.Vertex3(x0, y0, 0);
                            GL.TexCoord(g.tr); GL.Vertex3(x1, y0, 0);
                            GL.TexCoord(g.br); GL.Vertex3(x1, y1, 0);
                            GL.TexCoord(g.bl); GL.Vertex3(x0, y1, 0);
                        }
                    }
                GL.End();
            }
            GL.PopMatrix();
            items.Clear();
        }

        // v0.29.1: rozložení textu (písmena a místo v textuře písma) se pamatuje – jmenovky se mezi snímky nemění
        struct Glyph { public float x0, x1, y0, y1; public Vector3 tl, tr, br, bl; }
        class Layout { public Glyph[] glyphs; public float width; }
        static readonly Dictionary<(string, int, Font, FontStyle), Layout> layouts = new Dictionary<(string, int, Font, FontStyle), Layout>();
        static int version;
        static bool hooked;
        const int MaxLayouts = 512;

        static Layout LayoutOf(Item it)
        {
            if (!hooked) { hooked = true; Font.textureRebuilt += _ => { layouts.Clear(); version++; }; }
            var key = (it.text, it.size, it.font, it.fs);
            if (layouts.TryGetValue(key, out var l)) return l;
            if (layouts.Count >= MaxLayouts) layouts.Clear();
            it.font.RequestCharactersInTexture(it.text, it.size, it.fs);
            var gs = new List<Glyph>(it.text.Length);
            float x = 0f;
            foreach (char ch in it.text)
            {
                if (!it.font.GetCharacterInfo(ch, out var ci, it.size, it.fs)) continue;
                gs.Add(new Glyph { x0 = x + ci.minX, x1 = x + ci.maxX, y0 = -ci.maxY, y1 = -ci.minY, tl = ci.uvTopLeft, tr = ci.uvTopRight, br = ci.uvBottomRight, bl = ci.uvBottomLeft });
                x += ci.advance;
            }
            return layouts[key] = new Layout { glyphs = gs.ToArray(), width = x };
        }
    }
}
