using UnityEngine;

namespace M2
{
    public enum QuestType { Kill, Collect, Goto, Talk }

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
        public string target;          // Kill: id monstra / "metin" / "boss"; Collect: id předmětu; Goto: "seal" / "soden" / "dungeon" / "valley" / "temple"; Talk: nic (cíl je turnIn)
        public int count = 1;
        public int minLevel;
        public NpcKind giver; public int giverMap;
        public NpcKind turnIn; public int turnInMap;
        public long rewardExp;
        public int rewardYang;
        public QuestReward[] items;
        public bool unlocksNevreth, heroTitle;
        public bool unlocksTemple, sealTitle;   // v0.10: otevře pečeť chrámu / titul Strážce pečeti
        public int oldIndex = -1;       // index ve staré řadě úkolů (převod starých savů)
        public int v2Index;             // index v řadě verze 2 (po kapitolách, do v0.10.2)
    }

    /// <summary>Příběhová linka: úkoly jdou za sebou seřazené podle levelu (od v0.10.3), kapitola je jen příběhový štítek. Zadávají je různá NPC. Stav je v PlayerData (questStage/Accepted/Progress).</summary>
    public static class Quests
    {
        public const int Version = 3;
        public static readonly string[] Chapters =
        {
            Loc.T("Kapitola 1 – Padající kameny"),
            Loc.T("Kapitola 2 – Zlomená pečeť"),
            Loc.T("Kapitola 3 – Pán Nevrethu"),
            Loc.T("Kapitola 4 – Klany Sodenu"),
            Loc.T("Kapitola 5 – Údolí orků"),
            Loc.T("Kapitola 6 – Zapečetěný chrám"),
        };

        /// <summary>Místo Zlomené pečeti v Tygřích horách (úkol 2.4).</summary>
        public static readonly Vector3 SealPos = new Vector3(-62f, 0, 188f);
        public const float SealRadius = 9f;

        static QuestDef Q(int ch, NpcKind giver, int map, string title, string text, string done, string goal, QuestType type, string target, int count, int lvl, long exp, int yang, params QuestReward[] items)
            => new QuestDef { chapter = ch, giver = giver, giverMap = map, turnIn = giver, turnInMap = map, title = title, text = text, doneText = done, goal = goal, type = type, target = target, count = count, minLevel = lvl, rewardExp = exp, rewardYang = yang, items = items };

        static QuestDef Old(this QuestDef q, int i) { q.oldIndex = i; return q; }
        static QuestDef V2(this QuestDef q, int i) { q.v2Index = i; return q; }
        static QuestDef To(this QuestDef q, NpcKind k, int map) { q.turnIn = k; q.turnInMap = map; return q; }

        static QuestReward R(string id, int count = 1, int plus = 0) => new QuestReward(id, count, plus);

        public static readonly QuestDef[] List =
        {
            // Řazeno podle levelu (v0.10.3). Kapitola je jen příběhový štítek – Soden a údolí se prolínají.
            Q(0, NpcKind.Guard, 0, Loc.T("Toulaví šakali"),
                Loc.T("Šakali přepadají dřevaře, kteří chodí do lesa za vesnicí. Ve dne to nikdy nedělali. Zabij jich 10, ať se lidé zase odváží ven."),
                Loc.T("Dobrá práce. Dřevaři už zase chodí do lesa. Ale něco je vyhnalo z jejich nor... a nebyl to hlad."),
                Loc.T("Zabij 10 Toulavých šakalů (Okolí vesnice)"), QuestType.Kill, "wild_dog", 10, 1, 400, 500, R("red_potion_s", 5)).Old(0).V2(0),
            Q(0, NpcKind.Guard, 0, Loc.T("Vlčí smečka"),
                Loc.T("Stepní vlčáci napadají i za bílého dne. Vypadají vyděšeně, jako by před něčím utíkali. Zbav nás 15 z nich."),
                Loc.T("Patnáct vlků a ani jeden neutekl. Stařenka chtěla s někým mluvit o kamenech, co padají z nebe. Zajdi za ní."),
                Loc.T("Zabij 15 Stepních vlčáků (Okolí vesnice)"), QuestType.Kill, "wolf", 15, 2, 1500, 1500, R("wood_bracelet")).Old(1).V2(1),
            Q(0, NpcKind.OldWoman, 0, Loc.T("Podivný kámen"),
                Loc.T("Moje babička vyprávěla o černých kamenech „z hlubin“. Prý přivolávají šelmy a ty pak šílí. Myslela jsem, že je to jen pohádka. Znič jeden Fuanoh a řekni mi, co jsi viděl."),
                Loc.T("Šelmy se srocovaly kolem kamene? Tak je to pravda... Kovář by měl ten úlomek vidět. Zajdi za ním."),
                Loc.T("Znič 1 kámen Fuanoh"), QuestType.Kill, "metin", 1, 4, 3000, 3000, R("long_sword", 1, 2)).Old(2).V2(2),
            Q(0, NpcKind.Blacksmith, 0, Loc.T("Střep pro kováře"),
                Loc.T("Ten úlomek kamene je divný. Kov se od něj sám zahřívá. Potřebuju vlčí drápy, abych ho mohl rozbrousit a zjistit, z čeho je. Přines mi 5 Vlčích drápů."),
                Loc.T("Uvnitř je černá žíla, studená jako led, a přitom pálí. Tohle není z našeho světa. Strážce brány by měl vědět, že mráz kolem kamenů není náhoda."),
                Loc.T("Přines 5 Vlčích drápů"), QuestType.Collect, "mat_wolf_claw", 5, 5, 5000, 4000, R("blessing_scroll")).V2(3),
            Q(0, NpcKind.Guard, 0, Loc.T("Mrazivé stopy"),
                Loc.T("Na pláních za okružní cestou se objevili mraziví vlčáci. Všude, kde šlapou, zůstává jinovatka. Zabij jich 20."),
                Loc.T("Mráz zmizel s nimi. Stařenka říkala, že kameny „ukazují“ někam do hor. Promluv si s ní."),
                Loc.T("Zabij 20 Mrazivých vlčáků (Vlčí pláně)"), QuestType.Kill, "blue_wolf", 20, 6, 9000, 5000, R("iron_plate")).Old(3).V2(4),
            Q(0, NpcKind.OldWoman, 0, Loc.T("Ničitel Fuanohů"),
                Loc.T("Kameny padají čím dál častěji. Znič jich pět. Až se rozpadnou, dívej se, kam se stáčí jejich kouř."),
                Loc.T("Kouř se vždycky stáčí k severu, k Tygřím horám... Tam kdysi stála pečeť. Vezmi si tuhle knihu, budeš silnější."),
                Loc.T("Znič 5 kamenů Fuanoh"), QuestType.Kill, "metin", 5, 8, 40000, 15000, R("crescent_sword", 1, 3), R("skill_book")).Old(5).V2(5),
            Q(1, NpcKind.Guard, 0, Loc.T("Kančí rypáci"),
                Loc.T("Zatímco sledujeme hory, kanci zničili polovinu polí. Vesnice potřebuje jídlo na zimu. Ulov 20 Kančích rypáků."),
                Loc.T("Pole jsou v bezpečí. Cesta do hor ale vede přes Medvědí lesy a tam je to horší."),
                Loc.T("Zabij 20 Kančích rypáků (Vlčí pláně)"), QuestType.Kill, "wild_boar", 20, 9, 25000, 8000, R("blessing_scroll")).Old(4).V2(6),
            Q(1, NpcKind.Guard, 0, Loc.T("Medvědí lesy"),
                Loc.T("Lesní brumláci přepadají každého, kdo jde po cestě do hor. Zabij jich 25, ať se dá projít."),
                Loc.T("Cesta je volná. Mistr dovedností se po tobě sháněl, prý ví něco o pánovi smečky."),
                Loc.T("Zabij 25 Lesních brumláků (Medvědí lesy)"), QuestType.Kill, "bear", 25, 12, 120000, 30000, R("copper_necklace")).Old(7).V2(7),
            Q(1, NpcKind.SkillTeacher, 0, Loc.T("Pán smečky"),
                Loc.T("Stříbrohřbet byl kdysi obyčejný vlk. Pak mu do hřbetu vnikl střep kamene a vyrostl v obra. Poraz ho na severovýchodě a přines mi ten střep."),
                Loc.T("Střep z jeho hřbetu ještě pulzuje... Vezmi si tyhle knihy a runu, dovednosti budeš potřebovat."),
                Loc.T("Poraz Stříbrohřbeta, pána smečky (severovýchod)"), QuestType.Kill, "boss_wolf_king", 1, 13, 150000, 50000, R("skill_book", 2), R("reinforce_item")).Old(6).V2(8),
            Q(1, NpcKind.Guard, 0, Loc.T("Hlídka v horách"),
                Loc.T("V Tygřích horách na severu stávala Zlomená pečeť, oltář, který měl něco zavírat. Dojdi k ní a podívej se, co z ní zbylo. Na minimapě ti ukážu, kde je."),
                Loc.T("Oltář je rozbitý zevnitř? Tak to nebyla bouře ani zemětřesení... Někdo ji rozbil schválně."),
                Loc.T("Dojdi ke Zlomené pečeti (Tygří hory)"), QuestType.Goto, "seal", 1, 16, 200000, 40000, R("red_potion_l", 5)).V2(9),
            Q(1, NpcKind.Guard, 0, Loc.T("Strážci pečeti"),
                Loc.T("U pečeti se usadili vojáci, kteří ji měli hlídat. Teď ji hlídají před námi. Zabij 20 Strážců Zlomené pečeti."),
                Loc.T("Takže ji rozbili sami strážci... Za tvou odvahu ti dám tuhle zbroj, je to to nejlepší, co má naše zbrojnice."),
                Loc.T("Zabij 20 Strážců Zlomené pečeti (Tygří hory)"), QuestType.Kill, "oath_soldier", 20, 18, 600000, 80000, R("battle_plate", 1, 6)).Old(8).V2(10),
            Q(1, NpcKind.Guard, 0, Loc.T("Skalní kolos"),
                Loc.T("Pád kamenů probudil na jihozápadě Skalního kolose, starého strážce hor. Poraz ho, než dojde k vesnici!"),
                Loc.T("Kolos padl! Celá vesnice o tom mluví. Teleportér ale tvrdí, že cítí něco pod námi. Zajdi za ním."),
                Loc.T("Poraz Skalního kolose (jihozápad)"), QuestType.Kill, "boss_rock_ape", 1, 22, 2000000, 200000, R("full_moon_sword", 1, 4), R("precious_gem")).Old(9).V2(11),
            new QuestDef { chapter = 1, giver = NpcKind.Teleporter, giverMap = 0, turnIn = NpcKind.OldWoman, turnInMap = 0, title = Loc.T("Co je pod námi"),
                text = Loc.T("Když teleportuji lidi, cítím pod Reekou obrovské prázdno. Jako by tam bylo celé město. Stařenka zná staré pověsti, zeptej se jí."),
                doneText = Loc.T("Pod námi leží Nevreth, staré vězení. Pečeť ho zavírala a teď je otevřený. Teleportér tě tam dole pošle, ale buď opatrný."),
                goal = Loc.T("Promluv si se Stařenkou (Reeka)"), type = QuestType.Talk, count = 1, minLevel = 22, rewardExp = 300000, rewardYang = 50000,
                items = new[] { R("red_potion_l", 10) }, unlocksNevreth = true }.V2(12),
            Q(2, NpcKind.OldWoman, 0, Loc.T("Sestup"),
                Loc.T("Nevreth je otevřený a Teleportér tě tam pošle. Sestup do hlubin a rozhlédni se, co tam dole je."),
                Loc.T("Byl jsi dole a vrátil ses... Tam dole někdo velí. Musíme vědět kdo."),
                Loc.T("Dojdi do Podzemí Nevreth (Teleportér)"), QuestType.Goto, "dungeon", 1, 23, 400000, 80000, R("red_potion_l", 10)).V2(20),
            Q(2, NpcKind.OldWoman, 0, Loc.T("Hlídky v hlubinách"),
                Loc.T("Chodby Nevrethu hlídají Strážci, staří vězni, kteří slouží svému pánovi. Zabij jich 20 a otevři si cestu."),
                Loc.T("Strážci říkali jméno svého pána? Morvak... Ten, kdo přivolává kameny. Je v trůnní síni."),
                Loc.T("Zabij 20 Strážců Nevrethu (Podzemí Nevreth)"), QuestType.Kill, "nev_warden", 20, 24, 900000, 120000, R("precious_gem", 2)).V2(21),
            new QuestDef { chapter = 2, giver = NpcKind.OldWoman, giverMap = 0, turnIn = NpcKind.OldWoman, turnInMap = 0, title = Loc.T("Pán Nevrethu"),
                text = Loc.T("Morvak, pán Nevrethu, přivolává kameny na naši říši. Sestup do trůnní síně a poraz ho. Nechoď sám, vezmi si partu."),
                doneText = Loc.T("Kameny přestaly padat... Celá Reeka ti děkuje. Od dnešního dne jsi Hrdina Reeky. A tahle zbraň patří tobě. Strážce brány ale slyšel, že střepy, které už spadly, někdo skupuje."),
                goal = Loc.T("Poraz Morvaka, pána Nevrethu (Trůnní síň)"), type = QuestType.Kill, target = "boss_nevreth", count = 1, minLevel = 26,
                rewardExp = 4500000, rewardYang = 600000, items = new[] { R("full_moon_sword", 1, 6), R("precious_gem", 3) }, heroTitle = true }.V2(22),
            Q(3, NpcKind.Guard, 0, Loc.T("Cesta do Sodenu"),
                Loc.T("Střepy z kamenů někdo skupuje a stopa vede přes portál v jihovýchodním rohu Reeky do Sodenu. Dojdi tam a ohlas se u Strážce Sodenu."),
                Loc.T("Z Reeky? Dobře, že jsi tady. Naše pláně ovládly klany a sbírají každý střep, který spadne."),
                Loc.T("Dojdi do vesnice Soden"), QuestType.Goto, "soden", 1, 27, 400000, 50000, R("red_potion_l", 10)).To(NpcKind.Guard, 1).V2(13),
            Q(3, NpcKind.Guard, 1, Loc.T("Rudé tesáky"),
                Loc.T("Klan Rudých tesáků sbírá střepy kamenů a prodává je. Zabij 25 jejich pobudů, ať vidí, že Soden se nedá."),
                Loc.T("Pobudové utekli. Zbrojmistr by s tebou rád mluvil, zajímají ho střepy."),
                Loc.T("Zabij 25 Pobudů Rudých tesáků (Soden)"), QuestType.Kill, "savage_minion", 25, 27, 2000000, 100000, R("skill_book", 2)).Old(10).V2(14),
            Q(3, NpcKind.WeaponShop, 1, Loc.T("Popelavý kámen"),
                Loc.T("Ze střepu Fuanohu Popela umím vytavit Černou rudu, nejtvrdší kov, jaký znám. Znič 3 Fuanohy Popela a já ti ukuju zbraň."),
                Loc.T("Tady je, jak jsem slíbil. Ruda z kamenů je silná... až moc. Kupkyně ví, kdo ji od nás skupuje."),
                Loc.T("Znič 3 Fuanohy Popela (Soden)"), QuestType.Kill, "metin_black", 3, 28, 3300000, 150000, R("silver_sword", 1, 6)).Old(11).V2(15),
            Q(3, NpcKind.GeneralStore, 1, Loc.T("Obchod se střepy"),
                Loc.T("Někdo mi platí zlatem za každou Černou rudu. Přines mi 10 kusů, předám je a uvidím, kdo si pro ně přijde."),
                Loc.T("Přišel si pro ně muž s kostěnou maskou. Kostěný klan! A Teleportér tady v Sodenu říká, že ruda putuje ještě dál, za hory. Zajdi za ním."),
                Loc.T("Přines 10 Černé rudy"), QuestType.Collect, "mat_black_ore", 10, 30, 3900000, 200000, R("precious_gem")).V2(16),
            Q(4, NpcKind.Teleporter, 1, Loc.T("Hlas z údolí"),
                Loc.T("Od Morvakova pádu cítím při teleportaci nové místo. Údolí za horami, uprostřed obrovský chrám. Orkové mu říkají Puertono. Pošlu tě tam – rozhlédni se a vrať se."),
                Loc.T("Takže je to pravda. Celé údolí patří orkům a ti se modlí k něčemu v chrámu. Strážce Sodenu ale říká, že nejdřív musíme zastavit klany, které jim rudu dodávají."),
                Loc.T("Dojdi do Údolí orků (Teleportér, Lv 30+)"), QuestType.Goto, "valley", 1, 30, 6000000, 300000, R("red_potion_l", 10)).V2(23),
            Q(3, NpcKind.Guard, 1, Loc.T("Popelavá mlha"),
                Loc.T("Mlha v kaňonu je kouř z pálení střepů. Bojovníci Popelavé mlhy ji hlídají. Zabij 30 z nich."),
                Loc.T("Mlha řídne. Jenže zatímco jsi bojoval v kaňonu, dostali se k hradbám orčí zvědové."),
                Loc.T("Zabij 30 Bojovníků Popelavé mlhy (Soden)"), QuestType.Kill, "blackwind_soldier", 30, 32, 5500000, 250000, R("lion_plate", 1, 3)).Old(12).V2(17),
            Q(4, NpcKind.Guard, 1, Loc.T("Zvědové na okraji"),
                Loc.T("Orčí zvědové už chodí až k našim hradbám. Na okraji údolí jich je plno. Zabij jich 30, ať nevědí, kde stojíme."),
                Loc.T("Zvědové se stáhli. Teď Kostěný klan – to on orkům prodává rudu."),
                Loc.T("Zabij 30 Orčích zvědů (Okraj údolí)"), QuestType.Kill, "orc_scout", 30, 35, 8000000, 400000, R("blessing_scroll", 2)).V2(24),
            Q(3, NpcKind.Guard, 1, Loc.T("Kostěný klan"),
                Loc.T("Kostěný klan skupuje rudu a staví z ní něco ve výšinách. Zabij 30 jeho válečníků."),
                Loc.T("Válečníci padli, ale náčelník je pořád ve výšinách. Než na něj půjdeš, zajdi za Zbrojmistrem, ptal se na kameny z údolí."),
                Loc.T("Zabij 30 Válečníků Kostěného klanu (Soden)"), QuestType.Kill, "bestial_soldier", 30, 37, 10000000, 400000, R("blessing_scroll", 3), R("skill_book", 2)).Old(13).V2(18),
            Q(4, NpcKind.WeaponShop, 1, Loc.T("Kameny války"),
                Loc.T("Orkové kovají zbraně u kamenů Fuanoh – kov je pak tvrdší. Znič 3 Fuanohy Války na okraji údolí, ať nemají kde kovat."),
                Loc.T("Bez kamenů jim zbraně praskají. Tady máš něco z mé dílny. A teď za Strážcem Sodenu – je čas na náčelníka."),
                Loc.T("Znič 3 Fuanohy Války (Okraj údolí)"), QuestType.Kill, "metin_war", 3, 38, 14000000, 600000, R("precious_gem", 2), R("reinforce_item")).V2(25),
            Q(3, NpcKind.Guard, 1, Loc.T("Náčelník klanu"),
                Loc.T("Náčelník Kostěného klanu vládne v severovýchodních výšinách. Poraz ho a Soden bude volný!"),
                Loc.T("Náčelník padl! U něj jsi našel smlouvu s orky – klan jim prodával rudu za zlato. Strážce brány v Reece musí vědět, že se orkové chystají k válce."),
                Loc.T("Poraz Náčelníka Kostěného klanu (Soden, severovýchod)"), QuestType.Kill, "boss_bestial_captain", 1, 40, 23000000, 1000000, R("justice_sword", 1, 5), R("precious_gem", 2)).Old(14).V2(19),
            Q(4, NpcKind.Guard, 0, Loc.T("Lovci v rokli"),
                Loc.T("Orčí lovci střílejí z Totemové rokle na každého, kdo jde k chrámu. Zabij jich 30."),
                Loc.T("Rokle je průchodnější. Stařenka ale říká, že šamani tam vyvolávají duchy kamenů."),
                Loc.T("Zabij 30 Orčích lovců (Totemová rokle)"), QuestType.Kill, "orc_hunter", 30, 41, 20000000, 800000, R("skill_book", 2)).V2(26),
            Q(4, NpcKind.OldWoman, 0, Loc.T("Šamani a totemy"),
                Loc.T("Šamani z rokle sbírají kouř z rozbitých kamenů do totemů. Zabij 25 Orčích šamanů, než toho kouře nasbírají dost."),
                Loc.T("Kouř se rozplynul. V jejich totemech byly vyryté stejné znaky jako na pečeti v Tygřích horách…"),
                Loc.T("Zabij 25 Orčích šamanů (Totemová rokle)"), QuestType.Kill, "orc_shaman", 25, 43, 24000000, 1000000, R("blessing_scroll", 3), R("precious_gem")).V2(27),
            Q(4, NpcKind.SkillTeacher, 0, Loc.T("Krvavé kameny"),
                Loc.T("Fuanohy Krve a Zkázy dávají orkům sílu. Znič 4 kameny v údolí – jakékoli, hlavně ať jich ubude."),
                Loc.T("Cítíš, jak údolí slábne? Ještě veteráni Krvavých klů a jejich vojevůdce."),
                Loc.T("Znič 4 kameny Fuanoh (Údolí orků)"), QuestType.Kill, "metin", 4, 45, 34000000, 1200000, R("skill_book", 3)).V2(28),
            Q(4, NpcKind.Guard, 1, Loc.T("Krvavé kly"),
                Loc.T("Veteráni klanu Krvavých klů drží tábořiště kolem chrámu. Zabij 30 Orčích veteránů."),
                Loc.T("Tábořiště hoří. Teď už zbývá jen ten, kdo jim velí."),
                Loc.T("Zabij 30 Orčích veteránů (Tábořiště Krvavých klů)"), QuestType.Kill, "orc_veteran", 30, 47, 45000000, 1600000, R("precious_gem", 2)).V2(29),
            Q(4, NpcKind.Guard, 1, Loc.T("Vojevůdce Gorthak"),
                Loc.T("Gorthak, vojevůdce orků, sídlí v opevněném táboře na severovýchodě údolí. Poraz ho – vezmi si partu."),
                Loc.T("Gorthak padl! U něj jsi našel klíč z černé rudy se znakem chrámu. Stařenka v Reece bude vědět, co s ním."),
                Loc.T("Poraz Gorthaka, vojevůdce orků (Údolí orků, severovýchod)"), QuestType.Kill, "boss_orc_warlord", 1, 50, 70000000, 3000000, R("justice_sword", 1, 7), R("precious_gem", 3)).V2(30),
            Q(4, NpcKind.OldWoman, 0, Loc.T("Brána chrámu"),
                Loc.T("Ten klíč… je to polovina pečeti. Dojdi k bráně chrámu Puertono uprostřed údolí a podívej se, jestli pasuje."),
                Loc.T("Nepasuje – brána je zapečetěná zevnitř, stejně jako kdysi Nevreth. Za ní je něco velkého. Až přijde čas, otevřeme ji."),
                Loc.T("Dojdi k bráně chrámu Puertono (střed údolí)"), QuestType.Goto, "temple", 1, 50, 45000000, 2000000, R("blessing_scroll", 3)).To(NpcKind.OldWoman, 0).V2(31),
            Q(5, NpcKind.OldWoman, 0, Loc.T("Druhá polovina klíče"),
                Loc.T("Ten klíč od Gorthaka je jen polovina. Druhou nosí Strážci spáleniště – orkové, kteří hlídají Popelavou pláň na severozápadním okraji údolí. Pálí tam kosti a modlí se k chrámu. Zabij 25 z nich a hledej u nich kus černé rudy se stejným znakem."),
                Loc.T("Tohle je ona – druhá polovina! Když je přiložím k sobě, znak se rozzáří… a pálí. Kovář v Sodenu ví, jak ty dvě poloviny spojit."),
                Loc.T("Zabij 25 Strážců spáleniště (Popelavá pláň, SZ okraj údolí)"), QuestType.Kill, "orc_ash_guard", 25, 51, 62000000, 3000000, R("blessing_scroll", 3)).V2(33),
            Q(5, NpcKind.Blacksmith, 1, Loc.T("Žár spáleniště"),
                Loc.T("Poloviny klíče spojím jen v žáru kamene Fuanoh. Na Popelavé pláni stojí Fuanohy Spáleniště – znič dva a přines mi jejich střepy, rozžhavím je ve výhni."),
                Loc.T("Klíč je celý. Podívej se na ten znak – to není orčí písmo. Je starší než orkové… Než ho použiješ, Teleportér v Reece chce, abys vyčistil předhůří chrámu."),
                Loc.T("Znič 2 Fuanohy Spáleniště (Popelavá pláň)"), QuestType.Kill, "metin_ash", 2, 53, 84000000, 4000000, R("precious_gem", 2), R("obsidian_sword", 1, 4)).V2(34),
            Q(4, NpcKind.Teleporter, 0, Loc.T("Strážci chrámu"),
                Loc.T("Chrámoví strážci orků cítí, že se o bránu někdo zajímá. Zabij 30 z nich, ať chrám zůstane, kde je, dokud ho neotevřeme my."),
                Loc.T("Předhůří chrámu je tiché. Teď odnes klíč ke Stařence – ona ví, co je za tou pečetí."),
                Loc.T("Zabij 30 Chrámových strážců orků (Chrámové předhůří)"), QuestType.Kill, "orc_templar", 30, 54, 94000000, 4000000, R("precious_gem", 3), R("skill_book", 3)).V2(32),
            new QuestDef { chapter = 5, giver = NpcKind.OldWoman, giverMap = 0, turnIn = NpcKind.Teleporter, turnInMap = WorldMap.ValleyIndex, title = Loc.T("Otevření pečeti"),
                text = Loc.T("Ten znak je jméno: Kharzul. Strážce, kterého orkové do chrámu zavřeli, protože ho nedokázali zabít. Pečeť nedrží orky venku – drží jeho uvnitř. Dojdi s klíčem k bráně chrámu a pak to oznam Teleportérovi na okraji údolí. Až pečeť povolí, budeš první, kdo vstoupí."),
                doneText = Loc.T("Klíč zapadl a pečeť se rozzářila rudě… Slyšíš to? Kroky. Kamenné. Pečeť tě teď pustí dovnitř – vstoupíš rudým kruhem u schodů. Buď opatrný, chrám má tři patra."),
                goal = Loc.T("Dojdi k bráně chrámu Puertono a promluv si s Teleportérem v údolí"), type = QuestType.Goto, target = "temple", count = 1, minLevel = 55,
                rewardExp = 68000000, rewardYang = 3000000, items = new[] { R("red_potion_l", 20) }, unlocksTemple = true }.V2(35),
            Q(5, NpcKind.SkillTeacher, 0, Loc.T("Kamenní strážci"),
                Loc.T("Síně stráží v prvním patře hlídají kamenní strážci. Nejsou živí – drží je runy, které Kharzulovi kněží vyryli. Rozbij 25 Kamenných strážců a uvidíš, kam runy vedou."),
                Loc.T("Runy z jejich hrudí vedou dolů, do pastí ve druhém patře. Kharzul tam ukryl kámen Fuanoh, ze kterého bere sílu."),
                Loc.T("Zabij 25 Kamenných strážců (Chrám – Síně stráží)"), QuestType.Kill, "stone_guardian", 25, 57, 130000000, 5000000, R("precious_gem", 3), R("skill_book", 3)).V2(36),
            Q(5, NpcKind.Guard, 1, Loc.T("Srdce pastí"),
                Loc.T("Ve druhém patře chrámu jsou padající kameny a ohnivé trysky – dívej se na značky na zemi. Za zamčenými dveřmi (otevřou je dvě páky naráz) stojí Fuanoh Chrámu, Kharzulovo srdce. Znič ho."),
                Loc.T("Fuanoh Chrámu se rozpadl a Kharzul zařval tak, že se zatřásly hradby Sodenu. Teď je slabší než kdykoli předtím. Je čas."),
                Loc.T("Znič Fuanoh Chrámu (Chrám – Síň Fuanohu, 2. patro)"), QuestType.Kill, "metin_temple", 1, 62, 200000000, 8000000, R("master_book"), R("blessing_scroll", 3)).V2(37),
            new QuestDef { chapter = 5, giver = NpcKind.OldWoman, giverMap = 0, turnIn = NpcKind.OldWoman, turnInMap = 0, title = Loc.T("Strážce pečeti"),
                text = Loc.T("Kharzul čeká ve Svatyni pečeti pod druhým patrem. Až ho zraníš, probudí strážce a rozpálí podlahu – a nakonec bude chtít strhnout celý chrám s sebou. Nechoď sám. A vrať se."),
                doneText = Loc.T("Vrátil ses… a Kharzul ne. Pečeť už nikoho nedrží, protože už není koho držet. Od dnešního dne jsi Strážce pečeti. Tohle patří tobě."),
                goal = Loc.T("Poraz Kharzula, strážce pečeti (Chrám – Svatyně pečeti)"), type = QuestType.Kill, target = "boss_temple", count = 1, minLevel = 66,
                rewardExp = 600000000, rewardYang = 20000000, items = new[] { R("seal_sword", 1, 7), R("seal_plate", 1, 5), R("master_book", 2) }, sealTitle = true }.V2(38),
        };

        public static QuestDef Current(PlayerData d) => d.questStage >= 0 && d.questStage < List.Length ? List[d.questStage] : null;

        public static bool Matches(QuestDef q, MobDef m)
        {
            if (q.target == "metin") return m.isMetin;
            if (q.target == "boss") return m.isBoss;
            return q.target == m.id;
        }

        /// <summary>v0.18.0 (U1): NPC daného druhu na mapě (null, když mapa ještě není postavená).</summary>
        public static Npc FindNpc(NpcKind k, int map)
        {
            if (World.I != null) foreach (var n in World.I.npcs) if (Is(n, k, map)) return n;
            return null;
        }

        static bool Is(Npc n, NpcKind k, int map) => n != null && n.kind == k && WorldMap.At(n.transform.position).index == map;
        public static bool IsGiver(QuestDef q, Npc n) => Is(n, q.giver, q.giverMap);
        public static bool IsTurnIn(QuestDef q, Npc n) => Is(n, q.turnIn, q.turnInMap);

        /// <summary>Postup úkolu (u „přines“ podle počtu v inventáři).</summary>
        public static int Progress(QuestDef q, Character ch)
        {
            if (q.type == QuestType.Collect) return Mathf.Min(q.count, ch.inv.Count(q.target));
            return Mathf.Min(q.count, ch.data.questProgress);
        }

        public static bool Done(QuestDef q, Character ch) => ch.data.questAccepted && Progress(q, ch) >= q.count;

        public enum Mark { None, Available, Locked, InProgress, Ready }

        /// <summary>Značka nad NPC: ! = nový úkol, ? = odevzdat, šedý ? = rozpracovaný úkol, šedý ! = úkol od vyššího levelu.</summary>
        public static Mark MarkFor(Npc n, Character ch)
        {
            var d = ch.data;
            if (n.kind == NpcKind.Stablemaster && WorldMap.At(n.transform.position).index == 0)
            {
                if (d.horseQuest == 0) return d.level >= LocalPlayer.HorseQuestLevel ? Mark.Available : Mark.Locked;
                if (d.horseQuest == 1) return d.horseQuestProgress >= LocalPlayer.HorseQuestCount ? Mark.Ready : Mark.InProgress;
                return Mark.None;
            }
            var q = Current(d);
            if (q == null) return Mark.None;
            if (!d.questAccepted) return IsGiver(q, n) ? (d.level >= q.minLevel ? Mark.Available : Mark.Locked) : Mark.None;
            if (!IsTurnIn(q, n)) return Mark.None;
            if (q.type == QuestType.Talk) return Mark.Ready;
            return Done(q, ch) ? Mark.Ready : Mark.InProgress;
        }

        /// <summary>Jméno NPC a vesnice („Strážce brány (Reeka)“).</summary>
        public static string NpcLabel(NpcKind k, int map)
        {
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
            switch (k)
            {
                case NpcKind.Teleporter: return Loc.T("Teleportér");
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
            if (q.unlocksNevreth) sb.Append(", " + Loc.T("vstup do Podzemí Nevreth"));
            if (q.heroTitle) sb.Append(", " + Loc.T("titul Hrdina Reeky"));
            if (q.unlocksTemple) sb.Append(", " + Loc.T("vstup do Zapečetěného chrámu"));
            if (q.sealTitle) sb.Append(", " + Loc.T("titul Strážce pečeti"));
            return sb.ToString();
        }

        static QuestDef[] v2List;
        /// <summary>Linka v pořadí verze 2 (po kapitolách) – jen pro převod starých savů.</summary>
        static QuestDef[] V2List()
        {
            if (v2List != null) return v2List;
            v2List = new QuestDef[List.Length];
            foreach (var q in List) v2List[q.v2Index] = q;
            return v2List;
        }

        /// <summary>Převod starých savů: v1 (15 úkolů od Strážce) → v2 (po kapitolách) → v3 (podle levelu).</summary>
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
            if (d.questStage > 0)
            {
                // v3: pokračuje se prvním úkolem, který hráč ve staré řadě ještě nesplnil (nic se nepřeskočí, pár úkolů se může zopakovat)
                int s = d.questStage, stage = List.Length;
                for (int i = 0; i < List.Length; i++) if (List[i].v2Index >= s) { stage = i; break; }
                if (!(stage < List.Length && List[stage].v2Index == s)) { d.questAccepted = false; d.questProgress = 0; }
                d.questStage = stage;
            }
            d.questVersion = Version;
        }
    }
}
