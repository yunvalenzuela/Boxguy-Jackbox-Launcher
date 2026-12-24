// Finding games: Steam, the Epic Games Store, new installs and sharper covers.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;

namespace JackboxPartyLauncher
{
    partial class Launcher
    {
        // ---- the game finder: every pack's exe is looked for by its file name, so folders can be named and placed
        // any way players like. It looks next to the launcher, in the games folder from Settings, and in every Steam library.
        // A few folders deep only, and it stops after a few thousand folders, so it stays quick.
        readonly Dictionary<string, string> foundExes = new Dictionary<string, string>();
        IEnumerable<string> FinderRoots()
        {
            var roots = new List<string> { GamesDir, baseDir };
            if (IsMono) return roots.Distinct(StringComparer.OrdinalIgnoreCase);
            try
            {
                using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam"))
                {
                    var sp = k == null ? null : k.GetValue("SteamPath") as string;
                    if (!string.IsNullOrEmpty(sp))
                    {
                        sp = sp.Replace('/', '\\');
                        roots.Add(Path.Combine(sp, @"steamapps\common"));
                        string vdf = Path.Combine(sp, @"steamapps\libraryfolders.vdf");
                        if (File.Exists(vdf))
                            foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(File.ReadAllText(vdf), "\"path\"\\s+\"([^\"]+)\""))
                                roots.Add(Path.Combine(m.Groups[1].Value.Replace("\\\\", "\\"), @"steamapps\common"));
                    }
                }
            }
            catch (Exception ex) { Paths.Log(ex, "steam libraries"); }
            foreach (var ei in EpicInstalls()) roots.Add(ei.Folder); // Jackbox games installed through the Epic Games Store
            return roots.Where(Directory.Exists).Distinct(StringComparer.OrdinalIgnoreCase);
        }
        // ---- the Epic Games Store keeps one small file per installed game (C:\ProgramData\Epic\EpicGamesLauncher\Data\Manifests\*.item)
        // with its name, install folder and exe. Only Jackbox ones are used; finished installs only.
        class EpicItem { public string Name, Folder, Exe, AppName; }
        static List<EpicItem> epicCache; static DateTime epicAt;
        static List<EpicItem> EpicInstalls()
        {
            if (epicCache != null && (DateTime.UtcNow - epicAt).TotalSeconds < 20) return epicCache;
            var res = new List<EpicItem>();
            try
            {
                string pd = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
                string dir = Path.Combine(pd, @"Epic\EpicGamesLauncher\Data\Manifests");
                if (Directory.Exists(dir))
                    foreach (var f in Directory.GetFiles(dir, "*.item"))
                    {
                        string txt; try { txt = File.ReadAllText(f); } catch { continue; }
                        Func<string, string> val = k => { var m = System.Text.RegularExpressions.Regex.Match(txt, "\"" + k + "\"\\s*:\\s*\"((?:[^\"\\\\]|\\\\.)*)\""); return m.Success ? System.Text.RegularExpressions.Regex.Unescape(m.Groups[1].Value) : null; };
                        if (System.Text.RegularExpressions.Regex.IsMatch(txt, "\"bIsIncompleteInstall\"\\s*:\\s*true")) continue;
                        string name = val("DisplayName"), loc = val("InstallLocation"), exe = val("LaunchExecutable"), app = val("AppName");
                        if (string.IsNullOrEmpty(name) || string.IsNullOrEmpty(loc)) continue;
                        bool jack = name.IndexOf("jackbox", StringComparison.OrdinalIgnoreCase) >= 0 || KnownByName(name) != null;
                        if (!jack) continue;
                        loc = loc.Replace('/', '\\');
                        res.Add(new EpicItem { Name = name, Folder = loc, Exe = string.IsNullOrEmpty(exe) ? null : Path.Combine(loc, exe.Replace('/', '\\')), AppName = app });
                    }
            }
            catch (Exception ex) { Paths.Log(ex, "epic installs"); }
            epicCache = res; epicAt = DateTime.UtcNow;
            return res;
        }
        // ---- new packs: anything Jackbox installed on this PC that the launcher does not know yet is added by itself.
        // Sources: Steam's own install records (steamapps\appmanifest_*.acf) and Jackbox exe files in their games folder.
        // Details come from the public Steam store page (no Jackbox servers needed); without internet it is added with just its name.
        bool autoAddStarted;
        class FoundPack { public string Key, Name, Folder, Exe, AppId, Args; public SteamInfo.Result Info; public string Cover; public KnownTitle Known; }
        // Jackbox's newer games share one starter program that is told which game to open ("product/fakin-it-xl").
        // Known ones get that setting; any other is started through Steam, which always passes the right one.
        static bool IsSharedStarter(string exe) { return Path.GetFileName(exe ?? "").StartsWith("launch_megapicker", StringComparison.OrdinalIgnoreCase); }
        static string ArgsFor(string exe, KnownTitle kt, string appId)
        {
            if (!IsSharedStarter(exe)) return null;
            if (kt != null && kt.Product != null) return kt.Product;
            string id = appId ?? (kt != null ? kt.AppId : null);
            return id != null ? "steam:" + id : null;
        }
        class KnownTitle { public string AppId, Name, Desc, Product; public string[][] Games; }
        // Jackbox games sold on their own on Steam (not part of a numbered pack). Found by Steam ID, so their names
        // do not need to say "Jackbox". Each is added by itself; the Party Starter is a small pack of three games.
        static readonly KnownTitle[] KnownTitles = {
            new KnownTitle { AppId = "442070", Name = "Drawful 2", Desc = "The drawing game of terrible drawings and wrong guesses, on its own.",
                Games = new[] { new[] { "Drawful 2", "Draw a weird prompt badly, then fool everyone with fake titles" } } },
            new KnownTitle { AppId = "351510", Name = "Quiplash", Desc = "The original say-anything party game, on its own.",
                Games = new[] { new[] { "Quiplash", "Answer silly prompts head to head while everyone votes" } } },
            new KnownTitle { AppId = "1111940", Name = "Quiplash 2 InterLASHional", Desc = "Quiplash 2 in English, French, Italian, German and Spanish.",
                Games = new[] { new[] { "Quiplash 2 InterLASHional", "Quiplash 2, playable in five languages" } } },
            new KnownTitle { AppId = "448080", Name = "Fibbage XL", Desc = "The bluffing trivia game from the first Party Pack, on its own.",
                Games = new[] { new[] { "Fibbage XL", "Fool your friends with fake answers to strange true facts" } } },
            new KnownTitle { AppId = "2948640", Name = "The Jackbox Survey Scramble", Desc = "Guessing games built on real one-word answers from surveys.",
                Games = new[] { new[] { "The Jackbox Survey Scramble", "Guess how people answered one-word surveys, in teams or alone" } } },
            new KnownTitle { AppId = "5054700", Name = "Fakin It XL", Product = "product/fakin-it-xl", Desc = "Fakin' It from Party Pack 3, made bigger, with remote play.",
                Games = new[] { new[] { "Fakin It XL", "Find the faker who never got the prompt, in the room or online" } } },
            new KnownTitle { AppId = "3048060", Name = "Trivia Murder Party 3", Desc = "Trivia and deadly minigames at a summer camp, on its own (Early Access).",
                Games = new[] { new[] { "Trivia Murder Party 3", "Answer trivia or face deadly minigames, locally or online" } } },
            new KnownTitle { AppId = "252730", Name = "YOU DON'T KNOW JACK Vol. 1 XL", Desc = "The original 1995 trivia game show that started it all.",
                Games = new[] { new[] { "YOU DON'T KNOW JACK Vol. 1 XL", "The original 1995 trivia game show that started it all" } } },
            new KnownTitle { AppId = "259940", Name = "YOU DON'T KNOW JACK Vol. 2", Desc = "The second classic volume, with all-new questions.",
                Games = new[] { new[] { "YOU DON'T KNOW JACK Vol. 2", "The second classic volume, with all-new questions" } } },
            new KnownTitle { AppId = "259960", Name = "YOU DON'T KNOW JACK Vol. 3", Desc = "The third classic volume, Cookie's first as full-time host.",
                Games = new[] { new[] { "YOU DON'T KNOW JACK Vol. 3", "The third classic volume, Cookie's first as full-time host" } } },
            new KnownTitle { AppId = "259980", Name = "YOU DON'T KNOW JACK Vol. 4 The Ride", Desc = "The fourth classic volume, a fresh take on the show.",
                Games = new[] { new[] { "YOU DON'T KNOW JACK Vol. 4 The Ride", "The fourth classic volume, a fresh take on the show" } } },
            new KnownTitle { AppId = "260080", Name = "YOU DON'T KNOW JACK Vol. 6 The Lost Gold", Desc = "The smallest classic volume, found again after years.",
                Games = new[] { new[] { "YOU DON'T KNOW JACK Vol. 6 The Lost Gold", "The smallest classic volume, found again after years" } } },
            new KnownTitle { AppId = "260000", Name = "YOU DON'T KNOW JACK MOVIES", Desc = "Classic trivia all about movies, the hardest of the series.",
                Games = new[] { new[] { "YOU DON'T KNOW JACK MOVIES", "Classic trivia all about movies, the hardest of the series" } } },
            new KnownTitle { AppId = "260040", Name = "YOU DON'T KNOW JACK TELEVISION", Desc = "Classic trivia all about TV shows.",
                Games = new[] { new[] { "YOU DON'T KNOW JACK TELEVISION", "Classic trivia all about TV shows" } } },
            new KnownTitle { AppId = "260020", Name = "YOU DON'T KNOW JACK SPORTS", Desc = "Classic trivia all about sports.",
                Games = new[] { new[] { "YOU DON'T KNOW JACK SPORTS", "Classic trivia all about sports" } } },
            new KnownTitle { AppId = "260060", Name = "YOU DON'T KNOW JACK HEADRUSH", Desc = "Classic trivia with a younger, rowdier spin.",
                Games = new[] { new[] { "YOU DON'T KNOW JACK HEADRUSH", "Classic trivia with a younger, rowdier spin" } } },
            new KnownTitle { AppId = "99200", Name = "YOU DON'T KNOW JACK", Desc = "The 2011 YDKJ, with Cookie Masterson as host.",
                Games = new[] { new[] { "YOU DON'T KNOW JACK", "The 2011 YDKJ, with Cookie Masterson as host" } } },
            new KnownTitle { AppId = "1755580", Name = "The Jackbox Party Starter", Desc = "Three updated favorites: Quiplash 3, Trivia Murder Party 2 and Tee K.O.",
                Games = new[] { new[] { "Quiplash 3", "The say-anything prompt battle, updated" }, new[] { "Trivia Murder Party 2", "Answer trivia or face deadly mini-games, updated" }, new[] { "Tee K.O.", "Draw, write slogans and battle with T-shirts, updated" } } },
        };
        static KnownTitle KnownById(string id) { return KnownTitles.FirstOrDefault(k => k.AppId == id); }
        // matched loosely: "Drawful 2", "Drawful2", "The Jackbox Survey Scramble" or "SurveyScramble" all count
        static string Core(string s) { string n = Search.Norm(s ?? ""); foreach (var cut in new[] { "thejackbox", "jackbox" }) if (n.StartsWith(cut)) { n = n.Substring(cut.Length); break; } return n; }
        static KnownTitle KnownByName(string name)
        {
            string n = Core(name);
            if (n.Length < 4) return null;
            var exact = KnownTitles.FirstOrDefault(k => Core(k.Name) == n);
            if (exact != null) return exact;
            // "Quiplash 2 InterLASHional" must not be taken for "Quiplash": only the longest title that fits counts
            return KnownTitles.Where(k => { string c = Core(k.Name); return c.Length >= 6 && (n.StartsWith(c) || c.StartsWith(n) && n.Length >= 8); })
                              .OrderByDescending(k => Core(k.Name).Length).FirstOrDefault();
        }
        // the game's exe in an install folder: the one that is clear, else the one named like the game, else the biggest
        static string ExeFor(string folder, KnownTitle kt, string installDir)
        {
            string sure = Catalog.FindExeSure(folder);
            if (sure != null || kt == null) return sure;
            try
            {
                var skip = new[] { "crash", "unins", "setup", "redist", "vc_", "dxsetup", "launcher", "dotnet", "prereq", "captiveappentry", "helper" };
                var exes = Directory.GetFiles(folder, "*.exe").Concat(Directory.GetDirectories(folder).SelectMany(d => { try { return Directory.GetFiles(d, "*.exe"); } catch { return new string[0]; } }))
                    .Where(f => { var n = Path.GetFileName(f).ToLowerInvariant(); return !skip.Any(k => n.Contains(k)); }).ToList();
                if (exes.Count == 0) return null;
                var named = exes.FirstOrDefault(f => KnownByName(Path.GetFileNameWithoutExtension(f)) == kt || Search.Norm(Path.GetFileNameWithoutExtension(f)) == Search.Norm(installDir ?? ""));
                return named ?? exes.OrderByDescending(f => new FileInfo(f).Length).First();
            }
            catch { return null; }
        }
        List<FoundPack> foundAsk = new List<FoundPack>(); // found, but not a pack (a standalone game, another program): waits for players in Settings
        static bool IsPackName(string n) { return System.Text.RegularExpressions.Regex.IsMatch(n ?? "", @"\bpack\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase); }
        static bool IsMegapicker(FoundPack f)
        {
            Func<string, bool> has = v => (v ?? "").IndexOf("megapicker", StringComparison.OrdinalIgnoreCase) >= 0;
            return has(f.Name) || has(f.Exe) || has(f.Folder);
        }
        static bool IsLauncherExe(string fileName)
        {
            string n = (fileName ?? "").ToLowerInvariant();
            string me = ""; try { me = Path.GetFileName(ExePathNow).ToLowerInvariant(); } catch { }
            return n.Contains("launcher") || n == me;
        }

        volatile bool scanRunning; double lastScanAt = -1e9;
        bool manualScan; // started from the SCAN button: the result is reported even when nothing new turned up
        void ScanNow()
        {
            if (scanRunning) { Msg("Already looking for games...", true); return; }
            manualScan = true; settingsDirty = true;
            Msg("Looking for new and removed games on this PC...", true);
            StartAutoAdd();
        }
        // OS, dev, and internal game-asset folders that never contain separate Jackbox installs
        static readonly HashSet<string> ScanSkipDirs = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "data", "save", "saves", "logs", "cache", "node_modules", ".git", "windows", "$recycle.bin",
            "system volume information", "redist", "_commonredist", "redistributables", "directx", "dotnet",
            "covers", "fonts", "content", "assets", "audio", "sound", "sounds", "music", "locales", "locale",
            "images", "img", "textures", "shaders", "swf", "talkshow", "credits", "video", "videos", "movies",
            "lang", "languages", "steam_settings", "crashpad", "swiftshader", "jbg", "streamingassets",
            "mono", "il2cpp_data", "plugins", "managed", "metadata", "support"
        };

        void StartAutoAdd()
        {
            if (scanRunning || hiddenForGame) return;
            scanRunning = true; lastScanAt = clock.Elapsed.TotalMilliseconds;
            // what the launcher already knows: Steam ids, exe names and pack names
            var knownIds = new HashSet<string>();
            var knownExe = new HashSet<string>(StringComparer.OrdinalIgnoreCase); // full paths: several games can share an exe name
            var knownName = new HashSet<string>();
            foreach (var p in Data.All().Concat(packs))
            {
                var id = SteamInfo.AppId(p.Steam); if (id != null) knownIds.Add(id);
                try { string ep = ExePath(p); if (!string.IsNullOrEmpty(p.Exe)) knownExe.Add(Path.GetFullPath(ep)); } catch { }
                knownName.Add(Search.Norm(p.Name ?? ""));
            }
            foreach (var c in custom)
            {
                var id = SteamInfo.AppId(c.Steam); if (id != null) knownIds.Add(id);
                try { if (!string.IsNullOrEmpty(c.Exe)) knownExe.Add(Path.GetFullPath(Path.Combine(Path.Combine(GamesDir, c.Folder ?? ""), c.Exe))); } catch { }
                knownName.Add(Search.Norm(c.Name ?? ""));
            }
            var seen = new HashSet<string>(prefs.AutoSeen ?? new List<string>());
            var roots = FinderRoots().ToList();
            string gamesDir = GamesDir, coverDir = CoversDir();
            var ui = this;
            System.Threading.ThreadPool.QueueUserWorkItem(_ =>
            {
                var found = new List<FoundPack>();
                try
                {
                    // 1. Steam: every installed app whose name says Jackbox
                    foreach (var common in roots.Where(r => r.EndsWith("common", StringComparison.OrdinalIgnoreCase)))
                    {
                        string apps = Path.GetDirectoryName(common);
                        string[] acfs; try { acfs = Directory.GetFiles(apps, "appmanifest_*.acf"); } catch { continue; }
                        foreach (var acf in acfs)
                        {
                            string txt; try { txt = File.ReadAllText(acf); } catch { continue; }
                            Func<string, string> val = k => { var m = System.Text.RegularExpressions.Regex.Match(txt, "\"" + k + "\"\\s+\"([^\"]*)\"", System.Text.RegularExpressions.RegexOptions.IgnoreCase); return m.Success ? m.Groups[1].Value : null; };
                            string id = val("appid"), name = val("name"), dir = val("installdir");
                            if (id == null || name == null || dir == null) continue;
                            var kt = KnownById(id);
                            if (kt == null && name.IndexOf("jackbox", StringComparison.OrdinalIgnoreCase) < 0) continue;
                            if (knownIds.Contains(id) || seen.Contains("steam:" + id) || knownName.Contains(Search.Norm(name))) continue;
                            string folder = Path.Combine(common, dir);
                            string exe = ExeFor(folder, kt, dir);
                            if (kt != null) Paths.Trace("scan: Steam has " + name + " (" + id + ") in " + folder + (exe == null ? ": no game exe found there" : ": " + Path.GetFileName(exe)));
                            if (exe == null || knownExe.Contains(Path.GetFullPath(exe)) || IsLauncherExe(Path.GetFileName(exe))) continue;
                            found.Add(new FoundPack { Key = "steam:" + id, AppId = id, Name = kt != null ? kt.Name : name, Folder = Path.GetDirectoryName(exe), Exe = Path.GetFileName(exe), Known = kt, Args = ArgsFor(exe, kt, id) });
                        }
                    }
                    // 1b. the Epic Games Store: every installed game whose name says Jackbox
                    foreach (var ei in EpicInstalls())
                    {
                        if (ei.Exe == null || !File.Exists(ei.Exe)) continue;
                        string key = "epic:" + (ei.AppName ?? Search.Norm(ei.Name));
                        if (seen.Contains(key) || knownName.Contains(Search.Norm(ei.Name)) || knownExe.Contains(Path.GetFullPath(ei.Exe)) || IsLauncherExe(Path.GetFileName(ei.Exe))) continue;
                        if (found.Any(x => string.Equals(Path.Combine(x.Folder, x.Exe), ei.Exe, StringComparison.OrdinalIgnoreCase))) continue;
                        var kn = KnownByName(ei.Name);
                        if (kn != null && found.Any(x => x.Known == kn)) continue;
                        Paths.Trace("scan: Epic has " + ei.Name + " in " + ei.Folder);
                        found.Add(new FoundPack { Key = key, Name = kn != null ? kn.Name : ei.Name, Folder = Path.GetDirectoryName(ei.Exe), Exe = Path.GetFileName(ei.Exe), Known = kn, AppId = kn != null ? kn.AppId : null, Args = ArgsFor(ei.Exe, kn, null) });
                    }
                    // 2. their games folder: a Jackbox exe nobody has claimed yet (also catches copies that are not from Steam)
                    foreach (var root in new[] { gamesDir, baseDir }.Distinct(StringComparer.OrdinalIgnoreCase))
                    {
                        if (!Directory.Exists(root)) continue;
                        // every exe up to 7 folders deep, pruning internal pack asset subfolders so large collections never hit the limit
                        var exes = new List<string>();
                        var bq = new Queue<KeyValuePair<string, int>>(); bq.Enqueue(new KeyValuePair<string, int>(root, 0));
                        var bsw = Stopwatch.StartNew(); int bn = 0;
                        while (bq.Count > 0 && bn < 4000 && bsw.ElapsedMilliseconds < 1500)
                        {
                            var cur = bq.Dequeue(); bn++;
                            try
                            {
                                bool hasGameExe = false;
                                if (cur.Value > 0)
                                    foreach (var f in Directory.EnumerateFiles(cur.Key, "*.exe"))
                                    {
                                        string fn0 = Path.GetFileName(f), dn0 = Path.GetFileName(cur.Key);
                                        if (fn0.IndexOf("jackbox", StringComparison.OrdinalIgnoreCase) >= 0 || KnownByName(Path.GetFileNameWithoutExtension(f)) != null
                                            || (KnownByName(dn0) != null && !IsLauncherExe(fn0) && fn0.IndexOf("crash", StringComparison.OrdinalIgnoreCase) < 0))
                                        {
                                            exes.Add(f);
                                            if (!IsLauncherExe(fn0)) hasGameExe = true;
                                        }
                                    }
                                // once a folder holds a Jackbox game exe (e.g. Party Pack X), its subfolders are internal game assets, not more packs
                                if (cur.Value < 7 && !hasGameExe)
                                    foreach (var d in Directory.EnumerateDirectories(cur.Key))
                                    {
                                        string dn = Path.GetFileName(d);
                                        if (dn.StartsWith(".") || ScanSkipDirs.Contains(dn)) continue;
                                        bq.Enqueue(new KeyValuePair<string, int>(d, cur.Value + 1));
                                    }
                            }
                            catch { } // a folder we may not open
                        }
                        if (bq.Count > 0) Paths.Trace("scan: stopped at the limit in " + root + " (" + bn + " folders, " + bsw.ElapsedMilliseconds + " ms)");
                        foreach (var f in exes)
                        {
                            string fn = Path.GetFileName(f), name = Path.GetFileNameWithoutExtension(f);
                            if (knownExe.Contains(Path.GetFullPath(f)) || seen.Contains("exe:" + fn.ToLowerInvariant()) || knownName.Contains(Search.Norm(name)) || IsLauncherExe(fn)) continue;
                            if (found.Any(x => string.Equals(x.Exe, fn, StringComparison.OrdinalIgnoreCase))) continue;
                            var kn = KnownByName(name) ?? KnownByName(Path.GetFileName(Path.GetDirectoryName(f)));
                            if (kn != null) Paths.Trace("scan: found " + kn.Name + " at " + f);
                            if (kn != null && found.Any(x => x.Known == kn)) continue; // already found through Steam
                            found.Add(new FoundPack { Key = IsSharedStarter(fn) ? "exe:" + Path.GetFullPath(f).ToLowerInvariant() : "exe:" + fn.ToLowerInvariant(), Name = kn != null ? kn.Name : name, Folder = Path.GetDirectoryName(f), Exe = fn, Known = kn, AppId = kn != null ? kn.AppId : null, Args = ArgsFor(fn, kn, null) });
                        }
                    }
                    // never offered: The Jackbox Megapicker (Jackbox's own picker app, not a game). Its install is still
                    // read for game art and the game catalog (see MegapickerArt), it just never shows up as found
                    found.RemoveAll(IsMegapicker);
                    // a cover from Steam on this PC first (works offline)
                    foreach (var fp in found)
                    {
                        string aid = fp.AppId ?? (fp.Known != null ? fp.Known.AppId : null);
                        if (aid == null) continue;
                        string lh = LocalSteamHeader(aid, 400);
                        if (lh != null) try { Directory.CreateDirectory(coverDir); string cf = Path.Combine(coverDir, aid + ".jpg"); File.Copy(lh, cf, true); fp.Cover = cf; } catch { }
                    }
                    // details from the public Steam store (an exe found without Steam is matched by name through Steam's search)
                    if (found.Count > 0)
                    {
                        using (var wc = new WebGet())
                            foreach (var fp in found)
                            {
                                try
                                {
                                    wc.Headers["User-Agent"] = "Mozilla/5.0";
                                    if (fp.AppId == null)
                                    {
                                        string sj = wc.DownloadString("https://store.steampowered.com/api/storesearch/?term=" + Uri.EscapeDataString(fp.Name) + "&l=english&cc=US");
                                        var hit = SteamInfo.SearchResults(sj).FirstOrDefault(r => Search.Norm(r.Value) == Search.Norm(fp.Name));
                                        if (hit.Key != null) fp.AppId = hit.Key;
                                    }
                                    if (fp.AppId == null) continue;
                                    wc.Headers["User-Agent"] = "Mozilla/5.0";
                                    fp.Info = SteamInfo.Parse(wc.DownloadString("https://store.steampowered.com/api/appdetails?appids=" + fp.AppId + "&l=english"), fp.AppId);
                                    if (fp.Info != null && !string.IsNullOrEmpty(fp.Info.HeaderUrl) && fp.Cover == null)
                                    {
                                        Directory.CreateDirectory(coverDir);
                                        string cf = Path.Combine(coverDir, fp.AppId + ".jpg");
                                        wc.Headers["User-Agent"] = "Mozilla/5.0";
                                        File.WriteAllBytes(cf, wc.DownloadData(fp.Info.HeaderUrl));
                                        fp.Cover = cf;
                                    }
                                }
                                catch (Exception ex) { Paths.Log(ex, "new pack info " + fp.Name); }
                            }
                    }
                }
                catch (Exception ex) { Paths.Log(ex, "new pack scan"); }
                Paths.Trace("new pack scan: " + found.Count + " new");
                try { ui.BeginInvoke((Action)(() =>
                {
                    try { if (found.Count > 0) SortFound(found); RecheckInstalled(); }
                    finally
                    {
                        scanRunning = false;
                        if (manualScan) { manualScan = false; settingsDirty = true; panelSnapStale = true; if (settingsOpen) Msg(found.Count == 0 ? "No new games found. Everything on this PC is already here." : "Found " + found.Count + " new " + (found.Count == 1 ? "game" : "games") + ".", true); }
                    }
                })); }
                catch { scanRunning = false; }
            });
        }

        // packs go in by themselves; anything else waits in Settings > Catalog until players add or ignore it
        // a pack players installed or uninstalled while the launcher was open: its Installed / Not installed updates
        void RecheckInstalled()
        {
            bool changed = false;
            if (packs.Any(p => !File.Exists(ExePath(p)))) { try { foundExes.Clear(); FindGames(); } catch (Exception ex) { Paths.Log(ex, "game finder") ; } }
            foreach (var p in packs) { bool now = File.Exists(ExePath(p)); if (now != p.Installed) { p.Installed = now; changed = true; } }
            if (changed) { Paths.Trace("installed packs changed"); DropThemePics(); DropTileImages(); UpdateFilter(); entriesCache = null; settingsDirty = true; }
        }

        // ---- picking up installs while the launcher is open, without polling:
        // Windows tells us when something changes in the Steam libraries or the games folder (a short wait lets an
        // install finish writing), and coming back to the window checks once more, at most once a minute
        readonly List<FileSystemWatcher> watchers = new List<FileSystemWatcher>();
        System.Windows.Forms.Timer watchDelay;
        void StartWatching()
        {
            try
            {
                foreach (var old in watchers) { try { old.EnableRaisingEvents = false; old.Dispose(); } catch { } }
                watchers.Clear();
                if (watchDelay == null)
                {
                    watchDelay = new System.Windows.Forms.Timer { Interval = 4000 };
                    watchDelay.Tick += delegate { watchDelay.Stop(); if (!hiddenForGame) { Paths.Trace("rescan: something changed in a game folder"); StartAutoAdd(); } };
                }
                Action<string, string, bool> watch = (dir, filter, sub) =>
                {
                    if (!Directory.Exists(dir)) return;
                    // Steam records: files. Game folders: only folders appearing or going (games saving files do not count)
                    var w = new FileSystemWatcher(dir, filter) { IncludeSubdirectories = sub, NotifyFilter = sub ? NotifyFilters.DirectoryName : NotifyFilters.FileName | NotifyFilters.DirectoryName };
                    FileSystemEventHandler h = (o, e) => { try { BeginInvoke((Action)(() => { watchDelay.Stop(); watchDelay.Start(); })); } catch { } };
                    w.Created += h; w.Deleted += h; w.Renamed += (o, e) => h(o, null);
                    w.EnableRaisingEvents = true;
                    watchers.Add(w);
                };
                foreach (var root in FinderRoots())
                {
                    if (root.EndsWith("common", StringComparison.OrdinalIgnoreCase)) watch(Path.GetDirectoryName(root), "appmanifest_*.acf", false); // Steam's install records
                    else watch(root, "*", true); // a game folder added anywhere in the games folder (folders only, see below)
                }
                Paths.Trace("watching " + watchers.Count + " folders for new installs");
            }
            catch (Exception ex) { Paths.Log(ex, "watch folders"); }
        }
        protected override void OnActivated(EventArgs e)
        {
            base.OnActivated(e);
            if (autoAddStarted && !hiddenForGame && clock.Elapsed.TotalMilliseconds - lastScanAt > 60000) StartAutoAdd();
        }

        void AnswerFound(int i, bool add)
        {
            if (i < 0 || i >= foundAsk.Count) return;
            var f = foundAsk[i]; foundAsk.RemoveAt(i); entriesCache = null; panelSnapStale = true;
            if (add) { AddFoundPacks(new List<FoundPack> { f }); Msg("Added " + f.Name + ".", true); }
            else { prefs.AutoSeen.Add(f.Key); prefs.Save(); Msg("Ignored " + f.Name + ". It will not be suggested again.", true); }
        }

        void SortFound(List<FoundPack> found)
        {
            Func<FoundPack, string> nameOf = f => f.Info != null && !string.IsNullOrEmpty(f.Info.Name) ? f.Info.Name : f.Name;
            var packsFound = found.Where(f => f.Known != null || IsPackName(nameOf(f))).ToList(); // known Jackbox titles and packs: added by themselves
            var others = found.Where(f => f.Known == null && !IsPackName(nameOf(f)) && !foundAsk.Any(x => x.Key == f.Key)).ToList();
            foreach (var f in others) { f.Name = nameOf(f); foundAsk.Add(f); }
            if (packsFound.Count > 0) AddFoundPacks(packsFound);
            if (others.Count > 0)
            {
                entriesCache = null; settingsDirty = true; panelSnapStale = true;
                if (packsFound.Count == 0) ShowToast(others.Count == 1 ? "Found " + others[0].Name + ": add it in Settings, Library" : "Found " + others.Count + " Jackbox apps: add them in Settings, Library");
            }
        }

        // ---- sharper covers: Steam keeps a 920 x 430 copy of each header (the store shows it at 460 x 215).
        // It is fetched once per pack in the background and kept in data\covers; the built-in cover stays as the fallback.
        static string HdCoverFile(string appId) { return Path.Combine(Paths.Covers, "hd_" + appId + ".jpg"); }

        // Steam's own copy of a game's library header on this PC (no internet needed): Steam\appcache\librarycache,
        // as <id>_header.jpg (older Steam) or inside a <id> folder (newer Steam). The widest header-shaped one wins.
        static string SteamDir()
        {
            try
            {
                using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam"))
                { var sp = k == null ? null : k.GetValue("SteamPath") as string; if (!string.IsNullOrEmpty(sp)) return sp.Replace('/', '\\'); }
            }
            catch { }
            return null;
        }
        static string LocalSteamHeader(string appId, int minWidth)
        {
            try
            {
                string sd = SteamDir(); if (sd == null) return null;
                string lc = Path.Combine(Path.Combine(sd, "appcache"), "librarycache");
                if (!Directory.Exists(lc)) return null;
                var cands = new List<string>();
                foreach (var f in Directory.GetFiles(lc, appId + "_*header*.jpg")) cands.Add(f);
                string sub = Path.Combine(lc, appId);
                if (Directory.Exists(sub)) cands.AddRange(Directory.GetFiles(sub, "*header*.jpg", SearchOption.AllDirectories));
                string best = null; int bestW = 0;
                foreach (var f in cands)
                    try
                    {
                        using (var fs = File.OpenRead(f)) using (var im = Image.FromStream(fs, false, false))
                        {
                            float ar = (float)im.Width / im.Height;
                            if (ar > 2.0f && ar < 2.3f && im.Width >= minWidth && im.Width > bestW) { best = f; bestW = im.Width; }
                        }
                    }
                    catch { }
                if (best != null) Paths.Trace("Steam's own picture for " + appId + ": " + best + " (" + bestW + " wide)");
                return best;
            }
            catch { return null; }
        }
        void FetchHdCovers()
        {
            var ids = new List<KeyValuePair<string, string>>();
            foreach (var p in packs)
            {
                string id = SteamInfo.AppId(p.Steam);
                if (id == null || File.Exists(HdCoverFile(id)) || ids.Any(x => x.Key == id)) continue;
                string none = HdCoverFile(id) + ".none"; // Steam answered but had no larger copy: asked again after 30 days
                try { if (File.Exists(none) && (DateTime.UtcNow - File.GetLastWriteTimeUtc(none)).TotalDays < 30) continue; } catch { }
                ids.Add(new KeyValuePair<string, string>(id, p.Short));
            }
            if (ids.Count == 0) return;
            var ui = this;
            System.Threading.ThreadPool.QueueUserWorkItem(_ =>
            {
                int got = 0; bool offline = false;
                // up to four packs at once over the shared connections (each pack tries a few addresses in turn)
                System.Threading.Tasks.Parallel.ForEach(ids, new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = 4 }, (kv, loop) =>
                {
                    string id = kv.Key;
                    // Steam's own sharper copy already on this PC: no download needed
                    string local = LocalSteamHeader(id, 900);
                    if (local != null) { try { File.Copy(local, HdCoverFile(id), true); System.Threading.Interlocked.Increment(ref got); Paths.Trace("HD cover for " + kv.Value + ": from Steam on this PC"); return; } catch { } }
                    try
                    {
                        using (var wc = new WebGet())
                        {
                            // the store's own address for the header (newer packs keep it under a changing folder name)
                            var bases = new List<string>(); bool reached = false;
                            try
                            {
                                wc.Headers["User-Agent"] = "Mozilla/5.0";
                                string hu = SteamInfo.JsonString(wc.DownloadString("https://store.steampowered.com/api/appdetails?appids=" + id + "&filters=basic&l=english"), "header_image");
                                reached = true;
                                if (!string.IsNullOrEmpty(hu)) { hu = hu.Split('?')[0]; bases.Add(hu.Substring(0, hu.LastIndexOf('/') + 1)); }
                            }
                            catch { }
                            bases.Add("https://shared.akamai.steamstatic.com/store_item_assets/steam/apps/" + id + "/");
                            bases.Add("https://cdn.cloudflare.steamstatic.com/steam/apps/" + id + "/");
                            byte[] best = null; string from = null;
                            foreach (var b in bases.Distinct())
                                foreach (var name in new[] { "header_2x.jpg", "library_header_2x.jpg" })
                                {
                                    if (best != null) break;
                                    try
                                    {
                                        wc.Headers["User-Agent"] = "Mozilla/5.0";
                                        var data = wc.DownloadData(b + name);
                                        using (var ms = new MemoryStream(data)) using (var im = Image.FromStream(ms))
                                        {
                                            float ar = (float)im.Width / im.Height;
                                            if (im.Width >= 900 && ar > 2.0f && ar < 2.3f) { best = data; from = b + name; }
                                        }
                                    }
                                    catch { } // not there: try the next
                                }
                            if (best != null) { File.WriteAllBytes(HdCoverFile(id), best); System.Threading.Interlocked.Increment(ref got); Paths.Trace("HD cover for " + kv.Value + ": " + from); }
                            else if (reached) { Paths.Trace("HD cover for " + kv.Value + ": Steam has no larger header, the built-in one stays"); try { File.WriteAllText(HdCoverFile(id) + ".none", ""); } catch { } }
                            else { if (!offline) { offline = true; Paths.Trace("HD covers: Steam could not be reached, tried again next time"); } loop.Stop(); }
                        }
                    }
                    catch (Exception ex) { Paths.Log(ex, "HD cover " + id); }
                });
                if (got > 0) try { ui.BeginInvoke((Action)(() => { Paths.Trace("HD covers: " + got + " new"); RebuildPacks(false); })); } catch { }
            });
        }

