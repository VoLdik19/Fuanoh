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

        public enum Kind : byte { QRoot, QLegA, QLegB, QTail, QHead, QBody, ABody, ALegL, ALegR, AArmL, AArmR }

        public struct Bone { public int rig; public Kind kind; public float p; }
        public struct In { public float walk, move, attack, hit, deadT; public byte dead, active; }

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
                        float pitch = 15f + r.move * 10f;
                        if (r.attack >= 0f)
                        {
                            float a = r.attack, up = a < 0.5f ? a / 0.5f : 1f - (a - 0.5f) / 0.5f;
                            pitch = a < 0.5f ? Lerp(15f, -10f, up) : Lerp(-10f, 35f, (a - 0.5f) * 4f);
                        }
                        float s1 = Sin(r.walk * 0.8f);
                        t.localRotation = RotX(pitch);
                        t.localPosition = new Vector3(0, b.p + (s1 < 0 ? -s1 : s1) * 0.08f * r.move, 0);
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
                        float arm = b.kind == Kind.AArmL ? -sw - 10f : sw - 10f;
                        if (r.attack >= 0f) { float a = r.attack; arm = a < 0.5f ? Lerp(0, -170f, a / 0.5f) : Lerp(-170f, -20f, (a - 0.5f) / 0.5f * 2f); }
                        t.localRotation = RotX(arm);
                        return;
                    }
                }
            }
        }
    }
}
