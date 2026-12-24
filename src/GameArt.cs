// Game pictures and descriptions read from the Jackbox Megapicker.

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Text;

namespace JackboxPartyLauncher
{
    // =====================================================================
    // Windows helpers
    // =====================================================================
    // Jackbox's own game and pack list, read from the Megapicker and kept in data\games\covers\catalog.txt.
    // Used for games and packs the launcher does not know yet (new packs in the future).
    static class MpCatalog
    {
        public class G { public string Title, Norm, Desc; public string[] Types = new string[0]; public bool Solo, Team; public int Min, Max, Minutes; public int[] Products = new int[0]; }
        public class P { public int Id; public string Title, Type, SteamId; public DateTime Release; }
        public static List<G> Games = new List<G>();
        public static List<P> Packs = new List<P>();
        public static string File { get { return Path.Combine(MegapickerArt.ArtDir, "catalog.txt"); } }
        static Dictionary<string, G> byNorm = new Dictionary<string, G>();

        static readonly Dictionary<string, string> typeNames = new Dictionary<string, string>
        { {"trivia","Trivia"}, {"drawing","Drawing"}, {"writing","Writing"}, {"sound","Sound"}, {"puzzle","Puzzle"}, {"deception","Deception"},
          {"strategy","Strategy"}, {"rolePlay","Role Play"}, {"speaking","Speaking"}, {"action","Action"} };

        public static string[] TagsOf(G g)
        {
            var t = g.Types.Select(x => typeNames.ContainsKey(x) ? typeNames[x] : x).ToList();
            if (g.Solo) t.Add("Solo Play");
            if (g.Team) t.Add("Team Play");
            return t.ToArray();
        }

        public static G Find(string norm)
        {
            G g;
            if (byNorm.TryGetValue(norm, out g)) return g;
            if (norm == "quiplashxl" && byNorm.TryGetValue("quiplash", out g)) return g;
            return null;
        }

        public static P PackForSteam(string steamId) { return Packs.FirstOrDefault(x => x.SteamId == steamId); }
        public static List<G> GamesOf(int productId) { return Games.Where(x => x.Products.Contains(productId)).ToList(); }

        // ---- reading Jackbox's catalog out of main.js
        static string Esc(string v) { return (v ?? "").Replace("\t", " ").Replace("\r", " ").Replace("\n", " "); }
        static string Unjs(string v)
        {
            return System.Text.RegularExpressions.Regex.Replace(v ?? "", @"\\u([0-9a-fA-F]{4})", m => ((char)Convert.ToInt32(m.Groups[1].Value, 16)).ToString())
                .Replace("\\\"", "\"").Replace("\\'", "'").Replace("\\n", " ");
        }

        public static void Extract(string mainJs)
        {
            var sb = new StringBuilder();
            var RX = new Func<string, string, string>((text, pat) => { var m = System.Text.RegularExpressions.Regex.Match(text, pat); return m.Success ? m.Groups[1].Value : ""; });
            var starts = System.Text.RegularExpressions.Regex.Matches(mainJs, "\\{id:(\\d+),title:\"((?:[^\"\\\\]|\\\\.)*)\",");
            for (int i = 0; i < starts.Count; i++)
            {
                var m = starts[i];
                int end = i + 1 < starts.Count ? starts[i + 1].Index : Math.Min(mainJs.Length, m.Index + 6000);
                string e = mainJs.Substring(m.Index, Math.Min(end - m.Index, 6000));
                string title = Unjs(m.Groups[2].Value);
                string type = RX(e, "^\\{id:\\d+,title:\"(?:[^\"\\\\]|\\\\.)*\",type:\"(\\w+)\"");
                if (type.Length > 0)
                {
                    // a product: pack, standalone game, bundle or soundtrack
                    string sid = RX(e, "steamId:([0-9.e]+)");
                    long sidN; double sidD;
                    if (!long.TryParse(sid, out sidN) && double.TryParse(sid, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out sidD)) sidN = (long)sidD; // 2652e3
                    sb.Append("P\t").Append(m.Groups[1].Value).Append('\t').Append(Esc(title)).Append('\t').Append(type).Append('\t').Append(sidN)
                      .Append('\t').Append(RX(e, "releaseDate:\"([^\"]+)\"")).Append("\n");
                    continue;
                }
                if (e.IndexOf("minPlayerCount", StringComparison.Ordinal) < 0) continue; // not a game
                string types = string.Join(",", System.Text.RegularExpressions.Regex.Matches(RX(e, "types:\\[([^\\]]*)\\]"), "\"(\\w+)\"").Cast<System.Text.RegularExpressions.Match>().Select(x => x.Groups[1].Value).ToArray());
                string feats = RX(e, "features:\\[([^\\]]*)\\]");
                sb.Append("G\t").Append(Esc(title)).Append('\t').Append(types).Append('\t').Append(feats.Contains("\"singlePlayer\"") ? 1 : 0)
                  .Append('\t').Append(feats.Contains("\"teamWork\"") ? 1 : 0).Append('\t').Append(RX(e, "minPlayerCount:(\\d+)")).Append('\t').Append(RX(e, "maxPlayerCount:(\\d+)"))
                  .Append('\t').Append(RX(e, "duration:(\\d+)")).Append('\t').Append(RX(e, "products:\\[([\\d,]*)\\]"))
                  .Append('\t').Append(Esc(Unjs(RX(e, "description:\\{en:\"((?:[^\"\\\\]|\\\\.)*)\"")))).Append("\n");
            }
            Directory.CreateDirectory(MegapickerArt.ArtDir);
            System.IO.File.WriteAllText(File, sb.ToString(), new UTF8Encoding(false));
        }

