using UnityEngine;

namespace M2
{
    public enum QuestType { Kill, Collect, Goto, Talk, Gather, Fish, Mine }
    /// <summary>v0.20.0: příběh (jeden za druhým), vedlejší (souběžně, každý jednou), denní (nástěnka).</summary>
    public enum QuestKind { Main, Side, Daily }

    public class QuestReward
    {
        public string id;
        public int count = 1, plus;
        public QuestReward(string id, int count = 1, int plus = 0) { this.id = id; this.count = count; this.plus = plus; }
    }

    /// <summary>Jeden úkol příběhové linky (questlines.md). Zadává ho NPC giver, odevzdává se u turnIn (výchozí = giver).</summary>
    public class QuestDef
    {
        public int chapter;
        public string title, text, doneText, goal;
        public QuestType type;
        public string target;          // Kill: id monstra / "metin" / "boss" / "zone:<pásmo>" / "map:<index>"; Collect: id předmětu; Gather: sada (Gather.cs); Goto: "seal" / "soden" / "dungeon" / "valley" / "temple"; Talk: nic (cíl je turnIn)
        public string id;              // v0.20.0: vedlejší a denní úkoly (klíč v uložené hře)
        public QuestKind kind;
        public int count = 1;
        public int minLevel;
        public NpcKind giver; public int giverMap;
        public NpcKind turnIn; public int turnInMap;
        public long rewardExp;
        public int rewardYang;
        public QuestReward[] items;
        public bool unlocksNevreth, heroTitle;
        public bool unlocksTemple, sealTitle, forestTitle;   // v0.10: otevře pečeť chrámu / titul Strážce pečeti
        public int oldIndex = -1;       // index ve staré řadě úkolů (převod starých savů)
        public int v2Index = -1;        // index v řadě verze 2 (po kapitolách, do v0.10.2)
        public int v3Index = -1;        // v0.20.0: index v řadě verze 3 (do v0.19.0)
        public string after;           // v0.24.0: vedlejší úkol se nabídne až po odevzdání tohoto (řada úkolů)
        public int skillExp;           // v0.24.0: EXP řemesla v odměně (Fish = rybaření, Mine = hornictví)
        public bool IsZone => target != null && target.StartsWith("zone:");
        public bool IsMapKill => target != null && target.StartsWith("map:");
    }

    /// <summary>Příběhová linka: úkoly jdou za sebou seřazené podle levelu (od v0.10.3), kapitola je jen příběhový štítek. Zadávají je různá NPC. Stav je v PlayerData (questStage/Accepted/Progress).</summary>
    public static class Quests
    {
        public const int Version = 4;
        public static readonly string[] Chapters =
        {
            Loc.T("Kapitola 1 – Padající kameny"),
            Loc.T("Kapitola 2 – Zlomená pečeť"),
            Loc.T("Kapitola 3 – Pán Nevrethu"),
            Loc.T("Kapitola 4 – Klany Sodenu"),
            Loc.T("Kapitola 5 – Údolí orků"),
            Loc.T("Kapitola 6 – Zapečetěný chrám"),
            Loc.T("Kapitola 7 – Les šepotů"),
        };

        /// <summary>Místo Zlomené pečeti v Tygřích horách (úkol 2.4).</summary>
        public static readonly Vector3 SealPos = new Vector3(-62f, 0, 188f);
        public const float SealRadius = 9f;

        static QuestDef Q(int ch, NpcKind giver, int map, string title, string text, string done, string goal, QuestType type, string target, int count, int lvl, long exp, int yang, params QuestReward[] items)
            => new QuestDef { chapter = ch, giver = giver, giverMap = map, turnIn = giver, turnInMap = map, title = title, text = text, doneText = done, goal = goal, type = type, target = target, count = count, minLevel = lvl, rewardExp = exp, rewardYang = yang, items = items };

        static QuestDef Old(this QuestDef q, int i) { q.oldIndex = i; return q; }
        static QuestDef V2(this QuestDef q, int i) { q.v2Index = i; return q; }
        static QuestDef V3(this QuestDef q, int i) { q.v3Index = i; return q; }
        /// <summary>v0.20.0 (Q1): odměna EXP jako podíl EXP potřebné na daný level.</summary>
        public static long X(int lvl, float levels) => (long)System.Math.Round(DB.ExpToNext(lvl) * (double)levels / 100.0) * 100L;
        /// <summary>v0.20.0 (Q7): vedlejší úkol „zabij N“ (odměna 0,45 levelu + předměty).</summary>
        static QuestDef S(string id, NpcKind giver, int map, string title, string text, string done, string goal, string target, int count, int lvl, params QuestReward[] items)
            => new QuestDef { id = id, kind = QuestKind.Side, chapter = -1, giver = giver, giverMap = map, turnIn = giver, turnInMap = map, title = title, text = text, doneText = done, goal = goal,
                              type = QuestType.Kill, target = target, count = count, minLevel = lvl, rewardExp = X(lvl, 0.45f), rewardYang = 2000 + lvl * lvl * 120, items = items };
        static QuestDef To(this QuestDef q, NpcKind k, int map) { q.turnIn = k; q.turnInMap = map; return q; }
        /// <summary>v0.24.0: úkol řemesla v Kalethu. Fish: target "any" / id ryby; Mine: "any" / id rudy / "ravine" (Suchá rokle).</summary>
        static QuestDef L(string id, string after, NpcKind giver, QuestType type, string title, string text, string done, string goal, string target, int count, float levels, int skillExp, params QuestReward[] items)
            => new QuestDef { id = id, after = after, kind = QuestKind.Side, chapter = -1, giver = giver, giverMap = Kaleth.MapIndex, turnIn = giver, turnInMap = Kaleth.MapIndex, title = title, text = text, doneText = done, goal = goal,
                              type = type, target = target, count = count, minLevel = Kaleth.MinLevel, rewardExp = X(Kaleth.MinLevel, levels), rewardYang = 100000, skillExp = skillExp, items = items };

        static QuestReward R(string id, int count = 1, int plus = 0) => new QuestReward(id, count, plus);

