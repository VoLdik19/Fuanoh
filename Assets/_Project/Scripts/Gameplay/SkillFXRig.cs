using System.Collections.Generic;
using UnityEngine;

namespace M2
{
    /// <summary>
    /// v0.16.0: efekty na postavě – stopa čepele při dovednostech a viditelné aktivní buffy
    /// (záře meče, aura berserku, svatozář požehnání, štít odrazu, runy krunýře…). Vidí je i ostatní hráči (PlayerStateMsg.buffs).
    /// </summary>
    public partial class HumanoidRig
    {
        /// <summary>Pořadí bitů v masce buffů (síť i místní hráč).</summary>
        public static readonly SkillId[] BuffBits =
        {
            SkillId.SwordAura, SkillId.Berserk, SkillId.Blessing, SkillId.Reflect, SkillId.DragonAid, SkillId.EnchantedBlade,
            SkillId.Fear, SkillId.EnchantedArmor, SkillId.StrongBody, SkillId.Swiftness, SkillId.AttackUp, SkillId.FeatherWalk, SkillId.DarkProtection
        };

        public int buffMask;
        readonly Dictionary<int, List<SkillFX.Piece>> auraPieces = new Dictionary<int, List<SkillFX.Piece>>();
        readonly Dictionary<int, List<Transform>> auraSolids = new Dictionary<int, List<Transform>>();
        readonly float[] auraEmit = new float[16];
        bool auraVisible = true;
        Vector3 lastAuraPos;

        public void SetBuffFx(int mask)
        {
            if (!Application.isPlaying || mask == buffMask) return;
            for (int i = 0; i < BuffBits.Length; i++)
            {
                bool on = (mask & (1 << i)) != 0, was = (buffMask & (1 << i)) != 0;
                if (on && !was) AuraOn(i);
                else if (!on && was) AuraOff(i);
            }
            buffMask = mask;
        }

        Color BuffColor(int bit) { var c = DB.Skills[(int)BuffBits[bit]].color; c.a = 1f; return c; }

        SkillFX.Piece AddPiece(int bit, string name, int kind, Color c)
        {
            var p = SkillFX.Persist("aura_" + name, kind, c);
            if (!auraPieces.TryGetValue(bit, out var l)) auraPieces[bit] = l = new List<SkillFX.Piece>();
            l.Add(p);
            return p;
        }

        void AuraOn(int bit)
        {
            var c = BuffColor(bit);
            switch (BuffBits[bit])
            {
                case SkillId.SwordAura: case SkillId.EnchantedBlade: case SkillId.AttackUp:
                    AddPiece(bit, "blade", 4, c); AddPiece(bit, "blade_core", 4, Color.Lerp(c, Color.white, 0.6f)); AddPiece(bit, "hand", 0, c); break;
                case SkillId.Berserk: AddPiece(bit, "ground", 5, c); break;
                case SkillId.Blessing: AddPiece(bit, "halo", 6, Color.Lerp(c, Color.white, 0.3f)); AddPiece(bit, "halo_glow", 0, c); break;
                case SkillId.Reflect: AddPiece(bit, "shield", 2, c); break;
                case SkillId.DarkProtection: AddPiece(bit, "shield", 2, c); AddPiece(bit, "ground", 5, new Color(c.r * 0.6f, c.g * 0.6f, c.b * 0.6f, 1f)); break;
                case SkillId.DragonAid: AddPiece(bit, "eye1", 0, c); AddPiece(bit, "eye2", 0, c); break;
                case SkillId.Fear: AddPiece(bit, "ground", 1, new Color(c.r, c.g, c.b, 0.7f)); break;
                case SkillId.EnchantedArmor: AddPiece(bit, "band", 3, c); AddPiece(bit, "band2", 3, c); break;
                case SkillId.StrongBody:
                {
                    AddPiece(bit, "ground", 6, c);
                    var l = new List<Transform>();
                    var mat = Res.Emissive(Color.Lerp(c, new Color(0.45f, 0.35f, 0.2f), 0.4f), 1.3f);
                    for (int i = 0; i < 3; i++)
                    {
                        var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
                        Object.Destroy(g.GetComponent<Collider>());
                        g.name = "fx_shard";
                        g.GetComponent<MeshRenderer>().sharedMaterial = mat;
                        g.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                        g.transform.localScale = new Vector3(0.12f, 0.18f, 0.09f);
                        l.Add(g.transform);
                    }
                    auraSolids[bit] = l;
                    break;
                }
                case SkillId.Swiftness: case SkillId.FeatherWalk: AddPiece(bit, "feet", 6, c); AddPiece(bit, "feet2", 6, c); break;
            }
        }

