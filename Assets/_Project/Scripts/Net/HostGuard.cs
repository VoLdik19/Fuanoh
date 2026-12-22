using UnityEngine;

namespace M2
{
    /// <summary>
    /// Kontroly proti podvádění na hostiteli (M4, v0.13.0) – jedna instance na připojeného hráče.
    /// Hostitel věří klientovi jen to, co nejde rozumně ověřit (inventář, staty z uložené postavy);
    /// pohyb, dosah, četnost zpráv a strop poškození hlídá sám. Přestupky se sčítají (pomalu „vychladnou“),
    /// po překročení hranice je hráč vyhozen.
    /// </summary>
    public class HostGuard
    {
        /// <summary>Testy (mp/pvp/trade/chrám) teleportují klienta k monstrům – vypne kontroly polohy a dosahu.</summary>
        public static bool Relaxed;

        public const int KickStrikes = 12;
        public const int MaxMsgPerSec = 250;   // pod limitem relay (300/s), ať hráče vyhodí hostitel a nečeká se na návrat
        const float MaxSpeed = 30f;         // m/s – nejrychlejší výpad ~26 m/s, kůň ~18 m/s
        const float SafeRadius = 16f;       // okolí míst, kam hra hráče legálně přenese
        public const float HitRange = 40f;  // nejdelší dosah útoku/dovednosti + rezerva
        public const float PickRange = 10f;
        public const float LeverRange = 10f;

        public float strikes;
        public string lastReason = "";
        float strikeT;
        int msgN; float msgT;
        int hitN; float hitT;
        int dropN; float dropT;
        int chatN; float chatT;
        public bool hasPos;
        public Vector3 lastPos;
        float lastPosT, fixUntil;
        int trustedLevel; float levelT;

        static float Now => Time.realtimeSinceStartup;

        /// <summary>Přestupek; vrátí true, když už je jich moc (vyhodit).</summary>
        public bool Strike(string reason, float weight = 1f)
        {
            float now = Now;
            strikes = Mathf.Max(0f, strikes - (now - strikeT) / 5f);   // 1 přestupek „vychladne“ za 5 s
            strikeT = now;
            strikes += weight;
            lastReason = reason;
            Debug.Log("[HostGuard] " + reason + " (přestupky " + strikes.ToString("0.#") + ")");
            return strikes >= KickStrikes;
        }

        /// <summary>Počítá zprávy; true = zahlcení (vyhodit hned).</summary>
        public bool Flood()
        {
            float now = Now;
            if (now - msgT >= 1f) { msgT = now; msgN = 0; }
            return ++msgN > MaxMsgPerSec;
        }

        static bool Window(ref float t, ref int n, float len, int max)
        {
            float now = Now;
            if (now - t >= len) { t = now; n = 0; }
            return ++n <= max;
        }

        public bool HitAllowed() => Window(ref hitT, ref hitN, 1f, 120);      // plošné dovednosti zasáhnou hodně monster naráz
        public bool DropAllowed() => Window(ref dropT, ref dropN, 1f, 5);
        public bool ChatAllowed() => Window(ref chatT, ref chatN, 4f, 6);

        /// <summary>
        /// Kontrola pohybu. ok = poloha se přijme; fix = poslat klientovi zpět poslední platnou polohu.
        /// Velký skok je povolený jen k bezpečným místům (vesnice, portály, teleportéři, vchody do dungeonu a chrámu).
        /// </summary>
        public bool CheckMove(Vector3 p, bool dead, out bool fix)
        {
            fix = false;
            float now = Now;
            if (!hasPos || Relaxed || dead) { Accept(p, now); return true; }
            if (now < fixUntil) return false;   // klient ještě nedostal opravu – staré polohy tiše zahodit
            Vector3 d = p - lastPos; d.y = 0;
            float allowed = (now - lastPosT + 0.5f) * MaxSpeed + 3f;
            if (d.magnitude <= allowed || NearSafePoint(p)) { Accept(p, now); return true; }
            fix = true;
            fixUntil = now + 1f;
            return false;
        }

        void Accept(Vector3 p, float now) { hasPos = true; lastPos = p; lastPosT = now; }

        public static bool NearSafePoint(Vector3 p)
        {
            foreach (var m in WorldMap.All)
                if (Flat(p - m.townSpawn) < SafeRadius || Flat(p - m.portalPos) < SafeRadius) return true;
            foreach (var pt in Object.FindObjectsByType<Portal>(FindObjectsInactive.Exclude))
                if (Flat(p - pt.destination) < SafeRadius) return true;
            for (int i = 0; i < OrcValleyBuilder.TeleporterLocal.Length; i++)
                if (Flat(p - OrcValleyBuilder.TeleporterWorld(i)) < SafeRadius) return true;
            if (Flat(p - Dungeon.W(Dungeon.EntranceLocal.x, Dungeon.EntranceLocal.z)) < SafeRadius) return true;
            if (Flat(p - Temple.W(Temple.EntranceLocal)) < SafeRadius) return true;
            foreach (var gd in DungeonGate.Dungeons) if (Flat(p - DungeonGate.Arrive(gd)) < SafeRadius) return true;
            if (Flat(p - SoulTree.W(SoulTree.EntranceLocal.x, SoulTree.EntranceLocal.z)) < SafeRadius) return true;   // v0.29.0
            return false;
        }

        static float Flat(Vector3 v) { v.y = 0; return v.magnitude; }

        /// <summary>Úroveň, které hostitel věří: smí růst nejvýš o 1 za 1,5 s (EXP se získává jen zabíjením).</summary>
        public int TrustLevel(int claimed)
        {
            claimed = Mathf.Clamp(claimed, 1, DB.MaxLevel);
            float now = Now;
            if (trustedLevel == 0 || claimed < trustedLevel) { trustedLevel = claimed; levelT = now; }   // první zpráva = uložená postava
            else if (claimed > trustedLevel && now - levelT >= 1.5f) { trustedLevel++; levelT = now; }
            if (claimed - trustedLevel > 10) Strike("úroveň roste příliš rychle (" + trustedLevel + " → " + claimed + ")", 0.5f);
            return trustedLevel;
        }
        public int Level => Mathf.Max(1, trustedLevel);

        /// <summary>
        /// Horní odhad poškození jednoho zásahu z úrovně a zbraně (podle LookKey): útok ze statů a úrovně,
        /// bonusy předmětů a buffů, krát nejsilnější dovednost, kritický zásah a bonusy proti druhům monster.
        /// Je to strop s rezervou – zastaví „zásah za 100 000“, ne jemné úpravy čísel.
        /// </summary>
        public int DamageCap(string look)
        {
            int lvl = Level;
            int wMax = 0;
            if (!string.IsNullOrEmpty(look))
            {
                string w = look.Split('|')[0];
                if (w.Length >= 2 && w != "-")
                {
                    var def = DB.Item(w.Substring(0, w.Length - 1));
                    int.TryParse(w.Substring(w.Length - 1), out int plus);
                    if (def != null && def.type == ItemType.Weapon) wMax = def.atkMax + def.atkPerPlus * plus;
                }
            }
            float statMax = Mathf.Min(DB.MaxStat, 12 + 3 * lvl);
            float baseAtk = 2 * lvl + 2.5f * statMax + 150 + 100 + lvl + wMax;
            return Mathf.Max(500, Mathf.RoundToInt(baseAtk * 25f));
        }
    }
}
