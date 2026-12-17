using System.Collections;
using UnityEngine;

namespace M2
{
    /// <summary>Rychlý vizuální test (-featuretest &lt;složka&gt; -looktest): kůň v klidu a ve cvalu, země na všech mapách.</summary>
    public partial class GameBootstrap
    {
        /// <summary>v0.22.0: portréty postav vlastní kamerou (4 pohledy, list 4 × 2).</summary>
        IEnumerator Portraits(string dir, System.Collections.Generic.List<Transform> rigs, string tag)
        {
            yield return new WaitForSeconds(0.6f);
            var cg = new GameObject("PortraitCam"); var cam = cg.AddComponent<Camera>();
            cam.enabled = false; cam.nearClipPlane = 0.03f; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.55f, 0.6f, 0.66f);
            var lg = new GameObject("PortraitLight").AddComponent<Light>(); lg.type = LightType.Point; lg.range = 6f; lg.intensity = 2.5f;
            const int W = 512, Hh = 640;
            var rt = new RenderTexture(W, Hh, 24); cam.targetTexture = rt;
            var sheet = new Texture2D(W * 4, Hh * 2, TextureFormat.RGB24, false);
            var tile = new Texture2D(W, Hh, TextureFormat.RGB24, false);
            string[] views = { "front", "side", "back", "face" };
            for (int v = 0; v < views.Length; v++)
            {
                for (int i = 0; i < rigs.Count; i++)
                {
                    var hr = rigs[i].GetComponentInChildren<HumanoidRig>();
                    var fwd = rigs[i].forward;
                    var dirV = v == 0 || v == 3 ? fwd : v == 1 ? Quaternion.Euler(0, 70f, 0) * fwd : -fwd;
                    if (v == 3)
                    {
                        var hp = hr.head.position + Vector3.up * 0.12f;
                        cam.fieldOfView = 24f; cam.transform.position = hp + dirV * 1.1f + Vector3.up * 0.05f; cam.transform.LookAt(hp);
                    }
                    else
                    {
                        var c = rigs[i].position + Vector3.up * 1.05f;
                        cam.fieldOfView = 34f; cam.transform.position = c + dirV * 3.6f + Vector3.up * 0.25f; cam.transform.LookAt(c);
                    }
                    lg.transform.position = cam.transform.position + Vector3.up * 0.6f;
                    // ostatní postavy schovat, ať nepřekáží
                    for (int j = 0; j < rigs.Count; j++) rigs[j].gameObject.SetActive(j == i);
                    yield return null;
                    cam.Render();
                    RenderTexture.active = rt; tile.ReadPixels(new Rect(0, 0, W, Hh), 0, 0); RenderTexture.active = null;
                    sheet.SetPixels((i / 2) * W, (1 - i % 2) * Hh, W, Hh, tile.GetPixels());
                }
                System.IO.File.WriteAllBytes(System.IO.Path.Combine(dir, tag + "_" + views[v] + ".png"), sheet.EncodeToPNG());
            }
            foreach (var r in rigs) r.gameObject.SetActive(true);
            cam.targetTexture = null; Destroy(rt); Destroy(cg); Destroy(lg.gameObject); Destroy(sheet); Destroy(tile);
        }

