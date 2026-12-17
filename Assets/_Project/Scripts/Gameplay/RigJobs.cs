using System.Collections.Generic;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using UnityEngine;
using UnityEngine.Jobs;

namespace M2
{
    /// <summary>
    /// v0.17.0 (O2): kosti čtyřnohých zvířat a opic (většina monster) počítá Burst job ve více vláknech.
    /// Rig v LateUpdate jen posune časovače a zapíše vstupy (fáze chůze, útok, zásah, smrt); póza se dopočítá najednou
    /// pro všechna monstra, která v tomto snímku animovala (spící a vzdálená se přeskočí). Monstra jsou samostatné kořeny
    /// scény, aby je Unity mohl rozdělit mezi vlákna (kosti pod jedním kořenem počítá jedno vlákno).
    /// </summary>
    [DefaultExecutionOrder(10000)]
    public class RigJobs : MonoBehaviour
    {
        public static bool Enabled = true;
        public static int RigsAnimated, Bones;

        public enum Kind : byte { QRoot, QLegA, QLegB, QTail, QHead, QBody, ABody, ALegL, ALegR, AArmL, AArmR,
            // v0.23.0: nová zvířata (Tools/blender/mobs/beasts.py) – posun a náklon těla, krk, hlava, čelist, ocas, dvoudílné nohy (p = index nohy)
            BMove, BBody, BNeck, BHead, BJaw, BTail, BLeg, BShin }

        /// <summary>Styl útoku zvířete: 0 = kousnutí s výpadem (pes, vlk), 1 = kanec (náraz a nabrání kly), 2 = medvěd (tlapa, na zadní a dopad), 3 = tygr (skok).</summary>
        public enum Style : byte { Bite, Charge, Bear, Pounce }

        public struct Bone { public int rig; public Kind kind; public float p; }
        public struct In { public float walk, move, attack, hit, deadT, seed; public byte dead, active, style, akind, side; }

        static RigJobs inst;
        static readonly List<Transform> boneT = new List<Transform>();
        static readonly List<Bone> boneD = new List<Bone>();
        static In[] ins = new In[64];
        static int[] submitted = new int[64];
        static readonly Stack<int> free = new Stack<int>();
        static int slots;
        static bool dirty;
        static readonly Dictionary<Rig, int> slotOf = new Dictionary<Rig, int>();

        TransformAccessArray taa;
        NativeArray<Bone> nBones;
        NativeArray<In> nIns;

        static void Ensure()
        {
            if (inst == null) inst = new GameObject("RigJobs").AddComponent<RigJobs>();
        }

        static int Slot(Rig r)
        {
            if (slotOf.TryGetValue(r, out int s)) return s;
            s = free.Count > 0 ? free.Pop() : slots++;
            if (s >= ins.Length) { System.Array.Resize(ref ins, ins.Length * 2); System.Array.Resize(ref submitted, submitted.Length * 2); }
            slotOf[r] = s;
            return s;
        }

        /// <summary>Zaregistruje kosti rigu (jednou). bones = (transform, druh, parametr).</summary>
        public static bool Register(Rig r, params (Transform t, Kind k, float p)[] bones)
        {
            if (!Enabled) return false;
            Ensure();
            if (slotOf.ContainsKey(r)) return true;
            foreach (var b in bones) if (b.t == null) return false;
            int s = Slot(r);
            foreach (var b in bones) { boneT.Add(b.t); boneD.Add(new Bone { rig = s, kind = b.k, p = b.p }); }
            ins[s] = default;
            dirty = true;
            return true;
        }

        public static bool Has(Rig r) => slotOf.ContainsKey(r);

        public static void Submit(Rig r, float walk, float move, float attack, float hit, float deadT, bool dead)
        {
            if (!slotOf.TryGetValue(r, out int s)) return;
            ins[s] = new In { walk = walk, move = move, attack = attack, hit = hit, deadT = deadT, dead = (byte)(dead ? 1 : 0) };
            submitted[s] = Time.frameCount;
        }

