using System;
using System.Collections.Generic;
using UnityEngine;

namespace M2
{
    public enum ItemType { Weapon, Armor, Helmet, Shield, Shoes, Bracelet, Necklace, Earrings, Potion, Material, Scroll, Book, Etc, Gem }

    public enum EquipSlot { Weapon = 0, Armor, Helmet, Shield, Shoes, Bracelet, Necklace, Earrings, Count }

    public enum BonusType
    {
        None, MaxHP, MaxSP, STR, DEX, VIT, INT, AttackSpeed, MoveSpeed, CritChance, PierceChance,
        AttackValue, Defense, HPRegen, StrongVsAnimals, StrongVsMetin, ExpBonus, YangDrop
    }

    public enum ModelKind { Dog, Wolf, Boar, Bear, Tiger, Soldier, Ape, Metin, Horse, Golem, TempleBoss, Treant, Sporeling, Ghost, Wisp, ForestBoss }

    public enum IconShape { Sword, Armor, Helmet, Shield, Shoes, Ring, Necklace, Earring, Potion, Claw, Scroll, Book, Gem, Coin, Fan, Bell, Dagger, Bow, Tusk, Gall, Ore, Rune }

    [Serializable]
    public class ItemDef
    {
        public string id;
        public string name;
        public ItemType type;
        public int level;
        public int height = 1;           // velikost v inventáři (1–2 políčka na výšku; meče a luky 2, dýky, zbraně šamana a štíty 1)
        public int price;                // nákupní cena u obchodníka
        public int maxStack = 1;
        public int atkMin, atkMax;       // zbraně
        public int atkPerPlus;
        public int def;                  // zbroj/helma/štít/boty
        public int defPerPlus;
        public BonusType baseBonus;      // pevný bonus (šperky)
        public int baseBonusValue;
        public int baseBonusPerPlus;
        public int healHP, healSP;       // lektvary
        public int elixir, elixirPct;    // v0.12 elixíry: 1 = Hbitost (rychlost útoku %), 2 = Pohyblivost (rychlost pohybu %)
        public float elixirTime;         // jak dlouho elixír působí (s)
        public Color color = Color.white;
        public IconShape icon;
        public string desc = "";
        public int jobs;                 // bitová maska povolání (1 << job), 0 = všechna povolání
        public int weaponKind;           // 0 = meč, 1 = vějíř, 2 = zvonek, 3 = dýka, 4 = luk

        public bool AllowsJob(int job) => jobs == 0 || (jobs & (1 << job)) != 0;

        /// <summary>Základní rychlost útoku (%) podle druhu zbraně; bez zbraně 100 %.</summary>
        public static int KindAttackSpeed(int kind)
        {
            switch (kind)
            {
                case 1: return 105;  // vějíř – lehký
                case 2: return 95;   // zvonek – těžší, zato silná kouzla
                case 3: return 125;  // dýky – nejrychlejší
                case 4: return 90;   // luk – natažení tětivy
                default: return 100; // meč
            }
        }
        public int atkSpeed;             // vlastní rychlost útoku (%), 0 = podle druhu zbraně
        public int AttackSpeed => atkSpeed > 0 ? atkSpeed : KindAttackSpeed(weaponKind);

        public bool IsEquip => type <= ItemType.Earrings;
        /// <summary>v0.26.0 (E4): otvory na drahokamy – zbraně a zbroj (helma, štít, boty) 1 / 2 / 3 podle levelu.</summary>
        public int Sockets => type <= ItemType.Shoes ? (level < 20 ? 1 : level < 40 ? 2 : 3) : 0;
        public bool Stackable => maxStack > 1;
        public int SellPrice => Mathf.Max(1, price / 5);

        public EquipSlot Slot
        {
            get
            {
                switch (type)
                {
                    case ItemType.Weapon: return EquipSlot.Weapon;
                    case ItemType.Armor: return EquipSlot.Armor;
                    case ItemType.Helmet: return EquipSlot.Helmet;
                    case ItemType.Shield: return EquipSlot.Shield;
                    case ItemType.Shoes: return EquipSlot.Shoes;
                    case ItemType.Bracelet: return EquipSlot.Bracelet;
                    case ItemType.Necklace: return EquipSlot.Necklace;
                    case ItemType.Earrings: return EquipSlot.Earrings;
                }
                return EquipSlot.Count;
            }
        }
    }

    [Serializable]
    public class DropEntry
    {
        public string itemId;
        public float chance;   // 0-1
        public int min = 1, max = 1;
        public DropEntry(string id, float c, int mn = 1, int mx = 1) { itemId = id; chance = c; min = mn; max = mx; }
    }

    public class MobDef
    {
        public string id;
        public string name;
        public int level;
        public int hp;
        public int atkMin, atkMax;
        public int def;
        public int exp;
        public float moveSpeed = 4.5f;
        public float attackRange = 2.0f;
        public float attackCooldown = 1.6f;
        public bool aggressive;
        public float aggroRange = 9f;
        public ModelKind model;
        public Color color = Color.gray;
        public float scale = 1f;
        public int yangMin, yangMax;
        public bool isBoss;
        public bool isMetin;
        public bool isAnimal = true;
        public bool ranged;             // lučištník – střílí šípy z dálky
        public bool elite;              // v0.20.0 (Q2): pojmenovaný elitní nepřítel pro úkol (silnější, vlastní doupě, obnova po 2 min)
        public bool dormant;            // v0.29.0 (L2): spící strom – vypadá jako obyčejný, probudí se, když hráč projde blízko
        public string summonId;         // boss: koho vyvolává
        public bool horns;              // vzhled: rohy (Bestiální)
        public bool orc;                // vzhled: ork (zelená kůže, kly, bez helmy) – Údolí orků
        public string[] metinSpawns;    // Metin: jaká monstra vyvolává
        public List<DropEntry> drops = new List<DropEntry>();
    }

    public enum SkillId
    {
        ThreeWayCut = 0, SwordSpin = 1, SwordAura = 2, Berserk = 3, Dash = 4,            // válečník – tělesný
        FlyingTalisman = 5, ShootingDragon = 6, DragonRoar = 7, Blessing = 8, Reflect = 9, DragonAid = 10, // šaman – dračí moc
        Ambush = 11, FastAttack = 12, RollingDagger = 13, Stealth = 14, PoisonCloud = 15,                  // ninja – atentátník
        FingerStrike = 16, DragonSwirl = 17, EnchantedBlade = 18, Fear = 19, EnchantedArmor = 20,          // sura – magické zbraně
        SpiritStrike = 21, Bash = 22, Stump = 23, StrongBody = 24, SwordStrike = 25,                       // válečník – mentální
        LightningThrow = 26, SummonLightning = 27, LightningClaw = 28, Cure = 29, Swiftness = 30, AttackUp = 31, // šaman – léčení
        RepetitiveShot = 32, ArrowShower = 33, FireArrow = 34, FeatherWalk = 35, PoisonArrow = 36,        // ninja – lukostřelec
        DarkStrike = 37, FlameStrike = 38, FlameSpirit = 39, DarkProtection = 40, DarkOrb = 41,           // sura – černá magie
        Count = 42
    }

    public class SkillDef
    {
        public SkillId id;
        public string name;
        public string desc;
        public int spBase, spPerLevel;
        public float cooldown;
        public Color color;
        public int fx;          // jak efekt vidí ostatní hráči: 0 úder, 1 střela, 2 kruh kolem, 3 buff, 4 šíp, 5 otočka
        /// <summary>Roste dovednost s postavou? Útočné dovednosti vždy (násobí útok, ve kterém je level i zbraň),
        /// buffy podle vzorce Character.SkillScaled, čisté efekty (procenta, neviditelnost) ne.</summary>
        public bool scaling;
        public float scaleMul;          // multiplikátor škálování (jen buffy se vzorcem)
        public ScaleStat scaleStat;     // který stat vybavení se do vzorce počítá
    }

    /// <summary>Stat vybavení pro škálování buffů: min. útok zbraně (vč. +), nebo součet obrany vybavení.</summary>
    public enum ScaleStat { None, Weapon, Defense }

    /// <summary>
    /// Všechna herní data na jednom místě. Čísla viz decisions.md.
    /// </summary>
    public static class DB
    {
        public static readonly Dictionary<string, ItemDef> Items = new Dictionary<string, ItemDef>();
        public static readonly Dictionary<string, MobDef> Mobs = new Dictionary<string, MobDef>();
        public static readonly SkillDef[] Skills = new SkillDef[(int)SkillId.Count];

        public const int JobWarrior = 0, JobShaman = 1, JobNinja = 2, JobSura = 3, JobCount = 4;
        public static readonly string[] JobNames = { Loc.T("Válečník"), Loc.T("Šaman"), Loc.T("Ninja"), Loc.T("Cromer") };
        /// <summary>Dvě skupiny dovedností každého povolání (jako v originále). Vybírá se na levelu 5 u Mistra dovedností.</summary>
        public static readonly string[][] GroupNames =
        {
            new[] { Loc.T("Cesta Čepele"), Loc.T("Cesta Ducha") },
            new[] { Loc.T("Cesta Plamene"), Loc.T("Cesta Bouře") },
            new[] { Loc.T("Cesta Stínu"), Loc.T("Cesta Šípu") },
            new[] { Loc.T("Cesta Run"), Loc.T("Cesta Popela") },
        };
        public static readonly string[][] GroupInfo =
        {
            new[] { Loc.T("Útočné sečné dovednosti a buffy na útok."), Loc.T("Obranný bojovník: údery duchem, dupnutí a silné tělo.") },
            new[] { Loc.T("Ohniví draci a ochranné buffy."), Loc.T("Blesky, léčení a zrychlení.") },
            new[] { Loc.T("Dýky, kamufláž a jed – boj zblízka."), Loc.T("Luk a šípy – boj z dálky (potřebuješ luk).") },
            new[] { Loc.T("Meč posílený magií, strach, brnění."), Loc.T("Čistá temná a ohnivá magie z dálky.") },
        };
        static readonly int[][][] groupSkills =
        {
            new[] { new[] { 0, 1, 2, 3, 4 }, new[] { 21, 22, 23, 24, 25 } },
            new[] { new[] { 5, 6, 7, 8, 9, 10 }, new[] { 26, 27, 28, 29, 30, 31 } },
            new[] { new[] { 11, 12, 13, 14, 15 }, new[] { 32, 33, 34, 35, 36 } },
            new[] { new[] { 16, 17, 18, 19, 20 }, new[] { 37, 38, 39, 40, 41 } },
        };
        static readonly int[] none = new int[0];
        /// <summary>Dovednosti skupiny (group 1 nebo 2; 0 = ještě nevybráno → prázdné).</summary>
        public static int[] SkillsOf(int job, int group) => group < 1 || group > 2 ? none : groupSkills[Mathf.Clamp(job, 0, JobCount - 1)][group - 1];
        public static bool SkillOf(SkillId s, int job, int group) => System.Array.IndexOf(SkillsOf(job, group), (int)s) >= 0;
        public static string GroupName(int job, int group) => group < 1 || group > 2 ? Loc.T("nevybráno") : GroupNames[Mathf.Clamp(job, 0, JobCount - 1)][group - 1];
        public static int Mask(params int[] jobList) { int m = 0; foreach (var j in jobList) m |= 1 << j; return m; }
        public static string JobName(int job) => JobNames[Mathf.Clamp(job, 0, JobNames.Length - 1)];

        /// <summary>Zbraň pro dané povolání se stejným levelem (odměny z úkolů).</summary>
        public static string ForJob(string itemId, int job)
        {
            var d = Item(itemId);
            if (d == null || d.type != ItemType.Weapon || d.AllowsJob(job)) return itemId;
            ItemDef best = null;
            foreach (var it in Items.Values)
                if (it.type == ItemType.Weapon && !Legend.Is(it.id) && it.AllowsJob(job) && it.level <= d.level && (best == null || it.level > best.level)) best = it;
            return best != null ? best.id : itemId;
        }

        public const int MaxLevel = 99;
        public const int MaxStat = 90;
        public const int MaxPlus = 9;
        public const int InvCols = 5;
        public const int InvRows = 9;
        public const int InvPages = 2;      // inventář: 2 stránky 5×9
        public const int StoragePages = 5;  // sklad u Skladníka: 5 stránek 5×9, sdílený všemi postavami

        // EXP potřebná na další level (en-wiki tabulka „Required EXP“), index = aktuální level
        static readonly long[] ExpTableWiki =
        {
            0, 300, 800, 1500, 2500, 4300, 7200, 11000, 17000, 24000, 33000,
            43000, 58000, 76000, 100000, 130000, 169000, 219000, 283000, 365000, 472000,
            610000, 705000, 813000, 937000, 1077000, 1237000, 1418000, 1624000, 1857000, 2122000
        };

        /// <summary>Násobek EXP z monster (v0.9.0: hráč na levelu nestagnuje; vyšší levely víc, protože tabulka EXP roste rychleji).</summary>
        /// <summary>Násobek EXP z monstra. v0.10.1: monstra od Lv 50 (Popelavá pláň, chrám, Fuanohy, bossové) dávají ×2,5, aby Lv 50–75 nebyl nekonečný grind.</summary>
        /// <summary>v0.20.0 (Q1): monstra Lv 12–49 dávají víc EXP: ×1→×2 mezi Lv 12 a 20, pak ×2 a od Lv 40 plynule k ×2,5 na Lv 50 (dřív 200–400 zabití na level).</summary>
        public static float MobExpRate(int mobLevel) => (3f + mobLevel * 0.12f) * (mobLevel >= ExpSoftLevel ? HighMobExpBonus : MidMobExpBonus(mobLevel));
        public static float MidMobExpBonus(int mobLevel) => mobLevel < 40 ? 1f + Mathf.Clamp01((mobLevel - 12) / 8f) : 2f + (mobLevel - 40) / 20f;
        public const float HighMobExpBonus = 2.5f;

        /// <summary>Monstra z Podzemí Nevreth – mají vlastní bonus k EXP, aby se dungeon vyplatil farmit zhruba do Lv 36.</summary>
        public static bool IsDungeonMob(string id) => id.StartsWith("nev_") || id == "boss_nevreth";

        /// <summary>EXP křivka: do Lv 30 tabulka, pak ×1,15 na level, od Lv 50 jen ×1,045 (v0.10.1, dřív ×1,07).</summary>
        public const int ExpSoftLevel = 50;

        public static long ExpToNext(int level)
        {
            if (level < 1) level = 1;
            if (level < ExpTableWiki.Length) return ExpTableWiki[level];
            double v = ExpTableWiki[ExpTableWiki.Length - 1];
            for (int i = ExpTableWiki.Length; i <= level; i++) v *= i <= ExpSoftLevel ? 1.15 : 1.045;
            return (long)v;
        }

        // Šance kováře na +1 (index = aktuální stupeň). v0.10: o 5–10 bodů vyšší, víc u vysokých stupňů (dřív 95/90/85/75/65/50/35/20/10)
        public static readonly int[] RefineChance = { 100, 95, 90, 82, 73, 60, 45, 30, 20 };

        /// <summary>Šance projít celou cestu +0 → +9 bez jediného neúspěchu (0–1).</summary>
        public static double RefinePathChance()
        {
            double p = 1;
            foreach (int c in RefineChance) p *= c / 100.0;
            return p;
        }

        public static int RefineCost(ItemDef def, int plus) => (plus + 1) * (400 + def.level * 120);

        public static string RefineMaterial(ItemDef def)
        {
            if (def.level < 10) return "mat_wolf_claw";
            if (def.level < 20) return "mat_boar_tusk";
            if (def.level < 30) return "mat_bear_gall";
            return "mat_black_ore";
        }

        public static int RefineMaterialCount(int plus) => plus >= 5 ? plus - 3 : 0;

        static bool _init;

        public static void Init()
        {
            if (_init) return;
            _init = true;
            InitItems();
            foreach (var it in Items.Values) if (it.type == ItemType.Shield) it.jobs = Mask(JobWarrior, JobSura); // šaman a ninja štít nenosí
            InitMobs();
            InitSkills();
        }

