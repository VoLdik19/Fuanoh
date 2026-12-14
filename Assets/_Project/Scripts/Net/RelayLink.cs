using System;
using System.Collections.Concurrent;
using System.IO;
using System.Net.WebSockets;
using System.Text;
using System.Threading;

namespace M2
{
    /// <summary>
    /// WebSocket spojení na relay server (hra přes internet, v0.13.0). Jeden textový rámec = jeden řádek protokolu hry.
    /// Příjem i odesílání běží ve vlastních vláknech; OnLine / OnClose se volají z vlákna příjmu.
    /// </summary>
    public class RelayLink
    {
        readonly ClientWebSocket ws = new ClientWebSocket();
        readonly BlockingCollection<string> outq = new BlockingCollection<string>(new ConcurrentQueue<string>(), 20000);
        readonly CancellationTokenSource cts = new CancellationTokenSource();
        public Action<string> OnLine;
        public Action<RelayLink> OnClose;
        public volatile bool closed;
        public int closeCode;          // kód zavření od relay (4404 = místnost neexistuje…), 0 = přerušeno
        public string closeReason = "";

        /// <summary>Připojí se (blokuje max. timeoutMs). Při chybě vrátí null a popis v error.</summary>
        public static RelayLink Connect(string url, int timeoutMs, out string error)
        {
            error = null;
            var l = new RelayLink();
            try
            {
                l.ws.Options.KeepAliveInterval = TimeSpan.FromSeconds(15);
                var t = l.ws.ConnectAsync(new Uri(url), l.cts.Token);
                if (!t.Wait(timeoutMs)) { l.cts.Cancel(); error = Loc.T("relay neodpovídá"); return null; }
                if (l.ws.State != WebSocketState.Open) { error = Loc.T("relay odmítl spojení"); return null; }
            }
            catch (Exception e) { error = Inner(e).Message; return null; }
            return l;
        }

        public void Start()
        {
            new Thread(RecvLoop) { IsBackground = true, Name = "M2 relay read" }.Start();
            new Thread(SendLoop) { IsBackground = true, Name = "M2 relay write" }.Start();
        }

        public void Send(string line)
        {
            if (closed) return;
            if (!outq.TryAdd(line)) Close();   // fronta přetekla = spojení je mrtvé
        }

        void RecvLoop()
        {
            var buf = new byte[16384];
            var acc = new MemoryStream();
            try
            {
                while (!closed)
                {
                    var r = ws.ReceiveAsync(new ArraySegment<byte>(buf), cts.Token).Result;
                    if (r.MessageType == WebSocketMessageType.Close)
                    {
                        closeCode = ws.CloseStatus.HasValue ? (int)ws.CloseStatus.Value : 0;
                        closeReason = ws.CloseStatusDescription ?? "";
                        break;
                    }
                    acc.Write(buf, 0, r.Count);
                    if (acc.Length > 16 << 20) break;   // ochrana: rámec větší než 16 MB (úplný stav monster má i přes 64 kB)
                    if (!r.EndOfMessage) continue;
                    string s = Encoding.UTF8.GetString(acc.GetBuffer(), 0, (int)acc.Length);
                    acc.SetLength(0);
                    OnLine?.Invoke(s);
                }
            }
            catch (Exception e) { if (closeReason == "") closeReason = Inner(e).Message; }
            Close();
        }

        void SendLoop()
        {
            try
            {
                foreach (var s in outq.GetConsumingEnumerable(cts.Token))
                {
                    var b = Encoding.UTF8.GetBytes(s);
                    ws.SendAsync(new ArraySegment<byte>(b), WebSocketMessageType.Text, true, cts.Token).Wait();
                }
            }
            catch { }
            Close();
        }

        public void Close()
        {
            lock (outq)
            {
                if (closed) return;
                closed = true;
            }
            try { cts.Cancel(); } catch { }
            try { ws.Abort(); } catch { }
            try { ws.Dispose(); } catch { }
            OnClose?.Invoke(this);
        }

        /// <summary>Srozumitelný popis kódu zavření od relay.</summary>
        public string CloseText()
        {
            switch (closeCode)
            {
                case 4401: return Loc.T("Hostitel tě odpojil.");
                case 4403: return Loc.T("Relay odmítl převzetí místnosti.");
                case 4404: return Loc.T("Místnost s tímto kódem neexistuje.");
                case 4409: return Loc.T("Hostitel má jinou verzi hry.");
                case 4410: return Loc.T("Hostitel místnost opustil.");
                case 4413: return Loc.T("Příliš velká zpráva.");
                case 4429: return Loc.T("Relay je plný nebo bylo moc pokusů, zkus to za chvíli.");
                case 4508: return Loc.T("Spojení bylo zahlcené.");
                default: return Loc.T("Spojení s relay serverem bylo přerušeno.");
            }
        }

        static Exception Inner(Exception e)
        {
            while (e is AggregateException a && a.InnerException != null) e = a.InnerException;
            while (e.InnerException != null && e is WebSocketException) e = e.InnerException;
            return e;
        }

        /// <summary>Doplní schéma a cestu: "relay.cz" → "wss://relay.cz", http(s) → ws(s).</summary>
        public static string BaseUrl(string url)
        {
            url = (url ?? "").Trim().TrimEnd('/');
            if (url.StartsWith("https://")) url = "wss://" + url.Substring(8);
            else if (url.StartsWith("http://")) url = "ws://" + url.Substring(7);
            else if (!url.StartsWith("ws://") && !url.StartsWith("wss://")) url = "wss://" + url;
            return url;
        }
    }
}