        void AddFoundPacks(List<FoundPack> found)
        {
            foreach (var fp in found)
            {
                var cp = new CustomPack { Name = fp.Name, Folder = fp.Folder, Exe = fp.Exe, Cover = fp.Cover, Args = fp.Args, Games = new List<CustomGame>() };
                if (fp.AppId != null) cp.Steam = "https://store.steampowered.com/app/" + fp.AppId;
                if (fp.Info != null)
                {
                    if (!string.IsNullOrEmpty(fp.Info.Name)) cp.Name = fp.Info.Name;
                    cp.Desc = fp.Info.Desc;
                    var mp = fp.AppId != null ? MpCatalog.PackForSteam(fp.AppId) : null;
                    var mg = mp != null ? MpCatalog.GamesOf(mp.Id) : new List<MpCatalog.G>();
                    cp.Games = mg.Count > 0 ? mg.Select(x => new CustomGame { Name = x.Title, Desc = SteamInfo.OneLiner(x.Desc ?? "") }).ToList() : fp.Info.Games;
                }
                if (fp.Known != null)
                {
                    cp.Name = fp.Known.Name; cp.Desc = fp.Known.Desc;
                    cp.Steam = "https://store.steampowered.com/app/" + fp.Known.AppId;
                    cp.Games = fp.Known.Games.Select(x => new CustomGame { Name = x[0], Desc = x[1] }).ToList();
                }
                if (cp.Games.Count == 0) cp.Games.Add(new CustomGame { Name = cp.Name, Desc = "" }); // a single game (or the list is unknown): the pack itself
                custom.Add(cp);
                prefs.AutoSeen.Add(fp.Key);
                Paths.Trace("new pack added: " + cp.Name + " (" + fp.Key + ")");
            }
            Catalog.Save(baseDir, custom); prefs.Save();
            RebuildPacks(true);
            Sfx.Play("favon");
            ShowToast(found.Count == 1 ? "Found " + Catalog.ShortName(custom[custom.Count - 1].Name) + " on this PC and added it" : "Found " + found.Count + " new packs on this PC and added them");
        }