        // ---------- tiery dovedností (v0.12): úroveň 1–10 = M1–M10 (body), 11–20 = S1–S10 (knihy), 21–26 = G1–G6 (Cenný drahokam),
        // 27–29 = P1–P3 (Kniha mistrovství). Staré postavy mohou mít P4/P5 (30–31) – zůstanou, ale dál už nejde.
        public const int SkillBasicMax = 10, SkillSMax = 20, SkillGMax = 26, SkillMax = 29, SkillLegacyMax = 31;

        /// <summary>Úroveň dovednosti, jak ji vidí hráč: 1–10, S1–S10, G1–G6, P1–P3.</summary>
        public static string SkillTierLabel(int lv)
        {
            if (lv <= 0) return "0";
            if (lv <= SkillBasicMax) return lv.ToString();
            if (lv <= SkillSMax) return "S" + (lv - SkillBasicMax);
            if (lv <= SkillGMax) return "G" + (lv - SkillSMax);
            return "P" + (Mathf.Min(lv, SkillLegacyMax) - SkillGMax);
        }

        /// <summary>Barva tieru (základní bílá, S modrá, G zlatá, P rudá).</summary>
        public static string SkillTierColor(int lv) => lv > SkillGMax ? "#ff6a8a" : lv > SkillSMax ? "#ffcc44" : lv > SkillBasicMax ? "#66b3ff" : "#ffffff";

        /// <summary>Předmět, kterým se dovednost na této úrovni zvyšuje (null = bodem dovedností, "" = maximum).</summary>
        public static string SkillUpgradeItem(int lv) => lv < SkillBasicMax ? null : lv < SkillSMax ? "skill_book" : lv < SkillGMax ? "precious_gem" : lv < SkillMax ? "master_book" : "";

        /// <summary>
        /// Síla dovednosti pro výpočet účinku (desetinná, každý krok něco přidá). Konce tierů mají stejnou sílu jako dřív:
        /// M10 = 5 (dřív 5), S10 = 12 (dřív S5), G6 = 22 (dřív G5), P3 = 35 (dřív P5); P4/P5 starých postav pokračují dál.
        /// </summary>
        /// <summary>Úroveň přepočtená na staré měřítko 0–20 (pro cenu many): M10 = 5, S10 = 10, G6 = 15, P3 = 20.</summary>
        public static float SkillOldScale(int lv)
        {
            if (lv <= SkillBasicMax) return lv * 0.5f;
            if (lv <= SkillSMax) return 5f + (lv - SkillBasicMax) * 0.5f;
            if (lv <= SkillGMax) return 10f + (lv - SkillSMax) * (5f / 6f);
            return 15f + (lv - SkillGMax) * (5f / 3f);
        }

        public static float SkillPower(int lv)
        {
            if (lv <= 0) return 0f;
            if (lv <= SkillBasicMax) return lv * 0.5f;
            if (lv <= SkillSMax) return 5f + (lv - SkillBasicMax) * 0.7f;
            if (lv <= SkillGMax) return 12f + (lv - SkillSMax) * (10f / 6f);
            return 22f + (lv - SkillGMax) * (13f / 3f);
        }

        static readonly Dictionary<int, bool> slotUsable = new Dictionary<int, bool>();
        /// <summary>Má povolání v tomto slotu vůbec co nosit? (Ninja nemá štít…) Výsledek se pamatuje.</summary>
        public static bool SlotUsable(int job, EquipSlot slot)
        {
            int key = job * 32 + (int)slot;
            if (slotUsable.TryGetValue(key, out bool ok)) return ok;
            ok = false;
            foreach (var it in Items.Values)
                if (it.IsEquip && it.Slot == slot && it.AllowsJob(job)) { ok = true; break; }
            slotUsable[key] = ok;
            return ok;
        }

        public static ItemDef Item(string id)
        {
            Init();
            ItemDef d;
            return id != null && Items.TryGetValue(id, out d) ? d : null;
        }

        public static MobDef Mob(string id)
        {
            Init();
            MobDef d;
            return id != null && Mobs.TryGetValue(id, out d) ? d : null;
        }

        public static ItemDef AddItem(ItemDef d) { Items[d.id] = d; return d; }

        static ItemDef Weapon(string id, string name, int lvl, int min, int max, int price, Color c)
        {
            return AddItem(new ItemDef { id = id, name = name, type = ItemType.Weapon, level = lvl, height = 2, price = price, atkMin = min, atkMax = max, atkPerPlus = Mathf.Max(2, (min + max) / 14), color = c, icon = IconShape.Sword, jobs = Mask(JobWarrior, JobNinja, JobSura) });
        }

        /// <summary>Zbraň šamana: vějíř nebo zvonek (útočná hodnota = magický útok).</summary>
        static void ShamanWeapon(string id, string name, int lvl, int min, int max, int price, Color c, bool bell)
        {
            AddItem(new ItemDef { id = id, name = name, type = ItemType.Weapon, level = lvl, height = 1, price = price, atkMin = min, atkMax = max, atkPerPlus = Mathf.Max(2, (min + max) / 14), color = c, icon = bell ? IconShape.Bell : IconShape.Fan, jobs = Mask(JobShaman), weaponKind = bell ? 2 : 1 });
        }

        /// <summary>Dýky ninji (rychlé údery, nosí se po jedné v každé ruce).</summary>
        /// <summary>Luky ninji (lukostřelec) – střílí na dálku.</summary>
        static ItemDef Bow(string id, string name, int lvl, int min, int max, int price, Color c)
        {
            return AddItem(new ItemDef { id = id, name = name, type = ItemType.Weapon, level = lvl, height = 2, price = price, atkMin = min, atkMax = max, atkPerPlus = Mathf.Max(2, (min + max) / 14), color = c, icon = IconShape.Bow, jobs = Mask(JobNinja), weaponKind = 4 });
        }

        static void Dagger(string id, string name, int lvl, int min, int max, int price, Color c)
        {
            AddItem(new ItemDef { id = id, name = name, type = ItemType.Weapon, level = lvl, height = 1, price = price, atkMin = min, atkMax = max, atkPerPlus = Mathf.Max(2, (min + max) / 14), color = c, icon = IconShape.Dagger, jobs = Mask(JobNinja), weaponKind = 3 });
        }

        static void Armor(string id, string name, ItemType t, int lvl, int def, int price, Color c, IconShape icon, int h)
        {
            AddItem(new ItemDef { id = id, name = name, type = t, level = lvl, height = h, price = price, def = def, defPerPlus = Mathf.Max(1, def / 6), color = c, icon = icon });
        }

        static void Jewel(string id, string name, ItemType t, int lvl, BonusType b, int val, int perPlus, int price, Color c, IconShape icon)
        {
            AddItem(new ItemDef { id = id, name = name, type = t, level = lvl, height = 1, price = price, baseBonus = b, baseBonusValue = val, baseBonusPerPlus = perPlus, color = c, icon = icon });
        }