        void AuraOff(int bit)
        {
            if (auraPieces.TryGetValue(bit, out var l)) { foreach (var p in l) if (p != null) Object.Destroy(p.gameObject); auraPieces.Remove(bit); }
            if (auraSolids.TryGetValue(bit, out var s)) { foreach (var t in s) if (t != null) Object.Destroy(t.gameObject); auraSolids.Remove(bit); }
        }

        void OnDestroy()
        {
            for (int i = 0; i < BuffBits.Length; i++) AuraOff(i);
            if (trailGo != null) Object.Destroy(trailGo);
            if (trailGoL != null) Object.Destroy(trailGoL);
        }

        // ------------------------------------------------------------------ každý snímek
        void UpdateSkillFx(float dt)
        {
            UpdateTrails(dt);
            if (buffMask == 0) return;
            bool vis = !ghost && !reduced && !dead && gameObject.activeInHierarchy;
            if (vis != auraVisible)
            {
                auraVisible = vis;
                foreach (var l in auraPieces.Values) foreach (var p in l) if (p != null) p.gameObject.SetActive(vis);
                foreach (var l in auraSolids.Values) foreach (var t in l) if (t != null) t.gameObject.SetActive(vis);
            }
            if (!vis) return;
            float time = Time.time;
            Vector3 pos = transform.position, up = Vector3.up;
            Vector3 headP = head != null ? head.position : pos + up * 1.7f;
            float speed = dt > 0f ? (pos - lastAuraPos).magnitude / dt : 0f;
            lastAuraPos = pos;
            var cam = SkillFX.Cam;

            for (int bit = 0; bit < BuffBits.Length; bit++)
            {
                if ((buffMask & (1 << bit)) == 0) continue;
                var c = BuffColor(bit);
                auraPieces.TryGetValue(bit, out var ps);
                float pulse = 0.75f + Mathf.Sin(time * 3.1f + bit) * 0.25f;
                switch (BuffBits[bit])
                {
                    case SkillId.SwordAura: case SkillId.EnchantedBlade: case SkillId.AttackUp:
                    {
                        // záře podél čepele (u zbraní bez čepele – vějíř, zvon – kolem ruky)
                        bool blade = BladeSeg(false, out var tip, out var hilt);
                        Vector3 hand = weaponHolder != null ? weaponHolder.position : pos + up;
                        if (!blade) { hilt = hand; tip = hand + (weaponHolder != null ? weaponHolder.forward : up) * 0.35f; }
                        var ext = (tip - hilt) * 0.08f;
                        Beam(ps[0], hilt - ext, tip + ext, 0.22f, 0.85f * pulse);
                        Beam(ps[1], hilt, tip, 0.07f, 0.9f);
                        ps[2].transform.position = hand; ps[2].transform.rotation = cam != null ? cam.transform.rotation : Quaternion.identity;
                        ps[2].transform.localScale = Vector3.one * 0.35f * pulse; ps[2].Set(0.7f);
                        if (Emit(bit, BuffBits[bit] == SkillId.EnchantedBlade ? 0.12f : 0.09f, dt))
                        {
                            var at = Vector3.Lerp(hilt, tip, Random.value);
                            if (BuffBits[bit] == SkillId.EnchantedBlade) SkillFX.Sparks(at, c, 1, 0.4f, 0.7f, Vector3.down, 0.3f, 5f, 0.04f);   // krvavé kapky z čepele
                            else if (BuffBits[bit] == SkillId.AttackUp) SkillFX.Motes(at, c, 1, 0.05f, 0.6f, 0.6f, null, 0.08f, 0f);          // jiskry stoupají
                            else SkillFX.Motes(at, Color.Lerp(c, Color.white, 0.4f), 1, 0.04f, 0.25f, 0.45f, null, 0.07f, 0f);
                        }
                        break;
                    }
                    case SkillId.Berserk:
                        Ground(ps[0], pos, 1.1f + Mathf.Sin(time * 6f) * 0.08f, 0.55f * pulse, time * 40f);
                        if (Emit(bit, 0.05f, dt))   // rudé plamínky stoupají kolem těla
                        {
                            var a = Random.Range(0f, Mathf.PI * 2f);
                            var at = pos + new Vector3(Mathf.Cos(a) * 0.38f, Random.Range(0.2f, 1.4f), Mathf.Sin(a) * 0.38f);
                            SkillFX.Motes(at, c, 1, 0.05f, 0.9f, 0.55f, null, 0.16f, 1f);
                        }
                        break;
                    case SkillId.Blessing:
                    {
                        var hp = headP + up * 0.38f;
                        ps[0].transform.position = hp; ps[0].transform.rotation = Quaternion.Euler(90f, time * 30f, 0f);
                        ps[0].transform.localScale = new Vector3(0.55f, 0.55f, 1f); ps[0].Set(1f);
                        ps[1].transform.position = hp; ps[1].transform.rotation = cam != null ? cam.transform.rotation : Quaternion.identity;
                        ps[1].transform.localScale = Vector3.one * 0.75f; ps[1].Set(0.5f * pulse);
                        if (Emit(bit, 0.25f, dt)) SkillFX.Sparks(pos + up * 2.3f + new Vector3(Random.Range(-0.5f, 0.5f), 0f, Random.Range(-0.5f, 0.5f)), c, 1, 0.3f, 1.6f, Vector3.down, 0.3f, 0.3f, 0.05f);   // pomalu padající světélka
                        break;
                    }
                    case SkillId.Reflect: case SkillId.DarkProtection:
                    {
                        ps[0].transform.position = pos + up * 1.0f;
                        ps[0].transform.rotation = Quaternion.Euler(0, time * 20f, 0);
                        ps[0].transform.localScale = Vector3.one * 2.1f * (1f + Mathf.Sin(time * 2f) * 0.02f);
                        ps[0].Set(BuffBits[bit] == SkillId.Reflect ? 0.35f * pulse : 0.45f * pulse);
                        if (ps.Count > 1) Ground(ps[1], pos, 1.0f, 0.4f, 0f);
                        if (BuffBits[bit] == SkillId.DarkProtection && Emit(bit, 0.3f, dt))
                            SkillFX.Smoke(pos + up * 0.2f, new Color(0.08f, 0.05f, 0.12f, 0.45f), 1, 0.6f, 0.7f, 1.2f, 0.5f);
                        break;
                    }
                    case SkillId.DragonAid:
                        for (int i = 0; i < 2; i++)
                        {
                            float a = time * 2.2f + i * Mathf.PI;
                            ps[i].transform.position = headP + new Vector3(Mathf.Cos(a) * 0.42f, 0.12f + Mathf.Sin(a * 2f) * 0.05f, Mathf.Sin(a) * 0.42f);
                            ps[i].transform.rotation = cam != null ? cam.transform.rotation : Quaternion.identity;
                            ps[i].transform.localScale = Vector3.one * 0.28f * pulse; ps[i].Set(1f);
                        }
                        if (Emit(bit, 0.15f, dt)) SkillFX.Motes(ps[Random.Range(0, 2)].transform.position, c, 1, 0.02f, -0.1f, 0.35f, null, 0.07f, 0f);
                        break;
                    case SkillId.Fear:
                        Ground(ps[0], pos, 1.5f, 0.5f * pulse, -time * 25f);
                        if (Emit(bit, 0.12f, dt))   // temný opar u nohou
                        {
                            var a = Random.Range(0f, Mathf.PI * 2f);
                            SkillFX.Smoke(pos + new Vector3(Mathf.Cos(a), 0.15f, Mathf.Sin(a)) * 0.8f, new Color(0.06f, 0.04f, 0.08f, 0.5f), 1, 0.1f, 0.9f, 1.4f, 0.4f);
                        }
                        break;
                    case SkillId.EnchantedArmor:
                        for (int i = 0; i < 2; i++)
                        {
                            ps[i].transform.position = pos + up * (i == 0 ? 0.95f : 1.4f);
                            ps[i].transform.rotation = Quaternion.Euler(0, time * (i == 0 ? 60f : -45f), 0);
                            ps[i].transform.localScale = new Vector3(1.3f, 0.18f, 1.3f);
                            ps[i].Set(0.95f * pulse);
                        }
                        break;
                    case SkillId.StrongBody:
                    {
                        Ground(ps[0], pos, 0.9f, 0.8f * pulse, 0f);
                        if (auraSolids.TryGetValue(bit, out var sh))
                            for (int i = 0; i < sh.Count; i++)
                            {
                                float a = time * 1.6f + i * 2.094f;
                                sh[i].position = pos + new Vector3(Mathf.Cos(a) * 0.62f, 0.75f + Mathf.Sin(time * 2f + i) * 0.1f, Mathf.Sin(a) * 0.62f);
                                sh[i].rotation = Quaternion.Euler(time * 70f + i * 40f, time * 90f, i * 30f);
                            }
                        break;
                    }
                    case SkillId.Swiftness: case SkillId.FeatherWalk:
                    {
                        // větrné kroužky u kotníků, při běhu proudy vzduchu za postavou
                        for (int i = 0; i < 2; i++)
                        {
                            ps[i].transform.position = pos + up * (i == 0 ? 0.12f : 0.32f);
                            ps[i].transform.rotation = Quaternion.Euler(90f, time * (i == 0 ? 200f : -160f), 0f);
                            float r = i == 0 ? 0.75f : 0.6f;
                            ps[i].transform.localScale = new Vector3(r, r, 1f);
                            ps[i].Set(0.9f);
                        }
                        bool feather = BuffBits[bit] == SkillId.FeatherWalk;
                        if (speed > 1f && Emit(bit, 0.06f, dt))
                            SkillFX.Sparks(pos + up * Random.Range(0.2f, 1.2f) + Random.insideUnitSphere * 0.25f, c, 1, 3f, 0.3f, -transform.forward, 0.2f, 0f, 0.035f);
                        if (feather && Emit(bit + 1, 0.35f, dt))   // pírka se snášejí k zemi
                            SkillFX.Sparks(pos + up * 1.2f + Random.insideUnitSphere * 0.4f, new Color(1f, 1f, 1f, 0.8f), 1, 0.3f, 1.4f, Vector3.down, 1f, 0.4f, 0.05f);
                        break;
                    }
                }
            }
        }

