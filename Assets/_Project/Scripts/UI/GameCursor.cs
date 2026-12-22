using UnityEngine;

namespace M2
{
    /// <summary>
    /// Vlastní kurzor myši (zlatá šipka ve stylu asijských MMORPG). Podle toho, na co ukazuje, se mění:
    /// meč nad nepřítelem / kamenem Fuanoh, bublina nad NPC, mince nad předmětem na zemi.
    /// Při otáčení kamerou pravým tlačítkem je kurzor zamčený a místo něj se kreslí ikona otáčení.
    /// Textury se generují kódem (žádné cizí obrázky).
    /// </summary>
    public static class GameCursor
    {
        public enum Kind { Normal, Attack, Talk, Pick, Rotate }
        static Texture2D[] tex;
        static Kind current = (Kind)(-1);
        const int S = 32;

        static readonly Vector2[] hot = { new Vector2(1, 1), new Vector2(1, 1), new Vector2(2, 2), new Vector2(1, 1), new Vector2(16, 16) };

        public static Texture2D Tex(Kind k) { Build(); return tex[(int)k]; }

        public static void Set(Kind k)
        {
            if (k == current) return;
            Build();
            current = k;
            if (k == Kind.Rotate) return;   // při otáčení je kurzor skrytý a ikonu kreslí GameUI
            Cursor.SetCursor(tex[(int)k], hot[(int)k], CursorMode.Auto);
        }

        /// <summary>Kurzor pro hru: podle toho, na co hráč míří.</summary>
        public static void Tick(LocalPlayer p)
        {
            if (CameraRig.Rotating) { Set(Kind.Rotate); return; }
            if (p == null || (GameUI.I != null && GameUI.I.MouseOverUI)) { Set(Kind.Normal); return; }
            if (p.hovered != null) Set(Kind.Attack);
            else if (p.hoveredNpc != null) Set(Kind.Talk);
            else if (p.hoveredItem != null) Set(Kind.Pick);
            else if (p.hoveredPlayer != null) Set(Kind.Talk);
            else Set(Kind.Normal);
        }

        // ---------- kreslení textur ----------
        static void Build()
        {
            if (tex != null) return;
            tex = new Texture2D[5];
            tex[0] = Make(Arrow);
            tex[1] = Make(Sword);
            tex[2] = Make(Bubble);
            tex[3] = Make(ArrowCoin);
            tex[4] = Make(RotateIcon);
        }

        delegate Color Shader(float x, float y);

        static Texture2D Make(Shader f)
        {
            var t = new Texture2D(S, S, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, name = "cursor" };
            var px = new Color[S * S];
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    // 4× supersampling kvůli hladkým okrajům
                    Color acc = Color.clear;
                    for (int sy = 0; sy < 2; sy++)
                        for (int sx = 0; sx < 2; sx++)
                        {
                            var c = f(x + 0.25f + sx * 0.5f, y + 0.25f + sy * 0.5f);
                            acc += new Color(c.r * c.a, c.g * c.a, c.b * c.a, c.a);
                        }
                    acc /= 4f;
                    if (acc.a > 0.001f) { acc.r /= acc.a; acc.g /= acc.a; acc.b /= acc.a; }
                    px[(S - 1 - y) * S + x] = acc;   // textura má y nahoru, kreslíme shora dolů
                }
            t.SetPixels(px); t.Apply(false, false);
            return t;
        }

        static readonly Color outline = new Color(0.16f, 0.08f, 0.03f, 1f);
        static Color Gold(float x, float y, float shade = 0f)
        {
            float g = Mathf.Clamp01((x + y) / 44f + shade);
            return Color.Lerp(new Color(1f, 0.93f, 0.6f), new Color(0.72f, 0.45f, 0.12f), g);
        }

        static float SegDist(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a; float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
            return (p - (a + ab * t)).magnitude;
        }

        static bool InPoly(Vector2 p, Vector2[] poly)
        {
            bool inside = false;
            for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
                if ((poly[i].y > p.y) != (poly[j].y > p.y) && p.x < (poly[j].x - poly[i].x) * (p.y - poly[i].y) / (poly[j].y - poly[i].y) + poly[i].x)
                    inside = !inside;
            return inside;
        }