        static void InitItems()
        {
            Color steel = new Color(0.75f, 0.78f, 0.82f);
            Weapon("sword", Loc.T("Meč"), 0, 15, 19, 300, steel);
            Weapon("long_sword", Loc.T("Dlouhý meč"), 5, 21, 27, 1200, steel);
            Weapon("crescent_sword", Loc.T("Půlměsíční meč"), 10, 28, 36, 3500, new Color(0.85f, 0.85f, 0.7f));
            Weapon("bamboo_sword", Loc.T("Bambusový meč"), 15, 36, 46, 8000, new Color(0.6f, 0.8f, 0.45f));
            Weapon("broad_sword", Loc.T("Široký meč"), 20, 54, 68, 16000, new Color(0.7f, 0.75f, 0.9f)).atkSpeed = 88;   // těžká: pomalejší, +20 % útoku zbraně (DPS postavy ≈ stejné)
            Weapon("silver_sword", Loc.T("Stříbrný meč"), 25, 54, 68, 30000, new Color(0.9f, 0.92f, 1f));
            Weapon("full_moon_sword", Loc.T("Meč bílé noci"), 30, 64, 80, 55000, new Color(1f, 0.85f, 0.4f));

            // Bakra (Lv 30+)
            Weapon("battle_sword", Loc.T("Bitevní meč"), 34, 89, 110, 90000, new Color(0.75f, 0.8f, 0.95f)).atkSpeed = 88;   // těžká: pomalejší, +20 % útoku zbraně (DPS postavy ≈ stejné)
            Weapon("justice_sword", Loc.T("Soudcův meč"), 40, 102, 127, 160000, new Color(0.95f, 0.9f, 0.6f)).atkSpeed = 88;   // těžká: pomalejší, +20 % útoku zbraně (DPS postavy ≈ stejné)
            Weapon("dragon_sword", Loc.T("Hvězdný meč"), 45, 96, 120, 260000, new Color(1f, 0.55f, 0.35f));

            // Zapečetěný chrám (v0.10): obsidiánové zbraně Lv 52 (přechodové pásmo a 1. patro), pečetní Lv 63 (těžká verze chrámu, Les šepotů)
            Weapon("obsidian_sword", Loc.T("Obsidiánový meč"), 52, 108, 135, 420000, new Color(0.35f, 0.3f, 0.4f));
            Weapon("seal_sword", Loc.T("Meč pečeti"), 63, 126, 158, 750000, new Color(0.9f, 0.88f, 0.95f));

            // Šaman – vějíře a zvonky
            ShamanWeapon("fan", Loc.T("Vějíř"), 0, 13, 17, 300, new Color(0.85f, 0.3f, 0.25f), false);
            ShamanWeapon("copper_bell", Loc.T("Měděný zvonek"), 5, 19, 25, 1200, new Color(0.8f, 0.5f, 0.25f), true);
            ShamanWeapon("crane_fan", Loc.T("Jeřábí vějíř"), 10, 26, 34, 3500, new Color(0.92f, 0.92f, 0.88f), false);
            ShamanWeapon("silver_bell", Loc.T("Stříbrný zvonek"), 15, 34, 44, 8000, new Color(0.85f, 0.88f, 0.95f), true);
            ShamanWeapon("peacock_fan", Loc.T("Pávový vějíř"), 20, 43, 55, 16000, new Color(0.2f, 0.6f, 0.55f), false);
            ShamanWeapon("jade_bell", Loc.T("Nefritový zvonek"), 25, 52, 66, 30000, new Color(0.35f, 0.8f, 0.5f), true);
            ShamanWeapon("phoenix_fan", Loc.T("Fénixův vějíř"), 30, 62, 78, 55000, new Color(1f, 0.5f, 0.2f), false);
            ShamanWeapon("thunder_bell", Loc.T("Hromový zvonek"), 34, 72, 90, 90000, new Color(0.6f, 0.65f, 1f), true);
            ShamanWeapon("heaven_fan", Loc.T("Nebeský vějíř"), 40, 83, 104, 160000, new Color(0.6f, 0.85f, 1f), false);
            ShamanWeapon("dragon_bell", Loc.T("Hvězdný zvonek"), 45, 94, 118, 260000, new Color(1f, 0.55f, 0.35f), true);
            ShamanWeapon("rune_fan", Loc.T("Runový vějíř"), 52, 106, 133, 420000, new Color(0.3f, 0.12f, 0.14f), false);
            ShamanWeapon("seal_bell", Loc.T("Zvonek pečeti"), 63, 124, 156, 750000, new Color(0.55f, 0.5f, 0.6f), true);

            // Ninja – dýky
            Dagger("dagger", Loc.T("Dýka"), 0, 12, 16, 300, steel);
            Dagger("amija", Loc.T("Kris"), 5, 18, 24, 1200, new Color(0.8f, 0.75f, 0.6f));
            Dagger("cobra_dagger", Loc.T("Kobří dýka"), 10, 25, 33, 3500, new Color(0.45f, 0.7f, 0.4f));
            Dagger("nine_blade", Loc.T("Ozubená dýka"), 15, 33, 43, 8000, new Color(0.7f, 0.72f, 0.8f));
            Dagger("short_knife", Loc.T("Krátký nůž"), 20, 42, 54, 16000, new Color(0.85f, 0.85f, 0.9f));
            Dagger("wide_dagger", Loc.T("Široká dýka"), 25, 51, 65, 30000, new Color(0.75f, 0.8f, 0.95f));
            Dagger("moon_dagger", Loc.T("Měsíční dýka"), 30, 61, 77, 55000, new Color(0.95f, 0.9f, 0.6f));
            Dagger("shadow_dagger", Loc.T("Stínová dýka"), 34, 71, 89, 90000, new Color(0.4f, 0.35f, 0.55f));
            Dagger("viper_dagger", Loc.T("Zmijí dýka"), 40, 82, 103, 160000, new Color(0.3f, 0.75f, 0.45f));
            Dagger("dragon_dagger", Loc.T("Hvězdná dýka"), 45, 93, 117, 260000, new Color(1f, 0.55f, 0.35f));
            Dagger("obsidian_dagger", Loc.T("Obsidiánová dýka"), 52, 105, 131, 420000, new Color(0.32f, 0.28f, 0.38f));
            Dagger("seal_dagger", Loc.T("Dýka pečeti"), 63, 123, 154, 750000, new Color(0.9f, 0.88f, 0.95f));

            // Ninja – luky
            Color bowWood = new Color(0.5f, 0.32f, 0.16f);
            Bow("short_bow", Loc.T("Krátký luk"), 0, 13, 17, 300, bowWood);
            Bow("long_bow", Loc.T("Dlouhý luk"), 5, 19, 25, 1200, bowWood * 0.9f);
            Bow("composite_bow", Loc.T("Složený luk"), 10, 26, 34, 3500, new Color(0.6f, 0.45f, 0.25f));
            Bow("battle_bow", Loc.T("Bitevní luk"), 15, 34, 44, 8000, new Color(0.45f, 0.4f, 0.35f));
            Bow("horn_bow", Loc.T("Rohový luk"), 20, 52, 66, 16000, new Color(0.85f, 0.8f, 0.65f)).atkSpeed = 79;   // těžká: pomalejší, +20 % útoku zbraně (DPS postavy ≈ stejné)
            Bow("crow_bow", Loc.T("Havraní luk"), 25, 52, 66, 30000, new Color(0.2f, 0.2f, 0.25f));
            Bow("eagle_bow", Loc.T("Orlí luk"), 30, 62, 78, 55000, new Color(0.8f, 0.65f, 0.35f));
            Bow("storm_bow", Loc.T("Bouřkový luk"), 34, 86, 108, 90000, new Color(0.55f, 0.6f, 0.9f)).atkSpeed = 79;   // těžká: pomalejší, +20 % útoku zbraně (DPS postavy ≈ stejné)
            Bow("heaven_bow", Loc.T("Nebeský luk"), 40, 83, 104, 160000, new Color(0.7f, 0.9f, 1f));
            Bow("dragon_bow", Loc.T("Hvězdný luk"), 45, 94, 118, 260000, new Color(1f, 0.55f, 0.35f));
            Bow("obsidian_bow", Loc.T("Obsidiánový luk"), 52, 106, 133, 420000, new Color(0.28f, 0.24f, 0.3f));
            Bow("seal_bow", Loc.T("Luk pečeti"), 63, 124, 156, 750000, new Color(0.85f, 0.82f, 0.9f));

            // v0.29.0 (L2): řada Šepot (Lv 70) – Les šepotů a Strom duší
            Weapon("whisper_sword", Loc.T("Meč šepotu"), 70, 138, 172, 1100000, new Color(0.72f, 0.86f, 0.8f));
            ShamanWeapon("whisper_fan", Loc.T("Vějíř šepotu"), 70, 136, 170, 1100000, new Color(0.3f, 0.52f, 0.32f), false);
            Dagger("whisper_dagger", Loc.T("Dýka šepotu"), 70, 135, 168, 1100000, new Color(0.72f, 0.86f, 0.8f));
            Bow("whisper_bow", Loc.T("Luk šepotu"), 70, 136, 170, 1100000, new Color(0.42f, 0.3f, 0.18f));

            // v0.28.0 (H3): legendární zbraně od kováře – 3 stupně, cena 0 = nejsou v žádném obchodě (Legend.cs)
            Weapon("legend_sword_1", Loc.T("Meč úsvitu"), 40, 94, 117, 0, new Color(1f, 0.88f, 0.6f));
            Weapon("legend_sword_2", Loc.T("Planoucí meč úsvitu"), 52, 112, 140, 0, new Color(1f, 0.88f, 0.6f));
            Weapon("legend_sword_3", Loc.T("Věčný úsvit"), 63, 131, 164, 0, new Color(1f, 0.88f, 0.6f));
            for (int i = 1; i <= 3; i++) { Items["legend_sword_" + i].jobs = Mask(JobWarrior); Items["legend_sword_" + i].desc = Loc.T("Občas udeří paprskem úsvitu.") + "\n" + Loc.T("Vázaná k postavě. Vylepšení ji nezničí."); }
            Weapon("legend_blade_1", Loc.T("Popelavá přísaha"), 40, 94, 117, 0, new Color(0.55f, 0.4f, 0.75f));
            Weapon("legend_blade_2", Loc.T("Žhnoucí přísaha"), 52, 112, 140, 0, new Color(0.55f, 0.4f, 0.75f));
            Weapon("legend_blade_3", Loc.T("Přísaha popela a krve"), 63, 131, 164, 0, new Color(0.55f, 0.4f, 0.75f));
            for (int i = 1; i <= 3; i++) { Items["legend_blade_" + i].jobs = Mask(JobSura); Items["legend_blade_" + i].desc = Loc.T("Občas vzplane fialovým žárem.") + "\n" + Loc.T("Vázaná k postavě. Vylepšení ji nezničí."); }
            Dagger("legend_dagger_1", Loc.T("Půlnoční osten"), 40, 85, 107, 0, new Color(0.6f, 0.85f, 0.85f));
            Dagger("legend_dagger_2", Loc.T("Osten měsíční tmy"), 52, 109, 136, 0, new Color(0.6f, 0.85f, 0.85f));
            Dagger("legend_dagger_3", Loc.T("Osten věčné noci"), 63, 128, 160, 0, new Color(0.6f, 0.85f, 0.85f));
            for (int i = 1; i <= 3; i++) { Items["legend_dagger_" + i].jobs = Mask(JobNinja); Items["legend_dagger_" + i].desc = Loc.T("Občas zasáhne křížovým řezem.") + "\n" + Loc.T("Vázaná k postavě. Vylepšení ji nezničí."); }
            Bow("legend_bow_1", Loc.T("Šeptající luk"), 40, 86, 108, 0, new Color(0.35f, 0.75f, 0.55f));
            Bow("legend_bow_2", Loc.T("Luk starého lesa"), 52, 110, 138, 0, new Color(0.35f, 0.75f, 0.55f));
            Bow("legend_bow_3", Loc.T("Hlas starého lesa"), 63, 129, 162, 0, new Color(0.35f, 0.75f, 0.55f));
            for (int i = 1; i <= 3; i++) { Items["legend_bow_" + i].jobs = Mask(JobNinja); Items["legend_bow_" + i].desc = Loc.T("Občas vystřelí světelný šíp.") + "\n" + Loc.T("Vázaná k postavě. Vylepšení ji nezničí."); }
            ShamanWeapon("legend_fan_1", Loc.T("Vějíř bouře"), 40, 86, 108, 0, new Color(0.35f, 0.5f, 0.95f), false);
            ShamanWeapon("legend_fan_2", Loc.T("Vějíř hromového nebe"), 52, 110, 138, 0, new Color(0.35f, 0.5f, 0.95f), false);
            ShamanWeapon("legend_fan_3", Loc.T("Oko bouře"), 63, 129, 162, 0, new Color(0.35f, 0.5f, 0.95f), false);
            for (int i = 1; i <= 3; i++) { Items["legend_fan_" + i].jobs = Mask(JobShaman); Items["legend_fan_" + i].desc = Loc.T("Občas přivolá blesk.") + "\n" + Loc.T("Vázaná k postavě. Vylepšení ji nezničí."); }

            Color leather = new Color(0.55f, 0.38f, 0.22f);
            Armor("monk_plate", Loc.T("Poutnická zbroj"), ItemType.Armor, 1, 8, 500, new Color(0.45f, 0.35f, 0.3f), IconShape.Armor, 2);
            Armor("iron_plate", Loc.T("Železná plátová zbroj"), ItemType.Armor, 9, 18, 4000, new Color(0.55f, 0.58f, 0.62f), IconShape.Armor, 2);
            Armor("battle_plate", Loc.T("Bojová plátová zbroj"), ItemType.Armor, 18, 30, 15000, new Color(0.6f, 0.25f, 0.2f), IconShape.Armor, 2);
            Armor("tiger_plate", Loc.T("Šupinová zbroj"), ItemType.Armor, 26, 42, 40000, new Color(0.9f, 0.6f, 0.2f), IconShape.Armor, 2);
            Armor("lion_plate", Loc.T("Strážcovská zbroj"), ItemType.Armor, 34, 54, 85000, new Color(0.85f, 0.7f, 0.3f), IconShape.Armor, 2);
            Armor("dragon_plate", Loc.T("Hvězdná zbroj"), ItemType.Armor, 42, 68, 170000, new Color(0.3f, 0.45f, 0.75f), IconShape.Armor, 2);
            Armor("horned_helmet", Loc.T("Rohatá helma"), ItemType.Helmet, 31, 13, 45000, new Color(0.55f, 0.45f, 0.3f), IconShape.Helmet, 1);
            Armor("lion_shield", Loc.T("Lví štít"), ItemType.Shield, 30, 16, 50000, new Color(0.85f, 0.7f, 0.3f), IconShape.Shield, 1);
            Armor("steel_shoes", Loc.T("Ocelové boty"), ItemType.Shoes, 32, 10, 40000, new Color(0.7f, 0.75f, 0.8f), IconShape.Shoes, 1);
            Armor("trad_helmet", Loc.T("Tradiční helma"), ItemType.Helmet, 1, 3, 300, new Color(0.5f, 0.4f, 0.3f), IconShape.Helmet, 1);
            Armor("iron_helmet", Loc.T("Železná helma"), ItemType.Helmet, 11, 8, 5000, new Color(0.6f, 0.62f, 0.66f), IconShape.Helmet, 1);
            Armor("battle_shield", Loc.T("Bojový štít"), ItemType.Shield, 1, 4, 400, new Color(0.5f, 0.35f, 0.2f), IconShape.Shield, 1);
            Armor("round_shield", Loc.T("Kruhový štít"), ItemType.Shield, 12, 10, 6000, new Color(0.65f, 0.65f, 0.7f), IconShape.Shield, 1);
            Armor("leather_shoes", Loc.T("Kožené boty"), ItemType.Shoes, 1, 2, 250, leather, IconShape.Shoes, 1);
            Armor("iron_shoes", Loc.T("Železné boty"), ItemType.Shoes, 15, 6, 7000, steel, IconShape.Shoes, 1);
            // Zapečetěný chrám (v0.10)
            Armor("obsidian_plate", Loc.T("Obsidiánová zbroj"), ItemType.Armor, 50, 82, 330000, new Color(0.23f, 0.2f, 0.25f), IconShape.Armor, 2);
            Armor("seal_plate", Loc.T("Zbroj pečeti"), ItemType.Armor, 62, 100, 700000, new Color(0.35f, 0.1f, 0.12f), IconShape.Armor, 2);
            Armor("rune_helmet", Loc.T("Runová helma"), ItemType.Helmet, 56, 22, 380000, new Color(0.32f, 0.28f, 0.34f), IconShape.Helmet, 1);
            Armor("temple_shield", Loc.T("Chrámový štít"), ItemType.Shield, 58, 26, 420000, new Color(0.4f, 0.16f, 0.14f), IconShape.Shield, 1);
            Armor("rune_shoes", Loc.T("Runové boty"), ItemType.Shoes, 54, 17, 340000, new Color(0.3f, 0.27f, 0.32f), IconShape.Shoes, 1);

            // v0.29.0 (L2): řada Šepot
            Armor("whisper_plate", Loc.T("Zbroj šepotu"), ItemType.Armor, 70, 112, 1050000, new Color(0.24f, 0.36f, 0.2f), IconShape.Armor, 2);
            Armor("whisper_helmet", Loc.T("Rohatá přilba šepotu"), ItemType.Helmet, 66, 26, 560000, new Color(0.36f, 0.44f, 0.26f), IconShape.Helmet, 1);
            Armor("whisper_shield", Loc.T("Štít šepotu"), ItemType.Shield, 68, 31, 620000, new Color(0.42f, 0.3f, 0.18f), IconShape.Shield, 1);
            Armor("whisper_shoes", Loc.T("Boty šepotu"), ItemType.Shoes, 64, 20, 500000, new Color(0.4f, 0.29f, 0.18f), IconShape.Shoes, 1);

            Color wood = new Color(0.6f, 0.42f, 0.25f);
            Jewel("wood_bracelet", Loc.T("Dřevěný náramek"), ItemType.Bracelet, 1, BonusType.MaxHP, 50, 15, 300, wood, IconShape.Ring);
            Jewel("copper_bracelet", Loc.T("Měděný náramek"), ItemType.Bracelet, 15, BonusType.MaxHP, 150, 30, 6000, new Color(0.85f, 0.5f, 0.3f), IconShape.Ring);
            Jewel("wood_necklace", Loc.T("Dřevěný náhrdelník"), ItemType.Necklace, 1, BonusType.MaxSP, 40, 10, 300, wood, IconShape.Necklace);
            Jewel("copper_necklace", Loc.T("Měděný náhrdelník"), ItemType.Necklace, 15, BonusType.MaxSP, 120, 20, 6000, new Color(0.85f, 0.5f, 0.3f), IconShape.Necklace);
            Jewel("wood_earrings", Loc.T("Dřevěné náušnice"), ItemType.Earrings, 1, BonusType.Defense, 2, 1, 300, wood, IconShape.Earring);
            Jewel("silver_bracelet", Loc.T("Stříbrný náramek"), ItemType.Bracelet, 30, BonusType.MaxHP, 350, 50, 40000, new Color(0.85f, 0.88f, 0.95f), IconShape.Ring);
            Jewel("silver_necklace", Loc.T("Stříbrný náhrdelník"), ItemType.Necklace, 30, BonusType.MaxSP, 250, 35, 40000, new Color(0.85f, 0.88f, 0.95f), IconShape.Necklace);
            Jewel("silver_earrings", Loc.T("Stříbrné náušnice"), ItemType.Earrings, 30, BonusType.Defense, 12, 3, 40000, new Color(0.85f, 0.88f, 0.95f), IconShape.Earring);
            Jewel("copper_earrings", Loc.T("Měděné náušnice"), ItemType.Earrings, 15, BonusType.Defense, 6, 2, 6000, new Color(0.85f, 0.5f, 0.3f), IconShape.Earring);
            Color gold = new Color(1f, 0.8f, 0.35f);
            Jewel("gold_bracelet", Loc.T("Zlatý náramek"), ItemType.Bracelet, 50, BonusType.MaxHP, 650, 80, 300000, gold, IconShape.Ring);
            Jewel("gold_necklace", Loc.T("Zlatý náhrdelník"), ItemType.Necklace, 50, BonusType.MaxSP, 450, 55, 300000, gold, IconShape.Necklace);
            Jewel("gold_earrings", Loc.T("Zlaté náušnice"), ItemType.Earrings, 50, BonusType.Defense, 20, 4, 300000, gold, IconShape.Earring);

            var amber = new Color(1f, 0.69f, 0.19f);
            Jewel("amber_bracelet", Loc.T("Jantarový náramek"), ItemType.Bracelet, 65, BonusType.MaxHP, 850, 95, 600000, amber, IconShape.Ring);
            Jewel("amber_necklace", Loc.T("Jantarový náhrdelník"), ItemType.Necklace, 65, BonusType.MaxSP, 580, 65, 600000, amber, IconShape.Necklace);
            Jewel("amber_earrings", Loc.T("Jantarové náušnice"), ItemType.Earrings, 65, BonusType.Defense, 26, 5, 600000, amber, IconShape.Earring);

            AddItem(new ItemDef { id = "red_potion_s", name = Loc.T("Červený lektvar (M)"), type = ItemType.Potion, price = 40, maxStack = 200, healHP = 150, color = new Color(0.9f, 0.15f, 0.15f), icon = IconShape.Potion, desc = Loc.T("Obnoví 150 HP.") });
            AddItem(new ItemDef { id = "red_potion_m", name = Loc.T("Červený lektvar (V)"), type = ItemType.Potion, price = 150, maxStack = 200, healHP = 450, level = 10, color = new Color(0.75f, 0.05f, 0.1f), icon = IconShape.Potion, desc = Loc.T("Obnoví 450 HP.") });
            AddItem(new ItemDef { id = "blue_potion_s", name = Loc.T("Modrý lektvar (M)"), type = ItemType.Potion, price = 60, maxStack = 200, healSP = 100, color = new Color(0.2f, 0.35f, 0.95f), icon = IconShape.Potion, desc = Loc.T("Obnoví 100 SP.") });
            AddItem(new ItemDef { id = "red_potion_l", name = Loc.T("Červený lektvar (L)"), type = ItemType.Potion, price = 400, maxStack = 200, healHP = 1200, level = 25, color = new Color(0.9f, 0.05f, 0.15f), icon = IconShape.Potion, desc = Loc.T("Obnoví 1200 HP.") });
            AddItem(new ItemDef { id = "blue_potion_l", name = Loc.T("Modrý lektvar (L)"), type = ItemType.Potion, price = 500, maxStack = 200, healSP = 700, level = 25, color = new Color(0.1f, 0.25f, 0.95f), icon = IconShape.Potion, desc = Loc.T("Obnoví 700 SP.") });
            // v0.12: elixíry – zelený Hbitosti (rychlost útoku), fialový Pohyblivosti (rychlost pohybu); 3 velikosti podle levelu
            foreach (var (sz, lv, pa, pm, tm, price, sn) in new[] { ("s", 10, 8, 10, 300f, 4000, "M"), ("m", 30, 12, 15, 480f, 12000, "V"), ("l", 50, 18, 20, 600f, 30000, "L") })
            {
                AddItem(new ItemDef { id = "green_potion_" + sz, name = Loc.T("Elixír Hbitosti") + " (" + sn + ")", type = ItemType.Potion, price = price, maxStack = 200, level = lv,
                    elixir = 1, elixirPct = pa, elixirTime = tm, color = new Color(0.2f, 0.85f, 0.3f), icon = IconShape.Potion,
                    desc = Loc.T("Rychlost útoku") + " +" + pa + " % " + Loc.T("na") + " " + Mathf.RoundToInt(tm / 60f) + " min." });
                AddItem(new ItemDef { id = "purple_potion_" + sz, name = Loc.T("Elixír Pohyblivosti") + " (" + sn + ")", type = ItemType.Potion, price = Mathf.RoundToInt(price * 0.9f), maxStack = 200, level = lv,
                    elixir = 2, elixirPct = pm, elixirTime = tm, color = new Color(0.65f, 0.25f, 0.9f), icon = IconShape.Potion,
                    desc = Loc.T("Rychlost pohybu") + " +" + pm + " % " + Loc.T("na") + " " + Mathf.RoundToInt(tm / 60f) + " min." });
            }
            AddItem(new ItemDef { id = "blue_potion_m", name = Loc.T("Modrý lektvar (V)"), type = ItemType.Potion, price = 200, maxStack = 200, healSP = 300, level = 10, color = new Color(0.1f, 0.15f, 0.8f), icon = IconShape.Potion, desc = Loc.T("Obnoví 300 SP.") });

            AddItem(new ItemDef { id = "mat_wolf_claw", name = Loc.T("Vlčí dráp"), type = ItemType.Material, price = 200, maxStack = 200, color = new Color(0.85f, 0.85f, 0.75f), icon = IconShape.Claw, desc = Loc.T("Materiál pro vylepšení předmětů do Lv 9.") });
            AddItem(new ItemDef { id = "mat_boar_tusk", name = Loc.T("Kančí kel"), type = ItemType.Material, price = 400, maxStack = 200, color = new Color(0.95f, 0.9f, 0.7f), icon = IconShape.Tusk, desc = Loc.T("Materiál pro vylepšení předmětů Lv 10–19.") });
            AddItem(new ItemDef { id = "mat_bear_gall", name = Loc.T("Medvědí žluč"), type = ItemType.Material, price = 800, maxStack = 200, color = new Color(0.4f, 0.7f, 0.25f), icon = IconShape.Gall, desc = Loc.T("Materiál pro vylepšení předmětů Lv 20+.") });

            AddItem(new ItemDef { id = "mat_black_ore", name = Loc.T("Černá ruda"), type = ItemType.Material, price = 1500, maxStack = 200, color = new Color(0.25f, 0.22f, 0.3f), icon = IconShape.Ore, desc = Loc.T("Materiál ze Sodenu pro vylepšení předmětů Lv 30+.") });
            AddItem(new ItemDef { id = "blessing_scroll", name = Loc.T("Svitek ochrany"), type = ItemType.Scroll, price = 8000, maxStack = 50, color = new Color(1f, 0.9f, 0.5f), icon = IconShape.Scroll, desc = Loc.T("Při vylepšení u kováře: neúspěch předmět nezničí, jen sníží stupeň o 1.") });
            AddItem(new ItemDef { id = "town_scroll", name = Loc.T("Svitek návratu"), type = ItemType.Scroll, price = 100, maxStack = 50, color = new Color(0.6f, 0.85f, 1f), icon = IconShape.Scroll, desc = Loc.T("Teleportuje tě zpět do vesnice.") });
            AddItem(new ItemDef { id = "enchant_item", name = Loc.T("Runa změny"), type = ItemType.Scroll, price = 20000, maxStack = 50, color = new Color(0.7f, 0.4f, 1f), icon = IconShape.Rune, desc = Loc.T("Přetáhni na vybavení: přehodí jeho bonusy.") });
            AddItem(new ItemDef { id = "reinforce_item", name = Loc.T("Runa síly"), type = ItemType.Scroll, price = 30000, maxStack = 50, color = new Color(0.3f, 1f, 0.6f), icon = IconShape.Rune, desc = Loc.T("Přetáhni na vybavení: přidá jeden bonus (max 5).") });
            // v0.25.0 (E5): přesné úpravy bonusů – jen z dungeonů
            AddItem(new ItemDef { id = "focus_rune", name = Loc.T("Runa zaostření"), type = ItemType.Scroll, price = 60000, maxStack = 50, color = new Color(1f, 0.85f, 0.3f), icon = IconShape.Rune, desc = Loc.T("Přetáhni na vybavení a vyber jeden bonus – přehodí se jen ten, ostatní zůstanou. Padá v dungeonech.") });
            AddItem(new ItemDef { id = "ancient_rune", name = Loc.T("Prastará runa"), type = ItemType.Scroll, price = 250000, maxStack = 50, color = new Color(1f, 0.35f, 0.8f), icon = IconShape.Rune, desc = Loc.T("Přetáhni na vybavení s 5 bonusy: přidá vzácný 6. bonus. Velmi vzácně padá v dungeonech.") });
            AddItem(new ItemDef { id = "skill_book", name = Loc.T("Kniha dovedností"), type = ItemType.Book, price = 5000, maxStack = 50, color = new Color(0.8f, 0.3f, 0.2f), icon = IconShape.Book, desc = Loc.T("Použij a vyber dovednost na úrovni 10 až S9: zvýší ji o 1 (10 → S1 … S9 → S10).") });
            AddItem(new ItemDef { id = "dungeon_coin", name = Loc.T("Dungeonová mince"), type = ItemType.Etc, price = 0, maxStack = 999, color = new Color(0.85f, 0.55f, 0.25f), icon = IconShape.Coin, desc = Loc.T("Za dokončený dungeon. Strážci dungeonů za mince prodávají runy, drahokamy a zbraně.") });   // v0.27.0 (E5)
            AddItem(new ItemDef { id = "horse_medal", name = Loc.T("Stříbrná medaile"), type = ItemType.Etc, price = 0, maxStack = 1, color = new Color(0.82f, 0.84f, 0.9f), icon = IconShape.Coin, desc = Loc.T("Pravým tlačítkem nebo Ctrl+G vyvoláš koně a nasedneš. Dokud jedeš, medaile je u koně.") });
            // v0.24.0: řemesla v Přístavu Kaleth – rybaření a hornictví (cena = 5× výkupní cena)
            AddItem(new ItemDef { id = "fishing_rod", name = Loc.T("Rybářský prut"), type = ItemType.Etc, price = 20000, maxStack = 1, color = new Color(0.6f, 0.45f, 0.28f), icon = IconShape.Rune, desc = Loc.T("Pravým tlačítkem (nebo z rychlé lišty) nahodíš – postav se čelem k hluboké vodě. Každé nahození spotřebuje návnadu. Při záběru hned zasekni a pak drž rybu v zeleném poli (drž levé tlačítko nebo mezerník).") });
            AddItem(new ItemDef { id = "bait", name = Loc.T("Návnada"), type = ItemType.Etc, price = 50, maxStack = 200, color = new Color(0.7f, 0.5f, 0.45f), icon = IconShape.Gall, desc = Loc.T("Červi pro rybaření. Jedno nahození = jedna návnada.") });
            AddItem(new ItemDef { id = "pickaxe", name = Loc.T("Krumpáč"), type = ItemType.Etc, price = 20000, maxStack = 1, color = new Color(0.55f, 0.55f, 0.58f), icon = IconShape.Rune, desc = Loc.T("S krumpáčem v inventáři můžeš kliknutím těžit žíly v Dolech Kalethu.") });
            void Catch(string id, string nm, int sell, Color c, IconShape ic, string d) =>
                AddItem(new ItemDef { id = id, name = nm, type = ItemType.Etc, price = sell * 5, maxStack = 200, color = c, icon = ic, desc = d });
            Catch("fish_sardine", Loc.T("Sardinka"), 300, new Color(0.7f, 0.78f, 0.85f), IconShape.Claw, Loc.T("Drobná rybka z mělčin. Prodáš ji kterémukoli obchodníkovi."));
            Catch("fish_mackerel", Loc.T("Makrela"), 600, new Color(0.35f, 0.55f, 0.6f), IconShape.Claw, Loc.T("Pruhovaná mořská ryba. Žije jen v moři."));
            Catch("fish_bass", Loc.T("Okoun mořský"), 1200, new Color(0.55f, 0.6f, 0.45f), IconShape.Claw, Loc.T("Statná ryba, chytí ji rybář s úrovní 3+."));
            Catch("fish_eel", Loc.T("Úhoř"), 2000, new Color(0.35f, 0.32f, 0.25f), IconShape.Claw, Loc.T("Kluzký a silný – rybaření 6+."));
            Catch("fish_tuna", Loc.T("Tuňák"), 4000, new Color(0.3f, 0.38f, 0.55f), IconShape.Claw, Loc.T("Velká mořská ryba z hluboké vody (konec mola) – rybaření 10+."));
            Catch("fish_gold", Loc.T("Zlatá ryba"), 25000, new Color(1f, 0.78f, 0.25f), IconShape.Claw, Loc.T("Vzácnost, o které se v přístavu vypráví – rybaření 20+."));
            Cooking.AddItems();   // v0.27.0 (E6): jídla od kuchařky
            Catch("pearl", Loc.T("Perla"), 50000, new Color(0.95f, 0.93f, 0.9f), IconShape.Gem, Loc.T("Občas uvízne na háčku spolu s mušlí – rybaření 15+, jen v moři."));
            Catch("ore_copper", Loc.T("Měděná ruda"), 500, new Color(0.8f, 0.45f, 0.25f), IconShape.Ore, Loc.T("Vytěžená v Dolech Kalethu. Prodáš ji kterémukoli obchodníkovi."));
            Catch("ore_silver", Loc.T("Stříbrná ruda"), 1500, new Color(0.78f, 0.8f, 0.85f), IconShape.Ore, Loc.T("Vytěžená v Dolech Kalethu (hornictví 5+)."));
            Catch("ore_gold", Loc.T("Zlatá ruda"), 4000, new Color(0.95f, 0.75f, 0.25f), IconShape.Ore, Loc.T("Vytěžená v Dolech Kalethu (hornictví 15+)."));
            AddItem(new ItemDef { id = "master_book", name = Loc.T("Kniha mistrovství"), type = ItemType.Book, price = 120000, maxStack = 50, color = new Color(0.85f, 0.2f, 0.35f), icon = IconShape.Book, desc = Loc.T("Použij a vyber dovednost na úrovni G6 až P2: zvýší ji o 1 (G6 → P1 … P2 → P3).") });
            // v0.26.0 (E4): drahokamy do otvorů ve výbavě, 3 stupně (3 stejné = vyšší stupeň)
            string[] gemDesc = { "", Loc.T("Přetáhni na zbraň nebo zbroj s volným otvorem. Tři stejné drahokamy sloučíš pravým tlačítkem na vyšší stupeň."), Loc.T("Nejvyšší stupeň drahokamu. Přetáhni na zbraň nebo zbroj s volným otvorem.") };
            for (int g = 0; g < GemKinds.Length; g++)
                for (int t = 1; t <= GemTiers; t++)
                {
                    var k = GemKinds[g];
                    AddItem(new ItemDef { id = GemId(k.key, t), name = Loc.T(k.name + " " + new string('I', t)), type = ItemType.Gem, price = GemPrice[t - 1], maxStack = 50,
                        color = Color.Lerp(k.color, Color.white, (t - 1) * 0.15f), icon = IconShape.Gem, baseBonus = k.bonus, baseBonusValue = k.values[t - 1], desc = gemDesc[t < GemTiers ? 1 : 2] });
                }
            AddItem(new ItemDef { id = "precious_gem", name = Loc.T("Cenný drahokam"), type = ItemType.Book, price = 25000, maxStack = 50, color = new Color(0.3f, 0.85f, 1f), icon = IconShape.Gem, desc = Loc.T("Použij a vyber dovednost na úrovni S10 až G5: zvýší ji o 1 (S10 → G1 … G5 → G6).") });
        }

