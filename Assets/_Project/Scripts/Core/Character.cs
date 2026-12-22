using System.Linq;
using System;
using System.Collections.Generic;
using UnityEngine;

namespace M2
{
    public struct ComputedStats
    {
        public int maxHP, maxSP;
        public int atkMin, atkMax;     // celková útočná hodnota
        public int def;
        public int attackSpeed;        // %
        public int moveSpeed;          // %
        public int crit, pierce;       // %
        public int hpRegen;            // %
        public int vsAnimals, vsMetin; // %
        public int expBonus, yangBonus;
        public int str, vit, dex, intel;
    }

    public enum RefineResult { Success, FailDestroyed, FailDowngraded, NotEnoughYang, NotEnoughMaterial, MaxLevel, NotRefinable }

    /// <summary>
    /// Logika postavy hráče – bez závislosti na scéně (staty, EXP, inventář, vybavení, kovář).
    /// </summary>
    public class Character
    {
        public PlayerData data;
        public Inventory inv;
        public ComputedStats stats;
        public float hp, sp;

        // dočasné buffy (skilly)
        public float agilityTime, mobilityTime;   // v0.12 elixíry Hbitosti / Pohyblivosti
        public int agilityPct, mobilityPct;
        public float auraTime, berserkTime;
        public int auraBonus, berserkBonus;
        // šaman
        public float blessTime, reflectTime, dragonAidTime;
        public int blessBonus, reflectPct, dragonAidBonus;
        public bool IsShaman => data.job == DB.JobShaman;
        public bool IsNinja => data.job == DB.JobNinja;
        public bool IsSura => data.job == DB.JobSura;
        // ninja
        public float stealthTime;
        // sura
        public float bladeTime, fearTime, armorTime;
        public int bladeBonus, bladeSteal, fearPct, armorBonus;

        // obecné buffy pro druhé skupiny dovedností
        public enum BuffStat { Defense, Attack, MoveSpeed, DamageReduce }
        public class Buff { public SkillId skill; public BuffStat stat; public int value; public float time; }
        public readonly List<Buff> buffs = new List<Buff>();

        public void AddBuff(SkillId skill, BuffStat stat, int value, float time)
        {
            buffs.RemoveAll(b => b.skill == skill);
            buffs.Add(new Buff { skill = skill, stat = stat, value = value, time = time });
            Changed();
        }

        /// <summary>v0.27.0 (E6): právě působící jídlo, nebo null.</summary>
        public Cooking.Meal Food => data.foodTime > 0 ? Cooking.Get(data.food) : null;

        /// <summary>Sní jídlo: nahradí předchozí (působí jen jedno), bonusy hned.</summary>
        bool Eat(InvEntry e, Cooking.Meal m)
        {
            var old = Food;
            data.food = m.id; data.foodTime = m.minutes * 60f;
            inv.RemoveEntry(e, 1);
            Msg(Loc.T(m.name) + ": " + Cooking.Effects(m) + (old != null && old != m ? Loc.T(" Předchozí jídlo přestalo působit.") : ""), new Color(0.7f, 1f, 0.7f));
            Recompute();
            Changed();
            return true;
        }

        int BuffSum(BuffStat st) { int v = 0; foreach (var b in buffs) if (b.stat == st) v += b.value; return v; }

        public event Action<string, Color> OnMessage;
        public event Action OnLevelUp;
        public event Action OnChanged;

        static readonly System.Random rng = new System.Random();

        public Character(PlayerData d)
        {
            data = d;
            data.Sanitize();
            inv = new Inventory(d);
            Recompute();
            hp = d.hp < 0 ? stats.maxHP : Mathf.Min(d.hp, stats.maxHP);
            sp = d.sp < 0 ? stats.maxSP : Mathf.Min(d.sp, stats.maxSP);
            if (hp <= 0) hp = stats.maxHP;
        }

        public void Msg(string s, Color c) => OnMessage?.Invoke(s, c);
        public void Msg(string s) => OnMessage?.Invoke(s, Color.white);
        public void Changed() { Recompute(); OnChanged?.Invoke(); }

