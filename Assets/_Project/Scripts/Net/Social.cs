using System;
using System.Collections.Generic;
using UnityEngine;

namespace M2
{
    /// <summary>Zpráva party a souboje (typ „soc“). k = druh, from/to = id hráčů.</summary>
    [Serializable]
    public class SocialMsg
    {
        public string k;
        public int from, to;
        public string name;
        public int[] ids;
        public string[] names;
        public int atk;
        public bool crit;
        public bool refl;   // odražený zásah (Odraz) – už se neodráží zpět
        // obchod (v0.12.3): items/yang/ok = moje strana, items2/yang2/ok2 = druhý hráč, t = zbývající odpočet
        public ItemInstance[] items, items2;
        public int rev;     // v0.29.1: číslo nabídky
        public long yang, yang2;
        public bool ok, ok2;
        public float t;
        public string text;   // soukromá zpráva (v0.14.0)
    }

    /// <summary>
    /// Parta a souboj hráčů. O tom, kdo je s kým v partě a kdo s kým bojuje, rozhoduje host
    /// (stejně jako o monstrech). Klienti si drží jen svůj pohled: členy své party a soupeře.
    ///
    /// Druhy zpráv: pinv/pacc/pdec/pleave (parta), party (seznam členů od hostu),
    /// dinv/dacc/ddec (výzva na souboj), duel (souboj začal), pvp (zásah soupeře), dlost/dquit/dend (konec), info (text do chatu).
    /// </summary>
    public static class Social
    {
        public const int MaxParty = 4;
        public const float ShareRange = 50f;      // do jaké vzdálenosti od zabitého monstra se dělí EXP
        public const float DuelRange = 45f;       // dál od sebe = souboj končí bez vítěze
        public const float PvpScale = 0.5f;       // zásahy mezi hráči jsou slabší, ať souboj chvíli trvá
        public static readonly Color WhisperColor = new Color(0.95f, 0.6f, 1f);

        // ---------- pohled lokálního hráče ----------
        public static readonly List<int> partyIds = new List<int>();
        public static readonly List<string> partyNames = new List<string>();
        public static int duelWith;               // id soupeře, 0 = žádný souboj
        public static string duelName = "";
        public static float duelStartsAt;         // odpočet 3 s před prvním zásahem
        public static bool InParty => partyIds.Count > 1;
        public static bool DuelActive => duelWith != 0 && Time.time >= duelStartsAt;

        /// <summary>Čekající pozvánka pro lokálního hráče (do party nebo na souboj).</summary>
        public class Invite { public string kind; public int from; public string name; public float until; }
        public static Invite pending;

        // ---------- stav na hostu ----------
        static readonly Dictionary<int, List<int>> parties = new Dictionary<int, List<int>>();
        static readonly Dictionary<int, int> partyOf = new Dictionary<int, int>();
        static readonly Dictionary<int, int> duelOf = new Dictionary<int, int>();
        static readonly Dictionary<long, float> invites = new Dictionary<long, float>();
        static int nextParty = 1;

        public static void Reset()
        {
            partyIds.Clear(); partyNames.Clear(); duelWith = 0; pending = null;
            Trade.Reset();
            LootRoll.Reset();
            parties.Clear(); partyOf.Clear(); duelOf.Clear(); invites.Clear();
        }

        static int LocalId => World.I != null && World.I.local != null ? World.I.local.playerId : -1;
        static bool IsHost => Net.I != null && Net.I.role == NetRole.Host;

        public static bool InPartyWith(int pid) => partyIds.Contains(pid) && partyIds.Contains(LocalId);

        /// <summary>Jsou dva hráči ve stejné partě? (host to ví o všech, klient jen o své partě)</summary>
        public static bool SameParty(int a, int b)
        {
            if (a == 0 || b == 0) return false;
            if (IsHost) return partyOf.TryGetValue(a, out int pa) && partyOf.TryGetValue(b, out int pb) && pa == pb;
            return partyIds.Contains(a) && partyIds.Contains(b);
        }

