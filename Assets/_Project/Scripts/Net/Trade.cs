using System.Collections.Generic;
using UnityEngine;

namespace M2
{
    /// <summary>
    /// Obchod mezi dvěma hráči (v0.12.3). Zprávy jdou přes „soc“ jako parta a souboj:
    /// tinv (pozvánka) → tacc/tdec → tst (stav od hostu) ↔ toff (moje nabídka) / tok (potvrzení) / tcan (zrušení) → tdo (provedení).
    /// O výměně rozhoduje host: obě strany potvrdí, běží 3 s odpočet, jakákoli změna nabídky potvrzení zruší.
    /// Host zruší obchod nad 10 m, při souboji nebo odpojení. Místo v inventáři ověří každý hráč při potvrzení (fits)
    /// a host výměnu provede, jen když ho potvrdili oba. v0.29.1: potvrzení nese číslo nabídky (rev) – potvrdit jde jen to, co hráč
    /// právě vidí – a změna počtu, vylepšení nebo bonusů nabídnutého předmětu nabídku pošle znovu.
    /// </summary>
    public static class Trade
    {
        public const int Cols = 4, Rows = 5, Slots = Cols * Rows;
        public const float Range = 10f;
        public const float Countdown = 3f;

        // ---------- pohled lokálního hráče ----------
        public static bool Active;
        public static int partnerId;
        public static string partnerName = "";
        public static readonly List<InvEntry> mine = new List<InvEntry>();     // nabídnuté položky z mého inventáře (odkazy)
        public static long myYang;
        public static ItemInstance[] theirs = new ItemInstance[0];
        public static long theirYang;
        public static bool myOk, theirOk;
        static int rev;                            // číslo nabídky, kterou hráč vidí (posílá se s potvrzením)
        static int offerSeq;                       // číslo mé poslední odeslané nabídky
        static readonly Dictionary<int, List<(InvEntry e, int n)>> sent = new Dictionary<int, List<(InvEntry e, int n)>>();   // co jsem v které nabídce slíbil
        static readonly List<int> prints = new List<int>();   // otisky nabídnutých předmětů při odeslání
        public static float doneAt;                // čas lokálně, kdy proběhne výměna (0 = neběží odpočet)

        static LocalPlayer Me => World.I != null ? World.I.local : null;

        public static void ResetLocal()
        {
            Active = false; partnerId = 0; partnerName = ""; mine.Clear(); myYang = 0;
            theirs = new ItemInstance[0]; theirYang = 0; myOk = theirOk = false; doneAt = 0;
            rev = 0; sent.Clear(); prints.Clear();
        }

        public static void Reset() { ResetLocal(); trades.Clear(); invites.Clear(); }

        static void Send(SocialMsg m) { var me = Me; m.from = me != null ? me.playerId : -1; Net.I?.SendSocial(m); }
        static void Info(string t) { GameUI.I?.AddChat(t, new Color(0.7f, 0.9f, 1f)); }

        // ---------- akce lokálního hráče ----------
        public static void Invite(Avatar a)
        {
            if (a == null || Me == null) return;
            if (Active) { Info(Loc.T("Už obchoduješ.")); return; }
            if (Vector3.Distance(a.Pos, Me.Pos) > Range) { Info(Loc.T("Hráč je moc daleko (max. 10 m).")); return; }
            Send(new SocialMsg { k = "tinv", to = a.playerId, name = Me.playerName });
            Info(Loc.T("Žádost o obchod odeslána: ") + a.playerName);
        }

        public static void Cancel()
        {
            if (!Active) return;
            Send(new SocialMsg { k = "tcan" });
            ResetLocal();
        }

        public static bool Offered(InvEntry e) => Active && mine.Contains(e);

        public static void AddEntry(InvEntry e)
        {
            if (!Active || e == null || mine.Contains(e)) return;
            if (Legend.Bound(e.item)) { Info(Loc.T("Legendární zbraň patří jen tobě.")); return; }
            if (e.item.locked) { Info(Loc.T("Předmět je zamčený (Ctrl + PTM odemkne).")); return; }
            if (mine.Count >= Slots) { Info(Loc.T("Okno obchodu je plné.")); return; }
            mine.Add(e); SendOffer();
        }