        // ---------- v0.26.0 (E4): drahokamy ----------
        public struct GemKind { public string key, name; public BonusType bonus; public int[] values; public Color color; }
        public const int GemTiers = 3;
        static readonly int[] GemPrice = { 15000, 60000, 240000 };
        public static readonly GemKind[] GemKinds =
        {
            new GemKind { key = "ruby", name = "Rubín", bonus = BonusType.AttackValue, values = new[] { 12, 30, 60 }, color = new Color(0.9f, 0.15f, 0.2f) },
            new GemKind { key = "sapphire", name = "Safír", bonus = BonusType.Defense, values = new[] { 10, 25, 50 }, color = new Color(0.2f, 0.4f, 0.95f) },
            new GemKind { key = "emerald", name = "Smaragd", bonus = BonusType.MaxHP, values = new[] { 200, 500, 1100 }, color = new Color(0.15f, 0.8f, 0.35f) },
            new GemKind { key = "topaz", name = "Topaz", bonus = BonusType.CritChance, values = new[] { 1, 3, 6 }, color = new Color(1f, 0.75f, 0.15f) },
        };
        public static string GemId(string key, int tier) => "gem_" + key + "_" + tier;
        /// <summary>Stupeň drahokamu z id (gem_ruby_2 → 2), 0 = není drahokam.</summary>
        public static int GemTier(string id) => id != null && id.StartsWith("gem_") && int.TryParse(id.Substring(id.Length - 1), out int t) ? t : 0;

        static MobDef Mob(MobDef m) { Mobs[m.id] = m; return m; }