        bool Emit(int slot, float every, float dt)
        {
            slot &= 15;
            auraEmit[slot] -= dt;
            if (auraEmit[slot] > 0f) return false;
            auraEmit[slot] += every * Random.Range(0.7f, 1.3f);
            if (auraEmit[slot] < 0f) auraEmit[slot] = every;
            return true;
        }

        static void Ground(SkillFX.Piece p, Vector3 pos, float radius, float alpha, float rot)
        {
            p.transform.position = WorldMap.GroundAt(pos) + Vector3.up * 0.05f;
            p.transform.rotation = Quaternion.Euler(90f, rot, 0f);
            p.transform.localScale = new Vector3(radius * 2f, radius * 2f, 1f);
            p.Set(alpha);
        }

        static void Beam(SkillFX.Piece p, Vector3 a, Vector3 b, float width, float alpha)
        {
            var d = b - a; float len = d.magnitude;
            if (len < 1e-3f) { p.Set(0f); return; }
            var dn = d / len;
            var cf = SkillFX.Cam != null ? SkillFX.Cam.transform.forward : Vector3.forward;
            var f = cf - dn * Vector3.Dot(cf, dn);
            if (f.sqrMagnitude < 1e-6f) f = Vector3.Cross(dn, Vector3.up);
            f.Normalize();
            p.transform.position = (a + b) * 0.5f;
            p.transform.rotation = Quaternion.LookRotation(f, Vector3.Cross(f, dn));
            p.transform.localScale = new Vector3(len, width, 1f);
            p.Set(alpha);
        }

