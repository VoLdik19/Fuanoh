using UnityEngine;

namespace M2
{
    /// <summary>
    /// v0.18.0 (U1): navigace k úkolu. Cíl = NPC, které úkol dává / přijímá, nejbližší monstrum k zabití (u „přines“ to, které předmět
    /// pouští), nebo místo („dojdi“). Když je cíl na jiné mapě, ukazuje se na portál do ní nebo na Teleportéra.
    /// Kreslí se šipka na okraji obrazovky se vzdáleností (cíl mimo obrazovku) nebo značka nad cílem, a značka na minimapě a velké mapě.
    /// </summary>
    public partial class GameUI
    {
        public struct NavTarget
        {
            public bool valid, npc, travel;
            public Vector3 pos;
            public string label;
        }

        NavTarget nav;
        float navNext;
        public static int TestNavUpdates;
        public NavTarget TestNav => nav;
        public void TestNavRefresh() { navNext = 0f; UpdateNav(); }

        void UpdateNav()
        {
            if (Time.unscaledTime < navNext || player == null || player.ch == null) return;
            navNext = Time.unscaledTime + 0.4f;
            nav = ComputeNav();
            TestNavUpdates++;
        }

        NavTarget ComputeNav()
        {
            var ch = player.ch; var d = ch.data;
            Vector3 pp = player.transform.position;
            var here = WorldMap.At(pp);
            var t = new NavTarget();
            int tmap = -1;
            var q = Quests.Current(d);
            if (q != null && (!d.questAccepted ? d.level >= q.minLevel : true))
            {
                if (!d.questAccepted) NpcTarget(ref t, ref tmap, q.giver, q.giverMap);
                else if (q.type == QuestType.Talk || Quests.Done(q, ch)) NpcTarget(ref t, ref tmap, q.turnIn, q.turnInMap);
                else if (q.type == QuestType.Goto) PlaceTarget(ref t, ref tmap, q.target, q.goal);
                else MobTarget(ref t, ref tmap, q, null, pp, here);
            }
            if (!t.valid && d.horseQuest == 1)
            {
                if (d.horseQuestProgress >= LocalPlayer.HorseQuestCount) NpcTarget(ref t, ref tmap, NpcKind.Stablemaster, 0);
                else MobTarget(ref t, ref tmap, null, LocalPlayer.HorseQuestTarget, pp, here);
            }
            if (!t.valid || here == null) return t;
            if (tmap >= 0 && tmap != here.index)
            {
                // cíl je na jiné mapě: portál, který tam vede, jinak Teleportér na této mapě
                var dest = tmap < WorldMap.All.Count ? WorldMap.All[tmap] : null;
                Portal bestP = null; float bd = float.MaxValue;
                foreach (var po in Portal.All)
                {
                    if (po == null || WorldMap.At(po.transform.position) != here || WorldMap.At(po.destination)?.index != tmap) continue;
                    float dd = (po.transform.position - pp).sqrMagnitude;
                    if (dd < bd) { bd = dd; bestP = po; }
                }
                if (bestP != null) return new NavTarget { valid = true, travel = true, pos = bestP.transform.position, label = bestP.label };
                Npc tele = null; bd = float.MaxValue;
                foreach (var n in World.I.npcs)
                {
                    if (n == null || n.kind != NpcKind.Teleporter || WorldMap.At(n.transform.position) != here) continue;
                    float dd = (n.transform.position - pp).sqrMagnitude;
                    if (dd < bd) { bd = dd; tele = n; }
                }
                if (tele != null) return new NavTarget { valid = true, travel = true, npc = true, pos = tele.transform.position, label = tele.npcName + " → " + (dest != null ? dest.mapName : "") };
                // jinak (podzemí) nejbližší portál ven
                foreach (var po in Portal.All)
                {
                    if (po == null || WorldMap.At(po.transform.position) != here) continue;
                    float dd = (po.transform.position - pp).sqrMagnitude;
                    if (dd < bd) { bd = dd; bestP = po; }
                }
                if (bestP != null) return new NavTarget { valid = true, travel = true, pos = bestP.transform.position, label = bestP.label };
                return new NavTarget();
            }
            return t;
        }