        static void InitMobs()
        {
            // Úroveň a EXP podle en-wiki, HP/útok/obrana odhad (viz decisions.md).
            Mob(new MobDef { id = "wild_dog", name = Loc.T("Toulavý šakal"), level = 1, hp = 100, atkMin = 14, atkMax = 18, def = 2, exp = 15, model = ModelKind.Dog, color = new Color(0.55f, 0.42f, 0.3f), scale = 0.8f, yangMin = 5, yangMax = 15 });
            Mob(new MobDef { id = "wolf", name = Loc.T("Stepní vlčák"), level = 3, hp = 190, atkMin = 20, atkMax = 26, def = 4, exp = 39, model = ModelKind.Wolf, color = new Color(0.5f, 0.48f, 0.45f), scale = 0.9f, yangMin = 10, yangMax = 25 });
            Mob(new MobDef { id = "alpha_wolf", name = Loc.T("Vůdce smečky"), level = 4, hp = 260, atkMin = 25, atkMax = 32, def = 6, exp = 51, model = ModelKind.Wolf, color = new Color(0.35f, 0.33f, 0.32f), scale = 1.05f, aggressive = true, yangMin = 12, yangMax = 30 });
            Mob(new MobDef { id = "blue_wolf", name = Loc.T("Mrazivý vlčák"), level = 6, hp = 380, atkMin = 32, atkMax = 40, def = 9, exp = 75, model = ModelKind.Wolf, color = new Color(0.35f, 0.45f, 0.65f), scale = 1f, aggressive = true, yangMin = 20, yangMax = 45 });
            Mob(new MobDef { id = "wild_boar", name = Loc.T("Kančí rypák"), level = 7, hp = 470, atkMin = 36, atkMax = 45, def = 11, exp = 87, model = ModelKind.Boar, color = new Color(0.4f, 0.3f, 0.22f), scale = 1f, yangMin = 25, yangMax = 50 });
            Mob(new MobDef { id = "alpha_blue_wolf", name = Loc.T("Ledový vůdce smečky"), level = 9, hp = 620, atkMin = 44, atkMax = 54, def = 14, exp = 111, model = ModelKind.Wolf, color = new Color(0.2f, 0.3f, 0.55f), scale = 1.15f, aggressive = true, yangMin = 30, yangMax = 60 });
            Mob(new MobDef { id = "red_boar", name = Loc.T("Ohnivý kňour"), level = 10, hp = 720, atkMin = 48, atkMax = 60, def = 16, exp = 148, model = ModelKind.Boar, color = new Color(0.55f, 0.22f, 0.15f), scale = 1.1f, aggressive = true, yangMin = 35, yangMax = 70 });
            Mob(new MobDef { id = "bear", name = Loc.T("Lesní brumlák"), level = 12, hp = 950, atkMin = 58, atkMax = 72, def = 20, exp = 170, model = ModelKind.Bear, color = new Color(0.35f, 0.25f, 0.18f), scale = 1f, attackRange = 2.5f, yangMin = 45, yangMax = 90 });
            Mob(new MobDef { id = "grey_wolf", name = Loc.T("Popelavý lovec"), level = 13, hp = 1050, atkMin = 62, atkMax = 76, def = 22, exp = 159, model = ModelKind.Wolf, color = new Color(0.62f, 0.62f, 0.62f), scale = 1.1f, aggressive = true, yangMin = 50, yangMax = 95 });
            Mob(new MobDef { id = "grizzly", name = Loc.T("Horský drtič"), level = 16, hp = 1450, atkMin = 76, atkMax = 94, def = 28, exp = 220, model = ModelKind.Bear, color = new Color(0.5f, 0.38f, 0.25f), scale = 1.2f, attackRange = 2.8f, aggressive = true, yangMin = 60, yangMax = 120 });
            Mob(new MobDef { id = "tiger", name = Loc.T("Pruhovaný slídil"), level = 18, hp = 1800, atkMin = 88, atkMax = 108, def = 32, exp = 365, model = ModelKind.Tiger, color = new Color(0.9f, 0.55f, 0.15f), scale = 1.1f, aggressive = true, moveSpeed = 5.5f, yangMin = 70, yangMax = 140 });
            Mob(new MobDef { id = "oath_soldier", name = Loc.T("Strážce Zlomené pečeti"), level = 19, hp = 2000, atkMin = 92, atkMax = 112, def = 36, exp = 380, model = ModelKind.Soldier, color = new Color(0.9f, 0.9f, 0.85f), scale = 1f, aggressive = true, isAnimal = false, yangMin = 90, yangMax = 180 });
            Mob(new MobDef { id = "white_tiger", name = Loc.T("Sněžný pruhoun"), level = 24, hp = 2900, atkMin = 115, atkMax = 140, def = 44, exp = 582, model = ModelKind.Tiger, color = new Color(0.92f, 0.92f, 0.95f), scale = 1.2f, aggressive = true, moveSpeed = 5.5f, yangMin = 110, yangMax = 220 });
            Mob(new MobDef { id = "oath_general", name = Loc.T("Velitel Zlomené pečeti"), level = 25, hp = 3600, atkMin = 125, atkMax = 150, def = 48, exp = 848, model = ModelKind.Soldier, color = new Color(0.85f, 0.75f, 0.3f), scale = 1.15f, aggressive = true, isAnimal = false, yangMin = 150, yangMax = 300 });

            // Bakra (druhá mapa, říše Jinno) – jména podle en-wiki, levely a čísla odhad
            Color savage = new Color(0.55f, 0.38f, 0.25f), bwind = new Color(0.18f, 0.2f, 0.28f), bestial = new Color(0.42f, 0.2f, 0.18f);
            Mob(new MobDef { id = "savage_minion", name = Loc.T("Pobuda Rudých tesáků"), level = 26, hp = 3300, atkMin = 120, atkMax = 145, def = 48, exp = 760, model = ModelKind.Soldier, color = savage, scale = 0.95f, aggressive = false, isAnimal = false, yangMin = 120, yangMax = 240 });
            Mob(new MobDef { id = "savage_infantry", name = Loc.T("Pěšák Rudých tesáků"), level = 29, hp = 4000, atkMin = 135, atkMax = 165, def = 54, exp = 819, model = ModelKind.Soldier, color = savage * 0.85f, scale = 1.05f, aggressive = true, isAnimal = false, yangMin = 140, yangMax = 280 });
            Mob(new MobDef { id = "savage_archer", name = Loc.T("Střelec Rudých tesáků"), level = 28, hp = 3000, atkMin = 125, atkMax = 150, def = 44, exp = 800, model = ModelKind.Soldier, color = new Color(0.5f, 0.45f, 0.25f), scale = 1f, aggressive = true, ranged = true, aggroRange = 13f, attackRange = 10f, attackCooldown = 2.2f, isAnimal = false, yangMin = 130, yangMax = 260 });
            Mob(new MobDef { id = "savage_general", name = Loc.T("Vojevůdce Rudých tesáků"), level = 33, hp = 5600, atkMin = 165, atkMax = 200, def = 64, exp = 1300, model = ModelKind.Soldier, color = new Color(0.65f, 0.3f, 0.15f), scale = 1.2f, aggressive = true, isAnimal = false, yangMin = 200, yangMax = 400 });
            Mob(new MobDef { id = "blackwind_soldier", name = Loc.T("Bojovník Popelavé mlhy"), level = 34, hp = 5800, atkMin = 170, atkMax = 205, def = 66, exp = 1500, model = ModelKind.Soldier, color = bwind, scale = 1.05f, aggressive = true, isAnimal = false, yangMin = 220, yangMax = 430 });
            Mob(new MobDef { id = "blackwind_archer", name = Loc.T("Střelec Popelavé mlhy"), level = 35, hp = 4800, atkMin = 175, atkMax = 210, def = 58, exp = 1550, model = ModelKind.Soldier, color = bwind * 1.3f, scale = 1f, aggressive = true, ranged = true, aggroRange = 13f, attackRange = 11f, attackCooldown = 2.2f, isAnimal = false, yangMin = 220, yangMax = 430 });
            Mob(new MobDef { id = "bestial_soldier", name = Loc.T("Válečník Kostěného klanu"), level = 38, hp = 7500, atkMin = 200, atkMax = 240, def = 76, exp = 2100, model = ModelKind.Soldier, color = bestial, scale = 1.15f, aggressive = true, horns = true, isAnimal = false, yangMin = 280, yangMax = 560 });
            Mob(new MobDef { id = "bestial_archer", name = Loc.T("Lovec Kostěného klanu"), level = 39, hp = 6200, atkMin = 205, atkMax = 245, def = 68, exp = 2150, model = ModelKind.Soldier, color = bestial * 1.2f, scale = 1.1f, aggressive = true, horns = true, ranged = true, aggroRange = 13f, attackRange = 12f, attackCooldown = 2.1f, isAnimal = false, yangMin = 280, yangMax = 560 });
            Mob(new MobDef { id = "bestial_maniac", name = Loc.T("Zuřivec Kostěného klanu"), level = 40, hp = 8800, atkMin = 220, atkMax = 265, def = 80, exp = 2500, model = ModelKind.Soldier, color = new Color(0.55f, 0.12f, 0.1f), scale = 1.2f, aggressive = true, horns = true, moveSpeed = 5.8f, attackCooldown = 1.2f, isAnimal = false, yangMin = 300, yangMax = 600 });

            // Údolí orků – Puertono (4. mapa, v0.9.0): čím blíž k chrámu uprostřed, tím silnější
            Color orcA = new Color(0.36f, 0.3f, 0.2f), orcB = new Color(0.42f, 0.16f, 0.12f), orcC = new Color(0.2f, 0.2f, 0.24f), orcD = new Color(0.3f, 0.12f, 0.3f);
            // Okraj údolí (Lv 35–40)
            Mob(new MobDef { id = "orc_scout", name = Loc.T("Orčí zvěd"), level = 36, hp = 7000, atkMin = 190, atkMax = 230, def = 72, exp = 2600, model = ModelKind.Soldier, color = orcA, scale = 1.05f, aggressive = true, orc = true, isAnimal = false, moveSpeed = 5.2f, yangMin = 260, yangMax = 520 });
            Mob(new MobDef { id = "orc_slinger", name = Loc.T("Orčí prakovník"), level = 37, hp = 6000, atkMin = 195, atkMax = 235, def = 64, exp = 2800, model = ModelKind.Soldier, color = orcA * 1.2f, scale = 1.05f, aggressive = true, orc = true, ranged = true, aggroRange = 13f, attackRange = 11f, attackCooldown = 2.1f, isAnimal = false, yangMin = 270, yangMax = 540 });
            Mob(new MobDef { id = "orc_warrior", name = Loc.T("Orčí válečník"), level = 39, hp = 8600, atkMin = 210, atkMax = 255, def = 80, exp = 3200, model = ModelKind.Soldier, color = orcA * 0.8f, scale = 1.2f, aggressive = true, orc = true, isAnimal = false, yangMin = 300, yangMax = 600 });
            // Totemová rokle (Lv 41–45)
            Mob(new MobDef { id = "orc_hunter", name = Loc.T("Orčí lovec"), level = 41, hp = 8200, atkMin = 225, atkMax = 270, def = 78, exp = 3700, model = ModelKind.Soldier, color = new Color(0.32f, 0.36f, 0.2f), scale = 1.1f, aggressive = true, orc = true, ranged = true, aggroRange = 13f, attackRange = 12f, attackCooldown = 2.0f, isAnimal = false, yangMin = 320, yangMax = 640 });
            Mob(new MobDef { id = "orc_berserker", name = Loc.T("Orčí berserkr"), level = 43, hp = 10500, atkMin = 245, atkMax = 295, def = 86, exp = 4300, model = ModelKind.Soldier, color = orcB, scale = 1.25f, aggressive = true, orc = true, moveSpeed = 6f, attackCooldown = 1.2f, isAnimal = false, yangMin = 350, yangMax = 700 });
            Mob(new MobDef { id = "orc_shaman", name = Loc.T("Orčí šaman"), level = 44, hp = 8800, atkMin = 255, atkMax = 305, def = 80, exp = 4600, model = ModelKind.Soldier, color = new Color(0.22f, 0.3f, 0.36f), scale = 1.1f, aggressive = true, orc = true, ranged = true, aggroRange = 13f, attackRange = 11f, attackCooldown = 2.3f, isAnimal = false, yangMin = 360, yangMax = 720 });
            // Tábořiště Krvavých klů (Lv 46–50)
            Mob(new MobDef { id = "orc_brute", name = Loc.T("Orčí drtič"), level = 46, hp = 16000, atkMin = 275, atkMax = 335, def = 96, exp = 5300, model = ModelKind.Ape, color = new Color(0.3f, 0.4f, 0.22f), scale = 1.45f, aggressive = true, isAnimal = false, attackRange = 2.8f, attackCooldown = 2.0f, moveSpeed = 3.8f, yangMin = 420, yangMax = 840 });
            Mob(new MobDef { id = "orc_veteran", name = Loc.T("Orčí veterán"), level = 48, hp = 13500, atkMin = 285, atkMax = 340, def = 100, exp = 6200, model = ModelKind.Soldier, color = orcC, scale = 1.3f, aggressive = true, orc = true, isAnimal = false, yangMin = 420, yangMax = 840 });
            Mob(new MobDef { id = "orc_raider", name = Loc.T("Orčí nájezdník"), level = 49, hp = 12000, atkMin = 295, atkMax = 350, def = 96, exp = 6700, model = ModelKind.Soldier, color = orcB * 0.8f, scale = 1.2f, aggressive = true, orc = true, ranged = true, aggroRange = 13f, attackRange = 12f, attackCooldown = 1.9f, isAnimal = false, yangMin = 440, yangMax = 880 });
            // Chrámové předhůří (Lv 51–55) – kolem chrámu, menší dosah agrese, ať se dá projít z nádvoří po cestách
            Mob(new MobDef { id = "orc_templar", name = Loc.T("Chrámový strážce orků"), level = 51, hp = 17000, atkMin = 320, atkMax = 385, def = 112, exp = 14500, model = ModelKind.Soldier, color = orcD, scale = 1.35f, aggressive = true, orc = true, aggroRange = 7f, isAnimal = false, yangMin = 500, yangMax = 1000 });
            Mob(new MobDef { id = "orc_blood_priest", name = Loc.T("Krvavý kněz"), level = 52, hp = 14000, atkMin = 335, atkMax = 400, def = 104, exp = 14500, model = ModelKind.Soldier, color = new Color(0.45f, 0.08f, 0.1f), scale = 1.2f, aggressive = true, orc = true, ranged = true, aggroRange = 10f, attackRange = 11f, attackCooldown = 2.2f, isAnimal = false, yangMin = 520, yangMax = 1040 });
            Mob(new MobDef { id = "orc_doombringer", name = Loc.T("Zhoubce chrámu"), level = 54, hp = 21000, atkMin = 350, atkMax = 420, def = 120, exp = 18000, model = ModelKind.Soldier, color = new Color(0.12f, 0.1f, 0.12f), scale = 1.45f, aggressive = true, orc = true, aggroRange = 7f, attackCooldown = 1.4f, isAnimal = false, yangMin = 560, yangMax = 1120 });
            Mob(new MobDef { id = "boss_orc_warlord", name = Loc.T("Gorthak, vojevůdce orků"), level = 50, hp = 160000, atkMin = 360, atkMax = 450, def = 115, exp = 400000, model = ModelKind.Soldier, color = new Color(0.25f, 0.08f, 0.06f), scale = 2.1f, aggressive = true, isBoss = true, orc = true, isAnimal = false, attackRange = 3.6f, attackCooldown = 1.8f, aggroRange = 14f, summonId = "orc_veteran", yangMin = 60000, yangMax = 100000 });

            // Popelavá pláň – přechodové pásmo na SZ okraji údolí (Lv 50–55, v0.10): tady hráč doroste na vstup do chrámu
            Color ash = new Color(0.25f, 0.2f, 0.18f);
            Mob(new MobDef { id = "orc_ash_guard", name = Loc.T("Strážce spáleniště"), level = 50, hp = 17500, atkMin = 322, atkMax = 385, def = 111, exp = 14500, model = ModelKind.Soldier, color = ash, scale = 1.3f, aggressive = true, orc = true, isAnimal = false, yangMin = 500, yangMax = 1000 });
            Mob(new MobDef { id = "orc_ash_archer", name = Loc.T("Střelec spáleniště"), level = 51, hp = 14500, atkMin = 330, atkMax = 394, def = 105, exp = 14500, model = ModelKind.Soldier, color = ash * 1.35f, scale = 1.15f, aggressive = true, orc = true, ranged = true, aggroRange = 13f, attackRange = 12f, attackCooldown = 2.0f, isAnimal = false, yangMin = 500, yangMax = 1000 });
            Mob(new MobDef { id = "orc_ravager", name = Loc.T("Orčí pustošitel"), level = 53, hp = 21000, atkMin = 345, atkMax = 412, def = 117, exp = 17500, model = ModelKind.Soldier, color = new Color(0.36f, 0.12f, 0.08f), scale = 1.4f, aggressive = true, orc = true, moveSpeed = 5.6f, attackCooldown = 1.3f, isAnimal = false, yangMin = 540, yangMax = 1080 });

            // Zapečetěný chrám (5. mapa, v0.10) – 1. patro Síně stráží (Lv 51–56, v0.29.0 celý chrám 50–60)
            Mob(new MobDef { id = "temple_acolyte", name = Loc.T("Chrámový akolyta"), level = 51, hp = 17000, atkMin = 325, atkMax = 388, def = 109, exp = 14800, model = ModelKind.Soldier, color = new Color(0.32f, 0.1f, 0.12f), scale = 1.2f, aggressive = true, orc = true, aggroRange = 11f, isAnimal = false, yangMin = 520, yangMax = 1040 });
            Mob(new MobDef { id = "temple_priest", name = Loc.T("Orčí kněz chrámu"), level = 53, hp = 16000, atkMin = 340, atkMax = 405, def = 108, exp = 15800, model = ModelKind.Soldier, color = new Color(0.5f, 0.06f, 0.08f), scale = 1.2f, aggressive = true, orc = true, ranged = true, aggroRange = 12f, attackRange = 11f, attackCooldown = 2.2f, isAnimal = false, yangMin = 560, yangMax = 1120 });
            Mob(new MobDef { id = "stone_guardian", name = Loc.T("Kamenný strážce"), level = 54, hp = 24000, atkMin = 352, atkMax = 420, def = 119, exp = 19500, model = ModelKind.Golem, color = new Color(0.36f, 0.34f, 0.38f), scale = 1.15f, aggressive = true, aggroRange = 10f, isAnimal = false, attackRange = 2.6f, attackCooldown = 2.0f, moveSpeed = 3.8f, yangMin = 600, yangMax = 1200 });
            Mob(new MobDef { id = "stone_elder", name = Loc.T("Prastarý strážce"), level = 56, hp = 29500, atkMin = 368, atkMax = 440, def = 127, exp = 23000, model = ModelKind.Golem, color = new Color(0.3f, 0.28f, 0.3f), scale = 1.4f, aggressive = true, aggroRange = 10f, isAnimal = false, attackRange = 3f, attackCooldown = 2.1f, moveSpeed = 3.6f, yangMin = 650, yangMax = 1300 });
            // 2. patro Pasti (Lv 55–59)
            Mob(new MobDef { id = "rune_warden", name = Loc.T("Runový dozorce"), level = 55, hp = 23500, atkMin = 362, atkMax = 432, def = 123, exp = 18800, model = ModelKind.Soldier, color = new Color(0.2f, 0.16f, 0.2f), scale = 1.35f, aggressive = true, orc = true, aggroRange = 11f, isAnimal = false, yangMin = 700, yangMax = 1400 });
            Mob(new MobDef { id = "flame_priest", name = Loc.T("Plamenný kněz"), level = 56, hp = 20500, atkMin = 372, atkMax = 444, def = 119, exp = 19200, model = ModelKind.Soldier, color = new Color(0.62f, 0.2f, 0.06f), scale = 1.25f, aggressive = true, orc = true, ranged = true, aggroRange = 12f, attackRange = 11f, attackCooldown = 2.1f, isAnimal = false, yangMin = 740, yangMax = 1480 });
            Mob(new MobDef { id = "obsidian_golem", name = Loc.T("Obsidiánový kolos"), level = 57, hp = 34000, atkMin = 385, atkMax = 460, def = 137, exp = 25500, model = ModelKind.Golem, color = new Color(0.16f, 0.14f, 0.18f), scale = 1.55f, aggressive = true, aggroRange = 10f, isAnimal = false, attackRange = 3.2f, attackCooldown = 2.2f, moveSpeed = 3.5f, yangMin = 800, yangMax = 1600 });
            Mob(new MobDef { id = "temple_reaper", name = Loc.T("Chrámový žnec"), level = 59, hp = 29500, atkMin = 402, atkMax = 480, def = 138, exp = 24000, model = ModelKind.Soldier, color = new Color(0.12f, 0.08f, 0.1f), scale = 1.4f, aggressive = true, orc = true, horns = true, aggroRange = 12f, moveSpeed = 6.2f, attackCooldown = 1.2f, isAnimal = false, yangMin = 850, yangMax = 1700 });
            // 3. patro Svatyně – boss (Lv 60): fáze podle HP řídí Temple.BossUpdate, odolnost podle počtu hráčů v chrámu
            // v0.24.0 (L2): světový boss Přístavu Kaleth – písečný kolos, na kterého je potřeba víc hráčů
            Mob(new MobDef { id = "boss_sand_colossus", name = Loc.T("Sahrun, písečný kolos"), level = 60, hp = 900000, atkMin = 480, atkMax = 600, def = 150, exp = 2500000, model = ModelKind.Golem, color = new Color(0.78f, 0.64f, 0.42f), scale = 2.8f, aggressive = true, isBoss = true, isAnimal = false, attackRange = 4.6f, attackCooldown = 2.2f, aggroRange = 16f, moveSpeed = 3.6f, yangMin = 150000, yangMax = 250000 });
            Mob(new MobDef { id = "boss_temple", name = Loc.T("Kharzul, strážce pečeti"), level = 60, hp = 300000, atkMin = 490, atkMax = 600, def = 152, exp = 1150000, model = ModelKind.TempleBoss, color = new Color(0.2f, 0.16f, 0.2f), scale = 2.2f, aggressive = true, isBoss = true, isAnimal = false, attackRange = 4.2f, attackCooldown = 2.0f, aggroRange = 18f, moveSpeed = 4.2f, summonId = "stone_guardian", yangMin = 150000, yangMax = 250000 });

            // v0.29.0 (L2): Les šepotů (Lv 60–73) – od okraje ke kořenům; „dormant“ = spící strom, probudí se, až někdo projde blízko
            Mob(new MobDef { id = "wood_sprout", name = Loc.T("Procitlý pařez"), level = 60, hp = 29000, atkMin = 405, atkMax = 484, def = 140, exp = 21000, model = ModelKind.Treant, color = new Color(0.42f, 0.31f, 0.21f), scale = 0.55f, aggressive = true, dormant = true, aggroRange = 7f, isAnimal = false, attackCooldown = 1.5f, moveSpeed = 4.6f, yangMin = 860, yangMax = 1720 });
            Mob(new MobDef { id = "wood_wolf", name = Loc.T("Mechový vlk"), level = 61, hp = 27500, atkMin = 414, atkMax = 494, def = 139, exp = 21300, model = ModelKind.Wolf, color = new Color(0.26f, 0.36f, 0.2f), scale = 1.35f, aggressive = true, aggroRange = 10f, moveSpeed = 6.2f, attackCooldown = 1.2f, yangMin = 880, yangMax = 1760 });
            Mob(new MobDef { id = "wood_ghost", name = Loc.T("Šeptající duch"), level = 63, hp = 28000, atkMin = 430, atkMax = 512, def = 142, exp = 22000, model = ModelKind.Ghost, color = new Color(0.5f, 0.78f, 0.76f), scale = 1.0f, aggressive = true, aggroRange = 11f, isAnimal = false, moveSpeed = 5.4f, attackCooldown = 1.5f, yangMin = 920, yangMax = 1840 });
            Mob(new MobDef { id = "wood_boar", name = Loc.T("Houbový kanec"), level = 64, hp = 36000, atkMin = 438, atkMax = 522, def = 152, exp = 23000, model = ModelKind.Boar, color = new Color(0.4f, 0.26f, 0.24f), scale = 1.5f, aggressive = true, aggroRange = 9f, moveSpeed = 5.6f, yangMin = 940, yangMax = 1880 });
            Mob(new MobDef { id = "wood_sporeling", name = Loc.T("Výtrusník"), level = 65, hp = 31500, atkMin = 444, atkMax = 528, def = 150, exp = 22800, model = ModelKind.Sporeling, color = new Color(0.62f, 0.2f, 0.3f), scale = 1.05f, aggressive = true, ranged = true, aggroRange = 12f, attackRange = 10f, attackCooldown = 2.1f, isAnimal = false, moveSpeed = 3.8f, yangMin = 960, yangMax = 1920 });
            Mob(new MobDef { id = "wood_wisp", name = Loc.T("Bludička"), level = 66, hp = 28500, atkMin = 452, atkMax = 538, def = 146, exp = 23000, model = ModelKind.Wisp, color = new Color(0.45f, 1f, 0.82f), scale = 1.0f, aggressive = true, ranged = true, aggroRange = 12f, attackRange = 11f, attackCooldown = 1.9f, isAnimal = false, moveSpeed = 5.8f, yangMin = 980, yangMax = 1960 });
            Mob(new MobDef { id = "wood_drowned", name = Loc.T("Utopenec z mokřadu"), level = 68, hp = 41000, atkMin = 466, atkMax = 555, def = 163, exp = 25000, model = ModelKind.Ghost, color = new Color(0.42f, 0.55f, 0.34f), scale = 1.15f, aggressive = true, aggroRange = 10f, isAnimal = false, moveSpeed = 4.6f, attackCooldown = 1.6f, yangMin = 1020, yangMax = 2040 });
            Mob(new MobDef { id = "wood_treant", name = Loc.T("Živý strom"), level = 69, hp = 52000, atkMin = 476, atkMax = 566, def = 176, exp = 27500, model = ModelKind.Treant, color = new Color(0.42f, 0.31f, 0.21f), scale = 1.0f, aggressive = true, dormant = true, aggroRange = 7f, isAnimal = false, attackRange = 3.2f, attackCooldown = 2f, moveSpeed = 3.8f, yangMin = 1060, yangMax = 2120 });
            Mob(new MobDef { id = "wood_bear", name = Loc.T("Prastarý medvěd"), level = 70, hp = 50000, atkMin = 484, atkMax = 576, def = 172, exp = 27000, model = ModelKind.Bear, color = new Color(0.24f, 0.22f, 0.16f), scale = 1.7f, aggressive = true, aggroRange = 10f, attackRange = 2.8f, moveSpeed = 5.2f, yangMin = 1100, yangMax = 2200 });
            Mob(new MobDef { id = "wood_banshee", name = Loc.T("Kvílející přízrak"), level = 71, hp = 40000, atkMin = 490, atkMax = 584, def = 165, exp = 26500, model = ModelKind.Ghost, color = new Color(0.72f, 0.66f, 0.9f), scale = 1.1f, aggressive = true, ranged = true, aggroRange = 13f, attackRange = 11f, attackCooldown = 2f, isAnimal = false, moveSpeed = 4.8f, yangMin = 1120, yangMax = 2240 });
            Mob(new MobDef { id = "wood_elder", name = Loc.T("Prastarý kořenáč"), level = 73, hp = 64000, atkMin = 506, atkMax = 603, def = 186, exp = 31500, model = ModelKind.Treant, color = new Color(0.3f, 0.25f, 0.2f), scale = 1.3f, aggressive = true, dormant = true, aggroRange = 8f, isAnimal = false, attackRange = 3.8f, attackCooldown = 2.2f, moveSpeed = 3.6f, yangMin = 1180, yangMax = 2360 });
            Mob(new MobDef { id = "elite_morwen", name = Loc.T("Morwen, šepot mlhy"), level = 72, hp = 235000, atkMin = 520, atkMax = 620, def = 172, exp = 190000, model = ModelKind.Ghost, color = new Color(0.62f, 0.86f, 0.95f), scale = 1.9f, aggressive = true, elite = true, aggroRange = 12f, isAnimal = false, attackRange = 3.4f, moveSpeed = 5.2f, attackCooldown = 1.4f, yangMin = 30000, yangMax = 60000 });
            // Strom duší (dungeon, Lv 71–75)
            Mob(new MobDef { id = "soul_keeper", name = Loc.T("Strážce větví"), level = 71, hp = 46000, atkMin = 492, atkMax = 586, def = 174, exp = 28000, model = ModelKind.Sporeling, color = new Color(0.24f, 0.45f, 0.5f), scale = 1.25f, aggressive = true, aggroRange = 11f, isAnimal = false, attackRange = 2.4f, moveSpeed = 5f, attackCooldown = 1.4f, yangMin = 1150, yangMax = 2300 });
            Mob(new MobDef { id = "soul_archer", name = Loc.T("Bludný plamínek"), level = 72, hp = 38500, atkMin = 498, atkMax = 593, def = 166, exp = 27500, model = ModelKind.Wisp, color = new Color(0.5f, 0.85f, 1f), scale = 1.2f, aggressive = true, ranged = true, aggroRange = 13f, attackRange = 12f, attackCooldown = 1.9f, isAnimal = false, moveSpeed = 5.8f, yangMin = 1150, yangMax = 2300 });
            Mob(new MobDef { id = "soul_treant", name = Loc.T("Korunní kořenáč"), level = 73, hp = 66000, atkMin = 506, atkMax = 603, def = 186, exp = 32500, model = ModelKind.Treant, color = new Color(0.2f, 0.32f, 0.3f), scale = 1.15f, aggressive = true, aggroRange = 10f, isAnimal = false, attackRange = 3.4f, attackCooldown = 2f, moveSpeed = 4f, yangMin = 1250, yangMax = 2500 });
            Mob(new MobDef { id = "boss_forest", name = Loc.T("Eldrun, strážce lesa"), level = 75, hp = 520000, atkMin = 600, atkMax = 730, def = 182, exp = 2300000, model = ModelKind.ForestBoss, color = new Color(0.36f, 0.34f, 0.3f), scale = 1.75f, aggressive = true, isBoss = true, isAnimal = false, attackRange = 4.4f, attackCooldown = 2f, aggroRange = 18f, moveSpeed = 4.2f, summonId = "soul_keeper", yangMin = 150000, yangMax = 260000 });
            Mob(new MobDef { id = "metin_whisper", name = Loc.T("Fuanoh Šepotu"), level = 65, hp = 150000, def = 172, exp = 130000, model = ModelKind.Metin, color = new Color(0.24f, 0.3f, 0.22f), isMetin = true, isAnimal = false, yangMin = 58500, yangMax = 104000, metinSpawns = new[] { "wood_ghost", "wood_wolf", "wood_sporeling" } });
            Mob(new MobDef { id = "metin_roots", name = Loc.T("Fuanoh Kořenů"), level = 71, hp = 190000, def = 190, exp = 165000, model = ModelKind.Metin, color = new Color(0.26f, 0.19f, 0.13f), isMetin = true, isAnimal = false, yangMin = 63900, yangMax = 113600, metinSpawns = new[] { "wood_bear", "wood_banshee", "wood_drowned" } });

            // Bossové
            Mob(new MobDef { id = "boss_bestial_captain", name = Loc.T("Náčelník Kostěného klanu"), level = 42, hp = 70000, atkMin = 260, atkMax = 330, def = 90, exp = 60000, model = ModelKind.Soldier, color = new Color(0.3f, 0.08f, 0.08f), scale = 1.9f, aggressive = true, isBoss = true, horns = true, isAnimal = false, attackRange = 3.5f, attackCooldown = 1.8f, aggroRange = 14f, summonId = "bestial_soldier", yangMin = 20000, yangMax = 40000 });
            Mob(new MobDef { id = "boss_wolf_king", name = Loc.T("Stříbrohřbet, pán smečky"), level = 15, hp = 14000, atkMin = 90, atkMax = 120, def = 30, exp = 4500, model = ModelKind.Wolf, color = new Color(0.15f, 0.15f, 0.2f), scale = 2.4f, aggressive = true, isBoss = true, attackRange = 3.8f, attackCooldown = 2.0f, aggroRange = 14f, yangMin = 3000, yangMax = 6000 });
            Mob(new MobDef { id = "boss_rock_ape", name = Loc.T("Skalní kolos"), level = 25, hp = 32000, atkMin = 160, atkMax = 210, def = 55, exp = 23104, model = ModelKind.Ape, color = new Color(0.45f, 0.42f, 0.4f), scale = 2.6f, aggressive = true, isBoss = true, isAnimal = false, attackRange = 4.2f, attackCooldown = 2.2f, aggroRange = 14f, moveSpeed = 4f, yangMin = 8000, yangMax = 15000 });

            // Podzemí Nevreth (dungeon za Teleportérem, Lv 20+)
            var nev = new Color(0.32f, 0.3f, 0.42f);
            Mob(new MobDef { id = "nev_shade_wolf", name = Loc.T("Stínový vlk"), level = 22, hp = 2600, atkMin = 105, atkMax = 125, def = 38, exp = 520, model = ModelKind.Wolf, color = new Color(0.25f, 0.22f, 0.34f), scale = 1.15f, aggressive = true, aggroRange = 10f, yangMin = 120, yangMax = 220 });
            Mob(new MobDef { id = "nev_warden", name = Loc.T("Strážce Nevrethu"), level = 24, hp = 3400, atkMin = 118, atkMax = 140, def = 46, exp = 760, model = ModelKind.Soldier, color = nev, scale = 1.05f, aggressive = true, isAnimal = false, yangMin = 150, yangMax = 280 });
            Mob(new MobDef { id = "nev_archer", name = Loc.T("Lučištník Nevrethu"), level = 24, hp = 2800, atkMin = 110, atkMax = 132, def = 38, exp = 700, model = ModelKind.Soldier, color = nev * 1.25f, scale = 1f, aggressive = true, ranged = true, aggroRange = 12f, attackRange = 10f, attackCooldown = 2.2f, isAnimal = false, yangMin = 150, yangMax = 280 });
            Mob(new MobDef { id = "nev_brute", name = Loc.T("Kamenný drtič"), level = 26, hp = 7500, atkMin = 140, atkMax = 175, def = 55, exp = 1900, model = ModelKind.Ape, color = new Color(0.34f, 0.32f, 0.38f), scale = 1.35f, aggressive = true, isAnimal = false, attackRange = 2.6f, attackCooldown = 2.0f, moveSpeed = 3.6f, yangMin = 400, yangMax = 800 });
            Mob(new MobDef { id = "boss_nevreth", name = Loc.T("Morvak, pán Nevrethu"), level = 28, hp = 52000, atkMin = 175, atkMax = 225, def = 62, exp = 60000, model = ModelKind.Soldier, color = new Color(0.22f, 0.18f, 0.28f), scale = 1.9f, aggressive = true, isBoss = true, isAnimal = false, horns = true, summonId = "nev_shade_wolf", attackRange = 3.2f, attackCooldown = 2.0f, aggroRange = 14f, moveSpeed = 4.2f, yangMin = 30000, yangMax = 50000 });

            // v0.19.0 (H2): Doly Černé rudy (časovka pro partu, Lv 35+) – Kostěný klan tu těží rudu pro orky
            var mineC = new Color(0.34f, 0.26f, 0.2f);
            Mob(new MobDef { id = "mine_digger", name = Loc.T("Kopáč Kostěného klanu"), level = 36, hp = 6800, atkMin = 190, atkMax = 230, def = 72, exp = 2400, model = ModelKind.Soldier, color = mineC, scale = 1.1f, aggressive = true, horns = true, isAnimal = false, aggroRange = 10f, yangMin = 260, yangMax = 520 });
            Mob(new MobDef { id = "mine_slinger", name = Loc.T("Vrhač z dolů"), level = 37, hp = 5600, atkMin = 195, atkMax = 235, def = 64, exp = 2400, model = ModelKind.Soldier, color = mineC * 1.25f, scale = 1.05f, aggressive = true, horns = true, ranged = true, aggroRange = 13f, attackRange = 11f, attackCooldown = 2.1f, isAnimal = false, yangMin = 260, yangMax = 520 });
            Mob(new MobDef { id = "ore_golem", name = Loc.T("Rudný golem"), level = 39, hp = 16000, atkMin = 230, atkMax = 280, def = 92, exp = 6200, model = ModelKind.Golem, color = new Color(0.22f, 0.18f, 0.26f), scale = 1.3f, aggressive = true, aggroRange = 9f, isAnimal = false, attackRange = 2.8f, attackCooldown = 2.1f, moveSpeed = 3.5f, yangMin = 500, yangMax = 1000 });
            Mob(new MobDef { id = "mine_overseer", name = Loc.T("Dozorce dolů"), level = 40, hp = 11500, atkMin = 225, atkMax = 275, def = 84, exp = 4400, model = ModelKind.Soldier, color = new Color(0.45f, 0.16f, 0.12f), scale = 1.3f, aggressive = true, horns = true, isAnimal = false, moveSpeed = 5f, attackCooldown = 1.4f, yangMin = 400, yangMax = 800 });
            Mob(new MobDef { id = "boss_mine", name = Loc.T("Hrudar, pán Černé rudy"), level = 42, hp = 110000, atkMin = 265, atkMax = 335, def = 92, exp = 90000, model = ModelKind.Soldier, color = new Color(0.2f, 0.15f, 0.18f), scale = 2f, aggressive = true, isBoss = true, horns = true, isAnimal = false, summonId = "mine_digger", attackRange = 3.4f, attackCooldown = 1.9f, aggroRange = 14f, moveSpeed = 4.2f, yangMin = 30000, yangMax = 50000 });

            // Metin kameny
            Mob(new MobDef { id = "metin_sorrow", name = Loc.T("Fuanoh Ozvěny"), level = 5, hp = 3000, def = 5, exp = 500, model = ModelKind.Metin, color = new Color(0.35f, 0.35f, 0.4f), isMetin = true, isAnimal = false, yangMin = 300, yangMax = 700, metinSpawns = new[] { "wild_dog", "wolf", "alpha_wolf" } });
            Mob(new MobDef { id = "metin_combat", name = Loc.T("Fuanoh Hněvu"), level = 10, hp = 6500, def = 12, exp = 1100, model = ModelKind.Metin, color = new Color(0.3f, 0.32f, 0.45f), isMetin = true, isAnimal = false, yangMin = 700, yangMax = 1500, metinSpawns = new[] { "blue_wolf", "wild_boar", "alpha_blue_wolf" } });
            Mob(new MobDef { id = "metin_battle", name = Loc.T("Fuanoh Bouře"), level = 15, hp = 11000, def = 20, exp = 2200, model = ModelKind.Metin, color = new Color(0.45f, 0.28f, 0.25f), isMetin = true, isAnimal = false, yangMin = 1500, yangMax = 3000, metinSpawns = new[] { "red_boar", "bear", "grey_wolf" } });
            Mob(new MobDef { id = "metin_greed", name = Loc.T("Fuanoh Hladu"), level = 20, hp = 17000, def = 30, exp = 4000, model = ModelKind.Metin, color = new Color(0.4f, 0.38f, 0.2f), isMetin = true, isAnimal = false, yangMin = 3000, yangMax = 6000, metinSpawns = new[] { "grizzly", "tiger", "oath_soldier" } });

            Mob(new MobDef { id = "metin_black", name = Loc.T("Fuanoh Popela"), level = 25, hp = 22000, def = 40, exp = 6500, model = ModelKind.Metin, color = new Color(0.12f, 0.12f, 0.14f), isMetin = true, isAnimal = false, yangMin = 5000, yangMax = 9000, metinSpawns = new[] { "savage_minion", "savage_infantry", "savage_archer" } });
            Mob(new MobDef { id = "metin_darkness", name = Loc.T("Fuanoh Soumraku"), level = 30, hp = 30000, def = 52, exp = 10000, model = ModelKind.Metin, color = new Color(0.16f, 0.1f, 0.22f), isMetin = true, isAnimal = false, yangMin = 8000, yangMax = 14000, metinSpawns = new[] { "savage_general", "blackwind_soldier", "blackwind_archer" } });
            Mob(new MobDef { id = "metin_jealousy", name = Loc.T("Fuanoh Šílenství"), level = 35, hp = 40000, def = 64, exp = 15000, model = ModelKind.Metin, color = new Color(0.12f, 0.25f, 0.14f), isMetin = true, isAnimal = false, yangMin = 12000, yangMax = 20000, metinSpawns = new[] { "bestial_soldier", "bestial_archer", "bestial_maniac" } });

            // kameny Údolí orků
            Mob(new MobDef { id = "metin_war", name = Loc.T("Fuanoh Války"), level = 38, hp = 48000, def = 70, exp = 22000, model = ModelKind.Metin, color = new Color(0.3f, 0.22f, 0.16f), isMetin = true, isAnimal = false, yangMin = 14000, yangMax = 24000, metinSpawns = new[] { "orc_scout", "orc_slinger", "orc_warrior" } });
            Mob(new MobDef { id = "metin_blood", name = Loc.T("Fuanoh Krve"), level = 43, hp = 60000, def = 84, exp = 32000, model = ModelKind.Metin, color = new Color(0.32f, 0.08f, 0.08f), isMetin = true, isAnimal = false, yangMin = 18000, yangMax = 30000, metinSpawns = new[] { "orc_hunter", "orc_berserker", "orc_shaman" } });
            Mob(new MobDef { id = "metin_ruin", name = Loc.T("Fuanoh Zkázy"), level = 48, hp = 76000, def = 98, exp = 45000, model = ModelKind.Metin, color = new Color(0.22f, 0.24f, 0.2f), isMetin = true, isAnimal = false, yangMin = 24000, yangMax = 38000, metinSpawns = new[] { "orc_veteran", "orc_raider", "orc_veteran" } });
            Mob(new MobDef { id = "metin_ash", name = Loc.T("Fuanoh Spáleniště"), level = 54, hp = 105000, def = 117, exp = 85000, model = ModelKind.Metin, color = new Color(0.3f, 0.18f, 0.12f), isMetin = true, isAnimal = false, yangMin = 34000, yangMax = 54000, metinSpawns = new[] { "orc_ash_guard", "orc_ash_archer", "orc_ravager" } });
            Mob(new MobDef { id = "metin_temple", name = Loc.T("Fuanoh Chrámu"), level = 57, hp = 118000, def = 126, exp = 100000, model = ModelKind.Metin, color = new Color(0.35f, 0.05f, 0.08f), isMetin = true, isAnimal = false, yangMin = 45000, yangMax = 70000, metinSpawns = new[] { "rune_warden", "flame_priest", "obsidian_golem" } });
            Mob(new MobDef { id = "metin_curse", name = Loc.T("Fuanoh Prokletí"), level = 53, hp = 95000, def = 112, exp = 78000, model = ModelKind.Metin, color = new Color(0.16f, 0.08f, 0.2f), isMetin = true, isAnimal = false, yangMin = 30000, yangMax = 48000, metinSpawns = new[] { "orc_templar", "orc_blood_priest", "orc_templar" } });

            // v0.20.0 (Q2): elitní nepřátelé pro úkoly – stojí ve svém doupěti s doprovodem, obnoví se po 2 minutách
            Mob(new MobDef { id = "elite_grar", name = Loc.T("Jednooký Grar"), level = 11, hp = 4200, atkMin = 62, atkMax = 74, def = 20, exp = 700, model = ModelKind.Wolf, color = new Color(0.32f, 0.34f, 0.42f), scale = 1.75f, aggressive = true, elite = true, aggroRange = 11f, yangMin = 400, yangMax = 800 });
            Mob(new MobDef { id = "elite_vargas", name = Loc.T("Popelavý Vargas"), level = 35, hp = 38000, atkMin = 215, atkMax = 255, def = 74, exp = 9500, model = ModelKind.Soldier, color = new Color(0.25f, 0.24f, 0.26f), scale = 1.35f, aggressive = true, elite = true, isAnimal = false, aggroRange = 11f, yangMin = 3000, yangMax = 6000 });
            Mob(new MobDef { id = "elite_ugrash", name = Loc.T("Krvavý Ugrash"), level = 49, hp = 88000, atkMin = 330, atkMax = 390, def = 108, exp = 40000, model = ModelKind.Soldier, color = new Color(0.45f, 0.12f, 0.1f), scale = 1.6f, aggressive = true, elite = true, orc = true, isAnimal = false, aggroRange = 12f, yangMin = 8000, yangMax = 15000 });

            // Drop tabulky
            foreach (var m in Mobs.Values)
            {
                m.drops.Add(new DropEntry("red_potion_s", m.isMetin ? 1f : 0.10f, 1, m.isMetin ? 5 : 2));
                if (m.level >= 5) m.drops.Add(new DropEntry("blue_potion_s", 0.05f));
                if (m.level >= 10) m.drops.Add(new DropEntry("red_potion_m", 0.05f));
                // v0.12: elixíry Hbitosti a Pohyblivosti – vzácné, velikost podle levelu monstra (kameny častěji)
                {
                    string es = m.level >= 50 ? "l" : m.level >= 30 ? "m" : m.level >= 10 ? "s" : null;
                    if (es != null)
                    {
                        float ech = m.isMetin || m.isBoss ? 0.12f : 0.006f;
                        m.drops.Add(new DropEntry("green_potion_" + es, ech));
                        m.drops.Add(new DropEntry("purple_potion_" + es, ech));
                    }
                }
                m.drops.Add(new DropEntry("town_scroll", 0.01f));
                // v0.19.0: v Dolech Černé rudy padá ruda (úkol „Obchod se střepy“ a vylepšování)
                if (m.id.StartsWith("mine_") || m.id == "ore_golem") m.drops.Add(new DropEntry("mat_black_ore", 0.25f));
                if (m.id == "boss_mine") m.drops.Add(new DropEntry("mat_black_ore", 1f, 3, 6));
                if (m.elite)
                {
                    m.drops.Add(new DropEntry("skill_book", 0.35f));
                    m.drops.Add(new DropEntry(RefineMatByLevel(m.level), 1f, 1, 3));
                    m.drops.Add(new DropEntry("enchant_item", 0.3f));
                    m.drops.Add(new DropEntry("reinforce_item", 0.15f));
                }
                if (m.isMetin || m.isBoss)
                {
                    m.drops.Add(new DropEntry("skill_book", m.isBoss ? 1f : 0.6f));
                    if (m.isMetin) m.drops.Add(new DropEntry("precious_gem", 0.3f));
                    // v0.26.0 (E4): drahokamy z kamenů Fuanoh a bossů (od Lv 40 i 2. stupeň)
                    foreach (var gk in GemKinds)
                    {
                        m.drops.Add(new DropEntry(GemId(gk.key, 1), m.isBoss ? 0.15f : 0.06f));
                        if (m.isBoss || m.level >= 40) m.drops.Add(new DropEntry(GemId(gk.key, 2), m.isBoss ? 0.05f : 0.015f));
                    }
                    // Kniha mistrovství (tier P): vzácná – bossové Morvak, Gorthak a boss chrámu, kameny Spáleniště, Chrámu a Šepotu
                    if (m.id == "boss_nevreth" || m.id == "boss_orc_warlord") m.drops.Add(new DropEntry("master_book", 0.15f));
                    if (m.id == "metin_whisper") m.drops.Add(new DropEntry("master_book", 0.08f));
                    if (m.id == "metin_roots") m.drops.Add(new DropEntry("master_book", 0.1f));
                    if (m.id == "boss_forest") m.drops.Add(new DropEntry("master_book", 0.6f));
                    if (m.id == "boss_temple") m.drops.Add(new DropEntry("master_book", 0.5f));
                    if (m.id == "boss_sand_colossus")
                    {
                        m.drops.Add(new DropEntry("master_book", 0.35f));
                        m.drops.Add(new DropEntry("pearl", 0.6f, 1, 3));
                        m.drops.Add(new DropEntry("ore_gold", 1f, 3, 8));
                        m.drops.Add(new DropEntry("fish_gold", 0.25f));
                    }
                    if (m.id == "metin_ash") m.drops.Add(new DropEntry("master_book", 0.04f));
                    if (m.id == "metin_temple") m.drops.Add(new DropEntry("master_book", 0.08f));
                    m.drops.Add(new DropEntry(RefineMatByLevel(m.level), 1f, 2, 5));
                    m.drops.Add(new DropEntry("enchant_item", m.isBoss ? 0.8f : 0.25f));
                    m.drops.Add(new DropEntry("reinforce_item", m.isBoss ? 0.5f : 0.12f));
                    m.drops.Add(new DropEntry("blessing_scroll", m.isBoss ? 0.6f : 0.1f));
                }
                else
                {
                    m.drops.Add(new DropEntry(RefineMatByLevel(m.level), 0.06f));
                }
                // vybavení odpovídající levelu monstra
                foreach (var it in Items.Values)
                {
                    if (!it.IsEquip || Legend.Is(it.id)) continue;
                    int diff = m.level - it.level;
                    if (diff < -2 || diff > 12) continue;
                    float ch = m.isMetin || m.isBoss ? 0.35f : m.elite ? 0.12f : 0.018f;
                    if (it.type == ItemType.Weapon) ch *= 0.45f; // zbraní je víc druhů (meče, vějíře/zvonky, dýky)
                    m.drops.Add(new DropEntry(it.id, ch));
                }
            }
        }

