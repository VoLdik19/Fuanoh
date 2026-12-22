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
            Settle(go, id, pos, yaw);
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

        // ------------------------------------------------------------------ usazení na terén (v0.15.0)
        public static bool SettleEnabled = true;
        public static int Settled;

        /// <summary>Jak model sedí na zemi: max. náklon podle svahu (°), zapuštění pod zem (m + podíl výšky), poloměr „nohy“ (m).
        /// Budovy, brány, zdi a pochodně na zdech se neusazují (stojí tam, kam je kód postavil).</summary>
        static bool SettleRule(string id, out float tilt, out float sink, out float sinkH, out float foot)
        {
            tilt = 0f; sink = 0.03f; sinkH = 0f; foot = 99f;
            if (id.StartsWith("house_") || id.StartsWith("soden_") || id == "village_gate" || id == "wall_torch" || id == "broken_seal" || id == "fence_rail"
                || id == "tele_dais" || id == "tele_brazier"
                || id.StartsWith("kaleth_") || id.StartsWith("pier") || id.StartsWith("boat_") || id == "ship" || id == "bollard" || id == "lighthouse"
                || id == "arena" || id == "market_stall" || id == "mine_entrance"
                || id.StartsWith("soul_") || id == "root_arch") return false;   // v0.24.0: stavby Kalethu a stánky stojí rovně   // v0.18.0: platforma Teleportéra a mísy na ní stojí rovně
            if (id == "orc_palisade") { sink = 0.3f; foot = 1.4f; return true; }                                        // úsek palisády: svisle, zaražený
            if (id.StartsWith("rock_") && id != "rock_spire") { tilt = 32f; sink = 0.05f; sinkH = 0.07f; }               // kameny: přilnou ke svahu
            else if (id.StartsWith("tree_") || id.StartsWith("forest_giant") || id == "forest_sleeper") { sink = 0.12f; foot = 0.5f; }                                              // stromy rostou kolmo vzhůru
            else if (id == "palisade_stake") { sink = 0.25f; foot = 0.2f; }                                              // kůly zaražené do země
            else if (id == "rock_spire" || id.StartsWith("pillar_") || id == "lair_menhir" || id == "lair_totem" || id == "orc_statue"
                     || id == "orc_totem" || id == "tele_stone") { sink = 0.1f; sinkH = 0.02f; }
            else { tilt = 12f; }                                                                                         // sudy, bedny, pytle, seno, kosti, ohniště
            return true;
        }

        /// <summary>
        /// Usadí model na terén: navzorkuje výšku země pod jeho půdorysem (střed + 8 bodů), nakloní ho podle svahu
        /// (jen do limitu – strom ani sloup se nenakloní) a spustí ho tak nízko, aby žádný okraj spodku nevisel ve vzduchu.
        /// Objekty postavené mimo terén (na plošině, ve zdi, výš než 0,6 m nad zemí) se nechají být.
        /// </summary>
        static void Settle(GameObject go, string id, Vector3 pos, float yaw)
        {
            if (!SettleEnabled || WorldMap.All == null || WorldMap.All.Count == 0) return;
            if (!SettleRule(id, out float tilt, out float sink, out float sinkH, out float foot)) return;
            var map = WorldMap.At(pos);
            if (map == null) return;
            float h0 = map.Height(pos.x, pos.z);
            if (Mathf.Abs(pos.y - h0) > 0.6f) return;
            var rs = go.GetComponentsInChildren<MeshRenderer>(true);
            if (rs.Length == 0) return;
            var b = rs[0].bounds;
            for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
            float ex = Mathf.Clamp(b.extents.x * 0.8f, 0.1f, foot), ez = Mathf.Clamp(b.extents.z * 0.8f, 0.1f, foot);
            float bottom = b.min.y - pos.y;   // spodek modelu vůči jeho počátku (obvykle 0)
            // vzorky: střed, 4 hrany a 4 rohy půdorysu
            var off = new Vector2[] { new Vector2(ex, 0), new Vector2(-ex, 0), new Vector2(0, ez), new Vector2(0, -ez),
                                      new Vector2(ex, ez) * 0.85f, new Vector2(-ex, ez) * 0.85f, new Vector2(ex, -ez) * 0.85f, new Vector2(-ex, -ez) * 0.85f };
            var hs = new float[off.Length];
            for (int i = 0; i < off.Length; i++) hs[i] = map.Height(pos.x + off[i].x, pos.z + off[i].y);
            Vector3 n = Vector3.up;
            if (tilt > 0f)
            {
                float dx = (hs[0] - hs[1]) / (2f * ex), dz = (hs[2] - hs[3]) / (2f * ez);
                n = new Vector3(-dx, 1f, -dz).normalized;
                float ang = Vector3.Angle(Vector3.up, n);
                if (ang > tilt) n = Vector3.Slerp(Vector3.up, n, tilt / ang);
            }
            // rovina spodku modelu (prochází středem) vs. skutečná země: kde je země níž, model by visel → spustit níž
            float under = 0f;
            for (int i = 0; i < off.Length; i++)
            {
                float pred = h0 - (n.x * off[i].x + n.z * off[i].y) / n.y;
                under = Mathf.Max(under, pred - hs[i]);
            }
            go.transform.rotation = Quaternion.FromToRotation(Vector3.up, n) * Quaternion.Euler(0, yaw, 0);
            go.transform.position = new Vector3(pos.x, h0 - bottom - under - sink - sinkH * b.size.y, pos.z);
            Settled++;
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
