using System.Collections.Generic;
using UnityEngine;

namespace M2
{
    /// <summary>
    /// Modely prostředí z Blenderu (Resources/Models/Props, Tools/blender/fuanoh_props.py): stromy, kameny, skalní pilíře,
    /// kovadlina, seno, sudy, bedny, pochodně. Materiál „Tint_RRGGBB“ dostane barvu instance × odstín,
    /// takže jeden model stromu může být jarně zelený i podzimně červený.
    /// Když model chybí, vrací null – volající pak postaví starou náhradu z primitiv.
    /// </summary>
    public static class Props
    {
        static readonly Dictionary<string, GameObject> cache = new Dictionary<string, GameObject>();

        public static bool Has(string id) => Load(id) != null;

        static GameObject Load(string id)
        {
            if (!cache.TryGetValue(id, out var g))
            {
                g = Resources.Load<GameObject>("Models/Props/" + id);
                cache[id] = g;
            }
            return g;
        }

        /// <summary>Barvu zaokrouhlit, ať stovky stromů sdílí pár materiálů (statické dávkování).</summary>
        static Color Quant(Color c)
        {
            const float q = 24f;
            return new Color(Mathf.Round(c.r * q) / q, Mathf.Round(c.g * q) / q, Mathf.Round(c.b * q) / q, 1f);
        }

        public static Material Mat(string n, Color tint)
        {
            int sp = n.IndexOf(' ');
            if (sp > 0) n = n.Substring(0, sp);
            if (n.StartsWith("Tint_") && n.Length >= 11 && ColorUtility.TryParseHtmlString("#" + n.Substring(5, 6), out var k))
                return Res.Lit(Quant(new Color(tint.r * k.r, tint.g * k.g, tint.b * k.b)), 0.08f);
            return HumanoidRig.HumanMat(n);
        }

        /// <summary>
        /// Postaví model na pozici (spodek na zemi). yaw ve stupních, scale = násobek velikosti z Blenderu.
        /// collider: 0 = žádný, jinak poloměr válcového kolideru (v metrech světa) – pro kmeny, kameny, pilíře.
        /// </summary>
        public static GameObject Place(string id, Transform parent, Vector3 pos, float yaw, Vector3 scale, Color tint, float collider = 0f, float colliderHeight = 2f)
        {
            var prefab = Load(id);
            if (prefab == null) return null;
            var go = Object.Instantiate(prefab, parent, false);
            go.name = id;
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0, yaw, 0);
            go.transform.localScale = Vector3.Scale(go.transform.localScale, scale);
            foreach (var r in go.GetComponentsInChildren<MeshRenderer>(true))
            {
                var ms = r.sharedMaterials;
                for (int i = 0; i < ms.Length; i++) ms[i] = Mat(ms[i] != null ? ms[i].name : "", tint);
                r.sharedMaterials = ms;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            }
            if (collider > 0f)
            {
                var holder = new GameObject("col");
                holder.transform.SetParent(go.transform, false);
                holder.transform.position = pos + Vector3.up * colliderHeight * 0.5f;
                holder.transform.rotation = Quaternion.identity;
                holder.transform.localScale = new Vector3(1f / go.transform.lossyScale.x, 1f / go.transform.lossyScale.y, 1f / go.transform.lossyScale.z);
                var c = holder.AddComponent<CapsuleCollider>();
                c.radius = collider;
                c.height = Mathf.Max(colliderHeight, collider * 2f);
            }
            return go;
        }

        /// <summary>Krabicový kolider v lokálních souřadnicích modelu (před natažením měřítkem instance).</summary>
        public static void Box(GameObject go, Vector3 center, Vector3 size)
        {
            if (go == null) return;
            var bc = go.AddComponent<BoxCollider>();
            bc.center = center; bc.size = size;
        }

        public static GameObject Place(string id, Transform parent, Vector3 pos, float yaw, float scale, Color tint, float collider = 0f, float colliderHeight = 2f)
            => Place(id, parent, pos, yaw, Vector3.one * scale, tint, collider, colliderHeight);
    }
}