        public void Recompute()
        {
            var s = new ComputedStats();
            var bon = new Dictionary<BonusType, int>();
            void Add(BonusType t, int v) { if (t == BonusType.None) return; bon.TryGetValue(t, out int o); bon[t] = o + v; }

            int wMin = 0, wMax = 0, armorDef = 0, weaponSpeed = 100;   // rychlost útoku určuje druh zbraně (ItemDef.KindAttackSpeed)
            foreach (var e in data.equipment)
            {
                if (e == null || e.Def == null) continue;
                var d = e.Def;
                if (d.type == ItemType.Weapon) { wMin += e.AtkMin; wMax += e.AtkMax; weaponSpeed = d.AttackSpeed; }
                if (d.def > 0) armorDef += e.DefValue;
                if (d.baseBonus != BonusType.None) Add(d.baseBonus, e.BaseBonusValue);
                foreach (var b in e.bonuses) Add(b.type, b.value);
                if (e.gems != null) foreach (var g in e.gems) { var gd = DB.Item(g); if (gd != null) Add(gd.baseBonus, gd.baseBonusValue); }
            }
            int G(BonusType t) => bon.TryGetValue(t, out int v) ? v : 0;

            s.str = data.str + G(BonusType.STR);
            s.vit = data.vit + G(BonusType.VIT);
            s.dex = data.dex + G(BonusType.DEX);
            s.intel = data.intel + G(BonusType.INT);
            int lvl = data.level;

            int statAtk;
            switch (data.job)
            {
                case DB.JobShaman: // méně HP, víc SP, magický útok z INT
                    s.maxHP = 500 + 35 * (lvl - 1) + 40 * s.vit;
                    s.maxSP = 300 + 8 * (lvl - 1) + 22 * s.intel;
                    statAtk = 2 * s.intel;
                    break;
                case DB.JobNinja: // útok z obratnosti (a síly), vyšší kritické zásahy
                    s.maxHP = 550 + 37 * (lvl - 1) + 40 * s.vit;
                    s.maxSP = 250 + 6 * (lvl - 1) + 20 * s.intel;
                    statAtk = s.str + s.dex + s.dex / 2;
                    break;
                case DB.JobSura: // bojový mág: útok ze síly i inteligence
                    s.maxHP = 580 + 38 * (lvl - 1) + 40 * s.vit;
                    s.maxSP = 250 + 7 * (lvl - 1) + 21 * s.intel;
                    statAtk = s.str + s.intel;
                    break;
                default:
                    s.maxHP = 600 + 40 * (lvl - 1) + 40 * s.vit;
                    s.maxSP = 200 + 5 * (lvl - 1) + 20 * s.intel;
                    statAtk = 2 * s.str;
                    break;
            }
            s.maxHP += G(BonusType.MaxHP);
            s.maxSP += G(BonusType.MaxSP);
            int baseAtk = 2 * lvl + statAtk + G(BonusType.AttackValue);
            if (auraTime > 0) baseAtk += auraBonus;
            if (bladeTime > 0) baseAtk += bladeBonus;
            baseAtk += BuffSum(BuffStat.Attack);
            s.atkMin = baseAtk + wMin;
            s.atkMax = baseAtk + wMax;
            s.def = lvl + Mathf.RoundToInt(0.8f * s.vit) + armorDef + G(BonusType.Defense) + (blessTime > 0 ? blessBonus : 0) + (armorTime > 0 ? armorBonus : 0) + BuffSum(BuffStat.Defense);
            s.attackSpeed = weaponSpeed + (IsNinja ? 10 : 0) + s.dex / 3 + G(BonusType.AttackSpeed) + (berserkTime > 0 ? berserkBonus : 0) + (agilityTime > 0 ? agilityPct : 0);
            s.moveSpeed = 100 + G(BonusType.MoveSpeed) + BuffSum(BuffStat.MoveSpeed) + (berserkTime > 0 ? berserkBonus / 2 : 0) + (mobilityTime > 0 ? mobilityPct : 0);
            s.crit = Mathf.Min(70, s.dex / (IsNinja ? 4 : 6) + G(BonusType.CritChance) + (dragonAidTime > 0 ? dragonAidBonus : 0));
            s.pierce = Mathf.Min(70, G(BonusType.PierceChance));
            s.hpRegen = G(BonusType.HPRegen);
            s.vsAnimals = G(BonusType.StrongVsAnimals);
            s.vsMetin = G(BonusType.StrongVsMetin);
            s.expBonus = G(BonusType.ExpBonus);
            var meal = Food;   // v0.27.0 (E6)
            if (meal != null) { s.expBonus += meal.exp; s.hpRegen += meal.regen / 10; }
            s.yangBonus = G(BonusType.YangDrop);
            stats = s;
            hp = Mathf.Min(hp, s.maxHP);
            sp = Mathf.Min(sp, s.maxSP);
        }