        // ------------------------------------------------------------------ stopa čepele
        const int TrailN = 14;
        const float TrailLife = 0.16f;
        GameObject trailGo, trailGoL;
        Mesh trailMesh, trailMeshL;
        readonly Vector3[] trTip = new Vector3[TrailN], trHilt = new Vector3[TrailN], trTipL = new Vector3[TrailN], trHiltL = new Vector3[TrailN];
        readonly float[] trT = new float[TrailN], trTL = new float[TrailN];
        int trCount, trCountL;
        MaterialPropertyBlock trailMpb;

        /// <summary>v0.17.0 (G1): barva stopy běžných úderů (barva zbraně; nastaví ji vybavení).</summary>
        public Color BasicTrailColor = new Color(0.85f, 0.9f, 1f);
        /// <summary>v0.25.0 (G2): povolání (barva záře zbraně) a stupeň + nasazené zbraně (od +9 výrazná stopa v barvě povolání).</summary>
        public int auraJob = -1, weaponPlusCur;

        void UpdateTrails(float dt)
        {
            bool skill = PlayingSkill && SkillFX.MeleeSkill(CurrentSkill);
            // v0.17.0 (G1): slabší stopa i u běžné série úderů (jen během švihu; bez kouzla, luku, kováře a úderu dlaní)
            bool basic = !skill && attackT >= 0.3f && attackT <= 0.85f && attackKind < SkillKind
                && attackKind != 5 && attackKind != 6 && attackKind != 10 && attackKind != 15;
            bool on = (skill || basic) && !reduced && !ghost;
            var c = skill ? DB.Skills[Mathf.Clamp((int)CurrentSkill, 0, DB.Skills.Length - 1)].color
                : weaponPlusCur >= 9 ? Color.Lerp(ItemSparkle.JobAura(auraJob), Color.white, 0.15f) * 1.1f
                : Color.Lerp(BasicTrailColor, Color.white, 0.5f) * 0.6f;
            Trail(false, on, c, ref trailGo, ref trailMesh, trTip, trHilt, trT, ref trCount);
            Trail(true, on && offhandObj != null, c, ref trailGoL, ref trailMeshL, trTipL, trHiltL, trTL, ref trCountL);
        }

