using UnityEngine;

namespace M2
{
    /// <summary>
    /// v0.24.0: řemesla – rybaření a hornictví (Přístav Kaleth). Každé má vlastní úroveň 1–30 (PlayerData.fishLvl / mineLvl).
    ///
    /// Rybaření: hráč použije prut (z inventáře nebo z rychlé lišty) čelem k hluboké vodě – nahodí (spotřebuje návnadu),
    /// splávek chvíli plave, při záběru se potopí a hráč má krátký čas zaseknout (klik / mezerník). Pak zdolávání:
    /// držením tlačítka posouvá zelené pole po liště a drží v něm rybu, dokud se nenaplní ukazatel. Vyšší úroveň = širší pole,
    /// delší čas na zaseknutí, kratší čekání a vzácnější ryby.
    /// Hornictví: kliknutí na žílu v Dolech Kalethu (s krumpáčem v inventáři) – pár úderů a ruda je v inventáři, žíla se po 45 s obnoví.
    /// Vše běží jen u hráče (jako sběr pro úkoly); pohyb činnost přeruší.
    /// </summary>
    public static class LifeSkills
    {
        public const int MaxLevel = 30;
        public static int Need(int lvl) => 40 + 30 * lvl + 4 * lvl * lvl;
        public static int FishLvl(PlayerData d) => Mathf.Clamp(d.fishLvl, 1, MaxLevel);
        public static int MineLvl(PlayerData d) => Mathf.Clamp(d.mineLvl, 1, MaxLevel);

        public enum Mode { None, Fishing, Mining }
        public enum Phase { Cast, Wait, Bite, Reel }
        public static Mode mode;
        public static Phase phase;
        public static bool Active => mode != Mode.None;
        static float t, waitFor, nibbleT;
        static Vector3 bobberPos, castFrom;
        static GameObject bobber, tool;
        static LineRenderer line;
        static ToolPose pose;
        static LocalPlayer owner;

        // zdolávání (UI čte)
        public static float zonePos, zoneVel, zoneWidth, fishPos, fishTarget, fishRetarget, progress, biteWindow;
        public static string fishId;
        public static float fishDiff;
        // hornictví
        static OreNode vein;
        static float mineDur, lastSwing;
        public const float SwingTime = 0.9f, SwingHit = 0.62f;
        /// <summary>Fáze úderu krumpáčem 0–1 (ToolPose podle ní kreslí nápřah a úder).</summary>
        public static float SwingPhase => mode == Mode.Mining ? Mathf.Repeat(t / SwingTime, 1f) : 0f;
        /// <summary>Čas v aktuální fázi rybaření (ToolPose: nahození, záběr).</summary>
        public static float PhaseT => t;
        public static float MineProgress => mode == Mode.Mining ? Mathf.Clamp01(t / mineDur) : -1f;
        public static string MineLabel => vein != null ? Loc.T(vein.kind.name) : "";

        // ---------------------------------------------------------------- ryby
        public struct Fish { public string id; public float weight; public int minLvl, exp; public float diff; public bool sea; }
        public static readonly Fish[] Fishes =
        {
            new Fish { id = "fish_sardine", weight = 40f, minLvl = 1, exp = 8, diff = 0.15f },
            new Fish { id = "fish_mackerel", weight = 26f, minLvl = 1, exp = 14, diff = 0.3f, sea = true },
            new Fish { id = "fish_bass", weight = 16f, minLvl = 3, exp = 22, diff = 0.45f },
            new Fish { id = "fish_eel", weight = 9f, minLvl = 6, exp = 30, diff = 0.6f },
            new Fish { id = "fish_tuna", weight = 6f, minLvl = 10, exp = 45, diff = 0.75f, sea = true },
            new Fish { id = "pearl", weight = 1.6f, minLvl = 15, exp = 70, diff = 0.5f, sea = true },
            new Fish { id = "fish_gold", weight = 1f, minLvl = 20, exp = 110, diff = 0.9f },
        };

        static Fish PickFish(int lvl, float depth, bool sea)
        {
            float total = 0f;
            var w = new float[Fishes.Length];
            for (int i = 0; i < Fishes.Length; i++)
            {
                var f = Fishes[i];
                if (lvl < f.minLvl || (f.sea && !sea)) continue;
                float k = f.weight;
                if (f.minLvl >= 6) k *= 1f + lvl * 0.05f;                   // zkušený rybář chytá vzácnější ryby
                if (f.id == "fish_tuna" && depth > 4f) k *= 2f;             // tuňák v hluboké vodě (konec mola)
                if (f.id == "fish_sardine") k *= Mathf.Lerp(1f, 0.45f, lvl / (float)MaxLevel);
                w[i] = k; total += k;
            }
            float r = Random.value * total;
            for (int i = 0; i < Fishes.Length; i++) { r -= w[i]; if (w[i] > 0f && r <= 0f) return Fishes[i]; }
            return Fishes[0];
        }

