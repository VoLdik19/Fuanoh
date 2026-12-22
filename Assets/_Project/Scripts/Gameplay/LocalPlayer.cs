using System.Collections.Generic;
using UnityEngine;

namespace M2
{
    /// <summary>Hráčem ovládaná postava: pohyb, souboj, combo, dovednosti, sbírání, NPC.</summary>
    public class LocalPlayer : Avatar
    {
        public Character ch;
        public int saveSlot = -1;
        public CharacterController cc;
        public HumanoidRig rig;
        public CameraRig cam;

        // cíle kliknutí
        public Monster attackTarget;
        bool clickedTarget;   // attackTarget vybral hráč levým klikem (pro Nastavení → Další cíl sám)

        /// <summary>Nejbližší živé monstrum, které útočí na hráče (na klientovi: v boji do 8 m), do 15 m.</summary>
        public Monster NearestAggro()
        {
            Monster best = null; float bd = 15f;
            foreach (var m in World.I.monsters.Values)
            {
                if (m == null || m.dead || m.asleep || m.def.isMetin) continue;
                float d = m.Dist(transform.position) - m.radius;
                bool aggro = m.target == this || (m.target == null && m.InCombat && d < 8f);
                if (aggro && d < bd) { bd = d; best = m; }
            }
            return best;
        }
        public Monster selected;          // zobrazený cíl nahoře
        Npc talkTarget;
        GroundItem pickTarget;
        public RemotePlayer pvpTarget;    // soupeř v souboji (kliknutím na něj)
        MonoBehaviour chestTarget;   // truhla po bossovi nebo páka v chrámu
        float rightDownTime; bool rightPressed, rightRotated; RemotePlayer rightTarget;
        Vector3? moveDest;
        bool holdingGroundClick;

        // souboj
        int combo;
        // v0.14.0 (G3): série 4 úderů podle povolání (čísla = druh animace v HumanoidRig), čtvrtý je dokončovací
        static readonly int[] WarriorSeries = { 0, 1, 11, 2 }, NinjaSeries = { 12, 1, 13, 14 }, SuraSeries = { 0, 15, 1, 16 }, ShamanSeries = { 7, 8, 17, 9 };
        float attackT = -1f, attackDur, hitAt;
        bool hitDone;
        float comboResetAt;
        float lastCombatTime = -99f;
        float vy;
        public readonly float[] skillCd = new float[(int)SkillId.Count];
        // aktivní dovednost
        SkillId activeSkill; float skillT = -1f, skillDur; int skillHitsDone; Vector3 dashDir;

        float autosave = 30f, netSend;
        public float deadTime;
        public bool InCombat => Time.time - lastCombatTime < 6f;
        public override bool IsDead => ch == null || ch.hp <= 0;
        public override bool Hidden => ch != null && (ch.stealthTime > 0f || reviveGuard > 0f);
        /// <summary>v0.19.0: ochrana po oživení na místě – hráč je nesmrtelný a monstra ho nevidí (útok ji ukončí).</summary>
        public float reviveGuard;
        public const float ReviveGuardSeconds = 6f;
        public const float ReviveHereHp = 0.05f;
        bool ghostShown;
        float stealthStrikeUntil;

        /// <summary>Útok/dovednost ruší kamufláž; první úder z ní je silnější.</summary>
        void BreakStealth()
        {
            reviveGuard = 0f;
            if (ch.stealthTime <= 0f) return;
            ch.stealthTime = 0f;
            stealthStrikeUntil = Time.time + 1.2f;
        }
        public override float HP01 => ch == null ? 0 : ch.hp / Mathf.Max(1f, ch.stats.maxHP);
        public bool Busy => attackT >= 0f || skillT >= 0f;

        public static LocalPlayer Create(PlayerData data, int slot, CameraRig cam, int playerId)
        {
            var go = new GameObject("Player " + data.name);
            var p = go.AddComponent<LocalPlayer>();
            p.playerId = playerId;
            p.saveSlot = slot;
            Quests.Migrate(data);
            p.ch = new Character(data);
            // v0.27.1: starší save – nasazený předmět, který povolání nesmí nosit (štít u ninji / šamana), jde zpět do inventáře
            DropDisallowedGear(p.ch);
            p.playerName = data.name;
            p.level = data.level;
            p.cam = cam;
            p.cc = go.AddComponent<CharacterController>();
            p.cc.height = 1.8f; p.cc.radius = 0.35f; p.cc.center = new Vector3(0, 0.92f, 0);
            p.cc.slopeLimit = 50f; p.cc.stepOffset = 0.45f;
            p.rig = HumanoidRig.Build(go.transform, new Color(0.45f, 0.35f, 0.3f), new Color(0.25f, 0.2f, 0.18f));
            p.rig.SetJob(data.job, data.gender);
            p.rig.SetMounted(data.mounted, data.horseLook);
            p.RefreshLook();
            Vector3 start = data.hasPosition ? new Vector3(data.x, data.y, data.z) : World.TownSpawn;
            {
                var sm = WorldMap.At(start);
                Vector3 l = start - sm.origin;
                if (Mathf.Abs(l.x) > sm.half - 5 || Mathf.Abs(l.z) > sm.half - 5) start = World.TownSpawn;
            }
            p.TeleportTo(start, data.hasPosition ? data.rotY : 0f);
            p.ch.OnChanged += p.OnCharChanged;
            p.ch.OnLevelUp += () =>
            {
                FX.LevelUp(p.transform.position); Sfx.Play(SfxId.LevelUp); p.level = p.ch.data.level; Net.I?.SendPlayerState(p, true);
                GameUI.I?.BigBanner(Loc.T("Nový level!"), Loc.T("Dosáhl jsi levelu ") + p.ch.data.level, new Color(1f, 0.85f, 0.35f));   // v0.18.0 (U8)
            };
            cam.target = go.transform;
            cam.yaw = go.transform.eulerAngles.y;
            World.I.local = p;
            World.I.Register(p);
            return p;
        }

        void OnDestroy()
        {
            if (World.I != null) { World.I.Unregister(this); if (World.I.local == this) World.I.local = null; }
        }

        void OnCharChanged()
        {
            level = ch.data.level;
            RefreshLook();
        }

        string lookKey;
        public void RefreshLook()
        {
            var e = ch.data.equipment;
            string key = LookKey(e, ch.data.job, ch.data.gender, ch.data.mounted, ch.data.horseLook);
            if (key == lookKey) return;
            lookKey = key;
            rig.SetEquipment(e[0]?.id, e[0]?.plus ?? 0, e[1]?.id, e[1]?.plus ?? 0, e[2]?.id, e[3]?.id, e[4]?.id, e[5]?.id);
            Net.I?.SendPlayerState(this, true);
        }

        public static string LookKey(ItemInstance[] e, int job, int gender = 0, bool mounted = false, int horseLook = 0)
        {
            string s = "";
            for (int i = 0; i < 4; i++) s += (e[i] != null ? e[i].id + e[i].plus : "-") + "|";
            s += "j" + job + "|g" + gender;
            // boty a náramek až za povoláním a pohlavím (starší klienti je jen přeskočí)
            for (int i = 4; i < 6; i++) s += "|" + (e[i] != null ? e[i].id + e[i].plus : "-");
            return s + (mounted ? "|h1" : "|h0") + "|v" + horseLook;   // v0.27.0: vzhled koně až na konci (starší klienti ho přeskočí)
        }

        public void TeleportTo(Vector3 p, float rotY)
        {
            // v0.18.0 (U8): přesun dál než o kus (portál, teleportér, oživení ve vesnici) zakryje krátké ztmavení
            if (Flat(p - transform.position).magnitude > 25f) GameUI.I?.FadeIn(0.75f);
            World.I?.EnsureMapAt(p);   // v0.17.0 (O2): cílová mapa se postaví při prvním vstupu
            cc.enabled = false;
            p.y = WorldMap.HeightAt(p.x, p.z) + 0.1f;
            // v0.24.0: plošina těsně nad terénem (molo nad mořem) – postavit hráče na ni, ne pod ni
            if (Kaleth.On(p))
            {
                Physics.SyncTransforms();
                float top = Mathf.Max(p.y, Kaleth.WaterLevel) + 3.5f;   // nad mořem hledat molo od hladiny
                foreach (var h in Physics.RaycastAll(new Vector3(p.x, top, p.z), Vector3.down, top - p.y + 0.1f, ~0, QueryTriggerInteraction.Ignore))
                    if (!h.collider.transform.IsChildOf(transform) && h.collider is BoxCollider && h.point.y > p.y && h.point.y < top - 0.1f) p.y = Mathf.Max(p.y, h.point.y + 0.1f);
            }
            transform.position = p;
            transform.rotation = Quaternion.Euler(0, rotY, 0);
            cc.enabled = true;
            ClearOrders();
        }

        /// <summary>Zapomene, kam postava šla a co chtěla udělat (útok, rozhovor, sebrání, truhla, souboj, cíl z mapy).</summary>
        void ClearOrders()
        {
            attackTarget = null; talkTarget = null; pickTarget = null; pvpTarget = null; chestTarget = null;
            moveDest = null; mapDest = null;
        }

        // ---------- Avatar ----------
        /// <summary>v0.25.1 (D4): monstrum mimo záběr kamery (za zády nebo daleko do strany).</summary>
        public bool BehindCamera(Vector3 p)
        {
            var c = cam != null ? cam.cam : null;
            if (c == null) return false;
            var v = c.WorldToViewportPoint(p + Vector3.up);
            return v.z < 0f || v.x < 0.03f || v.x > 0.97f || v.y < 0.02f;
        }

        public override void ReceiveMobAttack(Monster m, int attack)
        {
            if (IsDead || reviveGuard > 0f) return;
            if (m != null && BehindCamera(m.transform.position)) SoundCues.Add(SoundCues.Kind.Behind, m.transform.position);   // v0.25.1 (D4)
            lastCombatTime = Time.time;
            CancelGather(true);
            int dmg = ch.TakeHit(attack);
            rig.Flash();
            Sfx.Play(SfxId.PlayerHurt, 0.6f);
            float frac = dmg / (float)Mathf.Max(1, ch.stats.maxHP);
            CameraRig.Shake(Mathf.Clamp(0.05f + frac * 0.6f, 0.05f, 0.22f));
            PostFX.Hurt(0.35f + frac * 2f);
            FX.Number(transform.position + Vector3.up * 2.1f, FX.Num(dmg), new Color(1f, 0.35f, 0.3f), 0.9f);
            // šaman – Odraz vrací část zranění
            if (ch.reflectTime > 0f && m != null && !m.dead && !m.def.isMetin)
            {
                int rd = Mathf.Max(1, dmg * ch.reflectPct / 100);
                World.I.HitMonster(m, rd, false, this, 0f);
                FX.Burst(transform.position + Vector3.up * 1.2f, DB.Skills[(int)SkillId.Reflect].color, 6, 3f);
            }
            if (ch.hp <= 0) Die();
        }

        /// <summary>Zranění od pasti nebo útoku bosse v chrámu: podíl max. HP bez obrany (aby past zraňovala stejně na každém levelu).</summary>
        public void TakeTrapDamage(float pctMaxHp, string what)
        {
            if (IsDead || reviveGuard > 0f) return;
            lastCombatTime = Time.time;
            int dmg = Mathf.Max(1, Mathf.RoundToInt(ch.stats.maxHP * pctMaxHp));
            ch.hp -= dmg;
            TrapHits++;
            rig.Flash();
            Sfx.Play(SfxId.PlayerHurt, 0.6f);
            CameraRig.Shake(0.12f);
            PostFX.Hurt(0.5f + pctMaxHp * 2f);
            FX.Number(transform.position + Vector3.up * 2.1f, FX.Num(dmg), new Color(1f, 0.5f, 0.2f), 1f);
            if (ch.hp <= 0) { ch.Msg(what + Loc.T(" – padl jsi."), new Color(1f, 0.4f, 0.4f)); Die(); }
            Net.I?.SendPlayerState(this, true);
        }

        /// <summary>Testy: kolikrát lokálního hráče zranila past nebo zóna bosse.</summary>
        public static int TrapHits;

        void Die()
        {
            if (Mounted) Dismount(true);
            Sfx.Play(SfxId.PlayerDie);
            ch.hp = 0;
            rig.dead = true;
            deadTime = 0f;
            attackT = -1f; skillT = -1f;
            ClearOrders(); StopFollow(false);
            reviveGuard = 0f;
            ch.data.stDeaths++;
            ch.Msg(Loc.T("Byl jsi poražen."), new Color(1f, 0.4f, 0.4f));
            Net.I?.SendPlayerState(this, true);
        }

        /// <summary>v0.19.0: ve vesnici bez ztráty EXP a s polovinou HP; na místě s 5 % HP, krátkou ochranou
        /// a 40% šancí, že zmizí 10–15 % z právě plněné EXP kuličky (nikdy pod její začátek).</summary>
        public void Respawn(bool inTown)
        {
            rig.dead = false;
            if (inTown)
            {
                ch.hp = ch.stats.maxHP * 0.5f;
                ch.sp = Mathf.Max(ch.sp, ch.stats.maxSP * 0.3f);
                TeleportTo(World.TownSpawnFor(transform.position), 0f);
            }
            else
            {
                ch.hp = Mathf.Max(1f, ch.stats.maxHP * ReviveHereHp);
                ch.sp = Mathf.Max(ch.sp, ch.stats.maxSP * 0.1f);
                reviveGuard = ReviveGuardSeconds;
                ch.ReviveHerePenalty(Random.value);
                FX.Ring(transform.position, 2.2f, new Color(1f, 0.92f, 0.6f));
            }
            Net.I?.SendPlayerState(this, true);
        }