        /// <summary>v0.23.0: vstupy se stylem útoku (zvířata, opice). akind 2 = silný útok bosse, side = střídání stran.</summary>
        public static void Submit(Rig r, float walk, float move, float attack, float hit, float deadT, bool dead, byte style, int akind, int side, float seed)
        {
            if (!slotOf.TryGetValue(r, out int s)) return;
            ins[s] = new In { walk = walk, move = move, attack = attack, hit = hit, deadT = deadT, dead = (byte)(dead ? 1 : 0), style = style, akind = (byte)akind, side = (byte)(side & 1), seed = seed };
            submitted[s] = Time.frameCount;
        }

        public static void Remove(Rig r)
        {
            if (!slotOf.TryGetValue(r, out int s)) return;
            slotOf.Remove(r);
            for (int i = boneD.Count - 1; i >= 0; i--) if (boneD[i].rig == s) { boneD.RemoveAt(i); boneT.RemoveAt(i); }
            free.Push(s);
            submitted[s] = -1;
            dirty = true;
        }

        void LateUpdate()
        {
            if (boneT.Count == 0) { RigsAnimated = 0; return; }
            if (dirty || !taa.isCreated)
            {
                dirty = false;
                if (taa.isCreated) taa.Dispose();
                if (nBones.IsCreated) nBones.Dispose();
                // zničené kosti (monstrum smazané bez Remove) vynechat
                for (int i = boneT.Count - 1; i >= 0; i--) if (boneT[i] == null) { boneT.RemoveAt(i); boneD.RemoveAt(i); }
                taa = new TransformAccessArray(boneT.ToArray());
                nBones = new NativeArray<Bone>(boneD.ToArray(), Allocator.Persistent);
                Bones = boneT.Count;
            }
            if (!nIns.IsCreated || nIns.Length < ins.Length)
            {
                if (nIns.IsCreated) nIns.Dispose();
                nIns = new NativeArray<In>(ins.Length, Allocator.Persistent);
            }
            int frame = Time.frameCount, n = 0;
            for (int s = 0; s < slots; s++)
            {
                bool on = submitted[s] == frame;
                ins[s].active = (byte)(on ? 1 : 0);
                if (on) n++;
            }
            RigsAnimated = n;
            if (n == 0) return;
            NativeArray<In>.Copy(ins, nIns, ins.Length);
            var job = new AnimJob { bones = nBones, ins = nIns, time = Time.time };
            job.Schedule(taa).Complete();
        }

        void OnDestroy()
        {
            if (taa.isCreated) taa.Dispose();
            if (nBones.IsCreated) nBones.Dispose();
            if (nIns.IsCreated) nIns.Dispose();
            if (inst == this) inst = null;
        }

        static Quaternion RotX(float deg) { float h = deg * 0.0087266462f; return new Quaternion((float)System.Math.Sin(h), 0f, 0f, (float)System.Math.Cos(h)); }
        static Quaternion RotY(float deg) { float h = deg * 0.0087266462f; return new Quaternion(0f, (float)System.Math.Sin(h), 0f, (float)System.Math.Cos(h)); }
        static Quaternion RotZ(float deg) { float h = deg * 0.0087266462f; return new Quaternion(0f, 0f, (float)System.Math.Sin(h), (float)System.Math.Cos(h)); }
        static float Sin(float x) => (float)System.Math.Sin(x);
        static float Clamp01(float x) => x < 0f ? 0f : x > 1f ? 1f : x;
        static float Lerp(float a, float b, float t) => a + (b - a) * Clamp01(t);

        static float SS(float x) { x = Clamp01(x); return x * x * (3f - 2f * x); }
        static float Cos(float x) => (float)System.Math.Cos(x);
        static float Abs(float x) => x < 0f ? -x : x;

