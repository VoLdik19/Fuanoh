using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using UnityEngine;

namespace M2
{
    // ---------- Zprávy (JSON přes JsonUtility, jeden řádek = „typ json“) ----------
    [Serializable] public class HelloMsg { public string name; public int version; }
    [Serializable] public class WelcomeMsg { public int yourId; public string serverName; }
    [Serializable] public class PlayerStateMsg { public int id; public string name; public int level; public float x, y, z, rot; public int hp, maxHp; public bool dead; public string look; public bool hidden; }
    [Serializable] public class PlayersMsg { public PlayerStateMsg[] list; }
    [Serializable] public class MobNet { public int id; public string def; public float x, y, z, r; public int hp; public int anim; public bool dead; }
    [Serializable] public class MobsMsg { public MobNet[] list; public bool full; }   // full = úplný stav (jinak jen změněná monstra)
    [Serializable] public class HitMsg { public int mob; public int dmg; public float knock; }
    [Serializable] public class StrMsg { public string s; }
    [Serializable] public class MobHitMsg { public int mob; public int atk; }
    [Serializable] public class DropMsg { public int id; public bool hasItem; public ItemInstance it; public int yang; public float x, y, z; public int owner; }
    [Serializable] public class IdMsg { public int id; }
    [Serializable] public class GiveMsg { public bool hasItem; public ItemInstance it; public int yang; }
    [Serializable] public class PingMsg { public float t; }
    [Serializable] public class ChatMsg { public int from; public string name; public string text; }
    [Serializable] public class FxMsg { public int id; public int fx; }
    /// <summary>Zapečetěný chrám: hodiny hostitele (rytmus pastí), čas přepnutí pák a do kdy jsou dveře otevřené.</summary>
    [Serializable] public class TempleStateMsg { public float clock, l0, l1, door; }
    /// <summary>Útok bosse chrámu (zóna na zemi): k = druh (-1 = jen hláška t), střed, poloměry, začátek (hodiny hostitele), varování, trvání, podíl max. HP.</summary>
    [Serializable] public class HazardMsg { public int k; public float x, z, r0, r1, s, w, d, p; public string t; }
    [Serializable] public class RewardMsg { public string s; public float share = 1f; }

    public enum NetRole { None, Host, Client }

    /// <summary>
    /// Jednoduchý lokální multiplayer přes TCP. Host = server + hráč (autorita pro monstra, dropy a EXP).
    /// Klient posílá svou pozici, zásahy a žádosti o sebrání předmětu.
    /// </summary>
    public class Net : MonoBehaviour
    {
        public static Net I;
        public const int Version = 7;   // zvýšit při každé verzi hry, která mění obsah nebo síťové zprávy (GameVersion.Number)
        public const int DefaultPort = 7777;
        public NetRole role;
        public bool dedicated;
        public string status = "";
        public int port = DefaultPort;

        class Conn
        {
            public TcpClient tcp;
            public StreamWriter writer;
            public Thread thread;
            public int playerId;
            public string name;
            public float pingMs = -1f;
            public RemotePlayer avatar;
            public volatile bool closed;
            public readonly object wlock = new object();
        }

        TcpListener listener;
        Thread acceptThread;
        readonly List<Conn> conns = new List<Conn>();
        readonly ConcurrentQueue<Conn> newConns = new ConcurrentQueue<Conn>();
        readonly ConcurrentQueue<KeyValuePair<Conn, string>> inbox = new ConcurrentQueue<KeyValuePair<Conn, string>>();
        Conn server;   // klient: spojení na host
        int nextPlayerId = 2;
        float snapT;
        volatile bool running;
        public bool connected;
        public Action<string> OnDisconnected;
        readonly Dictionary<int, RemotePlayer> remotes = new Dictionary<int, RemotePlayer>();

        public int PlayerCount => role == NetRole.Host ? conns.Count + (dedicated ? 0 : 1) : remotes.Count + 1;

        public static Net Create()
        {
            if (I != null) return I;
            var go = new GameObject("Net");
            DontDestroyOnLoad(go);
            I = go.AddComponent<Net>();
            return I;
        }