        void FindGames()
        {
            var want = new HashSet<string>(packs.Where(p => p.Exe != null && !File.Exists(Path.Combine(Path.Combine(GamesDir, p.Folder ?? ""), p.Exe)))
                                                .Select(p => Path.GetFileName(p.Exe).ToLowerInvariant()));
            want.ExceptWith(foundExes.Where(kv => File.Exists(kv.Value)).Select(kv => kv.Key));
            if (want.Count == 0) return;
            var sw = Stopwatch.StartNew(); int visited = 0;
            foreach (var root in FinderRoots())
            {
                var q = new Queue<KeyValuePair<string, int>>(); q.Enqueue(new KeyValuePair<string, int>(root, 0));
                while (q.Count > 0 && want.Count > 0 && visited < 6000 && sw.ElapsedMilliseconds < 1500)
                {
                    var cur = q.Dequeue(); visited++;
                    try
                    {
                        bool hasGameExe = false;
                        foreach (var f in Directory.EnumerateFiles(cur.Key, "*.exe"))
                        {
                            string n = Path.GetFileName(f).ToLowerInvariant();
                            if (want.Remove(n)) { foundExes[n] = f; hasGameExe = true; }
                            else if (cur.Value > 0 && !IsLauncherExe(n) && (n.Contains("jackbox") || KnownByName(Path.GetFileNameWithoutExtension(f)) != null)) hasGameExe = true;
                        }
                        if (cur.Value < 7 && !hasGameExe) // up to 7 folders deep, without descending into a found pack's asset folders
                            foreach (var d in Directory.EnumerateDirectories(cur.Key))
                            {
                                string dn = Path.GetFileName(d);
                                if (dn.StartsWith(".") || ScanSkipDirs.Contains(dn)) continue;
                                q.Enqueue(new KeyValuePair<string, int>(d, cur.Value + 1));
                            }
                    }
                    catch { } // a folder we may not open: skipped
                }
            }
            Paths.Trace("game finder: " + foundExes.Count + " found elsewhere, " + visited + " folders, " + sw.ElapsedMilliseconds + " ms");
        }