        public void OnKillReward(MobDef m, float share = 1f, Vector3? at = null)
        {
            float f = Character.ExpLevelFactor(ch.data.level, m.level);
            bool dungeon = DB.IsDungeonMob(m.id);
            if (dungeon) f = Mathf.Max(f, ch.data.level <= 36 ? 0.75f : 0.2f) * 1.5f;   // dungeon: +50 % a menší postih za level do Lv 36
            long exp = (long)Mathf.Round(m.exp * DB.MobExpRate(m.level) * f * share);
            if (ch.data.level - m.level >= 16 && !m.isBoss && !(dungeon && ch.data.level <= 36)) exp = 0;
            if (exp > 0) ch.AddExp(exp);
            ch.data.kills++;
            if (m.isMetin) { ch.data.metinKills++; ch.Msg(m.name + Loc.T(" byl zničen!"), new Color(1f, 0.8f, 0.4f)); }
            if (m.isBoss) ch.Msg(Loc.T("Porazil jsi bosse: ") + m.name + "!", new Color(1f, 0.6f, 0.2f));
            // v0.21.0 (K8): statistiky
            if (m.isBoss) ch.data.stBossKills++;
            if (m.elite) ch.data.stEliteKills++;
            if (m.id == Dungeon.BossId) ch.data.stNevreth++;
            if (m.id == Mine.BossId) ch.data.stMine++;
            if (m.id == Temple.BossId) ch.data.stTemple++;
            if (m.id == SoulTree.BossId) ch.data.stTree++;
            Legend.OnKill(this, m);   // v0.28.0 (H3)
            // úkol
            var d = ch.data;
            if (d.horseQuest == 1 && m.id == HorseQuestTarget && d.horseQuestProgress < HorseQuestCount)
            {
                d.horseQuestProgress++;
                ch.Msg(Loc.T("Úkol „Kanci na pastvině“: ") + d.horseQuestProgress + "/" + HorseQuestCount, new Color(0.6f, 1f, 0.6f));
                if (d.horseQuestProgress >= HorseQuestCount) ch.Msg(Loc.T("Úkol splněn! Vrať se ke Stájníkovi."), new Color(0.6f, 1f, 0.6f));
            }
            if (d.rideQuest == 1 && RideQuestMob(m.id) && d.rideQuestKills < RideQuestKills)
            {
                d.rideQuestKills++;
                ch.Msg(Loc.T("Úkol „Jezdecký výcvik“: ") + d.rideQuestKills + "/" + RideQuestKills, new Color(0.6f, 1f, 0.6f));
                if (RideQuestDone) ch.Msg(Loc.T("Úkol splněn! Vrať se ke Stájníkovi."), new Color(0.6f, 1f, 0.6f));
            }
            // v0.20.0: všechny přijaté úkoly (příběh, vedlejší, denní); „v pásmu“ a „v dungeonu“ podle místa, kde monstrum padlo
            Vector3 pos = at ?? transform.position;
            foreach (var q in Quests.Active(d))
            {
                int v = Quests.KillValue(q, m, pos);
                int cur = Quests.RawProgress(d, q);
                if (v <= 0 || cur >= q.count) continue;
                cur = Mathf.Min(q.count, cur + v);
                Quests.SetProgress(d, q, cur);
                ch.Msg(Loc.T("Úkol „") + q.title + "“: " + cur + "/" + q.count, new Color(0.6f, 1f, 0.6f));
                if (cur >= q.count) QuestObjectiveDone(q);
            }
        }

        // ---------- Předměty ----------
        public void GiveItem(ItemInstance it, int yang)
        {
            if (yang > 0)
            {
                ch.data.yang += yang;
                ch.data.stYangEarned += yang;
                Sfx.Play(SfxId.Coin, 0.7f);
                ch.Msg(Loc.T("Získal jsi ") + Loc.Money(yang) + ".", new Color(1f, 0.9f, 0.4f));
            }
            if (it != null)
            {
                string name = it.DisplayName; int cnt = it.count;
                if (ch.inv.Add(it)) { Sfx.Play(SfxId.Pickup, 0.7f); ch.Msg(Loc.T("Získal jsi: ") + name + (cnt > 1 ? " ×" + cnt : ""), new Color(0.85f, 0.95f, 1f)); }
                else { DropAtFeet(it); ch.Msg(Loc.T("Inventář je plný – leží u tebe na zemi: ") + name, new Color(1f, 0.6f, 0.4f)); }
            }
            ch.Changed();
        }

        /// <summary>v0.29.1: co se nevešlo do inventáře (odměna, truhla, obchod), leží na zemi u hráče – dřív se ztratilo.</summary>
        public void DropAtFeet(ItemInstance it)
        {
            if (it == null || it.count <= 0) return;
            Vector3 pos = WorldMap.GroundAt(Dungeon.ClampInside(transform.position + new Vector3(Random.Range(-0.8f, 0.8f), 0, Random.Range(-0.8f, 0.8f)), transform.position));
            if (World.I.authority) World.I.SpawnDrop(it, 0, pos, playerId);
            else Net.I?.ClientDropItem(it, pos);
        }

        void TryPickup(GroundItem g)
        {
            if (g == null) return;
            if (g.item != null && !ch.inv.HasSpaceFor(g.item)) { ch.Msg(Loc.T("Inventář je plný."), new Color(1f, 0.5f, 0.4f)); return; }
            if (!g.CanPick(playerId)) { ch.Msg(Loc.T("Tento předmět ti nepatří."), new Color(1f, 0.6f, 0.4f)); return; }
            if (World.I.authority)
            {
                if (World.I.TryTakeDrop(g.id, playerId, out var it, out int yang)) GiveItem(it, yang);
            }
            else Net.I?.ClientRequestPickup(g.id);
        }

        public void RequestPickup(GroundItem g) => TryPickup(g);

        /// <summary>Vyhodí předmět z inventáře na zem před hráče. Kdokoliv ho může sebrat, za 5 minut zmizí.</summary>
        public void DropItem(InvEntry e)
        {
            if (e == null || IsDead || !ch.data.inventory.Contains(e)) return;
            if (Legend.Bound(e.item)) { ch.Msg(Loc.T("Legendární zbraň patří jen tobě."), new Color(1f, 0.75f, 0.4f)); return; }
            if (e.item.locked) { ch.Msg(Loc.T("Předmět je zamčený (Ctrl + PTM odemkne)."), new Color(1f, 0.75f, 0.4f)); return; }
            var it = e.item;
            ch.data.inventory.Remove(e);
            Vector3 pos = WorldMap.GroundAt(transform.position + transform.forward * 1.2f + new Vector3(Random.Range(-0.3f, 0.3f), 0, Random.Range(-0.3f, 0.3f)));
            if (World.I.authority) World.I.SpawnDrop(it, 0, pos, 0);
            else Net.I?.ClientDropItem(it, pos);
            ch.Msg(Loc.T("Vyhodil jsi: ") + it.DisplayName + (it.count > 1 ? " ×" + it.count : ""), new Color(0.85f, 0.85f, 0.85f));
            Sfx.Play(SfxId.Pickup, 0.5f);
            ch.Changed();
        }

        public void PickupNearest()
        {
            var g = World.I.NearestDrop(transform.position, 3f, playerId);
            if (g != null) TryPickup(g);
        }

        // ---------- Dovednosti a hotbar ----------
        public void UseHotbar(int i)
        {
            var h = ch.data.hotbar[i];
            if (h == null || h.kind == 0) return;
            if (h.kind == 1) UseSkill((SkillId)h.skill);
            else if (h.kind == 2)
            {
                var e = ch.FindItem(h.itemId);
                if (e == null) { ch.Msg(Loc.T("Nemáš tento předmět.")); return; }
                UseItem(e);
            }
        }

        public void UseItem(InvEntry e)
        {
            if (IsDead) return;
            if (e.item.id == "horse_medal") { Mount(); return; }
            if (e.item.id == "fishing_rod") { LifeSkills.StartFishing(this); return; }   // v0.24.0
            if (e.item.id == "pickaxe") { ch.Msg(Loc.T("Krumpáčem těžíš kliknutím na žílu rudy v Dolech Kalethu.")); return; }
            if (ch.Use(e, out bool town))
            {
                if (e.item.Def != null && e.item.Def.type == ItemType.Potion) Sfx.Play(SfxId.Potion, 0.8f);
                else if (e.item.Def != null && e.item.Def.IsEquip) Sfx.Play(SfxId.Equip, 0.8f);
                if (e.item.Def != null && e.item.Def.type == ItemType.Potion) FX.Burst(transform.position + Vector3.up * 1.2f, e.item.Def.elixir > 0 ? e.item.Def.color : e.item.Def.healHP > 0 ? new Color(1f, 0.3f, 0.3f) : new Color(0.3f, 0.5f, 1f), e.item.Def.elixir > 0 ? 16 : 8, 2f);
                if (town) { TeleportTo(World.TownSpawnFor(transform.position), 0f); ch.Msg(Loc.T("Vrátil ses do vesnice.")); }
            }
        }

