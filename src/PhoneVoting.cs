// Voting from phones: the QR code and the small web server phones talk to.

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;

namespace JackboxPartyLauncher
{
    // =====================================================================
    // Launcher
    // =====================================================================
    // ---- QR codes (byte mode, low error correction, versions 1 to 10): enough for the voting address
    static class Qr
    {
        static readonly int[] EccPerBlock = { -1, 7, 10, 15, 20, 26, 18, 20, 24, 30, 18 };
        static readonly int[] Blocks = { -1, 1, 1, 1, 1, 1, 2, 2, 2, 2, 4 };
        static int RawModules(int ver)
        {
            int r = (16 * ver + 128) * ver + 64;
            if (ver >= 2) { int na = ver / 7 + 2; r -= (25 * na - 10) * na - 55; if (ver >= 7) r -= 36; }
            return r;
        }
        static int DataCodewords(int ver) { return RawModules(ver) / 8 - EccPerBlock[ver] * Blocks[ver]; }
        static int Mul(int x, int y) { int z = 0; for (int i = 7; i >= 0; i--) { z = (z << 1) ^ ((z >> 7) * 0x11D); z ^= ((y >> i) & 1) * x; } return z & 0xFF; }
        static byte[] Divisor(int deg)
        {
            var r = new byte[deg]; r[deg - 1] = 1; int root = 1;
            for (int i = 0; i < deg; i++)
            {
                for (int j = 0; j < deg; j++) { r[j] = (byte)Mul(r[j], root); if (j + 1 < deg) r[j] ^= r[j + 1]; }
                root = Mul(root, 0x02);
            }
            return r;
        }
        static byte[] Remainder(byte[] data, byte[] div)
        {
            var r = new byte[div.Length];
            foreach (byte b in data)
            {
                int f = b ^ r[0];
                Array.Copy(r, 1, r, 0, r.Length - 1); r[r.Length - 1] = 0;
                for (int i = 0; i < r.Length; i++) r[i] ^= (byte)Mul(div[i], f);
            }
            return r;
        }
        // the modules, [y, x], true = dark (no quiet zone); null if the text is too long
        public static bool[,] Encode(string text)
        {
            var bytes = Encoding.UTF8.GetBytes(text);
            int ver = 1;
            for (; ver <= 10; ver++) if (4 + (ver < 10 ? 8 : 16) + bytes.Length * 8 <= DataCodewords(ver) * 8) break;
            if (ver > 10) return null;
            // data bits
            var bits = new List<bool>();
            Action<int, int> put = (v, n) => { for (int i = n - 1; i >= 0; i--) bits.Add(((v >> i) & 1) != 0); };
            put(4, 4); put(bytes.Length, ver < 10 ? 8 : 16);
            foreach (var b in bytes) put(b, 8);
            int cap = DataCodewords(ver) * 8;
            put(0, Math.Min(4, cap - bits.Count));
            put(0, (8 - bits.Count % 8) % 8);
            for (int pad = 0xEC; bits.Count < cap; pad ^= 0xEC ^ 0x11) put(pad, 8);
            var data = new byte[bits.Count / 8];
            for (int i = 0; i < bits.Count; i++) if (bits[i]) data[i >> 3] |= (byte)(1 << (7 - (i & 7)));
            // error correction, split into blocks and woven together
            int nb = Blocks[ver], ecl = EccPerBlock[ver], raw = RawModules(ver) / 8;
            int numShort = nb - raw % nb, shortLen = raw / nb;
            var div = Divisor(ecl);
            var blocks = new List<byte[]>();
            for (int i = 0, k = 0; i < nb; i++)
            {
                int dl = shortLen - ecl + (i < numShort ? 0 : 1);
                var dat = new byte[dl]; Array.Copy(data, k, dat, 0, dl); k += dl;
                var ecc = Remainder(dat, div);
                var blk = new byte[shortLen + 1];
                Array.Copy(dat, blk, dl);
                if (i < numShort) { Array.Copy(ecc, 0, blk, dl + 1, ecl); } // a gap where long blocks have one more byte
                else Array.Copy(ecc, 0, blk, dl, ecl);
                blocks.Add(blk);
            }
            var all = new List<byte>();
            for (int i = 0; i < shortLen + 1; i++)
                for (int j = 0; j < nb; j++)
                    if (i != shortLen - ecl || j >= numShort) all.Add(blocks[j][i]);
            // the grid
            int size = ver * 4 + 17;
            var m = new bool[size, size]; var fn = new bool[size, size];
            Action<int, int, bool> set = (x, y, d) => { m[y, x] = d; fn[y, x] = true; };
            for (int i = 0; i < size; i++) { set(6, i, i % 2 == 0); set(i, 6, i % 2 == 0); }
            Action<int, int> finder = (cx, cy) =>
            {
                for (int dy = -4; dy <= 4; dy++) for (int dx = -4; dx <= 4; dx++)
                {
                    int d = Math.Max(Math.Abs(dx), Math.Abs(dy)), x = cx + dx, y = cy + dy;
                    if (x >= 0 && x < size && y >= 0 && y < size) set(x, y, d != 2 && d != 4);
                }
            };
            finder(3, 3); finder(size - 4, 3); finder(3, size - 4);
            if (ver > 1)
            {
                int na = ver / 7 + 2, step = (ver * 4 + na * 2 + 1) / (na * 2 - 2) * 2;
                var pos = new int[na]; pos[0] = 6;
                for (int i = na - 1, p = size - 7; i >= 1; i--, p -= step) pos[i] = p;
                for (int i = 0; i < na; i++) for (int j = 0; j < na; j++)
                {
                    if (i == 0 && j == 0 || i == 0 && j == na - 1 || i == na - 1 && j == 0) continue;
                    for (int dy = -2; dy <= 2; dy++) for (int dx = -2; dx <= 2; dx++) set(pos[i] + dx, pos[j] + dy, Math.Max(Math.Abs(dx), Math.Abs(dy)) != 1);
                }
            }
            Action<int> format = mask =>
            {
                int d = (1 << 3) | mask, rem = d; // low error correction = 01
                for (int i = 0; i < 10; i++) rem = (rem << 1) ^ ((rem >> 9) * 0x537);
                int b = ((d << 10) | rem) ^ 0x5412;
                Func<int, bool> bit = i => ((b >> i) & 1) != 0;
                for (int i = 0; i <= 5; i++) set(8, i, bit(i));
                set(8, 7, bit(6)); set(8, 8, bit(7)); set(7, 8, bit(8));
                for (int i = 9; i < 15; i++) set(14 - i, 8, bit(i));
                for (int i = 0; i < 8; i++) set(size - 1 - i, 8, bit(i));
                for (int i = 8; i < 15; i++) set(8, size - 15 + i, bit(i));
                set(8, size - 8, true);
            };
            format(0);
            if (ver >= 7)
            {
                int rem = ver; for (int i = 0; i < 12; i++) rem = (rem << 1) ^ ((rem >> 11) * 0x1F25);
                int b = (ver << 12) | rem;
                for (int i = 0; i < 18; i++) { bool bt = ((b >> i) & 1) != 0; int a = size - 11 + i % 3, c = i / 3; set(a, c, bt); set(c, a, bt); }
            }
            // the data, in the zigzag
            int bi = 0;
            for (int right = size - 1; right >= 1; right -= 2)
            {
                if (right == 6) right = 5;
                for (int v = 0; v < size; v++)
                    for (int j = 0; j < 2; j++)
                    {
                        int x = right - j; bool up = ((right + 1) & 2) == 0; int y = up ? size - 1 - v : v;
                        if (!fn[y, x] && bi < all.Count * 8) { m[y, x] = ((all[bi >> 3] >> (7 - (bi & 7))) & 1) != 0; bi++; }
                    }
            }
            // the mask that reads best
            Func<int, int, int, bool> masked = (k, x, y) =>
            {
                switch (k)
                {
                    case 0: return (x + y) % 2 == 0; case 1: return y % 2 == 0; case 2: return x % 3 == 0; case 3: return (x + y) % 3 == 0;
                    case 4: return (x / 3 + y / 2) % 2 == 0; case 5: return x * y % 2 + x * y % 3 == 0;
                    case 6: return (x * y % 2 + x * y % 3) % 2 == 0; default: return ((x + y) % 2 + x * y % 3) % 2 == 0;
                }
            };
            int best = 0, bestScore = int.MaxValue;
            for (int k = 0; k < 8; k++)
            {
                var t = (bool[,])m.Clone();
                for (int y = 0; y < size; y++) for (int x = 0; x < size; x++) if (!fn[y, x] && masked(k, x, y)) t[y, x] = !t[y, x];
                int sc = 0, dark = 0;
                for (int y = 0; y < size; y++)
                {
                    int runX = 1, runY = 1;
                    for (int x = 0; x < size; x++)
                    {
                        if (t[y, x]) dark++;
                        if (x > 0) { if (t[y, x] == t[y, x - 1]) { runX++; if (runX == 5) sc += 3; else if (runX > 5) sc++; } else runX = 1; }
                        if (x > 0) { if (t[x, y] == t[x - 1, y]) { runY++; if (runY == 5) sc += 3; else if (runY > 5) sc++; } else runY = 1; }
                        if (x > 0 && y > 0 && t[y, x] == t[y, x - 1] && t[y, x] == t[y - 1, x] && t[y, x] == t[y - 1, x - 1]) sc += 3;
                    }
                }
                sc += Math.Abs(dark * 20 - size * size * 10) / (size * size) * 10;
                if (sc < bestScore) { bestScore = sc; best = k; }
            }
            for (int y = 0; y < size; y++) for (int x = 0; x < size; x++) if (!fn[y, x] && masked(best, x, y)) m[y, x] = !m[y, x];
            format(best);
            return m;
        }
        // a black on white picture with a quiet border, one pixel per module (draw it scaled up, nearest neighbor)
        public static Bitmap Picture(string text)
        {
            var m = Encode(text); if (m == null) return null;
            int n = m.GetLength(0), q = 4;
            var b = new Bitmap(n + q * 2, n + q * 2, PixelFormat.Format32bppPArgb);
            for (int y = 0; y < b.Height; y++) for (int x = 0; x < b.Width; x++)
            {
                int mx = x - q, my = y - q;
                bool d = mx >= 0 && my >= 0 && mx < n && my < n && m[my, mx];
                b.SetPixel(x, y, d ? Color.Black : Color.White);
            }
            return b;
        }
    }

    // ---- the phones' side of voting: a tiny web server on this PC, reachable from the same Wi-Fi.
    // Phones open http://<this PC>:<port>. They vote on the choices, and any phone can browse every game
    // (search, packs or games, categories) and suggest one, which joins everyone's choices right away.
    sealed class PollServer : IDisposable
    {
        // the phone page in the launcher's theme: every color in it is a Party color, so each goes through C.T. Made on
        // the window's thread whenever the theme changes (C.T is not safe to call from the server's thread)
        static volatile string themedPage, themedRemote;
        public static void Retheme() { themedPage = Themed(Page); themedRemote = Themed(RemotePage); }
        // the phone pages in the launcher's theme: its colors, its header decoration, its corner roundness
        // phone fonts (v1.3): Nunito for everything (rounded and easy to read, made for screens), and the theme's own
        // heading font where it has one the launcher carries. Supria, the launcher's body font, is a trial cut and stays
        // in the launcher. The second value: how big the font is drawn next to Nunito, so headings keep their size.
        static readonly Dictionary<string, string[]> HeadFiles = new Dictionary<string, string[]>
        {
            { "Press Start 2P", new[] { "head_PressStart2P-Regular.ttf", "64%" } }, { "Monocraft", new[] { "head_Monocraft-Black.ttf", "84%" } },
            { "Bebas Neue", new[] { "head_BebasNeue-Regular.ttf", "118%" } }, { "Share Tech Mono", new[] { "head_ShareTechMono-Regular.ttf", "96%" } },
            { "Midnight Deco", new[] { "head_MidnightDeco-Bold.ttf", "100%" } }, { "Schoolbell", new[] { "head_Schoolbell-Regular.ttf", "110%" } },
            { "Boxguy Inter", new[] { "head_Inter-ExtraBold.ttf", "94%" } },
        };
        static string[] HeadFile(C.Theme t)
        {
            if (t == null || t.HeadFont == null) return null;
            foreach (var n in t.HeadFont.Split('|')) { string[] f; if (HeadFiles.TryGetValue(n.Trim(), out f)) return f; }
            return null;
        }
        static readonly Dictionary<string, byte[]> fontBytes = new Dictionary<string, byte[]>();
        static byte[] FontRes(string name)
        {
            lock (fontBytes)
            {
                byte[] b; if (fontBytes.TryGetValue(name, out b)) return b;
                try { using (var rs = System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream(name)) if (rs != null) using (var ms = new MemoryStream()) { rs.CopyTo(ms); b = ms.ToArray(); } } catch { }
                fontBytes[name] = b; return b;
            }
        }