        /// <summary>Póza zvířete (přírůstky k chůzi): posun těla, náklon, krk, hlava, čelist, přední/zadní noha a holeň, tlapa vlevo.</summary>
        public struct BP
        {
            public float mz, my, pitch, roll, yaw, neck, neckY, head, headY, headR, jaw, fl, fs, hl, hs, pawL, pawLs;
            public static BP Lerp(in BP a, in BP b, float t)
            {
                t = Clamp01(t);
                BP o;
                o.mz = a.mz + (b.mz - a.mz) * t; o.my = a.my + (b.my - a.my) * t; o.pitch = a.pitch + (b.pitch - a.pitch) * t;
                o.roll = a.roll + (b.roll - a.roll) * t; o.yaw = a.yaw + (b.yaw - a.yaw) * t;
                o.neck = a.neck + (b.neck - a.neck) * t; o.neckY = a.neckY + (b.neckY - a.neckY) * t;
                o.head = a.head + (b.head - a.head) * t; o.headY = a.headY + (b.headY - a.headY) * t; o.headR = a.headR + (b.headR - a.headR) * t;
                o.jaw = a.jaw + (b.jaw - a.jaw) * t;
                o.fl = a.fl + (b.fl - a.fl) * t; o.fs = a.fs + (b.fs - a.fs) * t; o.hl = a.hl + (b.hl - a.hl) * t; o.hs = a.hs + (b.hs - a.hs) * t;
                o.pawL = a.pawL + (b.pawL - a.pawL) * t; o.pawLs = a.pawLs + (b.pawLs - a.pawLs) * t;
                return o;
            }
        }

        static BP K(float mz, float my, float pitch, float neck, float head, float jaw, float fl, float fs, float hl, float hs)
        {
            BP o = default;
            o.mz = mz; o.my = my; o.pitch = pitch; o.neck = neck; o.head = head; o.jaw = jaw; o.fl = fl; o.fs = fs; o.hl = hl; o.hs = hs;
            return o;
        }