        // ---------- Start ----------
        public bool StartHost(int port)
        {
            try
            {
                this.port = port;
                listener = new TcpListener(IPAddress.Any, port);
                listener.Start();
                running = true;
                role = NetRole.Host;
                connected = true;
                acceptThread = new Thread(AcceptLoop) { IsBackground = true, Name = Loc.T("M2 accept") };
                acceptThread.Start();
                status = Loc.T("Server běží na portu ") + port + " (" + LocalIPs() + ")";
                Debug.Log(status);
                return true;
            }
            catch (Exception e)
            {
                status = Loc.T("Nelze spustit server: ") + e.Message;
                Debug.LogWarning(status);
                return false;
            }
        }

        public bool StartClient(string host, int port, string playerName)
        {
            try
            {
                var tcp = new TcpClient();
                var ar = tcp.BeginConnect(host, port, null, null);
                if (!ar.AsyncWaitHandle.WaitOne(3000)) { tcp.Close(); status = Loc.T("Server neodpovídá (") + host + ":" + port + ")"; return false; }
                tcp.EndConnect(ar);
                tcp.NoDelay = true;
                server = MakeConn(tcp);
                running = true;
                role = NetRole.Client;
                connected = true;
                Send(server, "hello", new HelloMsg { name = playerName, version = Version });
                status = Loc.T("Připojeno k ") + host + ":" + port;
                return true;
            }
            catch (Exception e)
            {
                status = Loc.T("Nelze se připojit: ") + e.Message;
                return false;
            }
        }

        public static string LocalIPs()
        {
            try
            {
                var l = new List<string>();
                foreach (var a in Dns.GetHostEntry(Dns.GetHostName()).AddressList)
                    if (a.AddressFamily == AddressFamily.InterNetwork) l.Add(a.ToString());
                l.Add("127.0.0.1");
                return string.Join(", ", l);
            }
            catch { return "127.0.0.1"; }
        }

        void AcceptLoop()
        {
            while (running)
            {
                try
                {
                    var tcp = listener.AcceptTcpClient();
                    tcp.NoDelay = true;
                    newConns.Enqueue(MakeConn(tcp));
                }
                catch { if (!running) return; Thread.Sleep(50); }
            }
        }

        Conn MakeConn(TcpClient tcp)
        {
            var c = new Conn { tcp = tcp };
            var stream = tcp.GetStream();
            c.writer = new StreamWriter(stream, new UTF8Encoding(false)) { AutoFlush = false, NewLine = "\n" };
            c.thread = new Thread(() => ReadLoop(c, stream)) { IsBackground = true, Name = Loc.T("M2 read") };
            c.thread.Start();
            return c;
        }

        void ReadLoop(Conn c, NetworkStream stream)
        {
            try
            {
                using (var reader = new StreamReader(stream, new UTF8Encoding(false)))
                {
                    while (running && !c.closed)
                    {
                        string line = reader.ReadLine();
                        if (line == null) break;
                        inbox.Enqueue(new KeyValuePair<Conn, string>(c, line));
                    }
                }
            }
            catch { }
            c.closed = true;
            inbox.Enqueue(new KeyValuePair<Conn, string>(c, "__close"));
        }

        void Send(Conn c, string type, object msg)
        {
            if (c == null || c.closed) return;
            string line = type + " " + (msg != null ? JsonUtility.ToJson(msg) : "{}");
            try
            {
                lock (c.wlock) { c.writer.WriteLine(line); c.writer.Flush(); }
            }
            catch { c.closed = true; }
        }

        void Broadcast(string type, object msg, Conn except = null)
        {
            if (role != NetRole.Host) return;
            string line = type + " " + JsonUtility.ToJson(msg);
            foreach (var c in conns)
            {
                if (c == except || c.closed || c.playerId == 0) continue;
                try { lock (c.wlock) { c.writer.WriteLine(line); c.writer.Flush(); } }
                catch { c.closed = true; }
            }
        }

