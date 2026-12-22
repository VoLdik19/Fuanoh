using System.Collections.Generic;
using UnityEngine;

namespace M2
{
    /// <summary>Cokoliv, na co může monstrum útočit (lokální hráč, vzdálený hráč).</summary>
    public abstract class Avatar : MonoBehaviour
    {
        public int playerId;
        public string playerName = "";
        public int level = 1;
        public abstract bool IsDead { get; }
        public abstract float HP01 { get; }
        /// <summary>Monstrum zasáhlo tohoto hráče (volá se jen na autoritě).</summary>
        public abstract void ReceiveMobAttack(Monster m, int attack);
        public Vector3 Pos => transform.position;
        /// <summary>Kamufláž ninji – monstra hráče nevidí.</summary>
        public virtual bool Hidden => false;
    }

    public class MonsterGroup
    {
        public readonly List<Monster> members = new List<Monster>();
        public Vector3 center;
        public string[] mobIds;
        public float respawnAt = -1f;
        public bool isMetin, isBoss;
        public bool temporary;      // vyvolané Metinem/bossem – nerespawnují
        public float respawnDelay = -1f;   // vlastní doba obnovy (podzemí)
        public WorldMap.Zone zone;
        public bool AllDead { get { foreach (var m in members) if (m != null && !m.dead) return false; return true; } }
    }

    public enum MobState { Idle, Chase, Attack, Return, Dead }

    public class Monster : MonoBehaviour
    {
        public int id;
        public MobDef def;
        public int hp;
        public bool dead;
        public MobState state;
        public MonsterGroup group;
        public Vector3 spawnPos;
        CapsuleCollider block;
        float stuckT;
        public Avatar target;
        public Rig rig;
        public float radius = 0.6f;
        readonly Dictionary<int, int> damageBy = new Dictionary<int, int>();

        DeathFX deathFx;
        float attackCd, wanderAt, deadTime, hitDelay = -1f, slamCd = 6f;
        Vector3 wanderTarget;
        Vector3 knock;
        int metinWaves;
        bool summoned50, summoned25;
        float lastHitTime = -99f;
        // klient: interpolace
        Vector3 netPos; float netRot; bool hasNet;
        public int netAnim;           // 1 = útok (jednorázově), 2 = slam, 3 = varování před slamem (v0.18.0)
        /// <summary>Násobky rychlosti pohybu a prodlevy útoku (boss chrámu ve 3. fázi zrychlí).</summary>
        public float speedMul = 1f, cdMul = 1f;
        public float HP01 => def.hp > 0 ? Mathf.Clamp01(hp / (float)MaxHp) : 0f;
        /// <summary>v0.28.0 (H1): monstrum stojí v dungeonu, kde právě běží těžká verze.</summary>
        public bool HardNow => HardMode.OnAt(transform.position);
        public int MaxHp => HardNow ? Mathf.RoundToInt(def.hp * HardMode.Hp(def)) : def.hp;
        int Atk(float a) => Mathf.RoundToInt(HardNow ? a * HardMode.Dmg : a);

        public bool InCombat => Time.time - lastHitTime < 8f || state == MobState.Chase || state == MobState.Attack;

        public void Init(int id, MobDef d, Vector3 pos, MonsterGroup g)
        {
            this.id = id;
            def = d;
            group = g;
            spawnPos = pos;
            transform.position = pos;
            hp = MaxHp;
            transform.rotation = Quaternion.Euler(0, Random.Range(0, 360f), 0);
            netPos = pos;
            gameObject.name = d.name + "#" + id;
            rig = BuildRig(transform, d, out radius);
            var col = gameObject.AddComponent<CapsuleCollider>();
            col.isTrigger = true;
            col.radius = radius + 0.2f;
            col.height = d.isMetin ? 5f : 1.6f * d.scale + 0.5f;
            col.center = new Vector3(0, col.height / 2f, 0);
            gameObject.layer = 2; // Ignore Raycast pro fyziku hráče; klikání řešíme vlastním raycastem s QueryTriggerInteraction.Collide
            // pevná překážka – hráč neprochází skrz monstra ani kameny Fuanoh
            var blk = new GameObject("block");
            blk.transform.SetParent(transform, false);
            blk.layer = 2;
            block = blk.AddComponent<CapsuleCollider>();
            block.radius = d.isMetin ? 1.05f : Mathf.Max(0.3f, radius * 0.75f);
            block.height = d.isMetin ? 4f : Mathf.Max(1.2f, 1.6f * d.scale);
            block.center = new Vector3(0, block.height / 2f, 0);
            wanderAt = Time.time + Random.Range(1f, 6f);
            if (d.dormant) Sleep();
        }

        // ------------------------------------------------------------------ v0.29.0 (L2): spící stromy
        /// <summary>Spí: místo monstra je vidět obyčejný strom, nejde zaměřit a nemá jmenovku. Probudí ho hráč do 7 m nebo zásah.</summary>
        public bool asleep;
        GameObject disguise;
        public static int TestWakes;

        void Sleep()
        {
            if (asleep || dead) return;
            asleep = true;
            rig.gameObject.SetActive(false);
            var col = GetComponent<Collider>(); if (col) col.enabled = false;
            if (disguise == null)
            {
                bool stump = def.scale < 0.8f;
                bool settle = Props.SettleEnabled; Props.SettleEnabled = false;
                disguise = Props.Place(stump ? "forest_stump" : "forest_sleeper", transform, WorldMap.GroundAt(transform.position), transform.eulerAngles.y, stump ? 1f : def.scale, Forest.LeafColor(id));
                Props.SettleEnabled = settle;
            }
            if (disguise != null) disguise.SetActive(true);
            netAnim = 5;
        }

        void Wake()
        {
            if (!asleep) return;
            asleep = false;
            TestWakes++;
            rig.gameObject.SetActive(true);
            var col = GetComponent<Collider>(); if (col) col.enabled = !dead;
            if (disguise != null) disguise.SetActive(false);
            attackCd = Mathf.Max(attackCd, 0.9f);
            netAnim = 4;
            Vector3 p = transform.position;
            var lp = World.I != null ? World.I.local : null;
            if (lp == null || (lp.transform.position - p).sqrMagnitude > 45f * 45f) return;
            // listí a hlína se rozletí, strom se zvedne
            FX.Burst(p + Vector3.up * 2.4f * def.scale, new Color(0.3f, 0.5f, 0.25f), 26, 5f);
            FX.Burst(p + Vector3.up * 0.3f, new Color(0.35f, 0.26f, 0.17f), 18, 4f);
            FX.Ring(p, 2.4f * Mathf.Max(0.8f, def.scale), new Color(0.6f, 1f, 0.7f));
            Sfx.Play(SfxId.TreeWake, 0.9f, p);
            rig.PlayAttack(2, 0.8f);
            if ((lp.transform.position - p).sqrMagnitude < 12f * 12f) CameraRig.Shake(0.12f);
        }