        static void NpcTarget(ref NavTarget t, ref int tmap, NpcKind k, int map)
        {
            tmap = map;
            var n = Quests.FindNpc(k, map);
            // NPC na nepostavené mapě ještě nestojí – stačí vědět mapu (vede se přes portál / Teleportéra)
            t = new NavTarget { valid = true, npc = true, pos = n != null ? n.transform.position : (map < WorldMap.All.Count ? WorldMap.All[map].townSpawn : Vector3.zero), label = Quests.NpcLabel(k, map) };
        }

        static void PlaceTarget(ref NavTarget t, ref int tmap, string target, string goal)
        {
            Vector3 p; int m;
            switch (target)
            {
                case "seal": p = Quests.SealPos; m = 0; break;
                case "soden": m = 1; p = WorldMap.All[m].townSpawn; break;
                case "dungeon": m = Dungeon.MapIndex; p = WorldMap.All[m].townSpawn; break;
                case "valley": m = WorldMap.ValleyIndex; p = WorldMap.All[m].townSpawn; break;
                case "temple": m = WorldMap.ValleyIndex; p = WorldMap.All[m].origin + new Vector3(0f, 0, -18f); break;
                default: return;
            }
            tmap = m;
            t = new NavTarget { valid = true, pos = p, label = goal };
        }

        /// <summary>Nejbližší živé monstrum, které úkol chce (kill: id / Metin / boss; přines: monstrum, které předmět pouští). Přednost má tato mapa.</summary>
        static void MobTarget(ref NavTarget t, ref int tmap, QuestDef q, string mobId, Vector3 pp, WorldMap here)
        {
            Monster best = null; float bd = float.MaxValue; bool bestHere = false;
            foreach (var m in World.I.monsters.Values)
            {
                if (m == null || m.dead || m.def == null) continue;
                bool ok;
                if (mobId != null) ok = m.def.id == mobId;
                else if (q.type == QuestType.Collect) { ok = false; foreach (var e in m.def.drops) if (e.itemId == q.target) { ok = true; break; } }
                else ok = Quests.Matches(q, m.def);
                if (!ok) continue;
                bool isHere = WorldMap.At(m.transform.position) == here;
                float dd = (m.transform.position - pp).sqrMagnitude;
                if ((isHere && !bestHere) || (isHere == bestHere && dd < bd)) { best = m; bd = dd; bestHere = isHere; }
            }
            if (best == null) return;
            tmap = WorldMap.At(best.transform.position).index;
            t = new NavTarget { valid = true, pos = best.transform.position, label = best.def.name };
        }

        // ---------------------------------------------------------------- kreslení
        static readonly Color NavGold = new Color(1f, 0.82f, 0.3f);

