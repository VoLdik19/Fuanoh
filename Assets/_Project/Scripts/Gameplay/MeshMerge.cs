using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace M2
{
    /// <summary>
    /// v0.15.0 (O1): statické modely prostředí (stromy, kameny, ploty, sudy, domy…) se po stavbě mapy sloučí do jednoho meshe
    /// na kus mapy a materiál. Drobnosti zůstávají ve své velikostní skupině (DecorSmall / DecorMid), takže dál mizí na dálku,
    /// a nejmenší dál nevrhají stín. Původní objekty zůstanou kvůli kolizím, jen se jim vypne renderer.
    /// </summary>
    public static class MeshMerge
    {
        public static int Merged, Objects, Skipped;
        public static bool Enabled = true;

        struct Key
        {
            public int cx, cz, mat, layer, shadow, size;
            public override int GetHashCode() => ((cx * 397 ^ cz) * 397 ^ mat) * 31 + layer * 7 + shadow * 3 + size;
        }

        /// <summary>Stejně vypadající materiály (shader, barva, textura, lesk, klíčová slova) = jedna skupina, i když jsou to různé instance.</summary>
        static int MatKey(Material m)
        {
            unchecked
            {
                int h = m.shader != null ? m.shader.GetHashCode() : 0;
                if (m.HasProperty("_BaseColor")) h = h * 31 + m.GetColor("_BaseColor").GetHashCode();
                else if (m.HasProperty("_Color")) h = h * 31 + m.GetColor("_Color").GetHashCode();
                if (m.HasProperty("_BaseMap")) { var t = m.GetTexture("_BaseMap"); h = h * 31 + (t != null ? t.GetHashCode() : 0); }
                if (m.HasProperty("_EmissionColor")) h = h * 31 + m.GetColor("_EmissionColor").GetHashCode();
                if (m.HasProperty("_Smoothness")) h = h * 31 + m.GetFloat("_Smoothness").GetHashCode();
                if (m.HasProperty("_Metallic")) h = h * 31 + m.GetFloat("_Metallic").GetHashCode();
                foreach (var kw in m.shaderKeywords) h = h * 31 + kw.GetHashCode();
                return h * 31 + m.renderQueue;
            }
        }

        public const int MinGroup = 3;   // menší skupiny nemá cenu slučovat (zdržují start, draw callů skoro neubude)

        public static void Merge(Transform statics)
        {
            if (!Enabled || statics == null) return;
            // 1) klíče (kus mapy × vzhled materiálu × vrstva × stín × velikost) pro každou část každého rendereru
            var parts = new List<(MeshRenderer r, Mesh mesh, Key[] keys)>();
            var count = new Dictionary<Key, int>();
            var mats = new Dictionary<int, Material>();
            foreach (var r in statics.GetComponentsInChildren<MeshRenderer>(false))
            {
                if (!r.enabled) continue;
                var mf = r.GetComponent<MeshFilter>();
                var mesh = mf != null ? mf.sharedMesh : null;
                if (mesh == null || !mesh.isReadable || r.GetComponentInParent<LODGroup>() != null) { Skipped++; continue; }
                var ms = r.sharedMaterials;
                if (ms.Length < mesh.subMeshCount) { Skipped++; continue; }
                bool ok = true;
                for (int s = 0; s < mesh.subMeshCount; s++) if (ms[s] == null || ms[s].renderQueue >= 2450) ok = false;   // průhledné (voda, sklo) zvlášť kvůli řazení
                if (!ok) { Skipped++; continue; }
                var b = r.bounds;
                float big = Mathf.Max(b.size.x, b.size.y, b.size.z);
                int size = big < 1.6f ? 0 : big < 4.5f ? 1 : 2;
                float chunk = size == 0 ? 48f : size == 1 ? 64f : 96f;
                var shadow = big < 0.7f ? ShadowCastingMode.Off : r.shadowCastingMode;
                var keys = new Key[mesh.subMeshCount];
                for (int s = 0; s < mesh.subMeshCount; s++)
                {
                    var k = new Key { cx = Mathf.FloorToInt(b.center.x / chunk), cz = Mathf.FloorToInt(b.center.z / chunk), mat = MatKey(ms[s]), layer = r.gameObject.layer, shadow = (int)shadow, size = size };
                    keys[s] = k;
                    count[k] = count.TryGetValue(k, out var c) ? c + 1 : 1;
                    if (!mats.ContainsKey(k.mat)) mats[k.mat] = ms[s];
                }
                parts.Add((r, mesh, keys));
            }
            // 2) slučovat jen renderery, jejichž všechny části padnou do skupin aspoň z MinGroup dílů (jinak by se kreslily dvakrát)
            var groups = new Dictionary<Key, List<CombineInstance>>();
            var done = new List<MeshRenderer>();
            foreach (var p in parts)
            {
                bool all = true;
                foreach (var k in p.keys) if (count[k] < MinGroup) { all = false; break; }
                if (!all) continue;
                for (int s = 0; s < p.keys.Length; s++)
                {
                    if (!groups.TryGetValue(p.keys[s], out var list)) groups[p.keys[s]] = list = new List<CombineInstance>();
                    list.Add(new CombineInstance { mesh = p.mesh, subMeshIndex = s, transform = p.r.localToWorldMatrix });
                }
                done.Add(p.r);
            }
            if (done.Count == 0) return;
            var parent = new GameObject("Merged").transform;
            parent.SetParent(statics, false);
            var w2l = parent.worldToLocalMatrix;
            foreach (var kv in groups)
            {
                var list = kv.Value;
                for (int i = 0; i < list.Count; i++) { var ci = list[i]; ci.transform = w2l * ci.transform; list[i] = ci; }
                var mesh = new Mesh { name = "merged", indexFormat = IndexFormat.UInt32 };
                mesh.CombineMeshes(list.ToArray(), true, true);
                mesh.RecalculateBounds();
                mesh.UploadMeshData(true);   // CPU kopie už netřeba
                var go = new GameObject("m");
                go.transform.SetParent(parent, false);
                go.layer = kv.Key.layer;
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = mats[kv.Key.mat];
                mr.shadowCastingMode = (ShadowCastingMode)kv.Key.shadow;
                mr.receiveShadows = true;
                GfxQuality.RegisterMergedDecor(mr, kv.Key.size);
                Objects++;
            }
            foreach (var r in done) r.enabled = false;
            Merged += done.Count;
        }
    }
}
