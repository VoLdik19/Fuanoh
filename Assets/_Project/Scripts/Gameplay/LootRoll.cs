using System.Collections.Generic;
using UnityEngine;

namespace M2
{
    /// <summary>
    /// v0.28.0 (M3): hlasování o dražší kořisti v partě (Chci / Na prodej / Nechci).
    /// Losuje hostitel: vyhrává nejvyšší hod 1–100 mezi těmi, kdo zvolili „Chci“; když nikdo, tak mezi „Na prodej“.
    /// „Chci“ platí jen u věcí, které povolání hráče unese (kontroluje i hostitel). Kdo nestihne odpovědět, jako by zvolil „Nechci“.
    /// Když předmět nikdo nechce, spadne na zem a může si ho vzít kdokoliv.
    /// Zprávy (SocialMsg): lroll = nabídka, lans = volba, lres = výsledek, lfull = výherce nemá místo.
    /// </summary>
    public static class LootRoll
    {
        public const float Seconds = 30f;
        public const int Pass = 0, Greed = 1, Need = 2;

        /// <summary>O co se losuje: výbava s bonusy (dražší), +5 a víc a vzácné předměty.</summary>
        public static bool Valuable(ItemInstance it)
        {
            var d = it?.Def;
            if (d == null) return false;
            if (d.IsEquip) return it.plus >= 5 || LootBeam.Tier(it) >= 2 || LootBeam.Tier(it) >= 1 && d.price >= 30000;
            return it.id == "master_book" || it.id == "ancient_rune" || it.id == "precious_gem" || it.id.StartsWith("gem_") && it.id.EndsWith("2");
        }

        /// <summary>Smí hráč s tímto povoláním zvolit „Chci“?</summary>
        public static bool CanNeed(ItemInstance it, int job) => it?.Def != null && (!it.Def.IsEquip || it.Def.AllowsJob(job) && DB.SlotUsable(job, it.Def.Slot));

        // ------------------------------------------------------------------ hostitel
        class Roll
        {
            public int id; public ItemInstance it; public Vector3 pos; public float until;
            public List<int> who; public List<string> names = new List<string>();
            public Dictionary<int, int> ans = new Dictionary<int, int>();
        }
        static readonly List<Roll> rolls = new List<Roll>();
        static readonly Dictionary<int, (int winner, ItemInstance it, Vector3 pos, float until)> given = new Dictionary<int, (int, ItemInstance, Vector3, float)>();
        static int nextId = 1;
        static readonly System.Random rng = new System.Random();

        static string NameOf(int id) => World.I?.FindAvatar(id)?.playerName ?? "?";
        static int JobOf(int id)
        {
            var a = World.I?.FindAvatar(id);
            return a is LocalPlayer lp ? lp.ch.data.job : a is RemotePlayer rp ? rp.job : 0;
        }

        /// <summary>Hostitel: předmět z monstra. Vrací true, když se o něj bude losovat (na zem pak nepadá).</summary>
        public static bool HostStart(ItemInstance it, List<int> party, Vector3 pos)
        {
            if (party == null || party.Count < 2 || !Valuable(it)) return false;
            var r = new Roll { id = nextId++, it = it, pos = pos, until = Time.time + Seconds, who = new List<int>(party) };
            foreach (int id in r.who) r.names.Add(NameOf(id));
            rolls.Add(r);
            foreach (int id in r.who)
                Social.Deliver(id, new SocialMsg { k = "lroll", to = id, atk = r.id, items = new[] { it.Clone() }, t = Seconds, ok = CanNeed(it, JobOf(id)) });
            return true;
        }

        public static void HostHandle(SocialMsg m)
        {
            if (m.k == "lfull")
            {
                if (!given.TryGetValue(m.atk, out var g) || g.winner != m.from) return;
                given.Remove(m.atk);
                var a = World.I.FindAvatar(m.from);
                World.I.SpawnDrop(g.it, 0, a != null ? WorldMap.GroundAt(a.Pos) : g.pos, m.from);
                return;
            }
            if (m.k != "lans") return;
            var r = rolls.Find(x => x.id == m.atk);
            if (r == null || !r.who.Contains(m.from) || r.ans.ContainsKey(m.from)) return;
            int c = Mathf.Clamp(m.to, Pass, Need);
            if (c == Need && !CanNeed(r.it, JobOf(m.from))) c = Greed;
            r.ans[m.from] = c;
            if (r.ans.Count >= r.who.Count) Finish(r);
        }

