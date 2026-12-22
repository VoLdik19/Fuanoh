using System.Collections;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
#endif

namespace M2
{
    /// <summary>v0.29.1 (-featuretest -v0291test): plný inventář, chůze s Altem, dovednost na koni, dlouhá kniha úkolů,
    /// posily bosse po návratu, kontrola nového stavu světa a jízda na koni zblízka (třmeny).</summary>
    public partial class GameBootstrap
    {
        IEnumerator V0291Test(string dir, System.Text.StringBuilder log)
        {
            var ch = player.ch; var d = ch.data;
            void Check(bool ok, string what) => log.AppendLine((ok ? "ok   " : "FAIL ") + what);
            d.level = 70; ch.Changed(); ch.hp = ch.stats.maxHP;
            Vector3 field = WorldMap.GroundAt(new Vector3(-30f, 0, 60f));
            player.TeleportTo(field, 0f);
            yield return new WaitForSeconds(0.5f);

            // ---- jméno a lišta HP hráče na jiné mapě se nekreslí; náměstí a velká mapa
            {
                player.TeleportTo(World.TownSpawn, 0f);
                var rp = RemotePlayer.Create(77, "Testík");
                var st = new PlayerStateMsg { id = 77, name = "Testík", level = 25, hp = 100, maxHp = 100, look = LocalPlayer.LookKey(d.equipment, d.job, d.gender) };
                void Put(Vector3 p) { st.x = p.x; st.y = p.y; st.z = p.z; rp.Apply(st); }
                Put(player.Pos + new Vector3(3f, 0, 6f));
                camRig.yaw = 0f; camRig.pitch = 28f; camRig.distance = 12f;
                yield return Shot(dir, "p_same_map", 1f);
                int same = gameUI.LastPlayerLabels;
                Put(WorldMap.All[1].townSpawn);
                camRig.yaw = 90f; camRig.pitch = 5f;   // pohled směrem k Sodenu
                yield return Shot(dir, "p_other_map", 1f);
                Check(same == 2 && gameUI.LastPlayerLabels == 1, "player labels: same map " + same + ", other map " + gameUI.LastPlayerLabels);
                Object.Destroy(rp.gameObject);
                float gap = Vector3.Distance(new Vector3(player.Pos.x, 0, player.Pos.z), VillageBuilder.WellPos);
                float near = 99f; string who = "";
                foreach (var n in world.npcs) if (n != null) { float dd = Vector2.Distance(new Vector2(n.transform.position.x, n.transform.position.z), new Vector2(VillageBuilder.WellPos.x, VillageBuilder.WellPos.z)); if (dd < near) { near = dd; who = n.npcName; } }
                string block = "";
                foreach (var c in Physics.OverlapSphere(WorldMap.GroundAt(World.TownSpawn) + Vector3.up * 1.2f, 1.5f, ~0, QueryTriggerInteraction.Ignore))
                    if (!c.name.StartsWith("Terrain") && c.GetComponentInParent<Avatar>() == null) block += c.name + " ";
                bool free = block == "";
                Check(gap > 6f && near > 3f && free, "well: " + gap.ToString("0.0") + " m from spawn, nearest NPC " + who + " " + near.ToString("0.0") + " m, spawn free=" + free + " " + block);
                camRig.yaw = 325f; camRig.pitch = 35f; camRig.distance = 16f;
                yield return Shot(dir, "p_well", 1f);
                camRig.yaw = 0f; camRig.pitch = 60f; camRig.distance = 24f;
                yield return Shot(dir, "p_square", 1f);
                float mt = 0f; while (MapOverlay.Get(WorldMap.All[0]) == null && mt < 10f) { mt += Time.unscaledDeltaTime; yield return null; }
                gameUI.TestBigMap = true;
                yield return null; yield return null;
                Check(mt < 10f, "big map image ready (waited " + mt.ToString("0.0") + " s)");
                yield return Shot(dir, "p_bigmap", 0.5f);
                gameUI.TestBigMap = false;
                camRig.distance = 9f; camRig.pitch = 28f;
                player.TeleportTo(field, 0f);
                yield return new WaitForSeconds(0.5f);
            }

            // ---- plný inventář: odměna leží na zemi
            {
                var keep = new System.Collections.Generic.List<InvEntry>(d.inventory);
                string sword = DB.ForJob("crescent_sword", d.job);
                int guard = 0;
                while (ch.inv.FindFree(1) >= 0 && guard++ < 400) if (!ch.inv.Add(new ItemInstance(sword))) { d.inventory.Add(new InvEntry { slot = ch.inv.FindFree(1), item = new ItemInstance("skill_book") }); }
                int d0 = world.drops.Count, n0 = d.inventory.Count;
                player.GiveItem(new ItemInstance("precious_gem"), 0);
                yield return null;
                bool onGround = false; foreach (var g in world.drops.Values) if (g != null && Vector3.Distance(g.transform.position, player.Pos) < 3f) onGround = true;
                Check(ch.inv.FindFree(1) < 0 && world.drops.Count == d0 + 1 && onGround && d.inventory.Count == n0, "full inventory: reward dropped at feet (" + d0 + " -> " + world.drops.Count + ")");
                d.inventory.Clear(); d.inventory.AddRange(keep); ch.Changed();
            }

            // ---- dovednost v prodlevě nesesadí z koně
            {
                if (ch.FindItem("horse_medal") == null && !player.Mounted) ch.inv.Add(new ItemInstance("horse_medal"));
                player.Mount();
                yield return new WaitForSeconds(0.3f);
                float sp = ch.sp; ch.sp = 0f;
                for (int s = 0; s < (int)SkillId.Count; s++) if (DB.SkillOf((SkillId)s, d.job, d.skillGroup)) player.UseSkill((SkillId)s);
                Check(player.Mounted, "skill without SP/target keeps the player mounted");
                ch.sp = sp;
                camRig.distance = 4f; camRig.pitch = 8f;
                foreach (float yaw in new[] { 90f, 150f, 200f }) { camRig.yaw = player.transform.eulerAngles.y + yaw; yield return Shot(dir, "h_rider_" + yaw, 0.6f); }
                camRig.distance = 9f; camRig.pitch = 28f;
                player.Dismount(true);
            }

            // ---- chůze s drženým Altem
#if ENABLE_INPUT_SYSTEM
            {
                var kb = Keyboard.current ?? InputSystem.AddDevice<Keyboard>();
                IEnumerator Walk(string what, bool wantMove, params Key[] keys)
                {
                    player.TeleportTo(field, 0f); camRig.yaw = 0f;
                    yield return new WaitForSeconds(0.3f);
                    Vector3 a = player.Pos; float t = 0f;
                    while (t < 0.8f) { InputState.Change(kb, new KeyboardState(keys)); t += Time.deltaTime; yield return null; }
                    InputState.Change(kb, new KeyboardState());
                    float m = Vector3.Distance(a, player.Pos);
                    log.AppendLine("  " + what + ": " + m.ToString("0.0") + " m");
                    Check(wantMove ? m > 1.5f : m < 0.3f, "walk " + what);
                    yield return null;
                }
                yield return Walk("W", true, Key.W);
                yield return Walk("W + Alt", true, Key.W, Key.LeftAlt);
                yield return Walk("nothing", false);
                // G (náklon) a Ctrl+G (kůň) se nesmí plést
                float p0 = camRig.pitch; float tt = 0f;
                while (tt < 0.4f) { InputState.Change(kb, new KeyboardState(Key.G, Key.LeftCtrl)); tt += Time.deltaTime; yield return null; }
                InputState.Change(kb, new KeyboardState());
                Check(Mathf.Abs(camRig.pitch - p0) < 0.5f, "Ctrl+G does not tilt the camera");
                yield return null;
                if (player.Mounted) player.Dismount(true);
            }
#endif

            // ---- dlouhá kniha úkolů se vejde na obrazovku
            {
                int added = 0;
                foreach (var q in Quests.Sides) { var s = Quests.SideState(d, q.id, true); if (s.state == 0) { s.state = 1; added++; } }
                gameUI.TestQuestLog(true);
                yield return Shot(dir, "q_questlog_long", 0.6f);
                var r = gameUI.TestQuestLogRect;
                float h = Screen.height / SettingsUI.GuiScale;
                log.AppendLine("  quests active=" + Quests.Active(d).Count + " window " + r.height.ToString("0") + " of " + h.ToString("0") + ", content " + gameUI.TestQuestLogNeed.ToString("0"));
                Check(added > 5 && r.yMax <= h && gameUI.TestQuestLogNeed > r.height, "long quest log stays on screen and scrolls");
                gameUI.TestQuestLog(false);
            }

            // ---- boss po návratu a vyléčení znovu volá posily
            {
                Vector3 c = WorldMap.GroundAt(new Vector3(-60f, 0, 90f));
                var g = new MonsterGroup { center = c, mobIds = new[] { "boss_wolf_king" }, temporary = true };
                player.TeleportTo(c + new Vector3(0, 0, -6f), 0f);
                yield return new WaitForSeconds(0.5f);
                var boss = world.SpawnMonster("boss_wolf_king", c, g);
                int Wolves() { int n = 0; foreach (var m in world.monsters.Values) if (m != null && !m.dead && m.def.id == "alpha_blue_wolf" && Vector3.Distance(m.transform.position, boss.transform.position) < 25f) n++; return n; }
                int[] came = new int[2];
                for (int round = 0; round < 2; round++)
                {
                    int w0 = Wolves();
                    boss.ApplyDamage(Mathf.CeilToInt(boss.hp - boss.MaxHp * 0.45f), player, 0f);
                    yield return new WaitForSeconds(0.3f);
                    came[round] = Wolves() - w0;
                    if (round == 1) break;
                    foreach (var m in new System.Collections.Generic.List<Monster>(world.monsters.Values)) if (m != null && m.def.id == "alpha_blue_wolf") world.RemoveMonster(m);
                    player.TeleportTo(field + new Vector3(90f, 0, -40f), 0f);
                    float t = 0f, said = 0f; while (t < 30f && boss != null && boss.HP01 < 0.999f)
                    {
                        t += Time.deltaTime;
                        if (t > said) { said += 5f; log.AppendLine("  t=" + t.ToString("0.0") + " boss " + boss.state + " hp=" + boss.HP01.ToString("0.00") + " pos=" + boss.transform.position.ToString("0") + " target=" + (boss.target != null) + " player=" + player.Pos.ToString("0") + " dead=" + player.IsDead + " map=" + (boss.Map != null ? boss.Map.name : "-") + " near=" + world.AnyAvatarNear(boss.transform.position, 90f) + " avatars=" + world.avatars.Count + " auth=" + world.authority + " active=" + boss.isActiveAndEnabled + " frozen=" + boss.frozen + " asleep=" + boss.asleep + " ts=" + Time.timeScale + " f=" + Time.frameCount); }
                        ch.hp = ch.stats.maxHP; yield return null; }
                    yield return new WaitForSeconds(1f);
                    log.AppendLine("  boss healed after " + t.ToString("0.0") + " s");
                    player.TeleportTo(c + new Vector3(0, 0, -6f), 0f); ch.hp = ch.stats.maxHP;
                    yield return new WaitForSeconds(0.3f);
                }
                Check(came[0] > 0 && came[1] > 0, "boss summons again after reset (" + came[0] + ", " + came[1] + ")");
                if (boss != null) world.RemoveMonster(boss);
            }
            log.AppendLine("v0291 test done");
        }
    }
}