        public void UseSkill(SkillId s)
        {
            if (IsDead || skillT >= 0f) return;
            float lvl = ch.SkillPower(s);   // síla podle tieru (desetinná: M10 = 5, S10 = 12, G6 = 22, P3 = 35)
            var d = DB.Skills[(int)s];
            if (!DB.SkillOf(s, ch.data.job, ch.data.skillGroup)) return;
            if (lvl <= 0) { ch.Msg(Loc.T("Dovednost ") + d.name + Loc.T(" ještě neumíš (bod dovedností od levelu 5, okno ") + Keybinds.Name(Act.Skills) + ")."); return; }
            if (s >= SkillId.RepetitiveShot && s <= SkillId.PoisonArrow && s != SkillId.FeatherWalk && !HasBow) { ch.Msg(Loc.T("K této dovednosti potřebuješ luk.")); return; }
            if (skillCd[(int)s] > 0f) { ch.Msg(d.name + Loc.T(": ještě se nenabila.")); return; }
            Monster tgt = null;
            RemotePlayer pvpTgt = null;
            float range = TargetRange(s);
            if (range > 0f)
            {
                // v souboji: soupeř má přednost, pokud je vybraný nebo nemáš vybrané monstrum
                var opp = DuelOpponent(range);
                bool preferPvp = opp != null && (pvpTarget == opp || ((attackTarget == null || attackTarget.dead) && (selected == null || selected.dead)));
                if (!preferPvp) tgt = SkillTarget(range);
                if (tgt == null) pvpTgt = opp;
                if (tgt == null && pvpTgt == null) { ch.Msg(Loc.T("Žádný cíl v dosahu.")); return; }
            }
            int cost = ch.SkillSP(s);
            if (ch.sp < cost) { ch.Msg(Loc.T("Nemáš dost SP."), new Color(0.5f, 0.6f, 1f)); return; }
            if (!EnsureOnFoot()) return;   // v0.29.1: z koně až ve chvíli, kdy dovednost opravdu proběhne
            ch.sp -= cost;
            attackT = -1f; // dovednost přeruší běžný útok
            if (s != SkillId.Stealth) BreakStealth();
            skillCd[(int)s] = d.cooldown;
            activeSkill = s;
            skillTarget = tgt;
            skillPvp = pvpTgt;
            skillHitsDone = 0;
            moveDest = null;
            switch (s)
            {
                case SkillId.ThreeWayCut:
                    FaceNearest(4f);
                    skillDur = 0.9f;
                    break;
                case SkillId.SwordSpin:
                    skillDur = 0.8f;
                    break;
                case SkillId.SwordAura:
                    skillDur = 0.5f;
                    ch.auraTime = 60f + lvl * 4f; ch.auraBonus = ch.SkillScaled(s, 10 + lvl * 4);
                    ch.Changed();
                    ch.Msg(Loc.T("Záře čepele: +") + ch.auraBonus + Loc.T(" útok."), d.color);
                    break;
                case SkillId.Berserk:
                    skillDur = 0.5f;
                    ch.berserkTime = 45f + lvl * 3f; ch.berserkBonus = Mathf.RoundToInt(15 + lvl * 2);
                    ch.Changed();
                    ch.Msg(Loc.T("Berserk: +") + ch.berserkBonus + Loc.T(" % rychlost útoku."), d.color);
                    break;
                case SkillId.Dash:
                    FaceNearest(9f);
                    skillDur = 0.4f;
                    dashDir = transform.forward;
                    break;
                // ---- šaman: Dračí moc ----
                case SkillId.FlyingTalisman:
                    FaceTo(SkillTgtPos, 1f);
                    skillDur = 0.6f;
                    break;
                case SkillId.ShootingDragon:
                    FaceTo(SkillTgtPos, 1f);
                    skillDur = 0.9f;
                    break;
                case SkillId.DragonRoar:
                    skillDur = 0.7f;
                    break;
                case SkillId.Blessing:
                    skillDur = 0.6f;
                    ch.blessTime = 60f + lvl * 4f; ch.blessBonus = ch.SkillScaled(s, 10 + lvl * 3);
                    ch.Changed();
                    ch.Msg(Loc.T("Požehnání: +") + ch.blessBonus + Loc.T(" obrana."), d.color);
                    break;
                case SkillId.Reflect:
                    skillDur = 0.6f;
                    ch.reflectTime = 60f + lvl * 3f; ch.reflectPct = Mathf.RoundToInt(10 + lvl * 2);
                    ch.Msg(Loc.T("Odraz: vracíš ") + ch.reflectPct + Loc.T(" % zranění."), d.color);
                    break;
                // ---- ninja: atentátník ----
                case SkillId.Ambush:
                    FaceNearest(4f);
                    skillDur = 0.6f;
                    break;
                case SkillId.FastAttack:
                    FaceTo(SkillTgtPos, 1f);
                    skillDur = 0.45f;
                    dashDir = Flat(SkillTgtPos - transform.position).normalized;
                    dashLeft = Mathf.Max(0f, tgt != null ? tgt.Dist(transform.position) - tgt.radius - 1f : Flat(SkillTgtPos - transform.position).magnitude - 1.4f);
                    break;
                case SkillId.RollingDagger:
                    skillDur = 0.8f;
                    break;
                case SkillId.Stealth:
                    skillDur = 0.4f;
                    ch.stealthTime = 10f + lvl * 0.75f;
                    ch.Msg(Loc.T("Kamufláž: ") + Mathf.RoundToInt(ch.stealthTime) + Loc.T(" s neviditelnosti."), d.color);
                    break;
                case SkillId.PoisonCloud:
                    skillDur = 0.5f;
                    PoisonCloud.Create(transform.position + transform.forward * 2.5f, this, 0.45f + lvl * 0.03f, 6f, d.color);
                    break;
                // ---- sura: magické zbraně ----
                case SkillId.FingerStrike:
                    FaceTo(SkillTgtPos, 1f);
                    skillDur = 0.5f;
                    break;
                case SkillId.DragonSwirl:
                    skillDur = 0.8f;
                    break;
                case SkillId.EnchantedBlade:
                    skillDur = 0.6f;
                    ch.bladeTime = 60f + lvl * 3f; ch.bladeBonus = ch.SkillScaled(s, 8 + lvl * 3); ch.bladeSteal = 2 + Mathf.FloorToInt(lvl / 4f);
                    ch.Changed();
                    ch.Msg(Loc.T("Pijavá čepel: +") + ch.bladeBonus + Loc.T(" útok, ") + ch.bladeSteal + Loc.T(" % zranění jako HP."), d.color);
                    break;
                case SkillId.Fear:
                    skillDur = 0.6f;
                    ch.fearTime = 60f + lvl * 3f; ch.fearPct = Mathf.Min(40, Mathf.RoundToInt(10 + lvl));
                    ch.Msg(Loc.T("Strach: nepřátelé ti dávají o ") + ch.fearPct + Loc.T(" % menší zranění."), d.color);
                    break;
                case SkillId.EnchantedArmor:
                    skillDur = 0.6f;
                    ch.armorTime = 60f + lvl * 4f; ch.armorBonus = ch.SkillScaled(s, 12 + lvl * 3);
                    ch.Changed();
                    ch.Msg(Loc.T("Runový krunýř: +") + ch.armorBonus + Loc.T(" obrana."), d.color);
                    break;
                case SkillId.DragonAid:
                    skillDur = 0.6f;
                    ch.dragonAidTime = 60f + lvl * 4f; ch.dragonAidBonus = Mathf.RoundToInt(5 + lvl);
                    ch.Changed();
                    ch.Msg(Loc.T("Bystré oko: +") + ch.dragonAidBonus + Loc.T(" % kritický zásah."), d.color);
                    break;
                // ---- druhé skupiny ----
                case SkillId.SpiritStrike: FaceNearest(8f); skillDur = 0.6f; break;
                case SkillId.Bash: FaceNearest(4f); skillDur = 0.6f; break;
                case SkillId.Stump: skillDur = 0.6f; break;
                case SkillId.SwordStrike: FaceNearest(5f); skillDur = 0.5f; break;
                case SkillId.StrongBody: BuffSkill(d, Character.BuffStat.Defense, ch.SkillScaled(s, 15 + lvl * 3), 60f + lvl * 4f, Loc.T(" obrana")); break;
                case SkillId.LightningThrow:
                case SkillId.DarkStrike:
                    FaceTo(SkillTgtPos, 1f); skillDur = 0.6f; break;
                case SkillId.FireArrow:
                case SkillId.PoisonArrow:
                    // výstřel z luku v polovině dovednosti (0,3 s) = 45 % animace
                    FaceTo(SkillTgtPos, 1f); skillDur = 0.6f; break;
                case SkillId.SummonLightning:
                    FaceTo(SkillTgtPos, 1f); skillDur = 0.8f; break;
                case SkillId.ArrowShower:
                    FaceTo(SkillTgtPos, 1f); skillDur = 0.8f; break;
                case SkillId.RepetitiveShot: FaceTo(SkillTgtPos, 1f); skillDur = 0.9f; break;
                case SkillId.LightningClaw: skillDur = 0.6f; break;
                case SkillId.FlameStrike: FaceNearest(5f); skillDur = 0.6f; break;
                case SkillId.Cure:
                    {
                        skillDur = 0.5f;
                        float heal = ch.SkillScaled(s, 300 + lvl * 60);
                        ch.hp = Mathf.Min(ch.stats.maxHP, ch.hp + heal);
                        FX.Number(transform.position + Vector3.up * 2.3f, "+" + Mathf.RoundToInt(heal), new Color(0.4f, 1f, 0.4f), 1f);
                    }
                    break;
                case SkillId.Swiftness: BuffSkill(d, Character.BuffStat.MoveSpeed, Mathf.RoundToInt(10 + lvl), 60f + lvl * 3f, Loc.T(" % rychlost pohybu")); break;
                case SkillId.AttackUp: BuffSkill(d, Character.BuffStat.Attack, ch.SkillScaled(s, 8 + lvl * 3), 60f + lvl * 4f, Loc.T(" útok")); break;
                case SkillId.FeatherWalk: BuffSkill(d, Character.BuffStat.MoveSpeed, Mathf.RoundToInt(20 + lvl * 2), 30f + lvl * 2f, Loc.T(" % rychlost pohybu")); break;
                case SkillId.DarkProtection: BuffSkill(d, Character.BuffStat.DamageReduce, Mathf.Min(35, Mathf.RoundToInt(10 + lvl)), 60f + lvl * 3f, Loc.T(" % menší přijaté zranění")); break;
                case SkillId.FlameSpirit:
                    skillDur = 0.6f;
                    FlameSpirit.Create(this, SkillMul(s), 10f, d.color);
                    break;
                case SkillId.DarkOrb:
                    FaceNearest(12f); skillDur = 0.5f;
                    DarkOrb.Create(this, HandPos, transform.forward, SkillMul(s), d.color);
                    break;
            }
            rig.PlaySkill(s, skillDur);   // v0.16.0 (G3): každá dovednost má vlastní pohyb
            SkillFX.Play(rig, s, d.color, skillDur);   // v0.16.0: efekty načasované podle animace
            skillT = 0f;
            Sfx.Play(Sfx.ForSkill(s), 0.9f);
            Net.I?.SendFx(this, (int)s + 10);
        }

        float SkillMul(SkillId s)
        {
            float l = ch.SkillPower(s);
            switch (s)
            {
                case SkillId.ThreeWayCut: return 1.3f + l * 0.08f;
                case SkillId.SwordSpin: return 1.6f + l * 0.1f;
                case SkillId.Dash: return 1.8f + l * 0.1f;
                case SkillId.FlyingTalisman: return 1.5f + l * 0.09f;
                case SkillId.ShootingDragon: return 2.3f + l * 0.13f;
                case SkillId.DragonRoar: return 1.6f + l * 0.1f;
                case SkillId.SpiritStrike: return 1.8f + l * 0.1f;
                case SkillId.Bash: return 2.2f + l * 0.12f;
                case SkillId.Stump: return 1.4f + l * 0.08f;
                case SkillId.SwordStrike: return 1.7f + l * 0.1f;
                case SkillId.LightningThrow: return 1.6f + l * 0.09f;
                case SkillId.SummonLightning: return 1.9f + l * 0.11f;
                case SkillId.LightningClaw: return 1.5f + l * 0.09f;
                case SkillId.RepetitiveShot: return 0.75f + l * 0.04f;
                case SkillId.ArrowShower: return 1.6f + l * 0.1f;
                case SkillId.FireArrow: return 2.3f + l * 0.13f;
                case SkillId.PoisonArrow: return 1.2f + l * 0.07f;
                case SkillId.DarkStrike: return 2.0f + l * 0.11f;
                case SkillId.FlameStrike: return 1.8f + l * 0.1f;
                case SkillId.FlameSpirit: return 0.6f + l * 0.04f;
                case SkillId.DarkOrb: return 1.5f + l * 0.09f;
                case SkillId.Ambush: return 2.4f + l * 0.14f;
                case SkillId.FastAttack: return 1.7f + l * 0.1f;
                case SkillId.RollingDagger: return 1.4f + l * 0.09f;
                case SkillId.FingerStrike: return 2.1f + l * 0.12f;
                case SkillId.DragonSwirl: return 1.5f + l * 0.1f;
            }
            return 1f;
        }

        void UpdateSkill(float dt)
        {
            skillT += dt;
            float k = skillT / skillDur;
            switch (activeSkill)
            {
                case SkillId.ThreeWayCut:
                    {
                        int should = Mathf.Min(3, Mathf.FloorToInt(k * 3f + 0.6f));
                        while (skillHitsDone < should)
                        {
                            skillHitsDone++;
                            DoHits(3.2f, 70f, SkillMul(activeSkill), 0.6f, DB.Skills[0].color, 8);
                        }
                    }
                    break;
                case SkillId.SwordSpin:
                    {
                        int should = k > 0.75f ? 2 : k > 0.3f ? 1 : 0;
                        while (skillHitsDone < should) { skillHitsDone++; DoHits(4.5f, 180f, SkillMul(activeSkill), 1.5f, DB.Skills[1].color, 10); }
                    }
                    break;
                case SkillId.Dash:
                    if (k < 1f) cc.Move(dashDir * 22f * dt + Vector3.down * 2f * dt);
                    if (skillHitsDone == 0 && k > 0.5f) { skillHitsDone = 1; DoHits(3f, 180f, SkillMul(activeSkill), 2.5f, DB.Skills[4].color, 6); }
                    break;
                case SkillId.Ambush:
                    if (skillHitsDone == 0 && k > 0.55f) { skillHitsDone = 1; DoHits(3.2f, 45f, SkillMul(activeSkill), 0.5f, DB.Skills[(int)SkillId.Ambush].color, 12); }
                    break;
                case SkillId.FastAttack:
                    {
                        float step = Mathf.Min(dashLeft, 26f * dt);
                        if (step > 0f) { cc.Move(dashDir * step + Vector3.down * 2f * dt); dashLeft -= step; }
                        if (skillHitsDone == 0 && k > 0.6f)
                        {
                            skillHitsDone = 1;
                            var c = DB.Skills[(int)SkillId.FastAttack].color;
                            FX.Ring(transform.position, 3f, c);
                            AreaHits(transform.position, 3f, SkillMul(activeSkill), 0.8f, c, 8);
                        }
                    }
                    break;
                case SkillId.RollingDagger:
                case SkillId.DragonSwirl:
                    {
                        int should = k > 0.75f ? 2 : k > 0.3f ? 1 : 0;
                        var c = DB.Skills[(int)activeSkill].color;
                        float r = activeSkill == SkillId.DragonSwirl ? 4.5f : 4f;
                        while (skillHitsDone < should) { skillHitsDone++; AreaHits(transform.position, r, SkillMul(activeSkill), 1f, c, 8); }
                    }
                    break;
                case SkillId.FingerStrike:
                    if (skillHitsDone == 0 && k > 0.5f)
                    {
                        skillHitsDone = 1;
                        var c = DB.Skills[(int)SkillId.FingerStrike].color;
                        if (SkillTgtOk)
                        {
                            FX.Bolt(HandPos, SkillTgtPos + Vector3.up, c, 0.4f, 0.2f, 0f);
                            HitSkillTarget(SkillMul(activeSkill), 0.6f, c, 12);
                        }
                    }
                    break;
                case SkillId.FlyingTalisman:
                    if (skillHitsDone == 0 && k > 0.5f)
                    {
                        skillHitsDone = 1;
                        var c = DB.Skills[(int)SkillId.FlyingTalisman].color;
                        if (SkillTgtOk)
                        {
                            Vector3 tp = SkillTgtPos;
                            FX.Bolt(HandPos, tp + Vector3.up, c, 0.35f, 0.8f, 0f);
                            AreaHits(tp, 2.8f, SkillMul(activeSkill), 0.3f, c, 6);
                        }
                    }
                    break;
                case SkillId.ShootingDragon:
                    if (skillHitsDone == 0 && k > 0.45f)
                    {
                        skillHitsDone = 1;
                        var c = DB.Skills[(int)SkillId.ShootingDragon].color;
                        if (SkillTgtOk)
                        {
                            Vector3 tp = SkillTgtPos;
                            // „drak“ = řetěz ohnivých koulí, hlava největší
                            for (int i = 0; i < 7; i++)
                                FX.Bolt(HandPos, tp + Vector3.up, Color.Lerp(c, new Color(1f, 0.9f, 0.4f), i / 7f), 0.6f - i * 0.06f, 1.6f + Mathf.Sin(i) * 0.6f, i * 0.035f);
                            AreaHits(tp, 3.5f, SkillMul(activeSkill), 1f, c, 14);
                            FX.Ring(tp, 3.5f, c);
                        }
                    }
                    break;
                case SkillId.DragonRoar:
                    if (skillHitsDone == 0 && k > 0.4f)
                    {
                        skillHitsDone = 1;
                        var c = DB.Skills[(int)SkillId.DragonRoar].color;
                        FX.Ring(transform.position, 5.5f, c);
                        FX.Burst(transform.position + Vector3.up, c, 30, 7f);
                        AreaHits(transform.position, 5.5f, SkillMul(activeSkill), 2f, c, 6);
                    }
                    break;
            }
            UpdateSecondGroup(k);
            if (skillT >= skillDur) skillT = -1f;
        }

