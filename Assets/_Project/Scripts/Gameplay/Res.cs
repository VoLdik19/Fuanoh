using System.Collections.Generic;
using UnityEngine;

namespace M2
{
    /// <summary>Materiály a procedurální textury. Základní materiály jsou v Resources/Materials (vytvoří je editor skript).</summary>
    public static class Res
    {
        static Material litBase, emissiveBase, transpBase, unlitBase;
        static readonly Dictionary<int, Material> litCache = new Dictionary<int, Material>();
        static readonly Dictionary<int, Material> emCache = new Dictionary<int, Material>();

        static Shader FindShader(params string[] names)
        {
            foreach (var n in names) { var s = Shader.Find(n); if (s != null) return s; }
            return Shader.Find("Standard");
        }

        static void Init()
        {
            if (litBase != null) return;
            litBase = Resources.Load<Material>("Materials/Lit");
            emissiveBase = Resources.Load<Material>("Materials/LitEmissive");
            transpBase = Resources.Load<Material>("Materials/Transparent");
            unlitBase = Resources.Load<Material>("Materials/Unlit");
            if (litBase == null) litBase = new Material(FindShader(Loc.T("Universal Render Pipeline/Lit"), "Standard"));
            if (emissiveBase == null) { emissiveBase = new Material(litBase); emissiveBase.EnableKeyword("_EMISSION"); }
            if (transpBase == null) transpBase = new Material(FindShader(Loc.T("Universal Render Pipeline/Unlit"), "Unlit/Color"));
            if (unlitBase == null) unlitBase = new Material(FindShader(Loc.T("Universal Render Pipeline/Unlit"), "Unlit/Color"));
        }

        static int Key(Color c, float s) => (Mathf.RoundToInt(c.r * 255) << 24) ^ (Mathf.RoundToInt(c.g * 255) << 16) ^ (Mathf.RoundToInt(c.b * 255) << 8) ^ Mathf.RoundToInt(s * 100);

        public static void SetColor(Material m, Color c)
        {
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Color")) m.SetColor("_Color", c);
        }

        public static Material Lit(Color c, float smooth = 0.15f)
        {
            Init();
            int k = Key(c, smooth);
            if (litCache.TryGetValue(k, out var m) && m != null) return m;
            m = new Material(litBase);
            SetColor(m, c);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
            litCache[k] = m;
            return m;
        }

        public static Material LitUnique(Color c, float smooth = 0.15f)
        {
            Init();
            var m = new Material(litBase);
            SetColor(m, c);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
            return m;
        }

        public static Material Emissive(Color c, float intensity = 2f)
        {
            Init();
            int k = Key(c, intensity);
            if (emCache.TryGetValue(k, out var m) && m != null) return m;
            m = new Material(emissiveBase);
            SetColor(m, c);
            m.EnableKeyword("_EMISSION");
            if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", c * intensity);
            emCache[k] = m;
            return m;
        }

        public static Material Transparent(Color c)
        {
            Init();
            var m = new Material(transpBase);
            SetColor(m, c);
            return m;
        }

        public static Material Textured(Texture2D tex, Vector2 tiling)
        {
            Init();
            var m = new Material(litBase);
            SetColor(m, Color.white);
            if (m.HasProperty("_BaseMap")) { m.SetTexture("_BaseMap", tex); m.SetTextureScale("_BaseMap", tiling); }
            if (m.HasProperty("_MainTex")) { m.SetTexture("_MainTex", tex); m.SetTextureScale("_MainTex", tiling); }
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.05f);
            return m;
        }

        /// <summary>
        /// Materiál terénu: barevná mapa přes celou mapu + opakovaná detailní textura (zrno trávy/hlíny/kamene)
        /// s detailní normálou, aby země zblízka nebyla rozmazaná. Bez asetu Materials/Terrain jen obyčejná textura.
        /// </summary>
        public static Material Terrain(Texture2D tex, Texture2D detail, Texture2D detailNormal, float detailTiles)
        {
            Init();
            var baseMat = Resources.Load<Material>("Materials/Terrain");
            if (baseMat == null) return Textured(tex, Vector2.one);
            var m = new Material(baseMat);
            m.SetTexture("_BaseMap", tex);
            m.SetTexture("_DetailAlbedoMap", detail);
            m.SetTexture("_DetailNormalMap", detailNormal);
            m.SetTextureScale("_DetailAlbedoMap", Vector2.one * detailTiles);
            m.SetFloat("_DetailNormalMapScale", 0.9f);
            m.EnableKeyword("_DETAIL_MULX2");
            m.EnableKeyword("_NORMALMAP");
            GfxQuality.RegisterTerrain(m);   // na nízké kvalitě bez detailu
            return m;
        }

        // ---------- Primitiva ----------
        public static GameObject Prim(PrimitiveType t, Transform parent, Vector3 localPos, Vector3 scale, Material mat, bool keepCollider = false)
        {
            var g = GameObject.CreatePrimitive(t);
            if (!keepCollider) Object.Destroy(g.GetComponent<Collider>());
            g.transform.SetParent(parent, false);
            g.transform.localPosition = localPos;
            g.transform.localScale = scale;
            g.GetComponent<MeshRenderer>().sharedMaterial = mat;
            return g;
        }

        public static GameObject Prim(PrimitiveType t, Transform parent, Vector3 localPos, Vector3 scale, Color c, bool keepCollider = false)
            => Prim(t, parent, localPos, scale, Lit(c), keepCollider);