        // ---------------------------------------------------------------- společné
        public static void AddExp(LocalPlayer p, bool fishing, int exp)
        {
            var d = p.ch.data;
            ref int lvl = ref (fishing ? ref d.fishLvl : ref d.mineLvl);
            ref int cur = ref (fishing ? ref d.fishExp : ref d.mineExp);
            if (lvl < 1) lvl = 1;
            if (lvl >= MaxLevel) return;
            cur += exp;
            while (lvl < MaxLevel && cur >= Need(lvl))
            {
                cur -= Need(lvl); lvl++;
                string what = fishing ? Loc.T("Rybaření") : Loc.T("Hornictví");
                p.ch.Msg(what + Loc.T(" – nová úroveň ") + lvl + "!", new Color(1f, 0.85f, 0.4f));
                GameUI.I?.QuestBanner(what + " " + lvl, fishing ? Loc.T("Širší pole při zdolávání a vzácnější ryby") : Loc.T("Rychlejší těžba a víc rudy"));
                FX.LevelUp(p.transform.position);
                Sfx.Play(SfxId.LevelUp, 0.7f);
            }
            if (lvl >= MaxLevel) cur = 0;
        }

        static void Give(LocalPlayer p, string id, int n = 1)
        {
            var it = new ItemInstance(id, n);
            if (!p.ch.inv.HasSpaceFor(it)) { p.ch.Msg(Loc.T("Nemáš místo v inventáři – úlovek je pryč."), new Color(1f, 0.55f, 0.4f)); return; }
            p.ch.inv.Add(it);
            var def = DB.Item(id);
            p.ch.Msg(Loc.T("Získáno: ") + (def != null ? def.name : id) + (n > 1 ? " ×" + n : ""), new Color(0.6f, 1f, 0.6f));
            Sfx.Play(SfxId.Pickup, 0.8f);
            p.ch.Changed();
        }

        static void ShowTool(LocalPlayer p, string model)
        {
            HideTool(p);
            var rig = p.rig as HumanoidRig;
            if (rig == null || rig.weaponHolder == null) return;
            foreach (Transform c in rig.weaponHolder) c.gameObject.SetActive(false);
            var holder = new GameObject("tool_" + model).transform;
            holder.SetParent(rig.weaponHolder, false);
            var go = HumanoidRig.LoadModel("Models/Items/" + model, holder, model);
            if (go == null) { Object.Destroy(holder.gameObject); return; }
            tool = holder.gameObject;
            if (pose == null) pose = p.gameObject.GetComponent<ToolPose>();
            if (pose == null) pose = p.gameObject.AddComponent<ToolPose>();
            pose.rig = rig;
            pose.SetTool(holder, go, model == "pickaxe" ? 0.08f : -1f);
        }

        static void HideTool(LocalPlayer p)
        {
            if (tool != null) Object.Destroy(tool);
            tool = null;
            var rig = p != null ? p.rig as HumanoidRig : null;
            if (rig != null && rig.weaponHolder != null)
                foreach (Transform c in rig.weaponHolder) if (!c.name.StartsWith("tool_")) c.gameObject.SetActive(true);
        }

        /// <summary>Konec činnosti (pohyb, zásah, úlovek). msg = co napsat do chatu (null = nic).</summary>
        public static void Stop(LocalPlayer p, string msg = null)
        {
            if (!Active) return;
            if (msg != null && p != null) p.ch.Msg(msg, new Color(1f, 0.75f, 0.45f));
            mode = Mode.None;
            MouseOverBox = false; TestHold = false;
            if (bobber != null) Object.Destroy(bobber);
            bobber = null; line = null; vein = null;
            HideTool(p);
            if (pose != null) pose.mode = 0;
        }

        /// <summary>Volá LocalPlayer každý snímek, když činnost běží. Vrací false, když ji hráč přerušil (pohyb).</summary>
        public static void Tick(LocalPlayer p, float dt, bool moved)
        {
            if (!Active) return;
            if (p != owner || p.IsDead) { Stop(p); return; }
            if (moved || p.Mounted) { Stop(p, mode == Mode.Fishing ? Loc.T("Rybaření přerušeno.") : Loc.T("Těžba přerušena.")); return; }
            t += dt;
            if (mode == Mode.Mining) { TickMining(p, dt); return; }
            TickFishing(p, dt);
        }

        // ---------------------------------------------------------------- rybaření
        /// <summary>Myš je nad okénkem rybaření (nastavuje GameUI) – klik tam patří rybaření, jinde nad oknem UI ne.</summary>
        public static bool MouseOverBox;
        static bool MouseOk => GameUI.I == null || !GameUI.I.MouseOverUI || MouseOverBox;
        static bool KeysOk => GameUI.I == null || !GameUI.I.ChatFocused;
        /// <summary>Testy: simulovaný stisk / držení a zkrácení čekání na záběr.</summary>
        public static bool TestPress, TestHold;
        public static void TestSkipWait() { waitFor = Mathf.Min(waitFor, t + 0.2f); }
        static bool Pressed => TestPress || (MouseOk && In.MouseDown(0)) || (KeysOk && (Keybinds.Down(Act.Attack) || In.KeyDown(KeyCode.Space)));
        static bool Held => TestHold || (MouseOk && In.Mouse(0)) || (KeysOk && (Keybinds.Held(Act.Attack) || In.Key(KeyCode.Space)));