        // (Re)creates the pack list: built-in packs first, then the ones added in Settings
        void RebuildPacks(bool animate)
        {
            entriesCache = null; settingsDirty = true;
            DropTileImages();
            var oldPacks = packs;
            var list = new List<Pack>();
            foreach (var b in Data.All())
            {
                int idx = custom.FindIndex(c => c.Replaces == b.BuiltinKey);
                if (idx < 0) { list.Add(b); continue; }
                if (custom[idx].Hidden) continue;
                var ep = Catalog.ToPack(custom[idx], idx);
                ep.Custom = false; ep.BuiltinKey = b.BuiltinKey; ep.Res = b.Res;
                if (string.IsNullOrWhiteSpace(custom[idx].Desc)) ep.Desc = b.Desc;
                if (ep.Games.Length == 0) ep.Games = b.Games;
                list.Add(ep);
            }
            for (int c = 0; c < custom.Count; c++) if (custom[c].Replaces == null && !custom[c].Hidden) list.Add(Catalog.ToPack(custom[c], c));
            // numbered Party Packs in number order, everything else (Naughty Pack, other packs) after them
            var builtinOrder = Data.All().ToDictionary(b => b.BuiltinKey, b => PackOrder(b.Short));
            foreach (var p in list) p.Order = !p.Custom && p.BuiltinKey != null && builtinOrder.ContainsKey(p.BuiltinKey) ? builtinOrder[p.BuiltinKey] : PackOrder(p.Short);
            string selKey = packs != null && sel < packs.Length ? CoverKey(packs[sel]) : null;
            packs = list.Select((p, i) => new { p, i }).OrderBy(x => x.p.Order).ThenBy(x => x.i).Select(x => x.p).ToArray();
            try { FindGames(); } catch (Exception ex) { Paths.Log(ex, "game finder"); }
            try { ApplyGameEdits(); } catch (Exception ex) { Paths.Log(ex, "game edits"); }
            foreach (var p in packs)
            {
                p.Cover = LoadCover(p); p.Brush = Gfx.Tex(p.Cover, WrapMode.Clamp);
                Bitmap oldCs; if (coverSmall.TryGetValue(p, out oldCs)) { if (oldCs != null) oldCs.Dispose(); coverSmall.Remove(p); }
                p.Installed = File.Exists(ExePath(p));
            }
            sel = 0;
            if (selKey != null) for (int i = 0; i < packs.Length; i++) if (CoverKey(packs[i]) == selKey) sel = i;
            ScanGameFolders();
            LoadGameArtList();
            RebuildItems(animate);
            if (oldPacks != null)
                foreach (var op in oldPacks)
                {
                    try { if (op.Brush != null) op.Brush.Dispose(); if (op.Cover != null) op.Cover.Dispose(); } catch { }
                }
            if (settingsOpen)
            {
                curW = tgtW;
                for (int i = 0; i < items.Length; i++) { tileVis[i] = match[i] ? 1 : 0; if (match[i]) { var r = SlotRect(SlotOf(i)); px[i] = r.X; py[i] = r.Y; } }
                DropSnapshot(); // made again when the processor next draws Settings
            }
        }

