using System.Collections;
using UnityEngine;

namespace M2
{
    /// <summary>v0.27.1 (-featuretest -v0271test): cesta k monstru za palisádou, následování hráče, menu a obrys hráče,
    /// štít u ninji ze starého savu, boss hudba až v aréně, úder kovadliny, Stařenka z boku, kurzor v chatu.</summary>
    public partial class GameBootstrap
    {
        IEnumerator V0271Test(string dir, System.Text.StringBuilder log)
        {
            var ch = player.ch; var d = ch.data;
            void Check(bool ok, string what) => log.AppendLine((ok ? "ok   " : "FAIL ") + what);
            d.level = 30; ch.Changed();
            world.EnsureAll();
            yield return new WaitForSeconds(0.5f);
            var m0 = WorldMap.At(World.TownSpawn);
            float R = WorldMap.VillageRadius;
            Vector3 C(float deg, float r) { float a = deg * Mathf.Deg2Rad; return m0.Ground(new Vector3(Mathf.Sin(a) * r, 0, Mathf.Cos(a) * r)); }

            // ---- cesta k monstru za palisádou (brána je o 45° dál)
            foreach (float deg in new[] { 45f, 135f })
            {
                Vector3 inside = C(deg, R - 5f), outside = C(deg, R + 7f);
                var g = new MonsterGroup { center = outside, mobIds = new[] { "wolf" }, temporary = true };
                var wolf = world.SpawnMonster("wolf", outside, g);
                wolf.frozen = true;
                player.TeleportTo(inside, deg);
                yield return new WaitForSeconds(0.5f);
                var direct = PathFind.Find(inside, outside, 0.4f);
                log.AppendLine("Path " + deg + "°: " + (direct != null ? direct.Count + " bodů" : "null") + " searches=" + PathFind.Searches + " failed=" + PathFind.Failed);
                player.attackTarget = wolf;
                float t0 = Time.time, best = 999f;
                while (Time.time - t0 < 40f)
                {
                    if (player.attackTarget == null) player.attackTarget = wolf;
                    best = Mathf.Min(best, Vector3.Distance(player.transform.position, wolf.transform.position));
                    if (best < 3.5f) break;
                    yield return null;
                }
                log.AppendLine("  reached in " + (Time.time - t0).ToString("0.0") + " s, min dist " + best.ToString("0.0"));
                Check(best < 3.5f, "walks around palisade to wolf at " + deg + "°");
                if (deg == 45f) yield return Shot(dir, "z01_palisade_target", 0.2f);
                player.attackTarget = null;
                world.RemoveMonster(wolf);
            }

            // ---- tábor vojevůdce v Údolí: monstrum uvnitř, hráč za palisádou naproti vchodu
            {
                var vm = WorldMap.All[WorldMap.ValleyIndex];
                world.EnsureMapAt(vm.origin);
                Vector3 c = vm.Ground(vm.origin + WorldMap.BossWarlordLocal);
                float face = Mathf.Atan2(-WorldMap.BossWarlordLocal.x, -WorldMap.BossWarlordLocal.z) * Mathf.Rad2Deg;
                float back = (face + 180f) * Mathf.Deg2Rad;
                Vector3 outside = vm.Ground(c + new Vector3(Mathf.Sin(back), 0, Mathf.Cos(back)) * 21f);
                Vector3 inside = vm.Ground(c + new Vector3(Mathf.Sin(back), 0, Mathf.Cos(back)) * 9f);
                var g = new MonsterGroup { center = inside, mobIds = new[] { "wolf" }, temporary = true };
                var wolf = world.SpawnMonster("wolf", inside, g);
                wolf.frozen = true;
                foreach (var mm in world.monsters.Values) if (mm != null && Vector3.Distance(mm.transform.position, c) < 60f) mm.frozen = true;   // Gorthak a orkové netestují boj
                player.TeleportTo(outside, 0f);
                yield return new WaitForSeconds(1f);
                int f0 = PathFind.Failed;
                {
                    float fa = face * Mathf.Deg2Rad;
                    Vector3 gate = vm.Ground(c + new Vector3(Mathf.Sin(fa), 0, Mathf.Cos(fa)) * 22f);
                    void Diag(string n, Vector3 A, Vector3 B, int lim)
                    {
                        var pp = PathFind.Find(A, B, 0.4f, lim);
                        string end = pp != null && pp.Count > 0 ? (Vector3.Distance(pp[pp.Count - 1], B)).ToString("0.0") : "-";
                        log.AppendLine("  diag " + n + " lim " + lim + ": " + (pp == null ? "null" : pp.Count + " pts") + " partial=" + PathFind.LastPartial + " endDist=" + end + " " + PathFind.LastMs.ToString("0") + " ms");
                    }
                    Diag("outside->inside", outside, inside, 5000);
                    Diag("outside->inside", outside, inside, 40000);
                    Diag("gate->inside", gate, inside, 40000);
                    Diag("outside->gate", outside, gate, 40000);
                    log.AppendLine("  blocked inside=" + PathFind.Blocked(inside, 0.4f) + " gate=" + PathFind.Blocked(gate, 0.4f) + " center=" + PathFind.Blocked(c, 0.4f));
                    for (int k = 12; k <= 20; k += 2) { Vector3 q = vm.Ground(c + new Vector3(Mathf.Sin(fa), 0, Mathf.Cos(fa)) * k); log.AppendLine("  entrance r" + k + " blocked=" + PathFind.Blocked(q, 0.4f)); }
                }
                player.attackTarget = wolf;
                float t0 = Time.time, best = 999f;
                float nextLog = 0f;
                while (Time.time - t0 < 50f)
                {
                    if (player.attackTarget == null) player.attackTarget = wolf;
                    best = Mathf.Min(best, Vector3.Distance(player.transform.position, wolf.transform.position));
                    if (best < 3.5f) break;
                    if (Time.time - t0 > nextLog && nextLog < 12f) { nextLog += 1f; log.AppendLine("  t" + nextLog + " dist " + Vector3.Distance(player.transform.position, wolf.transform.position).ToString("0.0") + " pts " + player.PathPoints + " plans " + LocalPlayer.TestPathPlans + " partial " + PathFind.LastPartial + " target " + (player.attackTarget != null)); }
                    yield return null;
                }
                {
                    var pp = player.transform.position;
                    log.AppendLine("  stuck at " + (pp - c) + " y " + pp.y.ToString("0.00") + " wolf y " + wolf.transform.position.y.ToString("0.00") + " clear " + PathFind.Clear(pp, wolf.transform.position, 0.35f));
                    foreach (var col in Physics.OverlapSphere(pp + Vector3.up * 0.9f, 2.2f, ~0, QueryTriggerInteraction.Ignore))
                        if (!(col is CharacterController)) log.AppendLine("    col " + col.name + " (" + col.GetType().Name + ") layer " + col.gameObject.layer + " parent " + (col.transform.parent ? col.transform.parent.name : "-") + " b " + col.bounds.min.ToString("0.00") + "-" + col.bounds.max.ToString("0.00"));
                }
                log.AppendLine("Path warlord camp: reached in " + (Time.time - t0).ToString("0.0") + " s, min dist " + best.ToString("0.0") + ", failed searches " + (PathFind.Failed - f0) + ", last search " + PathFind.LastMs.ToString("0.0") + " ms");
                Check(best < 3.5f, "walks around warlord palisade to the entrance");
                yield return Shot(dir, "z02_warlord_camp", 0.2f);
                player.attackTarget = null;
                world.RemoveMonster(wolf);
            }

            // ---- jiný hráč: obrys, menu a následování
            var town = World.TownSpawn;
            player.TeleportTo(town, 0f);
            var rp = RemotePlayer.Create(77, "Testík");
            var st = new PlayerStateMsg { id = 77, name = "Testík", level = 25, hp = 100, maxHp = 100, look = LocalPlayer.LookKey(d.equipment, d.job, d.gender) };
            void Put(Vector3 p) { st.x = p.x; st.y = p.y; st.z = p.z; rp.Apply(st); }
            Put(town + new Vector3(3f, 0, 3f));
            yield return new WaitForSeconds(0.6f);
            player.testHoverPlayer = rp;
            yield return Shot(dir, "z10_player_hover", 0.4f);
            Check(rp.GetComponent<Outline>() != null && rp.GetComponent<Outline>().Shown, "hovered player has outline");
            player.testHoverPlayer = null;
            gameUI.OpenPlayerMenu(rp);
            yield return Shot(dir, "z11_player_menu", 0.4f);
            Check(gameUI.TestMenuTarget == rp, "player menu open");
            player.Follow(rp);
            Check(player.followTarget == rp, "follow started");
            gameUI.OpenPlayerMenu(null);
            Vector3 p0 = town + new Vector3(3f, 0, 3f);
            for (int i = 1; i <= 8; i++)
            {
                Put(WorldMap.GroundAt(p0 + new Vector3(i * 2.5f, 0, i * 1.5f)));
                yield return new WaitForSeconds(0.5f);
            }
            yield return new WaitForSeconds(3f);
            float fd = Vector3.Distance(player.transform.position, rp.Pos);
            log.AppendLine("Follow distance " + fd.ToString("0.0"));
            Check(fd < 4.5f, "follower keeps up");
            player.StopFollow(false);
            Check(player.followTarget == null, "follow stopped");
            Object.Destroy(rp.gameObject);

            // ---- ninja se štítem ze starého savu
            {
                int job = d.job; var oldShield = d.equipment[(int)EquipSlot.Shield];
                d.job = DB.JobNinja;
                d.equipment[(int)EquipSlot.Shield] = new ItemInstance("battle_shield", 1);
                int n = LocalPlayer.DropDisallowedGear(ch);
                Check(n == 1 && d.equipment[(int)EquipSlot.Shield] == null, "ninja shield moved to inventory");
                Check(!DB.SlotUsable(DB.JobNinja, EquipSlot.Shield), "ninja has no shield slot");
                d.job = job; d.equipment[(int)EquipSlot.Shield] = oldShield; ch.Changed();
            }

            // ---- boss hudba až v aréně
            {
                var nev = WorldMap.All[Dungeon.MapIndex];
                Check(Music.InBossRoom(nev, nev.origin + Dungeon.BossLocal) && !Music.InBossRoom(nev, nev.origin + new Vector3(30f, 0, 17f)), "Nevreth boss music only in throne hall");
                var mine = WorldMap.All[Mine.MapIndex];
                Check(Music.InBossRoom(mine, mine.origin + Mine.BossLocal) && !Music.InBossRoom(mine, mine.origin + Mine.EntranceLocal), "mine boss music only in boss hall");
                Check(Music.LairArena < 20f, "lair music radius " + Music.LairArena);
            }

            // ---- kovář a Stařenka
            Check(Sfx.HasFile(SfxId.Anvil), "anvil sound file");
            {
                var smith = FindNpc(NpcKind.Blacksmith);
                player.TeleportTo(smith.transform.position + smith.transform.forward * 6f, 0f);
                int a0 = Npc.TestAnvil, s0 = Npc.TestSparks;
                yield return new WaitForSeconds(5f);
                int near = Npc.TestAnvil - a0;
                // hlavní menu: svět běží, ale hráč v něm není
                world.local = null; a0 = Npc.TestAnvil; s0 = Npc.TestSparks;
                yield return new WaitForSeconds(5f);
                int menuHits = Npc.TestAnvil - a0, menuSparks = Npc.TestSparks - s0;
                world.local = player;
                Check(near > 0 && menuHits == 0 && menuSparks > 0, "anvil sound near smith=" + near + ", in menu=" + menuHits + " (sparks " + menuSparks + ")");
            }
            var old = FindNpc(NpcKind.OldWoman);
            if (old != null)
            {
                player.TeleportTo(old.transform.position + old.transform.forward * 6f, 0f);
                yield return new WaitForSeconds(1.5f);
                var camGo = new GameObject("oldCam"); var cam = camGo.AddComponent<Camera>();
                cam.enabled = false; cam.fieldOfView = 30f; cam.nearClipPlane = 0.05f;
                var rt = new RenderTexture(520, 620, 24); cam.targetTexture = rt;
                var tex = new Texture2D(520, 620, TextureFormat.RGB24, false);
                Vector3 c = old.transform.position + Vector3.up * 0.8f;
                foreach (var (ang, name) in new[] { (90f, "z20_old_woman_side"), (-90f, "z21_old_woman_side2"), (30f, "z22_old_woman_front") })
                {
                    Vector3 dv = Quaternion.Euler(0, old.transform.eulerAngles.y + ang, 0) * Vector3.forward;
                    cam.transform.position = c + dv * 4.2f + Vector3.up * 0.2f;
                    cam.transform.LookAt(c);
                    yield return new WaitForEndOfFrame();
                    cam.Render();
                    RenderTexture.active = rt; tex.ReadPixels(new Rect(0, 0, 520, 620), 0, 0); RenderTexture.active = null;
                    System.IO.File.WriteAllBytes(System.IO.Path.Combine(dir, name + ".png"), tex.EncodeToPNG());
                }
                Object.Destroy(camGo); rt.Release();
            }
            else Check(false, "old woman found");

            // ---- kurzor v chatu
            player.TeleportTo(town, 0f);
            gameUI.TestOpenChat();
            yield return Shot(dir, "z30_chat_caret", 0.15f);
            log.AppendLine("v0271 test done");
        }
    }
}