        // ---------- Souboj ----------
        Monster skillTarget, castTarget;
        /// <summary>Cíl dovednosti v souboji (soupeř), když cílem není monstrum.</summary>
        RemotePlayer skillPvp;
        bool SkillTgtOk => (skillTarget != null && !skillTarget.dead) || (skillPvp != null && !skillPvp.IsDead && Social.DuelActive);
        Vector3 SkillTgtPos => skillTarget != null && !skillTarget.dead ? skillTarget.transform.position
            : skillPvp != null ? skillPvp.Pos : transform.position + transform.forward * 8f;

        /// <summary>Zásah cíle dovednosti – monstra, nebo soupeře v souboji.</summary>
        void HitSkillTarget(float mul, float knock, Color c, int fx)
        {
            if (skillTarget != null && !skillTarget.dead) HitOne(skillTarget, mul, knock, c, fx);
            else if (skillPvp != null && !skillPvp.IsDead && Social.DuelActive) HitPlayer(skillPvp, mul);
        }

        /// <summary>Soupeř v souboji, pokud je naživu a do r metrů (jinak null).</summary>
        public RemotePlayer DuelOpponent(float r)
        {
            if (!Social.DuelActive || World.I == null) return null;
            var o = World.I.FindAvatar(Social.duelWith) as RemotePlayer;
            if (o == null || o.IsDead) return null;
            return Flat(o.Pos - transform.position).magnitude <= r + 0.5f ? o : null;
        }
        float dashLeft;
        /// <summary>Místo, odkud vyletí šíp (luk v levé ruce).</summary>
        Vector3 BowPos => rig.bowMount != null ? rig.bowMount.position + transform.forward * 0.1f : rig.shieldHolder != null ? rig.shieldHolder.position + transform.forward * 0.3f : HandPos;
        Vector3 HandPos => rig.weaponHolder != null ? rig.weaponHolder.position + Vector3.up * 0.2f : transform.position + Vector3.up * 1.4f;

        /// <summary>Cíl pro dovednost na dálku: vybraný cíl, jinak nejbližší monstrum.</summary>
        Monster SkillTarget(float r)
        {
            if (attackTarget != null && !attackTarget.dead && attackTarget.Dist(transform.position) <= r) return attackTarget;
            if (selected != null && !selected.dead && selected.Dist(transform.position) <= r) return selected;
            return World.I.NearestMonster(transform.position, r);
        }

        void AreaHits(Vector3 center, float r, float mul, float knock, Color c, int fx)
        {
            foreach (var m in World.I.MonstersInArc(center, transform.forward, r, 180f)) HitOne(m, mul, knock, c, fx);
            DuelHits(center, r, 180f, mul);
        }

        // ---------- souboj hráčů ----------
        static readonly MobDef PvpDummy = new MobDef { id = "pvp", def = 0, isAnimal = false };

        /// <summary>Zásah soupeře v souboji (v oblasti útoku nebo dovednosti).</summary>
        public bool DuelHits(Vector3 center, float r, float halfAngle, float mul)
        {
            if (!Social.DuelActive) return false;
            var o = World.I.FindAvatar(Social.duelWith) as RemotePlayer;
            if (o == null || o.IsDead) return false;
            Vector3 d = Flat(o.Pos - center);
            if (d.magnitude - 0.4f > r) return false;
            if (halfAngle < 180f && d.magnitude > 0.5f && Vector3.Angle(Flat(transform.forward), d) > halfAngle) return false;
            HitPlayer(o, mul);
            return true;
        }

        /// <summary>Testy: počet zásahů soupeře v souboji.</summary>
        public static int TestPvpHits;

        public void HitPlayer(RemotePlayer o, float mul)
        {
            TestPvpHits++;
            int atk = ch.DamageVs(PvpDummy, mul * Social.PvpScale, out bool crit);
            Social.SendPvpHit(o.playerId, atk, crit);
            o.rig.Flash();
            Sfx.PlayVaried(SfxId.HitMetal, 0.75f, 0.08f);
            if (crit) { Sfx.Play(SfxId.Crit, 0.45f); o.rig.HitStop(0.085f); rig.HitStop(0.07f); }
            CameraRig.Shake(crit ? 0.12f : 0.03f);
            World.HitFx(o.Pos + Vector3.up, this, crit);   // v0.17.0 (G1)
            lastCombatTime = Time.time;
        }

        /// <summary>Soupeř nás zasáhl (atk = jeho útok, obranu si odečteme sami). Při porážce zůstane 1 HP a souboj končí.</summary>
        public void ReceivePvpHit(int from, int atk, bool crit, bool reflected = false)
        {
            if (IsDead || reviveGuard > 0f) return;
            lastCombatTime = Time.time;
            int dmg = ch.TakeHit(Mathf.Clamp(atk, 0, 100000));
            if (!reflected && ch.reflectTime > 0f && ch.reflectPct > 0 && dmg > 0)
                Social.SendPvpHit(from, Mathf.Max(1, dmg * ch.reflectPct / 100), false, true);
            rig.Flash();
            Sfx.Play(SfxId.PlayerHurt, 0.6f);
            CameraRig.Shake(crit ? 0.16f : 0.08f);
            PostFX.Hurt(crit ? 0.7f : 0.4f);
            FX.Number(transform.position + Vector3.up * 2.1f, FX.Num(dmg), crit ? new Color(1f, 0.25f, 0.2f) : new Color(1f, 0.45f, 0.35f), crit ? 1.2f : 0.9f);
            if (ch.hp <= 1f)
            {
                ch.hp = Mathf.Max(1f, ch.stats.maxHP * 0.05f);
                Social.SendDuelLost();
                Social.duelWith = 0;
                pvpTarget = null;
            }
            Net.I?.SendPlayerState(this, true);
        }

        // ---------- v0.18.0 (U3): chůze s hledáním cesty ----------
        Vector3 distPos;
        List<Vector3> path; int pathI; bool planned; Vector3 pathGoal; float pathAt, progT; Vector3 progPos;
        public static int TestPathPlans;
        public int PathPoints => path != null ? path.Count : 0;

        /// <summary>Směr k cíli: rovně, když je volno, jinak po nalezené cestě kolem překážek. Vector3.zero = dál to nejde (cíl je v překážce).</summary>
        Vector3 Steer(Vector3 goal)
        {
            Vector3 pos = transform.position;
            Vector3 to = Flat(goal - pos);
            bool replan = !planned || (Flat(goal - pathGoal).magnitude > 1.5f && Time.time - pathAt > 0.4f);
            // zaseknutí: za 0,6 s skoro žádný posun → hledat cestu znovu (i když se rovná čára zdála volná)
            progT += Time.deltaTime;
            bool stuck = false;
            if (progT > 0.6f)
            {
                stuck = Flat(pos - progPos).magnitude < 0.25f && planned;
                stuckCount = stuck ? stuckCount + 1 : 0;
                progT = 0f; progPos = pos;
            }
            // v0.21.0 (K2): dlouho zaseknutá postava (útes, voda) to vzdá, ať se nesnaží věčně
            if (stuckCount >= 7) { stuckCount = 0; ResetPath(); return Vector3.zero; }
            if (replan || stuck)
            {
                planned = true; pathGoal = goal; pathAt = Time.time; path = null; pathI = 0;
                if (to.magnitude > 1.2f && (stuck || !PathFind.Clear(pos, goal, 0.35f)))
                {
                    path = PathFind.Find(pos, goal, 0.4f);
                    // v0.27.1: dlouhá objížďka (vchod do tábora za půlkruhem palisády) se do 5 000 políček nevejde –
                    // druhý pokus s větším limitem, při neúspěchu ho 3 s neopakovat
                    // (částečná cesta končí u plotu nejblíž k cíli – tam se postava dřív zasekla)
                    if ((path == null || PathFind.LastPartial) && to.magnitude < 150f && Time.time > bigPathFailAt + 3f)
                    {
                        var p2 = PathFind.Find(pos, goal, 0.4f, 40000);
                        if (p2 != null && (!PathFind.LastPartial || path == null)) path = p2;
                        if (p2 == null || PathFind.LastPartial) bigPathFailAt = Time.time;
                    }
                    TestPathPlans++;
                    if (path != null && path.Count > 0) pathI = 0; else path = null;
                }
            }
            if (path == null) return to.magnitude > 0.05f ? to / to.magnitude : Vector3.zero;
            while (pathI < path.Count - 1 && Flat(path[pathI] - pos).magnitude < 0.45f) pathI++;
            var t = Flat(path[pathI] - pos);
            if (pathI == path.Count - 1 && t.magnitude < 0.35f)
            {
                // konec cesty: cíl samotný může být v překážce (klik na dům) – dál nepokračovat
                path = null;
                // v0.21.0 (K2): vzdálený cíl (klik na velkou mapu) – cesta vedla jen kus, naplánovat další úsek
                if (to.magnitude > 4f) { planned = false; return to / to.magnitude; }
                return PathFind.Clear(pos, goal, 0.35f) ? to.normalized : Vector3.zero;
            }
            return t.normalized;
        }

        void ResetPath() { planned = false; path = null; stuckCount = 0; }
        float bigPathFailAt = -10f;
        int stuckCount;

        // ---------- v0.21.0 (K2): chůze kliknutím na velkou mapu ----------
        Vector3? mapDest;
        /// <summary>Cíl z velké mapy, dokud k němu postava jde.</summary>
        public void StopWalk() { moveDest = null; mapDest = null; ResetPath(); }
        public Vector3? MapDest => mapDest.HasValue && moveDest.HasValue && moveDest.Value == mapDest.Value ? mapDest : null;
        /// <summary>v0.27.1: sundá nasazené předměty, které povolání nesmí nosit (štít u ninji a šamana ze starých savů).</summary>
        public static int DropDisallowedGear(Character ch)
        {
            int n = 0;
            for (int i = 0; i < (int)EquipSlot.Count; i++)
            {
                var eq = ch.data.equipment[i];
                if (eq != null && eq.Def != null && !eq.Def.AllowsJob(ch.data.job) && ch.Unequip((EquipSlot)i)) n++;
            }
            return n;
        }

        // ---------- v0.27.1: následování hráče (menu na pravém tlačítku) ----------
        public RemotePlayer followTarget;
        public void Follow(RemotePlayer rp)
        {
            if (rp == null || IsDead) return;
            followTarget = rp;
            moveDest = null; mapDest = null; attackTarget = null; talkTarget = null; pickTarget = null; pvpTarget = null; chestTarget = null;
            ResetPath();
            GameUI.I?.AddChat(Loc.T("Následuješ hráče ") + rp.playerName + Loc.T(". Pohybem to zrušíš."), new Color(0.7f, 0.9f, 1f));
        }
        public void StopFollow(bool tell)
        {
            if (followTarget == null) return;
            if (tell) GameUI.I?.AddChat(Loc.T("Už nenásleduješ hráče ") + followTarget.playerName + ".", new Color(0.7f, 0.9f, 1f));
            followTarget = null; ResetPath();
        }

        public void WalkTo(Vector3 p)
        {
            if (IsDead) return;
            StopFollow(false);
            attackTarget = null; talkTarget = null; pickTarget = null; pvpTarget = null; chestTarget = null;
            ResetPath();
            moveDest = p; mapDest = p;
        }

        // ---------- kroky podle povrchu ----------
        float stepT, waterT;

        void StepSounds(float dt, bool moving)
        {
            // v0.16.0 (G1): ve vodě místo kroků šplouchání (kapky, kruhy na hladině, zvuk); ve stoje jen kruhy
            if (!Mounted && Water.DepthAt(transform.position) > 0.05f)
            {
                Water.Step(transform, moving ? 4f * Mathf.Max(60f, ch.stats.moveSpeed) / 100f : 0f, ref waterT, true);
                stepT = 0.1f;
                return;
            }
            if (!moving) { stepT = Mathf.Min(stepT, 0.08f); return; }
            stepT -= dt;
            if (stepT > 0f) return;
            if (Mounted) { stepT = 0.19f; Sfx.PlayVaried(SfxId.Hoof, 0.3f, 0.08f); return; }
            stepT = 0.36f * 100f / Mathf.Max(60f, ch.stats.moveSpeed);
            Sfx.PlayVaried(SurfaceStep(transform.position), 0.22f, 0.12f);
        }

