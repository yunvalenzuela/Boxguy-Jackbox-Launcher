// Surprise me, flipping packs, starting games, coming back, and skipping the intro video.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace JackboxPartyLauncher
{
    partial class Launcher
    {
        // ---- Surprise me: a highlight hops across the tiles, slows down and lands on a random game
        // that fits the current view, search, filter and player count
        void Surprise()
        {
            if (Detail || t > 0.05f || spinning) return;
            var cands = new List<int[]>(); // { item, game (-1 = whole pack) }
            foreach (int i in visible)
            {
                var it = items[i];
                if (!it.P.Installed || it.Rec) continue; // the picks row repeats games already in the grid
                if (it.G != null) { cands.Add(new[] { i, it.GI }); continue; }
                if (it.P.Games.Length == 0) { cands.Add(new[] { i, -1 }); continue; }
                for (int gi = 0; gi < it.P.Games.Length; gi++) if (Fits(it.P.Games[gi])) cands.Add(new[] { i, gi });
            }
            if (cands.Count == 0)
            {
                ShowToast(visible.Count == 0 ? "Nothing to pick from. Try another filter." : "None of these are installed yet");
                Sfx.Play("nope");
                return;
            }
            // v1.3: not quite even odds. Games not played for two weeks (or never) come up a bit more often, the one
            // just played a bit less, so a night of Surprise me does not keep landing on the same few
            Func<int[], double> weight = c =>
            {
                var it = items[c[0]]; string k = c[1] >= 0 && c[1] < it.P.Games.Length ? FavKey(it.P, it.P.Games[c[1]]) : FavKey(it.P, null); long t;
                if (prefs.LastPlayed == null || !prefs.LastPlayed.TryGetValue(k, out t)) return 1.6;
                double days = (DateTime.UtcNow - new DateTime(t, DateTimeKind.Utc)).TotalDays;
                return days < 1 ? 0.4 : days < 14 ? 1.0 : 1.8;
            };
            double total = cands.Sum(weight), roll = rng.NextDouble() * total; int[] pick = cands[cands.Count - 1];
            foreach (var c in cands) { roll -= weight(c); if (roll <= 0) { pick = c; break; } }
            var onScreen = visible.Where(i =>
            {
                var r = SlotRect(SlotOf(i));
                return r.Y - scrollTarget >= GridY - 10 && r.Bottom - scrollTarget <= GridBottom;
            }).ToList();
            if (onScreen.Count == 0) onScreen = visible.ToList();
            spinSeq = new List<int>();
            int hops = visible.Count <= 1 ? 0 : 14 + rng.Next(5);
            int prev = -1;
            for (int k = 0; k < hops; k++)
            {
                int c = onScreen[rng.Next(onScreen.Count)];
                if (onScreen.Count > 1) while (c == prev) c = onScreen[rng.Next(onScreen.Count)];
                spinSeq.Add(c); prev = c;
            }
            if (spinSeq.Count > 0 && spinSeq[spinSeq.Count - 1] == pick[0] && onScreen.Count > 1) spinSeq.RemoveAt(spinSeq.Count - 1);
            spinSeq.Add(pick[0]);
            spinGame = pick[1]; spinStep = 0; spinning = true;
            nextSpin = clock.Elapsed.TotalMilliseconds;
            searchFocused = false; hoverTile = -1; overTool = null;
            Cursor = Cursors.Default;
        }

        void SpinTick(double now)
        {
            if (now < nextSpin) return;
            if (spinStep < spinSeq.Count)
            {
                focusTile = spinSeq[spinStep];
                if (spinStep == spinSeq.Count - 1) ScrollToSlot(SlotOf(focusTile));
                spinStep++;
                if (spinStep < spinSeq.Count) Sfx.Play("tick");
                else
                {
                    // landed: fanfare, confetti and a happy box guy
                    Sfx.Play("win");
                    var sr = SlotRect(SlotOf(focusTile));
                    Confetti(sr.X + sr.Width / 2, sr.Y - scrollTarget + sr.Height / 2, 70, 2.2f);
                    guyJump = 0f;
                }
                float k = (float)spinStep / spinSeq.Count;
                nextSpin = now + 55 + 300 * k * k * k; // quick hops first, then slower and slower
                if (spinStep == spinSeq.Count) nextSpin = now + 560; // a short beat on the winner
                return;
            }
            spinning = false;
            int win = spinSeq[spinSeq.Count - 1];
            if (win >= 0 && win < items.Length && match[win]) Open(win, spinGame);
        }

        void StopSpin() { spinning = false; }

        // opens the pack page from a tile; from a game tile (or a surprise pick) that game is selected
        void Open(int i) { Open(i, items[i].GI); }
        void Open(int i, int game)
        {
            heroItem = i; sel = items[i].PI; selGame = game; detailFocus = null; openedFromGame = game >= 0; showHiddenRows = false;
            // opening a game: its picture is the cover from the start (no flash of the pack cover)
            var og = game >= 0 && game < items[i].P.Games.Length ? items[i].P.Games[game] : null;
            artOldKey = null; artOldA = 0;
            if (og != null && HasArt(og)) { artCurKey = og.Norm; artCurA = 1; } else { artCurKey = null; artCurA = 0; }
            Sfx.Play("open");
            hoverTile = -1; focusTile = i; tTarget = 1f; searchFocused = false; Cursor = Cursors.Default;
            overTool = null;
        }
        // ---- flip to the previous / next pack without leaving the pack page (buttons at the bottom right,
        // LB / RB on a controller, Page Up / Page Down or [ ] on the keyboard). It follows the order of the
        // tiles players came from (so with Favorites on, it only flips through their favorite packs).
        List<int> PackOrder()
        {
            var l = new List<int>();
            // packs flip between packs, standalone games between standalone games (in the order the grid shows them)
            bool solo = sel < packs.Length && IsStandalone(packs[sel]);
            if (!gamesView) foreach (int v in visible) if (v < items.Length && items[v].G == null && !l.Contains(items[v].PI) && IsStandalone(items[v].P) == solo) l.Add(items[v].PI);
            if (l.Count == 0 || !l.Contains(sel))
            {
                l.Clear();
                var ks = Enumerable.Range(0, packs.Length).Where(k => IsStandalone(packs[k]) == solo);
                if (solo) ks = ks.OrderBy(k => SortName(packs[k].Name), StringComparer.OrdinalIgnoreCase);
                l.AddRange(ks);
            }
            return l;
        }
        int NeighborPack(int dir)
        {
            var l = PackOrder();
            if (l.Count < 2) return -1;
            int at = Math.Max(0, l.IndexOf(sel));
            return l[(at + dir + l.Count) % l.Count];
        }
        
        // text too long for its space slides left until its end shows, waits, slides back, waits, and so on
        // (no wrap-around copy of the text chasing itself)
        static float PingPong(double ms, float dist, float speed, double waitMs)
        {
            if (ms <= 0 || dist <= 0) return 0;
            double travel = dist / speed * 1000.0, period = 2 * (travel + waitMs), u = ms % period;
            Func<double, float> ease = x => (float)(x * x * (3 - 2 * x));
            if (u < travel) return dist * ease(u / travel);
            u -= travel; if (u < waitMs) return dist;
            u -= waitMs; if (u < travel) return dist * (1 - ease(u / travel));
            return 0;
        }
        float packSlide; // -1..1 while the page slides to another pack
        void SwitchPack(int dir)
        {
            if (!Detail || t < 0.9f) return;
            int to = NeighborPack(dir);
            if (to < 0 || to == sel) return;
            sel = to; selGame = -1; openedFromGame = false; detailFocus = null; descRow = -1; showHiddenRows = false;
            artOldKey = null; artOldA = 0; artCurKey = null; artCurA = 0;
            overChip = overChipHeart = -1;
            for (int k = 0; k < chipHover.Length; k++) chipHover[k] = 0;
            // going back later flies the cover home to this pack's own tile, when it has one
            heroItem = -1;
            for (int k = 0; k < items.Length; k++) if (items[k].G == null && items[k].PI == to) { heroItem = k; break; }
            if (heroItem >= 0) focusTile = heroItem;
            packSlide = prefs.LessMotion ? 0 : dir;
            Sfx.Play("hover"); FullFor(500);
        }

        void Back()
        {
            if (tTarget > 0.5f) Sfx.Play("back");
            tTarget = 0f;
            focusTile = heroItem >= 0 && heroItem < match.Length && match[heroItem] ? heroItem : -1;
            overPlay = overBack = overSteam = overFav = overPackMenu = false; overChip = overChipHeart = -1;
            Cursor = Cursors.Default;
        }
        void Steam() { var u = packs[sel].Steam; if (string.IsNullOrEmpty(u)) return; try { Process.Start(new ProcessStartInfo(u) { UseShellExecute = true }); } catch { } }

        void Play()
        {
            var p = packs[sel];
            PlayGame(selGame >= 0 && selGame < p.Games.Length ? p.Games[selGame] : null);
        }

        // ---- back to the launcher when the game closes
        volatile bool hiddenForGame;
        bool launching;

        volatile bool gameOn; // from a game's start until the launcher is back: Discord shows the game, not the launcher
        void StartGameWatch(Process proc, string exe)
        {
            launching = true; gameOn = true;
            closeFade = 1f;
            hoverTile = -1; overChip = -1;
            string procName = Path.GetFileNameWithoutExtension(exe);
            var watcher = new System.Threading.Thread(() =>
            {
                try
                {
                    var started = DateTime.Now;
                    bool sawWindow = WaitForGameWindowToClose(proc);
                    // A pack that quits within a few seconds without ever showing a window has most likely
                    // restarted itself: only then wait briefly for the new copy and watch that one instead.
                    if (!sawWindow && (DateTime.Now - started).TotalSeconds < 8)
                    {
                        var until = DateTime.Now.AddSeconds(proc == null ? 30 : 4); // through Steam: Steam may take a while
                        while (DateTime.Now < until)
                        {
                            Process again = null;
                            try { again = Process.GetProcessesByName(procName).FirstOrDefault(); } catch { }
                            if (again != null) { WaitForGameWindowToClose(again); break; }
                            System.Threading.Thread.Sleep(100);
                        }
                    }
                }
                catch (Exception ex) { Paths.Log(ex, "game watch"); }
                try { BeginInvoke(new Action(ReturnFromGame)); } catch { }
            });
            watcher.IsBackground = true;
            watcher.Name = "game watch";
            watcher.Start();
        }

        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hWnd);

        // Returns as soon as the game's window is gone (no need to wait for the game to finish cleaning up).
        // The result says whether a game window was ever seen.
        static bool WaitForGameWindowToClose(Process p)
        {
            if (p == null) return false;
            bool sawWindow = false;
            DateTime goneSince = DateTime.MaxValue;
            while (true)
            {
                try
                {
                    if (p.HasExited) return sawWindow;
                    p.Refresh();
                    IntPtr h = p.MainWindowHandle;
                    bool visible = false;
                    try { visible = h != IntPtr.Zero && IsWindowVisible(h); } catch { visible = h != IntPtr.Zero; }
                    if (visible) { sawWindow = true; goneSince = DateTime.MaxValue; }
                    else if (sawWindow)
                    {
                        // the window must stay gone for half a second, so a quick switch to fullscreen
                        // (where the window is briefly replaced) never brings the launcher back mid-game
                        if (goneSince == DateTime.MaxValue) goneSince = DateTime.Now;
                        else if ((DateTime.Now - goneSince).TotalMilliseconds >= 500) return true;
                    }
                }
                catch { return sawWindow; }
                System.Threading.Thread.Sleep(100);
            }
        }

        void HideForGame()
        {
            if (settingsOpen) CloseSettings();
            hiddenForGame = true;
            try { if (guyWin != null) guyWin.Hide(); } catch { } // his own window: hidden too
            try { Hide(); } catch { }
            TrimMemory("game running"); // the game gets the memory instead
            Paths.Trace("hidden while the game runs");
        }

        void ReturnFromGame()
        {
            if (IsDisposed || loopDead) return;
            Paths.Trace("game closed, back to the launcher");
            launching = false; gameOn = false;
            LauncherPresence(); // back from the game: Discord shows the launcher again
            try { CountPlayTime(); } catch (Exception ex) { Paths.Log(ex, "play time"); }
            PutIntrosBack();
            if (introBlockedNote) { introBlockedNote = false; ShowToast("Could not skip the intro: Windows protects this game folder", 4200); }
            // back to the main grid
            tTarget = 0f; t = 0f; query = ""; searchFocused = false; UpdateFilter();
            foreach (var p in packs) p.Installed = File.Exists(ExePath(p));
            DropTileImages();
            appear = 0f; closeFade = 1f;
            try { Opacity = 0; } catch { }
            lastMs = clock.Elapsed.TotalMilliseconds;
            hiddenForGame = false;
            try { Show(); WindowState = FormWindowState.Normal; Activate(); } catch { }
            // same safety net as on start: never stay invisible
            var safety = new Timer { Interval = 1500 };
            safety.Tick += delegate { safety.Stop(); safety.Dispose(); if (appear < 1f) { appear = 1f; EndSeeThrough(); } };
            safety.Start();
            Invalidate();
        }

        // ---- skipping the Jackbox logo video: it is renamed while the pack runs, then named back
        const string IntroFile = "developerintro.usm", IntroAside = ".boxguy-skip";
        void MoveIntro(string dir)
        {
            try
            {
                string f = Path.Combine(Path.Combine(dir, "videos"), IntroFile);
                if (!File.Exists(f) || File.Exists(f + IntroAside)) return;
                File.Move(f, f + IntroAside);
                if (prefs.MovedIntros == null) prefs.MovedIntros = new List<string>();
                prefs.MovedIntros.Add(f); prefs.Save(); // saved first, so a crash still puts it back on the next start
                Paths.Trace("logo video moved aside: " + f);
            }
            catch (UnauthorizedAccessException ex)
            {
                // the folder is protected (often under Program Files): the intro plays as usual, and the player is
                // told why once per pack folder each run, when the launcher comes back (it is hidden while the game runs)
                Paths.Log(ex, "skip logo");
                if (introWarned.Add(dir.ToLowerInvariant())) introBlockedNote = true;
            }
            catch (Exception ex) { Paths.Log(ex, "skip logo"); }
        }
        readonly HashSet<string> introWarned = new HashSet<string>(); bool introBlockedNote;
        void PutIntrosBack()
        {
            if (prefs.MovedIntros == null || prefs.MovedIntros.Count == 0) return;
            foreach (var f in prefs.MovedIntros.ToList())
            {
                try
                {
                    if (File.Exists(f + IntroAside) && !File.Exists(f)) File.Move(f + IntroAside, f);
                    if (File.Exists(f) || !File.Exists(f + IntroAside)) prefs.MovedIntros.Remove(f);
                    Paths.Trace("logo video put back: " + f);
                }
                catch (Exception ex) { Paths.Log(ex, "put logo back"); } // the game may still hold it: tried again next time
            }
            prefs.Save();
        }

        // game == null opens the pack menu; otherwise the pack starts straight in that game
        void PlayGame(Game game)
        {
            var p = packs[sel];
            var exe = ExePath(p);
            if (!File.Exists(exe))
            {
                p.Installed = false;
                Bitmap stale; if (tileImgs.TryGetValue(p, out stale)) { stale.Dispose(); tileImgs.Remove(p); }
                foreach (var d in tileBank.Values) if (d.TryGetValue(p, out stale)) { stale.Dispose(); d.Remove(p); }
                return;
            }
            try
            {
                var dir = Path.GetDirectoryName(exe);
                Directory.SetCurrentDirectory(dir);
                if (prefs.SkipLogo) MoveIntro(dir);
                if (game != null && game.LaunchPath != null && game.LaunchPath.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                {
                    // a game with its own exe (chosen in Edit Game): started on its own, in its own folder
                    string gexe = Path.IsPathRooted(game.LaunchPath) ? game.LaunchPath : Path.Combine(dir, game.LaunchPath);
                    var gpsi = new ProcessStartInfo(gexe) { WorkingDirectory = Path.GetDirectoryName(gexe), UseShellExecute = true };
                    Paths.Trace("launch " + p.Name + " / " + game.Name + " from its own exe " + gexe);
                    var gproc = Process.Start(gpsi);
                    RememberPlayed(p, game);
                    Sfx.Play("launch");
                    StartGameWatch(gproc, gexe);
                    return;
                }
                if (p.Args != null && p.Args.StartsWith("steam:"))
                {
                    // started through Steam (it passes the game's own launch setting)
                    Paths.Trace("launch " + p.Name + " through Steam");
                    Process.Start(new ProcessStartInfo("steam://rungameid/" + p.Args.Substring(6)) { UseShellExecute = true }); // a link: opened by Windows (Steam)
                    RememberPlayed(p, game);
                    Sfx.Play("launch");
                    StartGameWatch(null, exe);
                    return;
                }
                var psi = new ProcessStartInfo(exe) { WorkingDirectory = dir, UseShellExecute = true };
                if (game != null && game.LaunchPath != null)
                    psi.Arguments = "-launchTo " + game.LaunchPath + " -jbg.config isBundle=false";
                else if (!string.IsNullOrEmpty(p.Args)) psi.Arguments = p.Args;
                Paths.Trace("launch " + p.Name + (game != null ? " / " + game.Name : "") + " " + psi.Arguments);
                var proc = Process.Start(psi);
                RememberPlayed(p, game);
                Sfx.Play("launch");
                StartGameWatch(proc, exe);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Could not start the game:\n" + ex.Message, "Launch failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        protected override void OnKeyPress(KeyPressEventArgs e)
        {
            FullFor();
            base.OnKeyPress(e);
            if (closing || settingsOpen || helpOpen || tourStep >= 0 || spinning || char.IsControl(e.KeyChar)) return; // nothing types behind the Controls page
            if (e.KeyChar == ' ' && query.Length == 0 && !searchFocused) return;
            if (query.Length >= 40) return;
            searchFocused = true;
            SetQuery((searchAll ? "" : query) + e.KeyChar); // typing over a selection replaces it
            e.Handled = true;
        }

        // Ctrl+Shift+F12: a picture of the launcher exactly as it is on screen, saved to data\shots (used for the README).
        // A plain dark sheet is slipped in right behind the launcher for a moment, so everything that is really shown
        // (the box guy over the edge, on Settings or at home, the window's border) is in the picture on a clean background.
        bool shooting;
        void SaveShot()
        {
            if (shooting) return; shooting = true;
            Form sheet = null;
            try
            {
                var win = Bounds; // the whole window, border included
                var scr = Screen.FromControl(this).Bounds;
                int m = (int)(300 * baseScale);
                var area = Rectangle.Intersect(scr, Rectangle.FromLTRB(win.Left - m, win.Top - m, win.Right + 40, win.Bottom + 40));
                sheet = new Form { FormBorderStyle = FormBorderStyle.None, ShowInTaskbar = false, StartPosition = FormStartPosition.Manual, BackColor = Color.FromArgb(22, 22, 22), Bounds = area, Text = "" };
                // shown without taking the focus, just below the launcher (and so below the box guy, who belongs to it)
                SetWindowPos(sheet.Handle, Handle, area.X, area.Y, area.Width, area.Height, 0x0010 | 0x0040);
                var s = sheet;
                var t = new Timer { Interval = 250 };
                t.Tick += delegate
                {
                    t.Stop(); t.Dispose();
                    try
                    {
                        using (var shot = new Bitmap(area.Width, area.Height, System.Drawing.Imaging.PixelFormat.Format32bppArgb))
                        {
                            using (var g = Graphics.FromImage(shot)) g.CopyFromScreen(area.Location, Point.Empty, area.Size);
                            // trim to what is not the plain sheet, with a little room around it
                            var used = NotSheet(shot, Color.FromArgb(22, 22, 22));
                            used = Rectangle.Intersect(new Rectangle(0, 0, shot.Width, shot.Height), Rectangle.Inflate(used, 10, 10));
                            using (var cut = shot.Clone(used, shot.PixelFormat))
                            {
                                string dir = Path.Combine(Paths.Data, "shots"); Directory.CreateDirectory(dir);
                                string f = Path.Combine(dir, "shot-" + DateTime.Now.ToString("yyyyMMdd-HHmmss-fff") + ".png");
                                cut.Save(f, System.Drawing.Imaging.ImageFormat.Png);
                                Paths.Trace("screenshot saved: " + f);
                            }
                        }
                        Sfx.Play("tick");
                    }
                    catch (Exception e) { Paths.Trace("screenshot failed: " + e.Message); }
                    finally { try { s.Close(); s.Dispose(); } catch { } shooting = false; }
                };
                t.Start();
                sheet = null;
            }
            catch (Exception e) { Paths.Trace("screenshot failed: " + e.Message); shooting = false; }
            finally { if (sheet != null) try { sheet.Dispose(); } catch { } }
        }
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
        static Rectangle NotSheet(Bitmap b, Color bg)
        {
            int x0 = b.Width, y0 = b.Height, x1 = -1, y1 = -1;
            var d = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), System.Drawing.Imaging.ImageLockMode.ReadOnly, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            try
            {
                var row = new byte[b.Width * 4];
                for (int y = 0; y < b.Height; y++)
                {
                    System.Runtime.InteropServices.Marshal.Copy(IntPtr.Add(d.Scan0, y * d.Stride), row, 0, row.Length);
                    for (int x = 0; x < b.Width; x++)
                    {
                        int o = x * 4;
                        if (Math.Abs(row[o] - bg.B) + Math.Abs(row[o + 1] - bg.G) + Math.Abs(row[o + 2] - bg.R) > 12)
                        { if (x < x0) x0 = x; if (x > x1) x1 = x; if (y < y0) y0 = y; y1 = y; }
                    }
                }
            }
            finally { b.UnlockBits(d); }
            return x1 < 0 ? new Rectangle(0, 0, b.Width, b.Height) : Rectangle.FromLTRB(x0, y0, x1 + 1, y1 + 1);
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            idleCalm = false;
            if (keyData == (Keys.Control | Keys.Shift | Keys.F12)) { SaveShot(); return true; } // before anything else, so the hints and focus stay as they are
            if (tvAuto && !fromPad) BeginInvoke(new Action(() => SetTvAuto(false))); // a real key press (the phone remote's keys keep the TV layout)
            if (!fromPad && padNav) { padNav = false; FullFor(200); } // the keyboard's hints show from now on (arrow keys keep what they pick)
            FullFor();
            if (closing || launching) return true;
            if (tourStep >= 0 && keyData != Keys.F11)
            {
                // the tour: right, Enter, Space or Tab go on, left goes back, Esc skips it; nothing else gets through
                var tk = keyData & Keys.KeyCode;
                if (tk == Keys.Escape) TourPress("skip");
                else if (tk == Keys.Left || tk == Keys.Back) TourPress("back");
                else if (tk == Keys.Right || tk == Keys.Enter || tk == Keys.Space || tk == Keys.Tab) TourPress("next");
                return true;
            }
            if (helpOpen)
            {
                var kc = keyData & Keys.KeyCode;
                if (kc == Keys.ControlKey || kc == Keys.ShiftKey || kc == Keys.Menu || kc == Keys.LWin || kc == Keys.RWin) return true; // a modifier on its own (the start of a shortcut) keeps the list open
                int pg = kc == Keys.Left || kc == Keys.PageUp ? -1 : kc == Keys.Right || kc == Keys.PageDown ? 1 : 0;
                HelpPress(kc == Keys.Up || kc == Keys.Down || kc == Keys.Tab, kc == Keys.Down || kc == Keys.Tab, kc == Keys.Enter || kc == Keys.Space, pg);
                return true;
            } // left and right turn the page, up and down pick a link, Enter opens it, any other key closes the list
            if (gsOpen && !quitAsk && keyData != Keys.F11) return GsKey(keyData);
            if (pollOpen && !quitAsk && keyData != Keys.F11) return PollKey(keyData);
            if (keyData != Keys.F11 && WelcKey(keyData)) return true;
            if (!quitAsk && keyData != Keys.F11 && RecapKey(keyData)) return true;
            if (!quitAsk && keyData != Keys.F11 && UpdKey(keyData)) return true;
            if (keyData == (Keys.Control | Keys.T) && !settingsOpen && !quitAsk) { OpenRecap(false); return true; }
            if (!quitAsk && keyData != Keys.F11 && QueueKey(keyData)) return true;
            if (!quitAsk && keyData != Keys.F11 && MoreKey(keyData)) return true;
            if (keyData == (Keys.Control | Keys.Q) && !settingsOpen && !quitAsk) { QueueHere(); return true; }
            // the queue list itself (the QUEUE button at the bottom left): Ctrl + Shift + Q
            if (keyData == (Keys.Control | Keys.Shift | Keys.Q) && !settingsOpen && !quitAsk)
            {
                if (queueOpen || (prefs.Queue != null && prefs.Queue.Count > 0)) ToggleQueueList();
                else { ShowToast("The queue is empty: Ctrl + Q (or hold X) queues the game you point at"); Sfx.Play("nope"); }
                return true;
            }
            if (keyData == (Keys.Control | Keys.P) && !settingsOpen && !quitAsk) { OpenPoll(); return true; }
            if ((keyData == Keys.F1 || keyData == (Keys.Shift | Keys.OemQuestion)) && !settingsOpen && !quitAsk && !(searchFocused && query.Length > 0)) { ToggleHelp(); return true; }
            if (searchAll) switch (keyData & Keys.KeyCode) // moving away (arrows, Tab, Enter, Esc...) drops the selection
                {
                    case Keys.Left: case Keys.Right: case Keys.Up: case Keys.Down: case Keys.Home: case Keys.End:
                    case Keys.Tab: case Keys.Enter: case Keys.Escape: searchAll = false; headerChanged = true; break;
                }
            if (oskOpen && !quitAsk && (oskTarget == null || fromPad))
            {
                switch (keyData)
                {
                    case Keys.Left: case Keys.Right: case Keys.Up: case Keys.Down: return OskKeyNav(keyData);
                    case Keys.Enter: OskPress(oskSel); return true;
                    case Keys.Escape: CloseOsk(true); return true;
                }
                // a real keyboard still types as usual
            }
            if (quitAsk)
            {
                if (keyData == Keys.Enter || keyData == Keys.Space) AnswerQuit(true);
                else if (keyData == Keys.Escape) AnswerQuit(false);
                return true;
            }
            if (settingsOpen)
            {
                if (keyData == Keys.F11) { SetFullscreen(!fullscreen); return true; }
                if (fromPad && SettingsPadKey(keyData)) return true;
                if (keyData == Keys.Escape) { CloseSettings(); return true; }
                // the Themes page: the arrow keys flip through the themes, Enter puts the one on the stage on
                if (settingsTab == 4 && !quitAsk && settingsAnim > 0.9f)
                {
                    if (keyData == Keys.Left || keyData == Keys.Right) { FlipTheme(keyData == Keys.Left ? -1 : 1); return true; }
                    if (keyData == Keys.Enter) { int t0 = ThemeShown(); if (C.Themes[t0] != C.Cur) PutOnTheme(t0); return true; }
                }
                return base.ProcessCmdKey(ref msg, keyData);
            }
            if (spinning)
            {
                if (keyData == Keys.Escape) StopSpin();
                return true; // the pick is on its way: keys wait
            }
            if (catOpen && !(uiFocus != null && uiFocus.Length == 2 && uiFocus[0] == 's')
                && (keyData == Keys.Up || keyData == Keys.Down || keyData == Keys.Left || keyData == Keys.Right || keyData == Keys.Enter || keyData == Keys.Space))
                uiFocus = "s" + sortMode; // the sort menu was opened with the mouse: the keys still drive it
            if (uiFocus != null && UiKey(keyData)) return true;
            if (Detail && t > 0.9f && DetailKey(keyData)) return true;
            switch (keyData)
            {
                case Keys.Control | Keys.Oemcomma:
                    OpenSettings(); return true;
                case Keys.Control | Keys.Shift | Keys.P:
                    perfOn = !perfOn; perfFrom = clock.Elapsed.TotalMilliseconds; perfFrames = 0; perfMs = 0; perfFull = 0;
                    ShowToast(perfOn ? "Speed check on: writing to data\\startup.log" : "Speed check off");
                    return true;
                case Keys.Control | Keys.Shift | Keys.G:
                    SwitchCard(card == null, false); return true;
                case Keys.F11:
                case Keys.Alt | Keys.Enter:
                    SetFullscreen(!fullscreen); return true;
                case Keys.Tab:
                case Keys.Shift | Keys.Tab:
                    if (!Detail && !searchFocused) SetView(!gamesView);
                    else if (!Detail) { searchFocused = false; SetView(!gamesView); }
                    return true;
                case Keys.Control | Keys.R:
                    if (Detail && packs[sel].Installed && PackSurprisePool(packs[sel]).Count >= 2) { PackSurprise(); return true; } // on a pack page: a game from this pack
                    if (Detail) Back();
                    Surprise(); return true;
                case Keys.D1: case Keys.D2: case Keys.D3: case Keys.D4: case Keys.D5:
                case Keys.D6: case Keys.D7: case Keys.D8: case Keys.D9:
                    if (Detail && query.Length == 0 && !searchFocused)
                    {
                        int gi = keyData - Keys.D1;
                        if (gi < packs[sel].Games.Length && packs[sel].Installed) PlayGame(packs[sel].Games[gi]);
                        return true;
                    }
                    return base.ProcessCmdKey(ref msg, keyData);
                case Keys.Control | Keys.Oemplus: case Keys.Control | Keys.Add:
                    if (!Detail && !settingsOpen) ResizeTiles(1); return true;
                case Keys.Control | Keys.OemMinus: case Keys.Control | Keys.Subtract:
                    if (!Detail && !settingsOpen) ResizeTiles(-1); return true;
                case Keys.Control | Keys.D0: case Keys.Control | Keys.NumPad0:
                    if (!Detail && !settingsOpen) ResizeTiles(0); return true;
                // the < and > keys (with Shift or without), [ ] and Page Up / Down: the pack before or after
                case Keys.PageUp: case Keys.OemOpenBrackets: case Keys.Oemcomma: case Keys.Shift | Keys.Oemcomma:
                    if (Detail) { SwitchPack(-1); return true; }
                    return base.ProcessCmdKey(ref msg, keyData);
                case Keys.PageDown: case Keys.OemCloseBrackets: case Keys.OemPeriod: case Keys.Shift | Keys.OemPeriod:
                    if (Detail) { SwitchPack(1); return true; }
                    return base.ProcessCmdKey(ref msg, keyData);
                case Keys.F2: case Keys.Control | Keys.E:
                    EditHere(false); return true;
                case Keys.Control | Keys.N:
                    NextTrack(); return true;
                case Keys.Control | Keys.M:
                    musicOn = !musicOn; prefs.MusicOff = !musicOn; prefs.Save(); ShowToast(musicOn ? "Music on" : "Music off"); return true;
                case Keys.Control | Keys.F:
                    searchFocused = true; if (Detail) Back(); return true;
                case Keys.Escape:
                    if (catOpen) catOpen = false;
                    else if (query.Length > 0) { SetQuery(""); searchFocused = false; }
                    else if (searchFocused) searchFocused = false;
                    else if (Detail) Back();
                    else if (fullscreen) SetFullscreen(false); // nothing else to close: Esc leaves full screen
                    return true;
                case Keys.Control | Keys.A:
                    if (query.Length > 0 && !Detail) { searchAll = true; searchFocused = true; headerChanged = true; }
                    return true;
                case Keys.Delete:
                    if (searchAll || (searchFocused && query.Length > 0)) { SetQuery(""); return true; }
                    return base.ProcessCmdKey(ref msg, keyData);
                case Keys.Back:
                    if (searchAll && query.Length > 0) SetQuery("");
                    else if (query.Length > 0 && (searchFocused || !Detail)) SetQuery(query.Substring(0, query.Length - 1));
                    else if (Detail) Back();
                    return true;
                case Keys.Control | Keys.Back:
                    SetQuery(""); return true;
                case Keys.Enter:
                    if (Detail) Play();
                    else
                    {
                        int target = focusTile >= 0 && match[focusTile] ? focusTile : hoverTile >= 0 ? hoverTile : (visible.Count > 0 ? (query.Length > 0 || heroItem < 0 || !match[heroItem] ? visible[0] : heroItem) : -1);
                        if (target >= 0) Open(target);
                    }
                    return true;
                case Keys.Space:
                    if (query.Length > 0 || searchFocused) return base.ProcessCmdKey(ref msg, keyData);
                    if (Detail) Play();
                    else
                    {
                        int target = focusTile >= 0 ? focusTile : hoverTile >= 0 ? hoverTile : heroItem;
                        if (target >= 0 && target < match.Length && match[target]) Open(target);
                    }
                    return true;
                case Keys.Up: case Keys.Down:
                    if (Detail)
                    {
                        // pick a game on the pack page (above the first one = the whole pack)
                        int ng = packs[sel].Games.Length;
                        if (ng == 0) return true;
                        int before = selGame;
                        if (keyData == Keys.Down) { int nd = NextRow(selGame, 1); if (nd < ng) selGame = nd; else if (selGame >= 0 && !queueOpen) { OpenQueueFromBelow(); return true; } } // past the last game: the queue
                        else selGame = NextRow(selGame, -1);
                        if (selGame != before) Sfx.Play("hover");
                        return true;
                    }
                    goto case Keys.Left;
                case Keys.Left: case Keys.Right:
                    if (!Detail && visible.Count > 0)
                    {
                        searchFocused = false;
                        int cur = focusTile >= 0 ? focusTile : (hoverTile >= 0 ? hoverTile : -1);
                        int s = cur >= 0 ? visible.IndexOf(cur) : -1;
                        if (s < 0) { focusTile = visible[0]; return true; }
                        if (keyData == Keys.Left) s = Math.Max(0, s - 1);
                        if (keyData == Keys.Right) s = Math.Min(visible.Count - 1, s + 1);
                        if (keyData == Keys.Up || keyData == Keys.Down)
                        {
                            int ns = SlotAbove(s, keyData == Keys.Up);
                            if (ns < 0)
                            {
                                if (keyData == Keys.Up) { EnterUi(SlotRect(s).X + SlotRect(s).Width / 2); return true; } // top row: up into the toolbar
                                // the last row: down once more opens the queue, the QUEUE button just below (a controller's
                                // way to it; the keyboard also has Ctrl + Shift + Q)
                                if (keyData == Keys.Down && !queueOpen) { OpenQueueFromBelow(); return true; }
                                ns = s;
                            }
                            s = ns;
                        }
                        if (focusTile != visible[s]) Sfx.Play("hover");
                        focusTile = visible[s]; hoverTile = -1;
                        ScrollToSlot(s);
                    }
                    return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        // =================================================================
        // Settings: Update Catalog (add, edit, hide or remove packs)
        // =================================================================
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr w, string l);

        class Entry { public string Key, Name, BuiltinKey; public Pack P; public bool Hidden, IsCustom, Edited; public int CIdx = -1, Order, Found = -1; public string Disp; }

        bool settingsOpen, overGear, fetching, controlsShown; int controlsTab = -1;
        float settingsAnim, gearSpin, gearHover, listScroll;
        string overBtn, editKey, pendingCover, settingsMsg, previewKey;
        bool settingsMsgOk;
        Pack editingPack;
        Image previewImg;
        readonly Dictionary<string, float> btnHover = new Dictionary<string, float>();
        string[] btnKeys;
        TextBox tbName, tbFolder, tbExe, tbSteam, tbDesc, tbGames;
        TextBox[] Visibles { get { return settingsTab == 2 ? new[] { tbGName, tbGDesc } : steamChoices != null ? new[] { tbName, tbExe, tbSteam } : new[] { tbName, tbExe, tbSteam, tbDesc }; } }
        // editing a pack that is in the collection: its games show as pictures (the text list is kept for new packs)
        // the games in the row: the pack's own when it is in the collection, or the lines of the list for a new one
        bool rowFromText; // a new game file was picked: the row shows the new list until the pack is saved
        int removeArmed = -1; double removeArmedAt; // the x on a game was clicked once: a second click (soon after) removes it
        static RectangleF GameRowX(RectangleF r) { return new RectangleF(r.Right - 17, r.Y + 2, 15, 15); }
        void RemoveRowGame(int gi)
        {
            var names = RowGames();
            if (gi < 0 || gi >= names.Length) return;
            if (removeArmed != gi || clock.Elapsed.TotalMilliseconds - removeArmedAt > 3000) { removeArmed = gi; removeArmedAt = clock.Elapsed.TotalMilliseconds; Msg("Click the x again to remove " + names[gi] + " from this pack.", true); return; }
            removeArmed = -1;
            var lines = tbGames.Text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries).Where(l => l.Trim().Length > 0).ToList();
            int li = lines.FindIndex(l => { int d = l.IndexOf(" - ", StringComparison.Ordinal); return (d > 0 ? l.Substring(0, d) : l).Trim() == names[gi]; });
            if (li < 0) return;
            lines.RemoveAt(li);
            tbGames.Text = string.Join("\r\n", lines);
            if (editKey != null && editingPack != null)
            {
                // a pack in the collection: saved right away, and still open for editing
                string key = editKey, nm = names[gi];
                SavePack();
                if (Entries().Any(x => x.Key == key)) BeginEdit(key);
                Msg("Removed " + nm + " from the pack.", true);
            }
            else Msg("Removed " + names[gi] + ".", true);
        }
        string[] RowGames()
        {
            if (editKey != null && editingPack != null && !rowFromText) return editingPack.Games.Select(x => x.Name).ToArray();
            return tbGames.Text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries).Select(l => { int d = l.IndexOf(" - ", StringComparison.Ordinal); return (d > 0 ? l.Substring(0, d) : l).Trim(); }).Where(x => x.Length > 0).ToArray();
        }
        RectangleF GameRowR(int i, int n)
        {
            // one row: as big as the width allows (and no taller than the space with the names under it), and set in the
            // middle of the space from top to bottom, so a long row of small pictures does not leave a gap below
            var f = FGames; float gap = 8, label = 22;
            float w = Math.Min((f.Height - label) * 460f / 215f, (f.Width - gap * n) / (n + 1)), h = w * 215f / 460f;
            float y = f.Y + Math.Max(0, (f.Height - h - label) / 2);
            return new RectangleF(f.X + i * (w + gap), y, w, h);
        }
        TextBox[] AllBoxes { get { return new[] { tbName, tbExe, tbSteam, tbDesc, tbGames, tbGName, tbGDesc }; } }

        // the Settings panel, in the middle of the view: the view is taller than 640 on tall windows and at Tiny, and
        // the panel moves down by half the extra (it used to stay at the top, off center)
        // In a view shorter than 640 (Big and Chonky in full screen) it moves up into its margin instead (down to 10
        // from the top), so it can grow there too: with the full 40 above and below it could not, and full screen
        // Settings looked the same at every Launcher size
        static RectangleF ModalR { get { return new RectangleF(80, Math.Max(10, 40 + (H - 640) / 2f), 880, 560); } }
        static float LX { get { return ModalR.X + 38; } }
        static float RX { get { return ModalR.X + 370; } }
        const float LW = 292, RWd = 472, RowH = 44, RowGap = 6;
        static RectangleF ListR { get { return new RectangleF(LX, ModalR.Y + 124, LW, 200); } }
        static RectangleF ScanR { get { return new RectangleF(LX + LW - 10 - 76, ModalR.Y + 100, 76, 22); } } // looks for new installs right away; centered on the ALL PACKS line, its right edge on the rows
        static RectangleF FName { get { return new RectangleF(RX, ModalR.Y + 122, RWd, 34); } }
        static RectangleF FExe { get { return new RectangleF(RX, ModalR.Y + 186, RWd - 110, 34); } }
        static RectangleF FSteam { get { return new RectangleF(RX, ModalR.Y + 250, RWd - 110, 34); } }
        static RectangleF FDesc { get { return new RectangleF(RX, ModalR.Y + 314, RWd, 48); } }
        static RectangleF FGames { get { return new RectangleF(RX, ModalR.Y + 392, RWd, 88); } }
        static RectangleF Thumb { get { return new RectangleF(LX, ModalR.Y + 378, 166, 76); } }
        static RectangleF JumpR { get { return new RectangleF(LX, ModalR.Bottom - 46, 160, 30); } }
        static RectangleF MotionR { get { return new RectangleF(LX + 168, ModalR.Bottom - 46, 148, 30); } }
        // the three buttons under the form, 12 apart, never on top of each other
        static RectangleF SaveR { get { return new RectangleF(RX + RWd - 180, ModalR.Y + 508, 180, 34); } }
        static RectangleF CancelR { get { return new RectangleF(RX, ModalR.Y + 508, 100, 34); } }
        static RectangleF ResetR { get { return new RectangleF(RX + 112, ModalR.Y + 508, 168, 34); } }

        static int PackOrder(string shortName)
        {
            var m = System.Text.RegularExpressions.Regex.Match(shortName ?? "", @"^Party Pack (\d+)$", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            return m.Success ? int.Parse(m.Groups[1].Value) : 100000;
        }

        List<Entry> entriesCache;
        List<Entry> Entries()
        {
            if (entriesCache != null) return entriesCache;
            var list = new List<Entry>();
            foreach (var b in Data.All())
            {
                int idx = custom.FindIndex(c => c.Replaces == b.BuiltinKey);
                bool hidden = idx >= 0 && custom[idx].Hidden;
                var p = packs.FirstOrDefault(x => !x.Custom && x.BuiltinKey == b.BuiltinKey);
                list.Add(new Entry { Key = "b:" + b.BuiltinKey, BuiltinKey = b.BuiltinKey, P = hidden ? null : p, Name = hidden || p == null ? b.Name : p.Name, Hidden = hidden, Edited = idx >= 0 && !hidden, CIdx = idx, Order = PackOrder(b.Short), Disp = hidden || p == null ? b.Short : p.Short });
            }
            for (int i = 0; i < custom.Count; i++)
            {
                if (custom[i].Replaces != null) continue;
                var p = packs.FirstOrDefault(x => x.Custom && x.CustomIndex == i);
                list.Add(new Entry { Key = "c:" + i, P = custom[i].Hidden ? null : p, Hidden = custom[i].Hidden, Name = custom[i].Name, IsCustom = true, CIdx = i, Order = PackOrder(Catalog.ShortName(custom[i].Name)), Disp = Catalog.ShortName(custom[i].Name) });
            }
            for (int i = 0; i < foundAsk.Count; i++) list.Add(new Entry { Key = "fd:" + i, Name = foundAsk[i].Name, Disp = foundAsk[i].Name, Found = i, Order = -1 }); // on top, so players see them
            return entriesCache = list.Select((e, i) => new { e, i }).OrderBy(x => x.e.Order).ThenBy(x => x.i).Select(x => x.e).ToList();
        }

        float MaxListScroll(int count) { return Math.Max(0, count * (RowH + RowGap) - RowGap - ListR.Height); }

        RectangleF RowRect(int i) { return new RectangleF(ListR.X, ListR.Y + i * (RowH + RowGap) - listScroll, ListR.Width - 10, RowH); }

        List<KeyValuePair<string, RectangleF>> SettingsButtons()
        {
            var l = new List<KeyValuePair<string, RectangleF>>();
            Action<string, RectangleF> add = (id, r) => l.Add(new KeyValuePair<string, RectangleF>(id, r));
            add("close", new RectangleF(ModalR.Right - 56, ModalR.Y + 22, 32, 32));
            add("tab:1", TabR(0)); add("tab:4", TabR(1)); add("tab:0", TabR(2)); add("tab:3", TabR(3));
            if (settingsTab == 1) { foreach (var kv in GeneralButtons()) l.Add(kv); return l; }
            if (settingsTab == 4)
            {
                // the arrows and buttons first: they sit over the edges of the stage
                if (!padNav) { add("thprev", ThemePrevR); add("thnext", ThemeNextR); } // a controller browses with the swatches
                if (C.Themes[ThemeShown()] != C.Cur && !padNav) add("thput", ThemePutR); // a controller puts it on with A on its swatch
                for (int i = 0; i < C.Themes.Length; i++) add("th:" + i, ThemeSwatchHitR(i));
                if (!padNav) add("thstage", ThemeStageR); // a click on the picture puts it on too
                return l;
            }
            if (settingsTab == 3) { for (int k = 0; k < 3; k++) add("g:range:" + k, StatsRangeR(k)); var dc = StatsDataR; float bw = (dc.Width - 32 - 16) / 3; add("g:backup", new RectangleF(dc.X + 16, dc.Bottom - 46, bw, 30)); add("g:restore", new RectangleF(dc.X + 16 + bw + 8, dc.Bottom - 46, bw, 30)); add("g:reset", new RectangleF(dc.X + 16 + 2 * (bw + 8), dc.Bottom - 46, bw, 30)); return l; }
            if (settingsTab == 2) { foreach (var kv in GameEditButtons()) if (!kv.Key.StartsWith("tab:")) l.Add(kv); return l; }
            if (steamChoices != null)
            {
                // the Steam choices sit on top of the form: only they, the window's close and the tabs answer meanwhile
                for (int i = 0; i < steamChoices.Count; i++) add("sc:" + i, SteamChoiceR(i));
                add("sc:none", SteamChoiceR(steamChoices.Count));
                return l;
            }
            add("scan", ScanR);
            add("browse", new RectangleF(RX + RWd - 100, FExe.Y, 100, 34));
            add("steam", new RectangleF(RX + RWd - 100, FSteam.Y, 100, 34));
            add("img", new RectangleF(LX + 180, Thumb.Y, 112, 34));
            add("imgauto", new RectangleF(LX + 180, Thumb.Y + 42, 112, 34));
            add("save", SaveR);
            { int n = RowGames().Length; for (int i = 0; i < n; i++) { add("egx:" + i, GameRowX(GameRowR(i, n))); add("eg:" + i, GameRowR(i, n)); } add("eg:add", GameRowR(n, n)); }
            if (editKey != null) add("cancel", CancelR); else add("clear", CancelR);
            if (editKey != null && editKey.StartsWith("b:") && custom.Any(c => c.Replaces == editKey.Substring(2))) add("reset", ResetR);
            var es = Entries();
            for (int i = 0; i < es.Count; i++)
            {
                var r = RowRect(i);
                if (r.Bottom < ListR.Y + 6 || r.Y > ListR.Bottom - 6) continue;
                var br = new RectangleF(r.Right - 32, r.Y + 9, 26, 26);
                add((es[i].Hidden ? "rs:" : "rm:") + es[i].Key, br);
                add("row:" + es[i].Key, r);
            }
            return l;
        }

        string SettingsButtonAt(PointF pt)
        {
            foreach (var b in SettingsButtons())
            {
                if (b.Key.StartsWith("row:") || b.Key.StartsWith("rm:") || b.Key.StartsWith("rs:"))
                    if (!ListR.Contains(pt)) continue;
                if (b.Value.Contains(pt)) return b.Key;
            }
            return null;
        }

        void BuildSettingsControls()
        {
            Func<RectangleF, bool, TextBox> make = (r, multi) =>
            {
                var tb = new TextBox
                {
                    BorderStyle = BorderStyle.None, BackColor = C.Panel2, ForeColor = C.Cur.Mono ? C.T(Color.White) : Color.White,
                    Font = BoxFont(10.5f), Visible = false,
                    Multiline = multi, AcceptsReturn = multi, WordWrap = multi
                };
                if (multi)
                {
                    tb.ScrollBars = ScrollBars.None; // the Windows scrollbar is a white box here: a slim one is drawn in Field instead
                    tb.MouseWheel += (o, e) =>
                    {
                        if (IsMono) return;
                        Native.SendMessage(tb.Handle, 0x00B6 /* EM_LINESCROLL */, IntPtr.Zero, (IntPtr)(-Math.Sign(e.Delta) * 2));
                        var he = e as HandledMouseEventArgs; if (he != null) he.Handled = true;
                        settingsDirty = true; panelSnapStale = true;
                    };
                    tb.KeyUp += delegate { settingsDirty = true; };
                    tb.MouseUp += delegate { settingsDirty = true; };
                }
                Controls.Add(tb);
                tbLayout.Add(new KeyValuePair<TextBox, RectangleF>(tb, new RectangleF(r.X, r.Y - ModalR.Y, r.Width, r.Height))); // kept from the panel's top: the panel moves (see ModalR)
                using (UseLayer(NeedSettings.Width, NeedSettings.Height)) PlaceTextBox(tb, r);
                tb.GotFocus += delegate { settingsDirty = true; };
                tb.LostFocus += delegate { settingsDirty = true; };
                tb.TextChanged += delegate { settingsDirty = true; };
                return tb;
            };
            tbName = make(FName, false);
            tbExe = make(FExe, false);
            tbSteam = make(FSteam, false);
            // a pasted Steam link on a new pack fetches by itself (on a pack players are editing, only the button does, so nothing is overwritten by surprise)
            tbSteam.TextChanged += delegate
            {
                string id = SteamInfo.AppId(tbSteam.Text);
                if (id == null || id == autoSteamId || editKey != null || fetching) return;
                autoSteamId = id; FetchSteam();
            };
            tbDesc = make(FDesc, true);
            tbGames = make(FGames, true);
            tbFolder = new TextBox { Visible = false }; // keeps the chosen folder, never shown
            tbGName = make(FGName, false);
            tbGDesc = make(FGDesc, true);
            Cue(tbName, "The Jackbox Party Pack 12");
            Cue(tbExe, "Click Browse to pick the game folder");
            Cue(tbSteam, "https://store.steampowered.com/app/...");
        }

        readonly List<KeyValuePair<TextBox, RectangleF>> tbLayout = new List<KeyValuePair<TextBox, RectangleF>>();

        void PlaceTextBox(TextBox tb, RectangleF r)
        {
            float ws = scale * rf, ox = offX * rf, oy = offY * rf; // the boxes are real windows: placed in window pixels
            float fs = 10.5f * ws / baseScale;
            if (Math.Abs(tb.Font.Size - fs) > 0.05f) tb.Font = BoxFont(fs);
            int x = (int)Math.Round(ox + (r.X + 12) * ws), w = (int)Math.Round((r.Width - 24) * ws);
            if (tb.Multiline) tb.Bounds = new Rectangle(x, (int)Math.Round(oy + (r.Y + 7) * ws), w, (int)Math.Round((r.Height - 14) * ws));
            else
            {
                // Win32 EDIT's PreferredHeight includes extra descent/leading below the baseline, which makes text sit
                // ~13% of PreferredHeight above the visual center of the pill; nudge down so capitals align with adjacent buttons
                int ph = tb.PreferredHeight;
                int y = (int)Math.Round(oy + r.Y * ws + (r.Height * ws - ph) / 2f + ph * 0.13f);
                tb.Bounds = new Rectangle(x, y, w, ph);
            }
        }

        void LayoutTextBoxes()
        {
            // asked from inside a layer (a click in Settings), the layer of that moment may be out of date (the size just
            // changed): the boxes are placed from the main view, which works out the layer afresh
            if (layerSave != null) { InMain(LayoutTextBoxes); return; }
            using (UseLayer(NeedSettings.Width, NeedSettings.Height))
                foreach (var kv in tbLayout) { var r = kv.Value; PlaceTextBox(kv.Key, new RectangleF(r.X, r.Y + ModalR.Y, r.Width, r.Height)); } // where the panel is now
        } // the boxes of Settings and the game editor

        void Cue(TextBox tb, string text)
        {
            tb.HandleCreated += delegate { try { SendMessage(tb.Handle, 0x1501, (IntPtr)1, text); } catch { } };
        }

        static bool IsNaughty(Pack p) { return p.BuiltinKey == "N" || (p.Name ?? "").IndexOf("naughty", StringComparison.OrdinalIgnoreCase) >= 0; }
        int settingsTab = 1; // 0 the catalog, 1 general (opens on general), 2 editing one game
        string SettingsTitle { get { return settingsTab == 0 ? "Library" : settingsTab == 2 ? "Edit Game" : settingsTab == 3 ? "Play Stats" : settingsTab == 4 ? "Themes" : "General"; } }
        RectangleF TabR(int i) { float w = 100; float x = ModalR.Right - 56 - 14 - 4 * w - 24; return new RectangleF(x + i * (w + 8), ModalR.Y + 23, w, 30); }
        static float GLx { get { return ModalR.X + 30; } }
        static float GRx { get { return ModalR.X + 466; } }
        const float GColW = 384;
        static readonly int[] PlayerSteps = { 0, -1, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 12, 16 };

        // one segment of a choice row (or a tab): yellow when chosen
        void Seg(Gfx g, string id, RectangleF r, string label, bool on, float a)
        {
            float h; if (!btnHover.TryGetValue(id, out h)) btnHover[id] = h = 0;
            using (var p = Draw.RR(r, r.Height / 2))
            {
                using (var b = new SolidBrush(C.A(on ? C.Yellow : C.Lerp(C.Panel2, C.T(Color.FromArgb(64, 52, 108)), h), a))) g.FillPath(b, p);
                if (!on) using (var pen = new Pen(C.A(C.Lerp(C.T(Color.FromArgb(90, 80, 130)), C.Yellow, h), a), 1.2f)) g.DrawPath(pen, p);
            }
            Draw.CenterLabel(g, fBadge, label, r.Width - 12, C.A(on ? C.Ink : C.Lerp(C.Soft, Color.White, h), a), r);
        }
        List<RectangleF> SegRow(float x, float y, float w, int n) { var l = new List<RectangleF>(); float gap = 6, sw = (w - gap * (n - 1)) / n; for (int i = 0; i < n; i++) l.Add(new RectangleF(x + i * (sw + gap), y, sw, 32)); return l; }

        // where everything on the General page sits: four cards, two per column. Every row is a name on the left and
        // its control on the right, all lined up, so the page reads as a list instead of a wall of buttons.
        const float GenTitleH = 34, GenLabelW = 128;
        const float GenPad = 6; // below the last row of a card
        // Sound's first row is a single-line slider (shorter than a 30px button row or two-line label), so it needs
        // slightly less title inset for its gap below SOUND to match the other cards
        static float CardTitleH(int card) { return card == 2 ? 26 : GenTitleH; }
        // every row in a column is the same height, and both columns end at the same line. The left column holds 10 rows,
        // the right one 9 (Sound lost its "Play music" row: the music button at the top does that), so its rows are a bit taller
        static readonly int[] GenRows = { 6, 5, 3, 8 }; // v1.3: Discord in Your games; TV layout and Phone remote in Display and extras (11 rows a side)
        static float GenRowH(int card)
        {
            int n = card < 2 ? GenRows[0] + GenRows[1] : GenRows[2] + GenRows[3];
            float titles = card < 2 ? CardTitleH(0) + CardTitleH(1) : CardTitleH(2) + CardTitleH(3);
            return (ModalR.Height - 92 - 24 - 12 - titles - 2 * GenPad) / n;
        }
        static RectangleF CardR(int i)
        {
            float cl = ModalR.X + 24, cr = ModalR.X + 446, cw = 410, y0 = ModalR.Y + 92, bottom = ModalR.Bottom - 24;
            float h0 = CardTitleH(0) + GenRows[0] * GenRowH(0) + GenPad, h2 = CardTitleH(2) + GenRows[2] * GenRowH(2) + GenPad;
            switch (i)
            {
                case 0: return new RectangleF(cl, y0, cw, h0);                              // startup
                case 1: return new RectangleF(cl, y0 + h0 + 12, cw, bottom - (y0 + h0 + 12)); // their games
                case 2: return new RectangleF(cr, y0, cw, h2);                              // sound
                default: return new RectangleF(cr, y0 + h2 + 12, cw, bottom - (y0 + h2 + 12)); // controller and extras
            }
        }
        static float CardRow(int card, int i) { return CardR(card).Y + CardTitleH(card) + i * GenRowH(card); }   // top of a row
        // the control part of a row (right of the name), 30 tall, centered in the row
        static RectangleF CardCtl(int card, int i, float x0 = 0, float w = -1)
        {
            // 30 tall, or a little less when the rows are tight (11 rows a side since v1.3), so buttons never touch
            var c = CardR(card); float cx = c.X + 16 + GenLabelW + x0, ch = Math.Min(30, (float)Math.Floor(GenRowH(card) - 7));
            return new RectangleF(cx, CardRow(card, i) + (GenRowH(card) - ch) / 2, w < 0 ? c.Right - 16 - cx : w, ch);
        }
        // a whole row that turns something on or off (click anywhere on it)
        static RectangleF ToggleRowR(int card, int i) { var c = CardR(card); return new RectangleF(c.X + 6, CardRow(card, i) + 2, c.Width - 12, GenRowH(card) - 4); }

        List<KeyValuePair<string, RectangleF>> GeneralButtons()
        {
            var l = new List<KeyValuePair<string, RectangleF>>();
            Action<string, RectangleF> add = (id, r) => l.Add(new KeyValuePair<string, RectangleF>(id, r));
            // a row of choice buttons: equal widths when every word fits, otherwise each button as wide as its word plus
            // an equal share of the rest (equal widths would truncate the longer labels)
            Action<string, int, int, string[]> segs = (id, card, row, words) =>
            {
                var c = CardCtl(card, row); int n = words.Length; float gap = 5, sw = (c.Width - gap * (n - 1)) / n;
                var lw = words.Select(x => Draw.W(null, fBadge, x) + 24).ToArray();
                if (lw.Max() <= sw) { for (int i = 0; i < n; i++) add(id + i, new RectangleF(c.X + i * (sw + gap), c.Y, sw, c.Height)); return; }
                float extra = (c.Width - gap * (n - 1) - lw.Sum()) / n, x0 = c.X;
                for (int i = 0; i < n; i++) { float w = lw[i] + extra; add(id + i, new RectangleF(x0, c.Y, w, c.Height)); x0 += w + gap; }
            };
            // startup
            segs("g:scr:", 0, 0, new[] { "LAST TIME", "FULL", "WINDOW" });
            segs("g:view:", 0, 1, new[] { "LAST TIME", "PACKS", "GAMES" });
            segs("g:filt:", 0, 2, new[] { "LAST", "ALL", "FAVS", "RECENT" });
            { var c = CardCtl(0, 3); add("g:pl:-", new RectangleF(c.X, c.Y, c.Height, c.Height)); add("g:pl:+", new RectangleF(c.Right - c.Height, c.Y, c.Height, c.Height)); }
            // their games
            // BROWSE / RESET and SHOW / HIDE: the same two button sizes, lined up on the right (music's pair too)
            float pairW = Math.Max(86, new[] { "BROWSE", "RESET", "SHOW", "HIDE", "CHOOSE" }.Max(x => Draw.W(null, fBadge, x)) + 34);
            Action<string, string, int, int> pair = (a1, a2, card, row) => { var c = CardCtl(card, row); add(a1, new RectangleF(c.Right - pairW * 2 - 8, c.Y, pairW, c.Height)); add(a2, new RectangleF(c.Right - pairW, c.Y, pairW, c.Height)); };
            pair("g:folder", "g:folder0", 1, 0);
            pair("g:miss:0", "g:miss:1", 1, 1);
            // sound
            add("g:sfx", CardCtl(2, 0)); add("g:mus", CardCtl(2, 1));
            pair("g:music", "g:music0", 2, 2);
            // controller, then on/off rows
            segs("g:pad:", 3, 0, new[] { "AUTO", "XBOX", "PS" });
            add("g:splash", ToggleRowR(0, 4)); add("g:upd", ToggleRowR(0, 5));
            segs("g:ts:", 3, 1, new[] { "TINY", "NORMAL", "BIG", "CHONKY" });
            segs("g:tv:", 3, 2, new[] { "AUTO", "ALWAYS", "NEVER" });
            add("g:logo", ToggleRowR(1, 2)); add("g:recs", ToggleRowR(1, 3)); add("g:disc", ToggleRowR(1, 4));
            add("motion", ToggleRowR(3, 3)); add("jump", ToggleRowR(3, 4)); add("g:fam", ToggleRowR(3, 5)); add("g:gpu", ToggleRowR(3, 6)); add("g:remote", ToggleRowR(3, 7));
            return l;
        }

        string sliderDrag; double resetAsk;
        RectangleF SliderTrack(RectangleF r) { return new RectangleF(r.X + 12, r.Y + r.Height / 2 - 4, r.Width - 12 - 58, 8); }
        void SetSlider(string id, float x)
        {
            var b = GeneralButtons().First(kv => kv.Key == id).Value; var tr = SliderTrack(b);
            int v = (int)Math.Round(Draw.Clamp01((x - tr.X) / tr.Width) * 20) * 5; // steps of 5
            ApplyVolume(id, v);
        }
        void NudgeSlider(string id, int d) { int cur = id == "g:sfx" ? 100 - prefs.SfxCut : 100 - prefs.MusicCut; ApplyVolume(id, Math.Max(0, Math.Min(100, cur + d))); }
        double lastVolTick;
        void ApplyVolume(string id, int v)
        {
            if (id == "g:sfx")
            {
                if (100 - prefs.SfxCut == v) return;
                prefs.SfxCut = 100 - v; Sfx.Volume = v / 100f;
                if (clock.Elapsed.TotalMilliseconds - lastVolTick > 90) { lastVolTick = clock.Elapsed.TotalMilliseconds; Sfx.Play("tick"); } // hear the new level
            }
            else { if (100 - prefs.MusicCut == v) return; prefs.MusicCut = 100 - v; Music.Level = v / 100f; }
            SaveSoon(); settingsDirty = true; panelSnapStale = true; // a drag changes it many times: saved once it settles
        }

        // returns true when the id belonged to the General page (or the tabs)
        // the play time chart: where it is, and its three range buttons (beside its title)
        RectangleF StatsChartR { get { return new RectangleF(ModalR.X + 24, StatsDataR.Y, ModalR.Width - 48 - StatsDataR.Width - 12, 116); } }
        RectangleF StatsRangeR(int k) { var c = StatsChartR; float x = c.X + 16 + Draw.W(null, fLabel, "PLAY TIME") + 12; float[] w = { 66, 76, 86 }; for (int i = 0; i < k; i++) x += w[i] + 6; return new RectangleF(x, c.Y + 8, w[k], 20); }
        bool GeneralAction(string id)
        {
            if (id.StartsWith("g:range:")) { prefs.StatsRange = id[8] - '0'; prefs.Save(); Sfx.Play("tick"); settingsDirty = true; panelSnapStale = true; return true; }
            if (id.StartsWith("tab:"))
            {
                int t0 = id[4] - '0';
                if (t0 != settingsTab)
                {
                    settingsTab = t0; settingsMsg = null; Sfx.Play("hover"); if (oskOpen) { oskOpen = false; oskTarget = null; } // a note from one page does not belong on the other
                    // the catalog's text boxes are real Windows boxes: shown only on the catalog page
                    foreach (var tb in AllBoxes) tb.Visible = false;
                    editGame = null;
                    RepaintAll(); // hidden Windows boxes leave their old pixels behind until the whole window repaints
                    ActiveControl = null; Focus();
                    // the boxes come back on the next tick, after the new page is on screen (see UpdateSettingsControls)
                    controlsShown = false;
                    setFocus = padNav ? "tab:" + t0 : null;
                }
                return true;
            }
            if (id.StartsWith("th:"))
            {
                // a swatch: brings its theme to the stage; a second click (or A on a controller, where the stage
                // already follows the highlight) puts it on
                int t = int.Parse(id.Substring(3));
                if (padNav || t == ThemeMod(themeAt)) PutOnTheme(t); else ShowTheme(t);
                return true;
            }
            if (id == "thprev" || id == "thnext") { FlipTheme(id == "thprev" ? -1 : 1); return true; }
            if (id == "thput" || id == "thstage") { int t = ThemeShown(); if (C.Themes[t] != C.Cur) PutOnTheme(t); return true; }
            if (!id.StartsWith("g:") && id != "jump" && id != "motion") return false;
            if (id == "g:sfx" || id == "g:mus") return true;
            if (id == "jump") { ToggleJump(); return true; }
            if (id == "motion") { ToggleMotion(); return true; }
            if (id == "g:upd")
            {
                prefs.NoUpdateCheck = !prefs.NoUpdateCheck; prefs.Save(); Sfx.Play("click");
                if (!prefs.NoUpdateCheck) { prefs.UpdateCheckedAt = 0; CheckForUpdate(); }
                Msg(prefs.NoUpdateCheck ? "The launcher will not look for new versions." : "Looks on GitHub for a new version each time the launcher opens.", true);
                return true;
            }
            if (id.StartsWith("g:ts:"))
            {
                int si = id[5] - '0'; if (si < 0 || si > 3) return true;
                int want = TextSizeAt[si]; if (want == prefs.TextSize) return true;
                prefs.TextSize = want; prefs.Save(); Sfx.Play("click");
                ApplyZoom();
                Msg(prefs.TextSize == 0 ? "Everything is back to its normal size." : prefs.TextSize == 3 ? "Tiny: everything is a little smaller, so more fits." : prefs.TextSize == 2 ? "Chonky: everything is much bigger, for the couch." : "Big: everything is a bit bigger.", true);
                return true;
            }
            if (id.StartsWith("g:tv:")) { int tv = id[5] - '0'; if (tv >= 0 && tv <= 2 && tv != prefs.TvMode) { prefs.TvMode = tv; prefs.Save(); Sfx.Play("click"); ApplyTvMode(); Msg(tv == 0 ? "The TV layout turns on by itself when a controller is used, and off with the mouse or keys." : tv == 1 ? "The TV layout is always on: bigger tiles and text, made for the couch." : "The TV layout stays off.", true); } return true; }
            if (id == "g:disc")
            {
                if (!DiscordPresence.Ready) { Msg("Discord needs an application id first: put it in data\\discord.txt (see the README).", true); Sfx.Play("nope"); return true; }
                prefs.Discord = !prefs.Discord; prefs.DiscordChosen = true; prefs.Save(); Sfx.Play("click"); presenceSig = null; if (!prefs.Discord) DiscordPresence.Clear(); else LauncherPresence();
                Msg(prefs.Discord ? "Your Discord profile shows the launcher, and the game you are playing." : "Nothing is shown on Discord.", true); return true;
            }
            if (id == "g:remote") { prefs.PhoneRemote = !prefs.PhoneRemote; prefs.Save(); Sfx.Play("click"); ApplyPhoneRemote(); Msg(prefs.PhoneRemote ? "Phones can now drive the launcher: open the address shown here and type the code." : "The phone remote is off.", true); return true; }
            if (id == "g:gpu") { SwitchCard(!CardOnForSettings, true); Sfx.Play("click"); return true; }
            if (id == "g:logo") { prefs.SkipLogo = !prefs.SkipLogo; prefs.Save(); Sfx.Play("click"); Msg(prefs.SkipLogo ? "Game intro skipped: the Jackbox logo video does not play when a pack starts." : "The game intro (Jackbox logo video) plays again.", true); return true; }
            if (id == "g:backup") { BackUp(); return true; }
            if (id == "g:restore") { Restore(); return true; }
            if (id == "g:recs") { prefs.Recs = !prefs.Recs; prefs.Save(); Sfx.Play("click"); if (gamesView) UpdateFilter(); Msg(!prefs.Recs ? "The Good for tonight row is hidden." : "Good for tonight now shows at the top of Games.", true); return true; }
            if (id == "g:splash") { prefs.SkipSplash = !prefs.SkipSplash; prefs.Save(); Sfx.Play("click"); Msg(prefs.SkipSplash ? "The splash art is skipped from the next start." : "The splash art plays from the next start.", true); return true; }
            Sfx.Play("click");
            var parts = id.Split(':');
            switch (parts[1])
            {
                case "scr": prefs.StartScreen = int.Parse(parts[2]); Msg(new[] { "Starts the way you left it.", "Always starts in full screen.", "Always starts in a window." }[prefs.StartScreen], true); break;
                case "view": prefs.LaunchView = int.Parse(parts[2]); Msg(new[] { "Opens on packs or games, the way you left it.", "Always opens on the packs.", "Always opens on the games." }[prefs.LaunchView], true); break;
                case "filt": prefs.LaunchFilter = int.Parse(parts[2]); Msg(new[] { "Opens on the list you used last.", "Always opens on All.", "Always opens on Favorites.", "Always opens on Recent." }[prefs.LaunchFilter], true); break;
                case "pl":
                    {
                        int at = Math.Max(0, Array.IndexOf(PlayerSteps, prefs.StartPlayers));
                        at = Math.Max(0, Math.Min(PlayerSteps.Length - 1, at + (parts[2] == "+" ? 1 : -1)));
                        prefs.StartPlayers = PlayerSteps[at];
                        break;
                    }
                case "sfx": case "mus": return true; // handled while pressing and dragging
                case "folder": ChooseGamesFolder(false); return true;
                case "folder0": ChooseGamesFolder(true); return true;
                case "music":
                    if (music != null && music.IsPlaylist) { prefs.MusicNoShuffle = !prefs.MusicNoShuffle; prefs.Save(); music.SetShuffle(!prefs.MusicNoShuffle); Sfx.Play("click"); Msg(prefs.MusicNoShuffle ? "Your mix plays in name order." : "Your mix plays shuffled.", true); }
                    else ChooseMusic(false);
                    return true;
                case "music0": if (music != null && music.IsPlaylist) NextTrack(); else ChooseMusic(true); return true;
                case "pad": prefs.PadStyle = int.Parse(parts[2]); toolCacheKey = null; break;
                case "miss":
                    prefs.HideMissing = parts[2] == "1"; prefs.Save(); UpdateFilter();
                    Msg(prefs.HideMissing ? "Packs you do not have are hidden." : "Packs you do not have are shown again.", true); break;
                case "fam":
                    prefs.FamilyFriendly = !prefs.FamilyFriendly; prefs.Save(); UpdateFilter();
                    Msg(prefs.FamilyFriendly ? "NSFW games hidden: the Naughty Pack is out of sight." : "NSFW games shown: the Naughty Pack is back.", true); break;
                case "reset":
                    // a second press within a few seconds is needed, so it is never wiped by accident
                    if (resetAsk <= 0 || clock.Elapsed.TotalMilliseconds - resetAsk > 4000) { resetAsk = clock.Elapsed.TotalMilliseconds; Msg("Press RESET again to clear Recent, play counts and play time.", false); break; }
                    resetAsk = 0;
                    prefs.Recent.Clear(); if (prefs.Plays != null) prefs.Plays.Clear(); if (prefs.LastPlayed != null) prefs.LastPlayed.Clear(); if (prefs.PlaySeconds != null) prefs.PlaySeconds.Clear(); if (prefs.Sessions != null) prefs.Sessions.Clear();
                    prefs.Save(); UpdateFilter(); Msg("Play history cleared.", true); break;
            }
            prefs.Save();
            return true;
        }
    }
}