        /// <summary>Komu host přičte zabití: zabiják a živí členové jeho party poblíž monstra.</summary>
        public static List<int> HostRewardTargets(int killerId, Vector3 at)
        {
            var list = new List<int> { killerId };
            if (!partyOf.TryGetValue(killerId, out int p) || !parties.TryGetValue(p, out var mem)) return list;
            foreach (int id in mem)
            {
                if (id == killerId) continue;
                var a = World.I.FindAvatar(id);
                if (a == null || a.IsDead) continue;
                Vector3 d = a.Pos - at; d.y = 0;
                if (d.magnitude <= ShareRange) list.Add(id);
            }
            return list;
        }

        // ---------- volání ze hry (lokální hráč) ----------
        static void Send(SocialMsg m) { m.from = LocalId; Net.I?.SendSocial(m); }

        public static void InviteParty(Avatar a) { Send(new SocialMsg { k = "pinv", to = a.playerId, name = LocalName }); Info(Loc.T("Pozvánka do party odeslána: ") + a.playerName); }
        public static void LeaveParty() { Send(new SocialMsg { k = "pleave" }); }
        /// <summary>v0.24.0: v aréně Kalethu stačí kliknout na hráče – host souboj spustí hned, bez potvrzení.</summary>
        static float arenaClickAt;
        public static bool arenaDuel;
        public static void ArenaChallenge(Avatar a)
        {
            if (Time.time < arenaClickAt) return;
            arenaClickAt = Time.time + 2f;
            Send(new SocialMsg { k = "dinv", to = a.playerId, name = LocalName });
        }

        public static void ChallengeDuel(Avatar a) { Send(new SocialMsg { k = "dinv", to = a.playerId, name = LocalName }); Info(Loc.T("Výzva na souboj odeslána: ") + a.playerName); }

        public static void Answer(bool yes)
        {
            var p = pending; pending = null;
            if (p == null) return;
            string k = p.kind == "party" ? (yes ? "pacc" : "pdec") : p.kind == "trade" ? (yes ? "tacc" : "tdec") : (yes ? "dacc" : "ddec");
            Send(new SocialMsg { k = k, to = p.from, name = LocalName });
        }

        /// <summary>Zásah soupeře v souboji (útočník posílá hodnotu útoku, obranu si odečte zasažený).</summary>
        public static void SendPvpHit(int target, int atk, bool crit, bool refl = false) { Send(new SocialMsg { k = "pvp", to = target, atk = atk, crit = crit, refl = refl }); }
        public static void SendDuelLost() { Send(new SocialMsg { k = "dlost" }); }
        public static void SendDuelQuit() { Send(new SocialMsg { k = "dquit" }); }

        static string LocalName => World.I != null && World.I.local != null ? World.I.local.playerName : "";

        static void Info(string text) { GameUI.I?.AddChat(text, new Color(0.7f, 0.9f, 1f)); }

        // ---------- host: zpracování ----------
        static long Key(string kind, int from, int to) => ((long)from << 32) ^ (uint)to ^ (kind == "duel" ? (1L << 62) : 0);

        static string NameOf(int id)
        {
            var a = World.I != null ? World.I.FindAvatar(id) : null;
            return a != null ? a.playerName : Loc.T("Hráč") + id;
        }

        /// <summary>Host doručí zprávu hráči (sobě přímo, jinak po síti).</summary>
        public static bool HostInDuel(int pid) => duelOf.ContainsKey(pid);
        public static void Deliver(int to, SocialMsg m)
        {
            if (to == LocalId) Receive(m);
            else Net.I?.HostSendSocial(to, m);
        }

        static void HostInfo(int to, string text) => Deliver(to, new SocialMsg { k = "info", name = text });

        // ---------- Soukromé zprávy (M6, v0.14.0): /w jméno text ----------
        public const int WhisperMax = 200;
        /// <summary>Komu jsme naposledy psali / kdo nám naposledy napsal (pro /r).</summary>
        public static string lastWhisper;

        public static void Whisper(string target, string text)
        {
            if (string.IsNullOrEmpty(target) || string.IsNullOrEmpty(text)) return;
            if (Net.I == null || Net.I.role == NetRole.None) { Info(Loc.T("Soukromé zprávy fungují jen ve hře více hráčů.")); return; }
            if (text.Length > WhisperMax) text = text.Substring(0, WhisperMax);
            Send(new SocialMsg { k = "wsp", name = target, text = text });
        }