        public void Shutdown()
        {
            running = false;
            OnDisconnected = null;
            while (inbox.TryDequeue(out _)) { }
            try { listener?.Stop(); } catch { }
            foreach (var c in conns) { try { c.tcp.Close(); } catch { } }
            conns.Clear();
            if (server != null) { try { server.tcp.Close(); } catch { } server = null; }
            foreach (var r in remotes.Values) if (r != null) Destroy(r.gameObject);
            remotes.Clear();
            role = NetRole.None;
            connected = false;
            dedicated = false;
            Social.Reset();
        }

        void OnApplicationQuit() => Shutdown();
        void OnDestroy() { Shutdown(); if (I == this) I = null; }

        // ---------- Hlavní smyčka ----------
        void Update()
        {
            while (newConns.TryDequeue(out var nc)) conns.Add(nc);
            if (role == NetRole.Host) Trade.HostTick(Social.Deliver);
            int budget = 2000;
            while (budget-- > 0 && inbox.TryDequeue(out var kv))
            {
                try { Handle(kv.Key, kv.Value); }
                catch (Exception e) { Debug.LogWarning("Net: chyba zpracování zprávy: " + e.Message); }
            }
            // ping každé 2 s oběma směry (F3 panel): hostitel měří každého klienta, klient server
            pingT -= Time.unscaledDeltaTime;
            if (pingT <= 0f && role != NetRole.None)
            {
                pingT = 2f;
                var pm = new PingMsg { t = Time.realtimeSinceStartup };
                if (role == NetRole.Host) foreach (var pc in conns) Send(pc, "ping", pm);
                else if (server != null) Send(server, "ping", pm);
            }
            if (role == NetRole.Host)
            {
                snapT -= Time.deltaTime;
                if (snapT <= 0f)
                {
                    snapT = 0.1f;
                    BroadcastSnapshot();
                }
            }
        }

        float pingT;
        /// <summary>Odezva v ms (klient: k serveru; hostitel: průměr klientů), -1 = zatím neznámá.</summary>
        public float PingMs = -1f;

        void Handle(Conn c, string line)
        {
            if (role == NetRole.Client && c != server) return;
            if (role == NetRole.None) return;
            int sp = line.IndexOf(' ');
            string type = sp < 0 ? line : line.Substring(0, sp);
            string json = sp < 0 ? "{}" : line.Substring(sp + 1);
            if (type == "ping") { Send(c, "pong", JsonUtility.FromJson<PingMsg>(json)); return; }
            if (type == "pong")
            {
                float ms = (Time.realtimeSinceStartup - JsonUtility.FromJson<PingMsg>(json).t) * 1000f;
                if (role == NetRole.Host)
                {
                    c.pingMs = ms;
                    float sum = 0; int n = 0;
                    foreach (var pc in conns) if (pc.pingMs >= 0) { sum += pc.pingMs; n++; }
                    PingMs = n > 0 ? sum / n : -1f;
                }
                else PingMs = ms;
                return;
            }
            if (role == NetRole.Host) HostHandle(c, type, json);
            else ClientHandle(type, json);
        }