        /// <summary>Najde místo pro splávek před hráčem: voda hluboká aspoň 0,6 m ve vzdálenosti 4–10 m.</summary>
        /// <summary>Hráč stojí ve vodě (nohy pod hladinou, mokrý písek u kraje se nepočítá).</summary>
        public static bool InWater(Vector3 pos)
        {
            var m = WorldMap.At(pos);
            return m != null && !m.IsDungeon && pos.y < m.waterLevel - 0.1f && m.waterLevel - m.Height(pos.x, pos.z) > 0.1f;
        }

        public static bool FindCastSpot(Vector3 pos, Vector3 fwd, out Vector3 spot, out float depth)
        {
            spot = Vector3.zero; depth = 0f;
            var map = WorldMap.At(pos);
            if (map == null || map.IsDungeon) return false;
            fwd.y = 0; fwd.Normalize();
            for (float d = 4f; d <= 10f; d += 0.5f)
            {
                Vector3 q = pos + fwd * d;
                float dep = map.waterLevel - map.Height(q.x, q.z);
                if (dep >= 0.6f)
                {
                    // ještě kousek dál, ať splávek nepadne těsně na okraj
                    Vector3 q2 = q + fwd * 1.2f;
                    float dep2 = map.waterLevel - map.Height(q2.x, q2.z);
                    if (dep2 >= 0.5f) { spot = new Vector3(q2.x, map.waterLevel, q2.z); depth = dep2; return true; }
                }
            }
            return false;
        }

        public static void StartFishing(LocalPlayer p)
        {
            if (Active) { Stop(p); return; }
            if (p.Mounted) { p.ch.Msg(Loc.T("Z koně rybařit nejde.")); return; }
            if (p.ch.inv.Count("bait") <= 0) { p.ch.Msg(Loc.T("Nemáš návnadu. Koupíš ji u rybáře v přístavu."), new Color(1f, 0.6f, 0.4f)); return; }
            var pm = WorldMap.At(p.transform.position);
            if (pm != null && InWater(p.transform.position)) { p.ch.Msg(Loc.T("Ve vodě se rybařit nedá – vylez na molo nebo na suchý břeh."), new Color(1f, 0.6f, 0.4f)); return; }
            if (!FindCastSpot(p.transform.position, p.transform.forward, out var spot, out float depth))
            {
                p.ch.Msg(Loc.T("Tady není dost hluboká voda. Postav se čelem k moři – na kraj mola nebo ke břehu."), new Color(1f, 0.6f, 0.4f));
                return;
            }
            p.ch.inv.Remove("bait", 1);
            p.ch.Changed();
            owner = p;
            mode = Mode.Fishing; phase = Phase.Cast; t = 0f;
            int lvl = FishLvl(p.ch.data);
            waitFor = Random.Range(3f, 9f) * (1f - lvl * 0.012f);
            nibbleT = Random.Range(1f, 2f);
            castFrom = p.transform.position;
            bobberPos = spot;
            var map = WorldMap.At(spot);
            fishId = PickFish(lvl, depth, map != null && map.index == Kaleth.MapIndex).id;
            ShowTool(p, "fishing_rod");
            if (pose != null) pose.mode = 1;
            // splávek (nahoře červený, dole bílý) a vlasec
            bobber = new GameObject("Bobber");
            Res.Prim(PrimitiveType.Sphere, bobber.transform, new Vector3(0, 0.05f, 0), new Vector3(0.16f, 0.12f, 0.16f), new Color(0.85f, 0.15f, 0.1f));
            Res.Prim(PrimitiveType.Sphere, bobber.transform, new Vector3(0, -0.02f, 0), new Vector3(0.15f, 0.1f, 0.15f), new Color(0.95f, 0.95f, 0.92f));
            Res.Prim(PrimitiveType.Cylinder, bobber.transform, new Vector3(0, 0.16f, 0), new Vector3(0.02f, 0.06f, 0.02f), new Color(0.2f, 0.2f, 0.2f));
            line = bobber.AddComponent<LineRenderer>();
            line.positionCount = 10; line.startWidth = line.endWidth = 0.012f;
            line.sharedMaterial = Res.Lit(new Color(0.85f, 0.85f, 0.8f));
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            p.FaceTowards(spot);
            Sfx.Play(SfxId.Swing, 0.6f);
        }

        static Vector3 RodTip()
        {
            if (tool == null || pose == null) return owner.transform.position + Vector3.up * 2f + owner.transform.forward;
            return pose.TipWorld;
        }

