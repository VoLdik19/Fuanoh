using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace M2
{
    /// <summary>Měření výkonu: -perftest &lt;složka&gt;. Bez VSync a limitu snímků projde několik míst a zapíše průměrný a 95% čas snímku.</summary>
    public partial class GameBootstrap
    {
        static int StartBuilt;

        IEnumerator PerfTest(string dir)
        {
            Directory.CreateDirectory(dir);
            var log = new System.Text.StringBuilder();
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            var data = PlayerData.CreateNew("Perf", 0);
            data.playTimeSeconds = 100;
            data.level = 30;
            data.equipment[0] = new ItemInstance("bamboo_sword", 1, 7);
            StepRunner.LogSlow = true;
            var pargs = System.Environment.GetCommandLineArgs();
            if (System.Array.IndexOf(pargs, "-notexcache") >= 0) TexCache.Enabled = false;   // jako první spuštění nové verze
            var ssw = System.Diagnostics.Stopwatch.StartNew();
            StartGame(-1, data, GameMode.Single, null, 0);
            long startGameMs = ssw.ElapsedMilliseconds;
            StartBuilt = World.MapsBuilt;
            yield return new WaitForSeconds(1.8f);   // stavba na pozadí začíná po 2 s
            log.AppendLine("Startup: " + World.BuildTimes + " (terrain textures " + WorldMap.TexMs + " ms, cache hits=" + TexCache.Hits + " misses=" + TexCache.Misses + ") startGame=" + startGameMs + " ms");
            // v0.17.0 (O3): ostatní mapy se dostaví na pozadí – jak dlouho to trvá a jak dlouhý je nejdelší snímek
            {
                float bt = 0f, maxFrame = 0f; int frames = 0;
                bool allBuilt() { foreach (var b in world.mapBuilt) if (!b) return false; return true; }
                while (!allBuilt() && bt < 40f) { float dt = Time.unscaledDeltaTime; bt += dt; frames++; if (frames > 2) maxFrame = Mathf.Max(maxFrame, dt * 1000f); yield return null; }
                log.AppendLine("BACKGROUND maps built=" + World.BackgroundBuilt + " in " + bt.ToString("0.0") + " s, max frame " + maxFrame.ToString("0") + " ms, max content " + World.MaxContentMs + " ms, max step " + StepRunner.MaxStepMs.ToString("0.0") + " ms (" + StepRunner.MaxStepAt + "), map images=" + MapOverlay.Ready + " -> " + (allBuilt() ? "OK" : "FAIL"));
                float mt = 0f; while (MapOverlay.Ready < world.maps.Length && mt < 10f) { mt += Time.unscaledDeltaTime; maxFrame = Mathf.Max(maxFrame, Time.unscaledDeltaTime * 1000f); yield return null; }
                log.AppendLine("MAP IMAGES " + MapOverlay.Ready + "/" + world.maps.Length + " after " + mt.ToString("0.0") + " s, last build main thread " + MapOverlay.LastBuildMs.ToString("0.0") + " ms, max frame " + maxFrame.ToString("0") + " ms -> " + (MapOverlay.Ready == world.maps.Length ? "OK" : "FAIL"));
                if (System.Array.IndexOf(pargs, "-perfbg") >= 0) { File.WriteAllText(Path.Combine(dir, "log.txt"), log.ToString()); Application.Quit(); yield break; }   // jen stavba na pozadí (~20 s)
                yield return new WaitForSeconds(1f);
            }
            log.AppendLine("Monsters=" + world.monsters.Count + " renderers=" + FindObjectsByType<Renderer>().Length);
            var recDraw = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Render, "Draw Calls Count");
            var recBatch = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Render, "SetPass Calls Count");
            var recGc = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Memory, "GC Allocated In Frame");
            var spots = new (string name, Vector3 pos)[]
            {
                ("village", new Vector3(0, 0, 0)),
                ("field_north", new Vector3(0, 0, 100f)),
                ("forest_east", new Vector3(120f, 0, 40f)),
                ("mountains", new Vector3(-150f, 0, -140f)),
                ("soden_village", WorldMap.All[1].townSpawn),
                ("soden_plains", WorldMap.All[1].townSpawn + new Vector3(0, 0, 90f)),
                ("dungeon", Dungeon.W(0f, -60f)),
                ("valley_temple", WorldMap.All[WorldMap.ValleyIndex].townSpawn),
                ("valley_camps", WorldMap.All[WorldMap.ValleyIndex].origin + new Vector3(-200f, 0, 60f)),
            };
            float total = 0; int totalN = 0;
            foreach (var s in spots)
            {
                player.TeleportTo(s.pos, 0f);
                player.ch.hp = player.ch.stats.maxHP;
                camRig.pitch = 28f; camRig.distance = 12f;
                yield return new WaitForSeconds(1.5f);
                var times = new List<float>();
                float t = 0f;
                long draws = 0, passes = 0, gc = 0; int fr = 0;
                while (t < 4f)
                {
                    draws += recDraw.LastValue; passes += recBatch.LastValue; gc += recGc.LastValue; fr++;
                    float dt = Time.unscaledDeltaTime;
                    t += dt; times.Add(dt * 1000f);
                    camRig.yaw += 90f * dt;               // otáčení kamery dokola
                    player.ch.hp = player.ch.stats.maxHP;
                    yield return null;
                }
                times.Sort();
                float avg = 0; foreach (var x in times) avg += x; avg /= times.Count;
                float p95 = times[Mathf.Min(times.Count - 1, (int)(times.Count * 0.95f))];
                int visible = 0;
                foreach (var r in FindObjectsByType<Renderer>()) if (r.isVisible && r.enabled) visible++;
                int active = 0;
                foreach (var m in world.monsters.Values) if (m != null && m.rig != null && m.rig.gameObject.activeInHierarchy) active++;
                log.AppendLine(s.name.PadRight(14) + " avg=" + avg.ToString("0.00") + " ms (" + (1000f / avg).ToString("0") + " FPS) p95=" + p95.ToString("0.00") + " ms frames=" + times.Count + " visibleRenderers=" + visible + " activeMonsterRigs=" + active + " sleeping=" + world.sleeping
                    + " draws=" + (draws / Mathf.Max(1, fr)) + " setpass=" + (passes / Mathf.Max(1, fr)) + " gcKB=" + (gc / Mathf.Max(1, fr) / 1024f).ToString("0.0"));
                total += avg; totalN++;
                ScreenCapture.CaptureScreenshot(Path.Combine(dir, "perf_" + s.name + ".png"));
                yield return null;
            }
            log.AppendLine("MEAN avg=" + (total / totalN).ToString("0.00") + " ms");
            // pokusy: kam jde čas snímku (na pláních)
            player.TeleportTo(new Vector3(0, 0, 100f), 0f);
            yield return new WaitForSeconds(1.5f);
            var sun = RenderSettings.sun;
            for (int exp = 0; exp < 5; exp++)
            {
                string label = exp == 0 ? "normal" : exp == 1 ? "no_shadows" : exp == 2 ? "no_ui" : exp == 3 ? "lod_off" : "no_monsters";
                if (exp == 1 && sun != null) sun.shadows = LightShadows.None;
                if (exp == 2) { if (sun != null) sun.shadows = LightShadows.Soft; gameUI.enabled = false; }
                if (exp == 3) { gameUI.enabled = true; Rig.LodEnabled = false; foreach (var m in world.monsters.Values) if (m != null && m.rig != null) m.rig.SetLod(0); }
                if (exp == 4) { Rig.LodEnabled = true; foreach (var m in world.monsters.Values) if (m != null) m.gameObject.SetActive(false); }
                yield return new WaitForSeconds(0.5f);
                var times = new List<float>(); float t = 0f;
                while (t < 3f) { float dt = Time.unscaledDeltaTime; t += dt; times.Add(dt * 1000f); camRig.yaw += 90f * dt; yield return null; }
                float avg = 0; foreach (var x in times) avg += x; avg /= times.Count;
                log.AppendLine("EXP " + label.PadRight(12) + " avg=" + avg.ToString("0.00") + " ms");
            }
            foreach (var m in world.monsters.Values) if (m != null) m.gameObject.SetActive(true);
            log.AppendLine("Decor: " + GfxQuality.TagCounts);
            log.AppendLine("Merge (O1): renderers merged=" + MeshMerge.Merged + " -> objects=" + MeshMerge.Objects + " skipped=" + MeshMerge.Skipped + " colorMerged(O4)=" + MeshMerge.ColorMerged + " | Instancing (O1): objects=" + Instancer.Objects + " instances=" + Instancer.Instances + " batches=" + Instancer.Batches + " drawn=" + Instancer.DrawnLastFrame + " | RigJobs (O2): rigs=" + RigJobs.RigsAnimated + " bones=" + RigJobs.Bones + " | MapCulling hidden=" + MapCulling.Hidden + "/" + MapCulling.Total);
            // rozpad času UI (3 s na pláních)
            player.TeleportTo(new Vector3(0, 0, 100f), 0f);
            yield return new WaitForSeconds(1f);
            System.Array.Clear(GameUI.Prof, 0, GameUI.Prof.Length); GameUI.ProfCalls = GameUI.ProfTotal = 0; GameUI.ProfOn = true;
            int uiFrames = 0; float ut = 0f;
            while (ut < 3f) { ut += Time.unscaledDeltaTime; uiFrames++; camRig.yaw += 90f * Time.unscaledDeltaTime; yield return null; }
            GameUI.ProfOn = false;
            double tk = System.Diagnostics.Stopwatch.Frequency / 1000.0 * uiFrames;
            var ub = new System.Text.StringBuilder("UI ms/frame total=" + (GameUI.ProfTotal / tk).ToString("0.00") + " passes/frame=" + ((float)GameUI.ProfCalls / uiFrames).ToString("0.0") + " |");
            for (int i = 0; i < GameUI.ProfNames.Length; i++) ub.Append(" " + GameUI.ProfNames[i] + "=" + (GameUI.Prof[i] / tk).ToString("0.000"));
            log.AppendLine(ub.ToString());
            int keepQ = GfxQuality.Level;
            for (int q = 0; q < 3; q++)
            {
                GfxQuality.Level = q;
                yield return new WaitForSeconds(0.8f);
                var times = new List<float>(); float t = 0f; long draws = 0; int fr = 0;
                while (t < 3f) { float dt = Time.unscaledDeltaTime; t += dt; times.Add(dt * 1000f); draws += recDraw.LastValue; fr++; camRig.yaw += 90f * dt; yield return null; }
                float avg = 0; foreach (var x in times) avg += x; avg /= times.Count;
                log.AppendLine("QUALITY " + GfxQuality.Name(q).PadRight(8) + " avg=" + avg.ToString("0.00") + " ms draws=" + (draws / Mathf.Max(1, fr)));
                ScreenCapture.CaptureScreenshot(Path.Combine(dir, "quality_" + q + ".png"));
                yield return null;
            }
            GfxQuality.Level = keepQ;
            // v0.17.0 (G2): odraz ve vodě u rybníka v Reece – na vysoké kvalitě se kreslí, na nízké ne
            {
                var pond = WorldMap.All[0].origin + new Vector3(WorldMap.PondCenter.x, 0f, WorldMap.PondCenter.y);
                player.TeleportTo(WorldMap.All[0].Ground(pond + new Vector3(16f, 0f, -14f)), -45f);
                camRig.yaw = -45f; camRig.pitch = 20f; camRig.distance = 9f;
                GfxQuality.Level = 2;
                yield return new WaitForSeconds(0.8f);
                int r0 = WaterReflection.Rendered; float rt = 0f; var rtimes = new List<float>();
                while (rt < 2f) { float dt = Time.unscaledDeltaTime; rt += dt; rtimes.Add(dt * 1000f); yield return null; }
                int rHigh = WaterReflection.Rendered - r0;
                float ravg = 0; foreach (var x in rtimes) ravg += x; ravg /= rtimes.Count;
                ScreenCapture.CaptureScreenshot(Path.Combine(dir, "reflect_high.png"));
                yield return null;
                GfxQuality.Level = 0;
                yield return new WaitForSeconds(0.5f);
                r0 = WaterReflection.Rendered;
                yield return new WaitForSeconds(1f);
                int rLow = WaterReflection.Rendered - r0;
                ScreenCapture.CaptureScreenshot(Path.Combine(dir, "reflect_low.png"));
                yield return null;
                log.AppendLine("REFLECT high frames=" + rHigh + " avg=" + ravg.ToString("0.00") + " ms, low frames=" + rLow + " -> " + (rHigh > 0 && rLow == 0 ? "OK" : "FAIL"));
                GfxQuality.Level = keepQ;
            }
            // v0.17.0 (O2): mapy se staví až při vstupu – na start jen Reeka, po návštěvě všech je vše postavené a hráč stojí na terénu
            {
                bool lazyOk = true; var lb = new System.Text.StringBuilder();
                for (int i = 0; i < WorldMap.All.Count; i++)
                {
                    var wm = WorldMap.All[i];
                    var target = i == Dungeon.MapIndex ? Dungeon.W(0f, -60f) : wm.townSpawn;
                    player.TeleportTo(target, 0f);
                    yield return new WaitForSeconds(0.3f);
                    float dy = player.transform.position.y - wm.Height(player.transform.position.x, player.transform.position.z);
                    bool ok = world.mapBuilt[i] && wm.Built && Mathf.Abs(dy) < 0.6f;
                    if (!ok) lazyOk = false;
                    lb.Append(" map" + i + (ok ? "=ok" : "=FAIL(built=" + world.mapBuilt[i] + " dy=" + dy.ToString("0.00") + ")"));
                }
                log.AppendLine("LAZY start built " + StartBuilt + " | " + World.LazyTimes.Trim());
                log.AppendLine("LAZY maps" + lb + " -> " + (lazyOk ? "OK" : "FAIL"));
            }
            recDraw.Dispose(); recBatch.Dispose(); recGc.Dispose();
            File.WriteAllText(Path.Combine(dir, "log.txt"), log.ToString());
            yield return new WaitForSeconds(0.5f);
            Application.Quit();
        }
    }
}