        public static readonly QuestDef[] List =
        {
            // Řazeno podle levelu (v0.10.3). Kapitola je jen příběhový štítek – Soden a údolí se prolínají.
            // v0.20.0 (Q1): odměna EXP = podíl EXP na level (X), aby po úkolu zbylo pár minut hraní; „v pásmu“ (Q2) počítá každé monstrum v pásmu, Fuanoh za 5.
            Q(0, NpcKind.Guard, 0, Loc.T("Toulaví šakali"),
                Loc.T("Šakali přepadají dřevaře, kteří chodí do lesa za vesnicí. Ve dne to nikdy nedělali. Zabij jich 10, ať se lidé zase odváží ven."),
                Loc.T("Dobrá práce. Dřevaři už zase chodí do lesa. Ale něco je vyhnalo z jejich nor... a nebyl to hlad."),
                Loc.T("Zabij 10 Toulavých šakalů (Okolí vesnice)"), QuestType.Kill, "wild_dog", 10, 1, X(1, 1f), 500, R("red_potion_s", 5)).Old(0).V2(0).V3(0),
            Q(0, NpcKind.Guard, 0, Loc.T("Vlčí smečka"),
                Loc.T("Stepní vlčáci napadají i za bílého dne. Vypadají vyděšeně, jako by před něčím utíkali. Zbav nás 12 z nich."),
                Loc.T("Dvanáct vlků a ani jeden neutekl. Stařenka chtěla s někým mluvit o kamenech, co padají z nebe. Zajdi za ní."),
                Loc.T("Zabij 12 Stepních vlčáků (Okolí vesnice)"), QuestType.Kill, "wolf", 12, 2, X(2, 1f), 1500, R("wood_bracelet")).Old(1).V2(1).V3(1),
            Q(0, NpcKind.OldWoman, 0, Loc.T("Podivný kámen"),
                Loc.T("Moje babička vyprávěla o černých kamenech „z hlubin“. Prý přivolávají šelmy a ty pak šílí. Myslela jsem, že je to jen pohádka. Znič jeden Fuanoh a řekni mi, co jsi viděl."),
                Loc.T("Šelmy se srocovaly kolem kamene? Tak je to pravda... Kovář by měl ten úlomek vidět. Zajdi za ním."),
                Loc.T("Znič 1 kámen Fuanoh"), QuestType.Kill, "metin", 1, 4, X(4, 1f), 3000, R("long_sword", 1, 2)).Old(2).V2(2).V3(2),
            Q(0, NpcKind.Blacksmith, 0, Loc.T("Střep pro kováře"),
                Loc.T("Ten úlomek kamene je divný. Kov se od něj sám zahřívá. Potřebuju vlčí drápy, abych ho mohl rozbrousit a zjistit, z čeho je. Přines mi 5 Vlčích drápů."),
                Loc.T("Uvnitř je černá žíla, studená jako led, a přitom pálí. Tohle není z našeho světa. Strážce brány by měl vědět, že mráz kolem kamenů není náhoda."),
                Loc.T("Přines 5 Vlčích drápů"), QuestType.Collect, "mat_wolf_claw", 5, 5, X(5, 0.8f), 4000, R("blessing_scroll")).V2(3).V3(3),
            Q(0, NpcKind.Guard, 0, Loc.T("Mrazivé stopy"),
                Loc.T("Na pláních za okružní cestou se objevili mraziví vlčáci a s nimi všechno, co před mrazem utíká. Všude, kde šlapou, zůstává jinovatka. Vyčisti Vlčí pláně – počítá se každé monstrum, které tam zabiješ."),
                Loc.T("Mráz zmizel s nimi. Stařenka říkala, že kameny „ukazují“ někam do hor. Promluv si s ní."),
                Loc.T("Zabij 35 nepřátel v pásmu Vlčí pláně"), QuestType.Kill, "zone:Vlčí pláně", 35, 6, X(6, 0.9f), 5000, R("iron_plate")).Old(3).V2(4).V3(4),
            Q(0, NpcKind.OldWoman, 0, Loc.T("Ničitel Fuanohů"),
                Loc.T("Kameny padají čím dál častěji. Znič tři z nich. Až se rozpadnou, dívej se, kam se stáčí jejich kouř."),
                Loc.T("Kouř se vždycky stáčí k severu, k Tygřím horám... Tam kdysi stála pečeť. Vezmi si tuhle knihu, budeš silnější."),
                Loc.T("Znič 3 kameny Fuanoh"), QuestType.Kill, "metin", 3, 8, X(8, 1f), 15000, R("crescent_sword", 1, 3), R("skill_book")).Old(5).V2(5).V3(5),
            Q(1, NpcKind.Guard, 0, Loc.T("Jednooký Grar"),
                Loc.T("Na Vlčích pláních se potuluje obrovský vlk s jedním okem. Lovci mu říkají Grar. Kde se objeví, tam smečky přestávají utíkat a začnou útočit. Najdi ho a poraz ho."),
                Loc.T("Grar padl a smečky se rozprchly. Cesta do hor ale vede přes Medvědí lesy a tam je to horší."),
                Loc.T("Poraz Jednookého Grara (Vlčí pláně)"), QuestType.Kill, "elite_grar", 1, 10, X(10, 1.3f), 8000, R("blessing_scroll")).Old(4).V2(6).V3(6),
            Q(1, NpcKind.Guard, 0, Loc.T("Medvědí lesy"),
                Loc.T("Lesní brumláci, rudí kanci a šedí vlci přepadají každého, kdo jde po cestě do hor. Vyčisti Medvědí lesy, ať se dá projít."),
                Loc.T("Cesta je volná. Stařenka tě shání – potřebuje něco z lesa."),
                Loc.T("Zabij 40 nepřátel v pásmu Medvědí lesy"), QuestType.Kill, "zone:Medvědí lesy", 40, 12, X(12, 0.6f), 30000, R("copper_necklace")).Old(7).V2(7).V3(7),
            Q(1, NpcKind.OldWoman, 0, Loc.T("Mateřídouška z lesa"),
                Loc.T("Kouř z rozbitých kamenů otrávil studnu. Pomůže jen mateřídouška, která roste v Medvědích lesích – svítí slabě do zelena, nepřehlédneš ji. Natrhej mi 8 trsů. Dej pozor, při trhání tě monstra vyruší."),
                Loc.T("Voda je zase čistá. Mistr dovedností se po tobě sháněl, prý ví něco o pánovi smečky."),
                Loc.T("Natrhej 8 trsů mateřídoušky (Medvědí lesy)"), QuestType.Gather, "herbs", 8, 12, X(12, 0.5f), 20000, R("red_potion_m", 10)),
            Q(1, NpcKind.SkillTeacher, 0, Loc.T("Pán smečky"),
                Loc.T("Stříbrohřbet byl kdysi obyčejný vlk. Pak mu do hřbetu vnikl střep kamene a vyrostl v obra. Poraz ho na severovýchodě a přines mi ten střep."),
                Loc.T("Střep z jeho hřbetu ještě pulzuje... Vezmi si tyhle knihy a runu, dovednosti budeš potřebovat."),
                Loc.T("Poraz Stříbrohřbeta, pána smečky (severovýchod)"), QuestType.Kill, "boss_wolf_king", 1, 13, X(13, 1f), 50000, R("skill_book", 2), R("reinforce_item")).Old(6).V2(8).V3(8),
            Q(1, NpcKind.Guard, 0, Loc.T("Hlídka v horách"),
                Loc.T("V Tygřích horách na severu stávala Zlomená pečeť, oltář, který měl něco zavírat. Dojdi k ní a podívej se, co z ní zbylo. Na minimapě ti ukážu, kde je."),
                Loc.T("Oltář je rozbitý zevnitř? Tak to nebyla bouře ani zemětřesení... Někdo ji rozbil schválně."),
                Loc.T("Dojdi ke Zlomené pečeti (Tygří hory)"), QuestType.Goto, "seal", 1, 16, X(16, 0.3f), 40000, R("red_potion_l", 5)).V2(9).V3(9),
            Q(1, NpcKind.Guard, 0, Loc.T("Strážci pečeti"),
                Loc.T("U pečeti se usadili vojáci, kteří ji měli hlídat. Teď ji hlídají před námi. Zabij 15 Strážců Zlomené pečeti."),
                Loc.T("Takže ji rozbili sami strážci... Za tvou odvahu ti dám tuhle zbroj, je to to nejlepší, co má naše zbrojnice."),
                Loc.T("Zabij 15 Strážců Zlomené pečeti (Tygří hory)"), QuestType.Kill, "oath_soldier", 15, 18, X(18, 1.4f), 80000, R("battle_plate", 1, 6)).Old(8).V2(10).V3(10),
            Q(1, NpcKind.Guard, 0, Loc.T("Skalní kolos"),
                Loc.T("Pád kamenů probudil na jihozápadě Skalního kolose, starého strážce hor. Poraz ho, než dojde k vesnici!"),
                Loc.T("Kolos padl! Celá vesnice o tom mluví. Teleportér ale tvrdí, že cítí něco pod námi. Zajdi za ním."),
                Loc.T("Poraz Skalního kolose (jihozápad)"), QuestType.Kill, "boss_rock_ape", 1, 21, X(21, 1.2f), 200000, R("full_moon_sword", 1, 4), R("precious_gem")).Old(9).V2(11).V3(11),
            new QuestDef { chapter = 1, giver = NpcKind.Teleporter, giverMap = 0, turnIn = NpcKind.OldWoman, turnInMap = 0, title = Loc.T("Co je pod námi"),
                text = Loc.T("Když teleportuji lidi, cítím pod Reekou obrovské prázdno. Jako by tam bylo celé město. Stařenka zná staré pověsti, zeptej se jí."),
                doneText = Loc.T("Pod námi leží Nevreth, staré vězení. Pečeť ho zavírala a teď je otevřený. Strážce podzemí u krypty v Sodenu, kousek od brány do Reeky, tě tam pustí. Buď opatrný."),
                goal = Loc.T("Promluv si se Stařenkou (Reeka)"), type = QuestType.Talk, count = 1, minLevel = 22, rewardExp = X(22, 0.2f), rewardYang = 50000,
                items = new[] { R("red_potion_l", 10) }, unlocksNevreth = true }.V2(12).V3(12),
            Q(2, NpcKind.OldWoman, 0, Loc.T("Sestup"),
                Loc.T("Nevreth je otevřený. Vchod je krypta u brány do Reeky na jihu Sodenu, hlídá ji Strážce podzemí. Sestup do hlubin a rozhlédni se, co tam dole je."),
                Loc.T("Byl jsi dole a vrátil ses... Tam dole někdo velí. Musíme vědět kdo."),
                Loc.T("Dojdi do Podzemí Nevreth (Strážce podzemí v Sodenu)"), QuestType.Goto, "dungeon", 1, 23, X(23, 0.2f), 80000, R("red_potion_l", 10)).V2(20).V3(13),
            Q(2, NpcKind.OldWoman, 0, Loc.T("Hlídky v hlubinách"),
                Loc.T("Chodby Nevrethu hlídají staří vězni, stínoví vlci a drtiči, kteří slouží svému pánovi. Projdi podzemím a zabij 20 z nich – na jeden průchod to stačí."),
                Loc.T("Vězni říkali jméno svého pána? Morvak... Ten, kdo přivolává kameny. Je v trůnní síni."),
                Loc.T("Zabij 20 nepřátel v Podzemí Nevreth"), QuestType.Kill, "map:2", 20, 24, X(24, 0.9f), 120000, R("precious_gem", 2)).V2(21).V3(14),
            new QuestDef { chapter = 2, giver = NpcKind.OldWoman, giverMap = 0, turnIn = NpcKind.OldWoman, turnInMap = 0, title = Loc.T("Pán Nevrethu"),
                text = Loc.T("Morvak, pán Nevrethu, přivolává kameny na naši říši. Sestup do trůnní síně a poraz ho. Nechoď sám, vezmi si partu."),
                doneText = Loc.T("Kameny přestaly padat... Celá Reeka ti děkuje. Od dnešního dne jsi Hrdina Reeky. A tahle zbraň patří tobě. Strážce brány ale slyšel, že střepy, které už spadly, někdo skupuje."),
                goal = Loc.T("Poraz Morvaka, pána Nevrethu (Trůnní síň)"), type = QuestType.Kill, target = "boss_nevreth", count = 1, minLevel = 26,
                rewardExp = X(26, 1.2f), rewardYang = 600000, items = new[] { R("full_moon_sword", 1, 6), R("precious_gem", 3) }, heroTitle = true }.V2(22).V3(15),
            Q(3, NpcKind.Guard, 0, Loc.T("Cesta do Sodenu"),
                Loc.T("Střepy z kamenů někdo skupuje a stopa vede přes portál v jihovýchodním rohu Reeky do Sodenu. Dojdi tam a ohlas se u Strážce Sodenu."),
                Loc.T("Z Reeky? Dobře, že jsi tady. Naše pláně ovládly klany a sbírají každý střep, který spadne."),
                Loc.T("Dojdi do vesnice Soden"), QuestType.Goto, "soden", 1, 27, X(27, 0.2f), 50000, R("red_potion_l", 10)).To(NpcKind.Guard, 1).V2(13).V3(16),
            Q(3, NpcKind.Guard, 1, Loc.T("Rudé tesáky"),
                Loc.T("Klan Rudých tesáků sbírá střepy kamenů a prodává je. Zabij 15 jejich pobudů, ať vidí, že Soden se nedá."),
                Loc.T("Pobudové utekli. Zbrojmistr by s tebou rád mluvil, zajímají ho střepy."),
                Loc.T("Zabij 15 Pobudů Rudých tesáků (Soden)"), QuestType.Kill, "savage_minion", 15, 27, X(27, 0.5f), 100000, R("skill_book", 2)).Old(10).V2(14).V3(17),
            Q(3, NpcKind.WeaponShop, 1, Loc.T("Popelavý kámen"),
                Loc.T("Ze střepu Fuanohu Popela umím vytavit Černou rudu, nejtvrdší kov, jaký znám. Znič 2 Fuanohy Popela a já ti ukuju zbraň."),
                Loc.T("Tady je, jak jsem slíbil. Ruda z kamenů je silná... až moc. Kupkyně ví, kdo ji od nás skupuje."),
                Loc.T("Znič 2 Fuanohy Popela (Soden)"), QuestType.Kill, "metin_black", 2, 28, X(28, 0.9f), 150000, R("silver_sword", 1, 6)).Old(11).V2(15).V3(18),
            Q(3, NpcKind.GeneralStore, 1, Loc.T("Obchod se střepy"),
                Loc.T("Někdo mi platí zlatem za každou Černou rudu. Přines mi 10 kusů, předám je a uvidím, kdo si pro ně přijde."),
                Loc.T("Přišel si pro ně muž s kostěnou maskou. Kostěný klan! A Teleportér tady v Sodenu říká, že ruda putuje ještě dál, za hory. Zajdi za ním."),
                Loc.T("Přines 10 Černé rudy"), QuestType.Collect, "mat_black_ore", 10, 30, X(30, 0.5f), 200000, R("precious_gem")).V2(16).V3(19),
            Q(4, NpcKind.Teleporter, 1, Loc.T("Hlas z údolí"),
                Loc.T("Od Morvakova pádu cítím při teleportaci nové místo. Údolí za horami, uprostřed obrovský chrám. Orkové mu říkají Puertono. Pošlu tě tam – rozhlédni se a vrať se."),
                Loc.T("Takže je to pravda. Celé údolí patří orkům a ti se modlí k něčemu v chrámu. Strážce Sodenu ale říká, že nejdřív musíme zastavit klany, které jim rudu dodávají."),
                Loc.T("Dojdi do Údolí orků (Teleportér, Lv 30+)"), QuestType.Goto, "valley", 1, 30, X(30, 0.3f), 300000, R("red_potion_l", 10)).V2(23).V3(20),
            Q(3, NpcKind.Guard, 1, Loc.T("Popelavá mlha"),
                Loc.T("Mlha v kaňonu je kouř z pálení střepů. Hlídají ji bojovníci a lučištníci Popelavé mlhy i generálové Rudých tesáků. Vyčisti Kaňon Popelavé mlhy – počítá se každý, koho tam zabiješ."),
                Loc.T("Mlha řídne. Kupkyně tě ale shání – v kaňonu jí uvízla karavana."),
                Loc.T("Zabij 45 nepřátel v pásmu Kaňon Popelavé mlhy"), QuestType.Kill, "zone:Kaňon Popelavé mlhy", 45, 32, X(32, 0.7f), 250000, R("lion_plate", 1, 3)).Old(12).V2(17).V3(21),
            Q(3, NpcKind.GeneralStore, 1, Loc.T("Ztracená karavana"),
                Loc.T("Moje karavana s lektvary se v mlze ztratila a vozkové utekli. Bedny se zásobami zůstaly rozházené po Kaňonu Popelavé mlhy. Najdi mi jich 6 – poznáš je podle modré plachty."),
                Loc.T("Zásoby jsou zpátky! Mezi bednami byl orčí šíp… Strážce Sodenu říká, že se k hradbám dostali orčí zvědové."),
                Loc.T("Najdi 6 beden se zásobami (Kaňon Popelavé mlhy)"), QuestType.Gather, "supplies", 6, 33, X(33, 0.8f), 300000, R("red_potion_l", 15), R("blue_potion_l", 10)),
            Q(4, NpcKind.Guard, 1, Loc.T("Zvědové na okraji"),
                Loc.T("Orčí zvědové, prakovníci a válečníci už chodí až k našim hradbám. Na okraji údolí jich je plno. Vyčisti Okraj údolí, ať nevědí, kde stojíme."),
                Loc.T("Zvědové se stáhli. Teď Kostěný klan – to on orkům prodává rudu."),
                Loc.T("Zabij 45 nepřátel v pásmu Okraj údolí"), QuestType.Kill, "zone:Okraj údolí", 45, 35, X(35, 1.1f), 400000, R("blessing_scroll", 2)).V2(24).V3(22),
            Q(3, NpcKind.Guard, 1, Loc.T("Kostěný klan"),
                Loc.T("Kostěný klan skupuje rudu a staví z ní něco ve výšinách. Zabij 15 jeho válečníků."),
                Loc.T("Válečníci padli, ale náčelník je pořád ve výšinách. Než na něj půjdeš, zajdi za Zbrojmistrem, ptal se na kameny z údolí."),
                Loc.T("Zabij 15 Válečníků Kostěného klanu (Soden)"), QuestType.Kill, "bestial_soldier", 15, 37, X(37, 0.6f), 400000, R("blessing_scroll", 3), R("skill_book", 2)).Old(13).V2(18).V3(23),
            Q(4, NpcKind.WeaponShop, 1, Loc.T("Kameny války"),
                Loc.T("Orkové kovají zbraně u kamenů Fuanoh – kov je pak tvrdší. Znič 2 Fuanohy Války na okraji údolí, ať nemají kde kovat."),
                Loc.T("Bez kamenů jim zbraně praskají. Tady máš něco z mé dílny. Kovář ale zjistil, odkud klan bere rudu – zajdi za ním."),
                Loc.T("Znič 2 Fuanohy Války (Okraj údolí)"), QuestType.Kill, "metin_war", 2, 38, X(38, 0.6f), 600000, R("precious_gem", 2), R("reinforce_item")).V2(25).V3(24),
            Q(3, NpcKind.Blacksmith, 1, Loc.T("Doly Kostěného klanu"),
                Loc.T("Kostěný klan rudu jen nekupuje – sám ji těží v Dolech Černé rudy. Vchod je štola na severovýchodě Údolí Puertono, hlídá ho Strážce dolů. Sestup dolů a zabij 20 kopáčů, vrhačů, golemů nebo dozorců."),
                Loc.T("Doly utichly a ruda přestane téct k orkům. Teď za Strážcem Sodenu – je čas na náčelníka."),
                Loc.T("Zabij 20 nepřátel v Dolech Černé rudy (Strážce dolů v Puertonu)"), QuestType.Kill, "map:5", 20, 39, X(39, 0.6f), 700000, R("mat_black_ore", 5), R("blessing_scroll", 2)),
            Q(3, NpcKind.Guard, 1, Loc.T("Náčelník klanu"),
                Loc.T("Náčelník Kostěného klanu vládne v severovýchodních výšinách. Poraz ho a Soden bude volný!"),
                Loc.T("Náčelník padl! U něj jsi našel smlouvu s orky – klan jim prodával rudu za zlato. Strážce brány v Reece musí vědět, že se orkové chystají k válce."),
                Loc.T("Poraz Náčelníka Kostěného klanu (Soden, severovýchod)"), QuestType.Kill, "boss_bestial_captain", 1, 40, X(40, 1f), 1000000, R("justice_sword", 1, 5), R("precious_gem", 2)).Old(14).V2(19).V3(25),
            Q(4, NpcKind.Guard, 0, Loc.T("Lovci v rokli"),
                Loc.T("Orčí lovci střílejí z Totemové rokle na každého, kdo jde k chrámu. Zabij jich 15."),
                Loc.T("Rokle je průchodnější. Stařenka ale říká, že šamani tam vyvolávají duchy kamenů."),
                Loc.T("Zabij 15 Orčích lovců (Totemová rokle)"), QuestType.Kill, "orc_hunter", 15, 41, X(41, 1.3f), 800000, R("skill_book", 2)).V2(26).V3(26),
            Q(4, NpcKind.OldWoman, 0, Loc.T("Šamani a totemy"),
                Loc.T("Šamani z rokle sbírají kouř z rozbitých kamenů do totemů a berserkři je hlídají. Vyčisti Totemovou rokli, než toho kouře nasbírají dost."),
                Loc.T("Kouř se rozplynul. V jejich totemech byly vyryté stejné znaky jako na pečeti v Tygřích horách…"),
                Loc.T("Zabij 45 nepřátel v pásmu Totemová rokle"), QuestType.Kill, "zone:Totemová rokle", 45, 43, X(43, 1f), 1000000, R("blessing_scroll", 3), R("precious_gem")).V2(27).V3(27),
            Q(4, NpcKind.SkillTeacher, 0, Loc.T("Krvavé kameny"),
                Loc.T("Fuanohy Krve a Zkázy dávají orkům sílu. Znič 3 kameny v údolí – jakékoli, hlavně ať jich ubude."),
                Loc.T("Cítíš, jak údolí slábne? Ještě Krvavé kly a ten, kdo jim velí."),
                Loc.T("Znič 3 kameny Fuanoh (Údolí orků)"), QuestType.Kill, "metin", 3, 45, X(45, 1.4f), 1200000, R("skill_book", 3)).V2(28).V3(28),
            Q(4, NpcKind.Guard, 1, Loc.T("Krvavý Ugrash"),
                Loc.T("Veteráni klanu Krvavých klů poslouchají jen jednoho – Krvavého Ugrashe, Gorthakova pobočníka. Chodí po tábořišti kolem chrámu se svou stráží. Poraz ho a klan ztratí hlavu."),
                Loc.T("Ugrash padl a tábořiště hoří. Teď už zbývá jen ten, kdo jim velí."),
                Loc.T("Poraz Krvavého Ugrashe (Tábořiště Krvavých klů)"), QuestType.Kill, "elite_ugrash", 1, 47, X(47, 1.4f), 1600000, R("precious_gem", 2)).V2(29).V3(29),
            Q(4, NpcKind.Guard, 1, Loc.T("Vojevůdce Gorthak"),
                Loc.T("Gorthak, vojevůdce orků, sídlí v opevněném táboře na severovýchodě údolí. Poraz ho – vezmi si partu."),
                Loc.T("Gorthak padl! U něj jsi našel klíč z černé rudy se znakem chrámu. Stařenka v Reece bude vědět, co s ním."),
                Loc.T("Poraz Gorthaka, vojevůdce orků (Údolí orků, severovýchod)"), QuestType.Kill, "boss_orc_warlord", 1, 50, X(50, 1f), 3000000, R("justice_sword", 1, 7), R("precious_gem", 3)).V2(30).V3(30),
            Q(4, NpcKind.OldWoman, 0, Loc.T("Brána chrámu"),
                Loc.T("Ten klíč… je to polovina pečeti. Dojdi k bráně chrámu Puertono uprostřed údolí a podívej se, jestli pasuje."),
                Loc.T("Nepasuje – brána je zapečetěná zevnitř, stejně jako kdysi Nevreth. Za ní je něco velkého. Až přijde čas, otevřeme ji."),
                Loc.T("Dojdi k bráně chrámu Puertono (střed údolí)"), QuestType.Goto, "temple", 1, 50, X(50, 0.2f), 2000000, R("blessing_scroll", 3)).To(NpcKind.OldWoman, 0).V2(31).V3(31),
            Q(5, NpcKind.OldWoman, 0, Loc.T("Druhá polovina klíče"),
                Loc.T("Ten klíč od Gorthaka je jen polovina. Druhou Strážci spáleniště rozbili a úlomky rozházeli po Popelavé pláni na severozápadním okraji údolí, aby ji nikdo nesložil. Úlomky slabě žhnou rudě. Najdi jich 6."),
                Loc.T("Tohle je ona – druhá polovina! Když úlomky přiložím k sobě, znak se rozzáří… a pálí. Kovář v Sodenu ví, jak ty dvě poloviny spojit."),
                Loc.T("Najdi 6 úlomků klíče (Popelavá pláň, SZ okraj údolí)"), QuestType.Gather, "shards", 6, 50, X(50, 0.8f), 3000000, R("blessing_scroll", 3)).V2(33).V3(32),
            Q(5, NpcKind.Blacksmith, 1, Loc.T("Žár spáleniště"),
                Loc.T("Poloviny klíče spojím jen v žáru kamene Fuanoh. Na Popelavé pláni stojí Fuanohy Spáleniště – znič dva a přines mi jejich střepy, rozžhavím je ve výhni."),
                Loc.T("Klíč je celý. Podívej se na ten znak – to není orčí písmo. Je starší než orkové… Než ho použiješ, Teleportér v Reece chce, abys vyčistil předhůří chrámu."),
                Loc.T("Znič 2 Fuanohy Spáleniště (Popelavá pláň)"), QuestType.Kill, "metin_ash", 2, 51, X(51, 0.7f), 4000000, R("precious_gem", 2), R("obsidian_sword", 1, 4)).V2(34).V3(33),
            Q(4, NpcKind.Teleporter, 0, Loc.T("Strážci chrámu"),
                Loc.T("Chrámoví strážci orků, krvaví kněží a zvěstovatelé zkázy cítí, že se o bránu někdo zajímá. Vyčisti Chrámové předhůří, ať chrám zůstane, kde je, dokud ho neotevřeme my."),
                Loc.T("Předhůří chrámu je tiché. Teď odnes klíč ke Stařence – ona ví, co je za tou pečetí."),
                Loc.T("Zabij 45 nepřátel v pásmu Chrámové předhůří"), QuestType.Kill, "zone:Chrámové předhůří", 45, 52, X(52, 0.6f), 4000000, R("precious_gem", 3), R("skill_book", 3)).V2(32).V3(34),
            new QuestDef { chapter = 5, giver = NpcKind.OldWoman, giverMap = 0, turnIn = NpcKind.Teleporter, turnInMap = WorldMap.ValleyIndex, title = Loc.T("Otevření pečeti"),
                text = Loc.T("Ten znak je jméno: Kharzul. Strážce, kterého orkové do chrámu zavřeli, protože ho nedokázali zabít. Pečeť nedrží orky venku – drží jeho uvnitř. Dojdi s klíčem k bráně chrámu a pak to oznam Teleportérovi na okraji údolí. Až pečeť povolí, budeš první, kdo vstoupí."),
                doneText = Loc.T("Klíč zapadl a pečeť se rozzářila rudě… Slyšíš to? Kroky. Kamenné. Pečeť tě teď pustí dovnitř – vstoupíš rudým kruhem u schodů. Buď opatrný, chrám má tři patra."),
                goal = Loc.T("Dojdi k bráně chrámu Puertono a promluv si s Teleportérem v údolí"), type = QuestType.Goto, target = "temple", count = 1, minLevel = 52,
                rewardExp = X(52, 0.3f), rewardYang = 3000000, items = new[] { R("red_potion_l", 20) }, unlocksTemple = true }.V2(35).V3(35),
            Q(5, NpcKind.SkillTeacher, 0, Loc.T("Kamenní strážci"),
                Loc.T("Chrám hlídají kamenní strážci, kněží a runoví dozorci. Nejsou živí – drží je runy, které Kharzulovi kněží vyryli. Projdi chrámem a rozbij 30 z nich, uvidíš, kam runy vedou."),
                Loc.T("Runy z jejich hrudí vedou dolů, do pastí ve druhém patře. Kharzul tam ukryl kámen Fuanoh, ze kterého bere sílu."),
                Loc.T("Zabij 30 nepřátel v Zapečetěném chrámu"), QuestType.Kill, "map:4", 30, 53, X(53, 0.9f), 5000000, R("precious_gem", 3), R("skill_book", 3)).V2(36).V3(36),
            Q(5, NpcKind.Guard, 1, Loc.T("Srdce pastí"),
                Loc.T("Ve druhém patře chrámu jsou padající kameny a ohnivé trysky – dívej se na značky na zemi. Za zamčenými dveřmi (otevřou je dvě páky naráz) stojí Fuanoh Chrámu, Kharzulovo srdce. Znič ho."),
                Loc.T("Fuanoh Chrámu se rozpadl a Kharzul zařval tak, že se zatřásly hradby Sodenu. Teď je slabší než kdykoli předtím. Je čas."),
                Loc.T("Znič Fuanoh Chrámu (Chrám – Síň Fuanohu, 2. patro)"), QuestType.Kill, "metin_temple", 1, 56, X(56, 0.9f), 8000000, R("master_book"), R("blessing_scroll", 3)).V2(37).V3(37),
            new QuestDef { chapter = 5, giver = NpcKind.OldWoman, giverMap = 0, turnIn = NpcKind.OldWoman, turnInMap = 0, title = Loc.T("Strážce pečeti"),
                text = Loc.T("Kharzul čeká ve Svatyni pečeti pod druhým patrem. Až ho zraníš, probudí strážce a rozpálí podlahu – a nakonec bude chtít strhnout celý chrám s sebou. Nechoď sám. A vrať se."),
                doneText = Loc.T("Vrátil ses… a Kharzul ne. Pečeť už nikoho nedrží, protože už není koho držet. Od dnešního dne jsi Strážce pečeti. Tohle patří tobě."),
                goal = Loc.T("Poraz Kharzula, strážce pečeti (Chrám – Svatyně pečeti)"), type = QuestType.Kill, target = "boss_temple", count = 1, minLevel = 59,
                rewardExp = X(59, 1.2f), rewardYang = 20000000, items = new[] { R("seal_sword", 1, 7), R("seal_plate", 1, 5), R("master_book", 2) }, sealTitle = true }.V2(38).V3(38),
            // ---------- v0.29.0 (L2): kapitola 7 – Les šepotů ----------
            Q(6, NpcKind.OldWoman, 0, Loc.T("Hlas z lesa"),
                Loc.T("Od Kharzulova pádu nespím. Každou noc slyším šepot – z Lesa šepotů, kam nikdo nechodí. Teleportér tě tam pošle. Najdi hajného Borka v tábořišti a zjisti, co se děje."),
                Loc.T("Stařenka tě posílá? Pak už to slyší i ve vesnici. Dobře, že jsi tady. Les se probouzí – a není to dobrý sen."),
                Loc.T("Dojdi do Lesa šepotů (Teleportér, Lv 60+)"), QuestType.Goto, "forest", 1, 60, X(60, 0.3f), 6000000, R("red_potion_l", 15)).To(NpcKind.Guard, Forest.MapIndex),
            Q(6, NpcKind.Guard, Forest.MapIndex, Loc.T("Probouzející se stromy"),
                Loc.T("Pařezy, na kterých jsem dvacet let sedával, se zvedají a chodí. Vypadají jako obyčejné, dokud nejsi u nich. Vyčisti Šeptající okraj, ať se dá projít hlouběji."),
                Loc.T("Dýchat se dá líp. Pod kůrou těch pařezů něco svítilo… Bylinkářka Vesna to chce vidět."),
                Loc.T("Zabij 45 nepřátel v pásmu Šeptající okraj"), QuestType.Kill, "zone:Šeptající okraj", 45, 61, X(61, 0.9f), 6500000, R("whisper_shoes", 1, 3)),
            Q(6, NpcKind.GeneralStore, Forest.MapIndex, Loc.T("Svítící houby"),
                Loc.T("To světlo pod kůrou znám. Šepotky – houby, které rostou jen tam, kde les nemůže usnout. Na Houbovém palouku jich poznáš jantarově zářící. Přines mi 8, ale tiše, při sbírání tě monstra vyruší."),
                Loc.T("Podívej, světlo v nich tepe jako srdce. Ty houby pijí z kořenů Stromu duší. A něco ten strom kazí."),
                Loc.T("Nasbírej 8 šepotek (Houbový palouk)"), QuestType.Gather, "glowcaps", 8, 63, X(63, 0.7f), 7000000, R("green_potion_l", 3), R("purple_potion_l", 3)),
            Q(6, NpcKind.GeneralStore, Forest.MapIndex, Loc.T("Bludičky"),
                Loc.T("Bludičky na palouku lákají lidi mezi výtrusníky. Kdo za nimi jde, ráno už je z něj jen hromádka výtrusů. Vyčisti Houbový palouk."),
                Loc.T("Na palouku je tma – a to je dobře. Borek našel v lese kámen, který tam dřív nebyl."),
                Loc.T("Zabij 45 nepřátel v pásmu Houbový palouk"), QuestType.Kill, "zone:Houbový palouk", 45, 64, X(64, 0.9f), 7500000, R("amber_bracelet", 1, 2)),
            Q(6, NpcKind.Guard, Forest.MapIndex, Loc.T("Kámen šepotu"),
                Loc.T("Mezi stromy stojí kameny Fuanoh porostlé mechem. Když k nim přiložíš ucho, slyšíš hlasy těch, kdo se v lese ztratili. Znič dva Fuanohy Šepotu."),
                Loc.T("Hlasy ztichly, jen jeden zůstal. Žena. Říká své jméno pořád dokola: Morwen."),
                Loc.T("Znič 2 Fuanohy Šepotu (Šeptající okraj, Houbový palouk)"), QuestType.Kill, "metin_whisper", 2, 66, X(66, 0.9f), 8000000, R("whisper_helmet", 1, 3)),
            Q(6, NpcKind.Guard, Forest.MapIndex, Loc.T("Utopenci v mlze"),
                Loc.T("Morwen byla hajná přede mnou. Šla do mokřadu a nevrátila se – a ti, co ji šli hledat, tam bloudí dodnes. Vyčisti Mlžný mokřad, dej jim pokoj."),
                Loc.T("Odpočívají. Teď zbývá ona."),
                Loc.T("Zabij 45 nepřátel v pásmu Mlžný mokřad"), QuestType.Kill, "zone:Mlžný mokřad", 45, 68, X(68, 1f), 9000000, R("whisper_shield", 1, 3)),
            Q(6, NpcKind.Guard, Forest.MapIndex, Loc.T("Stín v mlze"),
                Loc.T("Morwen chodí po mokřadu s lucernou, která nesvítí. Už to není člověk. Prosím, ukonči to za mě – já bych to nedokázal."),
                Loc.T("Děkuju. V její lucerně byl lístek: „Eldrun mě neslyší. Střep mu dorostl až k srdci.“ Eldrun je strážce lesa. Bydlí na vrcholu Stromu duší."),
                Loc.T("Poraz Morwen, šepot mlhy (Mlžný mokřad)"), QuestType.Kill, "elite_morwen", 1, 69, X(69, 0.9f), 10000000, R("precious_gem", 4), R("skill_book", 3)),
            Q(6, NpcKind.GeneralStore, Forest.MapIndex, Loc.T("Srdce lesa"),
                Loc.T("Střep Fuanohu v srdci strážce… proto les nespí. Strážkyně stromu tě pustí dovnitř. Vystup po větvích co nejvýš a oslab ty, kdo ho hlídají, ať se k Eldrunovi vůbec dá dojít."),
                Loc.T("Strom se třese. Eldrun o tobě ví. Odpočiň si, vezmi přátele a jdi až nahoru."),
                Loc.T("Zabij 30 nepřátel ve Stromu duší (vchod uprostřed lesa)"), QuestType.Kill, "map:8", 30, 70, X(70, 1.1f), 12000000, R("whisper_sword", 1, 3), R("master_book")),
            new QuestDef { chapter = 6, giver = NpcKind.Guard, giverMap = Forest.MapIndex, turnIn = NpcKind.OldWoman, turnInMap = 0, title = Loc.T("Strážce lesa"),
                text = Loc.T("Eldrun sázel tenhle les, když ještě nestála Reeka. Zlý není – jen neslyší nic než ten střep. Probojuj se na vrchol koruny a uspi ho. Kořeny vyráží tam, kde stojíš, a plody padají shora – pořád se hýbej. Pak to řekni Stařence."),
                doneText = Loc.T("Je ticho… poprvé za celé měsíce. Les usnul a ty s ním můžeš taky. Hajní říkají, že ti stromy ustupují z cesty. Tak se daří jen příteli lesa."),
                goal = Loc.T("Poraz Eldruna, strážce lesa (Strom duší – Vrchol koruny)"), type = QuestType.Kill, target = "boss_forest", count = 1, minLevel = 73,
                rewardExp = X(73, 1.3f), rewardYang = 30000000, items = new[] { R("whisper_sword", 1, 7), R("whisper_plate", 1, 5), R("master_book", 2) }, forestTitle = true },
        };