        void Trail(bool left, bool on, Color c, ref GameObject go, ref Mesh mesh, Vector3[] tips, Vector3[] hilts, float[] times, ref int count)
        {
            float now = Time.time;
            // staré vzorky odpadnou
            int keep = 0;
            for (int i = 0; i < count; i++) if (now - times[i] < TrailLife) { tips[keep] = tips[i]; hilts[keep] = hilts[i]; times[keep] = times[i]; keep++; }
            count = keep;
            if (on && BladeSeg(left, out var tip, out var hilt))
            {
                if (count == TrailN) { System.Array.Copy(tips, 1, tips, 0, TrailN - 1); System.Array.Copy(hilts, 1, hilts, 0, TrailN - 1); System.Array.Copy(times, 1, times, 0, TrailN - 1); count--; }
                // stopa začíná v polovině čepele a končí kousek za hrotem
                tips[count] = tip + (tip - hilt) * 0.06f; hilts[count] = Vector3.Lerp(hilt, tip, 0.35f); times[count] = now; count++;
            }
            if (count < 2) { if (go != null && go.activeSelf) go.SetActive(false); return; }
            if (go == null)
            {
                go = new GameObject("fx_trail");
                mesh = new Mesh { name = "fx_trail" };
                mesh.MarkDynamic();
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = SkillFX.TrailMat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            if (!go.activeSelf) go.SetActive(true);
            if (on)
            {
                if (trailMpb == null) trailMpb = new MaterialPropertyBlock();
                c.a = 1f;
                trailMpb.SetColor("_Color", Color.Lerp(c, Color.white, 0.25f) * 1.3f);
                trailMpb.SetFloat("_Reveal", -1f);
                go.GetComponent<MeshRenderer>().SetPropertyBlock(trailMpb);
            }
            var v = new Vector3[count * 2]; var uv = new Vector2[count * 2]; var col = new Color[count * 2];
            var tri = new int[(count - 1) * 6];
            for (int i = 0; i < count; i++)
            {
                float age = Mathf.Clamp01((now - times[i]) / TrailLife);
                v[i * 2] = hilts[i]; v[i * 2 + 1] = tips[i];
                uv[i * 2] = new Vector2(age, 0f); uv[i * 2 + 1] = new Vector2(age, 1f);
                var a = new Color(1f, 1f, 1f, (1f - age) * (1f - age));
                col[i * 2] = a; col[i * 2 + 1] = a;
            }
            for (int i = 0; i < count - 1; i++)
            {
                int a = i * 2, t = i * 6;
                tri[t] = a; tri[t + 1] = a + 1; tri[t + 2] = a + 2; tri[t + 3] = a + 1; tri[t + 4] = a + 3; tri[t + 5] = a + 2;
            }
            mesh.Clear();
            mesh.vertices = v; mesh.uv = uv; mesh.colors = col; mesh.triangles = tri;
            mesh.RecalculateBounds();
        }
    }
}