        static string Themed(string page)
        {
            string p = System.Text.RegularExpressions.Regex.Replace(page, "#([0-9a-fA-F]{6})\\b", m =>
            {
                int v = Convert.ToInt32(m.Groups[1].Value, 16);
                var c = C.T(Color.FromArgb((v >> 16) & 255, (v >> 8) & 255, v & 255));
                return "#" + c.R.ToString("x2") + c.G.ToString("x2") + c.B.ToString("x2");
            });
            if (C.Cur.Mono) p = System.Text.RegularExpressions.Regex.Replace(p, "#([0-9a-fA-F])([0-9a-fA-F])([0-9a-fA-F])\\b", m =>
            {
                Func<int, int> d2 = k => Convert.ToInt32(m.Groups[k].Value + m.Groups[k].Value, 16);
                var c = C.T(Color.FromArgb(d2(1), d2(2), d2(3)));
                return "#" + c.R.ToString("x2") + c.G.ToString("x2") + c.B.ToString("x2");
            });
            p = System.Text.RegularExpressions.Regex.Replace(p, "rgba\\((\\d+),(\\d+),(\\d+),", m =>
            {
                var c = C.T(Color.FromArgb(int.Parse(m.Groups[1].Value), int.Parse(m.Groups[2].Value), int.Parse(m.Groups[3].Value)));
                return "rgba(" + c.R + "," + c.G + "," + c.B + ",";
            });
            var t = C.Cur;
            string cls = "d" + t.Decor + (t.PlainTitle ? " pt" : "") + (t.NoGlow ? " ng" : "");
            string extra = t.Round < 0.99f ? "*{border-radius:" + (int)Math.Round(16 * t.Round) + "px!important}" : "";
            if (t.Decor == 3 && t.Bulbs != null)
            {
                // the theme's bulb colors in order: one layer per color, each shifted along by one bulb
                int n = t.Bulbs.Length; var parts = new List<string>();
                for (int k = 0; k < n; k++) { var c = t.Bulbs[k]; parts.Add("radial-gradient(circle,rgb(" + c.R + "," + c.G + "," + c.B + ") 3px,transparent 3.5px) " + (16 * k) + "px 50%/" + (16 * n) + "px 12px repeat-x"); }
                extra += "body.d3 .bulbs{background:" + string.Join(",", parts) + "}";
            }
            // the theme's heading lettering on the phone too (size-adjust evens out how big each font draws)
            var hf = HeadFile(t);
            if (hf != null) extra += "@font-face{font-family:H;src:url(/f/head.ttf?t=" + Uri.EscapeDataString(t.Name) + ");font-weight:100 1000;size-adjust:" + hf[1] + ";font-display:swap}:root{--h:H,var(--b)}";
            p = p.Replace("</style></head><body>", extra + "</style></head><body class='" + cls + "'>");
            return p;
        }
        public sealed class CatGame { public string Name, Line, Desc, Players; public int Pack, Minutes; public string[] Tags; public bool Fits; }
        public readonly object Sync = new object();
        public int Phase;              // 0 voting, 1 result shown, 2 closed
        public int Round;              // goes up when the choices start over (phones rebuild their list)
        public List<CatGame> Cat = new List<CatGame>(); public string[] CatPacks = new string[0]; public string CatJson = "{}"; public int CatVer;
        public byte[][] GameThumbs = new byte[0][], PackThumbs = new byte[0][]; // filled in a few at a time by the launcher
        public List<int> Choices = new List<int>();          // catalog index of each choice, in order
        public List<string> SuggestedBy = new List<string>(); // per choice: the phone that suggested it (null: the launcher's pick)
        public readonly Dictionary<string, int> Votes = new Dictionary<string, int>(); // phone id -> choice
        public readonly HashSet<string> Seen = new HashSet<string>(); // phones that opened the page
        // v1.3: each phone has a name (like in Jackbox games), one veto per round, and the host can remove a phone
        public readonly Dictionary<string, string> Names = new Dictionary<string, string>();   // phone id -> name
        public readonly Dictionary<string, long> LastPoll = new Dictionary<string, long>();    // phone id -> last time it asked (ticks)
        public readonly Dictionary<string, int> Vetoes = new Dictionary<string, int>();        // phone id -> vetoed choice
        public readonly HashSet<string> Removed = new HashSet<string>();                       // phones the host removed
        // phones that are on the page now (asked in the last 8 seconds), with a name, oldest first; under the lock
        public List<KeyValuePair<string, string>> Active()
        {
            long cut = DateTime.UtcNow.Ticks - TimeSpan.FromSeconds(8).Ticks;
            return Names.Where(kv => !Removed.Contains(kv.Key) && LastPoll.ContainsKey(kv.Key) && LastPoll[kv.Key] > cut).ToList();
        }
        public void RemovePhone(string id)
        {
            lock (Sync) { if (id == null) return; Removed.Add(id); Votes.Remove(id); Vetoes.Remove(id); Version++; }
        }
        public bool Vetoed(int choice) { return Vetoes.ContainsValue(choice); }
        // ---- phone remote (v1.3): a phone that typed the 4-digit code sends button presses, which the launcher
        // reads each frame (RemoteTake) and treats like a controller's. Only while the setting is on.
        public volatile bool RemoteOn; public string RemoteCode = new Random().Next(1000, 10000).ToString();
        readonly HashSet<string> remotePaired = new HashSet<string>();
        readonly Queue<string> remoteKeys = new Queue<string>();
        public string RemoteTake() { lock (Sync) return remoteKeys.Count > 0 ? remoteKeys.Dequeue() : null; }
        // what the remote's Games and Queue tabs show (v1.3): the queue and the music, kept up to date by the launcher
        public string RemoteState = "{}";
        // the remote's direct commands: play or queue a game of the catalog, move, remove or play a queued one, clear the
        // queue, the music level, next track, music on or off
        static readonly System.Text.RegularExpressions.Regex RemoteCmd = new System.Text.RegularExpressions.Regex(@"^((g|a|qu|qd|qx|qp|vol):\d{1,4}|qc|mn|mt)$");
        static readonly HashSet<string> RemoteKeyNames = new HashSet<string> { "up", "down", "left", "right", "a", "b", "x", "y", "lb", "rb", "start", "sel", "packs", "games", "help", "recap" };
        public int Winner = -1; public int[] Tied = new int[0];
        public int Version;            // anything a phone did (the launcher redraws when it changes)
        public int MaxChoices = 8;
        public string Url, Error;
        TcpListener listener; System.Threading.Thread th; volatile bool stop;