        /// <summary>v0.23.0: model frakce pro lidská a orčí monstra (Resources/Models/Mobs).</summary>
        public static string MobModelPath(MobDef d)
        {
            string id = d.id, m;
            // v0.23.1: vybraní bossové mají vlastní model (Tools/blender/mobs/bosses.py --game)
            if (id == "boss_orc_warlord" || id == "boss_bestial_captain" || id == "boss_nevreth" || id == "boss_mine") return "Models/Mobs/" + id;
            if (id.StartsWith("oath_")) m = "mob_oath";
            else if (id.StartsWith("savage_")) m = "mob_savage";
            else if (id == "blackwind_archer") m = "mob_blackwind_f";
            else if (id.StartsWith("blackwind_") || id == "elite_vargas") m = "mob_blackwind";
            else if (id.StartsWith("bestial_") || id == "boss_bestial_captain") m = "mob_bestial";
            else if (id.StartsWith("nev_") || id == "boss_nevreth") m = "mob_nevreth";
            else if (id.StartsWith("mine_") || id == "boss_mine") m = "mob_miner";
            else if (id == "orc_shaman" || id == "orc_blood_priest" || id == "temple_priest") m = "mob_orc_shaman";
            else if (id == "temple_acolyte" || id == "rune_warden" || id == "flame_priest" || id == "temple_reaper") m = "mob_temple";
            else if (d.orc || id.StartsWith("orc_") || id == "elite_ugrash") m = "mob_orc";
            else return null;
            return "Models/Mobs/" + m;
        }

        /// <summary>Roucho (kněží, šamani) – bez štítu.</summary>
        static bool IsRobed(MobDef d) { var p = MobModelPath(d); return p != null && (p.EndsWith("_shaman") || p.EndsWith("mob_temple")); }

        /// <summary>Postaví model monstra (sdílí hra i galerie mobů v testu -mobtest).</summary>
        public static Rig BuildRig(Transform t, MobDef d, out float radius)
        {
            Rig r;
            switch (d.model)
            {
                case ModelKind.Soldier:
                    var h = d.orc ? HumanoidRig.Build(t, d.color, d.color * 0.6f, d.scale * 1.05f, false, OrcSkin(d.id))
                                  : HumanoidRig.Build(t, d.color, d.color * 0.6f, d.scale * 1.05f);
                    // v0.23.0: model frakce z Blenderu (Tools/blender/mobs/humans.py) – stejné tělo a animace jako hráč
                    string mpath = MobModelPath(d);
                    bool model = mpath != null && h.UseModel(mpath);
                    string sword = d.level > 36 ? "battle_sword" : d.level > 22 ? "broad_sword" : "crescent_sword";
                    string helm = d.horns || d.orc || model ? null : "iron_helmet";
                    if (d.orc && !d.ranged) sword = d.level >= 46 ? "justice_sword" : "battle_sword";
                    if (d.ranged) h.SetEquipment(null, 0, null, 0, helm, null);
                    else h.SetEquipment(sword, d.level > 22 ? 7 : 0, null, 0, helm, d.level > 22 && !d.orc && !IsRobed(d) ? "round_shield" : null);
                    h.SetArmorColor(d.color);
                    if (d.ranged) { var wood = new Color(0.4f, 0.25f, 0.12f); HumanoidRig.PrimitiveBow(h.BowMount, Res.Lit(wood), wood); }
                    if (d.horns && !model) BuildHorns(h.head);
                    if (d.orc && !model) BuildOrc(h, d);
                    r = h; radius = 0.5f * d.scale; break;
                case ModelKind.Ape: r = ApeRig.Build(t, d.color, d.scale, d.id == "boss_rock_ape" ? "Models/Animals/boss_rock_ape" : "Models/Animals/ape"); radius = 0.7f * d.scale; break;
                case ModelKind.Golem: r = ApeRig.Build(t, d.color, d.scale, d.id == "boss_sand_colossus" ? "Models/Animals/boss_sand_colossus" : "Models/Animals/golem"); radius = 0.75f * d.scale; break;
                case ModelKind.TempleBoss: r = ApeRig.Build(t, d.color, d.scale, "Models/Animals/temple_boss"); radius = 0.85f * d.scale; break;
                case ModelKind.Treant: r = ApeRig.Build(t, d.color, d.scale, "Models/Animals/treant"); radius = 0.7f * d.scale; break;
                case ModelKind.ForestBoss: r = ApeRig.Build(t, d.color, d.scale, "Models/Animals/boss_forest"); radius = 0.9f * d.scale; break;
                case ModelKind.Sporeling: r = ApeRig.Build(t, d.color, d.scale, "Models/Animals/sporeling"); radius = 0.5f * d.scale; break;
                case ModelKind.Ghost: r = FloatRig.Build(t, d.color, d.scale, false); radius = 0.5f * d.scale; break;
                case ModelKind.Wisp: r = FloatRig.Build(t, d.color, d.scale, true); radius = 0.45f * d.scale; break;
                case ModelKind.Metin: r = MetinRig.Build(t, d.color, 1f, d.id); radius = 1.3f; break;
                default: r = QuadrupedRig.Build(t, d.model, d.color, d.scale, d.id == "boss_wolf_king" ? "Models/Animals/boss_wolf_king" : null); radius = 0.55f * d.scale + (d.model == ModelKind.Bear ? 0.3f : 0f); break;
            }
            return r;
        }

        public WorldMap Map => wmap != null ? wmap : (wmap = WorldMap.At(transform.position));
        WorldMap wmap;

        /// <summary>Kůže orků: olivová až šedozelená (podle druhu trochu jiná).</summary>
        static Color OrcSkin(string id)
        {
            int hs = 0; foreach (char c in id) hs = hs * 31 + c;
            float t = (hs & 0xff) / 255f;
            return Color.Lerp(new Color(0.42f, 0.52f, 0.26f), new Color(0.36f, 0.44f, 0.34f), t);
        }