        public static void RemoveAt(int i)
        {
            if (!Active || i < 0 || i >= mine.Count) return;
            mine.RemoveAt(i); SendOffer();
        }

        public static void SetYang(long y)
        {
            var me = Me;
            if (!Active || me == null) return;
            y = System.Math.Max(0L, System.Math.Min(y, me.ch.data.yang));
            if (y == myYang) return;
            myYang = y; SendOffer();
        }

        static void SendOffer()
        {
            myOk = theirOk = false; doneAt = 0;
            var items = new ItemInstance[mine.Count];
            var promise = new List<(InvEntry e, int n)>();
            prints.Clear();
            for (int i = 0; i < mine.Count; i++)
            {
                items[i] = mine[i].item.Clone();
                promise.Add((mine[i], mine[i].item.count));
                prints.Add(Print(mine[i].item));
            }
            sent[++offerSeq] = promise;
            Send(new SocialMsg { k = "toff", items = items, yang = myYang, rev = offerSeq });
        }

        /// <summary>Otisk předmětu: počet, stupeň, bonusy a drahokamy (změna = nabídku poslat znovu).</summary>
        static int Print(ItemInstance it)
        {
            int h = it.count * 31 + it.plus;
            if (it.bonuses != null) foreach (var b in it.bonuses) h = unchecked(h * 31 + (int)b.type * 1009 + b.value);
            if (it.gems != null) foreach (var g in it.gems) h = unchecked(h * 31 + (g != null ? g.GetHashCode() : 7));
            return h;
        }

        public static void Confirm()
        {
            var me = Me;
            if (!Active || me == null || myOk) return;
            if (myYang > me.ch.data.yang) { Info(Loc.T("Nemáš tolik lun.")); return; }
            if (!Fits(me)) { Info(Loc.T("Nemáš v inventáři místo na předměty druhého hráče.")); return; }
            Send(new SocialMsg { k = "tok", ok = true, rev = rev });
        }

        /// <summary>Vejdou se předměty druhého hráče do mého inventáře, až z něj zmizí moje nabídka?</summary>
        static bool Fits(LocalPlayer me)
        {
            var list = new List<InvEntry>();
            foreach (var e in me.ch.data.inventory) if (!mine.Contains(e)) list.Add(new InvEntry { slot = e.slot, item = e.item.Clone() });
            var inv = new Inventory(() => list, me.ch.inv.pages);
            foreach (var it in theirs) if (it != null && !inv.Add(it.Clone())) return false;
            return true;
        }

        /// <summary>Každý snímek u lokálního hráče: položka, která z inventáře zmizela (prodaná, použitá), vypadne i z nabídky; změněná se nabídne znovu.</summary>
        public static void Tick()
        {
            var me = Me;
            if (!Active || me == null) return;
            bool changed = false;
            for (int i = mine.Count - 1; i >= 0; i--) if (!me.ch.data.inventory.Contains(mine[i])) { mine.RemoveAt(i); changed = true; }
            if (myYang > me.ch.data.yang) { myYang = me.ch.data.yang; changed = true; }
            for (int i = 0; !changed && i < mine.Count; i++) if (i >= prints.Count || prints[i] != Print(mine[i].item)) changed = true;
            if (changed) SendOffer();
        }

