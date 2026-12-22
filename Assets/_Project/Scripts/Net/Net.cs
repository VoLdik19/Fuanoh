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
    /// <summary>resume = token z minulého „welcome“ – po výpadku spojení se hráč vrátí jako stejná postava (M4).</summary>
    [Serializable] public class HelloMsg { public string name; public int version; public string resume; }
    [Serializable] public class WelcomeMsg { public int yourId; public string serverName; public string token; public bool resumed; }
    [Serializable] public class PosMsg { public float x, y, z; }
    [Serializable] public class PlayerStateMsg { public int id; public string name; public int level; public float x, y, z, rot; public int hp, maxHp; public bool dead; public string look; public bool hidden; public int buffs; public int yb; }   // yb = bonus na luny z výbavy (v0.29.1)
    [Serializable] public class PlayersMsg { public PlayerStateMsg[] list; public int[] ids; }   // v0.27.0 (O5): ids = všichni hráči (list může být jen část)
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
    /// <summary>v0.19.0: výprava do Dolů Černé rudy – stav, uplynulý čas (nebo čas dokončení), kolik zbývá do další fáze, stupeň truhly.</summary>
    [Serializable] public class DungeonResetMsg { public int map; }   // v0.20.0 (Q5)
    [Serializable] public class AwakenMsg { public float x, y, z; }   // v0.25.0 (H10): kámen Fuanoh probudil strážce
    [Serializable] public class MineStateMsg { public int state; public float elapsed, left; public int tier; }
    /// <summary>Útok bosse chrámu (zóna na zemi): k = druh (-1 = jen hláška t), střed, poloměry, začátek (hodiny hostitele), varování, trvání, podíl max. HP.</summary>
    [Serializable] public class HazardMsg { public int k; public float x, z, r0, r1, s, w, d, p; public string t; }
    [Serializable] public class RewardMsg { public string s; public float share = 1f; public float x, y, z; public bool hasPos; }   // v0.20.0: místo pádu (úkoly v pásmu)

    public enum NetRole { None, Host, Client }

    /// <summary>
    /// Multiplayer: přímo přes TCP (LAN / IP) nebo přes relay server s kódem místnosti (WebSocket, v0.13.0).
    /// Host = server + hráč (autorita pro monstra, dropy a EXP). Klient posílá svou pozici, zásahy a žádosti o sebrání předmětu.
    /// Po výpadku se klient sám znovu připojí (60 s) a hostitel mu mezitím drží postavu; hostitel hlídá podvádění (HostGuard).
    /// </summary>
    public class Net : MonoBehaviour
    {
        public static Net I;
        public const int Version = 13;   // zvýšit při každé verzi hry, která mění obsah nebo síťové zprávy (GameVersion.Number)
        public const int DefaultPort = 7777;
        public const string DefaultRelay = "ws://127.0.0.1:8765";
        public const float ResumeSeconds = 60f;    // jak dlouho hostitel drží postavu odpojeného hráče a klient zkouší návrat
        const float SilenceTimeout = 20f;          // žádná zpráva tak dlouho = spojení je mrtvé (i když TCP o tom neví)
        public NetRole role;
        public bool dedicated;
        public string status = "";
        public int port = DefaultPort;

        class Conn
        {
            public TcpClient tcp;
            public StreamWriter writer;
            public RelayLink link;       // klient přes relay: vlastní WebSocket
            public int relayId;          // hostitel přes relay: číslo hráče v místnosti (píše se přes hostLink)
            public int playerId;
            public string name;
            public float pingMs = -1f;
            public RemotePlayer avatar;
            public volatile bool closed;
            public readonly object wlock = new object();
            public string token;         // tajný token pro návrat po výpadku
            public bool kicked;          // vyhozen – bez čekání na návrat
            public float lastRecv;
            public HostGuard guard = new HostGuard();
        }

        /// <summary>Postava odpojeného hráče, která čeká na jeho návrat.</summary>
        class Ghost { public int id; public string name; public RemotePlayer avatar; public HostGuard guard; public float until; }
        readonly Dictionary<string, Ghost> ghosts = new Dictionary<string, Ghost>();

        TcpListener listener;
        Thread acceptThread;
        readonly List<Conn> conns = new List<Conn>();
        readonly ConcurrentQueue<Conn> newConns = new ConcurrentQueue<Conn>();
        readonly ConcurrentQueue<KeyValuePair<Conn, string>> inbox = new ConcurrentQueue<KeyValuePair<Conn, string>>();
        Conn server;   // klient: spojení na host
        // relay (hostitel)
        RelayLink hostLink;
        string relayUrl, roomToken;
        public string roomCode;
        bool hostPublic;
        float metaT;
        readonly ConcurrentDictionary<int, Conn> relayConns = new ConcurrentDictionary<int, Conn>();
        readonly ConcurrentQueue<string> relayEvents = new ConcurrentQueue<string>();
        volatile bool hostResuming;
        // klient: kam se připojit znovu
        enum Transport { Tcp, Relay }
        Transport clientTransport;
        string clientHost, clientCode, clientName, resumeToken;
        int clientPort;
        bool noResume;
        public bool reconnecting;
        float reconnectUntil;
        volatile Conn pendingServer;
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

        /// <summary>Hostitel přes relay server: založí místnost a dostane kód, kterým se ostatní připojí.</summary>
        public bool StartHostRelay(string url, bool isPublic = false, string roomName = null, int level = 1)
        {
            relayUrl = RelayLink.BaseUrl(url);
            hostPublic = isPublic;
            string q = "/host?v=" + Version;
            if (isPublic) q += "&public=1&name=" + Uri.EscapeDataString(roomName ?? "") + "&level=" + level;
            var link = OpenHostLink(relayUrl + q, out string err);
            if (link == null) { status = Loc.T("Nelze založit místnost: ") + err; Debug.LogWarning(status); return false; }
            running = true;
            role = NetRole.Host;
            connected = true;
            status = Loc.T("Místnost přes internet, kód: ") + roomCode;
            Debug.Log(status + " (" + relayUrl + ")");
            return true;
        }

        /// <summary>Otevře spojení hostitele na relay a počká na kód místnosti (max. 6 s).</summary>
        RelayLink OpenHostLink(string url, out string err)
        {
            var link = RelayLink.Connect(url, 5000, out err);
            if (link == null) return null;
            var ready = new ManualResetEventSlim();
            string code = null, token = null;
            link.OnLine = s =>
            {
                if (code == null && s.StartsWith("#room "))
                {
                    var p = s.Split(' ');
                    if (p.Length >= 3) { code = p[1]; token = p[2]; }
                    ready.Set();
                    return;
                }
                OnHostRelayLine(s);
            };
            link.OnClose = l => { ready.Set(); if (running && hostLink == l) relayEvents.Enqueue("lost"); };
            link.Start();
            if (!ready.Wait(6000) || code == null) { err = link.closed ? link.CloseText() : Loc.T("relay neodpovídá"); link.Close(); return null; }
            roomCode = code; roomToken = token;
            hostLink = link;
            return link;
        }

        /// <summary>Hostitel: řádek od relay (vlákno příjmu).</summary>
        void OnHostRelayLine(string s)
        {
            if (s.StartsWith("#join "))
            {
                if (!int.TryParse(s.Substring(6), out int id) || relayConns.ContainsKey(id)) return;
                var c = new Conn { relayId = id };
                relayConns[id] = c;
                newConns.Enqueue(c);
                return;
            }
            if (s.StartsWith("#leave "))
            {
                // "#leave 3 kick" = relay hráče vyhodil (zahlcení) → bez čekání na návrat
                var p = s.Substring(7).Split(' ');
                if (int.TryParse(p[0], out int id) && relayConns.TryRemove(id, out var c))
                {
                    if (p.Length > 1 && p[1] == "kick") inbox.Enqueue(new KeyValuePair<Conn, string>(c, "__relaykick"));
                    c.closed = true;
                    inbox.Enqueue(new KeyValuePair<Conn, string>(c, "__close"));
                }
                return;
            }
            if (s.StartsWith("#sync"))
            {
                // po obnovení místnosti: kdo mezitím odešel, je pryč
                var alive = new HashSet<int>();
                foreach (var t in s.Substring(5).Split(new[] { ',', ' ' }, StringSplitOptions.RemoveEmptyEntries)) if (int.TryParse(t, out int a)) alive.Add(a);
                foreach (var kv in relayConns)
                    if (!alive.Contains(kv.Key) && relayConns.TryRemove(kv.Key, out var c)) { c.closed = true; inbox.Enqueue(new KeyValuePair<Conn, string>(c, "__close")); }
                return;
            }
            int sep = s.IndexOf('|');
            if (sep <= 0 || !int.TryParse(s.Substring(0, sep), out int cid)) return;
            if (relayConns.TryGetValue(cid, out var conn)) inbox.Enqueue(new KeyValuePair<Conn, string>(conn, s.Substring(sep + 1)));
        }

        /// <summary>Hostitel ztratil spojení s relay: zkouší místnost převzít zpět (relay ji drží 30 s).</summary>
        void ResumeHostLink()
        {
            if (hostResuming) return;
            hostResuming = true;
            status = Loc.T("Spojení s relay přerušeno, obnovuji místnost ") + roomCode + "…";
            GameUI.I?.AddChat(status, new Color(1f, 0.7f, 0.3f));
            string url = relayUrl + "/host?v=" + Version + "&code=" + roomCode + "&token=" + Uri.EscapeDataString(roomToken ?? "");
            new Thread(() =>
            {
                var sw = System.Diagnostics.Stopwatch.StartNew();
                bool ok = false;
                while (running && sw.Elapsed.TotalSeconds < 28)
                {
                    if (OpenHostLink(url, out _) != null) { ok = true; break; }
                    Thread.Sleep(2000);
                }
                relayEvents.Enqueue(ok ? "resumed" : "failed");
            }) { IsBackground = true, Name = "M2 relay resume" }.Start();
        }

        void HandleRelayEvents()
        {
            while (relayEvents.TryDequeue(out var e))
            {
                if (role != NetRole.Host) continue;
                if (e == "lost") { if (running) ResumeHostLink(); }
                else if (e == "resumed")
                {
                    hostResuming = false;
                    status = Loc.T("Místnost přes internet, kód: ") + roomCode;
                    GameUI.I?.AddChat(Loc.T("Spojení s relay obnoveno."), new Color(0.6f, 1f, 0.6f));
                }
                else if (e == "failed")
                {
                    hostResuming = false;
                    hostLink = null;
                    status = Loc.T("Místnost zanikla – spojení s relay serverem se nepodařilo obnovit.");
                    GameUI.I?.AddChat(status, new Color(1f, 0.45f, 0.35f));
                    foreach (var kv in relayConns) { kv.Value.closed = true; inbox.Enqueue(new KeyValuePair<Conn, string>(kv.Value, "__close")); }
                    relayConns.Clear();
                }
            }
        }

        public bool StartClient(string host, int port, string playerName)
        {
            clientTransport = Transport.Tcp; clientHost = host; clientPort = port;
            return BeginClient(playerName, Loc.T("Připojeno k ") + host + ":" + port);
        }

        /// <summary>Klient přes relay server: připojí se kódem místnosti.</summary>
        public bool StartClientRelay(string url, string code, string playerName)
        {
            clientTransport = Transport.Relay; clientHost = RelayLink.BaseUrl(url); clientCode = (code ?? "").Trim().ToUpperInvariant();
            return BeginClient(playerName, Loc.T("Připojeno do místnosti ") + clientCode);
        }

        bool BeginClient(string playerName, string okStatus)
        {
            clientName = playerName; resumeToken = null; noResume = false; reconnecting = false; kickMsg = null; hostLost = false; fixCount = 0; resumedCount = 0;
            var c = ConnectToServer(out string err);
            if (c == null) { status = err; return false; }
            server = c;
            server.lastRecv = Time.realtimeSinceStartup;
            running = true;
            role = NetRole.Client;
            connected = true;
            Send(server, "hello", new HelloMsg { name = clientName, version = Version });
            status = okStatus;
            return true;
        }

        /// <summary>Otevře spojení na server (TCP nebo relay). Smí běžet i mimo hlavní vlákno (obnova spojení).</summary>
        Conn ConnectToServer(out string err)
        {
            err = null;
            if (clientTransport == Transport.Tcp)
            {
                try
                {
                    var tcp = new TcpClient();
                    var ar = tcp.BeginConnect(clientHost, clientPort, null, null);
                    if (!ar.AsyncWaitHandle.WaitOne(3000)) { tcp.Close(); err = Loc.T("Server neodpovídá (") + clientHost + ":" + clientPort + ")"; return null; }
                    tcp.EndConnect(ar);
                    tcp.NoDelay = true;
                    return MakeConn(tcp, MaxServerLine);
                }
                catch (Exception e) { err = Loc.T("Nelze se připojit: ") + e.Message; return null; }
            }
            if (clientCode.Length != 6) { err = Loc.T("Kód místnosti má 6 znaků."); return null; }
            var link = RelayLink.Connect(clientHost + "/join/" + Uri.EscapeDataString(clientCode) + "?v=" + Version, 5000, out string e2);
            if (link == null) { err = Loc.T("Nelze se připojit k relay serveru: ") + e2; return null; }
            var c = new Conn { link = link };
            var ok = new ManualResetEventSlim();
            link.OnLine = s =>
            {
                if (s == "#ok") { ok.Set(); return; }
                if (s == "#hostlost") { inbox.Enqueue(new KeyValuePair<Conn, string>(c, "__hostlost")); return; }
                if (s == "#hostback") { inbox.Enqueue(new KeyValuePair<Conn, string>(c, "__hostback")); return; }
                inbox.Enqueue(new KeyValuePair<Conn, string>(c, s));
            };
            link.OnClose = l =>
            {
                ok.Set();
                c.closed = true;
                // relay hráče odpojil za zahlcení / velkou zprávu / na pokyn hostitele → nevracet se
                if (l.closeCode == 4401 || l.closeCode == 4508 || l.closeCode == 4413 || l.closeCode == 4410)
                    inbox.Enqueue(new KeyValuePair<Conn, string>(c, "kick {\"s\":\"" + l.CloseText().Replace("\"", "'") + "\"}"));
                inbox.Enqueue(new KeyValuePair<Conn, string>(c, "__close"));
            };
            link.Start();
            if (!ok.Wait(6000) || link.closed) { err = link.closed ? link.CloseText() : Loc.T("relay neodpovídá"); link.OnClose = null; link.Close(); return null; }
            return c;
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
                    newConns.Enqueue(MakeConn(tcp, MaxClientLine));
                }
                catch { if (!running) return; Thread.Sleep(50); }
            }
        }

        Conn MakeConn(TcpClient tcp, int maxLine)
        {
            var c = new Conn { tcp = tcp };
            var stream = tcp.GetStream();
            c.writer = new StreamWriter(stream, new UTF8Encoding(false)) { AutoFlush = false, NewLine = "\n" };
            new Thread(() => ReadLoop(c, stream, maxLine)) { IsBackground = true, Name = Loc.T("M2 read") }.Start();
            return c;
        }

        // delší řádek = poškozená nebo útočná data → odpojit. Od hráče stačí 64 kB, server posílá i úplný stav ~600 monster (přes 64 kB).
        const int MaxClientLine = 64 * 1024, MaxServerLine = 16 * 1024 * 1024;

        void ReadLoop(Conn c, NetworkStream stream, int maxLine)
        {
            try
            {
                using (var reader = new StreamReader(stream, new UTF8Encoding(false)))
                {
                    var sb = new StringBuilder(256);
                    var buf = new char[4096];
                    while (running && !c.closed)
                    {
                        int n = reader.Read(buf, 0, buf.Length);
                        if (n <= 0) break;
                        for (int i = 0; i < n; i++)
                        {
                            char ch = buf[i];
                            if (ch == '\n')
                            {
                                if (sb.Length > 0 && sb[sb.Length - 1] == '\r') sb.Length--;
                                inbox.Enqueue(new KeyValuePair<Conn, string>(c, sb.ToString()));
                                sb.Length = 0;
                            }
                            else if (sb.Length >= maxLine) throw new IOException("line too long");
                            else sb.Append(ch);
                        }
                    }
                }
            }
            catch { }
            c.closed = true;
            inbox.Enqueue(new KeyValuePair<Conn, string>(c, "__close"));
        }

        void WriteLine(Conn c, string line)
        {
            if (c == null || c.closed) return;
            WriteRaw(c, NetCodec.Pack(line), line.Length);
        }

        // statistika přenosu (F3): znaky před kompresí a skutečně odeslané
        long statRaw, statSent, statIn;
        float statT;
        /// <summary>Odesláno kB/s, přijato kB/s a úspora komprese v % za poslední sekundu.</summary>
        public float NetOutKBs, NetInKBs, NetSaving;

        void WriteRaw(Conn c, string line, int rawLen)
        {
            if (c == null || c.closed) return;
            statRaw += rawLen; statSent += line.Length;
            try
            {
                if (c.relayId > 0) { var hl = hostLink; if (hl != null) hl.Send(c.relayId + "|" + line); }
                else if (c.link != null) c.link.Send(line);
                else lock (c.wlock) { c.writer.WriteLine(line); c.writer.Flush(); }
            }
            catch { c.closed = true; }
        }

        void Send(Conn c, string type, object msg) => WriteLine(c, type + " " + (msg != null ? JsonUtility.ToJson(msg) : "{}"));

        void Broadcast(string type, object msg, Conn except = null)
        {
            if (role != NetRole.Host) return;
            BroadcastLine(type + " " + JsonUtility.ToJson(msg), except);
        }

        /// <summary>Jeden řádek všem: zkomprimuje se jen jednou.</summary>
        void BroadcastLine(string line, Conn except = null)
        {
            string packed = NetCodec.Pack(line);
            foreach (var c in conns)
                if (c != except && !c.closed && c.playerId != 0) WriteRaw(c, packed, line.Length);
        }

        /// <summary>Zavře spojení (TCP zavře socket, přes relay požádá relay o odpojení hráče).</summary>
        void CloseConn(Conn c)
        {
            if (c == null) return;
            try
            {
                if (c.relayId > 0) hostLink?.Send("#kick " + c.relayId);
                else if (c.link != null) c.link.Close();
                else c.tcp?.Close();
            }
            catch { }
        }

        /// <summary>Hostitel vyhodí hráče (bez čekání na návrat). Zpráva „kick“ řekne klientovi, ať se nepřipojuje znovu.</summary>
        void Kick(Conn c, string reason)
        {
            if (c.kicked) return;
            c.kicked = true;
            Send(c, "kick", new StrMsg { s = reason });
            CloseConn(c);
            if (c.playerId != 0) SystemChat(c.name + Loc.T(" byl vyhozen: ") + reason);
        }

        public void Shutdown()
        {
            running = false;
            OnDisconnected = null;
            reconnecting = false;
            pendingServer = null;
            while (inbox.TryDequeue(out _)) { }
            while (newConns.TryDequeue(out _)) { }
            while (relayEvents.TryDequeue(out _)) { }
            try { listener?.Stop(); } catch { }
            listener = null;
            foreach (var c in conns) if (c.relayId == 0) CloseConn(c);
            conns.Clear();
            relayConns.Clear();
            if (hostLink != null) { var hl = hostLink; hostLink = null; hl.OnClose = null; hl.Close(); }
            roomCode = null; roomToken = null; hostResuming = false;
            if (server != null) { var s = server; server = null; CloseConn(s); }
            foreach (var r in remotes.Values) if (r != null) Destroy(r.gameObject);
            remotes.Clear();
            foreach (var g in ghosts.Values) if (g.avatar != null) Destroy(g.avatar.gameObject);
            ghosts.Clear();
            lastLook.Clear(); mobSent.Clear();
            role = NetRole.None;
            connected = false;
            dedicated = false;
            resumeToken = null;
            Social.Reset();
        }

        void OnApplicationQuit() => Shutdown();
        void OnDestroy() { Shutdown(); if (I == this) I = null; }

        // ---------- Hlavní smyčka ----------
        void Update()
        {
            float now = Time.realtimeSinceStartup;
            while (newConns.TryDequeue(out var nc)) if (!nc.closed) { nc.lastRecv = now; conns.Add(nc); }
            HandleRelayEvents();
            if (role == NetRole.Host) Trade.HostTick(Social.Deliver);
            int budget = 2000;
            while (budget-- > 0 && inbox.TryDequeue(out var kv))
            {
                try { Handle(kv.Key, kv.Value); }
                catch (Exception e) { Debug.LogWarning("Net: chyba zpracování zprávy: " + e.Message); }
            }
            if (role == NetRole.Host)
            {
                ExpireGhosts(now);
                // veřejná místnost: relay ukazuje v seznamu aktuální level hostitele
                if (hostPublic && hostLink != null && now > metaT && World.I != null && World.I.local != null)
                {
                    metaT = now + 15f;
                    hostLink.Send("#meta " + World.I.local.ch.data.level);
                }
                // mrtvá spojení (např. vypadlá Wi-Fi, TCP o tom dlouho neví) – odpojit, postava pak čeká na návrat
                foreach (var c in conns) if (!c.closed && now - c.lastRecv > SilenceTimeout && (c.relayId == 0 || !hostResuming)) { c.lastRecv = now; CloseConn(c); }
            }
            else if (role == NetRole.Client)
            {
                if (reconnecting) ReconnectTick(now);
                else if (server != null && now - server.lastRecv > SilenceTimeout) { server.lastRecv = now; Debug.Log("Net: server mlčí, spojení se ruší"); CloseConn(server); }
            }
            if (Time.realtimeSinceStartup - statT >= 1f)
            {
                float dt = Mathf.Max(0.001f, Time.realtimeSinceStartup - statT);
                statT = Time.realtimeSinceStartup;
                NetOutKBs = statSent / 1024f / dt; NetInKBs = statIn / 1024f / dt;
                NetSaving = statRaw > 0 ? 100f * (1f - statSent / (float)statRaw) : 0f;
                statRaw = statSent = statIn = 0;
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

        // ---------- Klient: obnova spojení po výpadku (M4) ----------
        void BeginReconnect()
        {
            server = null;
            reconnecting = true;
            reconnectUntil = Time.realtimeSinceStartup + ResumeSeconds;
            status = Loc.T("Spojení přerušeno, obnovuji…");
            GameUI.I?.AddChat(status, new Color(1f, 0.7f, 0.3f));
            new Thread(() =>
            {
                var sw = System.Diagnostics.Stopwatch.StartNew();
                while (running && reconnecting && sw.Elapsed.TotalSeconds < ResumeSeconds - 1f)
                {
                    var c = ConnectToServer(out _);
                    if (c != null) { pendingServer = c; return; }
                    Thread.Sleep(2000);
                }
            }) { IsBackground = true, Name = "M2 reconnect" }.Start();
        }

        void ReconnectTick(float now)
        {
            var c = pendingServer;
            if (c != null)
            {
                pendingServer = null;
                server = c;
                server.lastRecv = now;
                Send(server, "hello", new HelloMsg { name = clientName, version = Version, resume = resumeToken });
                reconnecting = false;
                status = Loc.T("Spojení obnoveno, čekám na server…");
                return;
            }
            if (now > reconnectUntil) { reconnecting = false; Disconnected(Loc.T("Spojení se serverem se nepodařilo obnovit.")); }
        }

        void Disconnected(string msg)
        {
            connected = false;
            role = NetRole.None;
            status = msg;
            OnDisconnected?.Invoke(status);
        }

        /// <summary>Test: přeruší spojení se serverem, jako by vypadl internet (klient se pak sám vrátí).</summary>
        public void TestDropConnection() { if (role == NetRole.Client && server != null) CloseConn(server); }

        /// <summary>Test podvádění: pošle hostiteli libovolnou zprávu tak, jak by ji poslal upravený klient.</summary>
        public void TestSendRaw(string type, object msg) { if (role == NetRole.Client) Send(server, type, msg); }

        void OnGUI()
        {
            if (role == NetRole.None || GameUI.I == null || GameUI.I.player == null || PhotoMode.Active) return;
            if (role == NetRole.Host && !string.IsNullOrEmpty(roomCode))
            {
                var r = new Rect(Screen.width / 2 - 130, 4, 260, 24);
                GUI.Box(r, GUIContent.none, UIStyle.panel);
                GUI.Label(new Rect(r.x + 8, r.y + 3, 170, 20), Loc.T("Kód místnosti: ") + "<b>" + roomCode + "</b>", UIStyle.label);
                if (GUI.Button(new Rect(r.xMax - 82, r.y + 2, 78, 20), Loc.T("Kopírovat"), UIStyle.buttonSmall))
                {
                    GUIUtility.systemCopyBuffer = roomCode;
                    GameUI.I.AddChat(Loc.T("Kód místnosti zkopírován."), new Color(0.6f, 1f, 0.6f));
                }
            }
            if (role == NetRole.Client && (reconnecting || server == null || hostLost))
            {
                string t = hostLost ? Loc.T("Hostitel ztratil spojení, čekám…") : Loc.T("Obnovuji spojení… ") + Mathf.Max(0, Mathf.CeilToInt(reconnectUntil - Time.realtimeSinceStartup)) + " s";
                UIStyle.Shadow(new Rect(0, Screen.height * 0.3f, Screen.width, 30), t, UIStyle.title, new Color(1f, 0.75f, 0.35f));
            }
        }
        bool hostLost;
        string kickMsg;
        /// <summary>Test: počet zachycených přestupků a jejich důvody (hostitel); postavy čekající na návrat.</summary>
        public int cheatCount;
        public string cheatLog = "";
        public int GhostCount => ghosts.Count;
        /// <summary>Klient: kolikrát se po výpadku vrátil jako stejná postava (test).</summary>
        public int resumedCount;
        /// <summary>Hostitel: kolikrát hráč ztratil spojení a jeho postava čekala na návrat.</summary>
        public int lostCount;
        /// <summary>Kolikrát hostitel vrátil polohu (test).</summary>
        public int fixCount;

        float pingT;
        /// <summary>Odezva v ms (klient: k serveru; hostitel: průměr klientů), -1 = zatím neznámá.</summary>
        public float PingMs = -1f;

        void Handle(Conn c, string line)
        {
            if (role == NetRole.Client && c != server) return;
            if (role == NetRole.None) return;
            statIn += line.Length;
            if (line.Length > 0 && line[0] == '~')
            {
                // komprimovaný řádek; od hráče max. 256 kB po rozbalení (ochrana proti „zip bombě“)
                line = NetCodec.Unpack(line, role == NetRole.Host ? 256 * 1024 : 64 * 1024 * 1024);
                if (line == null) { if (role == NetRole.Host) Cheat(c, "poškozená komprimovaná zpráva"); return; }
            }
            if (line != "__close") c.lastRecv = Time.realtimeSinceStartup;
            int sp = line.IndexOf(' ');
            string type = sp < 0 ? line : line.Substring(0, sp);
            string json = sp < 0 ? "{}" : line.Substring(sp + 1);
            if (role == NetRole.Host && !type.StartsWith("__") && c.guard.Flood()) { Kick(c, Loc.T("zahlcení zprávami")); return; }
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
        static string NewToken()
        {
            var b = new byte[18];
            using (var rng = System.Security.Cryptography.RandomNumberGenerator.Create()) rng.GetBytes(b);
            return Convert.ToBase64String(b).Replace('+', '-').Replace('/', '_');
        }

        /// <summary>Přestupek proti pravidlům; po překročení hranice hráče vyhodí. Vrátí true, když byl vyhozen.</summary>
        bool Cheat(Conn c, string reason, float weight = 1f)
        {
            cheatCount++;
            cheatLog = (cheatLog.Length > 2000 ? "" : cheatLog) + reason + "; ";
            if (!c.guard.Strike(c.name + ": " + reason, weight)) return false;
            Kick(c, Loc.T("podezření na podvádění"));
            return true;
        }

        void RemovePlayer(int id, RemotePlayer avatar, string name)
        {
            if (avatar != null) Destroy(avatar.gameObject);
            remotes.Remove(id);
            lastLook.Remove(id);
            Social.HostPlayerLeft(id);
            SystemChat(name + Loc.T(" se odpojil."));
        }

        void ExpireGhosts(float now)
        {
            if (ghosts.Count == 0) return;
            foreach (var k in new List<string>(ghosts.Keys))
            {
                var g = ghosts[k];
                if (now < g.until) continue;
                ghosts.Remove(k);
                RemovePlayer(g.id, g.avatar, g.name);
            }
        }

        Avatar AvatarOf(int playerId)
        {
            var w = World.I;
            if (w != null && w.local != null && w.local.playerId == playerId) return w.local;
            return remotes.TryGetValue(playerId, out var r) ? r : null;
        }

        void HostHandle(Conn c, string type, string json)
        {
            var w = World.I;
            switch (type)
            {
                case "__relaykick":
                    if (c.playerId != 0 && !c.kicked) { c.kicked = true; SystemChat(c.name + Loc.T(" byl vyhozen: ") + Loc.T("zahlcení zprávami")); }
                    break;
                case "__close":
                    conns.Remove(c);
                    if (c.relayId > 0) relayConns.TryRemove(c.relayId, out _);
                    if (c.playerId == 0) break;
                    if (c.kicked || c.token == null || c.avatar == null) { RemovePlayer(c.playerId, c.avatar, c.name); break; }
                    // výpadek: postava počká na návrat (obchod se ruší hned, party a souboj až po vypršení)
                    Trade.HostPlayerLeft(c.playerId, Social.Deliver);
                    c.avatar.hidden = true;
                    c.avatar.rig.SetGhost(true, 0.12f);
                    lostCount++;
                    ghosts[c.token] = new Ghost { id = c.playerId, name = c.name, avatar = c.avatar, guard = c.guard, until = Time.realtimeSinceStartup + ResumeSeconds };
                    SystemChat(c.name + Loc.T(" ztratil spojení, čeká se na jeho návrat…"));
                    break;
                case "hello":
                    {
                        if (c.playerId != 0) break;
                        var m = JsonUtility.FromJson<HelloMsg>(json);
                        if (m.version != Version) { Kick(c, Loc.T("Jiná verze hry – server má verzi ") + GameVersion.Number + "."); return; }
                        bool resumed = false;
                        if (!string.IsNullOrEmpty(m.resume))
                        {
                            if (ghosts.TryGetValue(m.resume, out var g))
                            {
                                ghosts.Remove(m.resume);
                                c.playerId = g.id; c.name = g.name; c.avatar = g.avatar; c.guard = g.guard;
                                resumed = true;
                            }
                            else
                                foreach (var o in conns)
                                    if (o != c && o.playerId != 0 && o.token == m.resume)
                                    {
                                        // staré spojení ještě „žije“ (hostitel výpadek nepoznal) – převzít postavu a staré zavřít
                                        c.playerId = o.playerId; c.name = o.name; c.avatar = o.avatar; c.guard = o.guard;
                                        o.playerId = 0; o.avatar = null; o.kicked = true;
                                        CloseConn(o);
                                        lostCount++;
                                        resumed = true;
                                        break;
                                    }
                        }
                        if (resumed) c.token = m.resume;
                        else
                        {
                            c.playerId = nextPlayerId++;
                            c.name = string.IsNullOrEmpty(m.name) ? Loc.T("Hráč") + c.playerId : Plain(m.name.Length > 24 ? m.name.Substring(0, 24) : m.name);
                            c.avatar = RemotePlayer.Create(c.playerId, c.name);
                            remotes[c.playerId] = c.avatar;
                            c.token = NewToken();
                        }
                        Send(c, "welcome", new WelcomeMsg { yourId = c.playerId, serverName = "Reeka", token = c.token, resumed = resumed });
                        foreach (var d in w.drops.Values) if (d != null) Send(c, "dspawn", DropToMsg(d));
                        SystemChat(c.name + (resumed ? Loc.T(" se vrátil do hry.") : Loc.T(" se připojil do hry.")));
                        break;
                    }
                case "pstate":
                    {
                        if (c.avatar == null) return;
                        var s = JsonUtility.FromJson<PlayerStateMsg>(json);
                        s.id = c.playerId;
                        s.name = c.name;
                        s.maxHp = Mathf.Max(1, s.maxHp);
                        s.hp = Mathf.Clamp(s.hp, 0, s.maxHp);
                        c.guard.TrustLevel(s.level);
                        s.level = Mathf.Clamp(s.level, 1, DB.MaxLevel);
                        if (!c.guard.CheckMove(new Vector3(s.x, s.y, s.z), s.dead, out bool fix))
                        {
                            // nepovolený skok: hráč zůstává na poslední platné poloze
                            var lp = c.guard.lastPos;
                            s.x = lp.x; s.y = lp.y; s.z = lp.z;
                            if (fix)
                            {
                                Send(c, "fix", new PosMsg { x = lp.x, y = lp.y, z = lp.z });
                                if (Cheat(c, "nepovolený pohyb / teleport")) return;
                            }
                        }
                        if (!string.IsNullOrEmpty(s.look)) RememberLook(c.playerId, s.look.Length > 300 ? s.look.Substring(0, 300) : s.look);
                        c.avatar.Apply(s);
                        break;
                    }
                case "hit":
                    {
                        if (c.avatar == null) return;
                        if (!c.guard.HitAllowed()) { Cheat(c, "příliš mnoho zásahů za sekundu", 0.1f); break; }
                        var h = JsonUtility.FromJson<HitMsg>(json);
                        if (w.monsters.TryGetValue(h.mob, out var mob) && mob != null && !mob.dead)
                        {
                            if (!HostGuard.Relaxed && mob.Dist(c.avatar.transform.position) > HostGuard.HitRange + mob.radius * mob.def.scale) { Cheat(c, "zásah monstra z příliš velké dálky", 0.5f); break; }
                            int cap = c.guard.DamageCap(lastLook.TryGetValue(c.playerId, out var lk) ? lk : null);
                            if (h.dmg > cap && Cheat(c, "poškození " + h.dmg + " nad strop " + cap)) break;
                            int dmg = Mathf.Clamp(h.dmg, 0, cap);
                            FX.Number(mob.transform.position + Vector3.up * 1.8f, FX.Num(dmg), new Color(0.8f, 0.8f, 0.8f), 0.8f);
                            mob.ApplyDamage(dmg, c.avatar, Mathf.Clamp(h.knock, 0, 3f));
                        }
                        break;
                    }
                case "pick":
                    {
                        if (c.avatar == null) return;
                        var m = JsonUtility.FromJson<IdMsg>(json);
                        if (!HostGuard.Relaxed && w.drops.TryGetValue(m.id, out var gd) && gd != null
                            && Vector3.Distance(gd.transform.position, c.avatar.transform.position) > HostGuard.PickRange) { Cheat(c, "sbírání předmětu z dálky", 0.5f); break; }
                        if (w.TryTakeDrop(m.id, c.playerId, out var it, out int yang))
                            Send(c, "give", new GiveMsg { hasItem = it != null, it = it, yang = yang });
                        break;
                    }
                case "pdrop":
                    {
                        // klient vyhodil předmět z inventáře – host ho položí na zem pro všechny
                        if (c.avatar == null) return;
                        if (!c.guard.DropAllowed()) { Cheat(c, "příliš mnoho vyhozených předmětů", 0.5f); break; }
                        var m = JsonUtility.FromJson<DropMsg>(json);
                        if (!m.hasItem || m.it == null || m.it.Def == null) break;
                        if (m.it.plus < 0 || m.it.plus > 9 || m.it.count < 1 || m.it.count > Mathf.Max(1, m.it.Def.maxStack)) { Cheat(c, "neplatný předmět " + m.it.id); break; }
                        m.it.Clamp();
                        Vector3 p = new Vector3(m.x, m.y, m.z);
                        if (Vector3.Distance(p, c.avatar.transform.position) > 5f) p = WorldMap.GroundAt(c.avatar.transform.position);
                        w.SpawnDrop(m.it, 0, p, 0);
                        break;
                    }
                case "chat":
                    {
                        if (c.playerId == 0) break;
                        if (!c.guard.ChatAllowed()) { Cheat(c, "spam v chatu", 0.3f); break; }
                        var m = JsonUtility.FromJson<ChatMsg>(json);
                        m.from = c.playerId; m.name = c.name;
                        if (m.text != null && m.text.Length > 200) m.text = m.text.Substring(0, 200);
                        m.text = Plain(m.text);
                        Broadcast("chat", m);
                        GameUI.I?.AddChat(m.name + ": " + m.text, Color.white);
                        break;
                    }
                case "soc":
                    {
                        var m = JsonUtility.FromJson<SocialMsg>(json);
                        if (c.playerId == 0) break;
                        m.from = c.playerId;
                        if (m.k == "pvp")
                        {
                            // úder v souboji: stejný strop poškození a dosah jako u monster
                            int cap = c.guard.DamageCap(lastLook.TryGetValue(c.playerId, out var lk) ? lk : null);
                            if (m.atk > cap) { if (Cheat(c, "PvP poškození " + m.atk + " nad strop " + cap)) break; m.atk = cap; }
                            var target = AvatarOf(m.to);
                            if (!HostGuard.Relaxed && target != null && c.avatar != null && Vector3.Distance(target.Pos, c.avatar.transform.position) > HostGuard.HitRange) { Cheat(c, "PvP zásah z příliš velké dálky", 0.5f); break; }
                        }
                        Social.HostHandle(m);
                        break;
                    }
                case "tlever":
                    {
                        var m = JsonUtility.FromJson<IdMsg>(json);
                        if (c.avatar == null || m.id < 0 || m.id >= Temple.LeverLocal.Length) break;
                        if (!HostGuard.Relaxed && Vector3.Distance(Temple.W(Temple.LeverLocal[m.id]), c.avatar.transform.position) > HostGuard.LeverRange) { Cheat(c, "páka z příliš velké dálky", 0.5f); break; }
                        Temple.HostPullLever(m.id, c.playerId);
                        break;
                    }
                case "hard":   // v0.28.0 (H1): žádost o vstup do dungeonu v dané obtížnosti
                    if (c.playerId != 0) Send(c, "hard", HardMode.HostHandle(JsonUtility.FromJson<HardMsg>(json)));
                    break;
                case "fx":
                    {
                        if (c.playerId == 0) break;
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
                    players.Add(new PlayerStateMsg { id = a.playerId, name = a.playerName, level = a.level, x = a.transform.position.x, y = a.transform.position.y, z = a.transform.position.z, rot = a.transform.eulerAngles.y, hp = a.hp, maxHp = a.maxHp, dead = a.dead, hidden = a.Hidden, buffs = a.buffs, look = lastLook.TryGetValue(a.playerId, out var lk) ? lk : null });
                }
            SendPlayersByDistance(players);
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
            if (full || mobs.Count > 0) SendMobsByInterest(mobs, full);
        }

        /// <summary>
        /// v0.27.0 (O5): stav hráčů podle vzdálenosti – blízcí (do 60 m) každý snímek sítě (0,1 s), do 150 m každý 3., dál každý 10.
        /// Seznam všech id jde vždy celý, takže klient nikoho nesmaže jen proto, že tentokrát nepřišel. Klient bez postavy dostane všechny.
        /// </summary>
        public const float NearPlayers = 60f, MidPlayers = 150f;
        public int LastPlayersSent, LastPlayersTotal;
        int playerTick;
        public static int PlayerEvery(float dist) => dist < NearPlayers ? 1 : dist < MidPlayers ? 3 : 10;
        void SendPlayersByDistance(List<PlayerStateMsg> players)
        {
            playerTick++;
            var ids = new int[players.Count];
            for (int i = 0; i < players.Count; i++) ids[i] = players[i].id;
            LastPlayersSent = 0; LastPlayersTotal = 0;
            var sub = new List<PlayerStateMsg>(players.Count);
            foreach (var c in conns)
            {
                if (c.closed || c.playerId == 0) continue;
                sub.Clear();
                bool all = c.avatar == null;
                Vector3 me = all ? Vector3.zero : c.avatar.transform.position;
                foreach (var s in players)
                {
                    if (s.id == c.playerId) continue;
                    LastPlayersTotal++;
                    int every = all ? 1 : PlayerEvery(Vector3.Distance(me, new Vector3(s.x, s.y, s.z)));
                    if (every > 1 && (playerTick + s.id) % every != 0) continue;
                    sub.Add(s);
                }
                LastPlayersSent += sub.Count;
                Send(c, "players", new PlayersMsg { list = sub.ToArray(), ids = ids });
            }
        }

        /// <summary>
        /// v0.15.0 (O9): každý klient dostane jen monstra do InterestRange od své postavy (dál je stejně nevidí – skryjí se od 180 m).
        /// Klient bez postavy (právě se připojuje) dostane všechno. Klient při úplném stavu maže jen chybějící monstra uvnitř dosahu.
        /// </summary>
        public const float InterestRange = 200f;
        public int LastMobsSent, LastMobsTotal;
        void SendMobsByInterest(List<MobNet> mobs, bool full)
        {
            LastMobsTotal = mobs.Count;
            int sent = 0;
            string all = null; int allRaw = 0;
            var part = new List<MobNet>(mobs.Count);
            foreach (var c in conns)
            {
                if (c.closed || c.playerId == 0) continue;
                if (c.avatar == null)
                {
                    if (all == null) { string raw = "mobs " + NetCodec.EncodeMobs(new MobsMsg { list = mobs.ToArray(), full = full }); allRaw = raw.Length; all = NetCodec.Pack(raw); }
                    WriteRaw(c, all, allRaw);
                    sent += mobs.Count;
                    continue;
                }
                Vector3 cp = c.avatar.transform.position;
                part.Clear();
                foreach (var mn in mobs)
                {
                    float dx = mn.x - cp.x, dz = mn.z - cp.z;
                    if (dx * dx + dz * dz <= InterestRange * InterestRange) part.Add(mn);
                }
                if (part.Count == 0 && !full) continue;
                string line = "mobs " + NetCodec.EncodeMobs(new MobsMsg { list = part.ToArray(), full = full });
                WriteRaw(c, NetCodec.Pack(line), line.Length);
                sent += part.Count;
            }
            LastMobsSent = sent;
            if (full) { LastFullTotal = mobs.Count; LastFullSent = sent; }
        }
        public int LastFullTotal, LastFullSent;

        readonly Dictionary<int, string> lastLook = new Dictionary<int, string>();
        readonly Dictionary<int, MobNet> mobSent = new Dictionary<int, MobNet>();
        float fullSnapT;

        /// <summary>v0.29.1: jméno a zpráva bez formátovacích značek – hráč by jinak mohl ostatním zvětšit nebo obarvit text v chatu.</summary>
        public static string Plain(string s) => string.IsNullOrEmpty(s) ? s : s.Replace('<', '‹').Replace('>', '›').Replace('\n', ' ');

        PlayerStateMsg StateOf(LocalPlayer p)
        {
            var t = p.transform;
            return new PlayerStateMsg
            {
                id = p.playerId, name = p.playerName, level = p.ch.data.level,
                x = t.position.x, y = t.position.y, z = t.position.z, rot = t.eulerAngles.y,
                hp = Mathf.RoundToInt(p.ch.hp), maxHp = p.ch.stats.maxHP, dead = p.IsDead,
                look = LocalPlayer.LookKey(p.ch.data.equipment, p.ch.data.job, p.ch.data.gender, p.ch.data.mounted, p.ch.data.horseLook),
                hidden = p.Hidden,
                buffs = p.BuffFxMask(),   // v0.16.0: aury buffů vidí i ostatní
                yb = p.ch.stats.yangBonus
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

        public void HostSendReward(int playerId, string mobId, float share = 1f, Vector3? at = null)
        {
            if (role != NetRole.Host) return;
            var msg = new RewardMsg { s = mobId, share = share };
            if (at.HasValue) { msg.hasPos = true; msg.x = at.Value.x; msg.y = at.Value.y; msg.z = at.Value.z; }
            foreach (var c in conns) if (c.playerId == playerId) Send(c, "reward", msg);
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
                    server = null;
                    hostLost = false;
                    if (!noResume && running && !string.IsNullOrEmpty(resumeToken) && w.local != null) BeginReconnect();
                    else Disconnected(kickMsg ?? Loc.T("Spojení se serverem bylo ukončeno."));
                    break;
                case "kick":
                    noResume = true;
                    if (kickMsg == null) kickMsg = JsonUtility.FromJson<StrMsg>(json).s;
                    break;
                case "__hostlost":
                    hostLost = true;
                    if (server != null) server.lastRecv = Time.realtimeSinceStartup + 40f;   // relay drží místnost 30 s
                    GameUI.I?.AddChat(Loc.T("Hostitel ztratil spojení, čekám na jeho návrat…"), new Color(1f, 0.7f, 0.3f));
                    break;
                case "__hostback":
                    hostLost = false;
                    GameUI.I?.AddChat(Loc.T("Hostitel je zpět."), new Color(0.6f, 1f, 0.6f));
                    break;
                case "welcome":
                    {
                        var m = JsonUtility.FromJson<WelcomeMsg>(json);
                        if (w.local != null) w.local.playerId = m.yourId;
                        resumeToken = m.token;
                        if (m.resumed)
                        {
                            // předměty na zemi pošle hostitel znovu (mezitím mohly zmizet)
                            foreach (var id in new List<int>(w.drops.Keys)) w.RemoveDrop(id, false);
                            status = Loc.T("Připojeno (spojení obnoveno)");
                            resumedCount++;
                            GameUI.I?.AddChat(Loc.T("Spojení obnoveno – vítej zpět."), new Color(0.6f, 1f, 0.6f));
                        }
                        else GameUI.I?.AddChat(Loc.T("Připojen k serveru jako hráč #") + m.yourId + ".", new Color(1f, 0.85f, 0.4f));
                        break;
                    }
                case "fix":
                    {
                        // hostitel nepřijal naši polohu (moc rychlý pohyb) – vrátit se na poslední platnou
                        var m = JsonUtility.FromJson<PosMsg>(json);
                        fixCount++;
                        if (w.local != null) w.local.TeleportTo(new Vector3(m.x, m.y, m.z), w.local.transform.eulerAngles.y);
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
                        if (m.ids != null && m.ids.Length > 0) { seen.Clear(); foreach (int id in m.ids) seen.Add(id); }   // v0.27.0 (O5)
                        foreach (var id in new List<int>(remotes.Keys))
                            if (!seen.Contains(id)) { if (remotes[id] != null) Destroy(remotes[id].gameObject); remotes.Remove(id); }
                        break;
                    }
                case "mobs":
                    {
                        var m = NetCodec.DecodeMobs(json);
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
                        // odebírat chybějící monstra jen podle úplného stavu (rozdílové zprávy obsahují jen změny);
                        // v0.15.0 (O9): hostitel posílá jen monstra v dosahu, takže mazat jen ta, která jsou zřetelně uvnitř dosahu
                        if (m.full)
                        {
                            Vector3 me = w.local != null ? w.local.transform.position : Vector3.zero;
                            float keep = (InterestRange - 15f) * (InterestRange - 15f);
                            foreach (var kv in new List<KeyValuePair<int, Monster>>(w.monsters))
                            {
                                if (seen.Contains(kv.Key) || kv.Value == null) continue;
                                var mp = kv.Value.transform.position;
                                if (w.local == null || (mp.x - me.x) * (mp.x - me.x) + (mp.z - me.z) * (mp.z - me.z) < keep) w.RemoveMonster(kv.Value);
                            }
                        }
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
                        if (def != null && w.local != null) w.local.OnKillReward(def, m.share > 0f ? m.share : 1f, m.hasPos ? new Vector3(m.x, m.y, m.z) : (Vector3?)null);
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
                case "mine":
                    Mine.ApplyState(JsonUtility.FromJson<MineStateMsg>(json));
                    break;
                case "hard":
                    HardMode.Receive(JsonUtility.FromJson<HardMsg>(json));
                    break;
                case "awake":
                    { var a = JsonUtility.FromJson<AwakenMsg>(json); Monster.AwakenFx(new Vector3(a.x, a.y, a.z)); }
                    break;
                case "dreset":
                    World.ApplyDungeonReset(JsonUtility.FromJson<DungeonResetMsg>(json).map);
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
            text = Plain(text);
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
        public void HostSendHard(HardMsg m) { if (role == NetRole.Host) Broadcast("hard", m); }
        public void ClientSendHard(HardMsg m) { if (role == NetRole.Client) Send(server, "hard", m); }
        public void HostSendMine(MineStateMsg m) { if (role == NetRole.Host) Broadcast("mine", m); }
        public void HostSendAwaken(Vector3 p) { if (role == NetRole.Host) Broadcast("awake", new AwakenMsg { x = p.x, y = p.y, z = p.z }); }
        public void HostSendDungeonReset(int map) { if (role == NetRole.Host) Broadcast("dreset", new DungeonResetMsg { map = map }); }
        public void HostSendHazard(HazardMsg m) { if (role == NetRole.Host) Broadcast("thz", m); }
        public void ClientSendLever(int i) { if (role == NetRole.Client) Send(server, "tlever", new IdMsg { id = i }); }
    }
}