        // ---------- HOST ----------
        void HostHandle(Conn c, string type, string json)
        {
            var w = World.I;
            switch (type)
            {
                case "__close":
                    conns.Remove(c);
                    if (c.avatar != null) Destroy(c.avatar.gameObject);
                    if (c.playerId != 0) { remotes.Remove(c.playerId); Social.HostPlayerLeft(c.playerId); SystemChat(c.name + Loc.T(" se odpojil.")); }
                    break;
                case "hello":
                    {
                        var m = JsonUtility.FromJson<HelloMsg>(json);
                        if (m.version != Version) { Send(c, "chat", new ChatMsg { name = "Server", text = Loc.T("Jiná verze hry – server má verzi ") + GameVersion.Number + "." }); c.tcp.Close(); return; }
                        c.playerId = nextPlayerId++;
                        c.name = string.IsNullOrEmpty(m.name) ? Loc.T("Hráč") + c.playerId : m.name;
                        c.avatar = RemotePlayer.Create(c.playerId, c.name);
                        remotes[c.playerId] = c.avatar;
                        Send(c, "welcome", new WelcomeMsg { yourId = c.playerId, serverName = "Reeka" });
                        foreach (var d in w.drops.Values) if (d != null) Send(c, "dspawn", DropToMsg(d));
                        SystemChat(c.name + Loc.T(" se připojil do hry."));
                        break;
                    }
                case "pstate":
                    {
                        if (c.avatar == null) return;
                        var s = JsonUtility.FromJson<PlayerStateMsg>(json);
                        s.id = c.playerId;
                        if (!string.IsNullOrEmpty(s.look)) RememberLook(c.playerId, s.look);
                        c.avatar.Apply(s);
                        break;
                    }
                case "hit":
                    {
                        var h = JsonUtility.FromJson<HitMsg>(json);
                        if (w.monsters.TryGetValue(h.mob, out var mob) && mob != null && !mob.dead)
                        {
                            int dmg = Mathf.Clamp(h.dmg, 0, 100000);
                            FX.Number(mob.transform.position + Vector3.up * 1.8f, dmg.ToString(), new Color(0.8f, 0.8f, 0.8f), 0.8f);
                            mob.ApplyDamage(dmg, c.avatar, Mathf.Clamp(h.knock, 0, 3f));
                        }
                        break;
                    }
                case "pick":
                    {
                        var m = JsonUtility.FromJson<IdMsg>(json);
                        if (w.TryTakeDrop(m.id, c.playerId, out var it, out int yang))
                            Send(c, "give", new GiveMsg { hasItem = it != null, it = it, yang = yang });
                        break;
                    }
                case "pdrop":
                    {
                        // klient vyhodil předmět z inventáře – host ho položí na zem pro všechny
                        var m = JsonUtility.FromJson<DropMsg>(json);
                        if (!m.hasItem || m.it == null || m.it.Def == null) break;
                        Vector3 p = new Vector3(m.x, m.y, m.z);
                        if (c.avatar != null && Vector3.Distance(p, c.avatar.transform.position) > 5f) p = WorldMap.GroundAt(c.avatar.transform.position);
                        w.SpawnDrop(m.it, 0, p, 0);
                        break;
                    }
                case "chat":
                    {
                        var m = JsonUtility.FromJson<ChatMsg>(json);
                        m.from = c.playerId; m.name = c.name;
                        if (m.text != null && m.text.Length > 200) m.text = m.text.Substring(0, 200);
                        Broadcast("chat", m);
                        GameUI.I?.AddChat(m.name + ": " + m.text, Color.white);
                        break;
                    }
                case "soc":
                    {
                        var m = JsonUtility.FromJson<SocialMsg>(json);
                        if (c.playerId == 0) break;
                        m.from = c.playerId;
                        Social.HostHandle(m);
                        break;
                    }
                case "tlever":
                    {
                        var m = JsonUtility.FromJson<IdMsg>(json);
                        Temple.HostPullLever(m.id, c.playerId);
                        break;
                    }
                case "fx":
                    {
                        var m = JsonUtility.FromJson<FxMsg>(json);
                        m.id = c.playerId;
                        if (c.avatar != null) LocalPlayer.PlayRemoteFx(c.avatar.rig, c.avatar.transform, m.fx);
                        Broadcast("fx", m, c);
                        break;
                    }
            }
        }