        // ---------- příjem (lokální hráč) ----------
        public static bool Receive(SocialMsg m)
        {
            var me = Me;
            switch (m.k)
            {
                case "tinv":
                    Social.pending = new Social.Invite { kind = "trade", from = m.from, name = m.name, until = Time.time + 25f };
                    Info(m.name + Loc.T(" s tebou chce obchodovat."));
                    return true;
                case "tst":
                    {
                        bool opening = !Active;
                        Active = true;
                        partnerId = m.to; partnerName = m.name ?? "";
                        theirs = m.items2 ?? new ItemInstance[0];
                        theirYang = m.yang2;
                        myOk = m.ok; theirOk = m.ok2; rev = m.rev;
                        doneAt = m.t > 0 ? Time.time + m.t : 0;
                        if (opening) { GameUI.I?.OpenTradeWindow(); Info(Loc.T("Obchod s hráčem ") + partnerName + Loc.T(" začal.")); }
                        return true;
                    }
                case "tend":
                    if (Active) Info(string.IsNullOrEmpty(m.name) ? Loc.T("Obchod byl zrušen.") : m.name);
                    ResetLocal();
                    return true;
                case "tdo":
                    {
                        if (!Active || me == null) { ResetLocal(); return true; }
                        var ch = me.ch;
                        // odevzdat přesně to, co hostitel vyměnil (nabídka se mohla v posledním okamžiku změnit)
                        if (sent.TryGetValue(m.rev, out var given))
                            foreach (var (e, n) in given)
                            {
                                if (!ch.data.inventory.Contains(e)) continue;
                                if (e.item.count > n) e.item.count -= n; else ch.inv.RemoveEntry(e);
                            }
                        ch.data.yang = System.Math.Max(0L, ch.data.yang - m.yang2);
                        if (m.items != null) foreach (var it in m.items) if (it != null && it.Def != null) { var c = it.Clone(); c.Clamp(); if (!ch.inv.Add(c)) me.DropAtFeet(c); }
                        ch.data.yang += m.yang;
                        ch.Changed();
                        me.Save();
                        Sfx.Play(SfxId.PartyJoin, 0.8f);
                        GameUI.I?.AddChat(Loc.T("Obchod s hráčem ") + partnerName + Loc.T(" proběhl."), UIStyle.goldC);
                        ResetLocal();
                        return true;
                    }
            }
            return false;
        }

        // ---------- host ----------
        class Session
        {
            public int a, b;
            public ItemInstance[] ia = new ItemInstance[0], ib = new ItemInstance[0];
            public long ya, yb;
            public int rev, seqA, seqB;   // rev = číslo stavu nabídek, seq = číslo poslední nabídky každého hráče
            public bool oka, okb;
            public float doneAt;
        }
        static readonly Dictionary<int, Session> trades = new Dictionary<int, Session>();
        static readonly Dictionary<long, float> invites = new Dictionary<long, float>();
        static long Key(int from, int to) => ((long)from << 32) ^ (uint)to;

        static string NameOf(int id)
        {
            var a = World.I != null ? World.I.FindAvatar(id) : null;
            return a != null ? a.playerName : Loc.T("Hráč") + id;
        }

        static bool Near(int a, int b)
        {
            var pa = World.I.FindAvatar(a); var pb = World.I.FindAvatar(b);
            if (pa == null || pb == null) return false;
            Vector3 d = pa.Pos - pb.Pos; d.y = 0;
            return d.magnitude <= Range;
        }

        public static bool HostHandle(SocialMsg m, System.Action<int, SocialMsg> deliver)
        {
            switch (m.k)
            {
                case "tinv":
                    if (m.to == m.from || World.I.FindAvatar(m.to) == null) return true;
                    if (trades.ContainsKey(m.from)) return true;
                    if (trades.ContainsKey(m.to)) { deliver(m.from, Note(NameOf(m.to) + Loc.T(" právě obchoduje s někým jiným."))); return true; }
                    if (Social.HostInDuel(m.from) || Social.HostInDuel(m.to)) { deliver(m.from, Note(Loc.T("Během souboje se obchodovat nedá."))); return true; }
                    if (!Near(m.from, m.to)) { deliver(m.from, Note(Loc.T("Hráč je moc daleko (max. 10 m)."))); return true; }
                    invites[Key(m.from, m.to)] = Time.time + 30f;
                    deliver(m.to, new SocialMsg { k = "tinv", from = m.from, to = m.to, name = NameOf(m.from) });
                    return true;
                case "tacc":
                    {
                        if (!invites.TryGetValue(Key(m.to, m.from), out float until) || Time.time > until) return true;
                        invites.Remove(Key(m.to, m.from));
                        if (trades.ContainsKey(m.from) || trades.ContainsKey(m.to) || !Near(m.from, m.to)) { deliver(m.from, Note(Loc.T("Obchod nelze začít."))); return true; }
                        var s = new Session { a = m.to, b = m.from };
                        trades[s.a] = s; trades[s.b] = s;
                        SendState(s, deliver);
                        return true;
                    }
                case "tdec":
                    invites.Remove(Key(m.to, m.from));
                    deliver(m.to, Note(NameOf(m.from) + Loc.T(" odmítl obchod.")));
                    return true;
                case "toff":
                    {
                        if (!trades.TryGetValue(m.from, out var s)) return true;
                        var items = m.items ?? new ItemInstance[0];
                        if (items.Length > Slots) return true;
                        long y = System.Math.Max(0L, m.yang);
                        if (m.from == s.a) { s.ia = items; s.ya = y; s.seqA = m.rev; } else { s.ib = items; s.yb = y; s.seqB = m.rev; }
                        s.rev++;
                        s.oka = s.okb = false; s.doneAt = 0;
                        SendState(s, deliver);
                        return true;
                    }
                case "tok":
                    {
                        if (!trades.TryGetValue(m.from, out var s)) return true;
                        // potvrzení staré nabídky (druhý hráč ji mezitím změnil) neplatí
                        if (m.rev != s.rev) { SendState(s, deliver); return true; }
                        if (m.from == s.a) s.oka = true; else s.okb = true;
                        if (s.oka && s.okb) s.doneAt = Time.time + Countdown;
                        SendState(s, deliver);
                        return true;
                    }
                case "tcan":
                    if (trades.TryGetValue(m.from, out var c)) End(c, NameOf(m.from) + Loc.T(" zrušil obchod."), deliver);
                    return true;
            }
            return false;
        }