        public static void Load()
        {
            var games = new List<G>(); var packs = new List<P>(); var map = new Dictionary<string, G>();
            try
            {
                if (System.IO.File.Exists(File))
                    foreach (var line in System.IO.File.ReadAllLines(File))
                    {
                        var f = line.Split('\t');
                        int n;
                        if (f[0] == "G" && f.Length >= 10)
                        {
                            var g = new G { Title = f[1], Norm = Search.Norm(f[1]), Types = f[2].Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries),
                                Solo = f[3] == "1", Team = f[4] == "1", Desc = f[9],
                                Products = f[8].Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries).Select(x => int.TryParse(x, out n) ? n : -1).ToArray() };
                            int.TryParse(f[5], out g.Min); int.TryParse(f[6], out g.Max); int.TryParse(f[7], out g.Minutes);
                            games.Add(g);
                            if (!map.ContainsKey(g.Norm)) map[g.Norm] = g;
                        }
                        else if (f[0] == "P" && f.Length >= 6)
                        {
                            var p = new P { Title = f[2], Type = f[3], SteamId = f[4] };
                            int.TryParse(f[1], out p.Id);
                            DateTime.TryParse(f[5], System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.AdjustToUniversal, out p.Release);
                            packs.Add(p);
                        }
                    }
            }
            catch (Exception ex) { Paths.Log(ex, "game catalog"); }
            Games = games; Packs = packs; byNorm = map;
        }
    }

    // Game art from the user's own Jackbox Megapicker install: its app.asar holds a background and a logo
    // for every game. They are combined into one tile picture per game in data\games\covers.
    static class MegapickerArt
    {
        // data\games\covers (an older data\games\megapicker folder is moved over once)
        static bool artMoved;
        public static string ArtDir
        {
            get
            {
                string d = Path.Combine(Paths.GameArt, "covers");
                if (!artMoved)
                {
                    artMoved = true;
                    try
                    {
                        string old = Path.Combine(Paths.GameArt, "megapicker");
                        if (Directory.Exists(old) && !Directory.Exists(d)) { Directory.Move(old, d); Paths.Trace("game art folder migrated to covers"); }
                        else if (Directory.Exists(old) && Directory.Exists(d))
                        {
                            foreach (var f in Directory.GetFiles(old)) { string t = Path.Combine(d, Path.GetFileName(f)); if (!File.Exists(t)) File.Move(f, t); }
                            if (Directory.GetFileSystemEntries(old).Length == 0) Directory.Delete(old);
                        }
                    }
                    catch (Exception ex) { Paths.Log(ex, "rename game art folder"); }
                }
                return d;
            }
        }

        public static string FindAsar(string baseDir)
        {
            var cands = new List<string>();
            try
            {
                string hint = Path.Combine(Paths.Data, "megapicker.txt"); // optional: path written by the user
                if (File.Exists(hint)) cands.Add(File.ReadAllText(hint).Trim().Trim('"'));
            }
            catch { }
            const string rel = @"steamapps\common\The Jackbox Megapicker\resources\app.asar";
            var libs = new List<string>();
            foreach (var key in new[] { @"HKEY_CURRENT_USER\Software\Valve\Steam", @"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Valve\Steam", @"HKEY_LOCAL_MACHINE\SOFTWARE\Valve\Steam" })
                foreach (var name in new[] { "SteamPath", "InstallPath" })
                    try { var v = Microsoft.Win32.Registry.GetValue(key, name, null) as string; if (!string.IsNullOrEmpty(v)) libs.Add(v.Replace('/', '\\')); } catch { }
            libs.Add(@"C:\Program Files (x86)\Steam");
            foreach (var lib in libs.ToArray())
            {
                try
                {
                    string vdf = Path.Combine(lib, @"steamapps\libraryfolders.vdf");
                    if (!File.Exists(vdf)) continue;
                    foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(File.ReadAllText(vdf), "\"path\"\\s+\"([^\"]+)\""))
                        libs.Add(m.Groups[1].Value.Replace(@"\\", @"\"));
                }
                catch { }
            }
            foreach (var lib in libs) cands.Add(Path.Combine(lib, rel));
            cands.Add(Path.Combine(baseDir, @"The Jackbox Megapicker\resources\app.asar"));
            cands.Add(Path.Combine(baseDir, @"Megapicker\resources\app.asar"));
            foreach (var c in cands) try { if (!string.IsNullOrEmpty(c) && File.Exists(c)) return c; } catch { }
            return null;
        }

        // true when the pictures are missing or the Megapicker changed since the last import
        public static bool NeedsImport(string asar)
        {
            try
            {
                if (!File.Exists(Path.Combine(ArtDir, "catalog.txt"))) return true; // older copies lack Jackbox's game list
                string stamp = Path.Combine(ArtDir, "source.txt");
                string now = asar + "|" + new FileInfo(asar).Length + "|" + File.GetLastWriteTimeUtc(asar).Ticks;
                return !File.Exists(stamp) || File.ReadAllText(stamp) != now;
            }
            catch { return true; }
        }

        static string Norm(string s) { return Search.Norm(s); }

        // returns how many game pictures were written
        // a stream can hand back fewer bytes than asked for; keep reading until all of them are in
        static void ReadFull(Stream s, byte[] buf, int count) { int got = 0, n; while (got < count && (n = s.Read(buf, got, count - got)) > 0) got += n; if (got < count) throw new InvalidDataException("the file ended early"); }
        public static int Import(string asar, List<string> ourGames)
        {
            Directory.CreateDirectory(ArtDir);
            int written = 0;
            using (var fs = new FileStream(asar, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            {
                var head = new byte[16];
                ReadFull(fs, head, 16);
                long hs = BitConverter.ToUInt32(head, 4), jl = BitConverter.ToUInt32(head, 12);
                if (jl <= 0 || jl > 50000000) throw new InvalidDataException("not an app.asar file");
                var hj = new byte[jl]; ReadFull(fs, hj, (int)jl);
                string header = Encoding.UTF8.GetString(hj);
                long dataBase = 8 + hs;
                Func<string, byte[]> file = name =>
                {
                    var m = System.Text.RegularExpressions.Regex.Match(header, "\"" + System.Text.RegularExpressions.Regex.Escape(name) + "\":\\{\"size\":(\\d+),\"offset\":\"(\\d+)\"");
                    if (!m.Success) return null;
                    int size = int.Parse(m.Groups[1].Value); long off = long.Parse(m.Groups[2].Value);
                    var buf = new byte[size];
                    fs.Seek(dataBase + off, SeekOrigin.Begin);
                    int got = 0; while (got < size) { int r = fs.Read(buf, got, size - got); if (r <= 0) break; got += r; }
                    return buf;
                };
                var im = System.Text.RegularExpressions.Regex.Match(header, "\"(index-[A-Za-z0-9_-]+\\.js)\":\\{\"size\"");
                if (!im.Success) throw new InvalidDataException("no renderer script in app.asar");
                string js = Encoding.UTF8.GetString(file(im.Groups[1].Value));
                string main = Encoding.UTF8.GetString(file("main.js") ?? new byte[0]);
                // game id -> title
                var idOf = new Dictionary<string, string>();
                foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(main, "\\{id:(\\d+),title:\"((?:[^\"\\\\]|\\\\.)*)\",(?:products|description):"))
                {
                    string k = Norm(m.Groups[2].Value);
                    if (!idOf.ContainsKey(k)) idOf[k] = m.Groups[1].Value;
                }
                if (idOf.ContainsKey("quiplash") && !idOf.ContainsKey("quiplashxl")) idOf["quiplashxl"] = idOf["quiplash"]; // same game, older name
                try { MpCatalog.Extract(main); } catch (Exception ex) { Paths.Log(ex, "game catalog"); }
                // pictures for every game Jackbox lists, so packs players add later already have theirs
                foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(main, "\\{id:\\d+,title:\"((?:[^\"\\\\]|\\\\.)*)\",(?:products|description):"))
                    ourGames.Add(m.Groups[1].Value);
                // picture variables -> files or inline data
                var v2f = new Dictionary<string, string>(); var v2d = new Dictionary<string, string>();
                foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(js, "([A-Za-z_$][\\w$]*)=\"\"\\+new URL\\(\"([^\"]+)\",import\\.meta\\.url\\)\\.href"))
                    if (!v2f.ContainsKey(m.Groups[1].Value)) v2f[m.Groups[1].Value] = m.Groups[2].Value;
                foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(js, "([A-Za-z_$][\\w$]*)=\"data:image/[a-z]+;base64,([A-Za-z0-9+/=]+)\""))
                    if (!v2d.ContainsKey(m.Groups[1].Value)) v2d[m.Groups[1].Value] = m.Groups[2].Value;
                var art = new Dictionary<string, Dictionary<string, string>>();
                foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(js, "\"\\.\\./\\.\\./assets/images/games/(\\d+)/(tile-background\\.jpg|tile-logo\\.png)\":([A-Za-z_$][\\w$]*)"))
                {
                    Dictionary<string, string> d;
                    if (!art.TryGetValue(m.Groups[1].Value, out d)) art[m.Groups[1].Value] = d = new Dictionary<string, string>();
                    d[m.Groups[2].Value] = m.Groups[3].Value;
                }
                Func<string, Image> load = v =>
                {
                    byte[] bytes = null; string fn;
                    if (v2f.TryGetValue(v, out fn)) bytes = file(fn);
                    else if (v2d.ContainsKey(v)) bytes = Convert.FromBase64String(v2d[v]);
                    if (bytes == null) return null;
                    using (var ms = new MemoryStream(bytes)) using (var tmp = Image.FromStream(ms)) return new Bitmap(tmp);
                };
                var jpg = ImageCodecInfo.GetImageEncoders().First(c => c.FormatID == ImageFormat.Jpeg.Guid);
                var ep = new EncoderParameters(1); ep.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, 90L);
                foreach (var name in ourGames.Distinct())
                {
                    string id; Dictionary<string, string> d; string bgv, lgv;
                    if (!idOf.TryGetValue(Norm(name), out id) || !art.TryGetValue(id, out d)) continue;
                    if (!d.TryGetValue("tile-background.jpg", out bgv) || !d.TryGetValue("tile-logo.png", out lgv)) continue;
                    try
                    {
                        using (var bg = load(bgv)) using (var lg = load(lgv))
                        {
                            if (bg == null || lg == null) continue;
                            // logo over background, cut to the 460 x 215 tile shape (keeping the middle)
                            const int ow = 920, oh = 430;
                            float srcH = bg.Width * 215f / 460f, sy = (bg.Height - srcH) / 2;
                            using (var outB = new Bitmap(ow, oh, PixelFormat.Format24bppRgb))
                            {
                                using (var g = Gfx.Open(outB))
                                {
                                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                                    var dst = new Rectangle(0, 0, ow, oh);
                                    g.DrawImage(bg, dst, 0, sy, bg.Width, srcH, GraphicsUnit.Pixel);
                                    float lsy = (lg.Height - lg.Width * 215f / 460f) / 2;
                                    g.DrawImage(lg, dst, 0, lsy, lg.Width, lg.Width * 215f / 460f, GraphicsUnit.Pixel);
                                }
                                string safe = string.Join("_", name.Split(Path.GetInvalidFileNameChars()));
                                outB.Save(Path.Combine(ArtDir, safe + ".jpg"), jpg, ep);
                                written++;
                            }
                        }
                    }
                    catch (Exception ex) { Paths.Log(ex, "game art " + name); }
                }
            }
            try { File.WriteAllText(Path.Combine(ArtDir, "source.txt"), asar + "|" + new FileInfo(asar).Length + "|" + File.GetLastWriteTimeUtc(asar).Ticks); } catch { }
            return written;
        }
    }
}