        public bool Start()
        {
            var ip = LanAddress();
            if (ip == null) { Error = "This PC does not seem to be on a network. Connect it to Wi-Fi or a cable."; return false; }
            foreach (int port in new[] { 80, 8737, 8738, 8739, 8080, 8081, 0 }) // 80 first: the address needs no :port then
            {
                try
                {
                    listener = new TcpListener(IPAddress.Any, port);
                    listener.Start();
                    int real = ((IPEndPoint)listener.LocalEndpoint).Port;
                    Url = "http://" + ip + (real == 80 ? "" : ":" + real);
                    th = new System.Threading.Thread(Loop) { IsBackground = true, Name = "vote server" };
                    th.Start();
                    Paths.Trace("voting page at " + Url);
                    return true;
                }
                catch (Exception ex) { try { if (listener != null) listener.Stop(); } catch { } listener = null; Error = "Could not open the voting page (" + ex.GetType().Name + ")."; }
            }
            return false;
        }
        // this PC's address on the home network (the one with a gateway: Wi-Fi or a cable, not virtual adapters)
        static string LanAddress()
        {
            string fallback = null;
            try
            {
                foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != OperationalStatus.Up || ni.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                    var props = ni.GetIPProperties();
                    bool gw = props.GatewayAddresses.Any(g => g.Address != null && g.Address.AddressFamily == AddressFamily.InterNetwork && !g.Address.Equals(IPAddress.Any));
                    foreach (var ua in props.UnicastAddresses)
                    {
                        if (ua.Address.AddressFamily != AddressFamily.InterNetwork) continue;
                        var s = ua.Address.ToString();
                        if (s.StartsWith("169.254.") || s.StartsWith("127.")) continue;
                        if (gw) return s;
                        if (fallback == null) fallback = s;
                    }
                }
            }
            catch { }
            return fallback;
        }
        void Loop()
        {
            while (!stop)
            {
                TcpClient c;
                try { c = listener.AcceptTcpClient(); } catch { if (stop) return; System.Threading.Thread.Sleep(50); continue; }
                System.Threading.ThreadPool.QueueUserWorkItem(_ => Serve(c));
            }
        }
        void Serve(TcpClient c)
        {
            try
            {
                using (c)
                {
                    c.ReceiveTimeout = 4000; c.SendTimeout = 4000;
                    var st = c.GetStream();
                    var buf = new byte[4096]; int n = 0;
                    while (n < buf.Length)
                    {
                        int r = st.Read(buf, n, buf.Length - n); if (r <= 0) break; n += r;
                        if (Encoding.ASCII.GetString(buf, 0, n).Contains("\r\n\r\n")) break;
                    }
                    var head = Encoding.ASCII.GetString(buf, 0, n);
                    var first = head.Split('\n')[0].Trim().Split(' ');
                    if (first.Length < 2) return;
                    string path = first[1], query = "";
                    int qi = path.IndexOf('?'); if (qi >= 0) { query = path.Substring(qi + 1); path = path.Substring(0, qi); }
                    var q = new Dictionary<string, string>();
                    foreach (var kv in query.Split('&')) { int e = kv.IndexOf('='); if (e > 0) q[kv.Substring(0, e)] = Uri.UnescapeDataString(kv.Substring(e + 1)); }
                    string id; q.TryGetValue("id", out id); if (id != null && id.Length > 64) id = id.Substring(0, 64);
                    Func<string, int> num = k => { string v; int x; return q.TryGetValue(k, out v) && int.TryParse(v, out x) ? x : -1; };
                    bool gone; lock (Sync) gone = id != null && Removed.Contains(id);
                    if (gone && path != "/" && path != "/index.html" && path != "/s") { Send(st, "application/json", Encoding.UTF8.GetBytes("{\"ok\":0,\"why\":\"The host removed this phone.\"}")); return; }
                    if (path == "/" || path == "/index.html") Send(st, "text/html; charset=utf-8", Encoding.UTF8.GetBytes(themedPage ?? Page));
                    else if (path == "/s") Send(st, "application/json", Encoding.UTF8.GetBytes(State(id)));
                    else if (path == "/l") { string j; lock (Sync) j = CatJson; Send(st, "application/json", Encoding.UTF8.GetBytes(j)); }
                    else if (path == "/v")
                    {
                        int ch = num("c");
                        string why = null;
                        lock (Sync)
                        {
                            if (Phase == 0 && id != null && ch >= 0 && ch < Choices.Count)
                            {
                                if (Vetoed(ch)) why = "That game was vetoed this round.";
                                else { Votes[id] = ch; Version++; }
                            }
                        }
                        Send(st, "application/json", Encoding.UTF8.GetBytes(why == null ? "{\"ok\":1}" : "{\"ok\":0,\"why\":" + J(why) + "}"));
                    }
                    else if (path == "/n")
                    {
                        // a name, like the one typed when joining a Jackbox game: up to 12 letters, no control characters
                        string nm; q.TryGetValue("name", out nm);
                        nm = new string((nm ?? "").Where(ch => ch >= 32 && ch != '<' && ch != '>').ToArray()).Trim();
                        if (nm.Length > 12) nm = nm.Substring(0, 12).Trim();
                        if (id == null || nm.Length == 0) Send(st, "application/json", Encoding.UTF8.GetBytes("{\"ok\":0,\"why\":\"Type a name first.\"}"));
                        else
                        {
                            bool taken;
                            lock (Sync)
                            {
                                taken = Active().Any(kv => kv.Key != id && string.Equals(kv.Value, nm, StringComparison.OrdinalIgnoreCase));
                                if (!taken) { Names[id] = nm; Version++; }
                            }
                            Send(st, "application/json", Encoding.UTF8.GetBytes(taken ? "{\"ok\":0,\"why\":\"Someone here already has that name.\"}" : "{\"ok\":1}"));
                        }
                    }
                    else if (path == "/f/body.woff2" || path == "/f/head.ttf")
                    {
                        var hf = path == "/f/head.ttf" ? HeadFile(C.Cur) : null;
                        var fb = path == "/f/body.woff2" ? FontRes("phone_Nunito.woff2") : hf != null ? FontRes(hf[0]) : null;
                        if (fb != null) Send(st, path.EndsWith("woff2") ? "font/woff2" : "font/ttf", fb, "200 OK", true);
                        else Send(st, "text/plain", Encoding.UTF8.GetBytes("no font"), "404 Not Found");
                    }
                    else if (path == "/r") Send(st, "text/html; charset=utf-8", Encoding.UTF8.GetBytes(themedRemote ?? RemotePage));
                    else if (path == "/rp")
                    {
                        string code; q.TryGetValue("code", out code); bool ok;
                        lock (Sync) { ok = RemoteOn && id != null && code == RemoteCode; if (ok) remotePaired.Add(id); }
                        Send(st, "application/json", Encoding.UTF8.GetBytes(ok ? "{\"ok\":1}" : RemoteOn ? "{\"ok\":0,\"why\":\"That code is not right. Check Settings, General.\"}" : "{\"ok\":0,\"why\":\"Phone remote is off in the launcher.\"}"));
                    }
                    else if (path == "/rs")
                    {
                        string j; lock (Sync) j = RemoteOn && id != null && remotePaired.Contains(id) ? RemoteState : null;
                        Send(st, "application/json", Encoding.UTF8.GetBytes(j ?? "{\"ok\":0,\"why\":\"Type the code again.\"}"));
                    }
                    else if (path == "/rk")
                    {
                        string k; q.TryGetValue("k", out k); bool ok;
                        // search words typed on the phone arrive as q:words (letters, numbers and spaces, up to 40)
                        if (k != null && k.StartsWith("q:")) { var w = new string(k.Substring(2).Where(ch => char.IsLetterOrDigit(ch) || ch == ' ' || ch == '\'' || ch == '-').Take(40).ToArray()); k = "q:" + w; }
                        lock (Sync) { ok = RemoteOn && id != null && remotePaired.Contains(id) && k != null && (RemoteKeyNames.Contains(k) || k.StartsWith("q:") || RemoteCmd.IsMatch(k)); if (ok && remoteKeys.Count < 8) remoteKeys.Enqueue(k); }
                        Send(st, "application/json", Encoding.UTF8.GetBytes(ok ? "{\"ok\":1}" : "{\"ok\":0,\"why\":\"Type the code again.\"}"));
                    }
                    else if (path == "/x") Send(st, "application/json", Encoding.UTF8.GetBytes(Veto(id, num("c"))));
                    else if (path == "/a") Send(st, "application/json", Encoding.UTF8.GetBytes(Suggest(id, num("g"))));
                    else if (path == "/i" || path == "/g" || path == "/k")
                    {
                        int ni = num("n"); byte[] pic = null;
                        lock (Sync)
                        {
                            if (path == "/i" && ni >= 0 && ni < Choices.Count) ni = Choices[ni];
                            else if (path == "/i") ni = -1;
                            var arr = path == "/k" ? PackThumbs : GameThumbs;
                            if (ni >= 0 && ni < arr.Length) pic = arr[ni];
                        }
                        if (pic != null) Send(st, pic.Length > 3 && pic[0] == 0x89 ? "image/png" : "image/jpeg", pic, "200 OK", true);
                        else Send(st, "text/plain", new byte[0], "404 Not Found"); // not made yet: the page asks again in a moment
                    }
                    else Send(st, "text/plain", Encoding.ASCII.GetBytes("not here"), "404 Not Found");
                }
            }
            catch { }
        }
        // A phone suggests a game: it joins the choices. Suggesting is not voting: everyone, the suggester included,
        // votes separately for any game on the list. One live suggestion per phone: suggesting again swaps the old
        // one out if nobody has voted for it yet.
        string Suggest(string id, int g)
        {
            lock (Sync)
            {
                if (id == null || g < 0 || g >= Cat.Count) return "{\"ok\":0,\"why\":\"That game is not here.\"}";
                if (Phase != 0) return "{\"ok\":0,\"why\":\"Voting is over for now.\"}";
                int at = Choices.IndexOf(g);
                if (at >= 0) return "{\"ok\":1,\"c\":" + at + ",\"was\":1}";
                Func<int, int> others = ci => Votes.Count(kv => kv.Value == ci && kv.Key != id);
                int mine = SuggestedBy.IndexOf(id);
                int slot = -1;
                if (mine >= 0 && others(mine) == 0) slot = mine;                       // swap my own earlier idea
                else if (Choices.Count < MaxChoices) { Choices.Add(g); SuggestedBy.Add(id); slot = Choices.Count - 1; }
                else return "{\"ok\":0,\"why\":\"The list is full. Vote for one of the games on it.\"}";
                if (mine >= 0 && mine != slot) SuggestedBy[mine] = null; // my older idea stays (others voted for it) but is not mine to swap any more
                Choices[slot] = g; SuggestedBy[slot] = id;
                // a swapped-out idea had no votes from others (checked above); a vote of my own on it is dropped
                foreach (var k in Votes.Where(kv => kv.Value == slot).Select(kv => kv.Key).ToList()) Votes.Remove(k);
                foreach (var k in Vetoes.Where(kv => kv.Value == slot).Select(kv => kv.Key).ToList()) Vetoes.Remove(k); // a new game in that place starts clean
                Version++;
                return "{\"ok\":1,\"c\":" + slot + "}";
            }
        }
        // One veto per phone per round: the vetoed game cannot win and its votes are dropped (those players vote again).
        // Tapping your veto again takes it back. Your own suggestion cannot be vetoed by you (just change it).
        string Veto(string id, int c)
        {
            lock (Sync)
            {
                if (id == null || c < 0 || c >= Choices.Count) return "{\"ok\":0,\"why\":\"That game is not on the list.\"}";
                if (Phase != 0) return "{\"ok\":0,\"why\":\"Voting is over for now.\"}";
                int mine;
                if (Vetoes.TryGetValue(id, out mine))
                {
                    if (mine == c) { Vetoes.Remove(id); Version++; return "{\"ok\":1,\"off\":1}"; }
                    return "{\"ok\":0,\"why\":\"You already used your veto this round. Tap it again to take it back.\"}";
                }
                if (c < SuggestedBy.Count && SuggestedBy[c] == id) return "{\"ok\":0,\"why\":\"That is your own idea. Change your suggestion instead.\"}";
                Vetoes[id] = c;
                foreach (var k in Votes.Where(kv => kv.Value == c).Select(kv => kv.Key).ToList()) Votes.Remove(k);
                Version++;
                return "{\"ok\":1}";
            }
        }
        static void Send(Stream st, string type, byte[] body, string status = "200 OK", bool cache = false)
        {
            var h = Encoding.ASCII.GetBytes("HTTP/1.1 " + status + "\r\nContent-Type: " + type + "\r\nContent-Length: " + body.Length + "\r\nCache-Control: " + (cache ? "max-age=600" : "no-store") + "\r\nConnection: close\r\n\r\n");
            st.Write(h, 0, h.Length); st.Write(body, 0, body.Length); st.Flush();
        }
        public static string J(string s)
        {
            var sb = new StringBuilder("\"");
            foreach (var ch in s ?? "") { if (ch == '"' || ch == '\\') sb.Append('\\').Append(ch); else if (ch < 32) sb.Append(' '); else sb.Append(ch); }
            return sb.Append('"').ToString();
        }
        // the whole catalog for the phones, made once per vote on the launcher's side
        public static string MakeCatJson(List<CatGame> cat, string[] packs, int ver)
        {
            var sb = new StringBuilder("{\"v\":").Append(ver).Append(",\"p\":[").Append(string.Join(",", packs.Select(J))).Append("],\"g\":[");
            for (int i = 0; i < cat.Count; i++)
            {
                var g = cat[i]; if (i > 0) sb.Append(',');
                sb.Append("{\"n\":").Append(J(g.Name)).Append(",\"p\":").Append(g.Pack).Append(",\"l\":").Append(J(g.Line)).Append(",\"d\":").Append(J(g.Desc))
                  .Append(",\"t\":[").Append(string.Join(",", (g.Tags ?? new string[0]).Select(J))).Append("],\"f\":").Append(g.Fits ? 1 : 0).Append(",\"pl\":").Append(J(g.Players)).Append(",\"mi\":").Append(g.Minutes).Append('}');
            }
            return sb.Append("]}").ToString();
        }
        string State(string id)
        {
            lock (Sync)
            {
                if (id != null && Seen.Add(id)) Version++;
                if (id != null) { bool was = Active().Any(kv => kv.Key == id); LastPoll[id] = DateTime.UtcNow.Ticks; if (!was && Names.ContainsKey(id)) Version++; }
                int mine; if (id == null || !Votes.TryGetValue(id, out mine)) mine = -1;
                int myVeto; if (id == null || !Vetoes.TryGetValue(id, out myVeto)) myVeto = -1;
                string myName; if (id == null || !Names.TryGetValue(id, out myName)) myName = null;
                var counts = new int[Choices.Count]; foreach (var v in Votes.Values) if (v >= 0 && v < counts.Length) counts[v]++;
                var vetoN = new int[Choices.Count]; foreach (var v in Vetoes.Values) if (v >= 0 && v < vetoN.Length) vetoN[v]++;
                var sb = new StringBuilder();
                sb.Append("{\"p\":").Append(Phase).Append(",\"r\":").Append(Round).Append(",\"m\":").Append(mine).Append(",\"w\":").Append(Winner).Append(",\"cv\":").Append(CatVer);
                sb.Append(",\"c\":[").Append(string.Join(",", Choices)).Append("]");
                sb.Append(",\"s\":[").Append(string.Join(",", SuggestedBy.Select(x => x == null ? "0" : x == id ? "2" : "1"))).Append("]"); // 1 a player's idea, 2 yours
                sb.Append(",\"n\":[").Append(string.Join(",", Choices.Select(ci => J(Cat[ci].Name)))).Append("]");
                sb.Append(",\"k\":[").Append(string.Join(",", Choices.Select(ci => J(CatPacks[Cat[ci].Pack] + (Cat[ci].Line.Length > 0 ? "  •  " + Cat[ci].Line : ""))))).Append("]");
                sb.Append(",\"d\":[").Append(string.Join(",", Choices.Select(ci => J(Cat[ci].Desc)))).Append("]");
                sb.Append(",\"t\":[").Append(string.Join(",", Tied)).Append("]");
                sb.Append(",\"vc\":[").Append(string.Join(",", counts)).Append("],\"vt\":[").Append(string.Join(",", vetoN)).Append("],\"mv\":").Append(myVeto);
                sb.Append(",\"me\":").Append(myName == null ? "null" : J(myName)).Append(",\"x\":").Append(id != null && Removed.Contains(id) ? 1 : 0);
                sb.Append(",\"pp\":[").Append(string.Join(",", Active().Select(kv => J(kv.Value)))).Append("]}");
                return sb.ToString();
            }
        }
        public void Dispose() { stop = true; try { if (listener != null) listener.Stop(); } catch { } }

