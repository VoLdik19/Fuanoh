using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace M2
{
    /// <summary>
    /// Propagační snímky podle scénáře (-featuretest &lt;složka&gt; -promo &lt;soubor&gt;). Kamera, postavy, monstra i dovednosti jsou
    /// v textovém souboru (Tools/promo_shots.txt), takže se dají ladit bez nového buildu. Obraz se počítá ve dvojnásobném rozlišení
    /// se stíny do 130 m a bez zjednodušování na dálku; nastavení hráče se nemění. Souřadnice jsou v mapě, výška nad zemí.
    /// </summary>
    public partial class GameBootstrap
    {
        IEnumerator PromoShots(string dir, string script, System.Text.StringBuilder log)
        {
            var cam = Camera.main;
            bool tips = SettingsUI.Tips;
            SettingsUI.Tips = false;
            PromoQuality(cam);
            log.AppendLine("kvalita=" + GfxQuality.Level + " AO=" + GfxQuality.AO + " bloom=" + GfxQuality.Bloom);
            camRig.enabled = false;
            gameUI.enabled = false;
            Time.captureDeltaTime = 1f / 60f;

            var actors = new List<GameObject>();
            var named = new Dictionary<string, Rig>();
            WorldMap map = WorldMap.All[0];
            Vector3 camPos = Vector3.zero, camLook = Vector3.forward; float fov = 45f;
            bool showHero = false, mobsOn = false, follow = false; Vector3 followOff = Vector3.zero, followLook = Vector3.zero;

            float F(string s) => float.Parse(s, CultureInfo.InvariantCulture);
            Vector3 P(float x, float z, float h = 0f) { var p = map.Ground(map.origin + new Vector3(x, 0, z)); p.y += h; return p; }
            void Hold()
            {
                player.ch.stealthTime = showHero ? 0f : 99999f;
                player.ch.hp = player.ch.stats.maxHP; player.ch.sp = player.ch.stats.maxSP;
                player.rig.gameObject.SetActive(showHero);
                foreach (var m in world.monsters.Values)
                {
                    if (m == null) continue;
                    if (m != player.attackTarget && m.gameObject.activeSelf != mobsOn) m.gameObject.SetActive(mobsOn);
                    m.frozen = true;
                }
                if (follow)
                {
                    var t = player.transform;
                    camPos = t.position + t.right * followOff.x + Vector3.up * followOff.y + t.forward * followOff.z;
                    camLook = t.position + t.right * followLook.x + Vector3.up * followLook.y + t.forward * followLook.z;
                }
                cam.fieldOfView = fov; cam.transform.position = camPos; cam.transform.LookAt(camLook);
            }
            IEnumerator Wait(float s) { for (float t = 0; t < s; t += Time.deltaTime) { Hold(); yield return null; } Hold(); }

            int ln = 0;
            foreach (var raw in File.ReadAllLines(script))
            {
                ln++;
                string line = raw.Split('#')[0].Trim();
                if (line.Length == 0) continue;
                var a = line.Split(new[] { ' ', '\t' }, System.StringSplitOptions.RemoveEmptyEntries);
                string err = null; float wait = 0f; string snap = null;
                try
                {
                    switch (a[0])
                    {
                        case "map":      // map <index>: přesun na mapu a úklid scény
                            map = WorldMap.All[int.Parse(a[1])]; world.EnsureMapAt(map.origin);
                            goto case "clear";
                        case "clear":
                            foreach (var g in actors) if (g != null) Destroy(g);
                            actors.Clear(); named.Clear(); showHero = false; mobsOn = false; follow = false; gameUI.enabled = false; gameUI.TestClose(); player.attackTarget = null;
                            break;
                        case "at": player.TeleportTo(P(F(a[1]), F(a[2])), a.Length > 3 ? F(a[3]) : 0f); wait = 1f; break;
                        case "mobs": mobsOn = a[1] == "1"; break;
                        case "gui": gameUI.enabled = a[1] == "1"; wait = 1.2f; break;
                        case "open": if (a[1] == "inv") gameUI.TestOpenInvOnly(); else if (a[1] == "char") gameUI.TestShowChar(true); else gameUI.TestOpen(); break;
                        // hero <povolání> <pohlaví> <level> <jméno> <výbava id:+ …> – skutečný hráč (snímky s rozhraním)
                        case "hero":
                        {
                            showHero = true;
                            var d = player.ch.data; d.job = int.Parse(a[1]); d.gender = int.Parse(a[2]); d.level = int.Parse(a[3]); d.name = a[4]; player.playerName = a[4]; d.mounted = false;
                            for (int i = 0; i < 6; i++) { d.equipment[i] = null; if (5 + i < a.Length && a[5 + i] != "-") { var e = a[5 + i].Split(':'); d.equipment[i] = new ItemInstance(e[0], 1, e.Length > 1 ? int.Parse(e[1]) : 0); } }
                            player.rig.SetJob(d.job, d.gender); player.ch.Changed(); player.RefreshLook();
                            wait = 0.5f; break;
                        }
                        // bag <id:počet:+ …>: obsah inventáře hráče
                        case "bag":
                            player.ch.data.inventory.Clear();
                            for (int i = 1; i < a.Length; i++) { var e = a[i].Split(':'); player.ch.inv.Add(new ItemInstance(e[0], e.Length > 1 ? int.Parse(e[1]) : 1, e.Length > 2 ? int.Parse(e[2]) : 0)); }
                            break;
                        // skills <cesta 1/2> <úroveň>: naučené dovednosti, první čtyři na lištu; zároveň smaže zprávy v chatu
                        case "skills":
                        {
                            var d = player.ch.data; d.skillGroup = int.Parse(a[1]); int slot = 4;
                            for (int i = 0; i < (int)SkillId.Count; i++)
                                if (DB.SkillOf((SkillId)i, d.job, d.skillGroup)) { d.skillLevels[i] = int.Parse(a[2]); if (slot < 8) d.hotbar[slot++] = new HotbarEntry { kind = 1, skill = i }; }
                            d.yang = 1284500; d.exp = DB.ExpToNext(d.level) * 62 / 100;
                            player.ch.Changed(); gameUI.TestClearChat(); break;
                        }
                        case "use": player.skillCd[(int)(SkillId)System.Enum.Parse(typeof(SkillId), a[1])] = 0f; player.UseSkill((SkillId)System.Enum.Parse(typeof(SkillId), a[1])); break;
                        case "mount": player.ch.data.horseLook = int.Parse(a[1]); player.ch.data.mounted = true; player.rig.SetMounted(true, int.Parse(a[1])); break;
                        // fight <monstrum> <vzdálenost>: skutečný boj hráče (čísla zranění, HP cíle)
                        case "fight":
                        {
                            var p = WorldMap.GroundAt(player.transform.position + player.transform.forward * F(a[2]));
                            var m = world.SpawnMonster(a[1], p, new MonsterGroup { center = p, mobIds = new[] { a[1] }, temporary = true });
                            m.frozen = true; m.transform.rotation = Quaternion.LookRotation(player.transform.position - p);
                            m.hp = Mathf.RoundToInt(m.def.hp * 0.7f); player.attackTarget = m; player.selected = m;
                            break;
                        }
                        // human <jméno> <povolání> <pohlaví> <x> <z> <směr> <vzhled koně nebo -> <výbava id:+ …>
                        case "human":
                        {
                            var go = new GameObject("promo_" + a[1]); actors.Add(go);
                            go.transform.SetPositionAndRotation(P(F(a[4]), F(a[5])), Quaternion.Euler(0, F(a[6]), 0));
                            var hr = HumanoidRig.Build(go.transform, new Color(0.45f, 0.35f, 0.3f), new Color(0.25f, 0.2f, 0.18f));
                            hr.SetJob(int.Parse(a[2]), int.Parse(a[3]));
                            var id = new string[6]; var pl = new int[6];
                            for (int i = 0; i < 6 && 8 + i < a.Length; i++) if (a[8 + i] != "-") { var e = a[8 + i].Split(':'); id[i] = e[0]; pl[i] = e.Length > 1 ? int.Parse(e[1]) : 0; }
                            hr.SetEquipment(id[0], pl[0], id[1], pl[1], id[2], id[3], id[4], id[5]);
                            if (a[7] != "-") hr.SetMounted(true, int.Parse(a[7]));
                            named[a[1]] = hr; break;
                        }
                        // mob <jméno> <id> <x> <z> <směr>
                        case "mob":
                        {
                            var go = new GameObject("promo_" + a[1]); actors.Add(go);
                            go.transform.SetPositionAndRotation(P(F(a[3]), F(a[4])), Quaternion.Euler(0, F(a[5]), 0));
                            named[a[1]] = Monster.BuildRig(go.transform, DB.Mobs[a[2]], out _); break;
                        }
                        case "move": named[a[1]].move01 = F(a[2]); break;
                        case "attack": named[a[1]].PlayAttack(int.Parse(a[2]), F(a[3])); break;   // attack <jméno> <druh> <délka>
                        case "skill":   // skill <jméno> <SkillId> <délka>
                        {
                            var s = (SkillId)System.Enum.Parse(typeof(SkillId), a[2]); var hr = (HumanoidRig)named[a[1]];
                            hr.PlaySkill(s, F(a[3])); SkillFX.Play(hr, s, DB.Skills[(int)s].color, F(a[3])); break;
                        }
                        // cam <x> <z> <výška> <cíl x> <cíl z> <cíl výška> <fov>
                        case "cam": follow = false; camPos = P(F(a[1]), F(a[2]), F(a[3])); camLook = P(F(a[4]), F(a[5]), F(a[6])); fov = F(a[7]); break;
                        // chase <vpravo> <výška> <vpřed> <cíl vpravo> <cíl výška> <cíl vpřed> <fov>: kamera vůči hráči
                        case "chase": follow = true; followOff = new Vector3(F(a[1]), F(a[2]), F(a[3])); followLook = new Vector3(F(a[4]), F(a[5]), F(a[6])); fov = F(a[7]); break;
                        case "wait": wait = F(a[1]); break;
                        case "snap": snap = a[1]; break;
                        default: err = "neznámý příkaz"; break;
                    }
                }
                catch (System.Exception e) { err = e.GetType().Name + " " + e.Message; }
                if (err != null) { log.AppendLine("FAIL řádek " + ln + ": " + line + " – " + err); continue; }
                if (wait > 0f) yield return Wait(wait);
                if (snap != null)
                {
                    Hold();
                    yield return new WaitForEndOfFrame();
                    var tex = ScreenCapture.CaptureScreenshotAsTexture();
                    File.WriteAllBytes(Path.Combine(dir, snap + ".png"), tex.EncodeToPNG());
                    log.AppendLine("ok   " + snap + " " + tex.width + "×" + tex.height + " kamera " + (camPos - map.origin).ToString("0.0"));
                    Destroy(tex);
                }
            }
            Time.captureDeltaTime = 0f;
            SettingsUI.Tips = tips;
        }

        /// <summary>Nejvyšší kvalita jen pro tento běh (bez zápisu do nastavení hráče).</summary>
        static void PromoQuality(Camera cam)
        {
            GfxQuality.ForceMax = true; GfxQuality.Apply();   // detail a normály země, odlesky vody, AO, bloom
            if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp)
            {
                urp.renderScale = 2f; urp.msaaSampleCount = 4;
                urp.shadowDistance = 130f; urp.shadowCascadeCount = 4;
                var res = typeof(UniversalRenderPipelineAsset).GetField("m_MainLightShadowmapResolution", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                res?.SetValue(urp, System.Enum.ToObject(res.FieldType, 4096));
            }
            QualitySettings.lodBias = 4f; QualitySettings.anisotropicFiltering = AnisotropicFiltering.ForceEnable;
            cam.layerCullDistances = new float[32];
            var data = cam.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true; data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing; data.antialiasingQuality = AntialiasingQuality.High;
        }
    }
}
