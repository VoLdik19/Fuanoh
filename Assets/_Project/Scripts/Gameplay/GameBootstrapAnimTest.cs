using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace M2
{
    /// <summary>
    /// v0.16.0 (G3): test animací dovedností (-featuretest &lt;složka&gt; -animtest). Každou dovednost všech 4 povolání
    /// (muž i žena, nejslabší i nejlepší zbraň) projde po 2 % délky a změří, jestli ruka, předloktí nebo zbraň
    /// nevnikne do trupu či hlavy. Pak nafotí pózy v okamžiku zásahu a v nápřahu.
    /// </summary>
    public partial class GameBootstrap
    {
        static int SkillJob(SkillId s)
        {
            int i = (int)s;
            if (i <= 4 || (i >= 21 && i <= 25)) return DB.JobWarrior;
            if (i <= 10 || (i >= 26 && i <= 31)) return DB.JobShaman;
            if (i <= 15 || (i >= 32 && i <= 36)) return DB.JobNinja;
            return DB.JobSura;
        }

        static bool BowSkillId(SkillId s) => s == SkillId.RepetitiveShot || s == SkillId.ArrowShower || s == SkillId.FireArrow || s == SkillId.PoisonArrow;

        // okamžik zásahu (podíl délky) – na něm se dělá hlavní snímek
        static float HitMoment(SkillId s)
        {
            switch (s)
            {
                case SkillId.ThreeWayCut: return 0.8f;
                case SkillId.SwordSpin: case SkillId.RollingDagger: case SkillId.DragonSwirl: return 0.4f;
                case SkillId.ShootingDragon: case SkillId.DarkOrb: return 0.5f;
                case SkillId.DragonRoar: return 0.45f;
                case SkillId.Ambush: return 0.6f;
                case SkillId.FastAttack: return 0.65f;
                case SkillId.RepetitiveShot: return 0.48f;
                default: return 0.55f;
            }
        }

        IEnumerator AnimTest(string dir, System.Text.StringBuilder log)
        {
            ItemDef Pick(int job, bool top, int kind)
            {
                ItemDef best = null;
                foreach (var it in DB.Items.Values)
                {
                    if (it.type != ItemType.Weapon || !it.AllowsJob(job) || (kind >= 0 && it.weaponKind != kind)) continue;
                    if (best == null || (top ? it.level > best.level : it.level < best.level)) best = it;
                }
                return best;
            }
            int Kind(int job, SkillId s, int variant) => job == DB.JobShaman ? (variant == 0 ? 1 : 2) : job == DB.JobNinja ? (BowSkillId(s) ? 4 : 3) : 0;

            var pt = player.transform;
            player.TeleportTo(WorldMap.All[0].origin + new Vector3(110f, 0, 130f), 0f);
            yield return new WaitForSeconds(0.3f);
            var hidden = new List<Renderer>();
            foreach (var rr in player.GetComponentsInChildren<Renderer>()) if (rr.enabled) { rr.enabled = false; hidden.Add(rr); }
            var root = new GameObject("AnimTest").transform;

            // ---- 1) průniky: každé povolání × pohlaví × slabá/silná zbraň, všechny dovednosti, t = 0..1 po 0,02
            int fails = 0;
            var clips = new List<(SkillId s, int g, int v, float t)>();   // v0.23.1: nejhorší okamžik průniku na detailní snímky
            var probe = new GameObject("probe").transform; probe.SetParent(root, false);
            probe.position = pt.position + Vector3.up * 50f;
            for (int si = 0; si < (int)SkillId.Count; si++)
            {
                var s = (SkillId)si; int job = SkillJob(s);
                float worst = -1f, worstT = 0f; string worstWhat = "", worstRig = ""; int worstG = 0, worstV = 0;
                for (int g = 0; g < 2; g++)
                    for (int v = 0; v < 2; v++)
                    {
                        foreach (Transform c in probe) Destroy(c.gameObject);
                        var rig = HumanoidRig.Build(probe, Color.gray, new Color(0.25f, 0.2f, 0.18f));
                        rig.SetJob(job, g);
                        var w = Pick(job, v == 1, Kind(job, s, v));
                        rig.SetEquipment(w?.id, 0, null, 0, null, null, null, null);
                        rig.enabled = false;
                        for (float t = 0f; t <= 1.0001f; t += 0.02f)
                        {
                            rig.TestPose(s, t);
                            float d = rig.ClipDepth(out string what);
                            if (d > worst) { worst = d; worstT = t; worstG = g; worstV = v; worstWhat = what; worstRig = (g == 0 ? "muž " : "žena ") + w?.id + " " + rig.ClipInfo(); }
                        }
                        Destroy(rig.gameObject);
                    }
                bool ok = worst <= 0.02f;
                if (!ok) { fails++; clips.Add((s, worstG, worstV, worstT)); }
                log.AppendLine("Anim " + s + ": průnik " + Mathf.RoundToInt(Mathf.Max(0f, worst) * 1000f) + " mm" + (worst > 0f ? " (" + worstWhat + ", t=" + worstT.ToString("0.00") + ", " + worstRig + ")" : "") + (ok ? " OK" : " FAIL"));
                if (si % 6 == 5) yield return null;
            }
            log.AppendLine("Anim průniky: " + (fails == 0 ? "všech 42 dovedností bez průniku OK" : fails + " dovedností s průnikem FAIL"));

            // ---- 2) snímky: pro každé povolání řada postav, každá v póze jiné dovednosti (zásah, pak nápřah)
            var shotRoot = new GameObject("shots").transform; shotRoot.SetParent(root, false);
            for (int job = 0; job < 4; job++)
            {
                var list = new List<SkillId>();
                for (int si = 0; si < (int)SkillId.Count; si++) if (SkillJob((SkillId)si) == job) list.Add((SkillId)si);
                for (int half = 0; half < 2; half++)
                {
                    foreach (Transform c in shotRoot) Destroy(c.gameObject);
                    var rigs = new List<(HumanoidRig rig, SkillId s)>();
                    int from = half * 5, n = Mathf.Min(5, list.Count - from);
                    if (n <= 0) continue;
                    for (int i = 0; i < n; i++)
                    {
                        var s = list[from + i];
                        var go = new GameObject("r" + i).transform;
                        go.SetParent(shotRoot, false);
                        go.position = WorldMap.GroundAt(pt.position + pt.forward * 5f + pt.right * (i - (n - 1) * 0.5f) * 1.45f);
                        go.rotation = Quaternion.Euler(0, pt.eulerAngles.y + 145f, 0);
                        var rig = HumanoidRig.Build(go, Color.gray, new Color(0.25f, 0.2f, 0.18f));
                        rig.SetJob(job, 0);
                        var w = Pick(job, true, Kind(job, s, 0));
                        rig.SetEquipment(w?.id, 0, null, 0, null, null, null, null);
                        rig.enabled = false;
                        rigs.Add((rig, s));
                    }
                    camRig.yaw = pt.eulerAngles.y; camRig.pitch = 8f; camRig.distance = 2.6f;
                    string names = ""; foreach (var r in rigs) names += " " + r.s;
                    log.AppendLine("Anim snímek job" + job + "_" + half + ":" + names);
                    foreach (var r in rigs) r.rig.TestPose(r.s, HitMoment(r.s));
                    yield return Shot(dir, "a" + job + half + "a_job" + job + "_hit", 0.6f);
                    foreach (var r in rigs) r.rig.TestPose(r.s, 0.3f);
                    yield return Shot(dir, "a" + job + half + "b_job" + job + "_wind", 0.3f);
                }
            }
            // ---- 3) v0.23.1: detail každého průniku – postava v nejhorším okamžiku a ±0,06 kolem něj, zepředu, z boku a zezadu
            foreach (var c in clips)
            {
                int job = SkillJob(c.s);
                for (int k = 0; k < 3; k++)
                {
                    foreach (Transform ch in shotRoot) Destroy(ch.gameObject);
                    float[] yaws = { 180f, 90f, 0f };
                    for (int i = 0; i < 3; i++)
                    {
                        var go = new GameObject("c" + i).transform; go.SetParent(shotRoot, false);
                        go.position = WorldMap.GroundAt(pt.position + pt.forward * 3.2f + pt.right * (i - 1) * 0.95f);
                        go.rotation = Quaternion.Euler(0, pt.eulerAngles.y + yaws[i], 0);
                        var rig = HumanoidRig.Build(go, Color.gray, new Color(0.25f, 0.2f, 0.18f));
                        rig.SetJob(job, c.g);
                        var w = Pick(job, c.v == 1, Kind(job, c.s, c.v));
                        rig.SetEquipment(w?.id, 0, null, 0, null, null, null, null);
                        rig.enabled = false;
                        rig.TestPose(c.s, Mathf.Clamp01(c.t + (k - 1) * 0.06f));
                    }
                    camRig.yaw = pt.eulerAngles.y; camRig.pitch = 4f; camRig.distance = 1.6f;
                    yield return Shot(dir, "clip_" + c.s + "_" + (k == 0 ? "1pred" : k == 1 ? "2nejhorsi" : "3po"), 0.4f);
                }
                log.AppendLine("Anim detail průniku " + c.s + ": t=" + c.t.ToString("0.00") + " ±0,06, snímky clip_" + c.s + "_*");
            }
            Destroy(root.gameObject);
            yield return FxTest(dir, log, Pick, Kind);
            foreach (var rr in hidden) if (rr != null) rr.enabled = true;
            yield return WaterTest(dir, log);
        }

        /// <summary>v0.16.0: efekty dovedností (snímek v okamžiku zásahu), aury buffů a nesení luku. Počítá výjimky během efektů.</summary>
        IEnumerator FxTest(string dir, System.Text.StringBuilder log, System.Func<int, bool, int, ItemDef> pick, System.Func<int, SkillId, int, int> kind)
        {
            var pt = player.transform;
            int errors = 0;
            Application.LogCallback onLog = (msg, st, type) => { if (type == LogType.Exception || type == LogType.Error) errors++; };
            Application.logMessageReceived += onLog;
            var root = new GameObject("FxTest").transform;
            int spawned0 = SkillFX.Spawned;
            HumanoidRig MakeRig(int job, Vector3 pos, float yaw, int wkind)
            {
                var go = new GameObject("fxrig").transform;
                go.SetParent(root, false);
                go.position = WorldMap.GroundAt(pos);
                go.rotation = Quaternion.Euler(0, yaw, 0);
                var rig = HumanoidRig.Build(go, Color.gray, new Color(0.25f, 0.2f, 0.18f));
                rig.SetJob(job, 0);
                var w = pick(job, true, wkind);
                rig.SetEquipment(w?.id, 0, null, 0, null, null, null, null);
                return rig;
            }

            // ---- efekty každé dovednosti: postava bokem ke kameře, snímek v okamžiku zásahu
            for (int si = 0; si < (int)SkillId.Count; si++)
            {
                var s = (SkillId)si; int job = SkillJob(s);
                foreach (Transform c in root) Destroy(c.gameObject);
                var rig = MakeRig(job, pt.position + pt.forward * 6f, pt.eulerAngles.y + 90f, kind(job, s, 0));
                camRig.yaw = pt.eulerAngles.y; camRig.pitch = 16f; camRig.distance = 5.5f;
                yield return new WaitForSeconds(0.25f);
                float dur = HumanoidRig.SkillAnimDur(s);
                rig.PlaySkill(s, dur);
                SkillFX.Play(rig, s, DB.Skills[si].color, dur);
                yield return Shot(dir, "f" + si.ToString("00") + "_" + s, HitMoment(s) * dur);
                yield return new WaitForSeconds(0.4f);
            }
            int spawned = SkillFX.Spawned - spawned0;
            log.AppendLine("FX dovedností: " + spawned + " kusů efektů, výjimek " + errors + (spawned > 300 && errors == 0 ? " OK" : " FAIL"));

            // ---- aury buffů: řada postav, každá s jedním buffem
            foreach (Transform c in root) Destroy(c.gameObject);
            yield return null;
            var bits = HumanoidRig.BuffBits;
            int aura = SkillFX.Spawned;
            for (int grp = 0; grp * 5 < bits.Length; grp++)
            {
                foreach (Transform c in root) Destroy(c.gameObject);
                yield return null;
                var rigs = new List<HumanoidRig>();
                string names = "";
                int n = Mathf.Min(5, bits.Length - grp * 5);
                for (int k = 0; k < n; k++)
                {
                    int i = grp * 5 + k, job = SkillJob(bits[i]);
                    var rig = MakeRig(job, pt.position + pt.forward * 5f + pt.right * (k - (n - 1) * 0.5f) * 1.7f, pt.eulerAngles.y + 160f, kind(job, bits[i], 0));
                    rig.SetBuffFx(1 << i);
                    rigs.Add(rig); names += " " + bits[i];
                }
                camRig.yaw = pt.eulerAngles.y; camRig.pitch = 12f; camRig.distance = 3.2f;
                log.AppendLine("Aury snímek " + grp + ":" + names);
                yield return Shot(dir, "f9" + grp + "_buff_auras", 1.2f);
                foreach (var r in rigs) r.SetBuffFx(0);
            }
            log.AppendLine("Aury buffů: " + bits.Length + " druhů, částic " + (SkillFX.Spawned - aura) + ", výjimek " + errors + (errors == 0 ? " OK" : " FAIL"));

            // ---- ninja s lukem: nesení v klidu (zboku a zepředu) a zvednutí k výstřelu
            foreach (Transform c in root) Destroy(c.gameObject);
            yield return null;
            var bow1 = MakeRig(DB.JobNinja, pt.position + pt.forward * 4f - pt.right * 0.8f, pt.eulerAngles.y + 90f, 4);
            var bow2 = MakeRig(DB.JobNinja, pt.position + pt.forward * 4f + pt.right * 0.8f, pt.eulerAngles.y + 180f, 4);
            camRig.yaw = pt.eulerAngles.y; camRig.pitch = 8f; camRig.distance = 3.2f;
            yield return Shot(dir, "f95_bow_carry", 0.6f);
            bow1.PlaySkill(SkillId.FireArrow, 1.2f); bow2.PlaySkill(SkillId.FireArrow, 1.2f);
            yield return Shot(dir, "f96_bow_draw", 0.5f);
            yield return Shot(dir, "f97_bow_after", 0.75f);
            Destroy(root.gameObject);
            Application.logMessageReceived -= onLog;
            log.AppendLine("FX výjimky celkem: " + errors + (errors == 0 ? " OK" : " FAIL"));
        }

        /// <summary>v0.16.0 (G1): potok a jezírko v Medvědích lesích, nikdo nestojí ve vodě, šplouchání při chůzi vodou.</summary>
        IEnumerator WaterTest(string dir, System.Text.StringBuilder log)
        {
            var map = WorldMap.All[0];
            var pond = map.origin + new Vector3(WorldMap.PondCenter.x, 0f, WorldMap.PondCenter.y);
            float pondDepth = Water.DepthAt(pond);
            var creek = map.origin + new Vector3(-196f, 0f, 186f);
            float creekDepth = Water.DepthAt(creek);
            log.AppendLine("Voda: jezírko hloubka " + pondDepth.ToString("0.00") + " m, potok " + creekDepth.ToString("0.00") + " m" + (pondDepth > 0.6f && creekDepth > 0.2f && creekDepth < 0.9f ? " OK" : " FAIL"));
            // nikdo (monstra, NPC) nestojí v hlubší vodě
            int wet = 0; string who = "";
            foreach (var m in World.I.monsters.Values) if (m != null && Water.DepthAt(m.transform.position) > 0.35f) { wet++; who += " " + m.name; }
            foreach (var n in World.I.npcs) if (n != null && Water.DepthAt(n.transform.position) > 0.1f) { wet++; who += " " + n.name; }
            log.AppendLine("Voda: ve vodě stojí " + wet + who + (wet == 0 ? " OK" : " FAIL"));
            // šplouchání: hráč jde potokem
            player.TeleportTo(map.Ground(creek), 135f);
            yield return new WaitForSeconds(0.5f);
            int before = Water.Splashes;
            float timer = 0f;
            for (float tt = 0f; tt < 1.5f; tt += Time.deltaTime) { Water.Step(player.transform, 4f, ref timer, true); yield return null; }
            int sp = Water.Splashes - before;
            log.AppendLine("Voda: šplouchnutí za 1,5 s chůze potokem = " + sp + (sp >= 3 ? " OK" : " FAIL"));
            camRig.yaw = 135f; camRig.pitch = 22f; camRig.distance = 7f;
            yield return Shot(dir, "w01_creek_splash", 0.15f);
            player.TeleportTo(map.Ground(pond + new Vector3(16f, 0f, -14f)), -45f);
            camRig.yaw = -45f; camRig.pitch = 20f; camRig.distance = 9f;
            yield return Shot(dir, "w02_pond", 1.2f);
            // v0.17.0 (G1): jiskry zásahu podle zbraně – všechny druhy bez výjimek, snímek meče a vějíře
            {
                int ex0 = 0, sp0 = SkillFX.Spawned, FxExceptions = 0;
                var at = player.transform.position + player.transform.forward * 1.5f + Vector3.up;
                for (int k = -1; k <= 4; k++)
                {
                    try { SkillFX.HitSpark(at + player.transform.right * (k - 1.5f) * 0.6f, player.transform.forward, k, new Color(0.4f, 0.7f, 1f), k == 0); }
                    catch (System.Exception e) { FxExceptions++; Debug.LogException(e); }
                }
                try { SkillFX.Finisher(player.transform, new Color(0.9f, 0.9f, 1f)); } catch (System.Exception e) { FxExceptions++; Debug.LogException(e); }
                yield return Shot(dir, "w03_hit_sparks", 0.06f);
                log.AppendLine("Zásahy (G1): " + (SkillFX.Spawned - sp0) + " kusů, výjimky " + (FxExceptions - ex0) + ((SkillFX.Spawned - sp0) > 20 && FxExceptions == ex0 ? " OK" : " FAIL"));
            }
            // G2: zjednodušené úrovně modelů (Mesh LOD) a vzdálené postavy bez stínu
            int withLod = 0, meshes = 0;
            var seen = new HashSet<Mesh>();
            foreach (var m in World.I.monsters.Values)
            {
                if (m == null) continue;
                foreach (var mf in m.GetComponentsInChildren<MeshFilter>(true))
                    if (mf.sharedMesh != null && seen.Add(mf.sharedMesh)) { meshes++; if (mf.sharedMesh.lodCount > 1) withLod++; }
                foreach (var sk in m.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    if (sk.sharedMesh != null && seen.Add(sk.sharedMesh)) { meshes++; if (sk.sharedMesh.lodCount > 1) withLod++; }
            }
            log.AppendLine("LOD: " + withLod + "/" + meshes + " modelů monster má zjednodušené úrovně, vzdálených postav bez detailu " + Rig.ReducedCount + (withLod > 0 ? " OK" : " FAIL"));
            log.AppendLine("Voda: shader " + (Resources.Load<Shader>("Shaders/M2Water") != null && Resources.Load<Shader>("Shaders/M2Water").isSupported ? "M2/Water OK" : "chybí FAIL"));
        }
    }
}