        static float PolyEdge(Vector2 p, Vector2[] poly)
        {
            float d = 999f;
            for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++) d = Mathf.Min(d, SegDist(p, poly[j], poly[i]));
            return d;
        }

        static readonly Vector2[] arrowPoly =
        {
            new Vector2(1.5f, 1.5f), new Vector2(1.5f, 22f), new Vector2(6.8f, 17.4f), new Vector2(10.6f, 26f),
            new Vector2(14.4f, 24.2f), new Vector2(10.8f, 15.8f), new Vector2(17.8f, 15.6f),
        };

        static Color PolyShape(float x, float y, Vector2[] poly, float shade = 0f)
        {
            var p = new Vector2(x, y);
            bool inside = InPoly(p, poly);
            float e = PolyEdge(p, poly);
            if (inside)
            {
                if (e < 1.3f) return outline;
                var c = Gold(x, y, shade);
                if (e < 2.3f && x - y > -4f) c = Color.Lerp(c, Color.white, 0.35f);   // odlesk na horní hraně
                return c;
            }
            if (e < 1.1f) return new Color(outline.r, outline.g, outline.b, 1f - e / 1.1f * 0.4f);
            if (e < 2.4f) return new Color(0, 0, 0, 0.35f * (1f - (e - 1.1f) / 1.3f));   // jemný stín
            return Color.clear;
        }

        static Color Arrow(float x, float y) => PolyShape(x, y, arrowPoly);

        static Color ArrowCoin(float x, float y)
        {
            var c = PolyShape(x, y, arrowPoly);
            float d = (new Vector2(x, y) - new Vector2(23f, 24f)).magnitude;
            if (d < 7f)
            {
                if (d > 5.7f) return outline;
                var coin = Color.Lerp(new Color(1f, 0.9f, 0.45f), new Color(0.8f, 0.55f, 0.12f), (y - 18f) / 12f);
                if (d > 3.2f && d < 4f) coin *= 0.8f;
                coin.a = 1f;
                return coin;
            }
            return c;
        }

        static Color Sword(float x, float y)
        {
            var p = new Vector2(x, y);
            // čepel z hrotu vlevo nahoře, záštita, rukojeť a hlavice vpravo dole
            float blade = SegDist(p, new Vector2(2.5f, 2.5f), new Vector2(19f, 19f));
            float guard = SegDist(p, new Vector2(14.5f, 23f), new Vector2(23f, 14.5f));
            float grip = SegDist(p, new Vector2(20f, 20f), new Vector2(26f, 26f));
            float pommel = (p - new Vector2(27.5f, 27.5f)).magnitude;
            float bladeW = 2.3f - Mathf.Clamp01(1f - (x + y) / 10f) * 1.2f;   // zúžení ke hrotu
            if (pommel < 2.6f) return pommel > 1.6f ? outline : new Color(0.85f, 0.15f, 0.1f);
            if (grip < 2.3f) return grip > 1.3f ? outline : new Color(0.35f, 0.18f, 0.08f);
            if (guard < 2.5f) return guard > 1.4f ? outline : Gold(x, y, 0.15f);
            if (blade < bladeW + 1.1f)
            {
                if (blade > bladeW) return outline;
                float side = (x - y);   // jedna strana čepele světlejší
                return side > 0 ? new Color(0.97f, 0.97f, 1f) : new Color(0.7f, 0.74f, 0.82f);
            }
            float m = Mathf.Min(blade - bladeW - 1.1f, Mathf.Min(guard - 2.5f, grip - 2.3f));
            if (m < 1.2f) return new Color(0, 0, 0, 0.3f * (1f - m / 1.2f));
            return Color.clear;
        }

        static Color Bubble(float x, float y)
        {
            var p = new Vector2(x, y);
            Vector2 c = new Vector2(17f, 13f);
            float ex = (p.x - c.x) / 13.5f, ey = (p.y - c.y) / 10f;
            float r = Mathf.Sqrt(ex * ex + ey * ey);
            var tail = new[] { new Vector2(2f, 2f), new Vector2(12f, 8f), new Vector2(8f, 12f) };
            bool inT = InPoly(p, tail);
            float edgeE = Mathf.Abs(r - 1f) * 10f;
            if (r < 1f || inT)
            {
                if (r < 1f && edgeE < 1.3f && !InPoly(p, new[] { new Vector2(2f, 2f), new Vector2(14f, 6f), new Vector2(6f, 14f) })) return outline;
                if (inT && r >= 1f && PolyEdge(p, tail) < 1.2f) return outline;
                foreach (float dx in new[] { -6f, 0f, 6f })
                    if ((p - (c + new Vector2(dx, 0))).magnitude < 1.8f) return new Color(0.35f, 0.2f, 0.05f);
                return Color.Lerp(new Color(1f, 0.97f, 0.85f), new Color(0.9f, 0.78f, 0.5f), y / 24f);
            }
            if (r < 1.12f) return new Color(0, 0, 0, 0.3f);
            return Color.clear;
        }

        static Color RotateIcon(float x, float y)
        {
            var p = new Vector2(x - 16f, y - 16f);
            float r = p.magnitude;
            float ang = Mathf.Atan2(p.y, p.x) * Mathf.Rad2Deg;
            bool gap = Mathf.Abs(Mathf.DeltaAngle(ang, 90f)) < 28f || Mathf.Abs(Mathf.DeltaAngle(ang, -90f)) < 28f;
            float ring = Mathf.Abs(r - 10f);
            // šipky na koncích oblouku
            var a1 = new[] { new Vector2(16f + 1f, 16f + 5f), new Vector2(16f + 8f, 16f + 11f), new Vector2(16f + 1f, 16f + 14f) };
            var a2 = new[] { new Vector2(16f - 1f, 16f - 5f), new Vector2(16f - 8f, 16f - 11f), new Vector2(16f - 1f, 16f - 14f) };
            var q = new Vector2(x, y);
            if (InPoly(q, a1) || InPoly(q, a2)) return Gold(x, y);
            if (PolyEdge(q, a1) < 1.1f || PolyEdge(q, a2) < 1.1f) return outline;
            if (!gap && ring < 2f) return ring > 1f ? outline : Gold(x, y);
            if (r < 2.6f) return r > 1.6f ? outline : Gold(x, y);
            return Color.clear;
        }
    }
}