        static string FavKey(Pack p, Game g) { return g == null ? CoverKey(p) : CoverKey(p) + "/" + g.Norm; }

        // (Re)creates the grid items for the current view. Tiles that existed before keep their place
        // so they can glide to their new spot; new ones fade in.
        void RebuildItems(bool animate)
        {
            var old = new Dictionary<string, float[]>();
            if (items != null && px != null)
                for (int i = 0; i < items.Length && i < px.Length; i++) old[items[i].Key] = new[] { px[i], py[i], tileVis[i] };
            string heroKey = heroItem >= 0 && heroItem < items.Length ? items[heroItem].Key : null;
            var list = new List<Item>();
            for (int pi = 0; pi < packs.Length; pi++)
            {
                var p = packs[pi];
                if (!gamesView) { list.Add(new Item { P = p, PI = pi, Key = "p:" + CoverKey(p), FavKey = FavKey(p, null) }); continue; }
                for (int gi = 0; gi < p.Games.Length; gi++)
                {
                    var gm = p.Games[gi];
                    if (prefs.HiddenGames != null && prefs.HiddenGames.Contains(FavKey(p, gm))) continue; // hidden (still on its pack's page)
                    list.Add(new Item { P = p, G = gm, PI = pi, GI = gi, Key = "g:" + FavKey(p, gm), FavKey = FavKey(p, gm) });
                }
            }
            if (gamesView && list.Count > 0)
                for (int k = 0; k < RecMax; k++) { var f = list[0]; list.Add(new Item { Rec = true, P = f.P, G = f.G, PI = f.PI, GI = f.GI, Key = f.Key, FavKey = f.FavKey }); }
            items = list.ToArray();
            int n = items.Length;
            tileHover = new float[n]; hoverVel = new float[n]; tileVis = new float[n]; px = new float[n]; py = new float[n];
            match = new bool[n]; matchGame = new string[n]; nameMatch = new bool[n];
            heartR = new RectangleF[n]; favPop = new float[n];
            PickCols();
            if (!animate) curW = tgtW;
            for (int i = 0; i < n; i++)
            {
                float[] o;
                if (animate && old.TryGetValue(items[i].Key, out o)) { px[i] = o[0]; py[i] = o[1]; tileVis[i] = o[2]; }
                else { tileVis[i] = animate ? 0 : 1; px[i] = float.NaN; }
            }
            heroItem = -1; hoverTile = -1; focusTile = -1;
            if (heroKey != null) for (int i = 0; i < n; i++) if (items[i].Key == heroKey) heroItem = i;
            UpdateFilter();
            for (int i = 0; i < n; i++)
            {
                if (float.IsNaN(px[i])) { var r = SlotRect(Math.Max(0, SlotOf(i))); px[i] = r.X; py[i] = r.Y; }
                if (!animate) tileVis[i] = match[i] ? 1 : 0;
            }
        }