        static void TickFishing(LocalPlayer p, float dt)
        {
            int lvl = FishLvl(p.ch.data);
            Vector3 tip = RodTip();
            Vector3 bp = bobberPos;
            bool press = Pressed;
            TestPress = false;
            switch (phase)
            {
                case Phase.Cast:
                    {
                        float k = Mathf.Clamp01((t - 0.4f) / 0.6f);   // splávek vyletí při švihu prutem
                        bp = Vector3.Lerp(tip, bobberPos, k) + Vector3.up * Mathf.Sin(k * Mathf.PI) * 2.5f;
                        if (k >= 1f) { phase = Phase.Wait; t = 0f; FX.Splash(bobberPos, new Color(0.85f, 0.92f, 1f), 0.5f); Sfx.Play(SfxId.Splash, 0.6f); }
                        break;
                    }
                case Phase.Wait:
                    bp.y += Mathf.Sin(Time.time * 2.2f) * 0.03f;
                    nibbleT -= dt;
                    if (nibbleT <= 0f) { nibbleT = Random.Range(1.2f, 2.6f); FX.Ring(bobberPos, 0.35f, new Color(0.8f, 0.9f, 1f)); }
                    if (Mathf.Repeat(nibbleT, 1.3f) > 1.15f) bp.y -= 0.05f;
                    if (press) { Stop(p, Loc.T("Zasekl jsi moc brzy – ryba se lekla a návnada je pryč.")); return; }
                    if (t >= waitFor)
                    {
                        phase = Phase.Bite; t = 0f;
                        biteWindow = 0.85f + lvl * 0.015f;
                        FX.Splash(bobberPos, new Color(0.85f, 0.92f, 1f), 0.9f);
                        Sfx.Play(SfxId.Splash, 1f);
                        GameUI.I?.AddChat(Loc.T("Záběr! Zasekni (klik / mezerník)!"), new Color(0.6f, 0.9f, 1f));
                    }
                    break;
                case Phase.Bite:
                    bp.y -= 0.22f + Mathf.Sin(Time.time * 18f) * 0.04f;
                    if (press)
                    {
                        phase = Phase.Reel; t = 0f;
                        foreach (var f in Fishes) if (f.id == fishId) fishDiff = f.diff;
                        zoneWidth = 0.22f + lvl * 0.006f;
                        zonePos = 0.5f - zoneWidth / 2f; zoneVel = 0f;
                        fishPos = 0.5f; fishTarget = Random.value; fishRetarget = 0.5f;
                        progress = 0.3f;
                        Sfx.Play(SfxId.Swing, 0.8f);
                    }
                    else if (t > biteWindow) { Stop(p, Loc.T("Ryba sežrala návnadu a utekla. Zasekni hned, jak se splávek potopí.")); return; }
                    break;
                case Phase.Reel:
                    {
                        bool held = Held;
                        zoneVel += (held ? 2.6f : -2.2f) * dt;
                        zoneVel = Mathf.Clamp(zoneVel, -1.2f, 1.2f);
                        zonePos += zoneVel * dt;
                        if (zonePos < 0f) { zonePos = 0f; zoneVel = Mathf.Max(0f, zoneVel) * 0.3f; }
                        if (zonePos > 1f - zoneWidth) { zonePos = 1f - zoneWidth; zoneVel = Mathf.Min(0f, zoneVel) * 0.3f; }
                        fishRetarget -= dt;
                        if (fishRetarget <= 0f) { fishTarget = Random.value; fishRetarget = Random.Range(0.4f, 1.3f) / (1f + fishDiff); }
                        fishPos = Mathf.MoveTowards(fishPos, fishTarget, (0.25f + fishDiff * 0.85f) * dt);
                        bool inside = fishPos >= zonePos && fishPos <= zonePos + zoneWidth;
                        progress += (inside ? 0.3f : -0.18f * (0.6f + fishDiff)) * dt;
                        bp += new Vector3(Mathf.Sin(Time.time * 5f), 0, Mathf.Cos(Time.time * 4f)) * 0.25f;
                        bp.y -= 0.15f;
                        if (Time.frameCount % 20 == 0) FX.Ring(bp, 0.4f, new Color(0.8f, 0.9f, 1f));
                        if (progress >= 1f)
                        {
                            var fi = System.Array.Find(Fishes, f => f.id == fishId);
                            FX.Splash(bobberPos, new Color(0.85f, 0.92f, 1f), 1f);
                            Give(p, fishId);
                            AddExp(p, true, fi.exp);
                            p.ch.data.stFish++;
                            Quests.OnLifeSkill(p.ch, QuestType.Fish, fishId, 1, false);
                            Stop(p);
                            return;
                        }
                        if (progress <= 0f) { Stop(p, Loc.T("Ryba se utrhla z háčku.")); return; }
                        break;
                    }
            }
            if (bobber != null)
            {
                bobber.transform.position = bp;
                // vlasec: prověšený oblouk od špičky prutu ke splávku (napnutý při zdolávání)
                float sag = phase == Phase.Reel ? 0.15f : phase == Phase.Cast ? 0f : 0.9f;
                for (int i = 0; i < line.positionCount; i++)
                {
                    float k = i / (float)(line.positionCount - 1);
                    line.SetPosition(i, Vector3.Lerp(tip, bp + Vector3.up * 0.18f, k) - Vector3.up * Mathf.Sin(k * Mathf.PI) * sag);
                }
            }
        }