        /// <summary>Útok zvířete jako 4 klíčové pózy: nádech (W) → výpad (A) → zásah (B) → návrat. t1..t3 = časy klíčů.</summary>
        static BP Attack(float a, int style, int akind, int side)
        {
            BP W, A, B; float t1, t2, t3; bool shake = false;
            if (style == 0 && akind == 2) style = 3;   // vůdce smečky (boss vlk) skáče jako tygr
            switch (style)
            {
                case 1:   // kanec: hrabe nohou, skloní hlavu, vyrazí a nabere kly vzhůru
                    t1 = 0.4f; t2 = 0.58f; t3 = 0.72f;
                    W = K(-0.12f, -0.02f, 8f, 28f, 10f, 0f, 0f, 10f, -8f, 10f);
                    W.pawL = Sin(a * 40f) * 28f; W.pawLs = 30f;
                    A = K(akind == 2 ? 0.6f : 0.42f, 0f, 6f, 30f, 12f, 4f, -25f, 25f, 32f, 0f);
                    B = K(akind == 2 ? 0.66f : 0.48f, 0.03f, -6f, -32f, -18f, 14f, -5f, 10f, 25f, 0f);
                    break;
                case 2:
                    if (akind == 2)
                    {   // medvěd: vztyčí se na zadní, zařve, obě tlapy dopadnou na zem
                        t1 = 0.42f; t2 = 0.58f; t3 = 0.7f;
                        W = K(-0.08f, 0.08f, -42f, 15f, 25f, 35f, -55f, 60f, 0f, 0f);
                        A = K(-0.05f, 0.1f, -50f, 10f, 30f, 28f, -120f, 30f, 0f, 0f);
                        B = K(0.24f, -0.04f, 6f, 12f, -5f, 10f, 15f, 5f, 8f, 0f);
                    }
                    else
                    {   // medvěd: máchne levou tlapou zprava doleva a kousne
                        t1 = 0.35f; t2 = 0.5f; t3 = 0.64f;
                        W = K(-0.06f, 0.02f, -8f, 4f, 6f, 10f, 0f, 0f, 4f, 0f); W.pawL = -75f; W.pawLs = 70f; W.yaw = 10f; W.headY = 12f;
                        A = K(0.05f, 0.03f, -10f, 2f, 4f, 30f, 0f, 0f, 6f, 0f); A.pawL = -95f; A.pawLs = 40f; A.yaw = 4f;
                        B = K(0.18f, -0.01f, 4f, 10f, 6f, 6f, -5f, 5f, 12f, 0f); B.pawL = 20f; B.pawLs = 10f; B.yaw = -14f; B.headY = -14f; B.roll = -6f;
                    }
                    break;
                case 3:   // tygr (a boss vlk): přikrčení, skok s tlapami napřed, dopad s kousnutím
                    t1 = 0.4f; t2 = 0.55f; t3 = 0.68f;
                    W = K(-0.15f, -0.12f, 6f, 10f, -10f, 10f, 10f, 35f, -25f, 40f);
                    A = K(0.45f, 0.25f, -16f, -8f, 12f, 38f, -80f, 55f, 40f, -5f);
                    B = K(0.62f, 0.02f, 6f, 4f, 0f, 0f, 5f, 10f, 30f, 5f);
                    shake = true;
                    break;
                default:  // pes, vlk: přikrčí se, vyrazí s otevřenou tlamou, chňapne a zatřese hlavou
                    t1 = 0.35f; t2 = 0.5f; t3 = 0.62f;
                    W = K(-0.1f, -0.06f, 4f, 18f, -8f, 8f, 5f, 15f, -12f, 20f);
                    A = K(0.25f, 0.03f, -2f, -8f, 0f, 40f, -30f, 28f, 28f, 5f);
                    B = K(0.38f, 0.04f, -4f, -14f, 8f, 0f, -35f, 30f, 35f, 0f);
                    shake = true;
                    break;
            }
            BP N = default;
            BP o;
            if (a < t1) o = BP.Lerp(N, W, SS(a / t1));
            else if (a < t2) o = BP.Lerp(W, A, Sin((a - t1) / (t2 - t1) * 1.5707963f));
            else if (a < t3) o = BP.Lerp(A, B, SS((a - t2) / (t3 - t2)));
            else
            {
                float u = (a - t3) / (1f - t3);
                o = BP.Lerp(B, N, SS(u));
                if (shake) { float k = (1f - u) * (1f - u); o.headY += Sin(u * 31.4f) * 20f * k; o.headR += Sin(u * 31.4f + 1f) * 12f * k; }
            }
            if (side == 1 && style != 2) { o.yaw = -o.yaw; o.headY = -o.headY; o.roll = -o.roll; }
            return o;
        }