        void BroadcastSnapshot()
        {
            var w = World.I;
            if (w == null || conns.Count == 0) return;
            var players = new List<PlayerStateMsg>();
            if (w.local != null) players.Add(StateOf(w.local));
            foreach (var c in conns)
                if (c.avatar != null)
                {
                    var a = c.avatar;
                    players.Add(new PlayerStateMsg { id = a.playerId, name = a.playerName, level = a.level, x = a.transform.position.x, y = a.transform.position.y, z = a.transform.position.z, rot = a.transform.eulerAngles.y, hp = a.hp, maxHp = a.maxHp, dead = a.dead, hidden = a.Hidden, look = lastLook.TryGetValue(a.playerId, out var lk) ? lk : null });
                }
            Broadcast("players", new PlayersMsg { list = players.ToArray() });
            // monstra: každých 0,1 s jen ta, která se pohnula / změnila HP, stav nebo animaci; jednou za sekundu úplný stav
            // (v0.9.0: s Údolím orků je ve hře ~600 monster, většina stojí – úplný stav 10× za sekundu byl zbytečně velký)
            fullSnapT -= 0.1f;
            bool full = fullSnapT <= 0f;
            if (full) fullSnapT = 1f;
            var mobs = new List<MobNet>(full ? w.monsters.Count : 64);
            foreach (var m in w.monsters.Values)
            {
                if (m == null) continue;
                var p = m.transform.position;
                float r = m.transform.eulerAngles.y;
                if (!full && m.netAnim == 0 && mobSent.TryGetValue(m.id, out var prev) && prev.dead == m.dead && prev.hp == m.hp
                    && Mathf.Abs(prev.x - p.x) < 0.03f && Mathf.Abs(prev.z - p.z) < 0.03f && Mathf.Abs(prev.y - p.y) < 0.05f && Mathf.Abs(Mathf.DeltaAngle(prev.r, r)) < 2f)
                    continue;
                var mn = new MobNet { id = m.id, def = m.def.id, x = p.x, y = p.y, z = p.z, r = r, hp = m.hp, anim = m.netAnim, dead = m.dead };
                mobs.Add(mn);
                mobSent[m.id] = mn;
                if (m.netAnim != 0) m.netAnim = 0;
            }
            if (full)
            {
                // zapomenout odstraněná monstra
                var gone = new List<int>();
                foreach (var id in mobSent.Keys) if (!w.monsters.ContainsKey(id)) gone.Add(id);
                foreach (var id in gone) mobSent.Remove(id);
            }
            if (full || mobs.Count > 0) Broadcast("mobs", new MobsMsg { list = mobs.ToArray(), full = full });
        }

        readonly Dictionary<int, string> lastLook = new Dictionary<int, string>();
        readonly Dictionary<int, MobNet> mobSent = new Dictionary<int, MobNet>();
        float fullSnapT;

        PlayerStateMsg StateOf(LocalPlayer p)
        {
            var t = p.transform;
            return new PlayerStateMsg
            {
                id = p.playerId, name = p.playerName, level = p.ch.data.level,
                x = t.position.x, y = t.position.y, z = t.position.z, rot = t.eulerAngles.y,
                hp = Mathf.RoundToInt(p.ch.hp), maxHp = p.ch.stats.maxHP, dead = p.IsDead,
                look = LocalPlayer.LookKey(p.ch.data.equipment, p.ch.data.job, p.ch.data.gender, p.ch.data.mounted),
                hidden = p.Hidden
            };
        }

        void SystemChat(string text)
        {
            Broadcast("chat", new ChatMsg { from = 0, name = "", text = text });
            GameUI.I?.AddChat(text, new Color(1f, 0.85f, 0.4f));
        }

        DropMsg DropToMsg(GroundItem d)
        {
            var p = d.transform.position;
            return new DropMsg { id = d.id, hasItem = d.item != null, it = d.item, yang = d.yang, x = p.x, y = p.y, z = p.z, owner = d.ownerId };
        }

        public void HostSendReward(int playerId, string mobId, float share = 1f)
        {
            if (role != NetRole.Host) return;
            foreach (var c in conns) if (c.playerId == playerId) Send(c, "reward", new RewardMsg { s = mobId, share = share });
        }

        /// <summary>Host: zpráva party/souboje jednomu hráči.</summary>
        public void HostSendSocial(int playerId, SocialMsg m)
        {
            if (role != NetRole.Host) return;
            foreach (var c in conns) if (c.playerId == playerId) Send(c, "soc", m);
        }

        /// <summary>Lokální hráč posílá zprávu party/souboje (klient hostu, host si ji zpracuje sám).</summary>
        public void SendSocial(SocialMsg m)
        {
            if (role == NetRole.Client) Send(server, "soc", m);
            else if (role == NetRole.Host) Social.HostHandle(m);
        }