        public void Tick(float dt, bool inCombat)
        {
            bool changed = false;
            if (auraTime > 0) { auraTime -= dt; if (auraTime <= 0) { changed = true; Msg(Loc.T("Záře čepele vyprchala.")); } }
            if (berserkTime > 0) { berserkTime -= dt; if (berserkTime <= 0) { changed = true; Msg(Loc.T("Berserk skončil.")); } }
            if (blessTime > 0) { blessTime -= dt; if (blessTime <= 0) { changed = true; Msg(Loc.T("Požehnání vyprchalo.")); } }
            if (reflectTime > 0) { reflectTime -= dt; if (reflectTime <= 0) Msg(Loc.T("Odraz vyprchal.")); }
            if (dragonAidTime > 0) { dragonAidTime -= dt; if (dragonAidTime <= 0) { changed = true; Msg(Loc.T("Bystré oko vyprchalo.")); } }
            if (stealthTime > 0) { stealthTime -= dt; if (stealthTime <= 0) Msg(Loc.T("Kamufláž skončila.")); }
            if (bladeTime > 0) { bladeTime -= dt; if (bladeTime <= 0) { changed = true; Msg(Loc.T("Pijavá čepel vyprchala.")); } }
            if (fearTime > 0) { fearTime -= dt; if (fearTime <= 0) Msg(Loc.T("Strach vyprchal.")); }
            if (agilityTime > 0) { agilityTime -= dt; if (agilityTime <= 0) { changed = true; Msg(Loc.T("Elixír Hbitosti vyprchal.")); } }
            if (mobilityTime > 0) { mobilityTime -= dt; if (mobilityTime <= 0) { changed = true; Msg(Loc.T("Elixír Pohyblivosti vyprchal.")); } }
            if (armorTime > 0) { armorTime -= dt; if (armorTime <= 0) { changed = true; Msg(Loc.T("Runový krunýř vyprchal.")); } }
            if (data.foodTime > 0) { data.foodTime -= dt; if (data.foodTime <= 0) { var m = Cooking.Get(data.food); data.food = ""; data.foodTime = 0; changed = true; if (m != null) Msg(Loc.T(m.name) + Loc.T(" přestalo působit.")); } }
            for (int i = buffs.Count - 1; i >= 0; i--)
            {
                buffs[i].time -= dt;
                if (buffs[i].time <= 0) { Msg(DB.Skills[(int)buffs[i].skill].name + " vyprchalo."); buffs.RemoveAt(i); changed = true; }
            }
            if (changed) Changed();
            if (hp > 0)
            {
                float regenMul = inCombat ? 0.15f : 1f;
                hp = Mathf.Min(stats.maxHP, hp + stats.maxHP * (0.01f + stats.hpRegen * 0.001f) * dt * regenMul);
                var fm = Food;
                sp = Mathf.Min(stats.maxSP, sp + stats.maxSP * 0.008f * dt * regenMul * (fm != null ? 1f + fm.regen / 100f : 1f));
            }
        }

        // ---------- EXP a levely ----------
        public long ExpNeeded => DB.ExpToNext(data.level);

        public static float ExpLevelFactor(int playerLevel, int mobLevel)
        {
            int d = mobLevel - playerLevel;
            if (d >= 10) return 1.2f;
            if (d >= 5) return 1.1f + (d - 5) * 0.02f;
            if (d >= 0) return 1f + d * 0.02f;
            if (d >= -5) return 1f + d * 0.016f;      // -5 => 92%
            if (d >= -10) return 0.92f - (-d - 5) * 0.084f; // -10 => 50%
            if (d >= -15) return 0.5f - (-d - 10) * 0.098f; // -15 => 1%
            return 0.01f;
        }

        /// <summary>v0.21.0 (K8): EXP získaná od spuštění hry (EXP za hodinu v okně postavy).</summary>
        public static long SessionExp;
        public static float SessionStart = -1f;

        public void AddExp(long amount)
        {
            if (amount <= 0 || data.level >= DB.MaxLevel) return;
            bool leveled = false;
            amount = amount * (100 + stats.expBonus) / 100;
            data.exp += amount;
            data.stExpTotal += amount; SessionExp += amount;   // v0.21.0 (K8)
            Msg(Loc.T("Získal jsi ") + amount + Loc.T(" zkušeností."), new Color(0.7f, 0.9f, 1f));
            while (true)
            {
                long need = ExpNeeded;
                // statusové body za kuličky 1–3
                int balls = (int)Mathf.Min(3, data.exp * 4 / Mathf.Max(1, need));
                while (data.expBallsGiven < balls)
                {
                    data.expBallsGiven++;
                    data.statPoints++;
                    Msg(Loc.T("Získal jsi statusový bod."), new Color(1f, 0.9f, 0.5f));
                    Sfx.Play(SfxId.ExpQuarter, 0.8f);   // naplnila se další čtvrtina EXP lišty
                }
                if (data.exp < need || data.level >= DB.MaxLevel) break;
                data.exp -= need;
                data.level++;
                data.expBallsGiven = 0;
                if (data.level >= 5) data.skillPoints++;
                if (data.level == 5 && data.skillGroup == 0) Msg(Loc.T("Dosáhl jsi levelu 5! Zajdi za Mistrem dovedností ve vesnici a vyber si cestu dovedností."), new Color(1f, 0.85f, 0.3f));
                Recompute();
                hp = stats.maxHP;
                sp = stats.maxSP;
                Msg(Loc.T("Postoupil jsi na level ") + data.level + "!", new Color(1f, 0.85f, 0.2f));
                OnLevelUp?.Invoke();
                leveled = true;
            }
            // samotná EXP nemění vzhled ani statistiky – OnChanged (přepočet vzhledu, odeslání stavu) jen při novém levelu
            if (leveled) OnChanged?.Invoke();
        }