        /// <summary>G2 (v0.14.0): všechna 4 povolání × 2 pohlaví s nejslabší a nejlepší výbavou, zepředu, zezadu a zblízka.</summary>
        IEnumerator GearLineup(string dir, System.Text.StringBuilder log)
        {
            ItemDef Pick(ItemType t, int job, bool top, int kind = -1)
            {
                ItemDef best = null;
                foreach (var it in DB.Items.Values)
                {
                    if (it.type != t || !it.AllowsJob(job) || (kind >= 0 && it.weaponKind != kind)) continue;
                    if (best == null || (top ? it.level > best.level : it.level < best.level)) best = it;
                }
                return best;
            }
            var pt = player.transform;
            player.TeleportTo(WorldMap.All[0].origin + new Vector3(110f, 0, 130f), 0f);
            yield return new WaitForSeconds(0.3f);
            var hidden = new System.Collections.Generic.List<Renderer>();
            foreach (var rr in player.GetComponentsInChildren<Renderer>()) if (rr.enabled) { rr.enabled = false; hidden.Add(rr); }
            var root = new GameObject("GearLineup").transform;
            var rigs = new System.Collections.Generic.List<Transform>();
            for (int tier = 0; tier < 2; tier++)
            {
                bool top = tier == 1;
                foreach (Transform c in root) Destroy(c.gameObject);
                rigs.Clear();
                var sb = new System.Text.StringBuilder();
                for (int job = 0; job < 4; job++)
                    for (int g = 0; g < 2; g++)
                    {
                        int i = job * 2 + g;
                        var go = new GameObject("rig" + i).transform;
                        go.SetParent(root, false);
                        go.position = WorldMap.GroundAt(pt.position + pt.forward * 6f + pt.right * (i - 3.5f) * 1.15f);
                        go.rotation = Quaternion.Euler(0, pt.eulerAngles.y + 180f, 0);
                        var rig = HumanoidRig.Build(go, Color.gray, new Color(0.25f, 0.2f, 0.18f));
                        rig.SetJob(job, g);
                        int kind = job == DB.JobShaman ? (top ? 2 : 1) : job == DB.JobNinja ? (top && g == 1 ? 4 : 3) : -1;
                        var w = Pick(ItemType.Weapon, job, top, kind);
                        var ar = Pick(ItemType.Armor, job, top); var he = Pick(ItemType.Helmet, job, top);
                        var sh = Pick(ItemType.Shield, job, top); var so = Pick(ItemType.Shoes, job, top); var br = Pick(ItemType.Bracelet, job, top);
                        rig.SetEquipment(w?.id, top ? 9 : 0, ar?.id, top ? 9 : 0, he?.id, sh?.id, so?.id, br?.id);
                        rigs.Add(go);
                        if (g == 0) sb.Append(" job" + job + "=" + w?.id + "/" + ar?.id + "/" + he?.id + "/" + (sh != null ? sh.id : "-"));
                    }
                log.AppendLine("Gear " + (top ? "top" : "low") + ":" + sb);
                camRig.yaw = pt.eulerAngles.y; camRig.pitch = 8f; camRig.distance = 3.2f;
                yield return Shot(dir, top ? "g01_gear_top_front" : "g00_gear_low_front", 1.0f);
                if (top)
                {
                    foreach (var r in rigs) r.rotation = Quaternion.Euler(0, pt.eulerAngles.y, 0);
                    yield return Shot(dir, "g02_gear_top_back", 0.5f);
                    foreach (var r in rigs) r.rotation = Quaternion.Euler(0, pt.eulerAngles.y + 150f, 0);
                    // zblízka po dvojicích (muž + žena jednoho povolání)
                    camRig.distance = 1.4f;
                    for (int job = 0; job < 4; job++)
                    {
                        for (int i = 0; i < rigs.Count; i++) rigs[i].gameObject.SetActive(i / 2 == job);
                        var mid = (rigs[job * 2].position + rigs[job * 2 + 1].position) * 0.5f;
                        foreach (var r in rigs) r.position += pt.right * Vector3.Dot(pt.position - mid, pt.right) + pt.forward * -2.6f;
                        yield return Shot(dir, "g1" + job + "_gear_top_job" + job, 0.5f);
                        foreach (var r in rigs) r.position -= pt.right * Vector3.Dot(pt.position - mid, pt.right) + pt.forward * -2.6f;
                    }
                    // v0.22.0: portréty vlastní kamerou (celá postava a hlava zepředu, z boku a zezadu; s helmou i bez)
                    foreach (var r in rigs) { r.gameObject.SetActive(true); r.rotation = Quaternion.Euler(0, pt.eulerAngles.y + 180f, 0); }
                    yield return Portraits(dir, rigs, "p0_helm");
                    for (int i = 0; i < rigs.Count; i++)
                    {
                        int job = i / 2;
                        var hr = rigs[i].GetComponentInChildren<HumanoidRig>();
                        int kind = job == DB.JobShaman ? 2 : job == DB.JobNinja ? (i % 2 == 1 ? 4 : 3) : -1;
                        hr.SetEquipment(Pick(ItemType.Weapon, job, true, kind)?.id, 9, Pick(ItemType.Armor, job, true)?.id, 9, null, Pick(ItemType.Shield, job, true)?.id,
                                        Pick(ItemType.Shoes, job, true)?.id, Pick(ItemType.Bracelet, job, true)?.id);
                    }
                    yield return Portraits(dir, rigs, "p1_nohelm");
                }
            }
            Destroy(root.gameObject);
            foreach (var rr in hidden) if (rr != null) rr.enabled = true;
        }