        // ---------------------------------------------------------------- hornictví
        public static void StartMining(LocalPlayer p, OreNode n)
        {
            if (Active) Stop(p);
            if (n == null || !n.Available) return;
            if (p.ch.inv.Count("pickaxe") <= 0) { p.ch.Msg(Loc.T("Potřebuješ krumpáč. Koupíš ho u horníka Bahira v Dolech Kalethu."), new Color(1f, 0.6f, 0.4f)); return; }
            int lvl = MineLvl(p.ch.data);
            if (lvl < n.kind.minLvl) { p.ch.Msg(Loc.T(n.kind.name) + Loc.T(": potřebuješ hornictví na úrovni ") + n.kind.minLvl + Loc.T(" (máš ") + lvl + ").", new Color(1f, 0.6f, 0.4f)); return; }
            owner = p; vein = n;
            mode = Mode.Mining; t = 0f;
            mineDur = SwingTime * (lvl >= 20 ? 2 : lvl >= 8 ? 3 : 4);   // počet úderů podle úrovně
            lastSwing = 0f;
            ShowTool(p, "pickaxe");
            if (pose != null) pose.mode = 2;
            p.FaceTowards(n.transform.position);
        }

        static void TickMining(LocalPlayer p, float dt)
        {
            if (vein == null || !vein.Available) { Stop(p); return; }
            p.FaceTowards(vein.transform.position);
            float ph = SwingPhase;
            if (lastSwing < SwingHit && ph >= SwingHit)
            {
                Sfx.Play(SfxId.HitStone, 0.7f);
                var hit = vein.transform.position + Vector3.up * 0.5f + (p.transform.position - vein.transform.position).normalized * 0.6f;
                FX.Burst(hit, vein.kind.black ? new Color(0.7f, 0.45f, 1f) : new Color(1f, 0.85f, 0.5f), 10, 3f);
            }
            lastSwing = ph;
            if (t >= mineDur)
            {
                int lvl = MineLvl(p.ch.data);
                int n = 1 + (Random.value < lvl * 0.02f ? 1 : 0);
                Give(p, vein.kind.ore, n);
                if (Random.value < 0.006f && DB.Item("precious_gem") != null) Give(p, "precious_gem");
                AddExp(p, false, vein.kind.exp);
                p.ch.data.stOre += n;
                Quests.OnLifeSkill(p.ch, QuestType.Mine, vein.kind.ore, n, vein.index >= 100);
                vein.Deplete(45f);
                Stop(p);
            }
        }
    }

    /// <summary>Žíla rudy v Dolech Kalethu. Kliknutí ji vybere (jako věc ke sběru), po vytěžení se 45 s obnovuje.</summary>
    public class OreNode : MonoBehaviour
    {
        public Kaleth.VeinKind kind;
        public int index;
        GameObject model;
        BoxCollider col;
        float respawnAt = -1f;
        public bool Available => respawnAt < 0f;
        public string Label => Loc.T(kind.name);

        public static OreNode Create(Transform parent, Vector3 pos, Kaleth.VeinKind kind, int index, float yaw)
        {
            var go = new GameObject("Ore " + kind.id + " " + index);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            var n = go.AddComponent<OreNode>();
            n.kind = kind; n.index = index;
            n.model = Props.Place(kind.black ? "ore_vein_black" : "ore_vein", go.transform, pos, yaw, 1.15f, kind.tint);
            n.col = go.AddComponent<BoxCollider>();
            n.col.isTrigger = true; n.col.center = new Vector3(0, 0.6f, 0); n.col.size = new Vector3(2f, 1.4f, 2f);
            // pevná překážka
            var block = new GameObject("block");
            block.transform.SetParent(go.transform, false);
            var bc = block.AddComponent<CapsuleCollider>();
            bc.radius = 0.75f; bc.height = 1.4f; bc.center = new Vector3(0, 0.7f, 0);
            return n;
        }

        public void Deplete(float seconds)
        {
            respawnAt = Time.time + seconds;
            if (model != null) model.transform.localScale = Vector3.one * 0.55f;
            FX.Ring(transform.position, 1.2f, new Color(0.9f, 0.8f, 0.6f));
        }

        void Update()
        {
            if (respawnAt < 0f || Time.time < respawnAt) return;
            respawnAt = -1f;
            if (model != null) model.transform.localScale = Vector3.one * 1.15f;
        }
    }