        public const float ReviveLossChance = 0.4f, ReviveLossMin = 0.10f, ReviveLossMax = 0.15f;

        /// <summary>v0.19.0: oživení na místě. S šancí 40 % zmizí 10–15 % jedné EXP kuličky (čtvrtina levelu),
        /// ale jen z té, která se právě plní – nikdy pod její začátek. roll = 0..1 (testy ho dávají napevno).</summary>
        public long ReviveHerePenalty(float roll)
        {
            if (roll >= ReviveLossChance) return 0;
            long quarter = ExpNeeded / 4;
            if (quarter <= 0) return 0;
            long start = data.exp / quarter * quarter;
            float pct = Mathf.Lerp(ReviveLossMin, ReviveLossMax, roll / ReviveLossChance);
            long loss = Math.Min((long)(quarter * pct), data.exp - start);
            if (loss <= 0) return 0;
            data.exp -= loss;
            Msg(Loc.T("Oživení zde tě stálo ") + loss.ToString("N0") + Loc.T(" zkušeností."), new Color(1f, 0.5f, 0.5f));
            OnChanged?.Invoke();
            return loss;
        }

        public bool AddStat(int which)
        {
            if (data.statPoints <= 0) return false;
            switch (which)
            {
                case 0: if (data.str >= DB.MaxStat) return false; data.str++; break;
                case 1: if (data.vit >= DB.MaxStat) return false; data.vit++; break;
                case 2: if (data.dex >= DB.MaxStat) return false; data.dex++; break;
                case 3: if (data.intel >= DB.MaxStat) return false; data.intel++; break;
            }
            data.statPoints--;
            Changed();
            return true;
        }

        /// <summary>Má smysl ukazovat volné body dovedností? (všechny dovednosti cesty už mají 10 → ne)</summary>
        public bool SkillPointsUsable
        {
            get
            {
                if (data.skillPoints <= 0 || data.level < 5) return false;
                if (data.skillGroup == 0) return true;   // ještě nemá cestu – body čekají
                foreach (int s in DB.SkillsOf(data.job, data.skillGroup)) if (data.skillLevels[s] < DB.SkillBasicMax) return true;
                return false;
            }
        }

        /// <summary>Má smysl ukazovat volné statusové body? (všechny staty na maximu → ne)</summary>
        public bool StatPointsUsable => data.statPoints > 0 && (data.vit < DB.MaxStat || data.str < DB.MaxStat || data.dex < DB.MaxStat || data.intel < DB.MaxStat);

        public bool AddSkill(int which)
        {
            if (data.skillPoints <= 0 || data.level < 5) return false;
            if (data.skillLevels[which] >= DB.SkillBasicMax) return false;   // body dovedností jen do úrovně 10, dál knihy (S), drahokamy (G) a Knihy mistrovství (P)
            if (!DB.SkillOf((SkillId)which, data.job, data.skillGroup)) return false;
            data.skillLevels[which]++;
            data.skillPoints--;
            Changed();
            return true;
        }

        /// <summary>Kniha nebo drahokam čekající na výběr dovednosti (okno v GameUI); null = nic.</summary>
        public string chooseSkillItem;

        /// <summary>Může se dovednost zvýšit tímto předmětem? (kniha: S1–S5, drahokam: G1–G5, Kniha mistrovství: P1–P5 od G5)</summary>
        public bool CanTrainSkill(int which, string itemId) =>
            DB.SkillOf((SkillId)which, data.job, data.skillGroup) && DB.SkillUpgradeItem(data.skillLevels[which]) == itemId;

        /// <summary>Zvýší dovednost knihou/drahokamem a předmět spotřebuje.</summary>
        public bool TrainSkill(int which, string itemId)
        {
            if (!CanTrainSkill(which, itemId)) return false;
            var e = FindItem(itemId);
            if (e == null) { Msg(Loc.T("Nemáš tento předmět.")); return false; }
            inv.RemoveEntry(e, 1);
            data.skillLevels[which]++;
            int lv = data.skillLevels[which];
            Msg(DB.Skills[which].name + ": " + Loc.T("nová úroveň ") + DB.SkillTierLabel(lv) + (lv == DB.SkillMax ? Loc.T(" (maximum)") : ""), new Color(1f, 0.85f, 0.4f));
            if (FindItem(itemId) == null || DB.SkillsOf(data.job, data.skillGroup).All(s => !CanTrainSkill(s, itemId))) chooseSkillItem = null;
            Recompute();
            Changed();
            return true;
        }