        public void HostSendMobHit(int playerId, int mobId, int atk)
        {
            if (role != NetRole.Host) return;
            foreach (var c in conns) if (c.playerId == playerId) Send(c, "mobhit", new MobHitMsg { mob = mobId, atk = atk });
        }

        public void HostSendMobDeath(int mobId)
        {
            if (role != NetRole.Host) return;
            Broadcast("mdeath", new IdMsg { id = mobId });
        }

        public void HostSendDropSpawn(GroundItem g)
        {
            if (role != NetRole.Host) return;
            Broadcast("dspawn", DropToMsg(g));
        }

        public void HostSendDropRemove(int id)
        {
            if (role != NetRole.Host) return;
            Broadcast("drem", new IdMsg { id = id });
        }

        // ---------- KLIENT ----------
        void ClientHandle(string type, string json)
        {
            var w = World.I;
            switch (type)
            {
                case "__close":
                    connected = false;
                    role = NetRole.None;
                    status = Loc.T("Spojení se serverem bylo ukončeno.");
                    OnDisconnected?.Invoke(status);
                    break;
                case "welcome":
                    {
                        var m = JsonUtility.FromJson<WelcomeMsg>(json);
                        if (w.local != null) w.local.playerId = m.yourId;
                        GameUI.I?.AddChat(Loc.T("Připojen k serveru jako hráč #") + m.yourId + ".", new Color(1f, 0.85f, 0.4f));
                        break;
                    }
                case "players":
                    {
                        var m = JsonUtility.FromJson<PlayersMsg>(json);
                        var seen = new HashSet<int>();
                        int my = w.local != null ? w.local.playerId : -1;
                        foreach (var s in m.list)
                        {
                            if (s.id == my) continue;
                            seen.Add(s.id);
                            if (!remotes.TryGetValue(s.id, out var r) || r == null) { r = RemotePlayer.Create(s.id, s.name); remotes[s.id] = r; }
                            r.Apply(s);
                        }
                        foreach (var id in new List<int>(remotes.Keys))
                            if (!seen.Contains(id)) { if (remotes[id] != null) Destroy(remotes[id].gameObject); remotes.Remove(id); }
                        break;
                    }
                case "mobs":
                    {
                        var m = JsonUtility.FromJson<MobsMsg>(json);
                        var seen = new HashSet<int>();
                        foreach (var s in m.list)
                        {
                            seen.Add(s.id);
                            if (!w.monsters.TryGetValue(s.id, out var mob) || mob == null)
                            {
                                if (s.dead) continue;
                                mob = w.SpawnMonster(s.def, new Vector3(s.x, s.y, s.z), null, s.id);
                                if (mob == null) continue;
                            }
                            if (s.dead) { mob.ClientDie(); continue; }
                            mob.ApplyNetState(new Vector3(s.x, s.y, s.z), s.r, s.hp, s.anim);
                        }
                        // odebírat chybějící monstra jen podle úplného stavu (rozdílové zprávy obsahují jen změny)
                        if (m.full)
                            foreach (var kv in new List<KeyValuePair<int, Monster>>(w.monsters))
                                if (!seen.Contains(kv.Key)) w.RemoveMonster(kv.Value);
                        break;
                    }
                case "mdeath":
                    {
                        var m = JsonUtility.FromJson<IdMsg>(json);
                        if (w.monsters.TryGetValue(m.id, out var mob) && mob != null) mob.ClientDie();
                        break;
                    }
                case "reward":
                    {
                        var m = JsonUtility.FromJson<RewardMsg>(json);
                        var def = DB.Mob(m.s);
                        if (def != null && w.local != null) w.local.OnKillReward(def, m.share > 0f ? m.share : 1f);
                        break;
                    }
                case "mobhit":
                    {
                        var m = JsonUtility.FromJson<MobHitMsg>(json);
                        w.monsters.TryGetValue(m.mob, out var mob);
                        if (mob != null && mob.def.ranged && w.local != null) FX.Arrow(mob.transform.position + Vector3.up * 1.3f * mob.def.scale, w.local.transform.position + Vector3.up * 1.1f);
                        w.local?.ReceiveMobAttack(mob, m.atk);
                        break;
                    }
                case "dspawn":
                    {
                        var m = JsonUtility.FromJson<DropMsg>(json);
                        if (w.drops.ContainsKey(m.id)) break;
                        w.SpawnDrop(m.hasItem ? m.it : null, m.yang, new Vector3(m.x, m.y, m.z), m.owner, m.id);
                        break;
                    }
                case "drem":
                    {
                        var m = JsonUtility.FromJson<IdMsg>(json);
                        w.RemoveDrop(m.id, false);
                        break;
                    }
                case "give":
                    {
                        var m = JsonUtility.FromJson<GiveMsg>(json);
                        w.local?.GiveItem(m.hasItem ? m.it : null, m.yang);
                        break;
                    }
                case "chat":
                    {
                        var m = JsonUtility.FromJson<ChatMsg>(json);
                        GameUI.I?.AddChat(string.IsNullOrEmpty(m.name) ? m.text : m.name + ": " + m.text, string.IsNullOrEmpty(m.name) ? new Color(1f, 0.85f, 0.4f) : Color.white);
                        break;
                    }
                case "soc":
                    Social.Receive(JsonUtility.FromJson<SocialMsg>(json));
                    break;
                case "fx":
                    {
                        var m = JsonUtility.FromJson<FxMsg>(json);
                        if (remotes.TryGetValue(m.id, out var r) && r != null) LocalPlayer.PlayRemoteFx(r.rig, r.transform, m.fx);
                        break;
                    }
                case "tstate":
                    Temple.ApplyState(JsonUtility.FromJson<TempleStateMsg>(json));
                    break;
                case "thz":
                    Temple.ReceiveHazard(JsonUtility.FromJson<HazardMsg>(json));
                    break;
            }
        }

