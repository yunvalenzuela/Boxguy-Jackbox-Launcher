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
        static volatile string themedPage;
        public static void Retheme()
        {
            string p = System.Text.RegularExpressions.Regex.Replace(Page, "#([0-9a-fA-F]{6})\\b", m =>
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
            p = p.Replace("</style></head><body>", extra + "</style></head><body class='" + cls + "'>");
            themedPage = p;
        }
        public sealed class CatGame { public string Name, Line, Desc, Players; public int Pack; public string[] Tags; public bool Fits; }
        public readonly object Sync = new object();
        public int Phase;              // 0 voting, 1 result shown, 2 closed
        public int Round;              // goes up when the choices start over (phones rebuild their list)
        public List<CatGame> Cat = new List<CatGame>(); public string[] CatPacks = new string[0]; public string CatJson = "{}"; public int CatVer;
        public byte[][] GameThumbs = new byte[0][], PackThumbs = new byte[0][]; // filled in a few at a time by the launcher
        public List<int> Choices = new List<int>();          // catalog index of each choice, in order
        public List<string> SuggestedBy = new List<string>(); // per choice: the phone that suggested it (null: the launcher's pick)
        public readonly Dictionary<string, int> Votes = new Dictionary<string, int>(); // phone id -> choice
        public readonly HashSet<string> Seen = new HashSet<string>(); // phones that opened the page
        public int Winner = -1; public int[] Tied = new int[0];
        public int Version;            // anything a phone did (the launcher redraws when it changes)
        public int MaxChoices = 8;
        public string Url, Error;
        TcpListener listener; System.Threading.Thread th; volatile bool stop;

        public bool Start()
        {
            var ip = LanAddress();
            if (ip == null) { Error = "This PC does not seem to be on a network. Connect it to Wi-Fi or a cable."; return false; }
            foreach (int port in new[] { 8737, 8738, 8739, 8080, 8081, 0 })
            {
                try
                {
                    listener = new TcpListener(IPAddress.Any, port);
                    listener.Start();
                    int real = ((IPEndPoint)listener.LocalEndpoint).Port;
                    Url = "http://" + ip + ":" + real;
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
                    if (path == "/" || path == "/index.html") Send(st, "text/html; charset=utf-8", Encoding.UTF8.GetBytes(themedPage ?? Page));
                    else if (path == "/s") Send(st, "application/json", Encoding.UTF8.GetBytes(State(id)));
                    else if (path == "/l") { string j; lock (Sync) j = CatJson; Send(st, "application/json", Encoding.UTF8.GetBytes(j)); }
                    else if (path == "/v")
                    {
                        int ch = num("c");
                        lock (Sync) { if (Phase == 0 && id != null && ch >= 0 && ch < Choices.Count) { Votes[id] = ch; Version++; } }
                        Send(st, "application/json", Encoding.UTF8.GetBytes("{\"ok\":1}"));
                    }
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
                Version++;
                return "{\"ok\":1,\"c\":" + slot + "}";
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
                  .Append(",\"t\":[").Append(string.Join(",", (g.Tags ?? new string[0]).Select(J))).Append("],\"f\":").Append(g.Fits ? 1 : 0).Append(",\"pl\":").Append(J(g.Players)).Append('}');
            }
            return sb.Append("]}").ToString();
        }
        string State(string id)
        {
            lock (Sync)
            {
                if (id != null && Seen.Add(id)) Version++;
                int mine; if (id == null || !Votes.TryGetValue(id, out mine)) mine = -1;
                var sb = new StringBuilder();
                sb.Append("{\"p\":").Append(Phase).Append(",\"r\":").Append(Round).Append(",\"m\":").Append(mine).Append(",\"w\":").Append(Winner).Append(",\"cv\":").Append(CatVer);
                sb.Append(",\"c\":[").Append(string.Join(",", Choices)).Append("]");
                sb.Append(",\"s\":[").Append(string.Join(",", SuggestedBy.Select(x => x == null ? "0" : x == id ? "2" : "1"))).Append("]"); // 1 a player's idea, 2 yours
                sb.Append(",\"n\":[").Append(string.Join(",", Choices.Select(ci => J(Cat[ci].Name)))).Append("]");
                sb.Append(",\"k\":[").Append(string.Join(",", Choices.Select(ci => J(CatPacks[Cat[ci].Pack] + (Cat[ci].Line.Length > 0 ? "  •  " + Cat[ci].Line : ""))))).Append("]");
                sb.Append(",\"d\":[").Append(string.Join(",", Choices.Select(ci => J(Cat[ci].Desc)))).Append("]");
                sb.Append(",\"t\":[").Append(string.Join(",", Tied)).Append("]}");
                return sb.ToString();
            }
        }
        public void Dispose() { stop = true; try { if (listener != null) listener.Stop(); } catch { } }

        const string Page = @"<!doctype html><html><head><meta charset=utf-8><meta name=viewport content='width=device-width,initial-scale=1,maximum-scale=1'><title>Vote: next game</title><style>
*{box-sizing:border-box}body{margin:0;background:#1b1036;color:#fff;font-family:system-ui,-apple-system,'Segoe UI',Roboto,sans-serif;-webkit-tap-highlight-color:transparent}
h1{font-size:23px;color:#ffd23f;margin:20px 14px 4px;letter-spacing:.4px;font-weight:900;text-align:center}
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
.sheet h2{margin:12px 0 2px;font-size:22px}.sheet .m{color:#c4b5f0;font-size:14px}.sheet .d{color:#e4dcff;font-size:15px;line-height:1.4;margin:10px 0 14px}
.sheet .tg{display:inline-block;border-radius:99px;padding:3px 10px;font-size:11px;font-weight:900;margin:8px 5px 0 0;background:#3b2b6e;color:#fff}
.note{color:#ff8fb8;font-size:13px;margin:-6px 0 12px}
.empty{text-align:center;color:#c4b5f0;font-size:15px;line-height:1.5;padding:28px 12px;border:2px dashed #3b2b6e;border-radius:16px;margin:10px 0}
.hdr{background:linear-gradient(#3b1a7a,#170c2e);padding:14px 12px 0;text-align:center;overflow:hidden}
.hdr i{display:block;font-style:normal;color:#ffd23f;font-size:10px;font-weight:900;letter-spacing:4px}
.hdr b{display:block;color:#fff;font-size:24px;font-weight:900;letter-spacing:.3px;margin:3px 0 10px;text-shadow:2px 2px 0 #ff3c8e,0 0 14px rgba(255,60,142,.45)}
.bulbs{height:12px;background:radial-gradient(circle,#fff6d0 0,#ffd23f 2.5px,transparent 3.5px) 0 50%/16px 12px repeat-x}
body.d1 .bulbs{height:2px;background:#ffd23f;opacity:.6}body.d2 .bulbs{height:12px;background:rgba(214,170,96,.6);border-top:2px solid rgba(255,236,190,.3)}
body.d3 .bulbs{background:radial-gradient(circle,#ff4646 3px,transparent 3.5px) 0 50%/64px 12px repeat-x,radial-gradient(circle,#46dc6e 3px,transparent 3.5px) 16px 50%/64px 12px repeat-x,radial-gradient(circle,#ffd23f 3px,transparent 3.5px) 32px 50%/64px 12px repeat-x,radial-gradient(circle,#50a0ff 3px,transparent 3.5px) 48px 50%/64px 12px repeat-x}
body.d4 .bulbs{height:8px;background:url(""data:image/svg+xml,%3Csvg xmlns='http://www.w3.org/2000/svg' width='40' height='8'%3E%3Cpath d='M0 4 Q10 0 20 4 T40 4' fill='none' stroke='%23fff6d0' stroke-width='2'/%3E%3C/svg%3E"") repeat-x}
body.d6 .bulbs{animation:fl 2.6s steps(1) infinite}@keyframes fl{0%{opacity:.45}8%{opacity:1}11%{opacity:.25}14%{opacity:.9}20%,100%{opacity:.45}}
body.d7 .bulbs{display:none}body.d8 .bulbs{height:9px;background:linear-gradient(#5ca83a 55%,#704e30 55%)}body.d7 .hdr{padding-bottom:4px}
body.pt .hdr b{text-shadow:none}body.ng .hdr b{text-shadow:2px 2px 0 #ff3c8e}
.toast{position:fixed;left:50%;top:16px;transform:translateX(-50%);background:#ffd23f;color:#1b1036;font-weight:900;padding:10px 16px;border-radius:99px;font-size:14px;display:none;z-index:9;max-width:90%;text-align:center}
</style></head><body>
<div class=hdr><i>COMPLETE COLLECTION LAUNCHER</i><b>THE JACKBOX PARTY PACK</b><div class=bulbs></div></div>
<div class=wrap><h1 id=t>Vote for the next game</h1><p class=s id=s>Connecting...</p><div id=l></div></div>
<div class=bar><button class=big id=sug onclick=openBr()>+ Suggest a game</button></div>
<div id=br><div class=top><div class=row1><button class=back onclick=closeBr()>&lsaquo; Back to voting</button><input id=q type=search placeholder='Search games' autocomplete=off oninput=rend()></div>
<div class=tabs><button id=tp onclick=tab(0)>PACKS</button><button id=tg onclick=tab(1) class=on>GAMES</button></div><div class=chips id=ch></div></div><div class=list id=bl></div></div>
<div id=sh onclick='if(event.target==this)closeSh()'><div class=sheet id=sc></div></div><div class=toast id=to></div>
<script>
var id;try{id=localStorage.getItem('bgid')}catch(e){}if(!id){id=Math.random().toString(36).slice(2)+Date.now().toString(36);try{localStorage.setItem('bgid',id)}catch(e){}}
var sig='',cur=null,cat=null,catv=-1,view=1,pack=-1,cats=[],brOpen=false;
function $(x){return document.getElementById(x)}
function esc(s){return String(s).replace(/[&<>""']/g,function(c){return{'&':'&amp;','<':'&lt;','>':'&gt;','""':'&quot;',""'"":'&#39;'}[c]})}
function norm(s){return String(s).toLowerCase().replace(/[^a-z0-9]/g,'')}
function img(src){return ""<img loading=lazy data-n=0 src='""+src+""' onerror='retry(this)' alt=''>""}
function retry(el){var n=+el.getAttribute('data-n');if(n>8)return;el.setAttribute('data-n',n+1);setTimeout(function(){var s=el.src.split('&x=')[0];el.src=s+'&x='+Date.now()},900+n*500)}
function toast(m){var t=$('to');t.textContent=m;t.style.display='block';clearTimeout(t.h);t.h=setTimeout(function(){t.style.display='none'},2600)}
function build(d){var l=$('l');l.innerHTML=d.n.length?'':'<div class=empty>No games on the list yet.<br>Suggest one, then everyone votes.</div>';for(var i=0;i<d.n.length;i++){var b=document.createElement('button');b.className='c';b.id='c'+i;
b.innerHTML=img('/i?n='+i+'&r='+d.r+'&g='+d.c[i])+'<span>'+esc(d.n[i])+(d.s[i]=='2'?'<i class=tag>YOUR IDEA</i>':'')+'<small>'+esc(d.k[i])+'</small>'+(d.d[i]?'<em>'+esc(d.d[i])+'</em>':'')+'</span>';
(function(k){b.onclick=function(){vote(k)}})(i);l.appendChild(b)}}
function vote(i){if(!cur||cur.p!=0)return;cur.m=i;draw(cur);fetch('/v?id='+id+'&c='+i).then(tick,tick)}
function draw(d){var s2=d.r+'|'+d.c.join(',')+'|'+d.s.join('');if(s2!=sig){sig=s2;build(d)}var t=$('t'),s=$('s');
for(var i=0;i<d.n.length;i++){var b=$('c'+i);if(!b)continue;var on=(d.p==0&&d.m==i)||(d.p>=1&&d.w==i);var tied=d.t.indexOf(i)>=0;b.className='c'+(on?' on':'')+(d.p==0&&d.m==i?' me':'')+(d.p>=1&&!on&&!(d.w<0&&tied)?' off':'')}
var open=d.p==0;$('sug').disabled=!open;$('sug').textContent=d.s.indexOf(2)>=0?'Change my suggestion':'+ Suggest a game';
if(d.p==0){t.textContent='Vote for the next game';s.textContent=!d.n.length?'Everyone suggests games, then votes.':d.m>=0?'Voted! You can change it, or suggest another game.':'Tap a game to vote for it, or suggest another.'}
else if(d.p==1&&d.w>=0){t.textContent='Up next: '+d.n[d.w];s.textContent='Get ready!'}
else if(d.p==1){t.textContent='Picking a game...';s.textContent='The launcher is choosing between your picks.'}
else{t.textContent='Voting is closed';s.textContent='Thanks for voting.'}
if(d.cv!=catv&&brOpen)loadCat()}
function tick(){fetch('/s?id='+id,{cache:'no-store'}).then(function(r){return r.json()}).then(function(d){cur=d;draw(d)}).catch(function(){$('s').textContent='Reconnecting...'})}
setInterval(tick,1000);tick();
function loadCat(){return fetch('/l',{cache:'no-store'}).then(function(r){return r.json()}).then(function(c){cat=c;catv=c.v;cats=[];c.g.forEach(function(g){g.k=norm(g.n);g.t.forEach(function(x){if(cats.indexOf(x)<0)cats.push(x)})});chips();rend()})}
function openBr(){if(cur&&cur.p!=0)return;brOpen=true;$('br').style.display='block';document.body.style.overflow='hidden';if(!cat||catv!=(cur?cur.cv:catv))loadCat();else rend()}
function closeBr(){brOpen=false;$('br').style.display='none';document.body.style.overflow=''}
var cf=[];function chips(){var h='';cats.forEach(function(x,i){h+='<button class=""'+(cf.indexOf(x)>=0?'on':'')+'"" onclick=""chip('+i+')"">'+esc(x.toUpperCase())+'</button>'});$('ch').innerHTML=h}
function chip(i){var x=cats[i],k=cf.indexOf(x);if(k>=0)cf.splice(k,1);else cf.push(x);chips();rend()}
function tab(v){view=v;pack=-1;$('tp').className=v==0?'on':'';$('tg').className=v==1?'on':'';rend();$('br').scrollTop=0}
function okG(g){if(cf.length){var any=false;for(var i=0;i<cf.length;i++)if(g.t.indexOf(cf[i])>=0)any=true;if(!any)return false}return true}
function rows(list){var h='';list.sort(function(a,b){return (b.g.f-a.g.f)});list.forEach(function(o){var g=o.g;h+=""<button class='r""+(g.f?'':' no')+""' onclick='sheet(""+o.i+"")'>""+img('/g?n='+o.i)+'<span>'+esc(g.n)+'<small>'+esc(cat.p[g.p])+(g.l?'  •  '+esc(g.l):'')+'</small></span></button>'});return h||""<p class=s>Nothing matches. Try another word or category.</p>""}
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