        /// <summary>Ork: kly ze spodní čelisti, hřebínek vlasů, kostěné nárameníky; šaman a kněz mají lebku na holi místo zbraně.</summary>
        static void BuildOrc(HumanoidRig h, MobDef d)
        {
            var bone = Res.Lit(new Color(0.9f, 0.86f, 0.72f));
            for (int s = -1; s <= 1; s += 2)
            {
                var t = Res.MeshObj("tusk", Res.Cone(), h.head, new Vector3(0.075f * s, -0.01f, 0.12f), new Vector3(0.045f, 0.13f, 0.045f), bone);
                t.transform.localRotation = Quaternion.Euler(-20f, 0, -12f * s);
                var sp = Res.MeshObj("spike", Res.Cone(), h.torso, new Vector3(0.3f * s, 0.7f, 0), new Vector3(0.09f, 0.22f, 0.09f), bone);
                sp.transform.localRotation = Quaternion.Euler(0, 0, -30f * s);
            }
            // čelist o kus širší, tmavé obočí
            Res.Prim(PrimitiveType.Cube, h.head, new Vector3(0, 0.0f, 0.06f), new Vector3(0.24f, 0.09f, 0.16f), h.skin * 0.92f);
            Res.Prim(PrimitiveType.Cube, h.head, new Vector3(0, 0.15f, 0.13f), new Vector3(0.2f, 0.035f, 0.04f), new Color(0.12f, 0.1f, 0.08f));
            // hřebínek (mohawk)
            Res.Prim(PrimitiveType.Cube, h.head, new Vector3(0, 0.25f, -0.02f), new Vector3(0.05f, 0.12f, 0.26f), new Color(0.1f, 0.08f, 0.06f));
            if (d.id == "orc_shaman" || d.id == "orc_blood_priest")
            {
                var col = d.id == "orc_shaman" ? new Color(0.3f, 0.8f, 1f) : new Color(1f, 0.2f, 0.15f);
                Res.Prim(PrimitiveType.Sphere, h.head, new Vector3(0, 0.36f, -0.02f), new Vector3(0.16f, 0.14f, 0.16f), Res.Emissive(col, 2f));
            }
        }

        static void BuildHorns(Transform head)
        {
            var horn = new Color(0.85f, 0.8f, 0.65f);
            for (int s = -1; s <= 1; s += 2)
            {
                var hn = Res.MeshObj("horn", Res.Cone(), head, new Vector3(0.13f * s, 0.24f, 0), new Vector3(0.08f, 0.28f, 0.08f), Res.Lit(horn));
                hn.transform.localRotation = Quaternion.Euler(0, 0, -35f * s);
            }
        }

        public float Dist(Vector3 p) { var d = p - transform.position; d.y = 0; return d.magnitude; }

        public bool frozen;   // screenshoty: monstrum stojí na místě a nic nedělá

        float waterT;

        void Update()
        {
            if (def == null) return;
            if (frozen) { if (rig != null) rig.move01 = 0; return; }
            if (!dead && rig != null && rig.lodLevel == 0) Water.Step(transform, rig.move01 * 4f, ref waterT, false);   // v0.16.0 (G1)
            var w = World.I;
            if (dead)
            {
                deadTime += Time.deltaTime;
                rig.dead = true;
                if (deadTime > 2.5f && deathFx == null) transform.position += Vector3.down * Time.deltaTime * 0.8f;
                if (deadTime > 5f && w.authority) w.RemoveMonster(this);
                return;
            }
            if (!w.authority) { ClientUpdate(); return; }
            // LOD: daleko od všech hráčů nic nepočítat
            if (!w.AnyAvatarNear(transform.position, 90f))
            {
                rig.move01 = 0;
                ResetAbandoned();
                return;
            }
            if (def.isMetin) { rig.move01 = 0; return; }
            // monstra bez cíle dál od kamery (LOD 1+) přemýšlí jen každý 4. snímek s nasčítaným časem
            if (target == null && knock.sqrMagnitude < 0.0001f && rig.lodLevel >= 1)
            {
                thinkAcc += Time.deltaTime;
                if (++thinkFrame % 4 != 0) return;
                float acc = Mathf.Min(thinkAcc, 0.25f); thinkAcc = 0f;
                AuthorityUpdate(acc);
                return;
            }
            thinkAcc = 0f;
            AuthorityUpdate(Time.deltaTime);
        }

        float thinkAcc; int thinkFrame;

        /// <summary>v0.29.1: hráč uprostřed boje zmizel (teleport, oživení) – venku se monstrum vrátí a vyléčí, ne že počká zraněné.
        /// Dungeony se obnovují samy, když je všichni opustí. Volá i World.UpdateLod těsně před uspáním (pak už Update neběží).</summary>
        public void ResetAbandoned()
        {
            if (dead || def.isMetin || state == MobState.Idle || World.I == null || !World.I.authority || Map == null || Map.IsDungeon) return;
            transform.position = spawnPos; knock = Vector3.zero; target = null;
            slamWarn = hitDelay = -1f; speedMul = cdMul = 1f;
            ResetHome();
        }

        /// <summary>Zpátky na svém místě: plné životy, znovu použitelné přivolání posil, spící strom usne.</summary>
        void ResetHome()
        {
            state = MobState.Idle; hp = MaxHp; damageBy.Clear(); summoned50 = summoned25 = false;
            if (def.dormant) Sleep();
        }

        void ClientUpdate()
        {
            if (!hasNet) return;
            Vector3 p = transform.position;
            Vector3 np = Vector3.Lerp(p, netPos, 1f - Mathf.Exp(-Time.deltaTime * 10f));
            float speed = (np - p).magnitude / Mathf.Max(0.0001f, Time.deltaTime);
            transform.position = np;
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.Euler(0, netRot, 0), 1f - Mathf.Exp(-Time.deltaTime * 10f));
            rig.move01 = Mathf.Lerp(rig.move01, Mathf.Clamp01(speed / 4f), Time.deltaTime * 8f);
        }