        public static Transform Pivot(string name, Transform parent, Vector3 localPos)
        {
            var g = new GameObject(name);
            g.transform.SetParent(parent, false);
            g.transform.localPosition = localPos;
            return g.transform;
        }

        static Mesh coneMesh, roofMesh;

        public static Mesh Cone()
        {
            if (coneMesh != null) return coneMesh;
            int seg = 12;
            var v = new List<Vector3>();
            var t = new List<int>();
            v.Add(new Vector3(0, 1, 0));
            for (int i = 0; i <= seg; i++)
            {
                float a = i * Mathf.PI * 2 / seg;
                v.Add(new Vector3(Mathf.Cos(a) * 0.5f, 0, Mathf.Sin(a) * 0.5f));
            }
            for (int i = 1; i <= seg; i++) { t.Add(0); t.Add(i + 1); t.Add(i); }
            int c = v.Count; v.Add(Vector3.zero);
            for (int i = 1; i <= seg; i++) { t.Add(c); t.Add(i); t.Add(i + 1); }
            coneMesh = new Mesh { name = "Cone" };
            coneMesh.SetVertices(v); coneMesh.SetTriangles(t, 0);
            coneMesh.RecalculateNormals(); coneMesh.RecalculateBounds();
            return coneMesh;
        }

        /// <summary>Asijská střecha – čtyřboká se zvednutými rohy. Jednotková (1×1 základna, výška 1).</summary>
        public static Mesh Roof()
        {
            if (roofMesh != null) return roofMesh;
            var v = new List<Vector3>();
            var t = new List<int>();
            // body: rohy okapu (zvednuté), středy hran okapu (níž), hřeben
            Vector3 c00 = new Vector3(-0.5f, 0.12f, -0.5f), c10 = new Vector3(0.5f, 0.12f, -0.5f), c11 = new Vector3(0.5f, 0.12f, 0.5f), c01 = new Vector3(-0.5f, 0.12f, 0.5f);
            Vector3 m0 = new Vector3(0, 0, -0.5f), m1 = new Vector3(0.5f, 0, 0), m2 = new Vector3(0, 0, 0.5f), m3 = new Vector3(-0.5f, 0, 0);
            Vector3 r0 = new Vector3(-0.22f, 1, 0), r1 = new Vector3(0.22f, 1, 0);
            // každá plocha má vlastní vrcholy pro obě strany, jinak se normály vyruší (černá střecha)
            void Tri(Vector3 a, Vector3 b, Vector3 cc)
            {
                int i = v.Count; v.Add(a); v.Add(b); v.Add(cc); t.Add(i); t.Add(i + 1); t.Add(i + 2);
                int j = v.Count; v.Add(a); v.Add(b); v.Add(cc); t.Add(j); t.Add(j + 2); t.Add(j + 1);
            }
            Vector3 mid0 = new Vector3(0, 0.55f, -0.22f), mid2 = new Vector3(0, 0.55f, 0.22f);
            // přední strana (z-)
            Tri(c00, m0, r0); Tri(m0, c10, r1); Tri(m0, r1, r0);
            // zadní (z+)
            Tri(c01, r0, m2); Tri(m2, r1, c11); Tri(m2, r0, r1);
            // boky
            Tri(c10, m1, r1); Tri(m1, c11, r1);
            Tri(c01, m3, r0); Tri(m3, c00, r0);
            roofMesh = new Mesh { name = "Roof" };
            roofMesh.SetVertices(v); roofMesh.SetTriangles(t, 0);
            roofMesh.RecalculateNormals(); roofMesh.RecalculateBounds();
            return roofMesh;
        }

        public static GameObject MeshObj(string name, Mesh mesh, Transform parent, Vector3 pos, Vector3 scale, Material mat)
        {
            var g = new GameObject(name);
            g.transform.SetParent(parent, false);
            g.transform.localPosition = pos;
            g.transform.localScale = scale;
            g.AddComponent<MeshFilter>().sharedMesh = mesh;
            g.AddComponent<MeshRenderer>().sharedMaterial = mat;
            return g;
        }

        // ---------- UI textury ----------
        public static Texture2D Solid(Color c)
        {
            var t = new Texture2D(1, 1) { hideFlags = HideFlags.DontSave };
            t.SetPixel(0, 0, c); t.Apply();
            return t;
        }

        /// <summary>Panel s okrajem (9-slice pro GUIStyle.border).</summary>
        public static Texture2D Panel(Color fill, Color border, Color inner, int size = 16, int bw = 2)
        {
            var t = new Texture2D(size, size) { filterMode = FilterMode.Point, hideFlags = HideFlags.DontSave, wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    int d = Mathf.Min(Mathf.Min(x, y), Mathf.Min(size - 1 - x, size - 1 - y));
                    Color c = d < bw ? border : d < bw + 1 ? inner : fill;
                    if (d >= bw + 1) c = Color.Lerp(fill, fill * 0.8f, y / (float)size);
                    c.a = d < bw + 1 ? 1f : fill.a;
                    t.SetPixel(x, y, c);
                }
            t.Apply();
            return t;
        }

        public static Texture2D Circle(int size, Color c, float soft = 1.5f)
        {
            var t = new Texture2D(size, size) { hideFlags = HideFlags.DontSave, wrapMode = TextureWrapMode.Clamp };
            float r = size / 2f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(r, r));
                    var cc = c; cc.a *= Mathf.Clamp01((r - d) / soft);
                    t.SetPixel(x, y, cc);
                }
            t.Apply();
            return t;
        }
    }
}
