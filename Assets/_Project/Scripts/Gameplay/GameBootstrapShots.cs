using System.Collections;
using System.IO;
using UnityEngine;

namespace M2
{
    /// <summary>
    /// Propagační screenshoty (-featuretest &lt;složka&gt; -shotstest): bez hráče a bez GUI, kamera nastavená ručně,
    /// ke každému motivu 3 varianty (kameny Fuanoh, chrám z údolí, kovář ze Sodenu, Nevreth, boss chrámu).
    /// </summary>
    public partial class GameBootstrap
    {
        IEnumerator ShotsTest(string dir, System.Text.StringBuilder log)
        {
            gameUI.enabled = false;
            camRig.enabled = false;
            var cam = Camera.main;
            player.ch.stealthTime = 99999f;   // monstra hráče ignorují a nechodí do záběru
            player.ch.hp = player.ch.stats.maxHP;

            float GroundY(Vector3 p) => WorldMap.HeightAt(p.x, p.z);

            // monstra v okolí bodu: zastavit a natočit ke kameře; hide = schovat (např. strážce zakrývající bosse)
            System.Collections.Generic.List<Monster> frozen = new System.Collections.Generic.List<Monster>();
            System.Collections.Generic.List<Monster> hidden = new System.Collections.Generic.List<Monster>();
            void Freeze(Vector3 at, float radius, Vector3 camPos, string hideExcept = null)
            {
                foreach (var m in world.monsters.Values)
                {
                    if (m == null || m.dead) continue;
                    Vector3 d = m.transform.position - at; d.y = 0;
                    if (d.magnitude > radius) continue;
                    m.frozen = true; frozen.Add(m);
                    Vector3 to = camPos - m.transform.position; to.y = 0;
                    if (to.sqrMagnitude > 0.01f) m.transform.rotation = Quaternion.LookRotation(to);
                    if (hideExcept != null && m.def.id != hideExcept) { foreach (var r in m.GetComponentsInChildren<Renderer>(true)) r.enabled = false; hidden.Add(m); }
                }
            }
            void Unfreeze()
            {
                foreach (var m in frozen) if (m != null) m.frozen = false;
                foreach (var m in hidden) if (m != null) foreach (var r in m.GetComponentsInChildren<Renderer>(true)) r.enabled = true;
                frozen.Clear(); hidden.Clear();
            }

            IEnumerator Shot(string name, Vector3 standAt, Vector3 camPos, Vector3 lookAt, float fov = 50f, float wait = 2.5f)
            {
                player.TeleportTo(standAt, 0f);
                yield return null;
                float t = 0f;
                while (t < wait)
                {
                    foreach (var r in player.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
                    player.ch.stealthTime = 99999f; player.ch.hp = player.ch.stats.maxHP;
                    cam.fieldOfView = fov;
                    cam.transform.position = camPos;
                    cam.transform.LookAt(lookAt);
                    foreach (var m in hidden) if (m != null) foreach (var r in m.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
                    t += Time.deltaTime;
                    yield return null;
                }
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(Path.Combine(dir, name + ".png"));
                yield return new WaitForSeconds(0.4f);
                log.AppendLine(name + " cam=" + camPos.ToString("0.0") + " look=" + lookAt.ToString("0.0"));
            }

            // 1) kameny Fuanoh – 3 různé kameny (nejlépe na různých mapách)
            var used = new System.Collections.Generic.HashSet<int>();
            var stones = new System.Collections.Generic.List<Monster>();
            foreach (var m in world.monsters.Values)
                if (m != null && !m.dead && m.def.isMetin && m.Map != null && !m.Map.IsDungeon && used.Add(m.Map.index)) stones.Add(m);
            foreach (var m in world.monsters.Values)
                if (stones.Count < 3 && m != null && !m.dead && m.def.isMetin && !stones.Contains(m)) stones.Add(m);
            var stoneAngles = new[] { (35f, 6.5f, 1.2f), (200f, 9f, 3.5f), (120f, 8f, 0.8f) };
            for (int i = 0; i < 3 && i < stones.Count; i++)
            {
                Vector3 s = stones[i].transform.position;
                var (ang, dist, h) = stoneAngles[i];
                Vector3 off = Quaternion.Euler(0, ang, 0) * Vector3.forward * dist;
                Vector3 cp = s + off; cp.y = GroundY(cp) + h;
                yield return Shot("1_kameny_fuanoh_" + (char)('a' + i), s + off * 3f, cp, s + Vector3.up * (i == 2 ? 3.2f : 2.2f), 48f);
            }

            // 2) zapečetěný chrám z Údolí orků (vchod je na jihu)
            WorldMap valley = null;
            foreach (var m in WorldMap.All) if (m.villageMusic == "valley_mix_camp") valley = m;
            if (valley != null)
            {
                Vector3 c = valley.origin + new Vector3(0, WorldMap.ValleyPlazaH, 10f);
                var temple = new[]
                {
                    (new Vector3(0, 0, -75f), 3f, new Vector3(0, 9f, 0), 45f),       // zepředu, z dálky
                    (new Vector3(-32f, 0, -42f), 1.4f, new Vector3(0, 11f, 4f), 55f), // nízko zboku, monumentální
                    (new Vector3(60f, 0, -55f), 26f, new Vector3(0, 4f, 4f), 45f),   // shora, celé údolí
                };
                for (int i = 0; i < 3; i++)
                {
                    var (off, h, look, fov) = temple[i];
                    Vector3 cp = c + off; cp.y = Mathf.Max(GroundY(cp), c.y) + h;
                    yield return Shot("2_chram_z_udoli_" + (char)('a' + i), c + off * 0.9f, cp, c + look, fov);
                }
            }
            else log.AppendLine("Údolí nenalezeno");

            // 3) kovář ze Sodenu
            Npc smith = null;
            foreach (var n in world.npcs)
                if (n != null && n.kind == NpcKind.Blacksmith && WorldMap.At(n.transform.position).villageMusic == "soden_rock_village") smith = n;
            if (smith != null)
            {
                Vector3 p = smith.transform.position, f = smith.transform.forward, r = smith.transform.right;
                var shots = new[]
                {
                    (f * 3.6f - r * 2.6f + Vector3.up * 1.8f, Vector3.up * 1.4f, 42f),     // zepředu zleva, portrét (kovadlina mimo záběr)
                    (f * 3.5f + r * 3f + Vector3.up * 1.2f, Vector3.up * 1.1f - r * 0.8f, 50f),  // ze strany s výhní
                    (f * 8f - r * 5f + Vector3.up * 3.5f, Vector3.up * 0.8f, 50f),          // širší záběr na kovárnu
                };
                for (int i = 0; i < 3; i++)
                {
                    var (off, look, fov) = shots[i];
                    Vector3 cp = p + off; cp.y = Mathf.Max(cp.y, GroundY(cp) + 0.5f);
                    yield return Shot("3_kovar_soden_" + (char)('a' + i), p + f * 12f, cp, p + look, fov);
                }
            }
            else log.AppendLine("Kovář ze Sodenu nenalezen");

            // 4) podzemí Nevreth: vstupní chodba, místo s monstry, doupě bosse
            WorldMap nev = null;
            foreach (var m in WorldMap.All) if (m.index == Dungeon.MapIndex) nev = m;
            if (nev != null)
            {
                Vector3 e = nev.townSpawn;
                yield return Shot("4_nevreth_a", e, e + new Vector3(0, 2.2f, -2f), e + new Vector3(0, 1.6f, 25f), 55f);
                Monster mid = null, boss = null;
                foreach (var m in world.monsters.Values)
                {
                    if (m == null || m.dead || m.Map != nev) continue;
                    if (m.def.id == Dungeon.BossId) boss = m;
                    else if (mid == null || Mathf.Abs((m.transform.position - e).magnitude - 45f) < Mathf.Abs((mid.transform.position - e).magnitude - 45f)) mid = m;
                }
                if (mid != null)
                {
                    Vector3 mp = mid.transform.position, md = (mp - e); md.y = 0; md.Normalize();
                    Vector3 cp = mp - md * 7f + Vector3.up * 2.5f + Vector3.Cross(Vector3.up, md) * 2f;
                    Freeze(mp, 14f, cp);
                    yield return Shot("4_nevreth_b", mp - md * 14f, cp, mp + Vector3.up * 1.2f, 55f);
                    Unfreeze();
                }
                if (boss != null)
                {
                    Vector3 bp = boss.transform.position, bf = boss.transform.forward;
                    Vector3 bd = (e - bp); bd.y = 0; bd.Normalize();   // kamera mezi vchodem a bossem, boss otočený ke kameře
                    Vector3 cp = bp + bd * 8.5f + Vector3.up * 1.8f + Vector3.Cross(Vector3.up, bd) * 2f;
                    Freeze(bp, 14f, cp, Dungeon.BossId);
                    yield return Shot("4_nevreth_c", bp + bd * 16f, cp, bp + Vector3.up * 2f, 55f);
                    Unfreeze();
                }
            }

            // 5) finální boss chrámu (Kharzul)
            Monster tb = null;
            foreach (var m in world.monsters.Values) if (m != null && !m.dead && m.def.id == Temple.BossId) tb = m;
            if (tb != null)
            {
                Vector3 bp = tb.transform.position;
                Vector3 toEntrance = (Temple.W(Temple.BossLocal - new Vector3(0, 0, 20f)) - Temple.W(Temple.BossLocal)); toEntrance.y = 0; toEntrance.Normalize();
                Vector3 side = Vector3.Cross(Vector3.up, toEntrance);
                var shots = new[]
                {
                    (toEntrance * 9f + Vector3.up * 1.0f, Vector3.up * 3f, 55f),                 // zespodu, hrozivý
                    (toEntrance * 10f + side * 7f + Vector3.up * 3.5f, Vector3.up * 3.2f, 50f),  // ze strany
                    (toEntrance * 16f + Vector3.up * 7f, Vector3.up * 1.5f, 50f),               // celá aréna
                };
                for (int i = 0; i < 3; i++)
                {
                    var (off, look, fov) = shots[i];
                    Freeze(bp, 25f, bp + off, i < 2 ? Temple.BossId : null);
                    yield return Shot("5_boss_chramu_" + (char)('a' + i), bp + toEntrance * 22f, bp + off, bp + look, fov, 3f);
                    Unfreeze();
                }
            }
            else log.AppendLine("Boss chrámu nenalezen");
        }
    }
}