        static string RefineMatByLevel(int lvl)
        {
            if (lvl < 8) return "mat_wolf_claw";
            if (lvl < 17) return "mat_boar_tusk";
            if (lvl < 26) return "mat_bear_gall";
            return "mat_black_ore";
        }

        static void InitSkills()
        {
            Skills[0] = new SkillDef { id = SkillId.ThreeWayCut, name = Loc.T("Trojí zášleh"), desc = Loc.T("Bleskově sekne nepřítele před sebou třikrát po sobě."), spBase = 20, spPerLevel = 2, cooldown = 6f, color = new Color(1f, 0.5f, 0.3f) };
            Skills[1] = new SkillDef { id = SkillId.SwordSpin, name = Loc.T("Ocelová vichřice"), desc = Loc.T("Roztočí meč a zasáhne všechny nepřátele kolem sebe."), spBase = 25, spPerLevel = 3, cooldown = 9f, color = new Color(1f, 0.85f, 0.3f) };
            Skills[2] = new SkillDef { id = SkillId.SwordAura, name = Loc.T("Záře čepele"), desc = Loc.T("Na čas zvýší útočnou hodnotu."), spBase = 30, spPerLevel = 3, cooldown = 60f, color = new Color(0.5f, 0.8f, 1f) };
            Skills[3] = new SkillDef { id = SkillId.Berserk, name = Loc.T("Berserk"), desc = Loc.T("Soustředí se jen na útok: vyšší rychlost útoku a pohybu."), spBase = 30, spPerLevel = 3, cooldown = 60f, color = new Color(1f, 0.2f, 0.2f) };
            Skills[5] = new SkillDef { id = SkillId.FlyingTalisman, name = Loc.T("Ohnivý amulet"), desc = Loc.T("Vrhne zářící talisman na cíl, zraní i nepřátele kolem něj."), spBase = 20, spPerLevel = 2, cooldown = 5f, color = new Color(1f, 0.85f, 0.35f) };
            Skills[6] = new SkillDef { id = SkillId.ShootingDragon, name = Loc.T("Plamenný had"), desc = Loc.T("Vyšle ohnivého hada, který u cíle vybuchne."), spBase = 30, spPerLevel = 3, cooldown = 10f, color = new Color(1f, 0.45f, 0.15f) };
            Skills[7] = new SkillDef { id = SkillId.DragonRoar, name = Loc.T("Řev plamenů"), desc = Loc.T("Plamenný řev zasáhne a odhodí všechny nepřátele kolem."), spBase = 28, spPerLevel = 3, cooldown = 9f, color = new Color(1f, 0.25f, 0.15f) };
            Skills[8] = new SkillDef { id = SkillId.Blessing, name = Loc.T("Požehnání"), desc = Loc.T("Na čas zvýší obranu."), spBase = 30, spPerLevel = 3, cooldown = 60f, color = new Color(0.55f, 0.9f, 1f) };
            Skills[9] = new SkillDef { id = SkillId.Reflect, name = Loc.T("Odraz"), desc = Loc.T("Na čas vrací část zranění zpět útočníkovi."), spBase = 30, spPerLevel = 3, cooldown = 60f, color = new Color(0.7f, 0.6f, 1f) };
            Skills[10] = new SkillDef { id = SkillId.DragonAid, name = Loc.T("Bystré oko"), desc = Loc.T("Na čas zvýší šanci na kritický zásah."), spBase = 30, spPerLevel = 3, cooldown = 60f, color = new Color(1f, 0.65f, 0.3f) };
            Skills[11] = new SkillDef { id = SkillId.Ambush, name = Loc.T("Přepadení"), desc = Loc.T("Zákeřný úder dýkami do jednoho cíle. Z kamufláže silnější."), spBase = 22, spPerLevel = 2, cooldown = 6f, color = new Color(0.85f, 0.3f, 0.35f) };
            Skills[12] = new SkillDef { id = SkillId.FastAttack, name = Loc.T("Rychlý útok"), desc = Loc.T("Bleskově skočí k cíli a zasáhne vše kolem."), spBase = 25, spPerLevel = 2, cooldown = 8f, color = new Color(0.9f, 0.9f, 0.6f) };
            Skills[13] = new SkillDef { id = SkillId.RollingDagger, name = Loc.T("Vír čepelí"), desc = Loc.T("Roztočí dýky a dvakrát zasáhne všechny kolem."), spBase = 25, spPerLevel = 3, cooldown = 9f, color = new Color(0.75f, 0.8f, 1f) };
            Skills[14] = new SkillDef { id = SkillId.Stealth, name = Loc.T("Kamufláž"), desc = Loc.T("Zmizí nepřátelům z očí. Monstra ztratí cíl, první útok je silnější."), spBase = 30, spPerLevel = 2, cooldown = 30f, color = new Color(0.5f, 0.5f, 0.6f) };
            Skills[15] = new SkillDef { id = SkillId.PoisonCloud, name = Loc.T("Jedovatý mrak"), desc = Loc.T("Vypustí jedovatý mrak, který několik sekund zraňuje vše v něm."), spBase = 30, spPerLevel = 3, cooldown = 12f, color = new Color(0.45f, 0.85f, 0.3f) };
            Skills[16] = new SkillDef { id = SkillId.FingerStrike, name = Loc.T("Runový bod"), desc = Loc.T("Temná magie zasáhne cíl na dálku."), spBase = 22, spPerLevel = 2, cooldown = 6f, color = new Color(0.7f, 0.35f, 1f) };
            Skills[17] = new SkillDef { id = SkillId.DragonSwirl, name = Loc.T("Spirála run"), desc = Loc.T("Vír temného ohně dvakrát zasáhne všechny kolem."), spBase = 26, spPerLevel = 3, cooldown = 9f, color = new Color(0.55f, 0.2f, 0.75f) };
            Skills[18] = new SkillDef { id = SkillId.EnchantedBlade, name = Loc.T("Pijavá čepel"), desc = Loc.T("Na čas zvýší útok a část zranění vrátí jako HP."), spBase = 30, spPerLevel = 3, cooldown = 60f, color = new Color(0.9f, 0.3f, 0.5f) };
            Skills[19] = new SkillDef { id = SkillId.Fear, name = Loc.T("Strach"), desc = Loc.T("Nahání nepřátelům hrůzu: na čas zraňují méně."), spBase = 30, spPerLevel = 3, cooldown = 60f, color = new Color(0.35f, 0.3f, 0.45f) };
            Skills[20] = new SkillDef { id = SkillId.EnchantedArmor, name = Loc.T("Runový krunýř"), desc = Loc.T("Na čas výrazně zvýší obranu."), spBase = 30, spPerLevel = 3, cooldown = 60f, color = new Color(0.4f, 0.55f, 0.9f) };
            // druhé skupiny (podle en-wiki; čísla odhad)
            SkillDef S(SkillId id, string n, string d, int sp, int spl, float cd, Color c, int fx) => Skills[(int)id] = new SkillDef { id = id, name = n, desc = d, spBase = sp, spPerLevel = spl, cooldown = cd, color = c, fx = fx };
            S(SkillId.SpiritStrike, Loc.T("Duchovní vlna"), Loc.T("Rázová vlna ducha zasáhne nepřátele v řadě před tebou."), 22, 2, 7f, new Color(0.6f, 0.85f, 1f), 1);
            S(SkillId.Bash, Loc.T("Drtivý úder"), Loc.T("Mocný úder, který nepřítele odhodí."), 22, 2, 6f, new Color(1f, 0.7f, 0.4f), 0);
            S(SkillId.Stump, Loc.T("Otřes země"), Loc.T("Dupne do země a zasáhne všechny kolem."), 26, 3, 9f, new Color(0.75f, 0.6f, 0.45f), 2);
            S(SkillId.StrongBody, Loc.T("Kamenná kůže"), Loc.T("Na čas výrazně zvýší obranu."), 30, 3, 60f, new Color(0.9f, 0.75f, 0.35f), 3);
            S(SkillId.SwordStrike, Loc.T("Úder mečem"), Loc.T("Široký sek, zasáhne vše v oblouku před tebou."), 24, 2, 7f, new Color(0.9f, 0.9f, 1f), 0);
            S(SkillId.LightningThrow, Loc.T("Hod blesku"), Loc.T("Blesk zasáhne cíl a přeskočí na dva další."), 20, 2, 5f, new Color(0.6f, 0.8f, 1f), 1);
            S(SkillId.SummonLightning, Loc.T("Hromové nebe"), Loc.T("Z nebe udeří blesky kolem cíle."), 30, 3, 10f, new Color(0.75f, 0.85f, 1f), 1);
            S(SkillId.LightningClaw, Loc.T("Bouřný kruh"), Loc.T("Výboj zasáhne všechny nepřátele kolem."), 26, 3, 8f, new Color(0.5f, 0.6f, 1f), 2);
            S(SkillId.Cure, Loc.T("Léčba"), Loc.T("Okamžitě vyléčí část HP."), 30, 3, 15f, new Color(0.5f, 1f, 0.55f), 3);
            S(SkillId.Swiftness, Loc.T("Větrné kroky"), Loc.T("Na čas zvýší rychlost pohybu."), 25, 2, 60f, new Color(0.65f, 1f, 0.8f), 3);
            S(SkillId.AttackUp, Loc.T("Válečný chorál"), Loc.T("Na čas zvýší útočnou hodnotu."), 30, 3, 60f, new Color(1f, 0.55f, 0.45f), 3);
            S(SkillId.RepetitiveShot, Loc.T("Opakovaná střela"), Loc.T("Tři rychlé šípy za sebou do jednoho cíle."), 20, 2, 5f, new Color(0.9f, 0.85f, 0.6f), 4);
            S(SkillId.ArrowShower, Loc.T("Déšť šípů"), Loc.T("Na cíl a okolí se snese déšť šípů."), 28, 3, 9f, new Color(0.8f, 0.75f, 0.55f), 4);
            S(SkillId.FireArrow, Loc.T("Ohnivý šíp"), Loc.T("Hořící šíp, který u cíle vybuchne."), 26, 3, 8f, new Color(1f, 0.45f, 0.15f), 4);
            S(SkillId.FeatherWalk, Loc.T("Lehký krok"), Loc.T("Na čas výrazně zrychlí pohyb."), 25, 2, 45f, new Color(0.85f, 0.95f, 1f), 3);
            S(SkillId.PoisonArrow, Loc.T("Jedovatý šíp"), Loc.T("Šíp, po kterém zůstane jedovatý mrak."), 28, 3, 11f, new Color(0.45f, 0.85f, 0.3f), 4);
            S(SkillId.DarkStrike, Loc.T("Temný úder"), Loc.T("Koule temnoty zasáhne cíl na dálku."), 20, 2, 5f, new Color(0.55f, 0.25f, 0.85f), 1);
            S(SkillId.FlameStrike, Loc.T("Plamenný úder"), Loc.T("Vlna plamenů spálí vše před tebou."), 26, 3, 8f, new Color(1f, 0.4f, 0.1f), 2);
            S(SkillId.FlameSpirit, Loc.T("Ohniví bludičky"), Loc.T("Vyvolá ohnivé duchy, kteří 10 s útočí na blízké nepřátele."), 32, 3, 20f, new Color(1f, 0.6f, 0.2f), 3);
            S(SkillId.DarkProtection, Loc.T("Plášť soumraku"), Loc.T("Na čas snižuje přijaté zranění."), 30, 3, 60f, new Color(0.4f, 0.3f, 0.55f), 3);
            S(SkillId.DarkOrb, Loc.T("Koule prázdnoty"), Loc.T("Pomalá koule temnoty proletí a zraní vše, čeho se dotkne."), 30, 3, 10f, new Color(0.35f, 0.15f, 0.55f), 1);
            Skills[4] = new SkillDef { id = SkillId.Dash, name = Loc.T("Výpad"), desc = Loc.T("Vyrazí vpřed jako střela a zraní vše v cestě."), spBase = 25, spPerLevel = 2, cooldown = 10f, color = new Color(0.8f, 0.8f, 0.8f) };
            InitSkillScaling();
        }

