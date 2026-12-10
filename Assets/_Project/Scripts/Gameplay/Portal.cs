using System.Collections.Generic;
using UnityEngine;

namespace M2
{
    /// <summary>
    /// Kamenná brána s modrým vírem. Když do ní lokální hráč vejde, přenese ho na cílovou mapu
    /// (pár metrů před tamní portál, směrem k vesnici). Každý klient teleportuje jen svého hráče.
    /// </summary>
    public class Portal : MonoBehaviour
    {
        public static readonly List<Portal> All = new List<Portal>();
        static float nextUse;

        public Vector3 destination;
        public string label;
        /// <summary>Schodiště v chrámu: přesně na cíl (ne 6 m před tamní portál), vlastní hláška a podmínka vstupu.</summary>
        public bool exactDest;
        public string arriveText;
        public System.Func<LocalPlayer, bool> canUse;
        Transform swirl;
        float radius = 2.4f;

        /// <summary>Barva víru (null = modrá; rudá u schodišť v chrámu).</summary>
        Color? tint;

        public static Portal Create(Transform parent, Vector3 pos, Vector3 dest, string label, Color? tint = null)
        {
            pos = WorldMap.GroundAt(pos);
            var go = new GameObject("Portal " + label);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            // natočit čelem k vesnici své mapy
            var m = WorldMap.At(pos);
            Vector3 toTown = m.townSpawn - pos; toTown.y = 0;
            if (toTown.sqrMagnitude > 0.01f) go.transform.rotation = Quaternion.LookRotation(toTown);
            var p = go.AddComponent<Portal>();
            p.destination = dest;
            p.label = label;
            p.tint = tint;
            p.BuildVisual();
            All.Add(p);
            return p;
        }

        void OnDestroy() { All.Remove(this); }


        Color C(float r, float g, float b) => tint.HasValue ? Color.Lerp(tint.Value, Color.white, Mathf.Max(0f, (r + g + b) / 3f - 0.6f)) : new Color(r, g, b);

        void BuildVisual()
        {
            var t = transform;
            Color stone = new Color(0.5f, 0.47f, 0.44f), dark = new Color(0.3f, 0.28f, 0.27f);
            // podstavec se schody
            Res.Prim(PrimitiveType.Cylinder, t, new Vector3(0, 0.1f, 0), new Vector3(7f, 0.2f, 7f), dark);
            Res.Prim(PrimitiveType.Cylinder, t, new Vector3(0, 0.3f, 0), new Vector3(5.6f, 0.2f, 5.6f), stone);
            // dva sloupy a překlad
            for (int s = -1; s <= 1; s += 2)
            {
                Res.Prim(PrimitiveType.Cube, t, new Vector3(2.4f * s, 2.6f, 0), new Vector3(0.8f, 4.6f, 0.8f), stone, true);
                Res.Prim(PrimitiveType.Cube, t, new Vector3(2.4f * s, 0.6f, 0), new Vector3(1.1f, 0.5f, 1.1f), dark);
                Res.Prim(PrimitiveType.Sphere, t, new Vector3(2.4f * s, 5.3f, 0), Vector3.one * 0.5f, Res.Emissive(C(0.4f, 0.8f, 1f), 2.5f));
            }
            Res.Prim(PrimitiveType.Cube, t, new Vector3(0, 5f, 0), new Vector3(6.2f, 0.6f, 1f), dark);
            Res.MeshObj("roof", Res.Roof(), t, new Vector3(0, 5.25f, 0), new Vector3(7.2f, 1.1f, 1.8f), Res.Lit(new Color(0.25f, 0.3f, 0.4f), 0.3f));
            // vír (svislý disk)
            swirl = new GameObject("swirl").transform;
            swirl.SetParent(t, false);
            swirl.localPosition = new Vector3(0, 2.6f, 0);
            var disc = Res.Prim(PrimitiveType.Cylinder, swirl, Vector3.zero, new Vector3(3.8f, 0.04f, 4.2f), Res.Transparent(new Color(C(0.35f, 0.7f, 1f).r, C(0.35f, 0.7f, 1f).g, C(0.35f, 0.7f, 1f).b, 0.55f)));
            disc.transform.localRotation = Quaternion.Euler(90f, 0, 0);
            var core = Res.Prim(PrimitiveType.Cylinder, swirl, new Vector3(0, 0, 0.03f), new Vector3(1.6f, 0.05f, 1.6f), Res.Emissive(C(0.6f, 0.9f, 1f), 2f));
            core.transform.localRotation = Quaternion.Euler(90f, 0, 0);
            for (int i = 0; i < 6; i++)
            {
                float a = i * 60f * Mathf.Deg2Rad;
                var arm = Res.Prim(PrimitiveType.Cube, swirl, new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0.05f) * 1.0f, new Vector3(0.18f, 1.2f, 0.02f), Res.Emissive(C(0.7f, 0.95f, 1f), 1.5f));
                arm.transform.localRotation = Quaternion.Euler(0, 0, i * 60f + 30f);
            }
            var lg = new GameObject("light");
            lg.transform.SetParent(t, false);
            lg.transform.localPosition = new Vector3(0, 2.6f, 1f);
            var l = lg.AddComponent<Light>();
            l.type = LightType.Point; l.color = C(0.5f, 0.8f, 1f); l.range = 12f; l.intensity = 2.5f; l.shadows = LightShadows.None;
        }

        void Update()
        {
            if (swirl != null) swirl.localRotation = Quaternion.Euler(0, 0, Time.time * 90f);
            var w = World.I;
            if (w == null || w.local == null || w.local.IsDead || Time.time < nextUse) return;
            Vector3 d = w.local.transform.position - transform.position; d.y = 0;
            if (d.magnitude > radius) return;
            nextUse = Time.time + 2f;
            if (canUse != null && !canUse(w.local)) { nextUse = Time.time + 4f; return; }
            Use(w.local);
        }

        public void Use(LocalPlayer p)
        {
            if (exactDest)
            {
                p.TeleportTo(destination, 0f);
                FX.Ring(p.transform.position, 4f, new Color(1f, 0.4f, 0.3f));
                Sfx.Play(SfxId.Teleport);
                p.ch.Msg(arriveText ?? label, new Color(1f, 0.65f, 0.5f));
                Net.I?.SendPlayerState(p, true);
                return;
            }
            var dm = WorldMap.At(destination);
            Vector3 dir = dm.townSpawn - destination; dir.y = 0;
            dir = dir.sqrMagnitude > 0.01f ? dir.normalized : Vector3.forward;
            p.TeleportTo(destination + dir * 6f, Quaternion.LookRotation(dir).eulerAngles.y);
            FX.Ring(p.transform.position, 4f, new Color(0.4f, 0.8f, 1f));
            Sfx.Play(SfxId.Teleport);
            p.ch.Msg(Loc.T("Vstoupil jsi na mapu: ") + dm.mapName, new Color(0.6f, 0.9f, 1f));
            Net.I?.SendPlayerState(p, true);
        }
    }
}
