using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace M2
{
    /// <summary>
    /// v0.17.0 (O1): modely, které se na mapě opakují aspoň MinCount× (stromy, kameny, keře, kůly…), se nekreslí jako samostatné
    /// objekty ani se neslučují do velkých meshů – kreslí je Graphics.RenderMeshInstanced po kusech mapy (64 m), barva je na instanci
    /// (shader M2/LitVC). Kolize zůstávají na původních objektech, renderer a mesh filter se z nich odstraní.
    /// Drobnosti mizí na dálku a vrhají stín podle kvality stejně jako dřív (vrstvy DecorSmall / DecorMid).
    /// </summary>
    public class Instancer : MonoBehaviour
    {
        public static bool Enabled = true;
        public const int MinCount = 16;
        const float Chunk = 128f;
        /// <summary>Dávka s méně kusy se nevyplatí (víc přepnutí stavu GPU než ušetří) – takové díly zůstanou slučování (MeshMerge).</summary>
        public const int MinBatch = 8;
        const int MaxBatch = 1023;
        public static int Instances, Batches, DrawnLastFrame, Objects;
        static readonly int InstColor = Shader.PropertyToID("_InstColor");

        class Batch
        {
            public Mesh mesh; public int sub; public Material mat; public int size; public ShadowCastingMode shadow; public int layer;
            public Bounds bounds; public Vector3 center;
            public readonly List<Matrix4x4> mats = new List<Matrix4x4>();
            public readonly List<Vector4> cols = new List<Vector4>();
            public Matrix4x4[] m; public MaterialPropertyBlock mpb;
        }

        static readonly List<Batch> batches = new List<Batch>();
        static Instancer inst;

        struct Key
        {
            public Mesh mesh; public int sub, mat, size, shadow, layer, cx, cz;
            public override int GetHashCode() => (((mesh.GetHashCode() * 31 + sub) * 31 + mat) * 31 + size * 7 + shadow) * 31 + layer + cx * 7919 + cz * 104729;
            public override bool Equals(object o) => o is Key k && k.mesh == mesh && k.sub == sub && k.mat == mat && k.size == size && k.shadow == shadow && k.layer == layer && k.cx == cx && k.cz == cz;
        }

        /// <summary>Vybere ze statických objektů opakované modely, převezme je do instancí a jejich renderery odstraní.</summary>
        public static System.Collections.IEnumerator Steps(Transform statics)
        {
            int step = 0;
            if (!Enabled || statics == null || MeshMerge.VC == null || !SystemInfo.supportsInstancing) yield break;
            var parts = new List<(MeshRenderer r, Mesh mesh)>();
            var count = new Dictionary<(Mesh, int, int), int>();
            foreach (var r in statics.GetComponentsInChildren<MeshRenderer>(false))
            {
                if ((++step & 63) == 0) yield return null;
                if (!r.enabled || r.GetComponentInParent<LODGroup>() != null) continue;
                var mf = r.GetComponent<MeshFilter>();
                var mesh = mf != null ? mf.sharedMesh : null;
                if (mesh == null) continue;
                var ms = r.sharedMaterials;
                if (ms.Length < mesh.subMeshCount) continue;
                bool ok = true;
                for (int s = 0; s < mesh.subMeshCount; s++) if (ms[s] == null || !MeshMerge.CanVC(ms[s]) || ms[s].IsKeywordEnabled("_EMISSION")) ok = false;
                if (!ok) continue;
                parts.Add((r, mesh));
                for (int s = 0; s < mesh.subMeshCount; s++)
                {
                    var k = (mesh, s, MeshMerge.MatKey(ms[s]));
                    count[k] = count.TryGetValue(k, out var c) ? c + 1 : 1;
                }
            }
            // 1) klíče dávek pro každý renderer a počty kusů v dávkách
            var plan = new List<(MeshRenderer r, Mesh mesh, Key[] keys, int size, ShadowCastingMode shadow, int layer)>();
            var perKey = new Dictionary<Key, int>();
            foreach (var (r, mesh) in parts)
            {
                if ((++step & 63) == 0) yield return null;
                var ms = r.sharedMaterials;
                bool all = true;
                for (int s = 0; s < mesh.subMeshCount; s++) if (count[(mesh, s, MeshMerge.MatKey(ms[s]))] < MinCount) { all = false; break; }
                if (!all) continue;
                var b = r.bounds;
                float big = Mathf.Max(b.size.x, b.size.y, b.size.z);
                int size = big < 1.6f ? 0 : big < 4.5f ? 1 : 2;
                var shadow = big < 0.7f ? ShadowCastingMode.Off : r.shadowCastingMode;
                int layer = size == 0 ? GfxQuality.DecorSmall : size == 1 ? GfxQuality.DecorMid : r.gameObject.layer;
                var keys = new Key[mesh.subMeshCount];
                for (int s = 0; s < mesh.subMeshCount; s++)
                {
                    keys[s] = new Key { mesh = mesh, sub = s, mat = MeshMerge.MatKey(ms[s]), size = size, shadow = (int)shadow, layer = layer, cx = Mathf.FloorToInt(b.center.x / Chunk), cz = Mathf.FloorToInt(b.center.z / Chunk) };
                    perKey[keys[s]] = perKey.TryGetValue(keys[s], out int c) ? c + 1 : 1;
                }
                plan.Add((r, mesh, keys, size, shadow, layer));
            }
            // 2) převzít jen renderery, jejichž všechny dávky mají aspoň MinBatch kusů
            var map = new Dictionary<Key, Batch>();
            int taken = 0;
            foreach (var pl in plan)
            {
                if ((++step & 63) == 0) yield return null;
                bool ok = true;
                foreach (var k in pl.keys) if (perKey[k] < MinBatch) { ok = false; break; }
                if (!ok) continue;
                var r = pl.r; var ms = r.sharedMaterials; var bnd = r.bounds;
                for (int s = 0; s < pl.keys.Length; s++)
                {
                    var key = pl.keys[s];
                    if (!map.TryGetValue(key, out var bt) || bt.mats.Count >= MaxBatch)
                    {
                        map[key] = bt = new Batch { mesh = pl.mesh, sub = s, mat = InstMat(key.mat, ms[s]), size = pl.size, shadow = pl.shadow, layer = pl.layer, bounds = bnd };
                        batches.Add(bt);
                    }
                    bt.bounds.Encapsulate(bnd);
                    bt.mats.Add(r.localToWorldMatrix);
                    var lc = MeshMerge.BaseColor(ms[s]).linear;
                    bt.cols.Add(new Vector4(lc.r, lc.g, lc.b, 1f));
                    Instances++;
                }
                r.enabled = false;
                var mf = r.GetComponent<MeshFilter>();
                Object.Destroy(r);
                if (mf != null) Object.Destroy(mf);
                taken++;
            }
            Objects += taken;
            foreach (var bt in batches)
                if (bt.m == null || bt.m.Length != bt.mats.Count)
                {
                    bt.m = bt.mats.ToArray();
                    bt.mpb = new MaterialPropertyBlock();
                    bt.mpb.SetVectorArray(InstColor, bt.cols);
                    bt.center = bt.bounds.center;
                }
            Batches = batches.Count;
            if (inst == null) inst = new GameObject("Instancer").AddComponent<Instancer>();
        }

        static readonly Dictionary<int, Material> mats = new Dictionary<int, Material>();
        static Material InstMat(int key, Material src)
        {
            if (mats.TryGetValue(key, out var m) && m != null) return m;
            m = new Material(MeshMerge.VC);
            m.CopyPropertiesFromMaterial(src);
            m.shaderKeywords = src.shaderKeywords;
            m.SetColor("_BaseColor", Color.white);
            m.enableInstancing = true;
            m.name = "instanced";
            mats[key] = m;
            return m;
        }

        /// <summary>Při novém startu hry (svět se staví znovu) zahodit staré instance.</summary>
        public static void Clear() { batches.Clear(); Instances = Batches = Objects = 0; }

        void LateUpdate()
        {
            DrawnLastFrame = 0;
            var cam = Camera.main;
            if (cam == null || batches.Count == 0) return;
            int l = GfxQuality.Level;
            float dSmall = l == 0 ? 70f : l == 1 ? 100f : 150f, dMid = l == 0 ? 130f : l == 1 ? 180f : cam.farClipPlane;
            Vector3 cp = cam.transform.position;
            float far = cam.farClipPlane;
            for (int i = 0; i < batches.Count; i++)
            {
                var b = batches[i];
                if (b.m == null) continue;   // mapa se ještě staví na pozadí
                float lim = b.size == 0 ? dSmall : b.size == 1 ? dMid : far;
                // dohled jako layerCullDistances: nejbližší bod kusu mapy dál než limit → nekreslit
                float d2 = b.bounds.SqrDistance(cp);
                if (d2 > lim * lim) continue;
                var shadow = b.size == 0 ? (l >= 2 ? b.shadow : ShadowCastingMode.Off) : b.size == 1 ? (l >= 1 ? b.shadow : ShadowCastingMode.Off) : b.shadow;
                var rp = new RenderParams(b.mat)
                {
                    worldBounds = b.bounds,
                    shadowCastingMode = shadow,
                    receiveShadows = true,
                    layer = b.layer,
                    matProps = b.mpb,
                };
                Graphics.RenderMeshInstanced(rp, b.mesh, b.sub, b.m);
                DrawnLastFrame++;
            }
        }
    }
}