        /// <summary>Které dovednosti rostou s postavou (feedback-schopnosti-a-zbrane.md).
        /// Multiplikátory: zbraň s min. útokem 200 na levelu 50 a dovednosti G5 → Záře čepele ≈ +200 útoku.</summary>
        static void InitSkillScaling()
        {
            foreach (var d in Skills) if (d != null) d.scaling = true;   // útočné dovednosti: síla = násobek útoku
            void Buff(SkillId s, ScaleStat st, float mul) { var d = Skills[(int)s]; d.scaleStat = st; d.scaleMul = mul; }
            Buff(SkillId.SwordAura, ScaleStat.Weapon, 1.35f);
            Buff(SkillId.EnchantedBlade, ScaleStat.Weapon, 1.2f);     // má navíc vysávání HP
            Buff(SkillId.AttackUp, ScaleStat.Weapon, 1.2f);
            Buff(SkillId.Cure, ScaleStat.Weapon, 4f);                 // léčení v HP, proto větší násobek
            Buff(SkillId.StrongBody, ScaleStat.Defense, 1f);
            Buff(SkillId.Blessing, ScaleStat.Defense, 0.8f);
            Buff(SkillId.EnchantedArmor, ScaleStat.Defense, 0.8f);
            // silné samy o sobě (procenta, neviditelnost) – beze změny
            foreach (var s in new[] { SkillId.Fear, SkillId.Berserk, SkillId.Reflect, SkillId.DragonAid, SkillId.Stealth,
                                      SkillId.Swiftness, SkillId.FeatherWalk, SkillId.DarkProtection })
                Skills[(int)s].scaling = false;
        }