        static int HostFindByName(string name)
        {
            if (World.I == null || string.IsNullOrEmpty(name)) return 0;
            foreach (var a in World.I.avatars)
                if (a != null && a.playerId > 0 && string.Equals(a.playerName, name, System.StringComparison.OrdinalIgnoreCase)) return a.playerId;
            return 0;
        }

        public static void HostHandle(SocialMsg m)
        {
            if (m.k == "lans" || m.k == "lfull") { LootRoll.HostHandle(m); return; }   // v0.28.0 (M3)
            if (m.k != null && m.k[0] == 't' && Trade.HostHandle(m, Deliver)) return;
            switch (m.k)
            {
                case "pinv":
                    {
                        if (m.to == m.from || World.I.FindAvatar(m.to) == null) return;
                        if (partyOf.ContainsKey(m.to)) { HostInfo(m.from, NameOf(m.to) + Loc.T(" už je v jiné partě.")); return; }
                        if (partyOf.TryGetValue(m.from, out int p) && parties[p].Count >= MaxParty) { HostInfo(m.from, Loc.T("Parta je plná (max. 4 hráči).")); return; }
                        invites[Key("party", m.from, m.to)] = Time.time + 30f;
                        Deliver(m.to, new SocialMsg { k = "pinv", from = m.from, to = m.to, name = NameOf(m.from) });
                        break;
                    }
                case "pacc":
                    {
                        // m.from přijal pozvánku od m.to
                        if (!invites.TryGetValue(Key("party", m.to, m.from), out float until) || Time.time > until) return;
                        invites.Remove(Key("party", m.to, m.from));
                        if (partyOf.ContainsKey(m.from)) return;
                        if (!partyOf.TryGetValue(m.to, out int p))
                        {
                            p = nextParty++;
                            parties[p] = new List<int> { m.to };
                            partyOf[m.to] = p;
                        }
                        if (parties[p].Count >= MaxParty) { HostInfo(m.from, Loc.T("Parta je plná (max. 4 hráči).")); return; }
                        parties[p].Add(m.from);
                        partyOf[m.from] = p;
                        foreach (int id in parties[p]) HostInfo(id, NameOf(m.from) + Loc.T(" se přidal do party."));
                        BroadcastParty(p);
                        break;
                    }
                case "pdec":
                    invites.Remove(Key("party", m.to, m.from));
                    HostInfo(m.to, NameOf(m.from) + Loc.T(" odmítl pozvánku do party."));
                    break;
                case "pleave":
                    HostLeaveParty(m.from, false);
                    break;
                case "dinv":
                    {
                        if (m.to == m.from || World.I.FindAvatar(m.to) == null) return;
                        if (duelOf.ContainsKey(m.from)) { HostInfo(m.from, Loc.T("Už v souboji jsi.")); return; }
                        if (duelOf.ContainsKey(m.to)) { HostInfo(m.from, NameOf(m.to) + Loc.T(" právě bojuje v jiném souboji.")); return; }
                        var fa = World.I.FindAvatar(m.from); var ta = World.I.FindAvatar(m.to);
                        if (fa != null && ta != null && Kaleth.InArena(fa.Pos) && Kaleth.InArena(ta.Pos))
                        {
                            // aréna: souboj začíná hned
                            duelOf[m.from] = m.to; duelOf[m.to] = m.from;
                            var go = new SocialMsg { k = "duel", ids = new[] { m.from, m.to }, names = new[] { NameOf(m.from), NameOf(m.to) } };
                            Deliver(m.from, go);
                            Deliver(m.to, go);
                            break;
                        }
                        invites[Key("duel", m.from, m.to)] = Time.time + 30f;
                        Deliver(m.to, new SocialMsg { k = "dinv", from = m.from, to = m.to, name = NameOf(m.from) });
                        break;
                    }
                case "dacc":
                    {
                        if (!invites.TryGetValue(Key("duel", m.to, m.from), out float until) || Time.time > until) return;
                        invites.Remove(Key("duel", m.to, m.from));
                        if (duelOf.ContainsKey(m.from) || duelOf.ContainsKey(m.to)) return;
                        duelOf[m.from] = m.to; duelOf[m.to] = m.from;
                        var start = new SocialMsg { k = "duel", ids = new[] { m.from, m.to }, names = new[] { NameOf(m.from), NameOf(m.to) } };
                        Deliver(m.from, start);
                        Deliver(m.to, start);
                        break;
                    }
                case "ddec":
                    invites.Remove(Key("duel", m.to, m.from));
                    HostInfo(m.to, NameOf(m.from) + Loc.T(" odmítl souboj."));
                    break;
                case "pvp":
                    if (duelOf.TryGetValue(m.from, out int opp) && opp == m.to) Deliver(m.to, m);
                    break;
                case "wsp":
                    {
                        if (string.IsNullOrEmpty(m.text)) break;
                        string text = Net.Plain(m.text.Length > WhisperMax ? m.text.Substring(0, WhisperMax) : m.text);
                        int to = HostFindByName(m.name);
                        if (to == 0 || to == m.from) { HostInfo(m.from, Loc.T("Hráč ") + m.name + Loc.T(" není ve hře.")); break; }
                        Deliver(to, new SocialMsg { k = "wsp", from = m.from, name = NameOf(m.from), text = text });
                        Deliver(m.from, new SocialMsg { k = "wspok", to = to, name = NameOf(to), text = text });
                        break;
                    }
                case "dlost":
                    if (duelOf.TryGetValue(m.from, out int winner)) HostEndDuel(winner, m.from);
                    break;
                case "dquit":
                    if (duelOf.TryGetValue(m.from, out int other)) HostEndDuel(0, m.from, other);
                    break;
            }
        }