        // ------------------------------------------------------------------ v0.20.0 (Q7): vedlejší úkoly – běží souběžně s příběhem, každý jen jednou
        public static readonly QuestDef[] Sides =
        {
            S("s_alpha", NpcKind.Villager, 0, Loc.T("Vůdci smeček"),
                Loc.T("Ledoví vůdci smeček vedou vlky až k plotům. Když padne vůdce, smečka se rozuteče. Zabij jich 6."),
                Loc.T("Smečky bez vůdců jsou jen vyděšení vlci. Díky, teď se aspoň vyspím."),
                Loc.T("Zabij 6 Ledových vůdců smečky (Vlčí pláně)"), "alpha_blue_wolf", 6, 7, R("red_potion_s", 10)),
            S("s_tiger", NpcKind.ArmorShop, 0, Loc.T("Tygří kůže"),
                Loc.T("Z tygří kůže šiju nejlepší vycpávky pod zbroj. Pruhovaní slídilové v Tygřích horách mají kůži tvrdou jako kůra. Zabij jich 12."),
                Loc.T("Krásné kůže. Z těch ušiju vycpávky pro celou stráž – a pro tebe tohle."),
                Loc.T("Zabij 12 Pruhovaných slídilů (Tygří hory)"), "tiger", 12, 17, R("blessing_scroll")),
            S("s_white_tiger", NpcKind.WeaponShop, 0, Loc.T("Sněžní pruhouni"),
                Loc.T("Sněžní pruhouni sestoupili z vrcholků a loví u pečeti. Prý je vábí kouř z kamenů. Zabij jich 8, než najdou cestu dolů."),
                Loc.T("Pruhouni jsou zpátky ve skalách. Vezmi si tohle, ať máš čím bojovat dál."),
                Loc.T("Zabij 8 Sněžných pruhounů (Tygří hory)"), "white_tiger", 8, 22, R("enchant_item")),
            S("s_savage_archer", NpcKind.ArmorShop, 1, Loc.T("Střelci z plání"),
                Loc.T("Střelci Rudých tesáků střílejí po každém, kdo nese rudu do Sodenu. Zabij jich 12."),
                Loc.T("Karavany zase chodí. Tady máš něco na památku."),
                Loc.T("Zabij 12 Střelců Rudých tesáků (Pláně Rudých tesáků)"), "savage_archer", 12, 28, R("blessing_scroll", 2)),
            S("s_bw_archer", NpcKind.Villager, 1, Loc.T("Šípy z mlhy"),
                Loc.T("Z mlhy v kaňonu létají šípy. Střelci Popelavé mlhy tam čekají na každého, kdo se přiblíží. Zabij jich 12."),
                Loc.T("Kaňon je tišší. Snad se tam teď odvážím pro dřevo."),
                Loc.T("Zabij 12 Střelců Popelavé mlhy (Kaňon Popelavé mlhy)"), "blackwind_archer", 12, 33, R("red_potion_l", 10)),
            S("s_vargas", NpcKind.WeaponShop, 1, Loc.T("Popelavý Vargas"),
                Loc.T("Vargas byl můj učeň. Pak utekl do kaňonu k Popelavé mlze a teď jim kuje zbraně a sám je nosí. Poraz ho – a přines mi jeho kladivo."),
                Loc.T("Tohle kladivo jsem mu kdysi dal… Škoda ho. Vezmi si runu, zaslouží si lepšího majitele než on."),
                Loc.T("Poraz Popelavého Vargase (Kaňon Popelavé mlhy)"), "elite_vargas", 1, 34, R("reinforce_item")),
            S("s_slinger", NpcKind.Teleporter, WorldMap.ValleyIndex, Loc.T("Orčí praky"),
                Loc.T("Orčí prakovníci trefují i ptáky v letu. Když jdu mezi tábořišti, chodím shrbený. Zabij 12 Orčích prakovníků na okraji údolí."),
                Loc.T("Konečně můžu chodit vzpřímeně. Díky."),
                Loc.T("Zabij 12 Orčích prakovníků (Okraj údolí)"), "orc_slinger", 12, 37, R("blessing_scroll", 2)),
            S("s_maniac", NpcKind.GeneralStore, 1, Loc.T("Zuřivci z výšin"),
                Loc.T("Zuřivci Kostěného klanu přepadli můj vůz a rozbili všechny lahvičky. Zabij jich 12, ať to nemají zadarmo."),
                Loc.T("To jim stačí. Tady máš lektvary – ty, co přežily."),
                Loc.T("Zabij 12 Zuřivců Kostěného klanu (Výšiny Kostěného klanu)"), "bestial_maniac", 12, 39, R("red_potion_l", 15)),
            S("s_berserker", NpcKind.Teleporter, WorldMap.ValleyIndex, Loc.T("Berserkři z rokle"),
                Loc.T("Orčí berserkři z Totemové rokle útočí na tábořiště a necítí bolest. Zabij jich 12, než se dostanou až sem."),
                Loc.T("Tábořiště je v bezpečí. Vezmi si runu, mně by k ničemu nebyla."),
                Loc.T("Zabij 12 Orčích berserkrů (Totemová rokle)"), "orc_berserker", 12, 44, R("enchant_item", 2)),
            S("s_raider", NpcKind.Teleporter, WorldMap.ValleyIndex, Loc.T("Nájezdníci"),
                Loc.T("Orčí nájezdníci kradou zásoby z tábořišť a střílejí z dálky. Zabij jich 12 v Tábořišti Krvavých klů."),
                Loc.T("Zásoby zase dojdou až k nám. Díky."),
                Loc.T("Zabij 12 Orčích nájezdníků (Tábořiště Krvavých klů)"), "orc_raider", 12, 49, R("reinforce_item")),
            S("s_ravager", NpcKind.Teleporter, WorldMap.ValleyIndex, Loc.T("Pustošitelé"),
                Loc.T("Orčí pustošitelé z Popelavé pláně pálí všechno, co najdou, i stromy kolem tábořišť. Zabij jich 12."),
                Loc.T("Kouř z pláně řídne. Tady máš, co jsem našel u jednoho z nich."),
                Loc.T("Zabij 12 Orčích pustošitelů (Popelavá pláň)"), "orc_ravager", 12, 52, R("enchant_item", 2)),
            S("s_priest", NpcKind.SkillTeacher, 0, Loc.T("Kněží chrámu"),
                Loc.T("Orčí kněží v prvním patře chrámu léčí kamenné strážce a znovu jim vrývají runy. Zabij jich 12 a strážci budou křehčí."),
                Loc.T("Bez kněží se runy rozpadají samy. Dobře."),
                Loc.T("Zabij 12 Orčích kněží chrámu (Zapečetěný chrám)"), "temple_priest", 12, 53, R("skill_book", 2)),
            S("s_rune_warden", NpcKind.OldWoman, 0, Loc.T("Runoví dozorci"),
                Loc.T("Runoví dozorci ve druhém patře chrámu hlídají pasti. Každý nosí runu, kterou bych ráda prozkoumala. Zabij jich 10."),
                Loc.T("Ty runy jsou starší než chrám… Vezmi si tuhle, mně stačí jedna."),
                Loc.T("Zabij 10 Runových dozorců (Zapečetěný chrám)"), "rune_warden", 10, 55, R("reinforce_item")),
            S("s_flame_priest", NpcKind.Blacksmith, 0, Loc.T("Plamen pro výheň"),
                Loc.T("Plamenní kněží v chrámu nosí plamen, který nezhasne. S ním bych kul i obsidián. Zabij jich 10 a přines mi jejich žár."),
                Loc.T("Ten žár je neskutečný. Za to ti něco dlužím – tady."),
                Loc.T("Zabij 10 Plamenných kněží (Zapečetěný chrám)"), "flame_priest", 10, 56, R("enchant_item", 2)),
            S("s_golem", NpcKind.Blacksmith, 1, Loc.T("Obsidiánová kůže"),
                Loc.T("Obsidiánoví kolosové v chrámu mají kůži tvrdší než ocel. Zabij jich 8 a já zjistím, jak ji zpracovat."),
                Loc.T("Obsidián se dá kovat jen v plameni z chrámu… ale už vím jak. Díky."),
                Loc.T("Zabij 8 Obsidiánových kolosů (Zapečetěný chrám)"), "obsidian_golem", 8, 57, R("reinforce_item"), R("blessing_scroll", 2)),
            // v0.29.0: Les šepotů
            S("s_wood_wolf", NpcKind.Guard, Forest.MapIndex, Loc.T("Vlci v mechu"),
                Loc.T("Mechoví vlci leží v kapradí a nejsou vidět, dokud nezavrčí. Přišel jsem tak o tři psy. Zabij jich 14."),
                Loc.T("Díky. Štěně už mám vybrané."),
                Loc.T("Zabij 14 Mechových vlků (Šeptající okraj)"), "wood_wolf", 14, 62, R("blessing_scroll", 3)),
            S("s_wood_boar", NpcKind.GeneralStore, Forest.MapIndex, Loc.T("Houby na hřbetě"),
                Loc.T("Houboví kanci vyrývají celý palouk a šepotky pak nemají kde růst. Zabij jich 14."),
                Loc.T("Palouk se zotaví. Z jednoho kance mám hub na celou zimu."),
                Loc.T("Zabij 14 Houbových kanců (Houbový palouk)"), "wood_boar", 14, 65, R("red_potion_l", 20)),
            S("s_wood_treant", NpcKind.Teleporter, Forest.MapIndex, Loc.T("Stromy, které chodí"),
                Loc.T("Včera stál u mých kamenů strom. Dnes tam není. Najdi Živé stromy v mokřadu a hvozdu – poznáš je až zblízka – a poraz jich 10."),
                Loc.T("Teď už si počítám jen ty, co stojí. Tady máš něco za odvahu."),
                Loc.T("Poraz 10 Živých stromů (Mlžný mokřad, Kořenový hvozd)"), "wood_treant", 10, 69, R("reinforce_item", 2)),
            S("s_wood_banshee", NpcKind.GeneralStore, Forest.MapIndex, Loc.T("Kvílení ve hvozdu"),
                Loc.T("Když přízraky ve hvozdu kvílí, praskají mi lahvičky. Zabij jich 12, nebo budu léčit jen čajem."),
                Loc.T("Ticho a celé sklo. Vezmi si tohle."),
                Loc.T("Zabij 12 Kvílejících přízraků (Kořenový hvozd)"), "wood_banshee", 12, 71, R("enchant_item", 3)),
            // v0.24.0: řemesla v Přístavu Kaleth (řady po 3 úkolech, od Lv 40)
            L("k_fish1", null, NpcKind.Fisherman, QuestType.Fish, Loc.T("Rybářský křest"),
                Loc.T("Každý rybář začínal se sardinkami. Kup si u mě prut a návnadu, postav se na molo čelem k moři a chyť 10 ryb – jakýchkoli."),
                Loc.T("Deset ryb a žádná neutekla? Ruku máš klidnou. Ukážu ti, jak číst vodu – hned poznáš, kde berou lepší ryby."),
                Loc.T("Chyť 10 ryb (molo nebo pláž)"), "any", 10, 0.3f, 150, R("bait", 20)),
            L("k_fish2", "k_fish1", NpcKind.Fisherman, QuestType.Fish, Loc.T("Okouni u mola"),
                Loc.T("Okouni se drží u sloupů mol, kde je stín. Na háček jdou opatrně, tak zasekni až ve chvíli, kdy se splávek opravdu potopí. Chyť 3 okouny."),
                Loc.T("Pěkní okouni! Ten největší si nechám na večeři. Teď už jsi skoro rybář – ještě jedna zkouška."),
                Loc.T("Chyť 3 okouny mořské"), "fish_bass", 3, 0.4f, 500, R("bait", 30)),
            L("k_fish3", "k_fish2", NpcKind.Fisherman, QuestType.Fish, Loc.T("Kluzký úhoř"),
                Loc.T("Úhoři jsou silní a vykrucují se – kdo je udrží v zeleném poli, je opravdový rybář. Chyť 2 úhoře a jsi jedním z nás."),
                Loc.T("Dva úhoři! Teď jsi rybář z Kalethu. Vezmi si tohle a ať ti to bere."),
                Loc.T("Chyť 2 úhoře"), "fish_eel", 2, 0.6f, 600, R("bait", 50), R("blessing_scroll", 2)),
            L("k_mine1", null, NpcKind.Miner, QuestType.Mine, Loc.T("První kopnutí"),
                Loc.T("Krumpáč se drží oběma rukama a seká se do žíly, ne do skály. Kup si ho u mě a vytěž v dolech 10 rud – jakýchkoli."),
                Loc.T("Deset rud a ruce ještě máš? Dobře. Ukážu ti, kde v lomu teče stříbro."),
                Loc.T("Vytěž 10 rud (Doly Kalethu)"), "any", 10, 0.3f, 600),
            L("k_mine2", "k_mine1", NpcKind.Miner, QuestType.Mine, Loc.T("Stříbrná žíla"),
                Loc.T("Stříbro má světlejší žíly a je tvrdší než měď. S tvou úrovní už ho useknete. Vytěž 3 kusy stříbrné rudy."),
                Loc.T("Krásné stříbro. Z toho by ti kovář Tarik ukul leccos. Teď tě pošlu dál – do Suché rokle."),
                Loc.T("Vytěž 3 stříbrné rudy"), "ore_silver", 3, 0.4f, 300),
            L("k_mine3", "k_mine2", NpcKind.Miner, QuestType.Mine, Loc.T("Suchá rokle"),
                Loc.T("Západně od města se v dunách táhne Suchá rokle. Žíly tam leží v kamenných stěnách a čím hlouběji jdeš, tím jsou vzácnější. Vytěž tam 5 rud."),
                Loc.T("Rokli jsi zvládl. Teď jsi horník z Kalethu – tady máš něco na památku."),
                Loc.T("Vytěž 5 rud v Suché rokli"), "ravine", 5, 0.6f, 400, R("reinforce_item"), R("blessing_scroll", 2)),
        };