        // ---------- Volání ze hry ----------
        public void SendPlayerState(LocalPlayer p, bool force)
        {
            if (p == null || p.ch == null) return;
            if (role == NetRole.Client) Send(server, "pstate", StateOf(p));
        }

        public void ClientSendHit(int mobId, int dmg, float knock)
        {
            if (role == NetRole.Client) Send(server, "hit", new HitMsg { mob = mobId, dmg = dmg, knock = knock });
        }

        public void ClientRequestPickup(int dropId)
        {
            if (role == NetRole.Client) Send(server, "pick", new IdMsg { id = dropId });
        }

        public void ClientDropItem(ItemInstance it, Vector3 p)
        {
            if (role == NetRole.Client) Send(server, "pdrop", new DropMsg { hasItem = true, it = it, x = p.x, y = p.y, z = p.z });
        }

        public void SendChat(string text, LocalPlayer p)
        {
            if (role == NetRole.Client) Send(server, "chat", new ChatMsg { text = text });
            else if (role == NetRole.Host)
            {
                var m = new ChatMsg { from = p != null ? p.playerId : 0, name = p != null ? p.playerName : "Server", text = text };
                Broadcast("chat", m);
                GameUI.I?.AddChat(m.name + ": " + text, Color.white);
            }
        }

        public void SendFx(LocalPlayer p, int fx)
        {
            if (role == NetRole.Client) Send(server, "fx", new FxMsg { fx = fx });
            else if (role == NetRole.Host) Broadcast("fx", new FxMsg { id = p.playerId, fx = fx });
        }

        public void RememberLook(int playerId, string look) { lastLook[playerId] = look; }

        // ---------- Zapečetěný chrám ----------
        public void HostSendTemple(TempleStateMsg m) { if (role == NetRole.Host) Broadcast("tstate", m); }
        public void HostSendHazard(HazardMsg m) { if (role == NetRole.Host) Broadcast("thz", m); }
        public void ClientSendLever(int i) { if (role == NetRole.Client) Send(server, "tlever", new IdMsg { id = i }); }
    }
}