        static void BroadcastParty(int p)
        {
            if (!parties.TryGetValue(p, out var mem)) return;
            var msg = new SocialMsg { k = "party", ids = mem.ToArray(), names = mem.ConvertAll(NameOf).ToArray() };
            foreach (int id in mem) Deliver(id, msg);
        }

        static void HostLeaveParty(int pid, bool disconnected)
        {
            if (!partyOf.TryGetValue(pid, out int p)) return;
            partyOf.Remove(pid);
            var mem = parties[p];
            mem.Remove(pid);
            if (!disconnected) Deliver(pid, new SocialMsg { k = "party", ids = new int[0], names = new string[0] });
            foreach (int id in mem) HostInfo(id, NameOf(pid) + Loc.T(" opustil partu."));
            if (mem.Count < 2)
            {
                foreach (int id in mem) { partyOf.Remove(id); Deliver(id, new SocialMsg { k = "party", ids = new int[0], names = new string[0] }); HostInfo(id, Loc.T("Parta se rozpadla.")); }
                parties.Remove(p);
            }
            else BroadcastParty(p);
        }

        /// <summary>winner = 0: souboj skončil bez vítěze (moc daleko od sebe, odpojení).</summary>
        static void HostEndDuel(int winner, int loser, int other = 0)
        {
            int a = winner != 0 ? winner : other, b = loser;
            duelOf.Remove(a); duelOf.Remove(b);
            var end = new SocialMsg { k = "dend", ids = new[] { winner, loser }, names = new[] { winner != 0 ? NameOf(winner) : "", NameOf(loser) } };
            if (World.I.FindAvatar(a) != null) Deliver(a, end);
            if (World.I.FindAvatar(b) != null) Deliver(b, end);
        }

        /// <summary>Hráč se odpojil: opustí partu, souboj končí bez vítěze.</summary>
        public static void HostPlayerLeft(int pid)
        {
            HostLeaveParty(pid, true);
            LootRoll.HostPlayerLeft(pid);
            Trade.HostPlayerLeft(pid, Deliver);
            if (duelOf.TryGetValue(pid, out int other)) { duelOf.Remove(pid); duelOf.Remove(other); Deliver(other, new SocialMsg { k = "dend", ids = new[] { 0, pid }, names = new[] { "", NameOf(pid) } }); }
            foreach (var k in new List<long>(invites.Keys)) if ((int)(k >> 32) == pid) invites.Remove(k);
        }