        /// <summary>Síla dovednosti pro účinky (DB.SkillPower).</summary>
        public float SkillPower(SkillId s) => DB.SkillPower(data.skillLevels[(int)s]);

        /// <summary>Stat vybavení pro škálování buffů.</summary>
        public int EquipStat(ScaleStat st)
        {
            int v = 0;
            foreach (var e in data.equipment)
            {
                if (e == null || e.Def == null) continue;
                if (st == ScaleStat.Weapon && e.Def.type == ItemType.Weapon) v += e.AtkMin;
                else if (st == ScaleStat.Defense && e.Def.def > 0) v += e.DefValue;
            }
            return v;
        }

        /// <summary>Hodnota buffu, který roste s postavou:
        /// základ + (level × 0,5 + stat vybavení × 0,25) × multiplikátor dovednosti. Neškálované vrátí základ.</summary>
        public int SkillScaled(SkillId s, float baseValueF)
        {
            int baseValue = Mathf.RoundToInt(baseValueF);
            var d = DB.Skills[(int)s];
            if (!d.scaling || d.scaleMul <= 0f) return baseValue;
            return baseValue + Mathf.RoundToInt((data.level * 0.5f + EquipStat(d.scaleStat) * 0.25f) * d.scaleMul);
        }

        /// <summary>Cena změny cesty dovedností u Stařenky.</summary>
        public long SkillGroupChangeCost => 5000L * data.level;

        /// <summary>Změna cesty dovedností: vrátí body ze staré skupiny, vynuluje její dovednosti a vyčistí rychlé sloty.</summary>
        public bool ChangeSkillGroup(int newGroup)
        {
            if (data.skillGroup == 0 || newGroup == data.skillGroup || newGroup < 1 || newGroup > 2) return false;
            long cost = SkillGroupChangeCost;
            if (data.yang < cost) { Msg(Loc.T("Nemáš dost lun") + " (" + Loc.Money(cost) + ")."); return false; }
            data.yang -= cost;
            int refund = 0, books = 0, gems = 0, masters = 0;
            foreach (int s in DB.SkillsOf(data.job, data.skillGroup))
            {
                int lv = data.skillLevels[s];
                refund += Mathf.Min(lv, DB.SkillBasicMax);
                books += Mathf.Clamp(lv - DB.SkillBasicMax, 0, DB.SkillSMax - DB.SkillBasicMax);
                gems += Mathf.Clamp(lv - DB.SkillSMax, 0, DB.SkillGMax - DB.SkillSMax);
                masters += Mathf.Clamp(lv - DB.SkillGMax, 0, DB.SkillLegacyMax - DB.SkillGMax);
                data.skillLevels[s] = 0;
            }
            data.skillPoints += refund;
            // knihy a drahokamy použité na tiery S a G se vrátí; co se nevejde do inventáře, jde do skladu
            bool toStorage = false;
            foreach (var (id, n) in new[] { ("skill_book", books), ("precious_gem", gems), ("master_book", masters) })
            {
                if (n <= 0) continue;
                var it = new ItemInstance { id = id, count = n };
                if (!inv.Add(it) && it.count > 0)
                {
                    new Inventory(() => SaveSystem.Storage.items, DB.StoragePages).Add(it);
                    SaveSystem.SaveStorage();
                    toStorage = true;
                }
            }
            if (books + gems + masters > 0) Msg(Loc.T("Vráceno knih dovedností: ") + books + Loc.T(", Cenných drahokamů: ") + gems
                + (masters > 0 ? Loc.T(", Knih mistrovství: ") + masters : "") + (toStorage ? Loc.T(" (část je ve skladu)") : "") + ".", new Color(1f, 0.85f, 0.4f));
            for (int i = 0; i < data.hotbar.Length; i++)
                if (data.hotbar[i] != null && data.hotbar[i].kind == 1) data.hotbar[i] = null;
            buffs.Clear();
            data.skillGroup = newGroup;
            Recompute();
            Msg(Loc.T("Tvá nová cesta: ") + DB.GroupName(data.job, newGroup) + Loc.T(". Vráceno ") + refund + Loc.T(" bodů dovedností."), new Color(1f, 0.85f, 0.4f));
            Changed();
            return true;
        }