        /// <summary>Celá póza zvířete pro jeden snímek: chůze klusem (úhlopříčné páry), klid, útok, zásah.</summary>
        static void Beast(in In r, float time, out BP o, out float l0, out float l1, out float l2, out float l3, out float s0, out float s1, out float s2, out float s3, out float tailP, out float tailY)
        {
            float m = r.move, ph = r.walk * 1.3f, sd = r.seed;
            int st = r.style;
            float amp = st == 2 ? 24f : st == 1 ? 27f : 32f;
            o = default;
            float L0 = 0, L1 = 0, L2 = 0, L3 = 0, S0 = 0, S1 = 0, S2 = 0, S3 = 0;
            for (int i = 0; i < 4; i++)
            {
                float c = ph + (i == 1 || i == 2 ? 3.14159265f : 0f);
                float sw = Sin(c) * amp * m;
                float lift = Cos(c); lift = (lift < 0f ? -lift : 0f) * m;
                bool front = i < 2;
                float leg = sw - lift * (front ? 12f : 20f), shin = lift * (front ? 55f : 45f);
                if (i == 0) { L0 = leg; S0 = shin; } else if (i == 1) { L1 = leg; S1 = shin; } else if (i == 2) { L2 = leg; S2 = shin; } else { L3 = leg; S3 = shin; }
            }
            float idle = 1f - m;
            o.my = Sin(ph * 2f) * 0.022f * m + Sin(time * 2f + sd) * 0.006f;
            o.pitch = Sin(ph * 2f + 0.6f) * 1.8f * m;
            o.roll = Sin(ph) * 1.5f * m;
            o.neck = (st == 1 ? 4f : 7f) * m + Sin(time * 0.5f + sd) * 3f * idle;
            o.head = -Sin(ph * 2f + 0.6f) * 2.5f * m;
            o.neckY = Sin(time * 0.33f + sd) * 14f * idle;
            o.headY = Sin(time * 0.33f + sd + 0.4f) * 10f * idle;
            o.headR = Sin(time * 0.21f + sd) * 4f * idle;
            o.jaw = st == 0 ? 4f + 3f * Sin(time * 9f + sd) + 4f * m : st == 3 ? 2f + 2f * Sin(time * 3f) : 1.5f;
            if (r.attack >= 0f)
            {
                var a = Attack(r.attack, st, r.akind, r.side);
                o.mz += a.mz; o.my += a.my; o.pitch += a.pitch; o.roll += a.roll; o.yaw += a.yaw;
                o.neck += a.neck; o.neckY += a.neckY; o.head += a.head; o.headY += a.headY; o.headR += a.headR;
                o.jaw = o.jaw * 0.3f + a.jaw;
                L0 += a.fl + a.pawL; L1 += a.fl; L2 += a.hl; L3 += a.hl;
                S0 += a.fs + a.pawLs; S1 += a.fs; S2 += a.hs; S3 += a.hs;
            }
            if (r.hit >= 0f)
            {
                float h = Sin(r.hit * 3.14159265f);
                o.mz -= 0.09f * h; o.pitch -= 4f * h; o.neck -= 12f * h; o.jaw += 18f * h; o.roll += 3f * h;
            }
            // zadní nohy jsou pod tělem: při náklonu (medvěd na zadních, skok) je vracíme do svislé polohy
            L2 -= o.pitch; L3 -= o.pitch;
            l0 = L0; l1 = L1; l2 = L2; l3 = L3; s0 = S0; s1 = S1; s2 = S2; s3 = S3;
            // kladný úhel = špička ocasu nahoru (ocas míří dozadu)
            float tp = st == 3 ? 6f + 8f * m : st == 2 ? 0f : st == 1 ? 10f * m : 14f * m;
            float ty = st == 3 ? Sin(time * 1.1f + sd) * 22f : st == 1 ? Sin(time * 5f + sd) * 25f : Sin(time * 2.2f + sd) * 14f * idle + Sin(time * 10f + sd) * 12f * m;
            if (r.attack >= 0f) tp += 16f * Sin(Clamp01(r.attack) * 3.14159265f);
            tailP = tp; tailY = ty;
        }

        /// <summary>Stejné pózy jako dřívější QuadrupedRig.Animate / ApeRig.Animate (bez koně).</summary>
        [BurstCompile]
        struct AnimJob : IJobParallelForTransform
        {
            [ReadOnly] public NativeArray<Bone> bones;
            [ReadOnly] public NativeArray<In> ins;
            public float time;