        public static QuestDef Current(PlayerData d) => d.questStage >= 0 && d.questStage < List.Length ? List[d.questStage] : null;

        public static bool Matches(QuestDef q, MobDef m) => Matches(q, m, null);
        public static bool Matches(QuestDef q, MobDef m, Vector3? pos) => KillValue(q, m, pos) > 0;

        /// <summary>
        /// Kolik zabití monstrum přidá k úkolu (0 = nepočítá se). v0.20.0 (Q2, Q5): „zone:“ = jakékoli monstrum v pásmu, „map:“ = v dungeonu;
        /// kámen Fuanoh se tam počítá za 5 (hráč za něj dostane víc EXP i postupu).
        /// </summary>
        public static int KillValue(QuestDef q, MobDef m, Vector3? pos)
        {
            if (q == null || m == null || q.type != QuestType.Kill) return 0;
            if (q.IsZone || q.IsMapKill)
            {
                if (!pos.HasValue) return 0;
                var map = WorldMap.At(pos.Value);
                if (map == null) return 0;
                if (q.IsMapKill) { if (map.index != MapOf(q)) return 0; }
                else
                {
                    var z = map.IsDungeon ? null : map.ZoneAt(pos.Value);
                    if (z == null || z.name != Loc.T(ZoneName(q))) return 0;
                }
                return m.isMetin ? MetinZoneValue : 1;
            }
            if (q.target == "metin") return m.isMetin ? 1 : 0;
            if (q.target == "boss") return m.isBoss ? 1 : 0;
            return q.target == m.id ? 1 : 0;
        }