        public static string BonusName(BonusType b)
        {
            switch (b)
            {
                case BonusType.MaxHP: return Loc.T("Max. HP");
                case BonusType.MaxSP: return Loc.T("Max. SP");
                case BonusType.STR: return Loc.T("Síla");
                case BonusType.DEX: return Loc.T("Obratnost");
                case BonusType.VIT: return Loc.T("Vitalita");
                case BonusType.INT: return Loc.T("Inteligence");
                case BonusType.AttackSpeed: return Loc.T("Rychlost útoku");
                case BonusType.MoveSpeed: return Loc.T("Rychlost pohybu");
                case BonusType.CritChance: return Loc.T("Šance na kritický zásah");
                case BonusType.PierceChance: return Loc.T("Šance na průrazný zásah");
                case BonusType.AttackValue: return Loc.T("Útočná hodnota");
                case BonusType.Defense: return Loc.T("Obrana");
                case BonusType.HPRegen: return Loc.T("Regenerace HP");
                case BonusType.StrongVsAnimals: return Loc.T("Silný proti zvířatům");
                case BonusType.StrongVsMetin: return Loc.T("Silný proti kamenům Fuanoh");
                case BonusType.ExpBonus: return Loc.T("Bonus EXP");
                case BonusType.YangDrop: return Loc.T("Šance na luny");
            }
            return b.ToString();
        }

        public static string BonusText(ItemBonus b) => BonusName(b.type) + " +" + b.value + (BonusIsPercent(b.type) ? " %" : "");

        public static bool BonusIsPercent(BonusType b)
        {
            switch (b)
            {
                case BonusType.AttackSpeed: case BonusType.MoveSpeed: case BonusType.CritChance: case BonusType.PierceChance:
                case BonusType.HPRegen: case BonusType.StrongVsAnimals: case BonusType.StrongVsMetin: case BonusType.ExpBonus: case BonusType.YangDrop:
                    return true;
            }
            return false;
        }

        // Pool náhodných bonusů pro daný typ vybavení: (typ, min, max)
        /// <summary>rare = předmět s 6 bonusy (Prastará runa, v0.25.0): navíc vzácné druhy, aby bylo vždy z čeho vybrat (brnění má běžně jen 5 druhů).</summary>
        public static List<Vector3Int> BonusPool(ItemType t, bool rare = false)
        {
            var l = new List<Vector3Int>();
            void A(BonusType b, int mn, int mx) => l.Add(new Vector3Int((int)b, mn, mx));
            switch (t)
            {
                case ItemType.Weapon:
                    A(BonusType.STR, 1, 8); A(BonusType.DEX, 1, 8); A(BonusType.AttackSpeed, 1, 8); A(BonusType.CritChance, 1, 10);
                    A(BonusType.PierceChance, 1, 10); A(BonusType.StrongVsAnimals, 2, 10); A(BonusType.StrongVsMetin, 2, 10); A(BonusType.AttackValue, 5, 30); break;
                case ItemType.Armor:
                    A(BonusType.MaxHP, 100, 1000); A(BonusType.VIT, 1, 8); A(BonusType.Defense, 5, 25); A(BonusType.HPRegen, 2, 10); A(BonusType.MaxSP, 50, 300); break;
                default:
                    A(BonusType.MaxHP, 50, 600); A(BonusType.MaxSP, 30, 200); A(BonusType.STR, 1, 6); A(BonusType.VIT, 1, 6); A(BonusType.DEX, 1, 6);
                    A(BonusType.MoveSpeed, 2, 10); A(BonusType.AttackSpeed, 1, 5); A(BonusType.CritChance, 1, 6); A(BonusType.ExpBonus, 2, 10); A(BonusType.YangDrop, 2, 10); break;
            }
            if (rare)
            {
                if (t == ItemType.Armor) { A(BonusType.MoveSpeed, 2, 6); A(BonusType.ExpBonus, 2, 8); A(BonusType.YangDrop, 2, 8); }
                else if (t == ItemType.Weapon) { A(BonusType.ExpBonus, 2, 6); A(BonusType.YangDrop, 2, 6); }
            }
            return l;
        }
    }
}