        /// <summary>Povrch pod nohama: kámen (podzemí, hory, Soden), hlína (cesty, Reeka), jinak tráva.</summary>
        public static SfxId SurfaceStep(Vector3 p)
        {
            // v0.18.0 (U9): stojí-li postava na objektu (plošina, schody, podlaha), rozhoduje on – dřevo podle jména, jinak kámen
            if (Physics.Raycast(p + Vector3.up * 0.5f, Vector3.down, out var gh, 1.2f, ~((1 << 2) | (1 << 4) | (1 << 5)), QueryTriggerInteraction.Ignore)
                && !(gh.collider is CharacterController) && !gh.collider.gameObject.name.StartsWith("Terrain "))
            {
                string n = gh.collider.gameObject.name.ToLowerInvariant();
                if (n.Contains("wood") || n.Contains("plank") || n.Contains("deck") || n.Contains("board") || n.Contains("dock") || n.Contains("stage") || n.Contains("bridge")) return SfxId.StepWood;
                return SfxId.StepStone;
            }
            var m = WorldMap.At(p);
            if (m == null) return SfxId.StepGrass;
            if (m.IsSoulTree) return SfxId.StepWood;
            if (m.IsDungeon) return SfxId.StepStone;
            Vector3 l = p - m.origin; float r = new Vector2(l.x, l.z).magnitude;
            if (WorldMap.InVillage(p)) return m.index == 1 || m.IsValley ? SfxId.StepStone : SfxId.StepDirt;
            if (m.IsValley && m.Height(p.x, p.z) > 14f) return SfxId.StepStone;   // skalnaté hřbety
            if (m.index == 0 && r > 185f) return SfxId.StepStone;   // Tygří hory
            if (m.PathDistance(p.x, p.z) < 2.5f) return SfxId.StepDirt;
            return SfxId.StepGrass;
        }

        // ---------- úkoly (příběhová linka, Gameplay/Quests.cs) ----------
        float questTickT;
        int questAvailShown = -1;
        static readonly Color QuestGreen = new Color(0.6f, 1f, 0.6f);

        /// <summary>Cíl úkolu je splněný: zpráva, zvuk a upozornění, za kým jít.</summary>
        // ---------- v0.20.0 (Q3): sběr z mapy ----------
        GatherNode gathering; float gatherT; Vector3 gatherPos;
        /// <summary>0–1 při sběru, jinak -1 (ukazatel v UI).</summary>
        public float GatherProgress => gathering != null ? Mathf.Clamp01(gatherT / Gather.Seconds) : -1f;
        public string GatherLabel => gathering != null ? gathering.label : null;

        void UpdateGather(float dt, Vector3 move)
        {
            if (gathering == null) return;
            bool moved = move.sqrMagnitude > 0f || attackTarget != null || Busy || (transform.position - gatherPos).sqrMagnitude > 0.25f;
            if (moved || ch.hp <= 0f) { CancelGather(false); return; }
            FaceTo(gathering.transform.position, dt * 8f);
            gatherT += dt;
            if (gatherT >= Gather.Seconds) { var g = gathering; gathering = null; Sfx.Play(SfxId.Pickup, 0.8f); Gather.Collected(this, g); }
        }

        /// <summary>Zásah nebo pohyb sběr přeruší.</summary>
        public void CancelGather(bool hit)
        {
            if (gathering == null) return;
            gathering = null;
            if (hit) ch.Msg(Loc.T("Sběr přerušil útok."), new Color(1f, 0.6f, 0.4f));
        }

        /// <summary>Testy: sebrat věc hned (bez chůze a čekání).</summary>
        public void TestGather(GatherNode n) => Gather.Collected(this, n);

        public void GatherObjectiveDone(QuestDef q) => QuestObjectiveDone(q);

        readonly System.Collections.Generic.HashSet<string> objectiveShown = new System.Collections.Generic.HashSet<string>();
        static string QKey(QuestDef q, PlayerData d) => q.kind == QuestKind.Main ? "m" + d.questStage : q.kind == QuestKind.Side ? q.id : "d" + d.dailyDay;

        void QuestObjectiveDone(QuestDef q)
        {
            if (!objectiveShown.Add(QKey(q, ch.data))) return;
            string who = Quests.NpcLabel(q.turnIn, q.turnInMap);
            ch.Msg(Loc.T("Cíl úkolu splněn! Vrať se za: ") + who, QuestGreen);
            GameUI.I?.QuestBanner(Loc.T("Cíl úkolu splněn"), q.title + " – " + Loc.T("jdi za: ") + who);
            Sfx.Play(SfxId.QuestObjective);
        }

        /// <summary>Každých 0,5 s: dojití na místo, sesbírané předměty a upozornění na nový úkol.</summary>
        bool horseAnnounced, rideAnnounced;
        void QuestTick(float dt)
        {
            questTickT -= dt;
            if (questTickT > 0f) return;
            questTickT = 0.5f;
            var d = ch.data;
            Gather.Tick(this);
            // v0.27.0 (H8): ujeté metry na koni (teleport = skok > 30 m se nepočítá)
            if (d.rideQuest == 1 && Mounted && d.rideQuestMeters < RideQuestMeters)
            {
                Vector3 p = transform.position; p.y = 0;
                if (rideHas)
                {
                    float dm = Vector3.Distance(p, rideLast);
                    if (dm < 30f)
                    {
                        bool was = RideQuestDone;
                        int before = (int)(d.rideQuestMeters / 500f);
                        d.rideQuestMeters = Mathf.Min(RideQuestMeters, d.rideQuestMeters + dm);
                        if ((int)(d.rideQuestMeters / 500f) > before) ch.Msg(Loc.T("Úkol „Jezdecký výcvik“: ujeto ") + Mathf.FloorToInt(d.rideQuestMeters) + " / " + RideQuestMeters + " m", new Color(0.6f, 1f, 0.6f));
                        if (!was && RideQuestDone) ch.Msg(Loc.T("Úkol splněn! Vrať se ke Stájníkovi."), new Color(0.6f, 1f, 0.6f));
                    }
                }
                rideLast = p; rideHas = true;
            }
            else rideHas = false;
            if (d.rideQuest == 0 && d.horseQuest == 2 && d.level >= RideQuestLevel && !rideAnnounced)
            {
                rideAnnounced = true;
                string who = Quests.NpcLabel(NpcKind.Stablemaster, 0);
                GameUI.I?.QuestBanner(Loc.T("Vedlejší úkol: ") + Loc.T("Jezdecký výcvik"), Loc.T("Jdi za: ") + who + Loc.T(" – odměna: útok ze sedla"));
                ch.Msg(Loc.T("Nový vedlejší úkol „Jezdecký výcvik“ – jdi za: ") + who + Loc.T(" – odměna: útok ze sedla"), new Color(1f, 0.85f, 0.4f));
                Sfx.Play(SfxId.QuestNew);
            }
            // vedlejší úkol Stájníka: oznámit jednou, jakmile na něj hráč má level
            if (d.horseQuest == 0 && d.level >= HorseQuestLevel && !horseAnnounced)
            {
                horseAnnounced = true;
                string who = Quests.NpcLabel(NpcKind.Stablemaster, 0);
                GameUI.I?.QuestBanner(Loc.T("Vedlejší úkol: ") + Loc.T("Kanci na pastvině"), Loc.T("Jdi za: ") + who + Loc.T(" – odměna: kůň"));
                ch.Msg(Loc.T("Nový vedlejší úkol „Kanci na pastvině“ – jdi za: ") + who + Loc.T(" – odměna: kůň"), new Color(1f, 0.85f, 0.4f));
                Sfx.Play(SfxId.QuestNew);
            }
            var q = Quests.Current(d);
            if (q == null) { SideTick(d); return; }
            if (!d.questAccepted)
            {
                SideTick(d);
                if (d.level >= q.minLevel && questAvailShown != d.questStage)
                {
                    questAvailShown = d.questStage;
                    string who = Quests.NpcLabel(q.giver, q.giverMap);
                    GameUI.I?.QuestBanner(Loc.T("Nový úkol: ") + q.title, Loc.T("Jdi za: ") + who);
                    ch.Msg(Loc.T("Nový úkol „") + q.title + Loc.T("“ – jdi za: ") + who, new Color(1f, 0.85f, 0.4f));
                    Sfx.Play(SfxId.QuestNew);
                }
                return;
            }
            if (q.type == QuestType.Goto && d.questProgress < 1 && QuestPlaceReached(q))
            {
                d.questProgress = 1;
                ch.Msg(Loc.T("Úkol „") + q.title + Loc.T("“: místo nalezeno."), QuestGreen);
                QuestObjectiveDone(q);
            }
            if (q.type == QuestType.Collect && Quests.Done(q, ch)) QuestObjectiveDone(q);
            SideTick(d);
        }

        /// <summary>v0.20.0 (Q7): nové vedlejší úkoly ohlásit jednou (jen zprávou, ať neruší příběh).</summary>
        readonly System.Collections.Generic.HashSet<string> sideAnnounced = new System.Collections.Generic.HashSet<string>();
        void SideTick(PlayerData d)
        {
            foreach (var sq in Quests.Sides)
            {
                if (d.level < sq.minLevel || sideAnnounced.Contains(sq.id) || !Quests.AfterDone(d, sq)) continue;
                var st = Quests.SideState(d, sq.id);
                sideAnnounced.Add(sq.id);
                if (st != null && st.state != 0) continue;
                if (d.level >= sq.minLevel + 6) continue;   // staré úkoly nepřipomínat
                ch.Msg(Loc.T("Nový vedlejší úkol „") + sq.title + Loc.T("“ – jdi za: ") + Quests.NpcLabel(sq.giver, sq.giverMap), new Color(1f, 0.85f, 0.4f));
            }
        }

        bool QuestPlaceReached(QuestDef q)
        {
            Vector3 p = transform.position;
            switch (q.target)
            {
                case "seal": return WorldMap.At(p).index == 0 && Flat(p - Quests.SealPos).magnitude < Quests.SealRadius;
                case "soden": { var m = WorldMap.At(p); return m.index == 1 && WorldMap.InVillage(p); }
                case "dungeon": return WorldMap.At(p).index == Dungeon.MapIndex;
                case "valley": return WorldMap.At(p).IsValley;
                case "forest": return WorldMap.At(p).IsForest;
                case "temple": return WorldMap.At(p).IsValley && Flat(p - OrcValleyBuilder.TempleStairs).magnitude < OrcValleyBuilder.TempleRadius;
            }
            return false;
        }

        /// <summary>Rozhovor s NPC: úkol „promluv si“ se tím splní.</summary>
        public void OnTalkTo(Npc n)
        {
            var d = ch.data;
            var q = Quests.Current(d);
            if (q != null && d.questAccepted && q.type == QuestType.Talk && Quests.IsTurnIn(q, n) && d.questProgress < 1) d.questProgress = 1;
        }

        public void AcceptQuest() => AcceptQuest(Quests.Current(ch.data));

        /// <summary>Přijme úkol (příběh / vedlejší / denní).</summary>
        public void AcceptQuest(QuestDef q)
        {
            var d = ch.data;
            if (q == null || Quests.Accepted(d, q) || d.level < q.minLevel) return;
            switch (q.kind)
            {
                case QuestKind.Main: if (Quests.Current(d) != q) return; d.questAccepted = true; d.questProgress = 0; objectiveShown.Remove("m" + d.questStage); break;
                case QuestKind.Side: { var st = Quests.SideState(d, q.id, true); if (st.state != 0) return; st.state = 1; st.progress = 0; break; }
                default: if (d.dailyState != 0) return; d.dailyState = 1; d.dailyProgress = 0; d.dailyTarget = q.target; d.dailyLevel = d.level; break;
            }
            if (q.type == QuestType.Gather) Gather.ResetTaken(q.target);
            ch.Msg(Loc.T("Přijat úkol: ") + q.title + " – " + q.goal, QuestGreen);
            Sfx.Play(SfxId.QuestAccept);
            ch.Changed();
        }

        /// <summary>Odevzdání úkolu: odměny (EXP, luny, předměty), u „přines“ odebere předměty. Vrací false, když není místo v inventáři.</summary>
        public bool TurnInQuest() => TurnInQuest(Quests.Current(ch.data));

        public bool TurnInQuest(QuestDef q)
        {
            var d = ch.data;
            if (q == null || !Quests.Done(q, ch)) return false;
            var items = new System.Collections.Generic.List<ItemInstance>();
            if (q.items != null) foreach (var r in q.items) items.Add(new ItemInstance(DB.ForJob(r.id, d.job), r.count, r.plus));
            // zkusit vše přidat; když se něco nevejde, vrátit inventář do původního stavu
            var inv = d.inventory;
            var backup = new System.Collections.Generic.List<InvEntry>();
            foreach (var e in inv) backup.Add(new InvEntry { slot = e.slot, item = e.item.Clone() });
            bool ok = true;
            if (q.type == QuestType.Collect) ok = ch.inv.Remove(q.target, q.count);
            foreach (var it in items) if (ok && !ch.inv.Add(it)) ok = false;
            if (!ok)
            {
                inv.Clear(); inv.AddRange(backup);
                ch.Msg(Loc.T("Uvolni místo v inventáři."), new Color(1f, 0.5f, 0.4f));
                return false;
            }
            d.yang += q.rewardYang;
            d.stYangEarned += q.rewardYang;
            if (q.kind == QuestKind.Daily) d.stDailyDone++;
            if (q.skillExp > 0) LifeSkills.AddExp(this, q.type == QuestType.Fish, q.skillExp);
            if (q.unlocksNevreth) d.nevrethUnlocked = true;
            if (q.heroTitle) d.heroTitle = true;
            if (q.unlocksTemple) d.templeUnlocked = true;
            if (q.sealTitle) d.sealTitle = true;
            if (q.forestTitle) d.forestTitle = true;
            if (q.kind == QuestKind.Main) { d.questStage++; d.questAccepted = false; d.questProgress = 0; }
            else if (q.kind == QuestKind.Side) Quests.SideState(d, q.id, true).state = 2;
            else d.dailyState = 2;
            ch.Msg(Loc.T("Úkol „") + q.title + Loc.T("“ splněn!"), QuestGreen);
            ch.Msg(Loc.T("Odměna: ") + Quests.RewardText(q, d.job), new Color(0.85f, 0.95f, 1f));
            if (q.unlocksNevreth) ch.Msg(Loc.T("Strážce podzemí u krypty v Sodenu tě teď pustí do Podzemí Nevreth."), new Color(0.75f, 0.6f, 1f));
            if (q.heroTitle) ch.Msg(Loc.T("Získal jsi titul: Hrdina Reeky!"), new Color(1f, 0.8f, 0.3f));
            if (q.unlocksTemple) ch.Msg(Loc.T("Pečeť chrámu Puertono se rozzářila rudě – teď tě pustí dovnitř (od Lv 50)."), new Color(1f, 0.55f, 0.45f));
            if (q.forestTitle) ch.Msg(Loc.T("Získal jsi titul: Přítel lesa!"), new Color(1f, 0.8f, 0.3f));
            if (q.sealTitle) ch.Msg(Loc.T("Získal jsi titul: Strážce pečeti!"), new Color(1f, 0.8f, 0.3f));
            Sfx.Play(SfxId.QuestComplete);
            var next = Quests.Current(d);
            if (q.kind == QuestKind.Main && q.chapter > 0 && (next == null || next.chapter != q.chapter))   // v0.18.0 (U8): poslední úkol kapitoly
                GameUI.I?.BigBanner(Loc.T("Kapitola ") + q.chapter + Loc.T(" dokončena"), q.title, new Color(1f, 0.7f, 0.35f));
            else GameUI.I?.QuestBanner(Loc.T("Úkol splněn!"), q.title);
            FX.LevelUp(transform.position);
            ch.AddExp(q.rewardExp);
            ch.Changed();
            questTickT = 1.5f;   // nový úkol ohlásit až po chvíli
            return true;
        }