        public const int MetinZoneValue = 5;
        public static string ZoneName(QuestDef q) => q.IsZone ? q.target.Substring(5) : null;
        public static int MapOf(QuestDef q) => q.IsMapKill && int.TryParse(q.target.Substring(4), out int i) ? i : -1;

        /// <summary>Mapa, kde leží pásmo úkolu (-1 = neznámé).</summary>
        public static int ZoneMap(QuestDef q)
        {
            if (!q.IsZone) return -1;
            string n = Loc.T(ZoneName(q));
            foreach (var m in WorldMap.All) foreach (var z in m.zones) if (z.name == n) return m.index;
            return -1;
        }

        public static WorldMap.Zone FindZone(QuestDef q, out WorldMap map)
        {
            map = null;
            if (!q.IsZone) return null;
            string n = Loc.T(ZoneName(q));
            foreach (var m in WorldMap.All) foreach (var z in m.zones) if (z.name == n) { map = m; return z; }
            return null;
        }

        /// <summary>v0.18.0 (U1): NPC daného druhu na mapě (null, když mapa ještě není postavená).</summary>
        public static Npc FindNpc(NpcKind k, int map)
        {
            if (World.I != null) foreach (var n in World.I.npcs) if (Is(n, k, map)) return n;
            return null;
        }

