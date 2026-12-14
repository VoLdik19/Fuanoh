using System.Collections.Generic;
using UnityEngine;

namespace M2
{
    /// <summary>
    /// v0.15.0 (O3): krátké texty nad hlavami (čísla zranění) jedním vykreslením přes GL místo dvou GUI.Label na každý text.
    /// Písmena bere z dynamické textury písma (stejné písmo jako UIStyle.number), stín i barvu v jednom průchodu.
    /// Volá se jen v Repaint, v GUI souřadnicích (přepočet přes GUI.matrix → funguje i se zvětšením UI).
    /// </summary>
    public static class TextBatch
    {
        struct Item { public Vector2 pos; public string text; public Color c; public int size; }
        static readonly List<Item> items = new List<Item>();
        static readonly HashSet<int> sizes = new HashSet<int>();
        const string Chars = "0123456789+-";

        public static void Add(Vector2 guiPos, string text, Color c, int size)
        {
            items.Add(new Item { pos = guiPos, text = text, c = c, size = size });
            sizes.Add(size);
        }

        public static int LastCount { get; private set; }

        /// <summary>Vykreslí a vyprázdní frontu. style = GUIStyle, jehož písmo a řez se použije.</summary>
        public static void Flush(GUIStyle style)
        {
            LastCount = items.Count;
            if (items.Count == 0) { sizes.Clear(); return; }
            var font = style.font != null ? style.font : GUI.skin.font;
            var fs = style.fontStyle;
            foreach (var s in sizes) font.RequestCharactersInTexture(Chars, s, fs);
            var mat = font.material;
            mat.SetPass(0);
            GL.PushMatrix();
            GL.LoadPixelMatrix(0, Screen.width, Screen.height, 0);
            GL.MultMatrix(GUI.matrix);
            GL.Begin(GL.QUADS);
            for (int pass = 0; pass < 2; pass++)
                foreach (var it in items)
                {
                    float w = 0;
                    foreach (char ch in it.text) if (font.GetCharacterInfo(ch, out var ci, it.size, fs)) w += ci.advance;
                    float x = it.pos.x - w * 0.5f + (pass == 0 ? 1f : 0f);
                    float baseY = it.pos.y + it.size * 0.36f + (pass == 0 ? 1f : 0f);
                    GL.Color(pass == 0 ? new Color(0, 0, 0, it.c.a * 0.85f) : it.c);
                    foreach (char ch in it.text)
                    {
                        if (!font.GetCharacterInfo(ch, out var ci, it.size, fs)) continue;
                        float x0 = x + ci.minX, x1 = x + ci.maxX, y0 = baseY - ci.maxY, y1 = baseY - ci.minY;
                        GL.TexCoord(ci.uvTopLeft); GL.Vertex3(x0, y0, 0);
                        GL.TexCoord(ci.uvTopRight); GL.Vertex3(x1, y0, 0);
                        GL.TexCoord(ci.uvBottomRight); GL.Vertex3(x1, y1, 0);
                        GL.TexCoord(ci.uvBottomLeft); GL.Vertex3(x0, y1, 0);
                        x += ci.advance;
                    }
                }
            GL.End();
            GL.PopMatrix();
            items.Clear();
            sizes.Clear();
        }
    }
}