        IEnumerator LookTest(string dir, System.Text.StringBuilder log)
        {
            var ch = player.ch;
            // obchod (mřížka), kovář (2 × 1), slot zbraně, panel F3
            GameUI.ShowStats = true;
            foreach (var n in world.npcs)
                if (n != null && n.kind == NpcKind.WeaponShop && WorldMap.At(n.transform.position).index == 0)
                { player.TeleportTo(n.transform.position + n.transform.forward * 3f, n.transform.eulerAngles.y + 180f); gameUI.TestOpenShop(n); break; }
            yield return Shot(dir, "u00_shop_grid", 1.5f);
            gameUI.TestOpenShop(null);
            foreach (var n in world.npcs)
                if (n != null && n.kind == NpcKind.Blacksmith && WorldMap.At(n.transform.position).index == 0)
                { player.TeleportTo(n.transform.position + n.transform.forward * 3f, n.transform.eulerAngles.y + 180f); gameUI.TestOpenSmith(ch.data.equipment[0], n); break; }
            yield return Shot(dir, "u01_smith_2x1", 0.8f);
            gameUI.TestOpenSmith(null);
            GameUI.ShowStats = false;
            // ikony materiálů a lektvarů v inventáři + jejich tvary na zemi
            {
                var ids = new[] { "red_potion_s", "red_potion_m", "red_potion_l", "blue_potion_l", "mat_wolf_claw", "mat_boar_tusk", "mat_bear_gall", "mat_black_ore", "enchant_item", "reinforce_item", "blessing_scroll", "skill_book", "precious_gem" };
                foreach (var id in ids) ch.inv.Add(new ItemInstance(id, 3));
                var pt = player.transform;
                for (int i = 0; i < ids.Length; i++)
                {
                    float row = i < 7 ? 0f : 1f, col = i < 7 ? i - 3f : i - 10f;
                    world.SpawnDrop(new ItemInstance(ids[i]), 0, pt.position - pt.forward * (1.2f + row * 0.9f) + pt.right * col * 0.6f, 0);
                }
                gameUI.TestShowInv(true);
                yield return Shot(dir, "u02_items", 1.2f);
                gameUI.TestShowInv(false);
                // v0.13.1: sjednocené modely předmětů na zemi – všechny lektvary (S / M / L), knihy, svitky, šperky a výbava nízké i nejvyšší úrovně
                foreach (var g in new System.Collections.Generic.List<GroundItem>(world.drops.Values)) if (g != null) world.RemoveDrop(g.id, true);
                var rows = new[]
                {
                    new[] { "red_potion_s", "red_potion_m", "red_potion_l", "blue_potion_s", "blue_potion_m", "blue_potion_l" },
                    new[] { "green_potion_s", "green_potion_m", "green_potion_l", "purple_potion_s", "purple_potion_m", "purple_potion_l" },
                    new[] { "skill_book", "master_book", "precious_gem", "town_scroll", "blessing_scroll", "enchant_item" },
                    new[] { "mat_wolf_claw", "mat_boar_tusk", "mat_bear_gall", "mat_black_ore", "gold_necklace", "silver_earrings" },
                    new[] { "sword", "seal_sword", "battle_shield", "temple_shield", "monk_plate", "tiger_plate" },
                };
                player.TeleportTo(WorldMap.All[0].origin + new Vector3(110f, 0, 130f), 0f);
                yield return new WaitForSeconds(0.3f);
                var hidden = new System.Collections.Generic.List<Renderer>();   // postava by zakrývala předměty
                foreach (var rr in player.GetComponentsInChildren<Renderer>()) if (rr.enabled) { rr.enabled = false; hidden.Add(rr); }
                for (int r = 0; r < rows.Length; r++)
                    for (int c = 0; c < rows[r].Length; c++)
                        world.SpawnDrop(new ItemInstance(rows[r][c]), 0, WorldMap.GroundAt(pt.position + pt.forward * ((3 - r) * 0.85f) + pt.right * (c - 2.5f) * 0.8f), 0);
                camRig.yaw = pt.eulerAngles.y; camRig.pitch = 45f; camRig.distance = 4.6f;
                yield return Shot(dir, "u03_ground_models", 1.2f);
                camRig.pitch = 20f; camRig.distance = 3.0f;
                yield return Shot(dir, "u04_ground_models_low", 0.6f);
                foreach (var rr in hidden) if (rr != null) rr.enabled = true;
                foreach (var g in new System.Collections.Generic.List<GroundItem>(world.drops.Values)) if (g != null) world.RemoveDrop(g.id, true);
            }
            yield return GearLineup(dir, log);
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-uionly") >= 0) yield break;
            ch.inv.Add(new ItemInstance("horse_medal"));
            var medal = ch.FindItem("horse_medal");
            if (medal != null) player.UseItem(medal);
            yield return new WaitForSeconds(0.3f);
            if (!player.Mounted) player.ToggleMount();
            yield return new WaitForSeconds(0.3f);
            var horse = player.GetComponentInChildren<QuadrupedRig>();
            log.AppendLine("mounted=" + player.Mounted + " horseNeck=" + (horse != null && horse.neck != null) + " shins=" + (horse != null && horse.shins[0] != null));
            var start = WorldMap.All[0].townSpawn + new Vector3(0, 0, 70f);
            player.TeleportTo(start, 90f);
            camRig.yaw = 0f; camRig.pitch = 12f; camRig.distance = 5.5f;
            yield return Shot(dir, "l00_horse_idle", 2.5f);
            MoveDestField.SetValue(player, (Vector3?)(start + Vector3.right * 200f));
            for (int i = 0; i < 4; i++) { camRig.yaw = 0f; yield return Shot(dir, "l01_horse_run_" + i, i == 0 ? 1.0f : 0.13f); }
            MoveDestField.SetValue(player, null);
            player.ToggleMount();
            // bloom: vypnuto / jemný / výrazný v Nevrethu (pochodně) a na louce (obloha nesmí zářit)
            {
                gameUI.TestSettings(false); gameUI.TestClose();
                int keep = GfxQuality.Bloom;
                var spots = new System.Collections.Generic.List<(string, Vector3)>();
                foreach (var m in WorldMap.All) if (m.IsDungeon) { spots.Add(("nevreth", m.townSpawn)); break; }
                spots.Add(("meadow", WorldMap.All[0].origin + new Vector3(110f, 0, 130f)));
                foreach (var (nm, pos) in spots)
                {
                    player.TeleportTo(pos, 0f);
                    camRig.yaw = 0f; camRig.pitch = 10f; camRig.distance = 6f;
                    for (int i = 0; i < 3; i++) { GfxQuality.Bloom = i; yield return Shot(dir, "b_" + nm + "_" + i, i == 0 ? 2f : 0.6f); }
                }
                GfxQuality.Bloom = keep;
            }
            // v0.12.3 (S5): budovy z Blenderu – domy a brána Reeky, ohrada, hradby, brána a věž Sodenu
            {
                gameUI.TestSettings(false); gameUI.TestClose();
                var reeka = WorldMap.All[0];
                float R = WorldMap.VillageRadius;
                var spots = new System.Collections.Generic.List<(string, Vector3, float, float, float)>
                {
                    ("s5_reeka_houses", reeka.origin + new Vector3(0, 0, 6f), 25f, 22f, 16f),
                    ("s5_reeka_gate", reeka.origin + new Vector3(0, 0, R - 12f), 0f, 12f, 9f),
                    ("s5_paddock", reeka.origin + new Vector3(-29f, 0, 0f), 0f, 25f, 11f),
                };
                foreach (var m in WorldMap.All)
                    if (m.villageMusic == "soden_rock_village")
                    {
                        spots.Add(("s5_soden_gate", m.origin + new Vector3(0, 0, m.villageRadius - 14f), 0f, 12f, 12f));
                        spots.Add(("s5_soden_tower", m.origin + new Vector3(m.villageRadius - 12f, 0, m.villageRadius - 12f), 45f, 15f, 12f));
                        spots.Add(("s5_soden_houses", m.origin + new Vector3(0, 0, -4f), 160f, 22f, 16f));
                    }
                foreach (var (nm, pos, yaw, pitch, dist) in spots)
                {
                    player.TeleportTo(pos, yaw);
                    camRig.yaw = yaw; camRig.pitch = pitch; camRig.distance = dist;
                    yield return Shot(dir, nm, 2f);
                }
            }
            // v0.12.4: doupata bossů, zlomená pečeť, minimapa a velká mapa, záložka Ovládání
            {
                gameUI.TestSettings(false); gameUI.TestClose();
                var spots = new System.Collections.Generic.List<(string, Vector3, float, float, float)>
                {
                    ("v124_lair_wolf", WorldMap.BossWolfLair + new Vector3(0, 0, -20f), 0f, 30f, 22f),
                    ("v124_lair_ape", WorldMap.BossApeLair + new Vector3(0, 0, -20f), 0f, 30f, 22f),
                    ("v124_lair_captain", WorldMap.BossCaptainLair + new Vector3(0, 0, -20f), 0f, 30f, 22f),
                    ("v124_seal", Quests.SealPos + new Vector3(0, 0, -9f), 0f, 28f, 14f),
                    ("v124_minimap_reeka", WorldMap.All[0].origin + new Vector3(0, 0, 8f), 0f, 35f, 14f),
                };
                foreach (var (nm, pos, yaw, pitch, dist) in spots)
                {
                    player.TeleportTo(pos, yaw);
                    camRig.yaw = yaw; camRig.pitch = pitch; camRig.distance = dist;
                    yield return Shot(dir, nm, 2.5f);
                }
                Debug.Log("[LOOK] map overlay build ms=" + MapOverlay.LastBuildMs);
                gameUI.TestBigMap = true;
                yield return Shot(dir, "v124_bigmap_reeka", 1f);
                gameUI.TestBigMap = false;
                // šipka hráče musí zůstat ve středu minimapy i při natočení a zvětšeném UI
                {
                    int keepScale = SettingsUI.UiScaleIndex;
                    foreach (var (sc, yaw) in new[] { (1, 135f), (3, 250f) })
                    {
                        SettingsUI.UiScaleIndex = sc;
                        player.TeleportTo(WorldMap.All[0].origin + new Vector3(0, 0, 8f), yaw);
                        camRig.yaw = yaw;
                        yield return Shot(dir, "v124_arrow_s" + sc + "_y" + (int)yaw, 1.5f);
                        gameUI.TestBigMap = true;
                        yield return Shot(dir, "v124_arrow_big_s" + sc + "_y" + (int)yaw, 0.8f);
                        gameUI.TestBigMap = false;
                    }
                    SettingsUI.UiScaleIndex = keepScale;
                }
                SettingsUI.TestTab(2); gameUI.TestSettings(true);
                yield return Shot(dir, "v124_settings_controls", 1f);
                gameUI.TestSettings(false); gameUI.TestClose(); SettingsUI.TestTab(0);
            }
            // v0.12.3 (D2): rozhraní 130 % a barvy pro barvoslepé
            {
                int keepScale = SettingsUI.UiScaleIndex; bool keepCb = SettingsUI.ColorBlind;
                SettingsUI.UiScaleIndex = 3; SettingsUI.ColorBlind = true;
                player.TeleportTo(WorldMap.All[0].origin + new Vector3(110f, 0, 130f), 0f);
                camRig.yaw = 0f; camRig.pitch = 30f; camRig.distance = 9f;
                gameUI.TestOpen(); gameUI.TestSettings(true);
                yield return Shot(dir, "a11y_ui130", 2f);
                gameUI.TestSettings(false); gameUI.TestClose();
                SettingsUI.UiScaleIndex = keepScale; SettingsUI.ColorBlind = keepCb;
            }
            // země zblízka i zdálky na každé mapě
            foreach (var m in WorldMap.All)
            {
                var p = m.IsDungeon ? m.townSpawn : m.origin + new Vector3(110f, 0, 130f);
                player.TeleportTo(p, 45f);
                camRig.yaw = 45f; camRig.pitch = 35f; camRig.distance = 7f;
                yield return Shot(dir, "l1" + m.index + "_ground_near", 2f);
                if (!m.IsDungeon) { camRig.pitch = 20f; camRig.distance = 22f; yield return Shot(dir, "l1" + m.index + "_ground_far", 0.8f); }
            }
        }
    }
}