        public void ApplyNetState(Vector3 pos, float rotY, int newHp, int anim)
        {
            netPos = pos; netRot = rotY;
            if (!hasNet) { transform.position = pos; transform.rotation = Quaternion.Euler(0, rotY, 0); hasNet = true; }
            if (asleep && (anim == 1 || anim == 4 || newHp < MaxHp || (pos - transform.position).sqrMagnitude > 0.6f)) Wake();
            else if (!asleep && anim == 5 && def.dormant) { transform.position = pos; Sleep(); }
            if (newHp < hp) rig.Flash();
            hp = newHp;
            if (anim == 1 && !rig.Attacking) rig.PlayAttack(0, def.attackCooldown * 0.5f);
            if (anim == 2) FX.Ring(transform.position, 6f, new Color(1f, 0.6f, 0.2f));
            if (anim == 3) { FX.Telegraph(transform.position, 6f, SlamWarnTime); rig.PlayAttack(2, SlamWarnTime + 0.3f); }
        }

        public void ClientDie()
        {
            if (dead) return;
            dead = true; hp = 0; state = MobState.Dead;
            OnDeathVisuals();
        }

        void AuthorityUpdate(float dt)
        {
            var w = World.I;
            var wm = Map;
            Vector3 before = transform.position;
            if (asleep)
            {
                var near = w.NearestAvatar(transform.position, def.aggroRange);
                if (near == null || WorldMap.InVillage(near.Pos)) return;
                Wake();
                SetTarget(near, true);
            }
            attackCd -= dt;
            slamCd -= dt;
            // knockback
            if (knock.sqrMagnitude > 0.0001f)
            {
                var step = knock * Mathf.Min(1f, dt * 10f);
                transform.position += step;
                knock -= step;
            }
            bool leash = Dist(spawnPos) > (def.isBoss ? 55f : 45f) || (Dist(spawnPos) > (def.isBoss ? 35f : 28f) && Time.time - lastHitTime > 8f);
            if (target != null && (target.IsDead || target == null || target.Hidden || WorldMap.InVillage(target.Pos) || leash || Dist(target.Pos) > 40f))
            {
                target = null;
                state = MobState.Return;
            }
            if (target == null && state != MobState.Return && def.aggressive)
            {
                var a = w.NearestAvatar(transform.position, def.aggroRange);
                if (a != null && !WorldMap.InVillage(a.Pos)) SetTarget(a, true);
            }

            Vector3 moveTo = transform.position;
            float speed = 0f;
            switch (state)
            {
                case MobState.Idle:
                    if (Time.time > wanderAt)
                    {
                        wanderAt = Time.time + Random.Range(4f, 9f);
                        var r = Random.insideUnitCircle * 6f;
                        wanderTarget = spawnPos + new Vector3(r.x, 0, r.y);
                        if (Map != null && WorldMap.HeightAt(wanderTarget.x, wanderTarget.z) < Map.waterLevel + 0.05f) wanderTarget = spawnPos;   // v0.29.0: netoulat se do vody
                    }
                    if (Dist(wanderTarget) > 0.5f) { moveTo = wanderTarget; speed = def.moveSpeed * 0.35f; }
                    break;
                case MobState.Chase:
                case MobState.Attack:
                    if (target == null) { state = MobState.Return; break; }
                    float d = Dist(target.Pos);
                    float reach = def.attackRange + radius * 0.5f;
                    if (d > reach)
                    {
                        state = MobState.Chase;
                        // pojistka: když se útok „zasekne“, monstrum přesto po chvíli dál pronásleduje
                        if (rig.Attacking) stuckT += dt; else stuckT = 0f;
                        if (!rig.Attacking || stuckT > 1.2f) { moveTo = target.Pos; speed = def.moveSpeed * speedMul; }
                    }
                    else
                    {
                        state = MobState.Attack;
                        Face(target.Pos, dt * 8f);
                        if (attackCd <= 0f)
                        {
                            attackCd = def.attackCooldown * cdMul * Random.Range(0.9f, 1.15f);
                            float dur = Mathf.Min(0.9f, def.attackCooldown * cdMul * 0.5f);
                            rig.PlayAttack(0, dur);
                            netAnim = 1;
                            hitDelay = dur * 0.5f;
                        }
                    }
                    if (def.isBoss && slamCd <= 0f && d < 6f && slamWarn < 0f)
                    {
                        // v0.18.0 (U7): boss nejdřív ukáže na zemi, kam dopadne – kdo uteče z kruhu, nedostane zásah
                        slamCd = Random.Range(7f, 10f);
                        slamWarn = SlamWarnTime;
                        rig.PlayAttack(2, SlamWarnTime + 0.3f);
                        netAnim = 3;
                        FX.Telegraph(transform.position, 6f, SlamWarnTime);
                    }
                    break;
                case MobState.Return:
                    moveTo = spawnPos; speed = def.moveSpeed * 1.4f;
                    speedMul = cdMul = 1f;
                    hp = Mathf.Min(MaxHp, hp + Mathf.CeilToInt(MaxHp * dt * 0.3f));
                    if (Dist(spawnPos) < 1f) { ResetHome(); if (def.dormant) return; }
                    break;
            }
            if (slamWarn >= 0f)
            {
                slamWarn -= dt;
                speed = 0f;
                if (slamWarn < 0f) BossSlam();
            }
            if (def.id == Temple.BossId) Temple.BossThink(this, dt);
            if (def.id == SoulTree.BossId) SoulTree.BossThink(this, dt);
            if (hitDelay >= 0f)
            {
                hitDelay -= dt;
                if (hitDelay < 0f && target != null && !target.IsDead && Dist(target.Pos) < def.attackRange + radius + 1.2f)
                {
                    if (def.ranged && def.model != ModelKind.Soldier) FX.Bolt(transform.position + Vector3.up * 1.4f * def.scale, target.Pos + Vector3.up * 1.1f, Color.Lerp(def.color, Color.white, 0.2f), 0.22f, 0.6f, 0f);
                    else if (def.ranged) FX.Arrow(transform.position + Vector3.up * 1.3f * def.scale, target.Pos + Vector3.up * 1.1f);
                    target.ReceiveMobAttack(this, Atk(Random.Range(def.atkMin, def.atkMax + 1)));
                }
            }
            if (speed > 0f)
            {
                moveTo = SteerTo(moveTo);   // v0.18.0 (U7): obejít domy, ploty a skály
                Vector3 dir = moveTo - transform.position; dir.y = 0;
                float len = dir.magnitude;
                if (len > 0.05f)
                {
                    dir /= len;
                    Vector3 np = transform.position + dir * Mathf.Min(len, speed * dt);
                    if (WorldMap.InVillage(np) && state != MobState.Return) np = transform.position; // do vesnice nevstupují
                    transform.position = np;
                    Face(transform.position + dir, dt * 10f);
                }
            }
            // oddělení od cíle, ať nestojí v hráči
            if (target != null)
            {
                Vector3 away = transform.position - target.Pos; away.y = 0;
                float m = away.magnitude, minD = radius + 0.35f;
                if (m < minD && m > 0.001f) transform.position += away / m * (minD - m);
            }
            var pos = transform.position;
            // podzemí: monstra nesmí do skály – zkusit sklouznout podél stěny, jinak zůstat stát
            if (wm.IsDungeon && !Dungeon.Walkable(pos, radius * 0.7f))
            {
                var sx = new Vector3(pos.x, pos.y, before.z);
                var sz = new Vector3(before.x, pos.y, pos.z);
                pos = Dungeon.Walkable(sx, radius * 0.7f) ? sx : Dungeon.Walkable(sz, radius * 0.7f) ? sz : before;
            }
            pos.y = wm.Height(pos.x, pos.z);
            transform.position = pos;
            rig.move01 = Mathf.Lerp(rig.move01, speed <= 0f ? 0f : Mathf.Clamp01(speed / 4f), dt * 8f);
        }

