using System.Collections.Generic;
using UnityEngine;

namespace M2
{
    /// <summary>
    /// Zvýraznění obrysem (shader M2/Outline):
    /// bílá = nepřítel nebo kámen Fuanoh pod myší, červená = zamčený cíl útoku, zelená = přátelské NPC pod myší.
    /// Po kliknutí obrys krátce pulzne tmavším odstínem (odezva na akci).
    /// Obrys = zvětšená kopie každého dílu modelu (díly jsou samostatné meshe), stejně silná na všech stranách.
    /// </summary>
    public class Outline : MonoBehaviour
    {
        readonly List<GameObject> shells = new List<GameObject>();
        Material mat;
        bool built, shown;
        float pulseT = -1f;
        Color color = Color.white;
        public static Shader shader;
        const float Width = 0.045f;   // tloušťka obrysu v metrech

        public static readonly Color Hover = new Color(1f, 1f, 1f);
        public static readonly Color Locked = new Color(1f, 0.18f, 0.12f);
        public static readonly Color Friendly = new Color(0.3f, 1f, 0.35f);
        public static readonly Color Player = new Color(0.35f, 0.75f, 1f);

        void Build()
        {
            built = true;
            if (shader == null) shader = Resources.Load<Shader>("Shaders/M2Outline");
            if (shader == null || !shader.isSupported) return;
            mat = new Material(shader) { name = "OutlineInst" };
            foreach (var mf in GetComponentsInChildren<MeshFilter>(true))
            {
                var mr = mf.GetComponent<MeshRenderer>();
                if (mr == null || mf.sharedMesh == null) continue;
                if (mf.gameObject.name.StartsWith("outline") || mf.GetComponentInParent<ItemSparkle>() != null) continue;
                // jen viditelné díly postavy (ne průhledné efekty)
                var sm = mr.sharedMaterial;
                if (sm != null && sm.renderQueue >= 3000) continue;
                var mesh = mf.sharedMesh;
                var go = new GameObject("outline");
                go.layer = 2;
                go.transform.SetParent(mf.transform, false);
                Vector3 c = mesh.bounds.center, e = mesh.bounds.extents, ls = mf.transform.lossyScale;
                // měřítko po osách tak, aby byl obrys všude stejně tlustý (v metrech)
                Vector3 k = new Vector3(
                    1f + Width / Mathf.Max(0.01f, Mathf.Abs(e.x * ls.x)),
                    1f + Width / Mathf.Max(0.01f, Mathf.Abs(e.y * ls.y)),
                    1f + Width / Mathf.Max(0.01f, Mathf.Abs(e.z * ls.z)));
                go.transform.localScale = k;
                go.transform.localPosition = c - Vector3.Scale(c, k);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>();
                var ms = new Material[mesh.subMeshCount];
                for (int i = 0; i < ms.Length; i++) ms[i] = mat;
                r.sharedMaterials = ms;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                go.SetActive(false);
                shells.Add(go);
            }
        }

        public void Show(Color c)
        {
            if (!built) Build();
            color = c;
            if (!shown) { shown = true; foreach (var s in shells) if (s) s.SetActive(true); }
            Apply();
        }

        public void Hide()
        {
            if (!shown) return;
            shown = false;
            foreach (var s in shells) if (s) s.SetActive(false);
        }

        public void Pulse() { pulseT = 0f; }

        void Update()
        {
            if (!shown) return;
            if (pulseT >= 0f) { pulseT += Time.deltaTime / 0.45f; if (pulseT >= 1f) pulseT = -1f; Apply(); }
        }

        void Apply()
        {
            if (mat == null) return;
            Color c = color;
            if (pulseT >= 0f)
            {
                // dvě rychlé vlny tmavšího odstínu
                float w = Mathf.Abs(Mathf.Sin(pulseT * Mathf.PI * 2f));
                c = Color.Lerp(color, color * 0.4f, w); c.a = 1f;
            }
            mat.SetColor("_Color", c);
        }

        void OnDestroy() { if (mat != null) Destroy(mat); }

        /// <summary>Kolik dílů má obrys (pro testy).</summary>
        public int ShellCount { get { if (!built) Build(); return shells.Count; } }
        public bool Shown => shown;
        public Color CurrentColor => color;
    }

    /// <summary>Kdo má mít obrys – volá se každý snímek z GameUI.</summary>
    public static class Outlines
    {
        static readonly HashSet<Outline> active = new HashSet<Outline>();
        static readonly List<Outline> tmp = new List<Outline>();

        public static Outline For(Component c)
        {
            if (c == null) return null;
            var o = c.GetComponent<Outline>();
            if (o == null) o = c.gameObject.AddComponent<Outline>();
            return o;
        }

        public static void Tick(LocalPlayer p)
        {
            tmp.Clear();
            if (p != null)
            {
                Monster locked = p.selected != null && !p.selected.dead ? p.selected : null;
                if (locked != null) Mark(For(locked), Outline.Locked);
                if (p.hovered != null && p.hovered != locked && !p.hovered.dead) Mark(For(p.hovered), Outline.Hover);
                if (p.hoveredNpc != null) Mark(For(p.hoveredNpc), Outline.Friendly);
                if (p.hoveredPlayer != null) Mark(For(p.hoveredPlayer), Outline.Player);   // v0.27.1
            }
            foreach (var o in active) if (o != null && !tmp.Contains(o)) o.Hide();
            active.Clear();
            foreach (var o in tmp) active.Add(o);
        }

        static void Mark(Outline o, Color c)
        {
            if (o == null || tmp.Contains(o)) return;
            o.Show(c);
            tmp.Add(o);
        }

        public static void Pulse(Component c) { var o = For(c); if (o != null) o.Pulse(); }
    }
}