        public static void HostTick()
        {
            for (int i = rolls.Count - 1; i >= 0; i--) if (i < rolls.Count && Time.time >= rolls[i].until) Finish(rolls[i]);
            if (given.Count > 0)
                foreach (var k in new List<int>(given.Keys)) if (Time.time > given[k].until) given.Remove(k);
        }

        /// <summary>Hráč se odpojil: nehlasuje a nemůže vyhrát.</summary>
        public static void HostPlayerLeft(int pid)
        {
            foreach (var r in rolls.ToArray())
            {
                if (!r.who.Contains(pid)) continue;
                r.ans[pid] = Pass;
                if (r.ans.Count >= r.who.Count) Finish(r);
            }
        }

        static void Finish(Roll r)
        {
            rolls.Remove(r);
            int best = Pass;
            foreach (int id in r.who) if (r.ans.TryGetValue(id, out int c) && c > best) best = c;
            var hod = new int[r.who.Count];
            string choices = "";
            int winner = 0, top = 0;
            // hody jsou různé, takže remíza nenastane
            var used = new HashSet<int>();
            for (int i = 0; i < r.who.Count; i++)
            {
                int c = r.ans.TryGetValue(r.who[i], out int v) ? v : Pass;
                choices += c;
                if (c == Pass) continue;
                int h; do h = rng.Next(1, 101); while (!used.Add(h));
                hod[i] = h;
                if (c == best && h > top) { top = h; winner = r.who[i]; }
            }
            if (winner != 0) given[r.id] = (winner, r.it, r.pos, Time.time + 30f);
            else World.I.SpawnDrop(r.it, 0, r.pos, 0);
            foreach (int id in r.who)
                if (World.I.FindAvatar(id) != null)
                    Social.Deliver(id, new SocialMsg { k = "lres", to = winner, atk = r.id, items = new[] { r.it.Clone() }, ids = hod, names = r.names.ToArray(), text = choices });
        }

        // ------------------------------------------------------------------ hráč
        public class Offer { public int id; public ItemInstance it; public bool canNeed; public float until; }
        public static readonly List<Offer> Offers = new List<Offer>();
        static readonly Color chat = new Color(0.8f, 0.7f, 1f);

        public static string ChoiceName(int c) => c == Need ? Loc.T("Chci") : c == Greed ? Loc.T("Na prodej") : Loc.T("Nechci");

        public static void Answer(Offer o, int choice)
        {
            if (!Offers.Remove(o)) return;
            Net.I?.SendSocial(new SocialMsg { k = "lans", from = World.I.local.playerId, atk = o.id, to = choice });
        }

        public static void Receive(SocialMsg m)
        {
            var me = World.I != null ? World.I.local : null;
            if (me == null || m.items == null || m.items.Length == 0 || m.items[0].Def == null) return;
            var it = m.items[0];
            if (m.k == "lroll")
            {
                Offers.Add(new Offer { id = m.atk, it = it, canNeed = m.ok, until = Time.time + Mathf.Clamp(m.t, 1f, Seconds) });
                Sfx.Play(SfxId.Equip, 0.7f);
                return;
            }
            if (m.k != "lres") return;
            Offers.RemoveAll(o => o.id == m.atk);
            string line = "";
            for (int i = 0; m.names != null && m.ids != null && m.text != null && i < m.names.Length && i < m.ids.Length && i < m.text.Length; i++)
                line += (line.Length > 0 ? ",  " : "") + m.names[i] + ": " + ChoiceName(m.text[i] - '0') + (m.ids[i] > 0 ? " " + m.ids[i] : "");
            GameUI.I?.AddChat(it.DisplayName + " – " + line, chat);
            if (m.to == 0) { GameUI.I?.AddChat(Loc.T("Nikdo to nechce, předmět leží na zemi: ") + it.DisplayName, chat); return; }
            if (m.to != me.playerId)
            {
                GameUI.I?.AddChat(string.Format(Loc.T("{0} vyhrává: {1}"), World.I.FindAvatar(m.to)?.playerName ?? "?", it.DisplayName), chat);
                return;
            }
            GameUI.I?.AddChat(Loc.T("Vyhrál jsi: ") + it.DisplayName, UIStyle.goldC);
            if (me.ch.inv.HasSpaceFor(it)) me.GiveItem(it, 0);
            else
            {
                me.ch.Msg(Loc.T("Inventář je plný, výhra leží na zemi u tebe."), new Color(1f, 0.6f, 0.4f));
                Net.I?.SendSocial(new SocialMsg { k = "lfull", from = me.playerId, atk = m.atk });
            }
        }

        public static void Reset() { rolls.Clear(); given.Clear(); Offers.Clear(); }
        public static int TestRolls => rolls.Count;
    }
}