        /// <summary>map &lt; 0 = na kterékoli mapě (nástěnky).</summary>
        static bool Is(Npc n, NpcKind k, int map) => n != null && n.kind == k && (map < 0 || WorldMap.At(n.transform.position).index == map);
        public static bool IsGiver(QuestDef q, Npc n) => Is(n, q.giver, q.giverMap);
        public static bool IsTurnIn(QuestDef q, Npc n) => Is(n, q.turnIn, q.turnInMap);

        // ------------------------------------------------------------------ stav úkolu (příběh / vedlejší / denní)
        public static SideQuestState SideState(PlayerData d, string id, bool create = false)
        {
            if (d.sideQuests == null) d.sideQuests = new System.Collections.Generic.List<SideQuestState>();
            foreach (var s in d.sideQuests) if (s.id == id) return s;
            if (!create) return null;
            var n = new SideQuestState { id = id };
            d.sideQuests.Add(n);
            return n;
        }

        /// <summary>v0.24.0: předchozí úkol řady je odevzdaný (nebo žádný není).</summary>
        public static bool AfterDone(PlayerData d, QuestDef q) { if (q.after == null) return true; var a = SideState(d, q.after); return a != null && a.state == 2; }

        public static bool Accepted(PlayerData d, QuestDef q)
        {
            if (q == null) return false;
            switch (q.kind)
            {
                case QuestKind.Main: return Current(d) == q && d.questAccepted;
                case QuestKind.Side: { var s = SideState(d, q.id); return s != null && s.state == 1; }
                default: RefreshDaily(d); return d.dailyState == 1;
            }
        }