    /// <summary>
    /// Animace nářadí (v0.24.0): rybaření – nahození, držení prutu oběma rukama, škubnutí při záběru, zdolávání (prut se ohýbá
    /// nahoru, levá ruka točí navijákem); hornictví – nápřah krumpáčem oběma rukama nad hlavu a úder dolů do žíly.
    /// Přepisuje ruce a trup rigu až po jeho animaci; nářadí natáčí přímo ve světě (násada v rovině „vpřed–nahoru“ postavy),
    /// takže nezáleží na tom, jak je model v ruce otočený.
    /// </summary>
    [DefaultExecutionOrder(2000)]
    public class ToolPose : MonoBehaviour
    {
        public HumanoidRig rig;
        public int mode;   // 0 nic, 1 rybaření, 2 hornictví
        Transform holder;
        Vector3 ax = Vector3.up, sec = Vector3.forward, tipLocal = Vector3.up;
        float w, reelPull;

        public Vector3 TipWorld => holder != null ? holder.TransformPoint(tipLocal) : transform.position + Vector3.up * 2f;

        /// <summary>Zjistí osu násady (od úchopu k nejvzdálenějšímu konci) a druhou nejdelší osu (hlavice krumpáče).</summary>
        /// <param name="buttKeep">≥ 0: model se posune po násadě tak, aby pod úchopem zbylo jen tolik násady (krumpáč se drží u konce).</param>
        public void SetTool(Transform h, GameObject model, float buttKeep = -1f)
        {
            holder = h;
            holder.localRotation = Quaternion.identity;
            var b = HumanoidRig.LocalBounds(model, holder);
            Vector3 e = b.extents, c = b.center;
            float[] reach = { Mathf.Abs(c.x) + e.x, Mathf.Abs(c.y) + e.y, Mathf.Abs(c.z) + e.z };
            float[] ext = { e.x, e.y, e.z };
            int i = reach[0] >= reach[1] && reach[0] >= reach[2] ? 0 : reach[1] >= reach[2] ? 1 : 2;
            Vector3 Axis(int k) => k == 0 ? Vector3.right : k == 1 ? Vector3.up : Vector3.forward;
            ax = Axis(i) * Mathf.Sign(c[i] == 0f ? 1f : c[i]);
            tipLocal = ax * reach[i];
            int j = -1;
            for (int k = 0; k < 3; k++) if (k != i && (j < 0 || ext[k] > ext[j])) j = k;
            sec = Axis(j);
            if (buttKeep >= 0f)
            {
                float butt = reach[i] - 2f * ext[i];   // vzdálenost konce násady za úchopem (záporná = konec je pod rukou)
                float slide = Mathf.Max(0f, -butt - buttKeep);
                model.transform.localPosition += ax * slide;
                tipLocal += ax * slide;
            }
            w = 0f;
        }