        // ---------- Vybavení ----------
        public bool CanEquip(ItemInstance it, out string reason)
        {
            reason = null;
            var d = it.Def;
            if (d == null || !d.IsEquip) { reason = Loc.T("Tento předmět nelze nasadit."); return false; }
            if (d.level > data.level) { reason = Loc.T("Potřebuješ level ") + d.level + "."; return false; }
            if (!d.AllowsJob(data.job)) { reason = Loc.T("Tento předmět nemůže používat povolání ") + DB.JobName(data.job) + "."; return false; }
            return true;
        }

        public bool Equip(InvEntry e)
        {
            if (!CanEquip(e.item, out string why)) { Msg(why, new Color(1f, 0.5f, 0.4f)); return false; }
            int slot = (int)e.item.Def.Slot;
            var old = data.equipment[slot];
            int invSlot = e.slot;
            data.inventory.Remove(e);
            data.equipment[slot] = e.item;
            if (old != null)
            {
                int h = old.Def.height;
                if (inv.CanPlace(invSlot, h)) data.inventory.Add(new InvEntry { slot = invSlot, item = old });
                else if (!inv.Add(old))
                {
                    // vrátit zpět
                    data.equipment[slot] = old;
                    data.inventory.Add(e);
                    Msg(Loc.T("V inventáři není místo."), new Color(1f, 0.5f, 0.4f));
                    return false;
                }
            }
            Changed();
            return true;
        }

        public bool Unequip(EquipSlot slot, int targetInvSlot = -1)
        {
            var it = data.equipment[(int)slot];
            if (it == null) return false;
            int h = it.Def.height;
            if (targetInvSlot >= 0 && inv.CanPlace(targetInvSlot, h))
                data.inventory.Add(new InvEntry { slot = targetInvSlot, item = it });
            else
            {
                int s = inv.FindFree(h);
                if (s < 0) { Msg(Loc.T("V inventáři není místo."), new Color(1f, 0.5f, 0.4f)); return false; }
                data.inventory.Add(new InvEntry { slot = s, item = it });
            }
            data.equipment[(int)slot] = null;
            Changed();
            return true;
        }

        // ---------- Použití předmětu ----------
        /// <summary>Vrací true, pokud byl předmět spotřebován. Teleport řeší volající (vrací useTown).</summary>
        public bool Use(InvEntry e, out bool townScroll)
        {
            townScroll = false;
            var d = e.item.Def;
            var meal = Cooking.Get(d.id);
            if (meal != null) return Eat(e, meal);
            switch (d.type)
            {
                case ItemType.Potion:
                    if (d.elixir > 0)
                    {
                        if (data.level < d.level) { Msg(Loc.T("Potřebuješ level ") + d.level + "."); return false; }
                        if (d.elixir == 1) { agilityPct = d.elixirPct; agilityTime = d.elixirTime; }
                        else { mobilityPct = d.elixirPct; mobilityTime = d.elixirTime; }
                        Msg(d.name + ": " + d.desc, new Color(0.7f, 1f, 0.7f));
                        inv.RemoveEntry(e, 1);
                        Recompute();
                        Changed();
                        return true;
                    }
                    if (d.healHP > 0 && hp >= stats.maxHP && d.healSP == 0) { Msg(Loc.T("Máš plné HP.")); return false; }
                    if (d.healSP > 0 && sp >= stats.maxSP && d.healHP == 0) { Msg(Loc.T("Máš plné SP.")); return false; }
                    hp = Mathf.Min(stats.maxHP, hp + d.healHP);
                    sp = Mathf.Min(stats.maxSP, sp + d.healSP);
                    data.stPotions++;
                    inv.RemoveEntry(e, 1);
                    OnChanged?.Invoke();
                    return true;
                case ItemType.Gem:
                    return MergeGem(e);
                case ItemType.Book:
                    // kniha (tier S) i Cenný drahokam (tier G): hráč si v okně vybere dovednost, předmět se spotřebuje až pak (TrainSkill)
                    if (data.level < 5 || data.skillGroup == 0) { Msg(Loc.T("Nejdřív si u Mistra dovedností vyber cestu dovedností.")); return false; }
                    chooseSkillItem = d.id;
                    return false;
                case ItemType.Scroll:
                    if (d.id == "town_scroll")
                    {
                        inv.RemoveEntry(e, 1);
                        townScroll = true;
                        OnChanged?.Invoke();
                        return true;
                    }
                    Msg(Loc.T("Přetáhni tento předmět na vybavení v inventáři."));
                    return false;
                default:
                    if (d.IsEquip) return Equip(e);
                    return false;
            }
        }

        public InvEntry FindItem(string id)
        {
            foreach (var e in data.inventory) if (e.item.id == id) return e;
            return null;
        }

        /// <summary>v0.25.0 (E5): Runa zaostření čeká na výběr bonusu (okno v GameUI).</summary>
        public InvEntry focusScroll; public ItemInstance focusTarget;