            public void Execute(int i, TransformAccess t)
            {
                var b = bones[i];
                var r = ins[b.rig];
                if (r.active == 0) return;
                switch (b.kind)
                {
                    // ---- čtyřnožci
                    case Kind.QRoot:
                        if (r.dead != 0)
                        {
                            float f = Clamp01(r.deadT * 3f);
                            t.localRotation = RotZ(90f * f);
                            t.localPosition = new Vector3(0, b.p * 0.6f * f, 0);
                        }
                        else { t.localRotation = Quaternion.identity; t.localPosition = Vector3.zero; }
                        return;
                    case Kind.QLegA:
                    case Kind.QLegB:
                    {
                        if (r.dead != 0) return;
                        float sw = Sin(r.walk * 1.3f) * 40f * r.move;
                        t.localRotation = RotX(b.kind == Kind.QLegA ? sw : -sw);
                        return;
                    }
                    case Kind.QTail:
                        if (r.dead != 0) return;
                        t.localRotation = RotY(Sin(time * 6f) * 20f);
                        return;
                    case Kind.QHead:
                    {
                        if (r.dead != 0) return;
                        float hp = Sin(time * 1.5f) * 4f;
                        if (r.attack >= 0f) { float a = r.attack; hp += a < 0.4f ? -25f * a / 0.4f : Lerp(-25f, 20f, (a - 0.4f) / 0.6f); }
                        t.localRotation = RotX(hp);
                        return;
                    }
                    case Kind.QBody:
                    {
                        if (r.dead != 0) return;
                        float s1 = Sin(r.walk * 1.3f);
                        float bob = (s1 < 0 ? -s1 : s1) * 0.05f * r.move;
                        float lunge = 0f;
                        if (r.attack >= 0f) { float a = r.attack; lunge = a < 0.4f ? -a / 0.4f * 0.3f : Sin((a - 0.4f) / 0.6f * Mathf.PI) * 0.5f; }
                        if (r.hit >= 0f) lunge -= Sin(r.hit * Mathf.PI) * 0.32f;
                        t.localPosition = new Vector3(0, b.p + bob, lunge);
                        return;
                    }
                    // ---- v0.23.0: nová zvířata
                    case Kind.BMove:
                    case Kind.BBody:
                    case Kind.BNeck:
                    case Kind.BHead:
                    case Kind.BJaw:
                    case Kind.BTail:
                    case Kind.BLeg:
                    case Kind.BShin:
                    {
                        if (r.dead != 0)
                        {
                            float f = Clamp01(r.deadT * 3f);
                            if (b.kind == Kind.BJaw) t.localRotation = RotX(28f * f);
                            else if (b.kind == Kind.BNeck) t.localRotation = RotX(-10f * f);
                            else if (b.kind == Kind.BLeg) t.localRotation = RotX((b.p < 2f ? -18f : 14f) * f);
                            else if (b.kind == Kind.BShin) t.localRotation = RotX(25f * f);
                            return;
                        }
                        Beast(r, time, out var o, out float l0, out float l1, out float l2, out float l3, out float s0, out float s1, out float s2, out float s3, out float tp, out float ty);
                        switch (b.kind)
                        {
                            case Kind.BMove: t.localPosition = new Vector3(0, o.my, o.mz); break;
                            case Kind.BBody: t.localRotation = RotY(o.yaw) * RotX(o.pitch) * RotZ(o.roll); break;
                            case Kind.BNeck: t.localRotation = RotY(o.neckY) * RotX(o.neck); break;
                            case Kind.BHead: t.localRotation = RotY(o.headY) * RotX(o.head) * RotZ(o.headR); break;
                            case Kind.BJaw: t.localRotation = RotX(o.jaw); break;
                            case Kind.BTail: t.localRotation = RotY(ty) * RotX(tp); break;
                            case Kind.BLeg: t.localRotation = RotX(b.p < 0.5f ? l0 : b.p < 1.5f ? l1 : b.p < 2.5f ? l2 : l3); break;
                            case Kind.BShin: t.localRotation = RotX(b.p < 0.5f ? s0 : b.p < 1.5f ? s1 : b.p < 2.5f ? s2 : s3); break;
                        }
                        return;
                    }
                    // ---- opice
                    case Kind.ABody:
                    {
                        if (r.dead != 0)
                        {
                            float f = Clamp01(r.deadT * 2f);
                            t.localRotation = RotX(-80f * f);
                            t.localPosition = new Vector3(0, Lerp(b.p, b.p * 0.45f, f), 0);
                            return;
                        }
                        float pitch = 15f + r.move * 10f + Sin(time * 1.6f) * 2f, yaw = 0f, lift = 0f, fwd = 0f;
                        float s1 = Sin(r.walk * 0.8f);
                        yaw = s1 * 6f * r.move;   // kolébavá chůze
                        if (r.attack >= 0f)
                        {
                            float a = r.attack;
                            if (r.akind == 2)
                            {   // v0.23.0: skok a dopad obou pěstí
                                pitch = a < 0.4f ? Lerp(15f, -18f, SS(a / 0.4f)) : a < 0.55f ? Lerp(-18f, 40f, (a - 0.4f) / 0.15f) : Lerp(40f, 15f, SS((a - 0.55f) / 0.45f));
                                lift = a < 0.4f ? -0.12f * SS(a / 0.4f) : a < 0.5f ? Lerp(-0.12f, 0.35f, (a - 0.4f) / 0.1f) : a < 0.58f ? Lerp(0.35f, -0.15f, (a - 0.5f) / 0.08f) : Lerp(-0.15f, 0f, SS((a - 0.58f) / 0.42f));
                                fwd = a < 0.55f ? 0.3f * SS((a - 0.35f) / 0.2f) : Lerp(0.3f, 0f, SS((a - 0.55f) / 0.45f));
                            }
                            else
                            {   // v0.23.0: střídavý úder jednou paží s natočením trupu
                                float sd = r.side == 0 ? 1f : -1f;
                                yaw = a < 0.38f ? Lerp(0f, 28f * sd, SS(a / 0.38f)) : a < 0.55f ? Lerp(28f * sd, -22f * sd, (a - 0.38f) / 0.17f) : Lerp(-22f * sd, 0f, SS((a - 0.55f) / 0.45f));
                                pitch = a < 0.38f ? Lerp(15f, 2f, SS(a / 0.38f)) : a < 0.55f ? Lerp(2f, 32f, (a - 0.38f) / 0.17f) : Lerp(32f, 15f, SS((a - 0.55f) / 0.45f));
                                fwd = a < 0.55f ? 0.18f * SS((a - 0.3f) / 0.25f) : Lerp(0.18f, 0f, SS((a - 0.55f) / 0.45f));
                            }
                        }
                        if (r.hit >= 0f) { float h = Sin(r.hit * 3.14159265f); pitch -= 10f * h; fwd -= 0.1f * h; }
                        t.localRotation = RotY(yaw) * RotX(pitch);
                        t.localPosition = new Vector3(0, b.p + (s1 < 0 ? -s1 : s1) * 0.08f * r.move + lift, fwd);
                        return;
                    }
                    case Kind.ALegL:
                    case Kind.ALegR:
                    {
                        if (r.dead != 0) return;
                        float sw = Sin(r.walk * 0.8f) * 30f * r.move;
                        t.localRotation = RotX(b.kind == Kind.ALegL ? sw : -sw);
                        return;
                    }
                    case Kind.AArmL:
                    case Kind.AArmR:
                    {
                        if (r.dead != 0) return;
                        float sw = Sin(r.walk * 0.8f) * 30f * r.move;
                        float arm = b.kind == Kind.AArmL ? -sw - 10f : sw - 10f, spread = 0f;
                        if (r.attack >= 0f)
                        {
                            float a = r.attack;
                            bool active = r.akind == 2 || (b.kind == Kind.AArmL) == (r.side == 0);
                            if (r.akind == 2) { arm = a < 0.45f ? Lerp(-10f, -175f, SS(a / 0.45f)) : a < 0.56f ? Lerp(-175f, -25f, (a - 0.45f) / 0.11f) : Lerp(-25f, -10f, SS((a - 0.56f) / 0.44f)); spread = a < 0.45f ? 25f * SS(a / 0.45f) : Lerp(25f, 0f, (a - 0.45f) / 0.2f); }
                            else if (active) arm = a < 0.38f ? Lerp(-10f, -160f, SS(a / 0.38f)) : a < 0.55f ? Lerp(-160f, -35f, (a - 0.38f) / 0.17f) : Lerp(-35f, -10f, SS((a - 0.55f) / 0.45f));
                            else arm = Lerp(-10f, -35f, Sin(Clamp01(a) * 3.14159265f));   // druhá paže kryje
                        }
                        t.localRotation = RotX(arm) * RotZ(b.kind == Kind.AArmL ? -spread : spread);
                        return;
                    }
                }
            }
        }
    }
}