        // ---------- lokální hráč: příjem ----------
        public static void Receive(SocialMsg m)
        {
            var w = World.I;
            var me = w != null ? w.local : null;
            if (m.k != null && m.k[0] == 't' && Trade.Receive(m)) return;
            if (m.k == "lroll" || m.k == "lres") { LootRoll.Receive(m); return; }
            switch (m.k)
            {
                case "info": Info(m.name); break;
                case "wsp":
                    lastWhisper = m.name;
                    GameUI.I?.AddChat(Loc.T("[Od ") + m.name + "]: " + m.text, WhisperColor);
                    Sfx.Play(SfxId.Equip, 0.5f);
                    break;
                case "wspok":
                    lastWhisper = m.name;
                    GameUI.I?.AddChat(Loc.T("[Pro ") + m.name + "]: " + m.text, WhisperColor);
                    break;
                case "pinv":
                    pending = new Invite { kind = "party", from = m.from, name = m.name, until = Time.time + 25f };
                    Info(m.name + Loc.T(" tě zve do party."));
                    break;
                case "dinv":
                    pending = new Invite { kind = "duel", from = m.from, name = m.name, until = Time.time + 25f };
                    Info(m.name + Loc.T(" tě vyzývá na souboj!"));
                    break;
                case "party":
                    if (m.ids != null && m.ids.Length > partyIds.Count && m.ids.Length > 1) Sfx.Play(SfxId.PartyJoin, 0.8f);
                    partyIds.Clear(); partyNames.Clear();
                    if (m.ids != null) partyIds.AddRange(m.ids);
                    if (m.names != null) partyNames.AddRange(m.names);
                    break;
                case "duel":
                    {
                        if (me == null || m.ids == null || m.ids.Length < 2) return;
                        int i = m.ids[0] == me.playerId ? 1 : 0;
                        duelWith = m.ids[i];
                        duelName = m.names != null && m.names.Length > i ? m.names[i] : "";
                        duelStartsAt = Time.time + 3f;
                        arenaDuel = Kaleth.InArena(me.Pos);
                        GameUI.I?.AddChat(Loc.T("Souboj s hráčem ") + duelName + Loc.T(" začíná za 3 sekundy!"), new Color(1f, 0.55f, 0.35f));
                        Sfx.Play(SfxId.DuelStart);
                        break;
                    }
                case "pvp":
                    if (me != null && duelWith == m.from && DuelActive) me.ReceivePvpHit(m.from, m.atk, m.crit, m.refl);
                    break;
                case "dend":
                    {
                        if (me == null) return;
                        duelWith = 0;
                        string txt = m.ids != null && m.ids[0] == 0 ? Loc.T("Souboj skončil bez vítěze.")
                            : m.ids != null && m.ids[0] == me.playerId ? Loc.T("Vyhrál jsi souboj s hráčem ") + m.names[1] + "!"
                            : Loc.T("Prohrál jsi souboj s hráčem ") + m.names[0] + ".";
                        GameUI.I?.AddChat(txt, new Color(1f, 0.75f, 0.4f));
                        if (m.ids != null && m.ids[0] != 0) { if (m.ids[0] == me.playerId) me.ch.data.stDuelWin++; else me.ch.data.stDuelLost++; }   // v0.21.0 (K8)
                        if (m.ids != null && m.ids[0] != 0) Sfx.Play(m.ids[0] == me.playerId ? SfxId.DuelWin : SfxId.DuelLose);
                        break;
                    }
            }
        }

        /// <summary>Každý snímek: vypršení pozvánky, kontrola vzdálenosti soupeře.</summary>
        public static void Tick()
        {
            if (pending != null && Time.time > pending.until) { Answer(false); }
            Trade.Tick();
            var w = World.I;
            if (duelWith != 0 && w != null && w.local != null)
            {
                var o = w.FindAvatar(duelWith);
                if (o == null) { duelWith = 0; return; }
                Vector3 d = o.Pos - w.local.Pos; d.y = 0;
                if (arenaDuel && DuelActive && !Kaleth.InArena(w.local.Pos)) { SendDuelQuit(); duelWith = 0; arenaDuel = false; GameUI.I?.AddChat(Loc.T("Opustil jsi arénu, souboj končí."), new Color(1f, 0.75f, 0.4f)); return; }
                if (d.magnitude > DuelRange) { SendDuelQuit(); duelWith = 0; GameUI.I?.AddChat(Loc.T("Vzdálili jste se od sebe, souboj končí."), new Color(1f, 0.75f, 0.4f)); }
            }
        }
    }
}