        // ---------- kůň ----------
        public const string HorseQuestTarget = "wild_boar";
        public const int HorseQuestCount = 15, HorseQuestLevel = 10;
        // v0.27.0 (H8): Jezdecký výcvik – na koni ujet RideQuestMeters a porazit RideQuestKills Rudých tesáků (Údolí Puertono)
        public const int RideQuestLevel = 30, RideQuestKills = 20, RideQuestMeters = 2000;
        public const string RideQuestTarget = "savage_infantry";
        public static bool RideQuestMob(string id) => id == "savage_infantry" || id == "savage_archer";
        public const string RideKey = "ride";
        public bool RideQuestDone => ch.data.rideQuestKills >= RideQuestKills && ch.data.rideQuestMeters >= RideQuestMeters;
        Vector3 rideLast; bool rideHas;
        public bool Mounted => ch != null && ch.data.mounted;
        float footMsgAt;

        /// <summary>Nasednout: medaile z inventáře „odejde ke koni“.</summary>
        public void Mount()
        {
            if (IsDead || Mounted) return;
            var e = ch.FindItem("horse_medal");
            if (e == null) { ch.Msg(Loc.T("Nemáš Stříbrnou medaili. Získáš ji u Stájníka v Reece (od levelu 10).")); return; }
            ch.data.inventory.Remove(e);
            ch.data.mounted = true;
            rig.SetMounted(true, ch.data.horseLook);
            attackTarget = null; pvpTarget = null;
            FX.Burst(transform.position + Vector3.up, new Color(0.9f, 0.9f, 1f), 12, 3f);
            Sfx.Play(SfxId.HorseNeigh, 0.6f);
            ch.Msg(Loc.T("Nasedl jsi na koně. Sesednout: ") + Keybinds.Name(Act.Mount), new Color(0.8f, 0.95f, 1f));
            if (!ch.data.horsePicked) ch.Msg(Loc.T("Ve výběhu u Stájníka v Reece si můžeš vybrat vzhled svého koně."), new Color(0.95f, 0.85f, 0.5f));
            ch.Changed();
            RefreshLook();
        }

        /// <summary>Sesednout: medaile se vrátí do inventáře (musí na ni být místo).</summary>
        public bool Dismount(bool quiet = false)
        {
            if (!Mounted) return true;
            var it = new ItemInstance("horse_medal");
            if (!ch.inv.HasSpaceFor(it))
            {
                if (!quiet && Time.time > footMsgAt) { footMsgAt = Time.time + 2f; ch.Msg(Loc.T("Uvolni v inventáři místo pro medaili, jinak nemůžeš sesednout."), new Color(1f, 0.5f, 0.4f)); }
                return false;
            }
            ch.inv.Add(it);
            ch.data.mounted = false;
            rig.SetMounted(false);
            if (!quiet) ch.Msg(Loc.T("Sesedl jsi z koně."), new Color(0.8f, 0.95f, 1f));
            ch.Changed();
            RefreshLook();
            return true;
        }

        /// <summary>v0.27.0: nový vzhled koně (výběr ve výběhu / změna u Stájníka). Za jízdy se kůň hned postaví znovu.</summary>
        public void SetHorseLook(int look)
        {
            ch.data.horseLook = Mathf.Clamp(look, 0, HumanoidRig.HorseLooks - 1);
            ch.data.horsePicked = true;
            if (Mounted) { rig.SetMounted(true, ch.data.horseLook); Sfx.Play(SfxId.HorseNeigh, 0.6f); }
            ch.Changed();
            RefreshLook();
        }

        public void ToggleMount() { if (Mounted) Dismount(); else Mount(); }

        /// <summary>Útok a dovednosti jdou jen pěšky – na koni hráče nejdřív sesadí.</summary>
        bool EnsureOnFoot() => !Mounted || Dismount();

        public void HitOne(Monster m, float mul, float knock, Color c, int fx)
        {
            if (Time.time < stealthStrikeUntil) { mul *= 1.5f; stealthStrikeUntil = 0f; }
            int dmg = ch.DamageVs(m.def, mul, out bool crit);
            World.I.HitMonster(m, dmg, crit, this, knock);
            Legend.OnHit(this, m, dmg);
            if (ch.bladeTime > 0f && ch.bladeSteal > 0) ch.hp = Mathf.Min(ch.stats.maxHP, ch.hp + dmg * ch.bladeSteal / 100f);
            selected = m;
            lastCombatTime = Time.time;
            if (fx > 0) FX.Burst(m.transform.position + Vector3.up, c, fx, 5f);
        }

        bool HasBow => ch.data.equipment[0]?.Def?.weaponKind == 4;
        bool RangedAttack => HasBow;

        /// <summary>Dosah dovedností, které potřebují cíl (0 = cíl není potřeba).</summary>
        static float TargetRange(SkillId s)
        {
            switch (s)
            {
                case SkillId.FlyingTalisman: case SkillId.LightningThrow: case SkillId.SummonLightning: case SkillId.DarkStrike: return 12f;
                case SkillId.ShootingDragon: case SkillId.RepetitiveShot: case SkillId.ArrowShower: case SkillId.FireArrow: case SkillId.PoisonArrow: return 14f;
                case SkillId.FingerStrike: return 8f;
                case SkillId.FastAttack: return 10f;
            }
            return 0f;
        }

        /// <summary>v0.16.0: aktivní buffy jako bitová maska (pořadí HumanoidRig.BuffBits) – pro aury na postavě a síť.</summary>
        public int BuffFxMask()
        {
            if (ch == null) return 0;
            int m = 0;
            void B(SkillId id) { int i = System.Array.IndexOf(HumanoidRig.BuffBits, id); if (i >= 0) m |= 1 << i; }
            if (ch.auraTime > 0f) B(SkillId.SwordAura);
            if (ch.berserkTime > 0f) B(SkillId.Berserk);
            if (ch.blessTime > 0f) B(SkillId.Blessing);
            if (ch.reflectTime > 0f) B(SkillId.Reflect);
            if (ch.dragonAidTime > 0f) B(SkillId.DragonAid);
            if (ch.bladeTime > 0f) B(SkillId.EnchantedBlade);
            if (ch.fearTime > 0f) B(SkillId.Fear);
            if (ch.armorTime > 0f) B(SkillId.EnchantedArmor);
            foreach (var b in ch.buffs) B(b.skill);
            return m;
        }

        void BuffSkill(SkillDef d, Character.BuffStat st, int value, float time, string what)
        {
            skillDur = 0.5f;
            ch.AddBuff(d.id, st, value, time);
            ch.Msg(d.name + ": +" + value + what + " (" + Mathf.RoundToInt(time) + " s).", d.color);
        }

        /// <summary>Zásahy dovedností druhých skupin (k = postup 0..1).</summary>
        void UpdateSecondGroup(float k)
        {
            var s = activeSkill;
            if (s < SkillId.SpiritStrike) return;
            var c = DB.Skills[(int)s].color;
            float mul = SkillMul(s);
            bool tgtOk = SkillTgtOk;
            Vector3 tp = SkillTgtPos;
            if (s == SkillId.RepetitiveShot)
            {
                int should = k > 0.8f ? 3 : k > 0.5f ? 2 : k > 0.2f ? 1 : 0;
                while (skillHitsDone < should)
                {
                    skillHitsDone++;
                    FX.Arrow(BowPos, tp + Vector3.up);
                    if (tgtOk) HitSkillTarget(mul, 0.1f, c, 3);
                }
                return;
            }
            if (skillHitsDone > 0 || k < 0.5f) return;
            skillHitsDone = 1;
            switch (s)
            {
                case SkillId.SpiritStrike:
                    foreach (var m in World.I.MonstersInArc(transform.position, transform.forward, 8f, 20f)) HitOne(m, mul, 0.8f, c, 6);
                    DuelHits(transform.position, 8f, 20f, mul);
                    break;
                case SkillId.Bash: DoHits(3.2f, 50f, mul, 3f, c, 12); break;
                case SkillId.Stump: AreaHits(transform.position, 4.5f, mul, 1.5f, c, 4); break;
                case SkillId.SwordStrike: DoHits(5f, 75f, mul, 0.8f, c, 6); break;
                case SkillId.LightningThrow:
                    FX.Bolt(HandPos, tp + Vector3.up, c, 0.3f, 0.2f, 0f);
                    if (tgtOk)
                    {
                        HitSkillTarget(mul, 0.2f, c, 6);
                        int chained = 0;
                        foreach (var m in World.I.MonstersInArc(tp, transform.forward, 5f, 180f))
                        {
                            if (m == skillTarget || chained >= 2) continue;
                            chained++;
                            FX.Bolt(tp + Vector3.up, m.transform.position + Vector3.up, c, 0.22f, 0.3f, 0.15f);
                            HitOne(m, mul * 0.7f, 0.2f, c, 4);
                        }
                    }
                    break;
                case SkillId.SummonLightning:
                    FX.Lightning(tp, c);
                    for (int i = 0; i < 3; i++) FX.Lightning(tp + Quaternion.Euler(0, i * 120f, 0) * Vector3.forward * 2.5f, c);
                    AreaHits(tp, 4f, mul, 0.5f, c, 6);
                    break;
                case SkillId.LightningClaw:
                    for (int i = 0; i < 4; i++) FX.Lightning(transform.position + Quaternion.Euler(0, i * 90f + 45f, 0) * Vector3.forward * 3f, c);
                    AreaHits(transform.position, 4.5f, mul, 1f, c, 4);
                    break;
                case SkillId.ArrowShower:
                    for (int i = 0; i < 4; i++) FX.Arrow(BowPos, BowPos + transform.forward * 4f + Vector3.up * 8f);
                    for (int i = 0; i < 12; i++)
                    {
                        Vector3 p = tp + new Vector3(Random.Range(-3.5f, 3.5f), 0, Random.Range(-3.5f, 3.5f));
                        FX.Arrow(p + new Vector3(-1f, 9f, -1f), WorldMap.GroundAt(p));
                    }
                    AreaHits(tp, 4f, mul, 0.3f, c, 4);
                    break;
                case SkillId.FireArrow:
                    FX.Arrow(BowPos, tp + Vector3.up);
                    FX.Bolt(BowPos, tp + Vector3.up, c, 0.3f, 0.3f, 0f);
                    SkillFX.At(0.12f, this, () => { SkillFX.Flash(tp + Vector3.up * 0.8f, c, 2.2f, 0.35f); SkillFX.Ground(tp, c, 0.5f, 2.5f, 1.4f, 1); SkillFX.Wall(tp, c, 0.4f, 2.5f, 0.8f, 0.45f); SkillFX.Sparks(tp + Vector3.up * 0.4f, c, 14, 5f, 0.6f, Vector3.up, 1.2f, 3f); });
                    AreaHits(tp, 2.5f, mul, 0.8f, c, 10);
                    break;
                case SkillId.PoisonArrow:
                    FX.Arrow(BowPos, tp + Vector3.up);
                    if (tgtOk) HitSkillTarget(mul, 0.2f, c, 6);
                    PoisonCloud.Create(tp, this, 0.35f + ch.SkillPower(s) * 0.03f, 6f, c);
                    break;
                case SkillId.DarkStrike:
                    FX.Bolt(HandPos, tp + Vector3.up, c, 0.45f, 0.4f, 0f);
                    if (tgtOk) HitSkillTarget(mul, 0.5f, c, 10);
                    break;
                case SkillId.FlameStrike:
                    DoHits(5.5f, 60f, mul, 1f, c, 6);
                    break;
            }
        }