        const string RemotePage = @"<!doctype html><html><head><meta charset=utf-8><meta name=viewport content='width=device-width,initial-scale=1,maximum-scale=1,user-scalable=no,viewport-fit=cover'><meta name=theme-color content='#170c2e'><title>Boxguy remote</title><style>
@font-face{font-family:B;src:url(/f/body.woff2) format('woff2');font-weight:200 1000;font-display:swap}
:root{--b:B,system-ui,-apple-system,'Segoe UI',Roboto,sans-serif;--h:var(--b);--hw:900}
*{box-sizing:border-box;-webkit-user-select:none;user-select:none;-webkit-touch-callout:none}html,body{height:100%}
body{margin:0;background:radial-gradient(120% 70% at 50% 0,#3b1a7a 0,#1b1036 55%,#120a26 100%);color:#fff;font-family:var(--b);font-weight:700;-webkit-tap-highlight-color:transparent;touch-action:manipulation;display:flex;flex-direction:column;overflow:hidden}
button{font:inherit;color:inherit;border:0;cursor:pointer;-webkit-appearance:none}
.hdr{display:flex;align-items:center;justify-content:space-between;padding:calc(10px + env(safe-area-inset-top)) 16px 8px}
.brand{font-family:var(--h);font-weight:var(--hw);font-size:19px;letter-spacing:.5px;text-shadow:2px 2px 0 #ff3c8e}.brand i{display:block;font-family:var(--b);font-style:normal;color:#ffd23f;font-size:9.5px;font-weight:900;letter-spacing:3px;text-shadow:none;margin-bottom:1px}
.st{display:flex;align-items:center;gap:7px;background:#2a1c52;border-radius:99px;padding:6px 12px 6px 10px;font-size:12px;font-weight:800;color:#c4b5f0}.st b{width:9px;height:9px;border-radius:50%;background:rgb(70,220,130);box-shadow:0 0 8px rgb(70,220,130)}.st.off b{background:rgb(255,120,150);box-shadow:none}
.bulbs{height:10px;margin:0 0 4px;background:radial-gradient(circle,#fff6d0 0,#ffd23f 2px,transparent 3px) 0 50%/15px 10px repeat-x;opacity:.8}
/* pairing */
#pair{flex:1;display:flex;flex-direction:column;align-items:center;justify-content:center;padding:24px;text-align:center}
#pair h1{font-family:var(--h);font-weight:var(--hw);color:#ffd23f;font-size:26px;margin:0 0 8px}#pair p{color:#c4b5f0;margin:0 0 22px;font-size:15px;font-weight:600;line-height:1.45;max-width:300px}
.boxes{display:flex;gap:10px;position:relative}.boxes span{width:56px;height:68px;border-radius:16px;background:#2a1c52;border:3px solid #3b2b6e;display:flex;align-items:center;justify-content:center;font-size:32px;font-weight:900}.boxes span.on{border-color:#ffd23f}
#code{position:absolute;inset:0;opacity:0;font-size:16px;-webkit-user-select:text;user-select:text}
#err{color:#ff8fb8;min-height:22px;margin-top:14px;font-size:14px;font-weight:700}
/* remote */
#pad{flex:1;display:none;flex-direction:column;align-items:center;justify-content:space-between;gap:10px;padding:4px 16px calc(14px + env(safe-area-inset-bottom));width:100%;max-width:440px;margin:0 auto;min-height:0}
.tools{display:grid;grid-template-columns:repeat(4,1fr);gap:8px;width:100%}
.tl{display:flex;flex-direction:column;align-items:center;gap:4px;background:#2a1c52;border-radius:16px;padding:9px 2px 7px;font-size:11px;font-weight:800;color:#e4dcff;letter-spacing:.3px}.tl svg{width:22px;height:22px}
.srch{display:flex;align-items:center;gap:8px;width:100%;background:#2a1c52;border:2px solid #3b2b6e;border-radius:99px;padding:0 6px 0 14px}.srch:focus-within{border-color:#ffd23f}.srch svg{width:18px;height:18px;flex:none;opacity:.8}
#q,#lq{flex:1;min-width:0;background:none;border:0;outline:0;color:#fff;font:inherit;font-size:16px;font-weight:700;padding:11px 0;-webkit-user-select:text;user-select:text}#q::placeholder,#lq::placeholder{color:#a99bd6}
#qx{display:none;width:30px;height:30px;border-radius:50%;background:#3b2b6e;font-size:16px;line-height:30px;padding:0}
.ringw{flex:1;min-height:0;display:flex;align-items:center;justify-content:center;width:100%}
#ring{position:relative;width:min(78vw,46vh,330px);aspect-ratio:1;border-radius:50%;background:radial-gradient(circle at 50% 35%,#4a3590,#2a1c52 70%);box-shadow:inset 0 2px 0 rgba(255,255,255,.12),0 10px 30px rgba(0,0,0,.45);touch-action:none}
#ring,#ok{border-radius:50%!important}#ring svg{position:absolute;inset:0;width:100%;height:100%;pointer-events:none}
#ring .w{fill:transparent;transition:fill .08s}#ring .w.on{fill:rgba(255,255,255,.16)}
#ring .ch{fill:none;stroke:#e4dcff;stroke-width:5;stroke-linecap:round;stroke-linejoin:round}
#ok{position:absolute;left:31%;top:31%;width:38%;height:38%;border-radius:50%;background:#ffd23f;color:#1b1036;display:flex;align-items:center;justify-content:center;font-family:var(--h);font-weight:var(--hw);font-size:clamp(18px,6vw,26px);letter-spacing:1px;box-shadow:0 6px 0 rgba(0,0,0,.28),inset 0 -4px 0 rgba(0,0,0,.12);pointer-events:none;transition:transform .08s}#ok.on{transform:scale(.93);box-shadow:0 2px 0 rgba(0,0,0,.28)}
.acts{display:grid;grid-template-columns:repeat(3,1fr);gap:10px;width:100%}
.ac{display:flex;flex-direction:column;align-items:center;gap:6px;background:none;font-size:12px;font-weight:800;color:#e4dcff;letter-spacing:.3px;padding:0}
.ac i{font-style:normal;width:62px;height:62px;border-radius:50%;display:flex;align-items:center;justify-content:center;box-shadow:0 5px 0 rgba(0,0,0,.28)}.ac i svg{width:28px;height:28px}
.ac.a{display:none}.ac.a i{background:#ffd23f;color:#1b1036;font-family:var(--h);font-weight:var(--hw);font-size:20px}.ac.b i{background:rgb(226,68,60)}.ac.x i{background:rgb(255,60,142)}.ac.y i{background:rgb(40,205,190)}
.ac small{display:block;font-size:10px;font-weight:700;color:#a99bd6;margin-top:-4px}
.nav{display:grid;grid-template-columns:auto 1fr auto;gap:8px;width:100%;align-items:center}
.sh{background:#2a1c52;border-radius:99px;width:48px;height:44px;padding:0;display:flex;align-items:center;justify-content:center;color:#e4dcff}.sh svg{width:20px;height:20px}
.seg{display:flex;background:#2a1c52;border-radius:99px;padding:4px}.seg button{flex:1;background:none;border-radius:99px;padding:8px 4px;font-size:13px;font-weight:900;letter-spacing:.5px;color:#c4b5f0}.seg button.on{background:#ffd23f;color:#1b1036}
.pressed{filter:brightness(1.3);transform:scale(.95)}
.tip{font-size:11.5px;font-weight:600;color:#a99bd6;text-align:center}
/* sideways: a controller, the pad on the left and the buttons on the right */
@media (orientation:landscape) and (max-height:560px){
 .hdr{position:relative;padding:calc(6px + env(safe-area-inset-top)) calc(16px + env(safe-area-inset-right)) 6px calc(16px + env(safe-area-inset-left));min-height:48px}.bulbs{display:none}
 .brand{font-size:17px}.st{padding:5px 10px 5px 9px;font-size:11px}
 #tabs.show{position:absolute;top:calc(6px + env(safe-area-inset-top));left:50%;transform:translateX(-50%);width:min(42vw,400px);margin:0;padding:3px}
 #tabs button{padding:7px 4px;font-size:13px}
 #pad{max-width:none;display:none;flex-direction:row;align-items:center;justify-content:space-evenly;gap:14px;padding:4px calc(16px + env(safe-area-inset-right)) calc(8px + env(safe-area-inset-bottom)) calc(16px + env(safe-area-inset-left))}
 #pad.show{display:flex}
 .colL,.colR,.colM{display:flex;flex-direction:column;align-items:center;justify-content:center;gap:8px;height:100%;min-height:0}
 .colM{width:min(32vw,290px);flex:none}
 .ringw{flex:none}
 #ring{width:min(calc(100vh - 66px),calc(100dvh - 66px),300px)}
 #ok{font-size:clamp(16px,5vh,26px)}
 .tools{grid-template-columns:repeat(2,1fr);gap:6px}
 .tl{flex-direction:row;justify-content:center;gap:7px;padding:9px 6px;font-size:12px;border-radius:14px}.tl svg{width:19px;height:19px}
 .srch{border-radius:99px}#q{padding:8px 0;font-size:15px}
 .acts{grid-template-columns:repeat(3,auto);grid-template-areas:'. y .' 'x . b' '. a .';width:auto;gap:0 6px}.tip{display:none}
 .ac{font-size:10.5px;gap:3px}.ac i{width:clamp(40px,calc((100dvh - 120px) / 3.6),58px);height:clamp(40px,calc((100dvh - 120px) / 3.6),58px);box-shadow:0 4px 0 rgba(0,0,0,.28)}.ac i svg{width:24px;height:24px}
 .ac.a{display:flex;grid-area:a}.ac.b{grid-area:b}.ac.x{grid-area:x}.ac.y{grid-area:y}
 .nav{width:100%;grid-template-columns:38px 1fr 38px;gap:6px}.sh{width:38px;height:38px}.seg{padding:3px}.seg button{padding:7px 2px;font-size:12px}
 .colL{order:0}.colM{order:1}.colR{order:2}
}
@media (orientation:portrait),(min-height:561px){#pad.show{display:flex}.colL,.colR,.colM{display:contents}.tools{order:0}.srch{order:1}.ringw{order:2}.acts{order:3}.nav{order:4}.tip{order:5}}

/* tabs: the remote, the games (tap one to play or queue it) and the queue with the music */
#tabs{display:none;margin:0 16px 8px;background:#2a1c52;border-radius:99px;padding:4px;gap:4px}#tabs.show{display:flex}
#tabs button{flex:1;background:none;border-radius:99px;padding:9px 4px;font-size:14px;font-weight:900;color:#c4b5f0;letter-spacing:.3px}#tabs button.on{background:#ffd23f;color:#1b1036}
.pane{flex:1;display:none;flex-direction:column;min-height:0;width:100%;max-width:520px;margin:0 auto;padding:0 16px calc(12px + env(safe-area-inset-bottom))}.pane.show{display:flex}
.list{flex:1;overflow-y:auto;-webkit-overflow-scrolling:touch;margin-top:8px;padding-bottom:8px}
.row{display:flex;align-items:center;gap:12px;background:#2a1c52;border-radius:16px;padding:8px;margin-bottom:8px;width:100%;text-align:left}
.row img,.row .ph{width:84px;height:47px;border-radius:10px;object-fit:cover;flex:none;background:#3b2b6e}
.row b{display:block;font-size:15px;font-weight:900;white-space:nowrap;overflow:hidden;text-overflow:ellipsis}.row small{display:block;font-size:12px;font-weight:700;color:#a99bd6;margin-top:2px;white-space:nowrap;overflow:hidden;text-overflow:ellipsis}
.row .tx{flex:1;min-width:0}.row .num{width:26px;height:26px;border-radius:50%;background:#28cdbe;color:#1b1036;font-size:13px;font-weight:900;display:flex;align-items:center;justify-content:center;flex:none}
.ib{width:38px;height:38px;border-radius:50%;background:#3b2b6e;color:#e4dcff;display:flex;align-items:center;justify-content:center;flex:none;padding:0}.ib svg{width:18px;height:18px}.ib.go{background:#ffd23f;color:#1b1036}
.ib:disabled{opacity:.3}
.qr{display:block;background:#2a1c52;border-radius:16px;padding:8px;margin-bottom:8px}.qr .row{background:none;padding:0;margin:0}
.qa{display:flex;gap:8px;margin-top:8px;padding-left:38px}.qa .ib{width:auto;flex:1;height:34px;border-radius:99px}.qa .ib.go{flex:2;font-size:13px;font-weight:900;gap:6px}
.empty{color:#a99bd6;text-align:center;font-weight:700;font-size:14px;line-height:1.5;padding:28px 12px;border:2px dashed #3b2b6e;border-radius:16px}
.hd{display:flex;align-items:center;justify-content:space-between;margin:10px 2px 0;font-size:12px;font-weight:900;letter-spacing:2px;color:#ffd23f}
.lk{background:none;color:#ff8fb8;font-size:13px;font-weight:800;padding:4px}
.mus{background:#2a1c52;border-radius:18px;padding:12px 14px;margin-top:8px}
.mus .top{display:flex;align-items:center;gap:10px}.mus .top .tx{flex:1;min-width:0}.mus b{display:block;font-size:15px;font-weight:900}.mus small{display:block;font-size:12px;color:#a99bd6;font-weight:700;white-space:nowrap;overflow:hidden;text-overflow:ellipsis}
#vol{width:100%;margin:12px 0 2px;accent-color:#ffd23f;height:28px}
.sheet{position:fixed;inset:0;background:rgba(10,5,25,.6);display:none;align-items:flex-end;z-index:5}.sheet.show{display:flex}
.sheet>div{width:100%;max-width:520px;margin:0 auto;background:#2a1c52;border-radius:24px 24px 0 0;padding:16px 16px calc(16px + env(safe-area-inset-bottom))}
.sheet img{width:100%;aspect-ratio:16/9;object-fit:cover;border-radius:16px;background:#3b2b6e}.sheet h2{font-family:var(--h);font-weight:var(--hw);margin:12px 0 2px;font-size:23px}
.sheet p{color:#c4b5f0;font-size:14px;font-weight:600;margin:6px 0 14px;line-height:1.4}.sheet .big{display:block;width:100%;border-radius:99px;padding:15px;font-size:16px;font-weight:900;margin-top:8px}
.big.y{background:#ffd23f;color:#1b1036}.big.t{background:#28cdbe;color:#1b1036}.big.n{background:#3b2b6e;color:#fff}
.chips{display:flex;gap:6px;overflow-x:auto;margin-top:8px;padding-bottom:2px}.chips button{flex:none;background:#2a1c52;border-radius:99px;padding:7px 12px;font-size:12px;font-weight:900;color:#c4b5f0}.chips button.on{background:#28cdbe;color:#1b1036}
</style></head><body>
<div class=hdr><div class=brand><i>BOXGUY</i>Remote</div><div class=st id=st><b></b><span id=stt>Connecting</span></div></div>
<div class=bulbs></div>
<div id=tabs><button id=t0 class=on onclick=""tab(0)"">Remote</button><button id=t1 onclick=""tab(1)"">Games</button><button id=t2 onclick=""tab(2)"">Queue</button></div>
<div id=pair><h1>Connect this phone</h1><p>Scan the QR code in the launcher, or type the 4-digit code from Settings, General, Phone remote.</p>
<div class=boxes id=boxes><span></span><span></span><span></span><span></span><input id=code inputmode=numeric pattern='[0-9]*' maxlength=4 autocomplete=one-time-code></div><div id=err></div></div>
<div id=pad>
 <div class=colM>
  <div class=tools>
   <button class=tl data-k=sel><svg viewBox='0 0 24 24' fill=none stroke=currentColor stroke-width=2.4 stroke-linecap=round><path d='M4 6h12M4 12h12M4 18h8M19 15v6M16 18h6'/></svg>Queue</button>
   <button class=tl data-k=start><svg viewBox='0 0 24 24' fill=none stroke=currentColor stroke-width=2 stroke-linejoin=round><path d='M19.49 10.69 L22.14 10.86 L22.14 13.14 L19.49 13.31 L18.22 16.37 L19.98 18.36 L18.36 19.98 L16.37 18.22 L13.31 19.49 L13.14 22.14 L10.86 22.14 L10.69 19.49 L7.63 18.22 L5.64 19.98 L4.02 18.36 L5.78 16.37 L4.51 13.31 L1.86 13.14 L1.86 10.86 L4.51 10.69 L5.78 7.63 L4.02 5.64 L5.64 4.02 L7.63 5.78 L10.69 4.51 L10.86 1.86 L13.14 1.86 L13.31 4.51 L16.37 5.78 L18.36 4.02 L19.98 5.64 L18.22 7.63Z'/><circle cx=12 cy=12 r=3.2 /></svg>Settings</button>
   <button class=tl data-k=recap><svg viewBox='0 0 24 24' fill=none stroke=currentColor stroke-width=2.2 stroke-linejoin=round><path d='M12 3l2.7 5.6 6.1.8-4.5 4.2 1.1 6-5.4-3-5.4 3 1.1-6L3.2 9.4l6.1-.8z'/></svg>Recap</button>
   <button class=tl data-k=help><svg viewBox='0 0 24 24' fill=none stroke=currentColor stroke-width=2.4 stroke-linecap=round><circle cx=12 cy=12 r=9.5 /><path d='M9.3 9.4a2.8 2.8 0 1 1 3.9 2.6c-.8.4-1.2 1-1.2 1.9M12 17.2v.1'/></svg>Controls</button>
  </div>
  <div class=srch><svg viewBox='0 0 24 24' fill=none stroke=currentColor stroke-width=2.6 stroke-linecap=round><circle cx=10.5 cy=10.5 r=6.5 /><path d='M15.5 15.5L21 21'/></svg><input id=q placeholder='Search games' autocomplete=off enterkeyhint=search><button id=qx aria-label=Clear>&times;</button></div>
  <div class=nav><button class=sh data-k=lb aria-label=Previous><svg viewBox='0 0 24 24' fill=none stroke=currentColor stroke-width=3 stroke-linecap=round stroke-linejoin=round><path d='M15 5l-7 7 7 7'/></svg></button><div class=seg><button id=vp data-k=packs class=on>PACKS</button><button id=vg data-k=games>GAMES</button></div><button class=sh data-k=rb aria-label=Next><svg viewBox='0 0 24 24' fill=none stroke=currentColor stroke-width=3 stroke-linecap=round stroke-linejoin=round><path d='M9 5l7 7-7 7'/></svg></button></div>
 </div>
 <div class=colL><div class=ringw><div id=ring>
  <svg viewBox='0 0 200 200'><path class=w id=wu d='M100 100L29.3 29.3A100 100 0 0 1 170.7 29.3Z'/><path class=w id=wr d='M100 100L170.7 29.3A100 100 0 0 1 170.7 170.7Z'/><path class=w id=wd d='M100 100L170.7 170.7A100 100 0 0 1 29.3 170.7Z'/><path class=w id=wl d='M100 100L29.3 170.7A100 100 0 0 1 29.3 29.3Z'/>
  <path class=ch d='M88 26l12-11 12 11'/><path class=ch d='M174 88l11 12-11 12'/><path class=ch d='M88 174l12 11 12-11'/><path class=ch d='M26 88l-11 12 11 12'/></svg>
  <div id=ok>OK</div></div></div></div>
 <div class=colR>
  <div class=acts>
   <button class='ac b' data-k=b><i><svg viewBox='0 0 24 24' fill=none stroke=#fff stroke-width=2.8 stroke-linecap=round stroke-linejoin=round><path d='M9 7L4 12l5 5M4.5 12H15a5 5 0 0 1 0 10h-2'/></svg></i>Back</button>
   <button class='ac x' data-k=x><i><svg viewBox='0 0 24 24' fill=#fff><path d='M12 20.5l-1.4-1.3C5.6 14.7 2.5 11.9 2.5 8.4A4.9 4.9 0 0 1 7.4 3.5c1.7 0 3.4.8 4.6 2.1a6.2 6.2 0 0 1 4.6-2.1 4.9 4.9 0 0 1 4.9 4.9c0 3.5-3.1 6.3-8.1 10.8z'/></svg></i>Favorite</button>
   <button class='ac a' data-k=a><i>OK</i>Select</button>
   <button class='ac y' data-k=y><i><svg viewBox='0 0 24 24' fill=none stroke=#fff stroke-width=2.4 stroke-linejoin=round><rect x=3.5 y=3.5 width=17 height=17 rx=4 /><circle cx=8.5 cy=8.5 r=1.3 fill=#fff stroke=none /><circle cx=15.5 cy=15.5 r=1.3 fill=#fff stroke=none /><circle cx=12 cy=12 r=1.3 fill=#fff stroke=none /></svg></i>Surprise</button>
  </div>
  <div class=tip>Tap or swipe the ring to move, hold to keep going. The arrows beside Packs and Games change the filter, or the pack when one is open.</div>
 </div>
</div>
<div id=lib class=pane>
 <div class=srch><svg viewBox='0 0 24 24' fill=none stroke=currentColor stroke-width=2.6 stroke-linecap=round><circle cx=10.5 cy=10.5 r=6.5 /><path d='M15.5 15.5L21 21'/></svg><input id=lq placeholder='Find a game' autocomplete=off enterkeyhint=search></div>
 <div class=chips id=lchips></div>
 <div class=list id=llist></div>
</div>
<div id=que class=pane>
 <div class=hd><span>GAME NIGHT QUEUE</span><button class=lk id=qclr>Clear</button></div>
 <div class=list id=qlist></div>
 <div class=mus id=mus><div class=top><div class=tx><b>Lobby music</b><small id=mt>On</small></div><button class=ib id=mnx aria-label='Next track'><svg viewBox='0 0 24 24' fill=currentColor><path d='M6 6v12l8.5-6zM16 6h2.5v12H16z'/></svg></button><button class=ib id=mon aria-label='Music on or off'><svg viewBox='0 0 24 24' fill=none stroke=currentColor stroke-width=2.4 stroke-linecap=round stroke-linejoin=round><path d='M4 9v6h4l5 4V5L8 9z'/><path d='M16.5 8.5a5 5 0 0 1 0 7'/></svg></button></div><input type=range id=vol min=0 max=100></div>
</div>
<div class=sheet id=sh onclick=""if(event.target==this)hideSh()""><div><img id=shi alt=''><h2 id=shn></h2><small id=shl style='color:#a99bd6;font-weight:700'></small><p id=shd></p><button class='big y' id=shp>Play now</button><button class='big t' id=sha>Add to the queue</button><button class='big n' onclick=hideSh()>Close</button></div></div>
<script>
var id;try{id=localStorage.getItem('bgid')}catch(e){}if(!id){id=Math.random().toString(36).slice(2)+Date.now().toString(36);try{localStorage.setItem('bgid',id)}catch(e){}}
function $(x){return document.getElementById(x)}
function status(ok,t){$('st').className=ok?'st':'st off';$('stt').textContent=t}
var curTab=0;
function tab(n){curTab=n;for(var i=0;i<3;i++)$('t'+i).className=i==n?'on':'';$('pad').className=n==0?'show':'';$('lib').className='pane'+(n==1?' show':'');$('que').className='pane'+(n==2?' show':'');if(n==1)loadCat();if(n>0)poll(true)}
function show(p){$('pair').style.display=p?'none':'flex';$('tabs').className=p?'show':'';if(p)tab(curTab);else{$('pad').className='';$('lib').className='pane';$('que').className='pane'}if(!p){status(false,'Not connected');setTimeout(function(){try{$('code').focus()}catch(e){}},200)}else status(true,'Connected')}
function boxes(){var v=$('code').value,s=$('boxes').getElementsByTagName('span');for(var i=0;i<4;i++){s[i].textContent=v[i]||'';s[i].className=i==Math.min(v.length,3)?'on':''}}
function pair(c){fetch('/rp?id='+id+'&code='+encodeURIComponent(c)).then(function(r){return r.json()}).then(function(r){if(r.ok){try{localStorage.setItem('bgcode',c)}catch(e){}$('err').textContent='';show(true)}else{$('err').textContent=r.why;$('code').value='';boxes();show(false)}}).catch(function(){$('err').textContent='Could not reach the launcher. Same Wi-Fi as the PC?'})}
$('code').addEventListener('input',function(){this.value=this.value.replace(/\D/g,'').slice(0,4);boxes();if(this.value.length==4)pair(this.value)});boxes();
function buzz(){if(navigator.vibrate)navigator.vibrate(10)}
function send(k){fetch('/rk?id='+id+'&k='+encodeURIComponent(k)).then(function(r){return r.json()}).then(function(r){if(!r.ok){$('err').textContent=r.why;show(false)}else status(true,'Connected')}).catch(function(){status(false,'Reconnecting')})}
function press(k){buzz();send(k);if(k=='packs'||k=='games'){$('vp').className=k=='packs'?'on':'';$('vg').className=k=='games'?'on':''}}
/* the ring: a tap on a side moves once, holding keeps moving, a swipe moves that way, the middle is OK */
var ring=$('ring'),held=null,t1=null,t2=null,sx=0,sy=0,swiped=false;
function zone(cx,cy){var r=ring.getBoundingClientRect(),x=cx-r.left-r.width/2,y=cy-r.top-r.height/2,d=Math.sqrt(x*x+y*y)/(r.width/2);if(d<.38)return'a';return Math.abs(x)>Math.abs(y)?(x>0?'right':'left'):(y>0?'down':'up')}
function light(z){['u','r','d','l'].forEach(function(s){$('w'+s).setAttribute('class','w')});$('ok').className='';if(!z)return;if(z=='a')$('ok').className='on';else $('w'+z[0]).setAttribute('class','w on')}
function stop(){clearTimeout(t1);clearInterval(t2);t1=t2=null;held=null;light(null)}
ring.addEventListener('pointerdown',function(e){e.preventDefault();try{ring.setPointerCapture(e.pointerId)}catch(x){}sx=e.clientX;sy=e.clientY;swiped=false;held=zone(e.clientX,e.clientY);light(held);press(held);if(held!='a')t1=setTimeout(function(){t2=setInterval(function(){send(held)},140)},380)});
ring.addEventListener('pointermove',function(e){if(!held)return;var dx=e.clientX-sx,dy=e.clientY-sy;if(Math.sqrt(dx*dx+dy*dy)>34){var d=Math.abs(dx)>Math.abs(dy)?(dx>0?'right':'left'):(dy>0?'down':'up');clearTimeout(t1);clearInterval(t2);held=d;light(d);press(d);sx=e.clientX;sy=e.clientY;swiped=true;t1=setTimeout(function(){t2=setInterval(function(){send(held)},140)},380)}});
ring.addEventListener('pointerup',stop);ring.addEventListener('pointercancel',stop);ring.addEventListener('lostpointercapture',stop);
document.querySelectorAll('[data-k]').forEach(function(b){var k=b.getAttribute('data-k');b.addEventListener('pointerdown',function(e){e.preventDefault();b.classList.add('pressed');press(k)});['pointerup','pointerleave','pointercancel'].forEach(function(ev){b.addEventListener(ev,function(){b.classList.remove('pressed')})})});
/* search: what is typed here searches in the launcher */
var qt=null;$('q').addEventListener('input',function(){var v=this.value;$('qx').style.display=v?'block':'none';clearTimeout(qt);qt=setTimeout(function(){send('q:'+v)},300)});
$('q').addEventListener('keydown',function(e){if(e.key=='Enter'){this.blur()}});
$('qx').addEventListener('click',function(){$('q').value='';this.style.display='none';send('q:')});
var saved;try{saved=localStorage.getItem('bgcode')}catch(e){}
function fromHash(){var h=location.hash.replace('#','');if(/^\d{4}$/.test(h)){try{history.replaceState(null,'',location.pathname)}catch(e){}pair(h);return true}return false}
if(!fromHash()){if(saved)pair(saved);else show(false)}window.addEventListener('hashchange',fromHash);

/* ---- Games tab: the catalog (as for voting), tap a game to play it now or add it to the queue */
var cat=null,catV=-1,fil=-1,qs=null;
function esc(t){return String(t).replace(/[&<>""']/g,function(c){return'&#'+c.charCodeAt(0)+';'})}
function pic(i){return ""<img loading=lazy src='/g?n=""+i+""&v=""+catV+""' onerror=\""this.style.visibility='hidden'\"">""}
function loadCat(){fetch('/l').then(function(r){return r.json()}).then(function(d){if(!d||!d.g)return;cat=d;catV=d.v;chips();list()}).catch(function(){})}
function chips(){var h=""<button class='""+(fil<0?'on':'')+""' onclick='setFil(-1)'>ALL</button>"";for(var i=0;i<cat.p.length;i++)h+=""<button class='""+(fil==i?'on':'')+""' onclick='setFil(""+i+"")'>""+esc(cat.p[i]).toUpperCase()+'</button>';$('lchips').innerHTML=h}
function setFil(i){fil=i;chips();list()}
function list(){if(!cat)return;var q=$('lq').value.toLowerCase().trim(),h='',n=0;for(var i=0;i<cat.g.length;i++){var g=cat.g[i];if(fil>=0&&g.p!=fil)continue;if(q&&g.n.toLowerCase().indexOf(q)<0)continue;n++;h+=""<button class=row onclick='openG(""+i+"")'>""+pic(i)+'<span class=tx><b>'+esc(g.n)+'</b><small>'+esc(cat.p[g.p])+' &bull; '+esc(g.pl||'')+(g.mi?' &bull; '+g.mi+' min':'')+'</small></span></button>'}$('llist').innerHTML=n?h:""<div class=empty>No game by that name.</div>""}
$('lq').addEventListener('input',list);$('lq').addEventListener('keydown',function(e){if(e.key=='Enter')this.blur()});
var shG=-1;
function openG(i){shG=i;var g=cat.g[i];$('shi').src='/g?n='+i+'&v='+catV;$('shn').textContent=g.n;$('shl').textContent=cat.p[g.p]+(g.pl?' \u2022 '+g.pl:'')+(g.mi?' \u2022 '+g.mi+' min':'');$('shd').textContent=g.d||'';var inQ=qs&&qs.q&&qs.q.some(function(x){return x.c==i});$('sha').textContent=inQ?'Already in the queue':'Add to the queue';$('sha').disabled=inQ;$('sh').className='sheet show'}
function hideSh(){$('sh').className='sheet'}
$('shp').addEventListener('click',function(){press('g:'+shG);hideSh();toast('Starting it on the big screen')});
$('sha').addEventListener('click',function(){press('a:'+shG);hideSh();setTimeout(function(){poll(true)},300)});
/* ---- Queue tab: the queue in order, move, remove, play; the lobby music */
var UP=""<svg viewBox='0 0 24 24' fill=none stroke=currentColor stroke-width=3 stroke-linecap=round stroke-linejoin=round><path d='M6 15l6-6 6 6'/></svg>"",DN=""<svg viewBox='0 0 24 24' fill=none stroke=currentColor stroke-width=3 stroke-linecap=round stroke-linejoin=round><path d='M6 9l6 6 6-6'/></svg>"",XX=""<svg viewBox='0 0 24 24' fill=none stroke=currentColor stroke-width=3 stroke-linecap=round><path d='M6 6l12 12M18 6L6 18'/></svg>"",PL=""<svg viewBox='0 0 24 24' fill=currentColor><path d='M8 5.5v13l11-6.5z'/></svg>"";
function poll(now){fetch('/rs?id='+id).then(function(r){return r.json()}).then(function(d){if(d.ok===0){$('err').textContent=d.why;show(false);return}qs=d;if(d.cv!=null&&d.cv!=catV&&curTab==1)loadCat();drawQ()}).catch(function(){})}
function drawQ(){if(!qs||!qs.q)return;var h='';for(var i=0;i<qs.q.length;i++){var x=qs.q[i];h+=""<div class=qr><div class=row><span class=num>""+(i+1)+'</span>'+(x.c>=0?pic(x.c):'<span class=ph></span>')+'<span class=tx><b>'+esc(x.n)+'</b><small>'+esc(x.p)+""</small></span></div><div class=qa><button class='ib go' onclick=\""qa('qp',""+i+"")\"">""+PL+""PLAY</button><button class=ib onclick=\""qa('qu',""+i+"")\"" ""+(i==0?'disabled':'')+"" aria-label=Up>""+UP+""</button><button class=ib onclick=\""qa('qd',""+i+"")\"" ""+(i==qs.q.length-1?'disabled':'')+"" aria-label=Down>""+DN+""</button><button class=ib onclick=\""qa('qx',""+i+"")\"" aria-label=Remove>""+XX+'</button></div></div>'}
$('qlist').innerHTML=h||""<div class=empty>The queue is empty.<br>Add games from the Games tab.</div>"";$('qclr').style.visibility=qs.q.length?'visible':'hidden';
var m=qs.m||{};$('mus').style.display=m.has?'block':'none';$('mt').textContent=!m.on?'Off':m.mix?(m.t||'Your mix'):'On';$('mnx').style.display=m.mix?'flex':'none';$('mon').className='ib'+(m.on?' go':'');if(!volDrag)$('vol').value=m.v}
function qa(op,i){press(op+':'+i);setTimeout(function(){poll(true)},250)}
$('qclr').addEventListener('click',function(){if(confirm('Clear the whole queue?')){press('qc');setTimeout(function(){poll(true)},250)}});
$('mnx').addEventListener('click',function(){press('mn');setTimeout(function(){poll(true)},600)});
$('mon').addEventListener('click',function(){press('mt');setTimeout(function(){poll(true)},250)});
var volDrag=false,volT=null;$('vol').addEventListener('input',function(){volDrag=true;var v=this.value;clearTimeout(volT);volT=setTimeout(function(){send('vol:'+v)},120)});$('vol').addEventListener('change',function(){volDrag=false;send('vol:'+this.value)});
setInterval(function(){if(curTab>0&&$('tabs').className=='show'&&!document.hidden)poll()},1500);
function toast(t){var e=$('err');}
</script></body></html>
";
        const string Page = @"<!doctype html><html><head><meta charset=utf-8><meta name=viewport content='width=device-width,initial-scale=1,maximum-scale=1'><title>Vote: next game</title><style>
@font-face{font-family:B;src:url(/f/body.woff2) format('woff2');font-weight:200 1000;font-display:swap}
:root{--b:B,system-ui,-apple-system,'Segoe UI',Roboto,sans-serif;--h:var(--b);--hw:900}
*{box-sizing:border-box}body{margin:0;background:#1b1036;color:#fff;font-family:var(--b);font-weight:600;-webkit-tap-highlight-color:transparent}
h1{font-family:var(--h);font-size:24px;color:#ffd23f;margin:20px 14px 4px;letter-spacing:.4px;font-weight:var(--hw);text-align:center}
p.s{color:#c4b5f0;margin:4px 14px 12px;font-size:15px;text-align:center}
.wrap{max-width:540px;margin:0 auto;padding:0 12px 96px}
.c{display:flex;align-items:center;width:100%;margin:9px 0;padding:8px;border:3px solid #3b2b6e;border-radius:16px;background:#2a1c52;color:#fff;font:inherit;font-size:17px;font-weight:800;text-align:left;cursor:pointer}
.c img,.r img{width:40%;flex:none;display:block;aspect-ratio:460/215;object-fit:cover;background:#3b2b6e;border-radius:9px}
.c span{display:block;padding:0 6px 0 12px;line-height:1.2;min-width:0}.c small,.r small{display:block;color:#c4b5f0;font-weight:500;font-size:13px;margin-top:4px}
.c em{display:block;font-style:normal;font-weight:500;font-size:12.5px;color:#a99bd6;margin-top:4px;line-height:1.3}
.c.on{border-color:#ffd23f;background:#3d2a6b;box-shadow:0 0 0 4px rgba(255,210,63,.3)}.c.off{opacity:.4}
.tag{display:inline-block;background:#28cdbe;color:#1b1036;border-radius:99px;padding:2px 8px;font-size:11px;font-weight:900;margin-left:6px;vertical-align:2px}
.c.me small:after{content:'  \2713 your pick';color:#ffd23f;font-weight:800}
.bar{position:fixed;left:0;right:0;bottom:0;padding:12px;background:linear-gradient(transparent,#1b1036 30%)}
.big{display:block;width:100%;max-width:516px;margin:0 auto;padding:15px;border:0;border-radius:99px;background:#28cdbe;color:#1b1036;font:inherit;font-size:17px;font-weight:900;letter-spacing:.3px;cursor:pointer}
.big.y{background:#ffd23f}.big.g{background:#3b2b6e;color:#fff}.big:disabled{opacity:.45}
#br{display:none;position:fixed;inset:0;background:#1b1036;overflow-y:auto}
.top{position:sticky;top:0;background:#1b1036;padding:10px 12px 8px;z-index:2;max-width:564px;margin:0 auto}
.row1{display:flex;gap:8px;align-items:center}
.back{border:0;background:#3b2b6e;color:#fff;border-radius:99px;padding:10px 14px;font:inherit;font-weight:800;font-size:14px;cursor:pointer;flex:none}
#q{flex:1;min-width:0;border:2px solid #3b2b6e;background:#2a1c52;color:#fff;border-radius:99px;padding:10px 16px;font:inherit;font-size:16px;outline:0}#q:focus{border-color:#ffd23f}
.tabs{display:flex;background:#2a1c52;border-radius:99px;padding:4px;margin-top:10px}.tabs button{flex:1;border:0;background:none;color:#c4b5f0;font:inherit;font-weight:900;font-size:13px;padding:8px;border-radius:99px;letter-spacing:.5px}.tabs button.on{background:#ffd23f;color:#1b1036}
.chips{display:flex;gap:6px;overflow-x:auto;margin-top:10px;padding-bottom:2px;scrollbar-width:none}.chips::-webkit-scrollbar{display:none}
.chips button{flex:none;border:2px solid #3b2b6e;background:none;color:#c4b5f0;border-radius:99px;padding:6px 12px;font:inherit;font-size:12px;font-weight:800;letter-spacing:.4px}.chips button.on{background:#ffd23f;border-color:#ffd23f;color:#1b1036}
.list{max-width:564px;margin:0 auto;padding:4px 12px 40px}
.r{display:flex;align-items:center;width:100%;margin:7px 0;padding:7px;border:0;border-radius:14px;background:#2a1c52;color:#fff;font:inherit;font-size:16px;font-weight:800;text-align:left;cursor:pointer}
.r img{width:34%}.r span{padding:0 6px 0 11px;line-height:1.2;min-width:0}.r.no{opacity:.45}
.packs{display:grid;grid-template-columns:1fr 1fr;gap:10px}.pk{border:0;background:#2a1c52;border-radius:14px;padding:6px 6px 10px;color:#fff;font:inherit;font-weight:800;font-size:14px;cursor:pointer}.pk img{width:100%;aspect-ratio:460/215;object-fit:cover;border-radius:9px;display:block;margin-bottom:7px;background:#3b2b6e}
.hd{color:#ffd23f;font-weight:900;font-size:13px;letter-spacing:.6px;margin:10px 2px 4px}
#sh{display:none;position:fixed;inset:0;background:rgba(10,6,22,.7);align-items:flex-end;justify-content:center}
.sheet{background:#2a1c52;width:100%;max-width:564px;border-radius:22px 22px 0 0;padding:14px 16px 18px;max-height:88vh;overflow-y:auto}
.sheet img{width:100%;aspect-ratio:460/215;object-fit:cover;border-radius:12px;display:block;background:#3b2b6e}
.sheet h2{font-family:var(--h);font-weight:var(--hw);margin:12px 0 2px;font-size:23px}.sheet .m{color:#c4b5f0;font-size:14px}.sheet .d{color:#e4dcff;font-size:15px;line-height:1.4;margin:10px 0 14px}
.sheet .tg{display:inline-block;border-radius:99px;padding:3px 10px;font-size:11px;font-weight:900;margin:8px 5px 0 0;background:#3b2b6e;color:#fff}
.note{color:#ff8fb8;font-size:13px;margin:-6px 0 12px}
.empty{text-align:center;color:#c4b5f0;font-size:15px;line-height:1.5;padding:28px 12px;border:2px dashed #3b2b6e;border-radius:16px;margin:10px 0}
.hdr{background:linear-gradient(#3b1a7a,#170c2e);padding:14px 12px 0;text-align:center;overflow:hidden}
.hdr i{display:block;font-style:normal;color:#ffd23f;font-size:10px;font-weight:900;letter-spacing:4px}
.hdr b{display:block;color:#fff;font-family:var(--h);font-size:24px;font-weight:var(--hw);letter-spacing:.3px;margin:3px 0 10px;text-shadow:2px 2px 0 #ff3c8e,0 0 14px rgba(255,60,142,.45)}
.bulbs{height:12px;background:radial-gradient(circle,#fff6d0 0,#ffd23f 2.5px,transparent 3.5px) 0 50%/16px 12px repeat-x}
body.d1 .bulbs{height:2px;background:#ffd23f;opacity:.6}body.d2 .bulbs{height:12px;background:rgba(214,170,96,.6);border-top:2px solid rgba(255,236,190,.3)}
body.d3 .bulbs{background:radial-gradient(circle,#ff4646 3px,transparent 3.5px) 0 50%/64px 12px repeat-x,radial-gradient(circle,#46dc6e 3px,transparent 3.5px) 16px 50%/64px 12px repeat-x,radial-gradient(circle,#ffd23f 3px,transparent 3.5px) 32px 50%/64px 12px repeat-x,radial-gradient(circle,#50a0ff 3px,transparent 3.5px) 48px 50%/64px 12px repeat-x}
body.d4 .bulbs{height:8px;background:url(""data:image/svg+xml,%3Csvg xmlns='http://www.w3.org/2000/svg' width='40' height='8'%3E%3Cpath d='M0 4 Q10 0 20 4 T40 4' fill='none' stroke='%23fff6d0' stroke-width='2'/%3E%3C/svg%3E"") repeat-x}
body.d6 .bulbs{animation:fl 2.6s steps(1) infinite}@keyframes fl{0%{opacity:.45}8%{opacity:1}11%{opacity:.25}14%{opacity:.9}20%,100%{opacity:.45}}
body.d7 .bulbs{display:none}body.d8 .bulbs{height:9px;background:linear-gradient(#5ca83a 55%,#704e30 55%)}body.d7 .hdr{padding-bottom:4px}
body.pt .hdr b{text-shadow:none}body.ng .hdr b{text-shadow:2px 2px 0 #ff3c8e}
.c{cursor:pointer;position:relative;flex-wrap:wrap}.c>span{flex:1 1 0}.c .side{flex:0 0 100%;display:flex;align-items:center;justify-content:space-between;gap:8px;margin-top:8px;padding:8px 2px 0;border-top:1px solid #3b2b6e}
.c .n{font-size:12px;color:#ffd23f;font-weight:900;white-space:nowrap}.vx{border:2px solid #ff8fb8;background:none;color:#ff8fb8;border-radius:99px;padding:4px 9px;font:inherit;font-size:10.5px;font-weight:900;letter-spacing:.5px;cursor:pointer}.vx.mine{background:#ff8fb8;color:#1b1036}
.c.vet{opacity:.55}.c.vet .nm{text-decoration:line-through;text-decoration-color:#ff8fb8;text-decoration-thickness:3px}.c.vet .n:after{content:'VETOED';color:#ff8fb8}
#l{display:flex;flex-direction:column}
.who{display:none;text-align:center;color:#c4b5f0;font-size:13px;margin:-4px 14px 10px;line-height:1.5}.who b{color:#fff}.who a{color:#28cdbe;font-weight:800;text-decoration:underline;cursor:pointer;margin-left:4px}.who span{color:#a99bd6;font-size:12px}
.lsr{display:none;justify-content:center;gap:6px;margin:0 0 4px}.lsr button{border:2px solid #3b2b6e;background:none;color:#c4b5f0;border-radius:99px;padding:5px 12px;font:inherit;font-size:11px;font-weight:900;letter-spacing:.4px}.lsr button.on{background:#ffd23f;border-color:#ffd23f;color:#1b1036}
.so{display:flex;flex-wrap:wrap;gap:6px;margin-top:8px}.so::-webkit-scrollbar{display:none}.so button{flex:none;border:0;background:#2a1c52;color:#c4b5f0;border-radius:99px;padding:6px 11px;font:inherit;font-size:11px;font-weight:900;letter-spacing:.4px}.so button.on{background:#28cdbe;color:#1b1036}.so i{display:none}
#nm{display:none;position:fixed;inset:0;background:rgba(10,6,22,.8);align-items:center;justify-content:center;z-index:8;padding:16px}.nmb{background:#2a1c52;border-radius:22px;padding:18px;width:100%;max-width:380px;text-align:center}.nmb h2{margin:0 0 4px;font-size:20px;color:#ffd23f}.nmb p{margin:0 0 12px;color:#c4b5f0;font-size:14px}
#nmi{width:100%;border:2px solid #3b2b6e;background:#1b1036;color:#fff;border-radius:14px;padding:12px 14px;font:inherit;font-size:20px;font-weight:800;text-align:center;outline:0;text-transform:uppercase}#nmi:focus{border-color:#ffd23f}#nme{color:#ff8fb8;font-size:13px;min-height:18px;margin:6px 0}
.toast{position:fixed;left:50%;top:16px;transform:translateX(-50%);background:#ffd23f;color:#1b1036;font-weight:900;padding:10px 16px;border-radius:99px;font-size:14px;display:none;z-index:9;max-width:90%;text-align:center}
</style></head><body>
<div class=hdr><i>COMPLETE COLLECTION LAUNCHER</i><b>THE JACKBOX PARTY PACK</b><div class=bulbs></div></div>
<div class=wrap><h1 id=t>Vote for the next game</h1><p class=s id=s>Connecting...</p><div class=who id=who></div><div class=lsr id=lsr><button id=ls0 class=on onclick=setLs(0)>AS ADDED</button><button id=ls1 onclick=setLs(1)>MOST VOTES</button></div><div id=l></div></div>
<div class=bar><button class=big id=sug onclick=openBr()>+ Suggest a game</button></div>
<div id=br><div class=top><div class=row1><button class=back onclick=closeBr()>&lsaquo; Back to voting</button><input id=q type=search placeholder='Search games' autocomplete=off oninput=rend()></div>
<div class=tabs><button id=tp onclick=tab(0)>PACKS</button><button id=tg onclick=tab(1) class=on>GAMES</button></div><div class=chips id=ch></div><div class=so id=so></div></div><div class=list id=bl></div></div>
<div id=sh onclick='if(event.target==this)closeSh()'><div class=sheet id=sc></div></div><div class=toast id=to></div><div id=nm><div class=nmb><h2>What is your name?</h2><p>It shows next to your votes, like in a Jackbox game.</p><input id=nmi maxlength=12 autocomplete=off placeholder=NAME onkeydown=""if(event.key=='Enter')saveName()""><div id=nme></div><button class='big y' onclick=saveName()>Join the vote</button></div></div>
<script>
var id;try{id=localStorage.getItem('bgid')}catch(e){}if(!id){id=Math.random().toString(36).slice(2)+Date.now().toString(36);try{localStorage.setItem('bgid',id)}catch(e){}}
var sig='',cur=null,cat=null,catv=-1,view=1,pack=-1,cats=[],brOpen=false,bsort=0,fitOnly=false,lsort=0,askedName=false,nameOpen=false;
function $(x){return document.getElementById(x)}
function esc(s){return String(s).replace(/[&<>""']/g,function(c){return{'&':'&amp;','<':'&lt;','>':'&gt;','""':'&quot;',""'"":'&#39;'}[c]})}
function norm(s){return String(s).toLowerCase().replace(/[^a-z0-9]/g,'')}
function img(src){return ""<img loading=lazy data-n=0 src='""+src+""' onerror='retry(this)' alt=''>""}
function retry(el){var n=+el.getAttribute('data-n');if(n>8)return;el.setAttribute('data-n',n+1);setTimeout(function(){var s=el.src.split('&x=')[0];el.src=s+'&x='+Date.now()},900+n*500)}
function toast(m){var t=$('to');t.textContent=m;t.style.display='block';clearTimeout(t.h);t.h=setTimeout(function(){t.style.display='none'},2600)}
function myName(){try{return localStorage.getItem('bgname')||''}catch(e){return ''}}
function askName(){nameOpen=true;$('nmi').value=(cur&&cur.me)||myName();$('nm').style.display='flex';setTimeout(function(){$('nmi').focus()},50)}
function saveName(){var v=$('nmi').value.trim();if(!v){$('nme').textContent='Type a name first.';return}
fetch('/n?id='+id+'&name='+encodeURIComponent(v)).then(function(r){return r.json()}).then(function(r){if(r.ok){try{localStorage.setItem('bgname',v)}catch(e){}nameOpen=false;$('nm').style.display='none';$('nme').textContent='';tick()}else $('nme').textContent=r.why}).catch(function(){$('nme').textContent='Could not reach the launcher.'})}
function build(d){var l=$('l');l.innerHTML=d.n.length?'':'<div class=empty>No games on the list yet.<br>Suggest one, then everyone votes.</div>';for(var i=0;i<d.n.length;i++){var b=document.createElement('div');b.className='c';b.id='c'+i;
b.innerHTML=img('/i?n='+i+'&r='+d.r+'&g='+d.c[i])+'<span><b class=nm>'+esc(d.n[i])+'</b>'+(d.s[i]=='2'?'<i class=tag>YOUR IDEA</i>':'')+'<small>'+esc(d.k[i])+'</small>'+(d.d[i]?'<em>'+esc(d.d[i])+'</em>':'')+'</span><div class=side><b class=n id=n'+i+'>0</b><button class=vx id=x'+i+'>VETO</button></div>';
(function(k){b.onclick=function(e){if(e.target&&e.target.className.indexOf('vx')>=0)return;vote(k)};b.querySelector('.vx').onclick=function(e){e.stopPropagation();veto(k)}})(i);l.appendChild(b)}}
function vote(i){if(!cur||cur.p!=0)return;if(cur.vt[i]>0){toast('That game was vetoed this round');return}cur.m=i;draw(cur);fetch('/v?id='+id+'&c='+i).then(function(r){return r.json()}).then(function(r){if(!r.ok)toast(r.why);tick()},tick)}
function veto(i){if(!cur||cur.p!=0)return;fetch('/x?id='+id+'&c='+i).then(function(r){return r.json()}).then(function(r){if(r.ok)toast(r.off?'Veto taken back':'Vetoed! Nobody can win with that game this round');else toast(r.why);tick()}).catch(function(){toast('Could not reach the launcher')})}
function setLs(v){lsort=v;$('ls0').className=v==0?'on':'';$('ls1').className=v==1?'on':'';if(cur)draw(cur)}
function draw(d){if(d.x){$('t').textContent='You were removed';$('s').textContent='The host removed this phone from the vote.';$('l').innerHTML='';$('sug').disabled=true;$('who').style.display='none';return}
if(!d.me&&!nameOpen&&!askedName){askedName=true;var saved=myName();if(saved){fetch('/n?id='+id+'&name='+encodeURIComponent(saved)).then(function(r){return r.json()}).then(function(r){if(!r.ok)askName();tick()})}else askName()}
$('who').style.display='block';$('who').innerHTML=(d.me?'You are <b>'+esc(d.me)+'</b> <a onclick=askName()>change</a>':'<a onclick=askName()>Pick a name</a>')+(d.pp.length?'<br><span>Here: '+d.pp.map(esc).join(', ')+'</span>':'');
var s2=d.r+'|'+d.c.join(',')+'|'+d.s.join('');if(s2!=sig){sig=s2;build(d)}var t=$('t'),s=$('s');
$('lsr').style.display=d.n.length>1&&d.p==0?'flex':'none';
var order=[];for(var i=0;i<d.n.length;i++)order.push(i);if(lsort==1)order.sort(function(a,b){return (d.vc[b]-d.vc[a])||(a-b)});
for(var j=0;j<order.length;j++){var i=order[j],b=$('c'+i);if(!b)continue;b.style.order=j;var on=(d.p==0&&d.m==i)||(d.p>=1&&d.w==i);var tied=d.t.indexOf(i)>=0;var vet=d.vt[i]>0;
b.className='c'+(on?' on':'')+(d.p==0&&d.m==i?' me':'')+(vet&&d.p==0?' vet':'')+(d.p>=1&&!on&&!(d.w<0&&tied)?' off':'');
var n=$('n'+i);if(n){n.textContent=vet?'':d.vc[i]+(d.vc[i]==1?' vote':' votes');}
var x=$('x'+i);if(x){x.style.display=d.p==0&&d.s[i]!='2'&&(d.mv<0||d.mv==i)?'inline-block':'none';x.textContent=d.mv==i?'UNDO VETO':'VETO';x.className='vx'+(d.mv==i?' mine':'')}}
var open=d.p==0;$('sug').disabled=!open;$('sug').textContent=d.s.indexOf(2)>=0?'Change my suggestion':'+ Suggest a game';
if(d.p==0){t.textContent='Vote for the next game';s.textContent=!d.n.length?'Everyone suggests games, then votes.':d.m>=0?'Voted! You can change it, or suggest another game.':d.mv>=0?'Veto used. Now tap a game to vote for it.':'Tap a game to vote for it. One veto each per round.'}
else if(d.p==1&&d.w>=0){t.textContent='Up next: '+d.n[d.w];s.textContent='Get ready!'}
else if(d.p==1){t.textContent='Picking a game...';s.textContent='The launcher is choosing between your picks.'}
else{t.textContent='Voting is closed';s.textContent='Thanks for voting.'}
if(d.cv!=catv&&brOpen)loadCat()}
function tick(){fetch('/s?id='+id,{cache:'no-store'}).then(function(r){return r.json()}).then(function(d){cur=d;draw(d)}).catch(function(){$('s').textContent='Reconnecting...'})}
setInterval(tick,1000);tick();
function loadCat(){return fetch('/l',{cache:'no-store'}).then(function(r){return r.json()}).then(function(c){cat=c;catv=c.v;cats=[];c.g.forEach(function(g){g.k=norm(g.n);g.t.forEach(function(x){if(cats.indexOf(x)<0)cats.push(x)})});chips();rend()})}
function openBr(){if(cur&&cur.p!=0)return;brOpen=true;$('br').style.display='block';document.body.style.overflow='hidden';if(!cat||catv!=(cur?cur.cv:catv))loadCat();else rend()}
function closeBr(){brOpen=false;$('br').style.display='none';document.body.style.overflow=''}
var cf=[];function chips(){var h='';cats.forEach(function(x,i){h+='<button class=""'+(cf.indexOf(x)>=0?'on':'')+'"" onclick=""chip('+i+')"">'+esc(x.toUpperCase())+'</button>'});$('ch').innerHTML=h;
var sn=['FITS FIRST','A TO Z','BY PACK','SHORTEST'],k='';sn.forEach(function(x,i){k+='<button class=""'+(bsort==i?'on':'')+'"" onclick=""setBs('+i+')"">'+x+'</button>'});k+='<i></i><button class=""'+(fitOnly?'on':'')+'"" onclick=""fitOnly=!fitOnly;chips();rend()"">FITS TONIGHT ONLY</button>';$('so').innerHTML=k}
function setBs(i){bsort=i;chips();rend()}
function chip(i){var x=cats[i],k=cf.indexOf(x);if(k>=0)cf.splice(k,1);else cf.push(x);chips();rend()}
function tab(v){view=v;pack=-1;$('tp').className=v==0?'on':'';$('tg').className=v==1?'on':'';rend();$('br').scrollTop=0}
function okG(g){if(fitOnly&&!g.f)return false;if(cf.length){var any=false;for(var i=0;i<cf.length;i++)if(g.t.indexOf(cf[i])>=0)any=true;if(!any)return false}return true}
function cmp(a,b){var x=a.g,y=b.g;if(bsort==1)return x.n.localeCompare(y.n);if(bsort==2)return (x.p-y.p)||x.n.localeCompare(y.n);if(bsort==3)return ((x.mi||999)-(y.mi||999))||x.n.localeCompare(y.n);return (y.f-x.f)||(a.i-b.i)}
function rows(list){var h='';list.sort(cmp);list.forEach(function(o){var g=o.g;h+=""<button class='r""+(g.f?'':' no')+""' onclick='sheet(""+o.i+"")'>""+img('/g?n='+o.i)+'<span>'+esc(g.n)+'<small>'+esc(cat.p[g.p])+(g.l?'  •  '+esc(g.l):'')+'</small></span></button>'});return h||""<p class=s>Nothing matches. Try another word or filter.</p>""}
function rend(){if(!cat){$('bl').innerHTML='<p class=s>Loading games...</p>';return}var q=norm($('q').value),h='';
if(q||view==1||pack>=0){var list=[];cat.g.forEach(function(g,i){if((pack<0||g.p==pack)&&(!q||g.k.indexOf(q)>=0||norm(cat.p[g.p]).indexOf(q)>=0)&&okG(g))list.push({g:g,i:i})});
if(pack>=0&&!q)h+=""<div class=hd><button class=back onclick='pack=-1;rend()'>&lsaquo; All packs</button>&nbsp; ""+esc(cat.p[pack])+'</div>';h+=rows(list)}
else{h='<div class=packs>';cat.p.forEach(function(p,i){var n=cat.g.filter(function(g){return g.p==i&&okG(g)}).length;if(!n)return;h+=""<button class=pk onclick='pack=""+i+"";rend();document.getElementById(&quot;br&quot;).scrollTop=0'>""+img('/k?n='+i)+esc(p)+'<small style=""display:block;color:#c4b5f0;font-weight:500;font-size:12px;margin-top:2px"">'+n+(n==1?' game':' games')+'</small></button>'});h+='</div>'}
$('bl').innerHTML=h}
function sheet(i){var g=cat.g[i],h=img('/g?n='+i)+'<h2>'+esc(g.n)+'</h2><div class=m>'+esc(cat.p[g.p])+(g.l?'  •  '+esc(g.l):'')+'</div>';g.t.forEach(function(x){h+='<span class=tg>'+esc(x.toUpperCase())+'</span>'});
if(g.d)h+='<div class=d>'+esc(g.d)+'</div>';if(!g.f)h+='<div class=note>This one is for '+esc(g.pl)+', so it may not fit everyone here.</div>';
var at=cur?cur.c.indexOf(i):-1;h+=""<button class='big ""+(at>=0?'y':'')+""' onclick='""+(at>=0?'closeSh();closeBr();vote('+at+')':'sug('+i+')')+""'>""+(at>=0?'Already on the list: vote for it':'Suggest this game')+""</button><div style='height:8px'></div><button class='big g' onclick='closeSh()'>Keep looking</button>"";
$('sc').innerHTML=h;$('sh').style.display='flex'}
function closeSh(){$('sh').style.display='none'}
function sug(i){fetch('/a?id='+id+'&g='+i).then(function(r){return r.json()}).then(function(r){if(r.ok){closeSh();closeBr();toast(r.was?'Already on the list: vote for it there':'Added! Now everyone votes, you too');tick();scrollTo(0,0)}else toast(r.why)}).catch(function(){toast('Could not reach the launcher')})}
</script></body></html>";
    }
}
