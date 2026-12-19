using System.Collections.Generic;
using UnityEngine;

namespace M2
{
    /// <summary>
    /// v0.26.0 (G3): smrt podle druhu. Golem se rozpadne na balvany, lidé pustí zbraň (zvířata padají na bok a opice na záda už v rigu),
    /// a po chvíli se tělo rozplyne v prach místo propadnutí do země. Jen vizuální – na serveru i u klientů stejné.
    /// </summary>
    public class DeathFX : MonoBehaviour
    {
        public const float DustAt = 3f, DustDur = 0.9f;
        class Piece { public Transform t; public Vector3 v, spin; public float rest; public bool landed; public Vector3 baseScale; }
        readonly List<Piece> pieces = new List<Piece>();
        readonly List<Piece> dust = new List<Piece>();
        Monster m;
        float t;
        bool crumbled, dusted;
        Vector3 rootScale;
        Color dustColor;
        public bool Crumbled => crumbled;
        public int PieceCount => pieces.Count;

        public void Init(Monster mon)
        {
            m = mon;
            rootScale = transform.localScale;
            dustColor = Color.Lerp(mon.def.color, new Color(0.55f, 0.5f, 0.42f), 0.6f);
            if (mon.rig is HumanoidRig h)
            {
                var w = h.DetachWeapon();
                if (w != null)
                    pieces.Add(new Piece { t = w, v = transform.right * Random.Range(-1.2f, 1.2f) + transform.forward * 0.6f + Vector3.up * 1.5f,
                        spin = new Vector3(Random.Range(200f, 360f), Random.Range(-90f, 90f), Random.Range(-120f, 120f)), rest = 0.04f, baseScale = w.localScale });
            }
        }

        void Crumble()
        {
            crumbled = true;
            float s = m.def.scale;
            var col = m.def.color * 0.8f; col.a = 1f;
            var mat = Res.Lit(col, 0.05f);
            HideBody();
            Vector3 c = transform.position;
            int n = 8;
            for (int i = 0; i < n; i++)
            {
                float size = Random.Range(0.28f, 0.55f) * s;
                var g = Res.Prim(i % 3 == 0 ? PrimitiveType.Cube : PrimitiveType.Sphere, null, Vector3.zero, new Vector3(size, size * Random.Range(0.7f, 1f), size * Random.Range(0.8f, 1.1f)), mat);
                g.transform.position = c + new Vector3(Random.Range(-0.4f, 0.4f) * s, Random.Range(0.5f, 1.9f) * s, Random.Range(-0.4f, 0.4f) * s);
                g.transform.rotation = Random.rotation;
                var dir = g.transform.position - c; dir.y = 0;
                pieces.Add(new Piece { t = g.transform, v = dir.normalized * Random.Range(1.2f, 3f) + Vector3.up * Random.Range(1f, 3f), spin = Random.insideUnitSphere * 300f, rest = size * 0.4f, baseScale = g.transform.localScale });
            }
            Sfx.Play(SfxId.MetinBreak, 0.5f, c);
            SpawnDust(10, 1.2f);
        }

        Renderer[] body;
        void HideBody() { if (body == null) body = GetComponentsInChildren<Renderer>(true); }

        void SpawnDust(int n, float h)
        {
            var mat = Res.Lit(dustColor, 0f);
            float s = m.def.scale;
            for (int i = 0; i < n; i++)
            {
                float size = Random.Range(0.18f, 0.34f) * s;
                var g = Res.Prim(PrimitiveType.Sphere, null, Vector3.zero, Vector3.one * size, mat);
                g.transform.position = transform.position + new Vector3(Random.Range(-0.6f, 0.6f) * s, Random.Range(0.1f, h) * s, Random.Range(-0.6f, 0.6f) * s);
                dust.Add(new Piece { t = g.transform, v = new Vector3(Random.Range(-0.4f, 0.4f), Random.Range(0.4f, 1f), Random.Range(-0.4f, 0.4f)), rest = 0f, baseScale = g.transform.localScale });
            }
        }

        void Update()
        {
            float dt = Time.deltaTime;
            t += dt;
            if (!crumbled && m != null && m.def.model == ModelKind.Golem && t > 0.25f) Crumble();
            if (body != null) foreach (var r in body) if (r != null) r.enabled = false;   // LOD rigu by je jinak znovu zapnul
            // padající kusy (zbraň, balvany) s gravitací, dopadnou na zem
            foreach (var p in pieces)
            {
                if (p.t == null || p.landed) continue;
                p.v.y -= 14f * dt;
                p.t.position += p.v * dt;
                p.t.Rotate(p.spin * dt, Space.World);
                float gy = WorldMap.HeightAt(p.t.position.x, p.t.position.z) + p.rest;
                if (p.t.position.y <= gy)
                {
                    var pos = p.t.position; pos.y = gy; p.t.position = pos;
                    if (p.v.y < -2.5f) { p.v = new Vector3(p.v.x * 0.4f, -p.v.y * 0.3f, p.v.z * 0.4f); p.spin *= 0.4f; }
                    else { p.landed = true; var e = p.t.eulerAngles; if (p.rest < 0.1f) p.t.rotation = Quaternion.Euler(90f, e.y, 0f); }
                }
            }
            // rozplynutí: oblak prachu, tělo i kusy se zmenší do ztracena
            if (t >= DustAt)
            {
                if (!dusted) { dusted = true; SpawnDust(crumbled ? 8 : 14, crumbled ? 0.6f : 1.6f); }
                float k = Mathf.Clamp01((t - DustAt) / DustDur);
                float sc = 1f - k * k;
                transform.localScale = rootScale * Mathf.Max(0.001f, sc);
                foreach (var p in pieces) if (p.t != null) p.t.localScale = p.baseScale * Mathf.Max(0.001f, sc);
                if (k >= 1f && !crumbled) HideBody();
            }
            for (int i = dust.Count - 1; i >= 0; i--)
            {
                var p = dust[i];
                p.rest += dt;
                float life = Mathf.Clamp01(p.rest / 1.4f);
                p.t.position += p.v * dt;
                p.v *= 1f - dt * 0.8f;
                p.t.localScale = p.baseScale * (1f + life * 1.5f) * (1f - life);
                if (life >= 1f) { Destroy(p.t.gameObject); dust.RemoveAt(i); }
            }
        }

        void OnDestroy()
        {
            foreach (var p in pieces) if (p.t != null) Destroy(p.t.gameObject);
            foreach (var p in dust) if (p.t != null) Destroy(p.t.gameObject);
        }
    }
}