        public static int RawProgress(PlayerData d, QuestDef q)
        {
            switch (q.kind)
            {
                case QuestKind.Main: return d.questProgress;
                case QuestKind.Side: { var s = SideState(d, q.id); return s != null ? s.progress : 0; }
                default: return d.dailyProgress;
            }
        }

        public static void SetProgress(PlayerData d, QuestDef q, int v)
        {
            switch (q.kind)
            {
                case QuestKind.Main: d.questProgress = v; break;
                case QuestKind.Side: SideState(d, q.id, true).progress = v; break;
                default: d.dailyProgress = v; break;
            }
        }

        /// <summary>v0.24.0: úlovek nebo vytěžená ruda – postup přijatých úkolů řemesel. what = id ryby / rudy, ravine = žíla v Suché rokli.</summary>
        public static void OnLifeSkill(Character ch, QuestType type, string what, int n, bool ravine)
        {
            var d = ch.data;
            foreach (var q in Sides)
            {
                if (q.type != type || !Accepted(d, q)) continue;
                bool ok = q.target == "any" || q.target == what || (q.target == "ravine" && ravine);
                if (!ok) continue;
                int before = RawProgress(d, q);
                if (before >= q.count) continue;
                int v = Mathf.Min(q.count, before + n);
                SetProgress(d, q, v);
                ch.Msg(q.title + ": " + v + " / " + q.count, new Color(0.55f, 1f, 0.55f));
                if (v >= q.count) ch.Msg(Loc.T("Úkol „") + q.title + Loc.T("“ je hotový – vrať se za zadavatelem."), new Color(0.55f, 1f, 0.55f));
            }
            ch.Changed();
        }

        /// <summary>Přijaté úkoly: příběh, vedlejší, denní.</summary>
        // ---------- v0.26.0 (K1): sledované úkoly a cíl šipky ----------
        public const string HorseKey = "horse";
        public static string Key(QuestDef q) => q == null ? "" : q.kind == QuestKind.Main ? "main" : q.kind == QuestKind.Daily ? "daily" : q.id;
        public static bool Tracked(PlayerData d, string key) => d.untracked == null || !d.untracked.Contains(key);
        public static void SetTracked(PlayerData d, string key, bool on)
        {
            if (d.untracked == null) d.untracked = new System.Collections.Generic.List<string>();
            d.untracked.Remove(key);
            if (!on) { d.untracked.Add(key); if (d.navQuest == key) d.navQuest = ""; }
        }
        /// <summary>Šipka vede k tomuto úkolu (znovu kliknutím zpět na automatiku); úkol se zároveň začne sledovat.</summary>
        public static void ToggleNav(PlayerData d, string key)
        {
            d.navQuest = d.navQuest == key ? "" : key;
            if (d.navQuest == key) SetTracked(d, key, true);
        }

        public static System.Collections.Generic.List<QuestDef> Active(PlayerData d)
        {
            var l = new System.Collections.Generic.List<QuestDef>();
            var c = Current(d);
            if (c != null && d.questAccepted) l.Add(c);
            if (d.sideQuests != null)
                foreach (var s in d.sideQuests) if (s.state == 1) { var q = Side(s.id); if (q != null) l.Add(q); }
            var dq = Daily(d);
            if (dq != null && d.dailyState == 1) l.Add(dq);
            return l;
        }

        public static QuestDef Side(string id)
        {
            foreach (var q in Sides) if (q.id == id) return q;
            return null;
        }

        /// <summary>Postup úkolu (u „přines“ podle počtu v inventáři).</summary>
        public static int Progress(QuestDef q, Character ch)
        {
            if (q.type == QuestType.Collect) return Mathf.Min(q.count, ch.inv.Count(q.target));
            return Mathf.Min(q.count, RawProgress(ch.data, q));
        }

        public static bool Done(QuestDef q, Character ch) => Accepted(ch.data, q) && Progress(q, ch) >= q.count;

        // ------------------------------------------------------------------ v0.20.0 (Q8): denní úkol z nástěnky
        /// <summary>v0.21.0 (K10): čas do nového denního úkolu (místní půlnoc).</summary>
        public static System.TimeSpan DailyLeft => System.DateTime.Now.Date.AddDays(1) - System.DateTime.Now;
        public static string DailyLeftText()
        {
            var t = DailyLeft;
            return t.TotalHours >= 1 ? (int)t.TotalHours + " h " + t.Minutes.ToString("00") + " min" : t.Minutes + " min " + t.Seconds.ToString("00") + " s";
        }

        public static int Today => (int)(System.DateTime.Now.Date - new System.DateTime(2026, 1, 1)).TotalDays;

        /// <summary>Pásma pro denní úkol: mapa, cíl a rozsah levelů hráče.</summary>
        static readonly (string target, int lo, int hi)[] DailyZones =
        {
            ("zone:Okolí vesnice", 1, 6), ("zone:Vlčí pláně", 6, 10), ("zone:Medvědí lesy", 10, 16), ("zone:Tygří hory", 16, 25),
            ("zone:Pláně Rudých tesáků", 25, 31), ("zone:Kaňon Popelavé mlhy", 31, 36), ("zone:Výšiny Kostěného klanu", 36, 41), ("zone:Okraj údolí", 35, 40),
            ("zone:Totemová rokle", 40, 46), ("zone:Tábořiště Krvavých klů", 45, 51), ("zone:Popelavá pláň", 50, 55), ("zone:Chrámové předhůří", 51, 56), ("map:4", 53, 61), ("zone:Šeptající okraj", 60, 65), ("zone:Houbový palouk", 63, 68), ("zone:Mlžný mokřad", 66, 72), ("zone:Kořenový hvozd", 70, 99), ("map:8", 71, 99),
        };
        public const int DailyCount = 40;

        /// <summary>Nový den = nový úkol (přijatý, ale nesplněný úkol ze včerejška zmizí).</summary>
        public static void RefreshDaily(PlayerData d)
        {
            int t = Today;
            if (d.dailyDay == t) return;
            d.dailyDay = t; d.dailyState = 0; d.dailyProgress = 0; d.dailyTarget = null; d.dailyLevel = 0;
        }

        static QuestDef dailyCache; static string dailyKey;

        /// <summary>Dnešní úkol z nástěnky (přijatý drží pásmo a level z doby přijetí; nepřijatý se řídí levelem hráče).</summary>
        public static QuestDef Daily(PlayerData d)
        {
            RefreshDaily(d);
            string target = d.dailyTarget; int lvl = d.dailyLevel;
            if (d.dailyState == 0 || string.IsNullOrEmpty(target))
            {
                lvl = d.level;
                var cands = new System.Collections.Generic.List<string>();
                foreach (var z in DailyZones) if (lvl >= z.lo && lvl < z.hi) cands.Add(z.target);
                if (cands.Count == 0) cands.Add(DailyZones[0].target);
                target = cands[(Today + lvl) % cands.Count];
            }
            string key = target + "|" + lvl;
            if (dailyCache != null && dailyKey == key) return dailyCache;
            bool map = target.StartsWith("map:");
            string where = target == "map:8" ? Loc.T("ve Stromu duší") : map ? Loc.T("v Zapečetěném chrámu") : Loc.T("v pásmu ") + Loc.T(target.Substring(5));
            var items = lvl < 15 ? new[] { R("red_potion_m", 10), R("blessing_scroll") } : new[] { R("reinforce_item"), R("enchant_item", 2) };
            dailyCache = new QuestDef
            {
                id = "daily", kind = QuestKind.Daily, chapter = -1, giver = NpcKind.NoticeBoard, giverMap = -1, turnIn = NpcKind.NoticeBoard, turnInMap = -1,
                title = Loc.T("Denní úkol: ") + (target == "map:8" ? Loc.T("Strom duší") : map ? Loc.T("Zapečetěný chrám") : Loc.T(target.Substring(5))),
                text = Loc.T("Vzkaz na nástěnce: „Kdo vyčistí okolí, dostane od rady odměnu. Platí do půlnoci.“ Zabij 40 nepřátel ") + where + Loc.T(". Kámen Fuanoh se počítá za 5."),
                doneText = Loc.T("Na nástěnce je připíchnutý váček s odměnou a vzkaz: „Díky. Zítra tu bude další prosba.“"),
                goal = Loc.T("Zabij 40 nepřátel ") + where, type = QuestType.Kill, target = target, count = DailyCount, minLevel = 1,
                rewardExp = X(Mathf.Max(1, lvl), 0.35f), rewardYang = 1000 + lvl * lvl * 80, items = items,
            };
            dailyKey = key;
            return dailyCache;
        }