        /// <summary>Šipka na okraji obrazovky (cíl mimo obrazovku) nebo kosočtverec nad cílem, vždy se vzdáleností.</summary>
        void DrawNavArrow(Camera cam)
        {
            if (!nav.valid || !SettingsUI.QuestArrow || cam == null || Event.current.type != EventType.Repaint) return;
            Vector3 pp = player.transform.position;
            Vector3 tp = nav.pos + Vector3.up * (nav.npc ? 3.4f : 1.6f);
            Vector2 flat = new Vector2(nav.pos.x - pp.x, nav.pos.z - pp.z);
            float dist = flat.magnitude;
            if (dist < 6f) return;
            string dtext = dist < 1000f ? dist.ToString("0") + " m" : (dist / 1000f).ToString("0.0") + " km";
            Vector3 s = cam.WorldToScreenPoint(tp);
            float sc = UIStyle.Scale;
            Vector2 gp = new Vector2(s.x / sc, (Screen.height - s.y) / sc);
            const float mx = 70f, top = 70f, bottom = 120f;
            bool onScreen = s.z > 0.1f && gp.x > mx && gp.x < W - mx && gp.y > top && gp.y < H - bottom;
            float bob = Mathf.Sin(Time.unscaledTime * 3f) * 3f;
            if (onScreen)
            {
                if (nav.npc && !nav.travel) return;   // NPC už má nad hlavou ! / ?
                var old = GUI.matrix;
                var c = new Vector2(gp.x, gp.y - 14 + bob);
                GUI.matrix = old * Matrix4x4.TRS(c, Quaternion.Euler(0, 0, 45f), Vector3.one) * Matrix4x4.TRS(-c, Quaternion.identity, Vector3.one);
                UIStyle.Fill(new Rect(c.x - 8, c.y - 8, 16, 16), new Color(0, 0, 0, 0.6f));
                UIStyle.Fill(new Rect(c.x - 6, c.y - 6, 12, 12), NavGold);
                GUI.matrix = old;
                UIStyle.Outline(new Rect(gp.x - 80, gp.y + 2 + bob, 160, 18), dtext, UIStyle.labelCenter, Color.white, 1f);
                return;
            }
            // směr od středu obrazovky (za kamerou se obrátí)
            Vector2 center = new Vector2(W / 2f, H / 2f);
            Vector2 dir = gp - center;
            if (s.z <= 0.1f) dir = -dir;
            if (dir.sqrMagnitude < 1f) dir = Vector2.down;
            dir.Normalize();
            float hx = W / 2f - mx, hy = (H - top - bottom) / 2f;
            Vector2 c0 = new Vector2(W / 2f, top + hy);
            float k = Mathf.Min(hx / Mathf.Max(0.0001f, Mathf.Abs(dir.x)), hy / Mathf.Max(0.0001f, Mathf.Abs(dir.y)));
            Vector2 a = c0 + dir * k;
            float ang = Mathf.Atan2(dir.x, -dir.y) * Mathf.Rad2Deg;
            var m0 = GUI.matrix;
            GUI.matrix = m0 * Matrix4x4.TRS(a, Quaternion.Euler(0, 0, ang), Vector3.one) * Matrix4x4.TRS(-a, Quaternion.identity, Vector3.one);
            GUI.color = new Color(0, 0, 0, 0.6f);
            GUI.DrawTexture(new Rect(a.x - 15, a.y - 14, 30, 30), MapOverlay.ArrowIcon);
            GUI.color = NavGold;
            GUI.DrawTexture(new Rect(a.x - 14, a.y - 15, 28, 28), MapOverlay.ArrowIcon);
            GUI.color = Color.white;
            GUI.matrix = m0;
            Vector2 lp = a - dir * 30f;
            UIStyle.Outline(new Rect(lp.x - 90, lp.y - 9, 180, 18), dtext, UIStyle.labelCenter, Color.white, 1f);
            if (!string.IsNullOrEmpty(nav.label))
                UIStyle.Outline(new Rect(lp.x - 110, lp.y + 7, 220, 16), nav.label, UIStyle.labelSmallCenter, NavGold, 1f);
        }

        /// <summary>Značka cíle na minimapě (u okraje, když je cíl dál) – NPC se značí už svým ! / ?.</summary>
        void NavOnMinimap(Rect r, Vector3 pp, float k, float size, WorldMap map)
        {
            if (!nav.valid || (nav.npc && !nav.travel) || WorldMap.At(nav.pos) != map) return;
            float dx = Mathf.Clamp((nav.pos.x - pp.x) * k, -size / 2 + 7, size / 2 - 7), dz = Mathf.Clamp((nav.pos.z - pp.z) * k, -size / 2 + 7, size / 2 - 7);
            NavDiamond(new Vector2(r.center.x + dx, r.center.y - dz), 6f);
        }

        void NavDiamond(Vector2 c, float s)
        {
            if (Event.current.type != EventType.Repaint) return;
            var old = GUI.matrix;
            GUI.matrix = old * Matrix4x4.TRS(c, Quaternion.Euler(0, 0, 45f), Vector3.one) * Matrix4x4.TRS(-c, Quaternion.identity, Vector3.one);
            UIStyle.Fill(new Rect(c.x - s - 1.5f, c.y - s - 1.5f, 2 * s + 3, 2 * s + 3), new Color(0, 0, 0, 0.7f));
            UIStyle.Fill(new Rect(c.x - s, c.y - s, 2 * s, 2 * s), Mathf.Repeat(Time.unscaledTime, 0.8f) < 0.45f ? NavGold : new Color(1f, 0.55f, 0.1f));
            GUI.matrix = old;
        }
    }
}