        /// <summary>Runa zaostření: přehodí vybraný bonus.</summary>
        public bool FocusReroll(int index)
        {
            var scroll = focusScroll; var target = focusTarget;
            focusScroll = null; focusTarget = null;
            if (scroll == null || target == null || !data.inventory.Contains(scroll) || scroll.item.id != "focus_rune") return false;
            if (!target.RerollBonus(rng, index)) return false;
            inv.RemoveEntry(scroll, 1);
            Msg(Loc.T("Bonus předmětu ") + target.DisplayName + Loc.T(" se změnil: ") + DB.BonusText(target.bonuses[index]), new Color(1f, 0.85f, 0.35f));
            Changed();
            return true;
        }

        /// <summary>Runa změny / Runa síly přetažený na vybavení.</summary>
        public bool ApplyScrollTo(InvEntry scroll, ItemInstance target)
        {
            var sd = scroll.item.Def;
            var td = target.Def;
            if (td == null || !td.IsEquip) return false;
            if (sd.type == ItemType.Gem) return InsertGem(scroll, target);
            if (sd.id == "enchant_item")
            {
                int n = Mathf.Max(1, target.bonuses.Count);
                target.RollBonuses(rng, n);
                inv.RemoveEntry(scroll, 1);
                Msg(Loc.T("Bonusy předmětu ") + target.DisplayName + Loc.T(" byly změněny."), new Color(0.8f, 0.6f, 1f));
                Changed();
                return true;
            }
            if (sd.id == "focus_rune")
            {
                if (target.bonuses.Count == 0) { Msg(Loc.T("Předmět nemá žádný bonus – nejdřív použij Runu síly.")); return false; }
                focusScroll = scroll; focusTarget = target;   // výběr bonusu v okně (GameUI)
                return true;
            }
            if (sd.id == "ancient_rune")
            {
                if (target.bonuses.Count < ItemInstance.MaxBonuses) { Msg(Loc.T("Prastará runa přidá 6. bonus – předmět musí mít nejdřív 5 bonusů.")); return false; }
                if (!target.AddRandomBonus(rng, ItemInstance.MaxBonusesAncient)) { Msg(Loc.T("Tento předmět už nemůže mít více bonusů.")); return false; }
                inv.RemoveEntry(scroll, 1);
                Msg(Loc.T("Prastará runa vzplála – předmět ") + target.DisplayName + Loc.T(" získal 6. bonus!"), new Color(1f, 0.45f, 0.85f));
                Changed();
                return true;
            }
            if (sd.id == "reinforce_item")
            {
                if (!target.AddRandomBonus(rng)) { Msg(Loc.T("Tento předmět už nemůže mít více bonusů.")); return false; }
                inv.RemoveEntry(scroll, 1);
                Msg(Loc.T("Předmět ") + target.DisplayName + Loc.T(" získal nový bonus."), new Color(0.5f, 1f, 0.7f));
                Changed();
                return true;
            }
            return false;
        }

        // ---------- v0.26.0 (E4): drahokamy ----------
        public bool InsertGem(InvEntry gem, ItemInstance target)
        {
            var td = target.Def;
            if (td.Sockets == 0) { Msg(Loc.T("Drahokam jde vsadit jen do zbraně nebo zbroje.")); return false; }
            if (target.gems == null) target.gems = new List<string>();
            if (target.gems.Count >= td.Sockets) { Msg(Loc.T("Všechny otvory předmětu jsou plné.")); return false; }
            target.gems.Add(gem.item.id);
            string gn = gem.item.Def.name;
            inv.RemoveEntry(gem, 1);
            Msg(gn + Loc.T(" vsazen do předmětu ") + target.DisplayName + ".", new Color(0.55f, 0.9f, 1f));
            Changed();
            return true;
        }

        /// <summary>Tři stejné drahokamy → jeden o stupeň vyšší.</summary>
        public bool MergeGem(InvEntry e)
        {
            string id = e.item.id;
            int t = DB.GemTier(id);
            if (t <= 0) return false;
            if (t >= DB.GemTiers) { Msg(Loc.T("Drahokam má nejvyšší stupeň. Přetáhni ho na zbraň nebo zbroj.")); return false; }
            if (inv.Count(id) < 3) { Msg(Loc.T("Na sloučení potřebuješ 3 stejné drahokamy. Vsadíš ho přetažením na zbraň nebo zbroj.")); return false; }
            string up = id.Substring(0, id.Length - 1) + (t + 1);
            inv.Remove(id, 3);
            if (!inv.Add(new ItemInstance(up))) { inv.Add(new ItemInstance(id, 3)); Msg(Loc.T("Inventář je plný.")); return false; }
            Msg(Loc.T("Sloučeno: 3× ") + DB.Item(id).name + " → " + DB.Item(up).name, new Color(0.55f, 0.9f, 1f));
            Changed();
            return true;
        }