        // index of the tile that shows a pack (Packs view) or one of its games (Games view)
        int ItemForPack(int pi, int gi)
        {
            for (int i = 0; i < items.Length; i++)
                if (items[i].PI == pi && (items[i].G == null || gi < 0 || items[i].GI == gi)) return i;
            return -1;
        }

        static int LongestCommon(string a, string b)
        {
            int best = 0;
            var prev = new int[b.Length + 1];
            for (int i = 1; i <= a.Length; i++)
            {
                var cur = new int[b.Length + 1];
                for (int j = 1; j <= b.Length; j++)
                    if (a[i - 1] == b[j - 1]) { cur[j] = prev[j - 1] + 1; if (cur[j] > best) best = cur[j]; }
                prev = cur;
            }
            return best;
        }

        // Finds each game's own folder inside the pack so it can be launched directly (like the Megapicker does).
        void ScanGameFolders()
        {
            var report = new StringBuilder();
            report.AppendLine("Game folders found in each pack (used to launch games directly)");
            report.AppendLine();
            foreach (var p in packs)
            {
                foreach (var gm in p.Games) { gm.LaunchPath = null; gm.Folder = null; }
                string gamesDir;
                // next to the pack's own exe (where it really is, also when the game finder found it elsewhere)
                try { string ex = ExePath(p); gamesDir = Path.Combine(File.Exists(ex) ? Path.GetDirectoryName(ex) : Path.Combine(GamesDir, p.Folder ?? ""), "games"); } catch { continue; }
                report.AppendLine(p.Name + "  (" + gamesDir + ")");
                if (!Directory.Exists(gamesDir)) { report.AppendLine("  no games folder"); report.AppendLine(); continue; }
                var folders = new List<KeyValuePair<string, string>>(); // folder name -> main .swf
                try
                {
                    foreach (var d in Directory.GetDirectories(gamesDir))
                    {
                        string name = Path.GetFileName(d);
                        if (name.Equals("Picker", StringComparison.OrdinalIgnoreCase)) continue;
                        string swf = Path.Combine(d, name + ".swf");
                        if (!File.Exists(swf)) swf = Directory.GetFiles(d, "*.swf").FirstOrDefault();
                        folders.Add(new KeyValuePair<string, string>(name, swf));
                    }
                }
                catch { }
                var free = folders.Where(f => f.Value != null).ToList();
                // 0) a folder chosen by hand in Edit Game comes first
                foreach (var gm in p.Games)
                {
                    GameEdit ge;
                    if (prefs.GameEdits == null || !prefs.GameEdits.TryGetValue(FavKey(p, gm), out ge) || string.IsNullOrEmpty(ge.Launch)) continue;
                    string full = Path.IsPathRooted(ge.Launch) ? ge.Launch : Path.Combine(Path.GetDirectoryName(gamesDir), ge.Launch);
                    if (!File.Exists(full)) { report.AppendLine("  chosen file missing for " + gm.Name + ": " + ge.Launch); continue; }
                    gm.LaunchPath = ge.Launch; gm.Folder = Path.GetFileName(Path.GetDirectoryName(full));
                    free.RemoveAll(f => f.Key.Equals(gm.Folder, StringComparison.OrdinalIgnoreCase));
                }
                // 1) known internal names, 2) exact name, 3) close name
                foreach (var gm in p.Games.Where(x => x.LaunchPath == null))
                {
                    var hit = free.FirstOrDefault(f => { string c; return GameInfo.Codenames.TryGetValue(Search.Norm(f.Key), out c) && c == gm.Norm; });
                    if (hit.Key == null) hit = free.FirstOrDefault(f => Search.Norm(f.Key) == gm.Norm);
                    if (hit.Key != null) { Assign(gm, hit, gamesDir); free.Remove(hit); }
                }
                while (true)
                {
                    float bestScore = 0; Game bestGame = null; KeyValuePair<string, string> bestFolder = default(KeyValuePair<string, string>);
                    foreach (var gm in p.Games.Where(x => x.LaunchPath == null))
                        foreach (var f in free)
                        {
                            string a = Search.Norm(f.Key), b = gm.Norm;
                            if (a.Length == 0 || b.Length == 0) continue;
                            int l = LongestCommon(a, b);
                            float score = (a.Contains(b) || b.Contains(a)) ? 0.9f : (float)l / Math.Min(a.Length, b.Length);
                            if (l >= 5 && score >= 0.6f && score > bestScore) { bestScore = score; bestGame = gm; bestFolder = f; }
                        }
                    if (bestGame == null) break;
                    Assign(bestGame, bestFolder, gamesDir); free.Remove(bestFolder);
                }
                foreach (var f in folders)
                {
                    var gm = p.Games.FirstOrDefault(x => x.Folder == f.Key);
                    report.AppendLine("  " + f.Key + (f.Value == null ? "  (no game file)" : "") + "  ->  " + (gm != null ? gm.Name : "not matched"));
                }
                foreach (var gm in p.Games.Where(x => x.LaunchPath == null))
                    report.AppendLine("  (no folder for " + gm.Name + ", opens the pack menu)");
                report.AppendLine();
            }
            try { File.WriteAllText(Path.Combine(Paths.Data, "games_found.txt"), report.ToString()); } catch { }
        }

