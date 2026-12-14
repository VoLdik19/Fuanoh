using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace M2
{
    /// <summary>Měření výkonu: -perftest &lt;složka&gt;. Bez VSync a limitu snímků projde několik míst a zapíše průměrný a 95% čas snímku.</summary>
    public partial class GameBootstrap
    {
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
            var ssw = System.Diagnostics.Stopwatch.StartNew();
            StartGame(-1, data, GameMode.Single, null, 0);
            long startGameMs = ssw.ElapsedMilliseconds;
            yield return new WaitForSeconds(3f);
            log.AppendLine("Startup: " + World.BuildTimes + " (terrain textures " + WorldMap.TexMs + " ms, cache hits=" + TexCache.Hits + " misses=" + TexCache.Misses + ") startGame=" + startGameMs + " ms");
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
            log.AppendLine("Merge (O1): renderers merged=" + MeshMerge.Merged + " -> objects=" + MeshMerge.Objects + " skipped=" + MeshMerge.Skipped + " | MapCulling hidden=" + MapCulling.Hidden + "/" + MapCulling.Total);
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
            recDraw.Dispose(); recBatch.Dispose(); recGc.Dispose();
            File.WriteAllText(Path.Combine(dir, "log.txt"), log.ToString());
            yield return new WaitForSeconds(0.5f);
            Application.Quit();
        }
    }
}
