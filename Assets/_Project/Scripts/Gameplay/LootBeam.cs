using System.Collections.Generic;
using UnityEngine;

namespace M2
{
    /// <summary>
    /// v0.19.0: světelný sloup nad vzácnou kořistí na zemi. Barva podle vzácnosti (počtu bonusů),
    /// výška a jas podle toho, kolik bonusů z možného maxima dropu předmět má (<see cref="DropSystem.MaxDropBonuses"/>).
    /// Jen jeden aditivní válec, který k vrcholu slábne, a slabý kruh u země – žádné částice.
    /// </summary>
    public static class LootBeam
    {
        public static readonly Color Rare = new Color(0.45f, 0.72f, 1f);      // 1 bonus – modrá (jako bonusy v popisku)
        public static readonly Color Epic = new Color(1f, 0.72f, 0.25f);      // maximum dropu – zlatá
        public static readonly Color Mythic = new Color(0.85f, 0.45f, 1f);    // víc než drop umí (vylepšené) – fialová

        /// <summary>0 = obyčejný (bez sloupu), 1 = vzácný, 2 = výjimečný, 3 = mýtický.</summary>
        public static int Tier(ItemInstance it)
        {
            if (it == null || it.Def == null || !it.Def.IsEquip) return 0;
            int n = it.bonuses.Count;
            if (n <= 0) return 0;
            if (n >= DropSystem.MaxDropBonuses + 1) return 3;
            return n >= DropSystem.MaxDropBonuses ? 2 : 1;
        }

        public static Color TierColor(int tier) => tier >= 3 ? Mythic : tier == 2 ? Epic : Rare;

        /// <summary>Podíl bonusů z maxima dropu (0–1, nad maximem 1).</summary>
        public static float Strength(ItemInstance it) => it == null ? 0f : Mathf.Clamp01(it.bonuses.Count / (float)DropSystem.MaxDropBonuses);

        static Mesh beamMesh, discMesh;
        static Shader shader;
        static readonly Dictionary<int, Material> mats = new Dictionary<int, Material>();

        /// <summary>Přidá sloup pod parent (kořen předmětu na zemi, ne točící se model). Vrací null u obyčejných předmětů.</summary>
        public static Beam Attach(Transform parent, ItemInstance it)
        {
            int tier = Tier(it);
            if (tier == 0) return null;
            float s = Strength(it);
            var go = new GameObject("lootBeam");
            go.transform.SetParent(parent, false);
            var b = go.AddComponent<Beam>();
            b.Init(TierColor(tier), Mathf.Lerp(2.2f, 4.2f, s) + (tier >= 3 ? 0.8f : 0f), Mathf.Lerp(0.09f, 0.15f, s), Mathf.Lerp(0.3f, 0.45f, s), tier);
            return b;
        }

        static Material Mat(int tier)
        {
            if (mats.TryGetValue(tier, out var m) && m != null) return m;
            if (shader == null) shader = Shader.Find("M2/FX");
            m = new Material(shader) { name = "lootBeam" + tier };
            m.SetFloat("_SrcBlend", 1f);
            m.SetFloat("_DstBlend", 1f);    // sčítání světla
            m.SetFloat("_Fresnel", 0f);
            m.renderQueue = 3050;
            mats[tier] = m;
            return m;
        }

        /// <summary>Otevřený válec výšky 1 a poloměru 1, alfa ve vrcholech: dole plná, nahoře nula.</summary>
        static Mesh BeamMesh()
        {
            if (beamMesh != null) return beamMesh;
            const int seg = 12;
            var v = new List<Vector3>(); var c = new List<Color>(); var t = new List<int>();
            for (int i = 0; i <= seg; i++)
            {
                float a = i / (float)seg * Mathf.PI * 2f;
                var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                v.Add(d); c.Add(new Color(1, 1, 1, 1f));
                v.Add(d * 0.55f + Vector3.up); c.Add(new Color(1, 1, 1, 0f));
            }
            for (int i = 0; i < seg; i++)
            {
                int k = i * 2;
                t.Add(k); t.Add(k + 1); t.Add(k + 2);
                t.Add(k + 1); t.Add(k + 3); t.Add(k + 2);
            }
            beamMesh = new Mesh { name = "lootBeam" };
            beamMesh.SetVertices(v); beamMesh.SetColors(c); beamMesh.SetTriangles(t, 0);
            beamMesh.RecalculateNormals(); beamMesh.RecalculateBounds();
            return beamMesh;
        }

        /// <summary>Plochý kruh: střed plný, okraj nula.</summary>
        static Mesh DiscMesh()
        {
            if (discMesh != null) return discMesh;
            const int seg = 20;
            var v = new List<Vector3> { Vector3.zero }; var c = new List<Color> { new Color(1, 1, 1, 1f) }; var t = new List<int>();
            for (int i = 0; i <= seg; i++)
            {
                float a = i / (float)seg * Mathf.PI * 2f;
                v.Add(new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a))); c.Add(new Color(1, 1, 1, 0f));
            }
            for (int i = 1; i <= seg; i++) { t.Add(0); t.Add(i + 1); t.Add(i); }
            discMesh = new Mesh { name = "lootDisc" };
            discMesh.SetVertices(v); discMesh.SetColors(c); discMesh.SetTriangles(t, 0);
            discMesh.RecalculateNormals(); discMesh.RecalculateBounds();
            return discMesh;
        }

        public class Beam : MonoBehaviour
        {
            public int tier;
            public float height;
            Renderer beam, disc;
            Color col; float alpha, seed;
            MaterialPropertyBlock mpb;
            static readonly int idColor = Shader.PropertyToID("_Color");

            public void Init(Color c, float h, float radius, float a, int tier)
            {
                this.tier = tier; height = h; col = c; alpha = a; seed = Random.value * 6f;
                var mat = Mat(tier);
                var bg = new GameObject("beam");
                bg.transform.SetParent(transform, false);
                bg.transform.localScale = new Vector3(radius, h, radius);
                bg.AddComponent<MeshFilter>().sharedMesh = BeamMesh();
                beam = bg.AddComponent<MeshRenderer>();
                beam.sharedMaterial = mat;
                beam.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; beam.receiveShadows = false;
                var dg = new GameObject("disc");
                dg.transform.SetParent(transform, false);
                dg.transform.localPosition = Vector3.up * 0.03f;
                dg.transform.localScale = new Vector3(0.55f, 1f, 0.55f);
                dg.AddComponent<MeshFilter>().sharedMesh = DiscMesh();
                disc = dg.AddComponent<MeshRenderer>();
                disc.sharedMaterial = mat;
                disc.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; disc.receiveShadows = false;
                mpb = new MaterialPropertyBlock();
                Apply(1f);
            }

            void Apply(float pulse)
            {
                var c = col; c.a = alpha * pulse;
                mpb.SetColor(idColor, c);
                beam.SetPropertyBlock(mpb);
                c.a = alpha * 0.8f * pulse;
                mpb.SetColor(idColor, c);
                disc.SetPropertyBlock(mpb);
            }

            void Update()
            {
                // jemné dýchání, žádné blikání
                Apply(0.85f + Mathf.Sin(Time.time * 1.6f + seed) * 0.15f);
            }
        }
    }
}