        static float Smooth(float a, float b, float x) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, x));

        void LateUpdate()
        {
            if (rig == null || rig.armR == null) return;
            if (mode == 0 || holder == null) { w = 0f; return; }
            float dt = Time.deltaTime;
            w = Mathf.MoveTowards(w, 1f, dt * 6f);
            if (mode == 2) { MiningIK(); return; }
            Quaternion aR, aL; float eR, eL, lean, ang;
            Fishing(out aR, out aL, out eR, out eL, out lean, out ang, dt);
            rig.armR.localRotation = Quaternion.Slerp(rig.armR.localRotation, aR, w);
            if (rig.armL != null) rig.armL.localRotation = Quaternion.Slerp(rig.armL.localRotation, aL, w);
            if (rig.elbowR != null) rig.elbowR.localRotation = Quaternion.Slerp(rig.elbowR.localRotation, Quaternion.Euler(eR, 0, 0), w);
            if (rig.elbowL != null) rig.elbowL.localRotation = Quaternion.Slerp(rig.elbowL.localRotation, Quaternion.Euler(eL, 0, 0), w);
            if (rig.torso != null) rig.torso.localRotation = Quaternion.Slerp(rig.torso.localRotation, Quaternion.Euler(lean, 0, 0), w);
            // nářadí: násada v rovině vpřed–nahoru, úhel ang nad vodorovnou (90 = svisle vzhůru, > 90 = za hlavu)
            Vector3 f = transform.forward, u = Vector3.up, r = transform.right;
            float a = ang * Mathf.Deg2Rad;
            Vector3 d = (f * Mathf.Cos(a) + u * Mathf.Sin(a)).normalized;
            Vector3 p = Vector3.Cross(d, r);
            var want = Quaternion.LookRotation(d, p) * Quaternion.Inverse(Quaternion.LookRotation(ax, sec));
            holder.rotation = Quaternion.Slerp(holder.parent.rotation, want, w);
        }

        void Fishing(out Quaternion aR, out Quaternion aL, out float eR, out float eL, out float lean, out float ang, float dt)
        {
            float t = LifeSkills.PhaseT, tt = Time.time;
            // klidné držení: pravá ruka vpředu u pasu, levá níž na prutu u navijáku
            aR = Quaternion.Euler(-48f, -12f, 4f); eR = -42f;
            aL = Quaternion.Euler(-40f, 32f, 0f); eL = -50f;
            lean = 4f;
            ang = 32f + Mathf.Sin(tt * 1.3f) * 2f;
            switch (LifeSkills.phase)
            {
                case LifeSkills.Phase.Cast:
                    {
                        // nápřah za hlavu (0–0,35 s), švih vpřed (0,35–0,55 s), dojezd do držení
                        float wind = Smooth(0f, 0.32f, t), flick = Smooth(0.34f, 0.52f, t), settle = Smooth(0.55f, 0.85f, t);
                        aR = Quaternion.Slerp(Quaternion.Slerp(Quaternion.Slerp(aR, Quaternion.Euler(-160f, -5f, 10f), wind), Quaternion.Euler(-80f, -8f, 4f), flick), aR, settle);
                        eR = Mathf.Lerp(Mathf.Lerp(Mathf.Lerp(eR, -75f, wind), -12f, flick), eR, settle);
                        aL = Quaternion.Slerp(Quaternion.Slerp(Quaternion.Slerp(aL, Quaternion.Euler(-120f, 28f, 0f), wind), Quaternion.Euler(-70f, 30f, 0f), flick), aL, settle);
                        eL = Mathf.Lerp(Mathf.Lerp(Mathf.Lerp(eL, -80f, wind), -30f, flick), eL, settle);
                        lean = Mathf.Lerp(Mathf.Lerp(Mathf.Lerp(lean, -10f, wind), 16f, flick), lean, settle);
                        ang = Mathf.Lerp(Mathf.Lerp(Mathf.Lerp(ang, 115f, wind), 12f, flick), ang, settle);
                        break;
                    }
                case LifeSkills.Phase.Bite:
                    ang += Mathf.Sin(tt * 34f) * 7f - 6f;   // špička prutu cuká dolů
                    aR = Quaternion.Euler(-52f + Mathf.Sin(tt * 34f) * 4f, -12f, 4f);
                    lean = 7f;
                    break;
                case LifeSkills.Phase.Reel:
                    {
                        reelPull = Mathf.Lerp(reelPull, Mathf.Clamp(LifeSkills.zoneVel, -1f, 1f) * 0.5f + 0.5f, 1f - Mathf.Exp(-dt * 8f));
                        float tug = Mathf.Sin(tt * 9f) * 0.08f;   // ryba tahá
                        ang = Mathf.Lerp(28f, 68f, reelPull) - tug * 30f;
                        aR = Quaternion.Euler(Mathf.Lerp(-50f, -95f, reelPull), -12f, 4f);
                        eR = Mathf.Lerp(-40f, -65f, reelPull);
                        float crank = tt * 11f;   // levá ruka točí navijákem
                        aL = Quaternion.Euler(-46f + Mathf.Sin(crank) * 9f - reelPull * 20f, 32f, Mathf.Cos(crank) * 7f);
                        eL = -55f + Mathf.Sin(crank) * 10f;
                        lean = Mathf.Lerp(2f, -9f, reelPull);
                        break;
                    }
            }
        }

        /// <summary>Násada v rovině vpřed–nahoru postavy, úhel ang nad vodorovnou (90 = svisle vzhůru, > 90 = za hlavu).</summary>
        Vector3 ToolDir(float ang)
        {
            float a = ang * Mathf.Deg2Rad;
            return (transform.forward * Mathf.Cos(a) + Vector3.up * Mathf.Sin(a)).normalized;
        }

        void AimTool(Vector3 d)
        {
            Vector3 p = Vector3.Cross(d, transform.right);
            var want = Quaternion.LookRotation(d, p) * Quaternion.Inverse(Quaternion.LookRotation(ax, sec));
            holder.rotation = Quaternion.Slerp(holder.parent.rotation, want, w);
        }

        /// <summary>Klíčová póza švihu krumpáčem: pravá ruka (prostor trupu: boky = 0, +Z dopředu), směr lokte, úhel násady, předklon.</summary>
        struct SwingKey { public float s, ang, lean; public Vector3 h, pole; public SwingKey(float s, Vector3 h, float ang, float lean, Vector3 pole) { this.s = s; this.h = h; this.ang = ang; this.lean = lean; this.pole = pole; } }
        // cíle rukou leží v dosahu obou ramen (ramena ±0,31 m, paže ~0,5 m) – obě ruce tak vždy drží násadu
        static readonly SwingKey[] swing =
        {
            new SwingKey(0f,    new Vector3(-0.12f, 0.32f, 0.38f), 40f,  8f,   new Vector3(0.8f, -0.5f, -0.2f)),   // pohotovost před pasem
            new SwingKey(0.14f, new Vector3(-0.08f, 0.48f, 0.40f), 56f,  2f,   new Vector3(0.8f, -0.45f, -0.05f)),  // začíná zvedat
            new SwingKey(0.28f, new Vector3(0.02f, 0.68f, 0.33f), 86f,  -4f,  new Vector3(0.8f, -0.4f, 0.1f)),    // zvedá před sebou
            new SwingKey(0.50f, new Vector3(0.02f, 0.84f, 0.26f), 128f, -12f, new Vector3(0.7f, -0.3f, 0.6f)),    // nad hlavou, hlavice za zády
            new SwingKey(0.56f, new Vector3(0.02f, 0.72f, 0.36f), 60f,  6f,    new Vector3(0.7f, -0.1f, 0.2f)),    // švih přes čelo
            new SwingKey(LifeSkills.SwingHit, new Vector3(0.02f, 0.36f, 0.37f), -60f, 26f, new Vector3(0.7f, 0.2f, -0.3f)),   // úder do žíly (předklon)
            new SwingKey(0.74f, new Vector3(0.02f, 0.36f, 0.37f), -60f, 26f, new Vector3(0.7f, 0.2f, -0.3f)),   // dojezd
            new SwingKey(0.87f, new Vector3(-0.06f, 0.44f, 0.38f), 10f,  10f,  new Vector3(0.8f, -0.1f, -0.3f)),   // vytažení z žíly
            new SwingKey(1f,    new Vector3(-0.12f, 0.32f, 0.38f), 40f,  8f,   new Vector3(0.8f, -0.5f, -0.2f)),
        };

        /// <summary>Krumpáč obouruč (v0.25.2): pravá ruka vede švih po klíčových pózách (IK), levá drží konec násady pod ní –
        /// obě ruce jsou na násadě po celou dobu nápřahu i úderu.</summary>
        void MiningIK()
        {
            float s = LifeSkills.SwingPhase;
            int k = 0;
            while (k < swing.Length - 2 && s > swing[k + 1].s) k++;
            var a = swing[k]; var b = swing[k + 1];
            float u = Mathf.Clamp01((s - a.s) / Mathf.Max(1e-4f, b.s - a.s));
            u = b.s <= LifeSkills.SwingHit && a.s >= 0.5f ? u * u : Mathf.SmoothStep(0f, 1f, u);   // švih dolů zrychluje
            float lean = Mathf.Lerp(a.lean, b.lean, u), ang = Mathf.Lerp(a.ang, b.ang, u);
            Vector3 hR = Vector3.Lerp(a.h, b.h, u), poleR = Vector3.Lerp(a.pole, b.pole, u);
            if (rig.torso != null) rig.torso.localRotation = Quaternion.Slerp(rig.torso.localRotation, Quaternion.Euler(lean, 0, 0), w);
            Vector3 d = ToolDir(ang);
            // obě ruce musí na násadu dosáhnout: když levá nedosáhne na konec násady, posune se úchop k levému rameni
            // a pravá paže se dopočítá znovu (délky paží měřené ve světě – lokální délky rigu jsou škálované)
            var parR = rig.armR.parent;
            float reachL = rig.armL != null && rig.elbowL != null && rig.handL != null
                ? (Vector3.Distance(rig.armL.position, rig.elbowL.position) + Vector3.Distance(rig.elbowL.position, rig.handL.position)) * 0.93f : 0f;
            Quaternion qR = rig.armR.localRotation, q0 = qR, e0 = rig.elbowR != null ? rig.elbowR.localRotation : Quaternion.identity; float elR = 0f;
            for (int it = 0; it < 3; it++)
            {
                rig.ArmIK(false, hR, poleR, out qR, out elR);
                rig.armR.localRotation = qR;
                if (rig.elbowR != null) rig.elbowR.localRotation = Quaternion.Euler(elR, 0, 0);
                if (reachL <= 0f) break;
                Vector3 toL = holder.position - d * GripGap - rig.armL.position;
                float ex = toL.magnitude - reachL;
                if (ex <= 0.005f) break;
                hR -= parR.InverseTransformVector(toL.normalized * (ex + 0.01f));
            }
            if (w < 1f)
            {
                rig.armR.localRotation = Quaternion.Slerp(q0, qR, w);
                if (rig.elbowR != null) rig.elbowR.localRotation = Quaternion.Slerp(e0, Quaternion.Euler(elR, 0, 0), w);
            }
            AimTool(d);
            // levá ruka na konci násady pod pravou (násada má pod úchopem 0,3 m)
            if (rig.armL == null) return;
            var par = rig.armL.parent;
            Vector3 hL = par.InverseTransformPoint(holder.position - d * GripGap);
            rig.ArmIK(true, hL, new Vector3(-poleR.x, poleR.y, poleR.z), out var qL, out float elL);
            rig.armL.localRotation = Quaternion.Slerp(rig.armL.localRotation, qL, w);
            if (rig.elbowL != null) rig.elbowL.localRotation = Quaternion.Slerp(rig.elbowL.localRotation, Quaternion.Euler(elL, 0, 0), w);
        }

        public const float GripGap = 0.07f;
    }
}
