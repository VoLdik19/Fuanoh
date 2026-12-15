using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace M2
{
    /// <summary>
    /// v0.17.0 (G2): skutečné odrazy ve vodě (stromy, domy, postavy, obloha). Druhá kamera stojí zrcadlově pod hladinou
    /// aktuální mapy a kreslí do textury poloviční velikosti; vodní shader ji čte (globální _M2ReflTex). Jen na vysoké kvalitě
    /// a jen když je některá vodní hladina vidět. Kamera je fyzicky otočená (ne zrcadlová matice), takže obraz je zrcadlený
    /// vodorovně – shader to vrací čtením u (1 − x). Šikmá blízká rovina ořízne všechno pod hladinou.
    /// </summary>
    public class WaterReflection : MonoBehaviour
    {
        public static bool Enabled = true;
        public static int Rendered;            // počet snímků s odrazem (testy)
        static readonly List<Renderer> waters = new List<Renderer>();
        static readonly int ReflTex = Shader.PropertyToID("_M2ReflTex"), ReflOn = Shader.PropertyToID("_M2ReflOn");
        static WaterReflection inst;

        Camera main, refl;
        RenderTexture rt;

        public static void Register(GameObject water)
        {
            var r = water.GetComponent<Renderer>();
            if (r == null) return;
            r.gameObject.layer = 4;   // vestavěná vrstva Water – odrazová kamera ji nekreslí
            waters.Add(r);
        }

        public static void Attach(Camera mainCam)
        {
            if (inst != null || mainCam == null) return;
            inst = mainCam.gameObject.AddComponent<WaterReflection>();
            inst.main = mainCam;
        }

        float nextCheck; bool visible;

        bool Wanted()
        {
            if (!Enabled || main == null || !main.isActiveAndEnabled) return false;
            var m = WorldMap.At(main.transform.position);
            if (m == null || m.IsDungeon || m.waterLevel < -40f) return false;
            if (main.transform.position.y < m.waterLevel + 0.3f) return false;   // kamera pod hladinou
            if (Time.unscaledTime >= nextCheck)
            {
                nextCheck = Time.unscaledTime + 0.2f;
                visible = GfxQuality.Level >= 2 && WaterOnScreen(m);
            }
            return visible;
        }

        /// <summary>Je na obrazovce kus vodní hladiny? Mřížka paprsků z kamery na rovinu hladiny, hloubka vody v průsečíku.</summary>
        bool WaterOnScreen(WorldMap m)
        {
            bool any = false;
            foreach (var w in waters) if (w != null && w.enabled && w.gameObject.activeInHierarchy && WorldMap.At(w.transform.position) == m) { any = true; break; }
            if (!any) return false;
            var plane = new Plane(Vector3.up, new Vector3(0f, m.waterLevel, 0f));
            for (int y = 0; y < 6; y++)
                for (int x = 0; x < 7; x++)
                {
                    var ray = main.ViewportPointToRay(new Vector3((x + 0.5f) / 7f, (y + 0.5f) / 6f, 0f));
                    if (!plane.Raycast(ray, out float d) || d > 140f) continue;
                    if (Water.DepthAt(ray.GetPoint(d)) > 0.05f) return true;
                }
            return false;
        }

        void LateUpdate()
        {
            bool on = Wanted();
            Shader.SetGlobalFloat(ReflOn, on ? 1f : 0f);
            if (refl != null && refl.enabled != on) refl.enabled = on;
            if (!on) return;
            Setup();
            var m = WorldMap.At(main.transform.position);
            float h = m.waterLevel;

            // kamera zrcadlově pod hladinou, směr a „nahoru“ zrcadlené přes rovinu y = h
            var t = main.transform;
            Vector3 p = t.position; p.y = 2f * h - p.y;
            Vector3 f = t.forward; f.y = -f.y;
            Vector3 u = t.up; u.y = -u.y;
            refl.transform.SetPositionAndRotation(p, Quaternion.LookRotation(f, u));
            refl.fieldOfView = main.fieldOfView;
            refl.aspect = main.aspect;
            refl.ResetProjectionMatrix();
            // šikmá blízká rovina = hladina (kousek pod ní, aby se neořízly břehy)
            var w2c = refl.worldToCameraMatrix;
            Vector3 cp = w2c.MultiplyPoint(new Vector3(0f, h - 0.05f, 0f));
            Vector3 cn = w2c.MultiplyVector(Vector3.up).normalized;
            refl.projectionMatrix = refl.CalculateObliqueMatrix(new Vector4(cn.x, cn.y, cn.z, -Vector3.Dot(cp, cn)));
            Shader.SetGlobalTexture(ReflTex, rt);
            Rendered++;
        }

        void Setup()
        {
            int w = Mathf.Max(64, Screen.width / 2), hgt = Mathf.Max(64, Screen.height / 2);
            if (rt == null || rt.width != w || rt.height != hgt)
            {
                if (rt != null) { rt.Release(); Destroy(rt); }
                rt = new RenderTexture(w, hgt, 24, RenderTextureFormat.DefaultHDR) { name = "WaterReflection", useMipMap = false };
                rt.Create();
                if (refl != null) refl.targetTexture = rt;
            }
            if (refl != null) return;
            var go = new GameObject("WaterReflectionCam");
            go.transform.SetParent(transform.root.parent, false);
            refl = go.AddComponent<Camera>();
            refl.CopyFrom(main);
            refl.targetTexture = rt;
            refl.depth = main.depth - 1;       // kreslí se před hlavní kamerou
            refl.farClipPlane = 160f;          // vzdálené kopce se v drobném vlnění stejně ztratí
            refl.cullingMask = main.cullingMask & ~(1 << 4) & ~(1 << GfxQuality.DecorSmall) & ~(1 << 5);   // bez vody, drobností a UI
            refl.useOcclusionCulling = false;
            refl.allowMSAA = false; refl.allowHDR = true;
            var d = go.AddComponent<UniversalAdditionalCameraData>();
            d.renderShadows = false;
            d.requiresDepthTexture = false; d.requiresColorTexture = false;
            d.renderPostProcessing = false;
            d.antialiasing = AntialiasingMode.None;
        }

        void OnDestroy()
        {
            Shader.SetGlobalFloat(ReflOn, 0f);
            if (refl != null) Destroy(refl.gameObject);
            if (rt != null) { rt.Release(); Destroy(rt); }
            if (inst == this) inst = null;
        }
    }
}