        // ---------- Kovář ----------
        public RefineResult Refine(ItemInstance item, bool useBlessing)
        {
            var d = item.Def;
            if (d == null || !d.IsEquip) return RefineResult.NotRefinable;
            if (item.plus >= DB.MaxPlus) return RefineResult.MaxLevel;
            int cost = DB.RefineCost(d, item.plus);
            if (data.yang < cost) return RefineResult.NotEnoughYang;
            string mat = DB.RefineMaterial(d);
            int matCount = DB.RefineMaterialCount(item.plus);
            if (matCount > 0 && inv.Count(mat) < matCount) return RefineResult.NotEnoughMaterial;
            bool hasBless = useBlessing && inv.Count("blessing_scroll") > 0;

            data.yang -= cost;
            if (matCount > 0) inv.Remove(mat, matCount);
            if (hasBless) inv.Remove("blessing_scroll", 1);

            int chance = DB.RefineChance[item.plus];
            if (rng.Next(100) < chance)
            {
                item.plus++;
                data.stRefineOk++; if (item.plus > data.stBestPlus) data.stBestPlus = item.plus;
                Changed();
                return RefineResult.Success;
            }
            data.stRefineFail++;
            if (hasBless || Legend.Bound(item))   // v0.28.0 (H3): legendární zbraň se nikdy nerozpadne
            {
                if (item.plus > 0) item.plus--;
                Changed();
                return RefineResult.FailDowngraded;
            }
            // zničení – odstranit z inventáře/vybavení
            for (int i = 0; i < data.equipment.Length; i++) if (data.equipment[i] == item) data.equipment[i] = null;
            data.inventory.RemoveAll(en => en.item == item);
            Changed();
            return RefineResult.FailDestroyed;
        }

        // ---------- Souboj ----------
        public int RollAttack()
        {
            return rng.Next(stats.atkMin, stats.atkMax + 1);
        }

        public static int ComputeDamage(int attack, int defense, bool pierce, float mul)
        {
            float raw = pierce ? attack : Mathf.Max(attack * 0.1f, attack - defense);
            raw *= mul * (0.95f + (float)rng.NextDouble() * 0.1f);
            return Mathf.Max(1, Mathf.RoundToInt(raw));
        }

        /// <summary>Spočítá damage hráče proti monstru (vrací damage a zda byl kritický).</summary>
        public int DamageVs(MobDef mob, float skillMul, out bool crit)
        {
            int atk = RollAttack();
            bool pierce = rng.Next(100) < stats.pierce;
            crit = rng.Next(100) < stats.crit;
            float mul = skillMul;
            if (mob.isAnimal) mul *= 1f + stats.vsAnimals / 100f;
            if (mob.isMetin) mul *= 1f + stats.vsMetin / 100f;
            int dmg = ComputeDamage(atk, mob.def, pierce, mul);
            if (crit) { dmg *= 2; data.stCrits++; }
            if (dmg > data.stBestHit) data.stBestHit = dmg;   // v0.21.0 (K8)
            return dmg;
        }

        /// <summary>v0.27.0: zranění, které by útok způsobil (bez náhody nad rámec ComputeDamage a bez odečtu HP) – pro testy.</summary>
        public int TakeHitPreview(int mobAttack)
        {
            float reduce = (fearTime > 0 ? fearPct : 0) + BuffSum(BuffStat.DamageReduce) + (Food?.resist ?? 0);
            var st = UnityEngine.Random.state; UnityEngine.Random.InitState(7);
            int dmg = ComputeDamage(mobAttack, stats.def, false, Mathf.Max(0.4f, 1f - reduce / 100f));
            UnityEngine.Random.state = st;
            return dmg;
        }

        public int TakeHit(int mobAttack)
        {
            float reduce = (fearTime > 0 ? fearPct : 0) + BuffSum(BuffStat.DamageReduce) + (Food?.resist ?? 0);
            int dmg = ComputeDamage(mobAttack, stats.def, false, Mathf.Max(0.4f, 1f - reduce / 100f));
            hp -= dmg;
            if (hp < 0) hp = 0;
            return dmg;
        }

        public int SkillSP(SkillId s)
        {
            var d = DB.Skills[(int)s];
            return d.spBase + Mathf.RoundToInt(d.spPerLevel * DB.SkillOldScale(data.skillLevels[(int)s]));   // v0.12: cena many jako dřív na koncích tierů
        }

        public void SaveVitalsToData()
        {
            data.hp = Mathf.RoundToInt(hp);
            data.sp = Mathf.RoundToInt(sp);
        }

        public static System.Random Rng => rng;
    }
}