        static SocialMsg Note(string t) => new SocialMsg { k = "info", name = t };

        static void SendState(Session s, System.Action<int, SocialMsg> deliver)
        {
            float t = s.doneAt > 0 ? Mathf.Max(0.05f, s.doneAt - Time.time) : 0;
            deliver(s.a, new SocialMsg { k = "tst", to = s.b, name = NameOf(s.b), items = s.ia, yang = s.ya, ok = s.oka, items2 = s.ib, yang2 = s.yb, ok2 = s.okb, t = t, rev = s.rev });
            deliver(s.b, new SocialMsg { k = "tst", to = s.a, name = NameOf(s.a), items = s.ib, yang = s.yb, ok = s.okb, items2 = s.ia, yang2 = s.ya, ok2 = s.oka, t = t, rev = s.rev });
        }

        static void End(Session s, string why, System.Action<int, SocialMsg> deliver)
        {
            trades.Remove(s.a); trades.Remove(s.b);
            if (World.I.FindAvatar(s.a) != null) deliver(s.a, new SocialMsg { k = "tend", name = why });
            if (World.I.FindAvatar(s.b) != null) deliver(s.b, new SocialMsg { k = "tend", name = why });
        }

        /// <summary>Host každý snímek: vzdálenost, souboj, odpočet a provedení výměny.</summary>
        public static void HostTick(System.Action<int, SocialMsg> deliver)
        {
            if (trades.Count == 0) return;
            var done = new HashSet<Session>();
            foreach (var s in new List<Session>(trades.Values))
            {
                if (!done.Add(s)) continue;
                if (World.I.FindAvatar(s.a) == null || World.I.FindAvatar(s.b) == null) { End(s, Loc.T("Druhý hráč se odpojil, obchod byl zrušen."), deliver); continue; }
                if (!Near(s.a, s.b)) { End(s, Loc.T("Vzdálili jste se od sebe, obchod byl zrušen."), deliver); continue; }
                if (Social.HostInDuel(s.a) || Social.HostInDuel(s.b)) { End(s, Loc.T("Začal souboj, obchod byl zrušen."), deliver); continue; }
                if (s.doneAt > 0 && Time.time >= s.doneAt && s.oka && s.okb)
                {
                    trades.Remove(s.a); trades.Remove(s.b);
                    // každý dostane předměty a luny druhého (items/yang) a odevzdá svoje (yang2)
                    deliver(s.a, new SocialMsg { k = "tdo", items = s.ib, yang = s.yb, yang2 = s.ya, rev = s.seqA });
                    deliver(s.b, new SocialMsg { k = "tdo", items = s.ia, yang = s.ya, yang2 = s.yb, rev = s.seqB });
                }
            }
        }

        public static void HostPlayerLeft(int pid, System.Action<int, SocialMsg> deliver)
        {
            if (trades.TryGetValue(pid, out var s)) End(s, Loc.T("Druhý hráč se odpojil, obchod byl zrušen."), deliver);
            foreach (var k in new List<long>(invites.Keys)) if ((int)(k >> 32) == pid) invites.Remove(k);
        }
    }
}