        void FaceNearest(float r)
        {
            var opp = DuelOpponent(r);
            if (opp != null && (pvpTarget == opp || attackTarget == null || attackTarget.dead)) { FaceTo(opp.Pos, 1f); return; }
            var m = attackTarget != null && !attackTarget.dead ? attackTarget : World.I.NearestMonster(transform.position, r);
            if (m != null) FaceTo(m.transform.position, 1f);
        }

        public void FaceTowards(Vector3 p) => FaceTo(p, 1f);

        void FaceTo(Vector3 p, float t)
        {
            Vector3 d = p - transform.position; d.y = 0;
            if (d.sqrMagnitude < 0.001f) return;
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(d), t);
        }

        void StartAttack()
        {
            // v0.27.0 (H8): po Jezdeckém výcviku obyčejný útok i ze sedla (dovednosti dál jen pěšky)
            if (!(Mounted && ch.data.mountedCombat) && !EnsureOnFoot()) return;
            BreakStealth();
            float speed = ch.stats.attackSpeed / 100f;
            if (RangedAttack)
            {
                // ninja s lukem: natáhnout a vystřelit
                castTarget = SkillTarget(12f);
                if (castTarget != null) FaceTo(castTarget.transform.position, 1f);
                attackDur = 0.75f / speed;
                rig.PlayAttack(6, attackDur);
                attackT = 0f; hitAt = attackDur * 0.45f; hitDone = false;
                Net.I?.SendFx(this, 5);
                return;
            }
            if (ch.IsShaman)
            {
                // šaman: švihy vějířem/zvonem kolem sebe (plošný útok), čtvrtý úder je otočka
                if (Time.time > comboResetAt) combo = 0;
                attackDur = (combo == 3 ? 0.7f : 0.55f) / speed;
                int sk = ShamanSeries[combo];
                rig.PlayAttack(sk, attackDur);
                Sfx.Play(SfxId.Swing, 0.8f);
                attackT = 0f; hitAt = attackDur * (combo == 3 ? 0.55f : 0.5f); hitDone = false;
                Net.I?.SendFx(this, sk <= 9 ? sk - 1 : 100 + sk);
                return;
            }
            if (Time.time > comboResetAt) combo = 0;
            attackDur = (ch.IsNinja ? 0.4f : 0.52f) / speed;
            if (combo == 3) attackDur *= 1.25f;
            int kind = (ch.IsNinja ? NinjaSeries : ch.data.job == DB.JobSura ? SuraSeries : WarriorSeries)[combo];
            rig.PlayAttack(kind, attackDur);
            Sfx.Play(SfxId.Swing, 0.8f);
            attackT = 0f;
            hitAt = attackDur * (kind == 16 ? 0.62f : kind == 14 ? 0.55f : 0.5f);
            hitDone = false;
            Net.I?.SendFx(this, kind <= 2 ? kind + 1 : 100 + kind);
        }

        void UpdateAttack(float dt)
        {
            attackT += dt;
            if (!hitDone && attackT >= hitAt)
            {
                hitDone = true;
                if (RangedAttack)
                {
                    bool ok = castTarget != null && !castTarget.dead && castTarget.Dist(transform.position) < 14f;
                    bool pvp = !ok && pvpTarget != null && Social.DuelActive && Flat(pvpTarget.Pos - transform.position).magnitude < 14f;
                    Vector3 to = ok ? castTarget.transform.position + Vector3.up : pvp ? pvpTarget.Pos + Vector3.up : transform.position + transform.forward * 12f + Vector3.up;
                    Sfx.Play(SfxId.Swing, 0.5f);
                    FX.Arrow(BowPos, to);
                    if (ok) HitOne(castTarget, 1f, 0.1f, new Color(0.9f, 0.85f, 0.6f), 2);
                    if (pvp) HitPlayer(pvpTarget, 1f);
                }
                else if (ch.IsShaman)
                {
                    var w = ch.data.equipment[0]?.Def;
                    Color c = w != null ? Color.Lerp(w.color, new Color(0.6f, 0.9f, 1f), 0.5f) : new Color(0.6f, 0.9f, 1f);
                    bool finisher = combo == 3;
                    if (finisher)
                    {
                        FX.Ring(transform.position, 3.6f, c);
                        FX.Burst(transform.position + Vector3.up, c, 18, 4f);
                        World.HeavyHit = true;
                        try { DoHits(3.6f, 180f, 1.3f, 1.2f, c, 4); } finally { World.HeavyHit = false; }
                    }
                    else
                    {
                        FX.Slash(transform, 3.1f, 0f, c);
                        FX.Burst(transform.position + transform.forward * 1.5f + Vector3.up, c, 8, 3f);
                        DoHits(3.3f, 115f, 1f, 0.3f, c, 4);
                    }
                }
                else
                {
                    bool finisher = combo == 3;
                    if (finisher) SkillFX.Finisher(transform, rig.BasicTrailColor);   // v0.17.0 (G1)
                    World.HeavyHit = finisher;
                    try { DoHits(finisher ? 3.2f : 2.9f, 65f, finisher ? 1.35f : 1f, finisher ? 1.2f : 0.25f, new Color(1f, 1f, 0.9f), 0); }
                    finally { World.HeavyHit = false; }
                }
            }
            if (attackT >= attackDur)
            {
                attackT = -1f;
                combo = (combo + 1) % 4;
                comboResetAt = Time.time + 0.45f;
            }
        }

        void DoHits(float range, float halfAngle, float mul, float knock, Color slashColor, int extraFx)
        {
            if (halfAngle < 180f) FX.Slash(transform, range * 0.9f, 0f, slashColor);
            var list = World.I.MonstersInArc(transform.position, transform.forward, range, halfAngle);
            foreach (var m in list) HitOne(m, mul, knock, slashColor, extraFx);
            DuelHits(transform.position, range, halfAngle, mul);
        }

        // ---------- Update ----------
        void Update()
        {
            float dt = Time.deltaTime;
            if (ch == null) return;
            ch.Tick(dt, InCombat);
            if (reviveGuard > 0f) { reviveGuard -= dt; if (reviveGuard <= 0f) ch.Msg(Loc.T("Ochrana po oživení skončila.")); }
            Social.Tick();
            QuestTick(Time.deltaTime);
            if (pvpTarget != null && (pvpTarget.playerId != Social.duelWith || pvpTarget.IsDead)) pvpTarget = null;
            for (int i = 0; i < skillCd.Length; i++) if (skillCd[i] > 0f) skillCd[i] -= dt;
            rig.SetBuffFx(BuffFxMask());   // v0.16.0: viditelné buffy
            if (Hidden != ghostShown) { ghostShown = Hidden; rig.SetGhost(ghostShown, 0.3f); Net.I?.SendPlayerState(this, true); }
            playAcc += dt; if (playAcc >= 1f) { playAcc -= 1f; ch.data.playTimeSeconds++; }
            // v0.21.0 (K8): ušlá vzdálenost (bez teleportů) a začátek sezení pro EXP za hodinu
            if (Character.SessionStart < 0f) Character.SessionStart = Time.realtimeSinceStartup;
            float step = Flat(transform.position - distPos).magnitude;
            if (step < 3f && !IsDead) ch.data.stDistance += step;
            distPos = transform.position;

            autosave -= dt;
            if (autosave <= 0f) { autosave = 30f; Save(); }
            netSend -= dt;
            if (netSend <= 0f) { netSend = 0.1f; Net.I?.SendPlayerState(this, false); }

            if (IsDead)
            {
                deadTime += dt;
                rig.dead = true;
                rig.move01 = 0f;
                ApplyGravity(dt, Vector3.zero);
                return;
            }

            bool typing = GameUI.I != null && GameUI.I.ChatFocused;
            bool overUI = GameUI.I != null && GameUI.I.MouseOverUI;
            if (selected != null && (selected.dead || selected.Dist(transform.position) > 50f)) selected = null;
            if (attackTarget != null && attackTarget.dead)
            {
                attackTarget = null;
                // Nastavení → Další cíl sám: po smrti cíle z levého kliku zaútočit na nejbližší monstrum, které nás napadá
                if (clickedTarget && SettingsUI.AutoTarget)
                {
                    var next = NearestAggro();
                    if (next != null) { attackTarget = next; selected = next; Outlines.Pulse(next); }
                }
                if (attackTarget == null) clickedTarget = false;
            }

            // klávesy
            Vector3 input = Vector3.zero;
            if (!typing)
            {
                bool cap = Keybinds.Capturing;
                if (Keybinds.Held(Act.MoveUp) || (!cap && In.Key(KeyCode.UpArrow))) input.z += 1;
                if (Keybinds.Held(Act.MoveDown) || (!cap && In.Key(KeyCode.DownArrow))) input.z -= 1;
                if (Keybinds.Held(Act.MoveLeft) || (!cap && In.Key(KeyCode.LeftArrow))) input.x -= 1;
                if (Keybinds.Held(Act.MoveRight) || (!cap && In.Key(KeyCode.RightArrow))) input.x += 1;
                var pad = In.PadMove;
                if (pad != Vector2.zero) { input.x += pad.x; input.z += pad.y; }
                for (int i = 0; i < 8; i++) if (Keybinds.Down(Act.Slot1 + i)) UseHotbar(i);
                if (Keybinds.Down(Act.Pickup) || (!cap && In.KeyDown(KeyCode.BackQuote))) PickupNearest();
                if (Keybinds.Down(Act.Mount)) ToggleMount();
            }

            // myš
            bool fishing = LifeSkills.mode == LifeSkills.Mode.Fishing;   // v0.24.0: při rybaření klik = zaseknout / zdolávat
            if (!overUI && In.MouseDown(0) && !fishing) HandleClick();
            if (!In.Mouse(0)) holdingGroundClick = false;
            // pravé tlačítko (krátké kliknutí, ne otáčení kamerou) na jiného hráče = menu hráče
            // v0.27.1: menu se otevře hned při prvním kliknutí – rozhoduje, jestli se při držení otáčela kamera
            // (dřív se porovnávala poloha kurzoru a CameraRig.Rotating, které se v tom snímku ještě nemusel vynulovat)
            if (!overUI && In.MouseDown(1)) { rightDownTime = Time.unscaledTime; rightPressed = true; rightRotated = false; rightTarget = hoveredPlayer ?? RaycastRemote(); }
            if (rightPressed && CameraRig.Rotating) rightRotated = true;
            if (In.MouseUp(1) && rightPressed)
            {
                rightPressed = false;
                if (!rightRotated && !overUI && Time.unscaledTime - rightDownTime < 0.6f)
                {
                    var rp = RaycastRemote() ?? rightTarget;
                    if (rp != null) GameUI.I?.OpenPlayerMenu(rp);
                }
            }
            if (holdingGroundClick && !overUI && RaycastGround(out Vector3 gp)) moveDest = gp;
            if (overUI || CameraRig.Rotating) { hovered = null; hoveredNpc = null; hoveredItem = null; hoveredPlayer = null; }
            else RaycastHover();
            if (testHover != null) hovered = testHover;
            if (testHoverNpc != null) hoveredNpc = testHoverNpc;
            if (testHoverPlayer != null) hoveredPlayer = testHoverPlayer;

            Vector3 move = Vector3.zero;
            float speed = 5.2f * ch.stats.moveSpeed / 100f * (Mounted ? 1.7f : 1f);
            if (input.sqrMagnitude > 0f)
            {
                moveDest = null; attackTarget = null; talkTarget = null; pickTarget = null; pvpTarget = null; chestTarget = null; ResetPath();
                if (followTarget != null) StopFollow(true);
                Quaternion yaw = Quaternion.Euler(0, cam.yaw, 0);
                move = yaw * input.normalized;
            }
            else if (attackTarget != null)
            {
                float d = attackTarget.Dist(transform.position) - attackTarget.radius;
                if (d > (RangedAttack ? 9f : 2.3f)) move = Steer(attackTarget.transform.position);
                else { FaceTo(attackTarget.transform.position, dt * 15f); if (!Busy) StartAttack(); }
            }
            else if (pvpTarget != null)
            {
                float d = Flat(pvpTarget.Pos - transform.position).magnitude;
                if (d > (RangedAttack ? 9f : 2.0f)) move = Steer(pvpTarget.Pos);
                else { FaceTo(pvpTarget.Pos, dt * 15f); if (!Busy && Social.DuelActive) StartAttack(); }
            }
            else if (chestTarget != null)
            {
                Vector3 to = Flat(chestTarget.transform.position - transform.position);
                if (to.magnitude > 2.2f) move = Steer(chestTarget.transform.position);
                else
                {
                    FaceTo(chestTarget.transform.position, 1f);
                    if (chestTarget is DungeonChest dc) dc.Open(this);
                    else if (chestTarget is TempleLever tl) tl.Pull(this);
                    else if (chestTarget is GatherNode gn) { gathering = gn; gatherT = 0f; gatherPos = transform.position; }
                    else if (chestTarget is OreNode on) LifeSkills.StartMining(this, on);
                    chestTarget = null;
                }
            }
            else if (talkTarget != null)
            {
                Vector3 to = Flat(talkTarget.transform.position - transform.position);
                if (to.magnitude > 2.5f) move = Steer(talkTarget.transform.position);
                else { FaceTo(talkTarget.transform.position, 1f); GameUI.I?.OpenNpc(talkTarget); talkTarget = null; }
            }
            else if (pickTarget != null)
            {
                Vector3 to = Flat(pickTarget.transform.position - transform.position);
                if (to.magnitude > 1.2f) move = Steer(pickTarget.transform.position);
                else { TryPickup(pickTarget); pickTarget = null; }
            }
            else if (followTarget != null && !moveDest.HasValue)
            {
                // v0.27.1: následování hráče – drží se 2,5 m za ním, cestu hledá stejně jako chůze kliknutím
                if (followTarget == null || followTarget.IsDead || Flat(followTarget.Pos - transform.position).magnitude > 80f) StopFollow(true);
                else if (Flat(followTarget.Pos - transform.position).magnitude > 2.5f) move = Steer(followTarget.Pos);
                else FaceTo(followTarget.Pos, dt * 4f);
            }
            else if (moveDest.HasValue)
            {
                Vector3 to = Flat(moveDest.Value - transform.position);
                if (to.magnitude > 0.3f) { move = Steer(moveDest.Value); if (move == Vector3.zero) moveDest = null; }
                else moveDest = null;
            }

            bool spaceAttack = !typing && Keybinds.Held(Act.Attack) && LifeSkills.mode != LifeSkills.Mode.Fishing;
            if (spaceAttack && !Busy)
            {
                moveDest = null;
                var near = World.I.NearestMonster(transform.position, RangedAttack ? 10f : 3.5f);
                if (near != null) FaceTo(near.transform.position, 1f);
                StartAttack();
            }

            if (gathering != null) UpdateGather(dt, move);
            if (LifeSkills.Active) LifeSkills.Tick(this, dt, move.sqrMagnitude > 0f);
            if (attackT >= 0f) { UpdateAttack(dt); move = Vector3.zero; }
            if (skillT >= 0f) { UpdateSkill(dt); move = Vector3.zero; }

            if (move.sqrMagnitude > 0f) FaceTo(transform.position + move, dt * 14f);
            ApplyGravity(dt, move * speed);
            StepSounds(dt, move.sqrMagnitude > 0f);
            rig.move01 = Mathf.Lerp(rig.move01, move.sqrMagnitude > 0f ? 1f : 0f, dt * 12f);
            rig.animSpeed = ch.stats.attackSpeed / 100f;
        }