        void Face(Vector3 p, float t)
        {
            Vector3 d = p - transform.position; d.y = 0;
            if (d.sqrMagnitude < 0.0001f) return;
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(d), Mathf.Clamp01(t));
        }

        public const float SlamWarnTime = 1.1f;
        float slamWarn = -1f;
        public static int TestTelegraphs;

        // ---- v0.18.0 (U7): obcházení překážek (PathFind), nejvýš 2 hledání cesty za snímek pro všechna monstra
        List<Vector3> mpath; int mpathI; float mpathAt, clearAt; bool direct = true; Vector3 mpathGoal;
        static int budgetFrame, budget;
        public static int TestDetours;

        Vector3 SteerTo(Vector3 goal)
        {
            if (!PathFind.Enabled || Map == null || Map.IsDungeon) return goal;
            Vector3 pos = transform.position;
            Vector3 fl = goal - pos; fl.y = 0;
            if (fl.magnitude < 2f) { mpath = null; direct = true; return goal; }
            float r = Mathf.Clamp(radius * 0.5f, 0.3f, 0.7f);
            if (Time.time >= clearAt)
            {
                clearAt = Time.time + Random.Range(0.45f, 0.75f);
                direct = PathFind.Clear(pos, goal, r);
                if (direct) mpath = null;
            }
            if (direct) return goal;
            if (budgetFrame != Time.frameCount) { budgetFrame = Time.frameCount; budget = 2; }
            Vector3 gd = goal - mpathGoal; gd.y = 0;
            if ((mpath == null || gd.magnitude > 2.5f) && Time.time >= mpathAt && budget > 0)
            {
                budget--; mpathAt = Time.time + 1f;
                mpath = PathFind.Find(pos, goal, r, 1500); mpathGoal = goal; mpathI = 0;
                if (mpath != null) TestDetours++;
            }
            if (mpath == null || mpath.Count == 0) return goal;
            while (mpathI < mpath.Count - 1) { Vector3 t = mpath[mpathI] - pos; t.y = 0; if (t.magnitude > 0.6f) break; mpathI++; }
            return mpath[mpathI];
        }

        void BossSlam()
        {
            rig.PlayAttack(2, 0.9f);
            netAnim = 2;
            TestTelegraphs++;
            FX.Ring(transform.position, 6f, new Color(1f, 0.6f, 0.2f));
            if (Camera.main != null && (Camera.main.transform.position - transform.position).sqrMagnitude < 30f * 30f) CameraRig.Shake(0.25f);
            foreach (var a in World.I.avatars)
            {
                if (a == null || a.IsDead) continue;
                if (Dist(a.Pos) < 6f) a.ReceiveMobAttack(this, Atk(def.atkMax * 1.4f));
            }
        }

        public void SetTarget(Avatar a, bool alertGroup)
        {
            if (a == null || dead || def.isMetin) return;
            if (asleep) Wake();
            if (target == null) state = MobState.Chase;
            // v0.25.1 (D4): monstrum se rozběhlo na místního hráče mimo záběr kamery
            if (target != a && a is LocalPlayer lpa && lpa.BehindCamera(transform.position)) SoundCues.Add(SoundCues.Kind.Behind, transform.position);
            target = a;
            if (alertGroup && group != null)
                foreach (var m in group.members)
                    if (m != null && m != this && !m.dead && m.target == null) m.SetTarget(a, false);
            // v0.18.0 (U7): celý tábor – i monstra jiných skupin do 12 m, která zrovna nic nedělají
            if (alertGroup && World.I != null)
                foreach (var m in World.I.monsters.Values)
                    if (m != null && m != this && !m.dead && m.target == null && !m.asleep && !m.def.isMetin && m.state != MobState.Return && m.Dist(transform.position) < 12f && Mathf.Abs(m.def.level - def.level) <= 10)
                        m.SetTarget(a, false);
        }

        /// <summary>Zásah od hráče (jen autorita).</summary>
        public void ApplyDamage(int dmg, Avatar attacker, float knockback)
        {
            if (dead) return;
            if (def.id == Temple.BossId) dmg = Mathf.Max(1, Mathf.RoundToInt(dmg * Temple.BossDamageTakenMul()));   // odolnost podle počtu hráčů v chrámu
            if (def.id == SoulTree.BossId) dmg = Mathf.Max(1, Mathf.RoundToInt(dmg * SoulTree.BossDamageTakenMul()));
            if (def.id == Mine.BossId) dmg = Mathf.Max(1, Mathf.RoundToInt(dmg * Mine.BossDamageTakenMul()));       // v0.19.0: i Hrudar v dolech
            if (def.isBoss) dmg = HardMode.BossDamage(this, dmg);   // v0.28.0 (H1)
            lastHitTime = Time.time;
            hp -= dmg;
            rig.Flash();
            int pid = attacker != null ? attacker.playerId : 0;
            damageBy.TryGetValue(pid, out int prev);
            damageBy[pid] = prev + dmg;
            if (attacker != null)
            {
                if (target == null || state == MobState.Return) SetTarget(attacker, true);
                if (knockback > 0f && !def.isMetin && !def.isBoss)
                {
                    Vector3 dir = transform.position - attacker.Pos; dir.y = 0;
                    if (dir.sqrMagnitude > 0.001f) knock += dir.normalized * knockback;
                }
            }
            if (def.isMetin) MetinCheckWaves(attacker);
            if (def.isBoss && !string.IsNullOrEmpty(def.summonId) && def.id != Temple.BossId && def.id != SoulTree.BossId)
            {
                if (!summoned50 && HP01 < 0.5f) { summoned50 = true; Summon(def.summonId, 3, attacker); }
                if (!summoned25 && HP01 < 0.25f) { summoned25 = true; Summon(def.summonId, 3, attacker); }
            }
            if (def.id == "boss_wolf_king")
            {
                if (!summoned50 && HP01 < 0.5f) { summoned50 = true; Summon("alpha_blue_wolf", 3, attacker); }
                if (!summoned25 && HP01 < 0.25f) { summoned25 = true; Summon("grey_wolf", 3, attacker); }
            }
            if (def.isBoss && hp > 0) HardMode.BossHit(this, attacker);
            if (hp <= 0)
            {
                hp = 0;
                int killer = pid, best = -1;
                foreach (var kv in damageBy) if (kv.Value > best) { best = kv.Value; killer = kv.Key; }
                Die(killer);
            }
        }

        void MetinCheckWaves(Avatar attacker)
        {
            int lostSteps = Mathf.FloorToInt((1f - HP01) * 5f); // každých 20 %
            while (metinWaves < lostSteps && metinWaves < 4)
            {
                metinWaves++;
                var id = def.metinSpawns[Random.Range(0, def.metinSpawns.Length)];
                Summon(id, 4, attacker);
            }
            // v0.25.0 (H10): při 50 % HP kámen probudí strážce – silnější vlna (6 nejsilnějších monster z jeho nabídky)
            if (!awakened && HP01 < 0.5f && def.metinSpawns != null && def.metinSpawns.Length > 0)
            {
                awakened = true;
                string strongest = def.metinSpawns[0]; int best = -1;
                foreach (var id in def.metinSpawns) { var md = DB.Mob(id); if (md != null && md.level > best) { best = md.level; strongest = id; } }
                Summon(strongest, 6, attacker);
                AwakenFx(transform.position);
                Net.I?.HostSendAwaken(transform.position);
            }
        }

        bool awakened;

        /// <summary>v0.25.0 (H10): vlna strážců – fialový sloup, kruh a zpráva hráčům poblíž (volá se i na klientech).</summary>
        public static void AwakenFx(Vector3 pos)
        {
            FX.Ring(pos, 7f, new Color(0.85f, 0.35f, 1f));
            FX.Burst(pos + Vector3.up * 2.5f, new Color(0.85f, 0.4f, 1f), 40, 8f);
            FX.Telegraph(pos, 6f, 0.6f);
            var lp = World.I != null ? World.I.local : null;
            if (lp != null && (lp.transform.position - pos).sqrMagnitude < 40f * 40f)
            {
                lp.ch.Msg(Loc.T("Kámen Fuanoh se probudil a povolal své strážce!"), new Color(0.9f, 0.55f, 1f));
                GameUI.I?.QuestBanner(Loc.T("Kámen se probouzí!"), Loc.T("Strážci kamene přicházejí"));
                Sfx.Play(SfxId.QuestAccept, 0.8f);
            }
        }

        readonly List<Monster> spawned = new List<Monster>();   // monstra vyvolaná kamenem Fuanoh (zemřou s ním)

        /// <summary>Okamžitá smrt (autorita) – EXP i loot jako při normálním zabití.</summary>
        public void ForceKill(int killerId)
        {
            if (dead) return;
            hp = 0;
            Die(killerId);
        }

        void Summon(string mobId, int count, Avatar attacker)
        {
            var g = new MonsterGroup { center = transform.position, mobIds = new[] { mobId }, temporary = true };
            for (int i = 0; i < count; i++)
            {
                float a = Random.Range(0, Mathf.PI * 2);
                Vector3 p = transform.position + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * Random.Range(3f, 5f);
                p = Dungeon.ClampInside(p, transform.position);
                var m = World.I.SpawnMonster(mobId, WorldMap.GroundAt(p), g);
                if (m != null && attacker != null) m.SetTarget(attacker, false);
                if (m != null && def.isMetin) spawned.Add(m);
            }
            FX.Ring(transform.position, 5f, new Color(0.7f, 0.3f, 1f));
        }

        void Die(int killerId)
        {
            dead = true;
            state = MobState.Dead;
            target = null;
            OnDeathVisuals();
            World.I.OnMonsterKilled(this, killerId);
            // zničený kámen Fuanoh: všechna monstra, která vyvolal, padnou s ním (EXP a loot dostane ten, kdo kámen zničil)
            if (def.isMetin)
            {
                foreach (var m in spawned) if (m != null && !m.dead) { FX.Burst(m.transform.position + Vector3.up, new Color(0.7f, 0.3f, 1f), 10, 3f); m.ForceKill(killerId); }
                spawned.Clear();
            }
        }

        void OnDeathVisuals()
        {
            if (asleep) Wake();
            rig.dead = true;
            var col = GetComponent<Collider>();
            if (col) col.enabled = false;
            if (block) block.enabled = false;
            if (def.isMetin) FX.Burst(transform.position + Vector3.up * 2f, new Color(0.3f, 0.3f, 0.35f), 30, 6f);
            else if (deathFx == null) { deathFx = gameObject.AddComponent<DeathFX>(); deathFx.Init(this); }   // v0.26.0 (G3)
            if (def.id == Dungeon.BossId) Dungeon.OnBossDied();
            if (def.id == Temple.BossId) Temple.OnBossDied();
            if (def.id == Mine.BossId) Mine.OnBossDied();
            if (def.id == SoulTree.BossId) SoulTree.OnBossDied();
            Sfx.Play(def.isMetin ? SfxId.MetinBreak : SfxId.MobDie, 0.8f, transform.position);
            if ((def.isMetin || def.isBoss) && Camera.main != null && (Camera.main.transform.position - transform.position).sqrMagnitude < 40f * 40f) CameraRig.Shake(def.isBoss ? 0.3f : 0.2f);
        }
    }

    /// <summary>Předmět nebo yang ležící na zemi.</summary>
    public class GroundItem : MonoBehaviour
    {
        public int id;
        public ItemInstance item;
        public int yang;
        public int ownerId;
        public float spawnTime;
        Transform vis;
        public LootBeam.Beam beam;

        public string Label => yang > 0 ? Loc.Money(yang) : item.count > 1 ? item.DisplayName + " (" + item.count + ")" : item.DisplayName;

        public Color LabelColor
        {
            get
            {
                if (yang > 0) return new Color(1f, 0.9f, 0.4f);
                int tier = LootBeam.Tier(item);
                if (tier > 0) return Color.Lerp(LootBeam.TierColor(tier), Color.white, 0.25f);
                return Color.white;
            }
        }

        public bool CanPick(int playerId) => ownerId == 0 || ownerId == playerId || Social.SameParty(ownerId, playerId) || Time.time - spawnTime > 15f;

        public void Init(int id, ItemInstance it, int yang, int owner)
        {
            this.id = id; item = it; this.yang = yang; ownerId = owner;
            spawnTime = Time.time;
            vis = new GameObject("vis").transform;
            vis.SetParent(transform, false);
            if (yang > 0)
            {
                for (int i = 0; i < 3; i++)
                    Res.Prim(PrimitiveType.Cylinder, vis, new Vector3(i * 0.08f - 0.08f, 0.05f + i * 0.04f, 0), new Vector3(0.22f, 0.02f, 0.22f), Res.Emissive(new Color(1f, 0.8f, 0.2f), 0.4f));
            }
            else if (!SpawnModel(it.Def, it.plus)) SpawnShape(it.Def);
            if (yang == 0) beam = LootBeam.Attach(transform, it);   // v0.19.0: světelný sloup nad vzácnou kořistí
            var col = gameObject.AddComponent<SphereCollider>();
            col.isTrigger = true; col.radius = 0.5f; col.center = new Vector3(0, 0.2f, 0);
            gameObject.layer = 2;
        }

        /// <summary>Ostatní předměty: jednoduchý tvar z primitiv podle ikony (lahvička, kel, váček, ruda, svitek…), ne krychle.</summary>
        void SpawnShape(ItemDef d)
        {
            var c = d.color;
            Transform P(PrimitiveType t, Vector3 pos, Vector3 scale, Material m, Vector3 rot = default)
            {
                var g = Res.Prim(t, vis, pos, scale, m).transform; g.localRotation = Quaternion.Euler(rot); return g;
            }
            var glass = Res.Lit(new Color(0.85f, 0.92f, 0.95f), 0.8f);
            var cork = Res.Lit(new Color(0.5f, 0.32f, 0.16f));
            switch (d.icon)
            {
                case IconShape.Potion:
                    {
                        float s = d.id.EndsWith("_l") ? 1.3f : d.id.EndsWith("_m") ? 1.12f : 1f;
                        var liquid = Res.Emissive(c, 0.35f);
                        if (d.id.EndsWith("_m")) P(PrimitiveType.Cube, new Vector3(0, 0.12f * s, 0), new Vector3(0.18f, 0.22f, 0.12f) * s, liquid);
                        else P(PrimitiveType.Sphere, new Vector3(0, 0.12f * s, 0), new Vector3(0.24f, 0.22f, 0.24f) * s, liquid);
                        P(PrimitiveType.Cylinder, new Vector3(0, 0.28f * s, 0), new Vector3(0.07f, 0.05f, 0.07f) * s, glass);
                        P(PrimitiveType.Cylinder, new Vector3(0, 0.35f * s, 0), new Vector3(0.085f, 0.03f, 0.085f) * s, cork);
                        if (d.id.EndsWith("_l"))
                            for (int sd = -1; sd <= 1; sd += 2) P(PrimitiveType.Capsule, new Vector3(sd * 0.17f, 0.17f, 0), new Vector3(0.04f, 0.06f, 0.04f), glass, new Vector3(0, 0, sd * 30f));
                    }
                    break;
                case IconShape.Claw:
                    for (int i = -1; i <= 1; i++)
                        P(PrimitiveType.Capsule, new Vector3(i * 0.07f, 0.1f, 0), new Vector3(0.045f, 0.11f, 0.045f), Res.Lit(c, 0.4f), new Vector3(25f, 0, i * 12f));
                    break;
                case IconShape.Tusk:
                    {
                        var ivory = Res.Lit(c, 0.5f);
                        P(PrimitiveType.Capsule, new Vector3(-0.05f, 0.08f, 0), new Vector3(0.09f, 0.11f, 0.09f), ivory, new Vector3(0, 0, -60f));
                        P(PrimitiveType.Capsule, new Vector3(0.08f, 0.17f, 0), new Vector3(0.065f, 0.09f, 0.065f), ivory, new Vector3(0, 0, -25f));
                        P(PrimitiveType.Capsule, new Vector3(0.13f, 0.27f, 0), new Vector3(0.04f, 0.06f, 0.04f), ivory, new Vector3(0, 0, 5f));
                    }
                    break;
                case IconShape.Gall:
                    P(PrimitiveType.Sphere, new Vector3(0, 0.12f, 0), new Vector3(0.24f, 0.2f, 0.22f), Res.Lit(c, 0.7f));
                    P(PrimitiveType.Cylinder, new Vector3(0, 0.24f, 0), new Vector3(0.07f, 0.03f, 0.07f), cork);
                    P(PrimitiveType.Sphere, new Vector3(0, 0.29f, 0), new Vector3(0.08f, 0.06f, 0.08f), Res.Lit(c * 0.7f, 0.5f));
                    break;
                case IconShape.Ore:
                    {
                        var rock = Res.Lit(new Color(0.3f, 0.28f, 0.33f), 0.3f);
                        P(PrimitiveType.Cube, new Vector3(0, 0.1f, 0), new Vector3(0.2f, 0.16f, 0.18f), rock, new Vector3(20, 35, 10));
                        P(PrimitiveType.Cube, new Vector3(0.1f, 0.08f, 0.06f), new Vector3(0.13f, 0.12f, 0.12f), rock, new Vector3(-15, 60, 25));
                        P(PrimitiveType.Cube, new Vector3(-0.08f, 0.16f, -0.03f), new Vector3(0.05f, 0.05f, 0.05f), Res.Emissive(new Color(0.7f, 0.55f, 1f), 0.8f), new Vector3(45, 45, 0));
                    }
                    break;
                case IconShape.Gem:
                    P(PrimitiveType.Cube, new Vector3(0, 0.17f, 0), new Vector3(0.15f, 0.15f, 0.15f), Res.Emissive(c, 0.6f), new Vector3(45f, 0, 45f));
                    break;
                case IconShape.Rune:
                    P(PrimitiveType.Cube, new Vector3(0, 0.15f, 0), new Vector3(0.2f, 0.26f, 0.05f), Res.Lit(new Color(0.5f, 0.48f, 0.45f)));
                    P(PrimitiveType.Cube, new Vector3(0, 0.15f, -0.027f), new Vector3(0.04f, 0.17f, 0.01f), Res.Emissive(c, 1.2f));
                    P(PrimitiveType.Cube, new Vector3(0, 0.15f, -0.027f), new Vector3(0.13f, 0.04f, 0.01f), Res.Emissive(c, 1.2f));
                    break;
                case IconShape.Scroll:
                    P(PrimitiveType.Cylinder, new Vector3(0, 0.07f, 0), new Vector3(0.09f, 0.13f, 0.09f), Res.Lit(new Color(0.92f, 0.85f, 0.65f)), new Vector3(0, 0, 90f));
                    for (int sd = -1; sd <= 1; sd += 2)
                        P(PrimitiveType.Cylinder, new Vector3(sd * 0.14f, 0.07f, 0), new Vector3(0.11f, 0.015f, 0.11f), Res.Lit(c), new Vector3(0, 0, 90f));
                    break;
                case IconShape.Book:
                    P(PrimitiveType.Cube, new Vector3(0, 0.05f, 0), new Vector3(0.26f, 0.07f, 0.2f), Res.Lit(c));
                    P(PrimitiveType.Cube, new Vector3(0.01f, 0.05f, 0), new Vector3(0.25f, 0.05f, 0.18f), Res.Lit(new Color(0.95f, 0.9f, 0.75f)));
                    break;
                case IconShape.Coin:
                    P(PrimitiveType.Cylinder, new Vector3(0, 0.16f, 0), new Vector3(0.22f, 0.015f, 0.22f), Res.Emissive(c, 0.4f), new Vector3(90f, 0, 0));
                    break;
                default:
                    P(PrimitiveType.Cube, new Vector3(0, 0.15f, 0), new Vector3(0.28f, 0.28f, 0.28f), Res.Emissive(c, 0.25f));
                    break;
            }
        }

        /// <summary>Zbraně a výbava leží na zemi jako svůj model z Blenderu (Models/Weapons, Models/Gear).</summary>
        bool SpawnModel(ItemDef d, int plus)
        {
            // v0.11: model na zemi má každý předmět – zbraně a výbava ze svých složek, ostatní (zbroj, lektvary, materiály,
            // svitky, knihy, šperky) z Models/Items (fuanoh_props.py, fuanoh_armor.py)
            string folder = d.type == ItemType.Weapon ? "Models/Weapons/" :
                d.type == ItemType.Helmet || d.type == ItemType.Shield || d.type == ItemType.Shoes || d.type == ItemType.Bracelet || d.id == "horse_medal" ? "Models/Gear/" : "Models/Items/";
            var prefab = Resources.Load<GameObject>(folder + d.id);
            if (prefab == null) return false;
            var go = Instantiate(prefab, vis, false);
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                var ms = r.sharedMaterials;
                for (int i = 0; i < ms.Length; i++) ms[i] = HumanoidRig.HumanMat(ms[i] != null ? ms[i].name : "");
                r.sharedMaterials = ms;
            }
            // zmenšit na rozumnou velikost a vystředit nad zemí (zbraně stojí svisle a točí se)
            Bounds Measure()
            {
                var bb = new Bounds(go.transform.position, Vector3.zero);
                bool first = true;
                foreach (var r in go.GetComponentsInChildren<Renderer>(true)) { if (first) { bb = r.bounds; first = false; } else bb.Encapsulate(r.bounds); }
                return bb;
            }
            var b = Measure();
            float size = Mathf.Max(b.size.x, b.size.y, b.size.z);
            float target = d.type == ItemType.Weapon ? 0.75f : d.type == ItemType.Armor ? 0.6f : 0.4f;
            // v0.13.1: lektvary a elixíry sdílejí jednu lahvičku a liší se velikostí (S / M / L) – pevné měřítko je nesrovná na stejnou výšku
            if (d.id.Contains("_potion_")) go.transform.localScale *= PotionScale;
            else if (size > 0.01f) go.transform.localScale *= Mathf.Min(1.5f, target / size);
            b = Measure();
            go.transform.position += vis.position + Vector3.up * (b.extents.y + 0.08f) - b.center;
            if (d.type == ItemType.Weapon || d.type == ItemType.Armor) ItemSparkle.Attach(go, plus, false);   // vylepšená zbraň a zbroj se třpytí i na zemi
            return true;
        }

        public const float PotionScale = 0.95f;   // velký lektvar ≈ 0,45 m, střední 0,37 m, malý 0,3 m (Tools/blender/fuanoh_props.py POTION_SCALE)
        public const float DespawnSeconds = 300f;   // vše, co leží na zemi, zmizí po 5 minutách
        float magnetAsk;

        void Update()
        {
            if (vis == null) return;
            vis.localRotation = Quaternion.Euler(0, Time.time * 90f, 0);
            vis.localPosition = new Vector3(0, 0.1f + Mathf.Sin(Time.time * 3f + id) * 0.05f, 0);
            if (World.I.authority && Time.time - spawnTime > DespawnSeconds) { World.I.RemoveDrop(id, true); return; }
            // peníze, které padly pro hráče, se k němu samy přitáhnou a seberou
            var lp = World.I.local;
            if (yang > 0 && lp != null && !lp.IsDead && (ownerId == lp.playerId || ownerId == 0))
            {
                Vector3 to = lp.transform.position + Vector3.up * 0.3f - transform.position;
                float dist = to.magnitude;
                if (dist < 7f)
                {
                    float speed = Mathf.Lerp(14f, 4f, dist / 7f);
                    transform.position += to.normalized * Mathf.Min(dist, speed * Time.deltaTime);
                    if (dist < 0.9f && Time.time > magnetAsk) { magnetAsk = Time.time + 1f; lp.RequestPickup(this); }
                }
            }
        }
    }
}