        static void Assign(Game gm, KeyValuePair<string, string> folder, string gamesDir)
        {
            gm.Folder = folder.Key;
            // same form the Megapicker uses: games\<Folder>\<File>.swf, relative to the pack
            gm.LaunchPath = "games\\" + folder.Key + "\\" + Path.GetFileName(folder.Value);
        }

        Image GeneratedCover(string name)
        {
            var bmp = new Bitmap(460, 215);
            using (var g = Gfx.Open(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = TextRenderingHint.AntiAlias;
                var r = new Rectangle(0, 0, 460, 215);
                using (var b = new LinearGradientBrush(r, C.Purple, C.Pink, 25f) { WrapMode = WrapMode.TileFlipXY }) g.FillRectangle(b, r);
                using (var pen = new Pen(C.T(Color.FromArgb(26, 255, 255, 255)), 14))
                    for (int x = -215; x < 460 + 215; x += 44) g.DrawLine(pen, x, 215, x + 215, 0);
                var m = System.Text.RegularExpressions.Regex.Match(name ?? "", @"(\d+)\s*$");
                string title = (m.Success ? name.Substring(0, m.Index) : name ?? "").Trim().ToUpperInvariant();
                if (title.StartsWith("THE ")) title = title.Substring(4);
                using (var f = new TF(Fam("Supria Black"), "Segoe UI", 28, FontStyle.Bold))
                using (var sf = new StringFormat())
                {
                    float maxW = m.Success ? 250 : 300;
                    var font = f.AllPrimary(title) ? f.P : f.F;
                    using (var sh = new SolidBrush(C.T(Color.FromArgb(70, 30, 10, 50)))) g.DrawString(title, font, sh, new RectangleF(24, 26, maxW, 160), sf);
                    using (var wb = new SolidBrush(Color.White)) g.DrawString(title, font, wb, new RectangleF(22, 23, maxW, 160), sf);
                }
                if (m.Success)
                {
                    using (var f = new TF(Fam("Supria Black"), "Segoe UI", 130, FontStyle.Bold))
                    {
                        float w = Draw.W(g, f, m.Groups[1].Value);
                        float x = 460 - 26 - w, y = (215 - f.LineH) / 2;
                        using (var path = new GraphicsPath())
                        {
                            Draw.Txt(g, f, m.Groups[1].Value, C.T(Color.FromArgb(90, 30, 10, 50)), x + 6, y + 6);
                            Draw.Txt(g, f, m.Groups[1].Value, C.Yellow, x, y);
                        }
                    }
                }
                else
                {
                    float gh = 150, gw = guy.Width * gh / guy.Height;
                    g.DrawImage(guy, new RectangleF(460 - gw - 16, 215 - gh - 10, gw, gh));
                }
            }
            return bmp;
        }

        // Covers are kept in the launcher's own "covers" folder, so they survive uninstalling a pack
        string CoversDir() { return Paths.Covers; }

        string ResolvePath(string path)
        {
            if (string.IsNullOrEmpty(path)) return null;
            try
            {
                string full = Path.IsPathRooted(path) ? path : Path.Combine(baseDir, path);
                if (File.Exists(full)) return full;
                // older catalogs pointed at .\covers, which now lives in .\data\covers
                string moved = Path.Combine(CoversDir(), Path.GetFileName(path));
                return File.Exists(moved) ? moved : full;
            }
            catch { return null; }
        }

        static string CoverKey(Pack p) { return p.Custom ? "pack_" + Search.Norm(p.Name) : "builtin_" + p.BuiltinKey; }

        // copies an image into the covers folder (only if it changed) and returns the stored path, relative when possible
        string StoreCover(string src, string key)
        {
            try
            {
                src = ResolvePath(src);
                if (src == null || !File.Exists(src)) return null;
                string dir = CoversDir();
                string full = Path.GetFullPath(src);
                if (full.StartsWith(Path.GetFullPath(dir), StringComparison.OrdinalIgnoreCase)) return RelOrAbs(full);
                string ext = Path.GetExtension(src).ToLowerInvariant();
                if (ext != ".png" && ext != ".jpg" && ext != ".jpeg" && ext != ".bmp") ext = ".png";
                string dest = Path.Combine(dir, key + ext);
                foreach (var old in Directory.GetFiles(dir, key + ".*")) if (!old.Equals(dest, StringComparison.OrdinalIgnoreCase)) try { File.Delete(old); } catch { }
                var fi = new FileInfo(src);
                if (!File.Exists(dest) || new FileInfo(dest).Length != fi.Length || File.GetLastWriteTimeUtc(dest) < fi.LastWriteTimeUtc)
                    File.Copy(src, dest, true);
                return RelOrAbs(dest);
            }
            catch { return null; }
        }

        string StoredCover(string key)
        {
            try
            {
                var dir = CoversDir();
                if (!Directory.Exists(dir)) return null;
                return Directory.GetFiles(dir, key + ".*").FirstOrDefault();
            }
            catch { return null; }
        }

        Image LoadCover(Pack p)
        {
            string src = null;
            string chosen = ResolvePath(p.CoverPath);
            if (chosen != null && File.Exists(chosen)) src = chosen;
            // Steam's sharper copy of the header, when it has been fetched (and players have not picked their own)
            if (src == null) { string sid = SteamInfo.AppId(p.Steam); if (sid != null && File.Exists(HdCoverFile(sid))) src = HdCoverFile(sid); }
            // a built-in pack uses the cover inside the launcher, unless players picked another one
            if (src == null && !string.IsNullOrEmpty(p.Res) && Native.HasRes("cover_" + p.Res + ".png")) return Native.Res("cover_" + p.Res + ".png");
            if (src == null)
            {
                // a header.jpg/png in the game folder: remember a copy of it, then use it
                var header = Catalog.FindHeader(Path.Combine(GamesDir, p.Folder ?? ""));
                if (header != null) src = ResolvePath(StoreCover(header, CoverKey(p))) ?? header;
            }
            if (src == null) src = StoredCover(CoverKey(p)); // the game folder is gone, the remembered copy is not
            if (src != null) try { using (var tmp = Image.FromFile(src)) return new Bitmap(tmp); } catch { }
            if (!string.IsNullOrEmpty(p.Res) && Native.HasRes("cover_" + p.Res + ".png")) return Native.Res("cover_" + p.Res + ".png");
            return GeneratedCover(p.Name);
        }

        // ---------- search, filters, favorites, recently played ----------
        bool IsFav(string key) { return prefs.Favorites.Contains(key); }
        bool Fits(Game g) { return players <= 0 || g.PMax <= 0 || (players >= g.PMin && players <= g.PMax); }
        int FitCount(Pack p) { int n = 0; foreach (var g in p.Games) if (Fits(g)) n++; return n; }

        // position in the recently played list (0 = most recent), or -1
    }
}