        // ------------------------------------------------------------------ značky a nabídka u NPC
        public enum Mark { None, Available, Locked, InProgress, Ready }
        static int Rank(Mark m) => m == Mark.Ready ? 4 : m == Mark.Available ? 3 : m == Mark.InProgress ? 2 : m == Mark.Locked ? 1 : 0;

        /// <summary>Značka jednoho úkolu u NPC.</summary>
        public static Mark MarkOf(QuestDef q, Npc n, Character ch)
        {
            var d = ch.data;
            bool acc = Accepted(d, q);
            if (!acc)
            {
                if (!IsGiver(q, n)) return Mark.None;
                if (q.kind == QuestKind.Side) { var s = SideState(d, q.id); if (s != null && s.state != 0) return Mark.None; if (!AfterDone(d, q)) return Mark.None; return d.level >= q.minLevel ? Mark.Available : Mark.None; }
                if (q.kind == QuestKind.Daily) return d.dailyState == 0 ? Mark.Available : Mark.None;
                return d.level >= q.minLevel ? Mark.Available : Mark.Locked;
            }
            if (!IsTurnIn(q, n)) return Mark.None;
            if (q.type == QuestType.Talk) return Mark.Ready;
            return Done(q, ch) ? Mark.Ready : Mark.InProgress;
        }

        /// <summary>Úkoly, které se ukážou v rozhovoru s NPC (nabídka, rozpracované, k odevzdání).</summary>
        public static System.Collections.Generic.List<QuestDef> AtNpc(Npc n, Character ch)
        {
            var l = new System.Collections.Generic.List<QuestDef>();
            var d = ch.data;
            if (n == null) return l;
            var c = Current(d);
            if (c != null && MarkOf(c, n, ch) != Mark.None) l.Add(c);
            foreach (var q in Sides) if (MarkOf(q, n, ch) != Mark.None) l.Add(q);
            if (n.kind == NpcKind.NoticeBoard) { var dq = Daily(d); if (dq != null && (d.dailyState != 2)) l.Add(dq); }
            return l;
        }

        /// <summary>Značka nad NPC: ! = nový úkol, ? = odevzdat, šedý ? = rozpracovaný úkol, šedý ! = úkol od vyššího levelu.</summary>
        public static Mark MarkFor(Npc n, Character ch)
        {
            var d = ch.data;
            if (n.kind == NpcKind.Stablemaster && WorldMap.At(n.transform.position).index == 0)
            {
                if (d.horseQuest == 0) return d.level >= LocalPlayer.HorseQuestLevel ? Mark.Available : Mark.Locked;
                if (d.horseQuest == 1) return d.horseQuestProgress >= LocalPlayer.HorseQuestCount ? Mark.Ready : Mark.InProgress;
                // v0.27.0 (H8): Jezdecký výcvik
                if (d.rideQuest == 0) return d.level >= LocalPlayer.RideQuestLevel ? Mark.Available : Mark.Locked;
                if (d.rideQuest == 1) return d.rideQuestKills >= LocalPlayer.RideQuestKills && d.rideQuestMeters >= LocalPlayer.RideQuestMeters ? Mark.Ready : Mark.InProgress;
                return Mark.None;
            }
            Mark best = MainMarkFor(n, ch);
            foreach (var q in Sides) { var m = MarkOf(q, n, ch); if (Rank(m) > Rank(best)) best = m; }
            if (n.kind == NpcKind.NoticeBoard) { var m = MarkOf(Daily(d), n, ch); if (Rank(m) > Rank(best)) best = m; }
            return best;
        }

        /// <summary>Značka jen podle příběhu (testy).</summary>
        public static Mark MainMarkFor(Npc n, Character ch)
        {
            var q = Current(ch.data);
            return q == null ? Mark.None : MarkOf(q, n, ch);
        }

        /// <summary>Jméno NPC a vesnice („Strážce brány (Reeka)“).</summary>
        public static string NpcLabel(NpcKind k, int map)
        {
            if (k == NpcKind.NoticeBoard && map < 0) return Loc.T("Nástěnka (Reeka, Soden)");
            string name = k.ToString();
            if (World.I != null)
                foreach (var n in World.I.npcs) if (Is(n, k, map)) { name = n.npcName; break; }
            if (name == k.ToString()) name = UnbuiltName(k, map);
            var m = map >= 0 && map < WorldMap.All.Count ? WorldMap.All[map] : null;
            return m != null ? name + " (" + m.villageName + ")" : name;
        }

        /// <summary>v0.17.0 (O2): jméno NPC na mapě, která ještě není postavená (stejné texty jako v BakraBuilder / VillageBuilder).</summary>
        static string UnbuiltName(NpcKind k, int map)
        {
            if (map == 1)
                switch (k)
                {
                    case NpcKind.Blacksmith: return Loc.T("Kovář ze Sodenu");
                    case NpcKind.WeaponShop: return Loc.T("Zbrojmistr");
                    case NpcKind.ArmorShop: return Loc.T("Zbrojíř ze Sodenu");
                    case NpcKind.GeneralStore: return Loc.T("Kupkyně");
                    case NpcKind.Guard: return Loc.T("Strážce Sodenu");
                    case NpcKind.Villager: return Loc.T("Obyvatel Sodenu");
                }
            if (map == Forest.MapIndex)
            {
                if (k == NpcKind.Guard) return Loc.T("Hajný Borek");
                if (k == NpcKind.GeneralStore) return Loc.T("Bylinkářka Vesna");
            }
            switch (k)
            {
                case NpcKind.Teleporter: return Loc.T("Teleportér");
                case NpcKind.NoticeBoard: return Loc.T("Nástěnka");
                case NpcKind.SkillTeacher: return Loc.T("Mistr dovedností");
                case NpcKind.OldWoman: return Loc.T("Stařenka");
                case NpcKind.Storekeeper: return Loc.T("Skladník");
            }
            return k.ToString();
        }

        public static string RewardText(QuestDef q, int job)
        {
            var sb = new System.Text.StringBuilder();
            sb.Append(q.rewardExp.ToString("N0") + " EXP, " + Loc.Money(q.rewardYang));
            if (q.items != null)
                foreach (var r in q.items)
                {
                    var def = DB.Item(DB.ForJob(r.id, job));
                    if (def == null) continue;
                    sb.Append(", " + def.name + (r.plus > 0 ? " +" + r.plus : "") + (r.count > 1 ? " ×" + r.count : ""));
                }
            if (q.skillExp > 0) sb.Append(", " + q.skillExp + (q.type == QuestType.Fish ? Loc.T(" EXP rybaření") : Loc.T(" EXP hornictví")));
            if (q.unlocksNevreth) sb.Append(", " + Loc.T("vstup do Podzemí Nevreth"));
            if (q.heroTitle) sb.Append(", " + Loc.T("titul Hrdina Reeky"));
            if (q.unlocksTemple) sb.Append(", " + Loc.T("vstup do Zapečetěného chrámu"));
            if (q.forestTitle) sb.Append(", " + Loc.T("titul Přítel lesa"));
            if (q.sealTitle) sb.Append(", " + Loc.T("titul Strážce pečeti"));
            return sb.ToString();
        }

        static QuestDef[] v2List;
        /// <summary>Linka v pořadí verze 2 (po kapitolách) – jen pro převod starých savů.</summary>
        static QuestDef[] V2List()
        {
            if (v2List != null) return v2List;
            v2List = new QuestDef[39];
            foreach (var q in List) if (q.v2Index >= 0) v2List[q.v2Index] = q;
            return v2List;
        }

        /// <summary>Převod starých savů: v1 (15 úkolů od Strážce) → v2 (po kapitolách) → v3 (podle levelu) → v4 (v0.20.0: nové úkoly a počty).</summary>
        /// <summary>v0.29.0: první úkol kapitoly 7.</summary>
        static int ForestStart => System.Array.FindIndex(List, q => q.target == "forest");

        public static void Migrate(PlayerData d)
        {
            if (d.questVersion >= Version) return;
            if (d.questVersion < 2 && d.questStage > 0)
            {
                var L = V2List();
                int s = d.questStage;
                int stage = L.Length;
                for (int i = 0; i < L.Length; i++)
                {
                    int oi = L[i].oldIndex;
                    if (oi < 0) { for (int j = i + 1; j < L.Length; j++) if (L[j].oldIndex >= 0) { oi = L[j].oldIndex; break; } }
                    if (oi < 0) oi = 99;
                    if (oi >= s) { stage = i; break; }
                }
                bool sameQuest = stage < L.Length && L[stage].oldIndex == s;
                d.questStage = stage;
                if (!sameQuest) { d.questAccepted = false; d.questProgress = 0; }
                for (int i = 0; i < stage; i++) if (L[i].unlocksNevreth) d.nevrethUnlocked = true;
            }
            if (d.questVersion < 3 && d.questStage > 0)
            {
                // v3: pokračuje se prvním úkolem, který hráč ve staré řadě ještě nesplnil (nic se nepřeskočí, pár úkolů se může zopakovat)
                int s = d.questStage, stage = ForestStart;   // kdo starou řadu dokončil, pokračuje Lesem šepotů
                for (int i = 0; i < List.Length; i++) if (List[i].v2Index >= s) { stage = i; break; }
                if (!(stage < List.Length && List[stage].v2Index == s)) { d.questAccepted = false; d.questProgress = 0; }
                d.questStage = stage;
            }
            else if (d.questVersion == 3 && d.questStage > 0)
            {
                // v4 (v0.20.0): stejný úkol v nové řadě (nové úkoly mezi nimi se přeskočí); počty a cíle se změnily, postup začíná znovu
                int s = d.questStage, stage = ForestStart;
                for (int i = 0; i < List.Length; i++) if (List[i].v3Index == s) { stage = i; break; }
                d.questStage = stage;
                d.questProgress = 0;
            }
            d.questVersion = Version;
        }
    }
}