        float playAcc;
        public Monster hovered;
        /// <summary>Testy: simulované najetí myší (obrysy).</summary>
        public Monster testHover; public Npc testHoverNpc; public RemotePlayer testHoverPlayer;
        public Npc hoveredNpc;
        public RemotePlayer hoveredPlayer;   // v0.27.1: obrys a kurzor nad jiným hráčem (pravým tlačítkem menu)
        public GroundItem hoveredItem;

        /// <summary>Na co ukazuje myš (nejbližší zásah): monstrum / kámen Fuanoh, NPC nebo předmět na zemi.</summary>
        void RaycastHover()
        {
            hovered = null; hoveredNpc = null; hoveredItem = null; hoveredPlayer = null;
            var hits = Physics.RaycastAll(MouseRay(), 200f, ~0, QueryTriggerInteraction.Collide);
            float bd = float.MaxValue;
            foreach (var h in hits)
            {
                if (h.distance >= bd || h.collider.transform.IsChildOf(transform)) continue;
                var m = h.collider.GetComponentInParent<Monster>();
                if (m != null && !m.dead) { bd = h.distance; hovered = m; hoveredNpc = null; hoveredItem = null; hoveredPlayer = null; continue; }
                var n = h.collider.GetComponentInParent<Npc>();
                if (n != null) { bd = h.distance; hoveredNpc = n; hovered = null; hoveredItem = null; hoveredPlayer = null; continue; }
                var g = h.collider.GetComponent<GroundItem>();
                if (g != null) { bd = h.distance; hoveredItem = g; hovered = null; hoveredNpc = null; hoveredPlayer = null; continue; }
                var rp = h.collider.GetComponentInParent<RemotePlayer>();
                if (rp != null && !rp.IsDead) { bd = h.distance; hoveredPlayer = rp; hovered = null; hoveredNpc = null; hoveredItem = null; }
            }
        }

        void ApplyGravity(float dt, Vector3 horizontal)
        {
            if (!cc.enabled) return;
            vy = cc.isGrounded ? -2f : vy - 25f * dt;
            // podzemí: stěny chodeb nejdou projít (klouzání podél stěny)
            if (horizontal.sqrMagnitude > 0f && Dungeon.In(transform.position))
            {
                const float r = 0.4f;
                Vector3 pos = transform.position;
                if (!Dungeon.Walkable(pos + horizontal * dt, r))
                {
                    var hx = new Vector3(horizontal.x, 0, 0); var hz = new Vector3(0, 0, horizontal.z);
                    if (Dungeon.Walkable(pos + hx * dt, r)) horizontal = hx;
                    else if (Dungeon.Walkable(pos + hz * dt, r)) horizontal = hz;
                    else if (Dungeon.Walkable(pos, r)) horizontal = Vector3.zero;
                }
            }
            // v0.24.0: v Kalethu se do moře vejde jen po kolena (KneeDepth); z mola a z hloubky ven se jde vždy
            if (horizontal.sqrMagnitude > 0f && Kaleth.On(transform.position))
            {
                var km = WorldMap.At(transform.position);
                Vector3 pos = transform.position, nx = pos + horizontal * dt * 4f;
                float dNow = km.waterLevel - km.Height(pos.x, pos.z), dNext = km.waterLevel - km.Height(nx.x, nx.z);
                if (dNext > Kaleth.KneeDepth && dNext > dNow && pos.y < km.waterLevel + 0.6f) horizontal = Vector3.zero;
            }
            cc.Move((horizontal + Vector3.up * vy) * dt);
            // pojistka proti propadnutí terénem
            var wm = WorldMap.At(transform.position);
            float gh = wm.Height(transform.position.x, transform.position.z);
            if (transform.position.y < gh - 1f) { cc.enabled = false; transform.position = new Vector3(transform.position.x, gh + 0.2f, transform.position.z); cc.enabled = true; }
            if (SoulTree.Rescue(transform.position, out var safe)) { cc.enabled = false; transform.position = safe + Vector3.up * 0.2f; vy = 0f; cc.enabled = true; }   // v0.29.0: mimo větev se nedá spadnout
            // hranice mapy
            Vector3 p = transform.position - wm.origin;
            float lim = wm.half - 8f;
            if (Mathf.Abs(p.x) > lim || Mathf.Abs(p.z) > lim)
            {
                cc.enabled = false;
                transform.position = wm.origin + new Vector3(Mathf.Clamp(p.x, -lim, lim), p.y, Mathf.Clamp(p.z, -lim, lim));
                cc.enabled = true;
            }
        }

        static Vector3 Flat(Vector3 v) { v.y = 0; return v; }

        Ray MouseRay() => cam.cam.ScreenPointToRay(In.MousePos);

        bool RaycastGround(out Vector3 p)
        {
            p = Vector3.zero;
            var hits = Physics.RaycastAll(MouseRay(), 400f, ~0, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            foreach (var h in hits)
            {
                if (h.collider.transform.IsChildOf(transform)) continue;
                if (h.collider.GetComponentInParent<Monster>() != null || h.collider.GetComponentInParent<Npc>() != null) continue;
                if (h.distance < best) { best = h.distance; p = h.point; }
            }
            return best < float.MaxValue;
        }


        RemotePlayer RaycastRemote()
        {
            var hits = Physics.RaycastAll(MouseRay(), 200f, ~0, QueryTriggerInteraction.Collide);
            RemotePlayer best = null; float bd = float.MaxValue;
            foreach (var h in hits)
            {
                var r = h.collider.GetComponentInParent<RemotePlayer>();
                if (r != null && h.distance < bd) { bd = h.distance; best = r; }
            }
            return best;
        }

        void HandleClick()
        {
            StopFollow(true);
            var hits = Physics.RaycastAll(MouseRay(), 300f, ~0, QueryTriggerInteraction.Collide);
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            foreach (var h in hits)
            {
                if (h.collider.transform.IsChildOf(transform)) continue;
                var m = h.collider.GetComponentInParent<Monster>();
                if (m != null && !m.dead) { Outlines.Pulse(m); ClearOrders(); attackTarget = m; clickedTarget = true; selected = m; return; }
                var n = h.collider.GetComponentInParent<Npc>();
                if (n != null) { Outlines.Pulse(n); ClearOrders(); talkTarget = n; return; }
                var g = h.collider.GetComponent<GroundItem>();
                if (g != null) { ClearOrders(); pickTarget = g; return; }
                MonoBehaviour chest = h.collider.GetComponent<DungeonChest>();
                if (chest == null) chest = h.collider.GetComponent<TempleLever>();
                if (chest == null) chest = h.collider.GetComponent<GatherNode>();
                if (chest == null) chest = h.collider.GetComponent<OreNode>();
                if (chest != null) { ClearOrders(); chestTarget = chest; return; }
                var rp = h.collider.GetComponentInParent<RemotePlayer>();
                if (rp != null && rp.playerId == Social.duelWith && !rp.IsDead) { ClearOrders(); pvpTarget = rp; return; }
                if (rp != null && Social.duelWith == 0 && !rp.IsDead && !IsDead && Kaleth.InArena(transform.position) && Kaleth.InArena(rp.Pos))
                { Social.ArenaChallenge(rp); FX.Ring(rp.Pos, 1.2f, new Color(1f, 0.4f, 0.3f)); return; }   // v0.24.0: aréna Kalethu
                if (h.collider.isTrigger) continue;
                if (rp != null) continue;
                ClearOrders();
                moveDest = h.point;
                holdingGroundClick = true;
                FX.Ring(h.point, 0.8f, new Color(0.6f, 1f, 0.6f));
                return;
            }
        }

        public void Save()
        {
            if (saveSlot < 0 || ch == null) return;
            ch.SaveVitalsToData();
            var p = transform.position;
            ch.data.x = p.x; ch.data.y = p.y; ch.data.z = p.z; ch.data.rotY = transform.eulerAngles.y;
            ch.data.hasPosition = true;
            try { SaveSystem.Save(saveSlot, ch.data); }
            catch (System.Exception e) { Debug.LogWarning("Uložení selhalo: " + e.Message); }
        }

        /// <summary>Zobrazení efektu jiného hráče (útok/skill).</summary>
        public static void PlayRemoteFx(HumanoidRig r, Transform t, int fx)
        {
            Vector3 hand = r.weaponHolder != null ? r.weaponHolder.position : t.position + Vector3.up * 1.4f;
            if (fx >= Legend.FxBase && fx < Legend.FxBase + 5) { Legend.Strike(fx - Legend.FxBase, t, t.position + t.forward * (fx == Legend.FxBase + 3 ? 8f : 1.8f)); return; }   // v0.28.0 (H3)
            if (fx >= 100) { if (fx > 117) return; r.PlayAttack(fx - 100, fx == 116 ? 0.65f : 0.5f); if (fx == 117) FX.Ring(t.position, 3f, new Color(0.6f, 0.9f, 1f)); return; }   // v0.14.0: série úderů
            if (fx >= 1 && fx <= 3) r.PlayAttack(fx - 1, 0.5f);
            else if (fx == 5) { r.PlayAttack(6, 0.7f); FX.Arrow(hand, t.position + t.forward * 12f + Vector3.up); }
            else if (fx >= 6 && fx <= 8) { r.PlayAttack(fx + 1, fx == 8 ? 0.7f : 0.55f); FX.Ring(t.position, fx == 8 ? 3.6f : 3f, new Color(0.6f, 0.9f, 1f)); }
            else if (fx >= 10 + (int)SkillId.SpiritStrike)
            {
                var sd = DB.Skills[Mathf.Clamp(fx - 10, 0, (int)SkillId.Count - 1)];
                Sfx.Play(Sfx.ForSkill((SkillId)Mathf.Clamp(fx - 10, 0, (int)SkillId.Count - 1)), 0.7f, t.position);
                Vector3 far = t.position + t.forward * 10f + Vector3.up;
                r.PlaySkill(sd.id, HumanoidRig.SkillAnimDur(sd.id));
                SkillFX.Play(r, sd.id, sd.color, HumanoidRig.SkillAnimDur(sd.id));
                switch (sd.fx)
                {
                    case 1: FX.Bolt(hand, far, sd.color, 0.35f, 0.5f, 0.2f); break;
                    case 4: FX.Arrow(hand, far); break;
                }
            }
            else if (fx == 4) { r.PlayAttack(4, 0.5f); FX.Bolt(hand, t.position + t.forward * 9f + Vector3.up, new Color(0.6f, 0.9f, 1f), 0.28f, 0.5f, 0.2f); }
            else if (fx == 10 + (int)SkillId.SwordSpin) { r.PlaySkill(SkillId.SwordSpin, 0.8f); SkillFX.Play(r, SkillId.SwordSpin, DB.Skills[(int)SkillId.SwordSpin].color, 0.8f); }
            else if (fx >= 10)
            {
                var s = (SkillId)Mathf.Clamp(fx - 10, 0, (int)SkillId.Count - 1);
                var c = DB.Skills[(int)s].color;
                r.PlaySkill(s, HumanoidRig.SkillAnimDur(s));
                SkillFX.Play(r, s, c, HumanoidRig.SkillAnimDur(s));
                if (s == SkillId.FlyingTalisman || s == SkillId.ShootingDragon || s == SkillId.FingerStrike) FX.Bolt(hand, t.position + t.forward * 10f + Vector3.up, c, s == SkillId.ShootingDragon ? 0.6f : 0.35f, 1f, 0.3f);
                else if (s == SkillId.PoisonCloud) PoisonCloud.Create(t.position + t.forward * 2.5f, null, 0f, 6f, c);
            }
        }
    }
}
