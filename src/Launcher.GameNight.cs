// Update check, pack page extras, the game night queue, Up next, and updating in one click.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Text;
using System.Windows.Forms;

namespace JackboxPartyLauncher
{
    partial class Launcher
    {
        // ---- "A new version is out": one small request to GitHub's public releases list, each time the launcher opens
        // (off in Settings: Check for updates). Only the version number comes back; nothing about players is sent.
        const string ReleasesApi = "https://api.github.com/repos/yunvalenzuela/Boxguy-Jackbox-Launcher/releases/latest";
        const string ReleasesPage = "https://github.com/yunvalenzuela/Boxguy-Jackbox-Launcher/releases/latest";
        bool updateStarted; RectangleF updR; bool updHover;
        static Version Ver(string tag)
        {
            if (string.IsNullOrEmpty(tag)) return null;
            var m = System.Text.RegularExpressions.Regex.Match(tag, @"(\d+)\.(\d+)(?:\.(\d+))?");
            if (!m.Success) return null;
            return new Version(int.Parse(m.Groups[1].Value), int.Parse(m.Groups[2].Value), m.Groups[3].Success ? int.Parse(m.Groups[3].Value) : 0);
        }
        // the first bullet points of release notes (Markdown), as plain lines: "**Bold**: text" and links lose their marks.
        // Up to 6: the update card shows the first 4, "What's new" all 6 (split at ": " into a name and a line). So a
        // release's notes should start with its highlights as "- **Name**: one short line" bullets (see the README)
        static string NoteHighlights(string md)
        {
            var res = new List<string>();
            foreach (var raw in md.Replace("\r", "").Split('\n'))
            {
                var l = raw.Trim();
                if (!(l.StartsWith("- ") || l.StartsWith("* ") || l.StartsWith("+ "))) continue;
                l = l.Substring(2).Trim();
                l = System.Text.RegularExpressions.Regex.Replace(l, @"\[([^\]]*)\]\([^)]*\)", "$1");
                l = l.Replace("**", "").Replace("__", "").Replace("`", "");
                if (l.Length < 3) continue;
                res.Add(l);
                if (res.Count == 7) break;
            }
            return res.Count == 0 ? null : string.Join("\n", res);
        }
        static Version MyVer { get { var v = Assembly.GetExecutingAssembly().GetName().Version; return new Version(v.Major, v.Minor, Math.Max(0, v.Build)); } }
        bool UpdateNewer() { var v = Ver(prefs.UpdateSeen); return !prefs.NoUpdateCheck && v != null && v > MyVer; }
        string UpdateNote()
        {
            if (prefs.NoUpdateCheck) return null;
            if (UpdateNewer()) return "v" + Ver(prefs.UpdateSeen) + " is out";
            return prefs.UpdateCheckedAt > 0 ? "up to date" : null;
        }
        void CheckForUpdate()
        {
            if (prefs.NoUpdateCheck) return;
            var th = new System.Threading.Thread(() =>
            {
                string tag = null, url = null, exeUrl = null, relTitle = null, relNotes = null;
                try
                {
                    {
                        var body = Web.Text(ReleasesApi, "Boxguy-Launcher/" + MyVer, "application/vnd.github+json");
                        var mt = System.Text.RegularExpressions.Regex.Match(body, "\"tag_name\"\\s*:\\s*\"([^\"]+)\"");
                        var mu = System.Text.RegularExpressions.Regex.Match(body, "\"html_url\"\\s*:\\s*\"(https://github\\.com/[^\"]+/releases/[^\"]+)\"");
                        if (mt.Success) tag = mt.Groups[1].Value;
                        if (mu.Success) url = mu.Groups[1].Value;
                        var ma = System.Text.RegularExpressions.Regex.Match(body, "\"browser_download_url\"\\s*:\\s*\"(https://github\\.com/yunvalenzuela/Boxguy-Jackbox-Launcher/releases/download/[^\"]+\\.exe)\"", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                        if (ma.Success) exeUrl = ma.Groups[1].Value;
                        // the release's name and the first few bullet points of its notes, for the update card
                        var mn = System.Text.RegularExpressions.Regex.Match(body, "\"name\"\\s*:\\s*\"((?:[^\"\\\\]|\\\\.)*)\"\\s*,\\s*\"draft\"");
                        if (!mn.Success) mn = System.Text.RegularExpressions.Regex.Match(body, "\"tag_name\"\\s*:\\s*\"[^\"]*\"\\s*,[^{}]*?\"name\"\\s*:\\s*\"((?:[^\"\\\\]|\\\\.)*)\"");
                        if (mn.Success) try { relTitle = System.Text.RegularExpressions.Regex.Unescape(mn.Groups[1].Value); } catch { }
                        var mb = System.Text.RegularExpressions.Regex.Match(body, "\"body\"\\s*:\\s*\"((?:[^\"\\\\]|\\\\.)*)\"");
                        if (mb.Success) try { relNotes = NoteHighlights(System.Text.RegularExpressions.Regex.Unescape(mb.Groups[1].Value)); } catch { }
                    }
                }
                catch (Exception ex) { Paths.Trace("update check: " + ex.GetType().Name + " " + ex.Message); }
                try
                {
                    BeginInvoke(new Action(() =>
                    {
                        if (tag == null) return; // offline or GitHub busy: try again next time the launcher opens
                        prefs.UpdateCheckedAt = DateTime.UtcNow.Ticks; prefs.UpdateSeen = tag; prefs.UpdateUrl = url; prefs.UpdateExe = exeUrl; prefs.UpdateTitle = relTitle; prefs.UpdateNotes = relNotes; prefs.Save();
                        Paths.Trace("update check: newest is " + tag + (UpdateNewer() ? " (newer)" : "") + (exeUrl != null ? ", exe attached" : ", no exe attached"));
                        if (UpdateNewer()) { if (prefs.UpdateOffered != tag && !pollOpen && !settingsOpen && !quitAsk && welcPage < 0 && tourStep < 0) OpenUpdateCard(); else if (!FailedBefore(tag)) ShowToast("Boxguy Launcher " + tag + " is out"); }
                        settingsDirty = true; FullFor(400); Invalidate();
                    }));
                }
                catch { }
            }) { IsBackground = true, Name = "update check" };
            th.Start();
        }
        void OpenUpdatePage()
        {
            string url = prefs.UpdateUrl != null && prefs.UpdateUrl.StartsWith("https://github.com/") ? prefs.UpdateUrl : ReleasesPage;
            try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); } catch { }
            Sfx.Play("click");
        }

        // ---- pack page extras: their history with the pack, its fan favorite, and a surprise pick from it
        RectangleF packSurpriseR; bool overPackSurprise; float packSurpriseHover;
        float gameListScroll, gameListTarget, gameListMax; int listScrollFor = -1, listSelSeen = -2; bool listFollow; RectangleF gameListR; // the pack page's game list, when it scrolls
        List<int> pspin; int pspinStep; double pspinNext;
        int PackPlays(Pack p)
        {
            if (prefs.Plays == null) return 0;
            int n = 0, v; if (prefs.Plays.TryGetValue(FavKey(p, null), out v)) n += v;
            foreach (var gm in p.Games) if (prefs.Plays.TryGetValue(FavKey(p, gm), out v)) n += v;
            return n;
        }
        // "Played 6 times  •  2h 10m in all  •  last 3d ago  •  most: Fibbage 2"
        string PackHistory(Pack p)
        {
            if (!p.Installed) return null;
            int n = PackPlays(p);
            if (n == 0) return "You have not played this " + (IsStandalone(p) ? "game" : "pack") + " from the launcher yet";
            var parts = new List<string> { n == 1 ? "Played once" : "Played " + n + " times" };
            int secs = 0; if (prefs.PlaySeconds != null) prefs.PlaySeconds.TryGetValue(FavKey(p, null), out secs);
            if (secs >= 60) parts.Add((secs < 3600 ? (secs / 60) + "m" : (secs / 3600) + "h " + (secs % 3600 / 60) + "m") + " in all");
            long lt; if (prefs.LastPlayed != null && prefs.LastPlayed.TryGetValue(FavKey(p, null), out lt)) parts.Add("last " + AgoText(lt));
            if (!IsStandalone(p))
            {
                Game top = null; int best = 0, v;
                foreach (var gm in p.Games) if (prefs.Plays.TryGetValue(FavKey(p, gm), out v) && v > best) { best = v; top = gm; }
                if (top != null) parts.Add("most: " + top.Name);
            }
            return string.Join("  \u2022  ", parts);
        }
        // the history under the dice: "55 plays  •  32h 23m" and "Last 10h ago" (or "Not played yet")
        string[] PackHistoryLines(Pack p)
        {
            int n = PackPlays(p);
            if (n == 0) return new[] { "Not played from the launcher yet" };
            int secs = 0; if (prefs.PlaySeconds != null) prefs.PlaySeconds.TryGetValue(FavKey(p, null), out secs);
            string first = (n == 1 ? "1 play" : n + " plays") + (secs >= 60 ? "  \u2022  " + (secs < 3600 ? (secs / 60) + "m" : (secs / 3600) + "h " + (secs % 3600 / 60) + "m") : "");
            long lt; string last = prefs.LastPlayed != null && prefs.LastPlayed.TryGetValue(FavKey(p, null), out lt) ? "Last " + AgoText(lt) : null;
            return last != null ? new[] { first, last } : new[] { first };
        }
        // the row of their most played game in the pack (by plays, then time); none for single games or before any play
        int MostPlayedRow(Pack p)
        {
            if (p.Games.Length < 2 || prefs.Plays == null) return -1;
            int best = -1, bestN = 0, bestS = 0;
            for (int i = 0; i < p.Games.Length; i++)
            {
                int n, sct = 0; string k = FavKey(p, p.Games[i]);
                if (!prefs.Plays.TryGetValue(k, out n) || n <= 0) continue;
                if (prefs.PlaySeconds != null) prefs.PlaySeconds.TryGetValue(k, out sct);
                if (n > bestN || (n == bestN && sct > bestS)) { best = i; bestN = n; bestS = sct; }
            }
            return best;
        }
        // the row of the pack's best game by the players' ranking (none for single games or unranked packs)
        int FanFavorite(Pack p)
        {
            if (p.Games.Length < 2) return -1;
            int best = -1, bestRank = int.MaxValue;
            for (int i = 0; i < p.Games.Length; i++) { int r = GameInfo.PlayerRank(p.Games[i].Norm); if (r > 0 && r < bestRank && !RowHidden(p, p.Games[i])) { bestRank = r; best = i; } }
            return best;
        }
        // games on this page a surprise can land on: shown, and fitting the player count when any do
        List<int> PackSurprisePool(Pack p)
        {
            var all = Enumerable.Range(0, p.Games.Length).Where(i => RowShown(p, i) && !RowHidden(p, p.Games[i])).ToList();
            var fit = all.Where(i => Fits(p.Games[i])).ToList();
            return fit.Count > 0 ? fit : all;
        }
        void PackSurprise()
        {
            if (!Detail || t < 0.9f || pspin != null) return;
            var p = packs[sel]; if (!p.Installed) return;
            var pool = PackSurprisePool(p);
            if (pool.Count < 2) { Sfx.Play("nope"); return; }
            int win = pool[rng.Next(pool.Count)], prev = selGame;
            pspin = new List<int>();
            int hops = lite ? 0 : 9 + rng.Next(4);
            for (int k = 0; k < hops; k++) { int c = pool[rng.Next(pool.Count)]; while (c == prev) c = pool[rng.Next(pool.Count)]; pspin.Add(c); prev = c; }
            if (pspin.Count > 0 && pspin[pspin.Count - 1] == win) pspin.RemoveAt(pspin.Count - 1);
            pspin.Add(win);
            pspinStep = 0; pspinNext = clock.Elapsed.TotalMilliseconds; detailFocus = null;
        }
        void PackSpinTick(double now)
        {
            if (pspin == null || now < pspinNext) return;
            if (!Detail) { pspin = null; return; }
            selGame = pspin[pspinStep++];
            float f = (float)pspinStep / pspin.Count;
            pspinNext = now + 55 + 280 * f * f * f;
            if (pspinStep < pspin.Count) Sfx.Play("tick");
            else
            {
                Sfx.Play("win"); guyJump = 0f;
                if (selGame >= 0 && selGame < chipRects.Count && !chipRects[selGame].IsEmpty) { var r = chipRects[selGame]; Confetti(r.X + r.Width / 2, r.Y + r.Height / 2, 50, 1.8f); }
                pspin = null;
            }
            FullFor(300);
        }

        // ---- game night queue: line games up before people arrive; when one closes, the next is offered
        // (never started on its own: the card asks, PLAY NOW or NOT NOW). Kept in the settings until played or cleared.
        int QueuePos(string key) { return prefs.Queue == null ? -1 : prefs.Queue.IndexOf(key); }
        void ToggleQueue(Pack p, Game g)
        {
            if (p == null || g == null || !p.Installed) return;
            if (prefs.Queue == null) prefs.Queue = new List<string>();
            string key = FavKey(p, g);
            if (prefs.Queue.Remove(key)) { ShowToast(g.Name + " left the queue"); Sfx.Play("favoff"); }
            else
            {
                if (prefs.Queue.Count >= 12) { ShowToast("The queue holds 12 games"); Sfx.Play("nope"); return; }
                prefs.Queue.Add(key);
                int n = prefs.Queue.Count;
                ShowToast(n == 1 ? g.Name + " is up next" : g.Name + " is number " + n + " in the queue");
                Sfx.Play("favon");
            }
            queueVer++; prefs.Save(); FullFor(300);
        }
        // the queued games that are still here and installed, in order (anything gone is dropped quietly)
        // kept until the queue or the library changes (the footer asks every frame)
        // (the check is plain numbers and a reference: no string or LINQ is built each frame)
        List<Item> queueCache; int queueVer, qcVer = -1, qcCount = -1, qcInst = -1; object qcPacks;
        List<Item> QueueItems()
        {
            int qn = prefs.Queue == null ? 0 : prefs.Queue.Count, inst = 0;
            for (int i = 0; i < packs.Length; i++) if (packs[i].Installed) inst++;
            if (queueCache != null && qcVer == queueVer && qcCount == qn && qcInst == inst && ReferenceEquals(qcPacks, packs)) return queueCache;
            qcVer = queueVer; qcCount = qn; qcInst = inst; qcPacks = packs;
            var res = queueCache = new List<Item>();
            if (prefs.Queue == null || prefs.Queue.Count == 0) return res;
            var byKey = new Dictionary<string, Item>();
            for (int pi = 0; pi < packs.Length; pi++)
            {
                var p = packs[pi]; if (!p.Installed) continue;
                for (int gi = 0; gi < p.Games.Length; gi++) { string k = FavKey(p, p.Games[gi]); if (!byKey.ContainsKey(k)) byKey[k] = new Item { P = p, G = p.Games[gi], PI = pi, GI = gi, Key = "g:" + k, FavKey = k }; }
            }
            foreach (var k in prefs.Queue) { Item it; if (byKey.TryGetValue(k, out it)) res.Add(it); }
            return res;
        }
        void PlayQueued(Item it)
        {
            if (it == null) return;
            prefs.Queue.Remove(it.FavKey); queueVer++; prefs.Save();
            nextOpen = false; queueOpen = false;
            if (Detail) { sel = it.PI; selGame = it.GI; }
            sel = it.PI; selGame = it.GI;
            PlayGame(it.P.Games[it.GI]);
        }
        static string Ordinal(int n) { return n + (n % 100 >= 11 && n % 100 <= 13 ? "th" : n % 10 == 1 ? "st" : n % 10 == 2 ? "nd" : n % 10 == 3 ? "rd" : "th"); }

        // a queue button: a plus, or the game's place in the queue
        void DrawQueueMark(Gfx g, float cx, float cy, int pos, bool hov, float a)
        {
            if (hov) using (var hb = new SolidBrush(C.A(C.T(Color.FromArgb(50, 255, 255, 255)), a))) g.FillEllipse(hb, cx - 15, cy - 15, 30, 30);
            if (pos >= 0)
            {
                using (var b = new SolidBrush(C.A(C.Teal, a))) g.FillEllipse(b, cx - 10, cy - 10, 20, 20);
                Draw.Center(g, fBadge, (pos + 1).ToString(), C.A(C.Ink, a), new RectangleF(cx - 10, cy - 10 + 0.5f, 20, 20));
            }
            else using (var pen = new Pen(C.A(Color.White, a * (hov ? 1f : 0.55f)), 1.8f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                // three lines and a plus: "add to the list"
                g.DrawLine(pen, cx - 8, cy - 5, cx + 2, cy - 5); g.DrawLine(pen, cx - 8, cy, cx + 2, cy); g.DrawLine(pen, cx - 8, cy + 5, cx - 2, cy + 5);
                g.DrawLine(pen, cx + 5, cy + 1, cx + 5, cy + 9); g.DrawLine(pen, cx + 1, cy + 5, cx + 9, cy + 5);
            }
        }

        // game pictures for the queue cards, made once per size (the same rounded crop the voting screen uses)
        readonly Dictionary<string, Bitmap> queueThumbs = new Dictionary<string, Bitmap>();
        void DrawQueueCover(Gfx g, Item it, RectangleF r, float a)
        {
            string k = it.FavKey + "|" + (int)Math.Round(r.Width * scale) + "x" + (int)Math.Round(r.Height * scale);
            Bitmap b;
            if (!queueThumbs.TryGetValue(k, out b))
            {
                if (queueThumbs.Count > 40) { foreach (var x in queueThumbs.Values) if (x != null) x.Dispose(); queueThumbs.Clear(); }
                queueThumbs[k] = b = BuildPollThumb(it, r.Width, r.Height);
            }
            if (b != null) Draw.ImageAt(g, b, (float)Math.Round(r.X * scale) / scale, (float)Math.Round(r.Y * scale) / scale, a);
        }

        // ---- "Up next": after a game closes, if anything is queued
        bool nextOpen; double nextAt;
        bool NextUp { get { return nextOpen && clock.Elapsed.TotalMilliseconds >= nextAt && !VoteVisible; } } int nextSel; int nextOver = -1;
        void OfferNext()
        {
            var q = QueueItems();
            if (q.Count == 0) return;
            nextOpen = true; nextAt = clock.Elapsed.TotalMilliseconds + 1100; nextSel = 0; nextOver = -1; // after the launcher is back on screen
            FullFor(1800);
        }
        static RectangleF NextBox { get { return new RectangleF((W - 520) / 2f, (H - 346) / 2f, 520, 346); } }
        static readonly string[] NextLabels = { "PLAY NOW", "NOT NOW", "CLEAR QUEUE" };
        RectangleF NextBtn(int i)
        {
            var b = NextBox; float[] ws = NextLabels.Select(l => Draw.W(null, fBadge, l) + 44).ToArray();
            float gap = 12, x = b.X + (b.Width - ws.Sum() - gap * 2) / 2;
            for (int k = 0; k < i; k++) x += ws[k] + gap;
            return new RectangleF(x, b.Bottom - 62, ws[i], 40);
        }
        void DrawNext(Gfx g)
        {
            if (!nextOpen) return;
            double now = clock.Elapsed.TotalMilliseconds; if (now < nextAt) { FullFor(100); return; }
            if (VoteVisible) { nextAt = now + 50; FullFor(100); return; } // after the rating box has gone (one card at a time)
            var q = QueueItems(); if (q.Count == 0) { nextOpen = false; return; }
            float a = Draw.EaseOut(Draw.Clamp01((float)(now - nextAt) / CardInMs));
            DrawDim(g, a);
            var box = NextBox; float dy = (1 - a) * CardSlide; box.Y += dy;
            using (var path = Draw.RR(box, 22))
            {
                using (var b = CardBrush(path, a)) g.FillPath(b, path);
                using (var pen = new Pen(C.A(C.Teal, a), 2.5f)) g.DrawPath(pen, path);
            }
            var it = q[0];
            Draw.Center(g, fLabel, "UP NEXT FROM YOUR QUEUE", C.A(C.Teal, a), new RectangleF(box.X, box.Y + 16, box.Width, 20));
            { float cw = 240, ch = cw * 215f / 460f; DrawQueueCover(g, it, new RectangleF(box.X + (box.Width - cw) / 2, box.Y + 42, cw, ch), a); } // its cover, big
            float ty = box.Y + 42 + 240 * 215f / 460f + 8;
            Draw.CenterFit(g, fDetailTitle, it.G.Name, box.Width - 40, C.A(Color.White, a), new RectangleF(box.X, ty, box.Width, 40));
            Draw.CenterFit(g, fSmall, PollDetails(it, true), box.Width - 40, C.A(C.Soft, a), new RectangleF(box.X, ty + 40, box.Width, 22));
            if (q.Count > 1)
            {
                // the games after it, as small covers with a number
                int show = Math.Min(4, q.Count - 1); float sw = 64, sh = sw * 215f / 460f, sg = 10;
                float sx = box.X + (box.Width - (show * sw + (show - 1) * sg + 44)) / 2;
                Draw.Txt(g, fCaption2, "THEN", C.A(C.Muted, a), sx, ty + 70 + (sh - fCaption2.LineH) / 2);
                sx += 44;
                for (int i = 0; i < show; i++) DrawQueueCover(g, q[i + 1], new RectangleF(sx + i * (sw + sg), ty + 70, sw, sh), a * 0.9f);
                if (q.Count - 1 > show) Draw.Txt(g, fCaption2, "+" + (q.Count - 1 - show), C.A(C.Muted, a), sx + show * (sw + sg) - 4, ty + 70 + (sh - fCaption2.LineH) / 2);
            }
            for (int i = 0; i < NextLabels.Length; i++)
            {
                var r = NextBtn(i); r.Y += dy;
                bool on = i == nextSel, hov = i == nextOver;
                var fill = on ? C.Teal : hov ? C.T(Color.FromArgb(82, 72, 120)) : C.T(Color.FromArgb(56, 48, 86));
                using (var p = Draw.RR(r, r.Height / 2)) using (var b = new SolidBrush(C.A(fill, a))) g.FillPath(b, p);
                Draw.Center(g, fBadge, NextLabels[i], C.A(on ? C.Ink : Color.White, a), r);
            }
            if (a < 1) FullFor(100);
        }
        void NextPress(int i)
        {
            if (i == 0) { var q = QueueItems(); if (q.Count > 0) PlayQueued(q[0]); }
            else if (i == 1) { nextOpen = false; Sfx.Play("click"); }
            else { prefs.Queue.Clear(); queueVer++; prefs.Save(); nextOpen = false; ShowToast("The queue is empty"); Sfx.Play("click"); }
            FullFor(300);
        }

        // ---- the queue list (from the QUEUE pill at the bottom left)
        bool queueOpen; double queueAt; int queueSel, queueRow = -1; string queueOver;
        RectangleF queuePillR; bool queuePillHover;
        // a "Tonight" pill beside it once games were played tonight: one click for the recap
        RectangleF recapPillR; bool recapPillHover; int recapPillFor = -1; bool recapReady;
        bool RecapReady()
        {
            int n = prefs.Sessions == null ? 0 : prefs.Sessions.Count;
            if (n != recapPillFor && !recapOpen) { recapPillFor = n; recapReady = BuildRecap(); }
            return recapReady;
        }
        static float queueH = 470; // fitted to how many games are queued (set while drawing)
        static RectangleF QueueBox { get { return new RectangleF((W - 560) / 2f, Math.Max(16, (H - queueH) / 2f), 560, queueH); } }
        RectangleF QueueRowR(int i) { var b = QueueBox; return new RectangleF(b.X + 24, b.Y + QueueListTop + i * 47, b.Width - 48, 42); }
        static readonly string[] QueueLabels = { "PLAY NEXT", "CLEAR", "CLOSE" };
        RectangleF QueueBtn(int i)
        {
            var b = QueueBox; float[] ws = QueueLabels.Select(l => Draw.W(null, fBadge, l) + 44).ToArray();
            float gap = 12, x = b.X + (b.Width - ws.Sum() - gap * 2) / 2;
            for (int k = 0; k < i; k++) x += ws[k] + gap;
            return new RectangleF(x, b.Bottom - 60, ws[i], 40);
        }
        // per row: move up, move down, remove
        RectangleF QueueRowBtn(int row, int k) { var r = QueueRowR(row); return new RectangleF(r.Right - 30 * (3 - k) - 4, r.Y + 6, 28, 30); }
        // down past the last row (grid or pack page): the queue, or a note on how to fill it
        void OpenQueueFromBelow()
        {
            if (prefs.Queue != null && prefs.Queue.Count > 0) ToggleQueueList();
            else { ShowToast(padNav ? "The queue is empty: hold X on a game to queue it" : "The queue is empty: Ctrl + Q queues the game you point at"); Sfx.Play("nope"); }
        }
        void ToggleQueueFromPad()
        {
            if (queueOpen) ToggleQueueList();
            else OpenQueueFromBelow();
        }
        void ToggleQueueList()
        {
            queueOpen = !queueOpen; queueAt = clock.Elapsed.TotalMilliseconds; queueSel = 0; queueRow = -1; queueOver = null;
            if (!queueOpen) queueClosedAt = queueAt; // it fades out instead of vanishing
            if (queueOpen) { hoverTile = -1; infoItem = -1; infoPending = -1; overTool = null; }
            Sfx.Play(queueOpen ? "swoosh" : "click"); FullFor(400);
        }
        double queueClosedAt = -1e9; const float CardOutMs = 150f;
        void DrawQueueList(Gfx g)
        {
            double qnow = clock.Elapsed.TotalMilliseconds;
            bool closingQ = !queueOpen && qnow - queueClosedAt < CardOutMs;
            if (!queueOpen && !closingQ) return;
            { int qn = QueueItems().Count; int rows = Math.Min(7, qn); LayoutPlaylistChips(); queueH = QueueListTop + Math.Max(rows, 2) * 47 + (qn > 7 ? 18 : 0) + 22 + 70; }
            float a = closingQ ? 1 - Draw.EaseOut(Draw.Clamp01((float)(qnow - queueClosedAt) / CardOutMs)) : Draw.EaseOut(Draw.Clamp01((float)(qnow - queueAt) / CardInMs));
            if (closingQ) FullFor(60);
            DrawDim(g, a);
            // the whole card slides in together (rows and buttons too: they used to stay put while the frame moved)
            var qst = g.Save(); g.TranslateTransform(0, (1 - a) * CardSlide);
            try { DrawQueueCard(g, a); } finally { g.Restore(qst); }
        }
        void DrawQueueCard(Gfx g, float a)
        {
            var box = QueueBox;
            using (var path = Draw.RR(box, 22))
            {
                using (var b = CardBrush(path, a)) g.FillPath(b, path);
                using (var pen = new Pen(C.A(C.Teal, a), 2.5f)) g.DrawPath(pen, path);
            }
            var q = QueueItems();
            Draw.Center(g, fDetailTitle, "GAME NIGHT QUEUE", C.A(Color.White, a), new RectangleF(box.X, box.Y + 16, box.Width, 40));
            DrawPlaylistChips(g, a);
            if (q.Count == 0)
            {
                var er = new RectangleF(box.X + 24, box.Y + QueueListTop, box.Width - 48, 2 * 47 - 5);
                using (var p = Draw.RR(er, 12)) using (var pen = new Pen(C.A(C.T(Color.FromArgb(90, 80, 130)), a), 1.5f) { DashStyle = DashStyle.Dash }) g.DrawPath(pen, p);
                Draw.Center(g, fChip, "Nothing queued yet", C.A(Color.White, a), new RectangleF(er.X, er.Y + er.Height / 2 - fChip.LineH - 1, er.Width, fChip.LineH));
                Draw.Center(g, fCaption2, padNav ? "Pick a playlist above, or hold X on a game to queue it" : "Pick a playlist above, or Ctrl + Q on a game to queue it", C.A(C.Muted, a), new RectangleF(er.X, er.Y + er.Height / 2 + 3, er.Width, fCaption2.LineH));
            }
            for (int i = 0; i < q.Count && i < 7; i++)
            {
                var r = QueueRowR(i);
                using (var p = Draw.RR(r, 10))
                {
                    using (var b = new SolidBrush(C.A(i == 0 ? C.T(Color.FromArgb(48, 70, 80)) : C.T(Color.FromArgb(46, 34, 78)), a))) g.FillPath(b, p);
                    if (i == queueRow) using (var pen = new Pen(C.A(C.Teal, a), 2f)) g.DrawPath(pen, p); // the keys' and controller's highlight
                }
                using (var b = new SolidBrush(C.A(C.Teal, a))) g.FillEllipse(b, r.X + 8, r.Y + 11, 20, 20);
                Draw.Center(g, fBadge, (i + 1).ToString(), C.A(C.Ink, a), new RectangleF(r.X + 8, r.Y + 11.5f, 20, 20));
                { float ch = r.Height - 8, cw = ch * 460f / 215f; DrawQueueCover(g, q[i], new RectangleF(r.X + 36, r.Y + 4, cw, ch), a); }
                float tx = r.X + 36 + (r.Height - 8) * 460f / 215f + 12, room = r.Right - 100 - tx;
                Draw.Fit(g, fChip, q[i].G.Name, C.A(Color.White, a), tx, r.Y + (r.Height - fChip.LineH) / 2, room * 0.55f);
                float nw = Math.Min(Draw.W(g, fChip, q[i].G.Name), room * 0.55f);
                Draw.Fit(g, fCaption2, ShortPack(q[i].P), C.A(C.Muted, a), tx + nw + 10, r.Y + (r.Height - fCaption2.LineH) / 2 + 1, room - nw - 10);
                for (int k = 0; k < 3; k++)
                {
                    var br = QueueRowBtn(i, k); bool hv = queueOver == "r" + i + ":" + k;
                    bool off = (k == 0 && i == 0) || (k == 1 && i == q.Count - 1);
                    if (hv && !off) using (var hb = new SolidBrush(C.A(C.T(Color.FromArgb(50, 255, 255, 255)), a))) g.FillEllipse(hb, br.X, br.Y + 1, 28, 28);
                    float cx = br.X + 14, cy = br.Y + 15;
                    using (var pen = new Pen(C.A(Color.White, a * (off ? 0.2f : hv ? 1f : 0.6f)), 1.8f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                    {
                        if (k == 0) g.DrawLines(pen, new[] { new PointF(cx - 5, cy + 3), new PointF(cx, cy - 3), new PointF(cx + 5, cy + 3) });
                        else if (k == 1) g.DrawLines(pen, new[] { new PointF(cx - 5, cy - 3), new PointF(cx, cy + 3), new PointF(cx + 5, cy - 3) });
                        else { g.DrawLine(pen, cx - 4, cy - 4, cx + 4, cy + 4); g.DrawLine(pen, cx + 4, cy - 4, cx - 4, cy + 4); }
                    }
                }
            }
            if (q.Count > 7) Draw.Center(g, fCaption2, "and " + (q.Count - 7) + " more (play or remove some to see them)", C.A(C.Muted, a), new RectangleF(box.X, QueueRowR(7).Y - 2, box.Width, 18));
            if (q.Count > 0)
            {
                string qh = padNav ? "A play it    X remove    LB / RB move it    B close" : "Enter play it    Delete remove    Ctrl + arrows move it";
                Draw.Center(g, fCaption2, qh, C.A(C.Muted, a), new RectangleF(box.X, box.Bottom - 20, box.Width, 16));
            }
            for (int i = 0; i < QueueLabels.Length; i++)
            {
                var r = QueueBtn(i); bool on = i == queueSel && queueRow < 0, hov = queueOver == "b" + i;
                bool off = i < 2 && q.Count == 0;
                var fill = on && !off ? C.Teal : hov ? C.T(Color.FromArgb(82, 72, 120)) : C.T(Color.FromArgb(56, 48, 86));
                using (var p = Draw.RR(r, r.Height / 2)) using (var b = new SolidBrush(C.A(fill, a * (off ? 0.5f : 1f)))) g.FillPath(b, p);
                Draw.Center(g, fBadge, QueueLabels[i], C.A(on && !off ? C.Ink : off ? C.Muted : Color.White, a), r);
            }
            if (a < 1) FullFor(100);
        }
        string QueueHit(PointF pt)
        {
            var q = QueueItems();
            for (int i = 0; i < q.Count && i < 7; i++) for (int k = 0; k < 3; k++) if (QueueRowBtn(i, k).Contains(pt)) return "r" + i + ":" + k;
            for (int i = 0; i < QueueLabels.Length; i++) if (QueueBtn(i).Contains(pt)) return "b" + i;
            for (int i = 0; i < plChips.Count; i++)
            {
                if (plChips[i].Del.Contains(pt)) return "d" + i;
                if (plChips[i].R.Contains(pt)) return "p" + i;
            }
            return null;
        }
        void QueueAct(string id)
        {
            if (id == null) return;
            var q = QueueItems();
            if (id[0] == 'p' || id[0] == 'd') { PlaylistAct(id[0] == 'd', int.Parse(id.Substring(1))); return; }
            if (id[0] == 'b')
            {
                int i = id[1] - '0';
                if (i == 2) { ToggleQueueList(); return; }
                if (q.Count == 0) { Sfx.Play("nope"); return; }
                if (i == 0) { PlayQueued(q[0]); return; }
                prefs.Queue.Clear(); queueVer++; prefs.Save(); Sfx.Play("click"); ShowToast("The queue is empty"); FullFor(300); return;
            }
            var parts = id.Substring(1).Split(':'); int row = int.Parse(parts[0]), act = int.Parse(parts[1]);
            if (row >= q.Count) return;
            // work on the stored list by key (it may hold games that are not installed right now; those keep their spot)
            var keys = prefs.Queue; int at = keys.IndexOf(q[row].FavKey); if (at < 0) return;
            if (act == 2) { keys.RemoveAt(at); Sfx.Play("favoff"); }
            else
            {
                int to = act == 0 ? row - 1 : row + 1; if (to < 0 || to >= q.Count) return;
                int at2 = keys.IndexOf(q[to].FavKey);
                var tmp = keys[at]; keys[at] = keys[at2]; keys[at2] = tmp; Sfx.Play("tick");
            }
            queueVer++; prefs.Save(); FullFor(300);
        }
        // ---- playlists (v1.3): ready-made queues worked out from the library and play history, plus queues saved by
        // name. They sit as chips across the top of the queue card; one click replaces the queue with that list.
        sealed class PlChip { public string Label; public int Kind, Index; public RectangleF R, Del; } // kind 0 auto, 1 saved, 2 save button
        readonly List<PlChip> plChips = new List<PlChip>(); string plMsg; double plMsgAt;
        void PlSay(string m) { plMsg = m.ToUpperInvariant(); plMsgAt = clock.Elapsed.TotalMilliseconds; FullFor(300); }
        static float QueueListTop = 70;
        static readonly string[] AutoPlaylists = { "WARM UP", "MIXED NIGHT", "FORGOTTEN FAVORITES", "BIG GROUP" };
        void LayoutPlaylistChips()
        {
            plChips.Clear();
            var box = QueueBox; float x0 = box.X + 24, maxW = box.Width - 48, x = 0, y = box.Y + 86, h = 26, gap = 6; int row = 0;
            var list = new List<PlChip>();
            for (int i = 0; i < AutoPlaylists.Length; i++) list.Add(new PlChip { Label = AutoPlaylists[i], Kind = 0, Index = i });
            if (prefs.SavedQueues != null) for (int i = 0; i < prefs.SavedQueues.Count; i++) list.Add(new PlChip { Label = prefs.SavedQueues[i].Name.ToUpperInvariant(), Kind = 1, Index = i });
            if (prefs.Queue != null && prefs.Queue.Count > 0 && (prefs.SavedQueues == null || prefs.SavedQueues.Count < 6)) list.Add(new PlChip { Label = "+ SAVE THIS QUEUE", Kind = 2 });
            var rows = new List<List<PlChip>> { new List<PlChip>() };
            foreach (var c in list)
            {
                float w = Draw.W(null, fBadge, c.Label) + 24 + (c.Kind == 1 ? 18 : 0);
                if (x > 0 && x + w > maxW) { row++; x = 0; rows.Add(new List<PlChip>()); }
                c.R = new RectangleF(x, y + row * (h + gap), w, h); x += w + gap; rows[row].Add(c);
            }
            foreach (var rw in rows)
            {
                if (rw.Count == 0) continue;
                float off = x0 + (maxW - rw[rw.Count - 1].R.Right) / 2; // each row centered
                foreach (var c in rw) { c.R.X += off; if (c.Kind == 1) c.Del = new RectangleF(c.R.Right - 22, c.R.Y + 3, 20, c.R.Height - 6); plChips.Add(c); }
            }
            QueueListTop = 86 + rows.Count * (h + gap) + 12;
        }
        void DrawPlaylistChips(Gfx g, float a)
        {
            var box = QueueBox;
            // a playlist's result is said here, in the card (a toast would sit behind it)
            bool said = plMsg != null && clock.Elapsed.TotalMilliseconds - plMsgAt < 2800;
            if (said) FullFor(200);
            Draw.Center(g, fCaption2, said ? plMsg : "PLAYLISTS", C.A(said ? C.Yellow : C.Muted, a), new RectangleF(box.X, box.Y + 64, box.Width, fCaption2.LineH));
            for (int i = 0; i < plChips.Count; i++)
            {
                var c = plChips[i]; bool hv = queueOver == "p" + i, dh = queueOver == "d" + i;
                var fill = c.Kind == 2 ? (hv ? C.Teal : C.T(Color.FromArgb(40, 80, 90))) : hv ? C.T(Color.FromArgb(92, 80, 140)) : C.T(Color.FromArgb(56, 46, 92));
                using (var p = Draw.RR(c.R, c.R.Height / 2)) using (var b = new SolidBrush(C.A(fill, a))) g.FillPath(b, p);
                var lr = c.Kind == 1 ? new RectangleF(c.R.X, c.R.Y, c.R.Width - 16, c.R.Height) : c.R;
                Draw.Center(g, fBadge, c.Label, C.A(c.Kind == 2 && hv ? C.Ink : c.Kind == 2 ? C.Teal : Color.White, a), new RectangleF(lr.X, lr.Y + 0.5f, lr.Width, lr.Height));
                if (c.Kind == 1)
                {
                    float cx = c.Del.X + c.Del.Width / 2 - 2, cy = c.Del.Y + c.Del.Height / 2;
                    using (var pen = new Pen(C.A(dh ? C.Pink : Color.White, a * (dh ? 1f : 0.5f)), 1.6f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    { g.DrawLine(pen, cx - 3.5f, cy - 3.5f, cx + 3.5f, cy + 3.5f); g.DrawLine(pen, cx + 3.5f, cy - 3.5f, cx - 3.5f, cy + 3.5f); }
                }
            }
        }
        // every game players could pick tonight: installed, not hidden, family mode respected
        List<Item> PlayableItems()
        {
            var res = new List<Item>();
            for (int pi = 0; pi < packs.Length; pi++)
            {
                var p = packs[pi]; if (!p.Installed || (prefs.FamilyFriendly && IsNaughty(p))) continue;
                for (int gi = 0; gi < p.Games.Length; gi++) { var gm = p.Games[gi]; if (RowHidden(p, gm)) continue; string k = FavKey(p, gm); res.Add(new Item { P = p, G = gm, PI = pi, GI = gi, Key = "g:" + k, FavKey = k }); }
            }
            return res;
        }
        List<string> MakePlaylist(int kind)
        {
            var all = PlayableItems().OrderBy(x => rng.Next()).ToList();
            var fit = all.Where(it => Fits(it.G)).ToList(); if (fit.Count < 3) fit = all;
            Func<Item, int> mins = it => it.G.Minutes > 0 ? it.G.Minutes : 15;
            var pick = new List<Item>();
            switch (kind)
            {
                case 0: // warm up: three short games that fit the room
                    pick = fit.Where(it => mins(it) <= 15).Take(3).ToList(); if (pick.Count < 3) pick = fit.OrderBy(mins).Take(3).ToList(); break;
                case 1: // mixed night: about an hour and a half, never the same category twice in a row
                    {
                        int total = 0; string lastG = null;
                        foreach (var it in fit) { if (total >= 90 || pick.Count >= 7) break; if (it.G.Genre != null && it.G.Genre == lastG) continue; pick.Add(it); total += mins(it); lastG = it.G.Genre; }
                        break;
                    }
                case 2: // forgotten favorites: played a few times, but not in the last three weeks, most played first
                    {
                        long cut = DateTime.UtcNow.AddDays(-21).Ticks;
                        Func<Item, int> plays = it => { int n; return prefs.Plays != null && prefs.Plays.TryGetValue(it.FavKey, out n) ? n : 0; };
                        Func<Item, long> last = it => { long t; return prefs.LastPlayed != null && prefs.LastPlayed.TryGetValue(it.FavKey, out t) ? t : 0; };
                        pick = all.Where(it => plays(it) >= 2 && last(it) < cut).OrderByDescending(plays).Take(5).ToList();
                        break;
                    }
                case 3: // big group: games for 8 players or more
                    pick = all.Where(it => it.G.PMax >= 8).Take(5).ToList(); break;
            }
            return pick.Select(it => it.FavKey).ToList();
        }
        void PlaylistAct(bool delete, int i)
        {
            if (i < 0 || i >= plChips.Count) return;
            var c = plChips[i];
            if (c.Kind == 1 && delete)
            {
                if (c.Index < prefs.SavedQueues.Count) { string nm = prefs.SavedQueues[c.Index].Name; prefs.SavedQueues.RemoveAt(c.Index); PlSay(nm + " deleted"); Sfx.Play("favoff"); prefs.Save(); }
                FullFor(300); return;
            }
            if (c.Kind == 2)
            {
                // named after the day, like "Saturday night", with a number when that name is taken
                string baseName = DateTime.Now.DayOfWeek + " night", nm = baseName; int n = 2;
                while (prefs.SavedQueues.Any(sq => string.Equals(sq.Name, nm, StringComparison.OrdinalIgnoreCase))) nm = baseName + " " + n++;
                prefs.SavedQueues.Add(new SavedQueue { Name = nm, Keys = new List<string>(prefs.Queue) });
                prefs.Save(); PlSay("Saved as " + nm); Sfx.Play("favon"); FullFor(300); return;
            }
            var keys = c.Kind == 0 ? MakePlaylist(c.Index) : new List<string>(c.Index < prefs.SavedQueues.Count ? prefs.SavedQueues[c.Index].Keys : new List<string>());
            if (keys.Count == 0)
            {
                PlSay(c.Kind == 0 && c.Index == 2 ? "No forgotten favorites yet: play more and check back" : "Nothing in that playlist can be played here");
                Sfx.Play("nope"); return;
            }
            if (prefs.Queue == null) prefs.Queue = new List<string>();
            prefs.Queue.Clear(); prefs.Queue.AddRange(keys.Take(12));
            queueVer++; prefs.Save(); queueRow = -1;
            int got = QueueItems().Count;
            PlSay(c.Label + ": " + got + (got == 1 ? " game" : " games") + " queued" + (c.Kind == 0 && c.Index != 2 ? ". Click again for a new mix" : ""));
            Sfx.Play("swoosh"); FullFor(400);
        }

        // keys and controller for both queue cards; true when one of them took the key
        bool QueueKey(Keys k)
        {
            if (NextUp)
            {
                switch (k & Keys.KeyCode)
                {
                    case Keys.Escape: NextPress(1); break;
                    case Keys.Enter: case Keys.Space: NextPress(nextSel); break;
                    case Keys.Left: case Keys.Up: nextSel = (nextSel + 2) % 3; Sfx.Play("hover"); break;
                    case Keys.Right: case Keys.Down: case Keys.Tab: nextSel = (nextSel + 1) % 3; Sfx.Play("hover"); break;
                }
                FullFor(200); return true;
            }
            if (queueOpen)
            {
                // the highlight moves through the games (queueRow) and the buttons along the bottom (queueRow -1)
                int nq = Math.Min(7, QueueItems().Count);
                if (queueRow >= nq) queueRow = nq - 1;
                if (k == (Keys.Control | Keys.Up) && queueRow > 0) { QueueAct("r" + queueRow + ":0"); queueRow--; FullFor(200); return true; }
                if (k == (Keys.Control | Keys.Down) && queueRow >= 0 && queueRow < nq - 1) { QueueAct("r" + queueRow + ":1"); queueRow++; FullFor(200); return true; }
                switch (k & Keys.KeyCode)
                {
                    case Keys.Escape: ToggleQueueList(); break;
                    case Keys.Delete: case Keys.Back: if (queueRow >= 0) { QueueAct("r" + queueRow + ":2"); if (queueRow >= Math.Min(7, QueueItems().Count)) queueRow--; } break;
                    case Keys.Enter: case Keys.Space: if (queueRow >= 0) { var q = QueueItems(); if (queueRow < q.Count) PlayQueued(q[queueRow]); } else QueueAct("b" + queueSel); break;
                    case Keys.Up: if (queueRow < 0 && nq > 0) queueRow = nq - 1; else if (queueRow > 0) queueRow--; Sfx.Play("hover"); break;
                    case Keys.Down: if (queueRow >= 0) { queueRow = queueRow < nq - 1 ? queueRow + 1 : -1; Sfx.Play("hover"); } break;
                    case Keys.Left: if (queueRow < 0) { queueSel = (queueSel + 2) % 3; Sfx.Play("hover"); } break;
                    case Keys.Right: case Keys.Tab: if (queueRow < 0) { queueSel = (queueSel + 1) % 3; Sfx.Play("hover"); } break;
                }
                FullFor(200); return true;
            }
            return false;
        }
        // Ctrl + Q: queue the game players are on (a highlighted game tile, or the picked row on a pack page)
        void QueueHere()
        {
            if (Detail && sel >= 0 && sel < packs.Length)
            {
                if (selGame >= 0 && selGame < packs[sel].Games.Length) { ToggleQueue(packs[sel], packs[sel].Games[selGame]); return; }
                if (IsStandalone(packs[sel]) && packs[sel].Games.Length > 0) { ToggleQueue(packs[sel], packs[sel].Games[0]); return; }
                ShowToast(padNav ? "Pick a game first, then hold X to add to queue" : "Pick a game first, then Ctrl + Q queues it"); Sfx.Play("nope"); return;
            }
            int ti = hoverTile >= 0 ? hoverTile : focusTile;
            if (!Detail && ti >= 0 && ti < items.Length && items[ti].G != null) { ToggleQueue(items[ti].P, items[ti].G); return; }
            if (!Detail && ti >= 0 && ti < items.Length && items[ti].G == null && IsStandalone(items[ti].P)) { ToggleQueue(items[ti].P, items[ti].P.Games[0]); return; }
            ShowToast(padNav ? "Point at a game first, then hold X to add to queue" : "Point at a game first, then Ctrl + Q queues it"); Sfx.Play("nope");
        }

        // ---- updating in one click: downloads the release's exe from GitHub, checks it, swaps it in and restarts.
        // The running exe is renamed to "...exe.old" (Windows allows that) and removed on the next start.
        // If the folder cannot be written (for example under Program Files), it says so and offers the release page.
        bool welcomeChecked;
        // any of the cards over everything (voting, queue, up next, update, recap, welcome): what is behind ignores the mouse
        bool OverlayUp { get { return pollOpen || queueOpen || NextUp || updOpen || recapOpen || welcPage >= 0 || MoreUp || gsOpen || tourStep >= 0; } }
        bool updOpen; double updAt; int updSel; int updOver = -1; volatile int updState; volatile float updProgress; string updMsg; // state: 0 asking, 1 downloading, 2 done, 3 failed
        static float updH = 300; // fitted to what the card says (set while drawing)
        static RectangleF UpdBox { get { return new RectangleF((W - 600) / 2f, (H - updH) / 2f + 6, 600, updH); } }
        string[] UpdLabels() { return updState == 3 ? new[] { "OPEN THE PAGE", "CLOSE" } : prefs.UpdateExe != null ? new[] { "UPDATE", "FULL NOTES", "LATER" } : new[] { "FULL NOTES", "LATER" }; }
        RectangleF UpdBtn(int i)
        {
            var l = UpdLabels(); var b = UpdBox; float[] ws = l.Select(x => Draw.W(null, fBadge, x) + 44).ToArray();
            float gap = 12, x0 = b.X + (b.Width - ws.Sum() - gap * (ws.Length - 1)) / 2;
            for (int k = 0; k < i; k++) x0 += ws[k] + gap;
            return new RectangleF(x0, b.Bottom - 62, ws[i], 40);
        }
        void OpenUpdateCard()
        {
            if (!UpdateNewer()) return;
            updOpen = true; updAt = clock.Elapsed.TotalMilliseconds; updSel = 0; updOver = -1; updState = 0; updMsg = null;
            prefs.UpdateOffered = prefs.UpdateSeen; prefs.Save();
            Sfx.Play("win"); FullFor(600);
            Confetti(W / 2f, UpdBox.Y + 10, 60, 1.6f); // a little pop: it is good news
        }
        void UpdPress(int i)
        {
            var l = UpdLabels(); if (i < 0 || i >= l.Length || updState == 1 || updState == 2) return;
            switch (l[i])
            {
                case "UPDATE": StartUpdate(); break;
                case "FULL NOTES": case "OPEN THE PAGE": OpenUpdatePage(); updOpen = false; break;
                default: updOpen = false; Sfx.Play("click"); break;
            }
            FullFor(300);
        }
        // the exe people run and the updater replaces: the starter (v1.3), which says where it is; without it, this exe
        static string ExePathNow
        {
            get
            {
                string s = null; try { s = Environment.GetEnvironmentVariable("BOXGUY_EXE"); } catch { }
                return Path.GetFullPath(!string.IsNullOrEmpty(s) && File.Exists(s) ? s : Environment.ProcessPath ?? Application.ExecutablePath);
            }
        }
        // the starter shows this file while it installs .NET 10 for a new version, so the wait is not taken as a failed start
        static string UpdateWaitFile { get { return Path.Combine(Paths.Data, "update_wait.txt"); } }
        void StartUpdate()
        {
            string url = prefs.UpdateExe, want = prefs.UpdateSeen;
            if (url == null || !url.StartsWith("https://github.com/yunvalenzuela/Boxguy-Jackbox-Launcher/releases/download/", StringComparison.OrdinalIgnoreCase)) { updState = 3; updMsg = "No launcher file is attached to that release."; updSel = 0; return; }
            string exe; try { exe = ExePathNow; } catch { updState = 3; updMsg = "Could not tell where the launcher is."; updSel = 0; return; }
            updState = 1; updProgress = 0; Sfx.Play("click");
            var th = new System.Threading.Thread(() =>
            {
                string tmp = exe + ".download", old = exe + ".old", err = null;
                try
                {
                    using (var rs = Web.Get(url, "Boxguy-Launcher/" + MyVer))
                    using (var src = Web.Body(rs))
                    using (var dst = File.Create(tmp))
                    {
                        long total = rs.Content.Headers.ContentLength ?? -1, got = 0; var buf = new byte[65536]; int n;
                        while ((n = src.Read(buf, 0, buf.Length)) > 0) { dst.Write(buf, 0, n); got += n; if (total > 0) updProgress = (float)got / total; }
                    }
                    // is it really a newer Boxguy Launcher? (a Windows program with this launcher's name, of the release's version)
                    if (new FileInfo(tmp).Length < 500 * 1024) throw new Exception("the download was too small");
                    using (var f = File.OpenRead(tmp)) { if (f.ReadByte() != 'M' || f.ReadByte() != 'Z') throw new Exception("the download was not a program"); }
                    // read from the version stamped in the exe (the exe starts .NET, it is not a .NET file itself)
                    var fv = FileVersionInfo.GetVersionInfo(tmp);
                    var wantV = Ver(want);
                    if (fv.ProductName != "Boxguy Launcher for Jackbox") throw new Exception("the download was a different program"); // the name stamped in the exe (the file name can differ)
                    if (wantV != null && new Version(fv.FileMajorPart, fv.FileMinorPart, fv.FileBuildPart) < wantV) throw new Exception("the download was an older version");
                    // swap: the running exe steps aside, the new one takes its name
                    if (File.Exists(old)) File.Delete(old);
                    File.Move(exe, old);
                    try { File.Move(tmp, exe); } catch { File.Move(old, exe); throw; } // put the old one back if the swap fails
                }
                catch (UnauthorizedAccessException) { err = "This folder cannot be changed (it may be under Program Files). Get the new version from the release page."; }
                catch (Exception ex) { err = "The update did not finish: " + ex.Message + ". Your launcher is unchanged."; }
                try { if (err != null && File.Exists(tmp)) File.Delete(tmp); } catch { }
                try
                {
                    BeginInvoke(new Action(() =>
                    {
                        if (err != null) { updState = 3; updSel = 0; updMsg = err; Paths.Trace("update: " + err); Sfx.Play("nope"); FullFor(300); return; }
                        updState = 2; updProgress = 1; FullFor(800); Paths.Trace("update: swapped in " + want + ", restarting");
                        if (saveDue > 0) { saveDue = 0; prefs.Save(); }
                        var t2 = new Timer { Interval = 700 };
                        t2.Tick += (s2, e2) =>
                        {
                            t2.Stop();
                            StartUpdatedAndWatch(exe, old, want);
                        };
                        t2.Start();
                    }));
                }
                catch { }
            }) { IsBackground = true, Name = "update download" };
            th.Start();
        }
        // ---- update rollback: the old launcher stays (hidden) until the new one says it started properly. If the new one
        // closes or crashes first, or never says so within a minute, the old exe takes its name back and starts again,
        // so a broken update never leaves anyone without a launcher.
        static string UpdateOkFile { get { return Path.Combine(Paths.Data, "update_ok.txt"); } }
        static string UpdateFailedFile { get { return Path.Combine(Paths.Data, "update_failed.txt"); } }
        void StartUpdatedAndWatch(string exe, string old, string want)
        {
            try { if (File.Exists(UpdateOkFile)) File.Delete(UpdateOkFile); } catch { }
            Process p = null;
            try { p = Process.Start(new ProcessStartInfo(exe, "--updated") { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(exe) }); } catch (Exception ex) { Paths.Log(ex, "start updated"); }
            try { Hide(); } catch { }
            new System.Threading.Thread(() =>
            {
                bool ok = false; var sw = Stopwatch.StartNew();
                while (sw.Elapsed.TotalSeconds < 60 || (File.Exists(UpdateWaitFile) && sw.Elapsed.TotalMinutes < 20))
                {
                    System.Threading.Thread.Sleep(500);
                    if (File.Exists(UpdateOkFile)) { ok = true; break; }
                    // the starter of the new version hands over to the launcher and closes: a closed process alone is no
                    // failure, so the new version gets 20 more seconds to say it started
                    try { if (p == null || (p.HasExited && (p.ExitCode != 0 ? sw.Elapsed.TotalSeconds > 2 : (DateTime.Now - p.ExitTime).TotalSeconds > 20))) break; } catch { }
                }
                if (!ok && File.Exists(UpdateOkFile)) ok = true; // said so just as it closed
                if (!ok)
                {
                    Paths.Trace("update: " + want + " did not start properly, putting the previous version back");
                    try { if (p != null && !p.HasExited) { p.Kill(); p.WaitForExit(5000); } } catch { }
                    try
                    {
                        string bad = exe + ".failed";
                        if (File.Exists(bad)) File.Delete(bad);
                        if (File.Exists(exe)) File.Move(exe, bad);
                        File.Move(old, exe);
                        File.WriteAllText(UpdateFailedFile, want ?? "");
                        Process.Start(new ProcessStartInfo(exe, "--rolledback") { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(exe) });
                    }
                    catch (Exception ex) { Paths.Log(ex, "update rollback"); }
                }
                try { BeginInvoke(new Action(() => Application.Exit())); } catch { Environment.Exit(0); }
            }) { IsBackground = true, Name = "update watch" }.Start();
        }
        // called by a freshly updated launcher once it is up and drawing: the old one may close now
        void SayUpdateStarted()
        {
            try { File.WriteAllText(UpdateOkFile, MyVer.ToString()); } catch { }
            CleanOldExe(); // the old one leaves once it reads the file; its exe goes a moment later
        }
        static bool FailedBefore(string tag) { try { return File.Exists(UpdateFailedFile) && File.ReadAllText(UpdateFailedFile).Trim() == tag; } catch { return false; } }
        static bool HasArg(string a) { try { foreach (var x in Environment.GetCommandLineArgs()) if (x == a) return true; } catch { } return false; }

        // the old exe from an update is removed a little after start (the old launcher may still be closing)
        public static void CleanOldExeAtStart()
        {
            if (HasArg("--updated")) return; // kept until this version says it started (SayUpdateStarted)
            try { if (!HasArg("--rolledback") && File.Exists(ExePathNow + ".failed")) File.Delete(ExePathNow + ".failed"); } catch { }
            CleanOldExe();
        }
        static void CleanOldExe()
        {
            if (Type.GetType("Mono.Runtime") != null) return;
            new System.Threading.Thread(() =>
            {
                try
                {
                    string old = ExePathNow + ".old";
                    for (int i = 0; i < 10 && File.Exists(old); i++) { try { File.Delete(old); } catch { System.Threading.Thread.Sleep(1000); } }
                    // the starter that brought this version (it steps aside as "<exe>.starter"), and the launcher copy an
                    // earlier starter kept in data\app, when this launcher does not run from there
                    string st = ExePathNow + ".starter";
                    for (int i = 0; i < 10 && File.Exists(st); i++) { try { File.Delete(st); } catch { System.Threading.Thread.Sleep(1000); } }
                    string app = Path.Combine(Paths.Data, "app");
                    if (Directory.Exists(app) && !string.Equals(Path.GetDirectoryName(Path.GetFullPath(Environment.ProcessPath ?? "")), Path.GetFullPath(app), StringComparison.OrdinalIgnoreCase))
                        try { Directory.Delete(app, true); } catch { }
                }
                catch { }
            }) { IsBackground = true, Name = "update cleanup" }.Start();
        }
        void DrawUpdateCard(Gfx g)
        {
            if (!updOpen) return;
            float a = Draw.EaseOut(Draw.Clamp01((float)(clock.Elapsed.TotalMilliseconds - updAt) / CardInMs));
            DrawDim(g, a);
            {
                // the card's height follows what it holds: version line, title, highlights, one line about updating, buttons
                bool hasTitle = !string.IsNullOrEmpty(prefs.UpdateTitle) && prefs.UpdateTitle != prefs.UpdateSeen;
                int nn = updState == 0 && !string.IsNullOrEmpty(prefs.UpdateNotes) ? Math.Min(4, prefs.UpdateNotes.Split('\n').Length) : 0;
                float need = 26 + fDetailTitle.LineH + 4 + (hasTitle ? fPlaySmall.LineH + 10 : 0) + nn * (fSmall.LineH + 5) + (nn > 0 ? 8 : 0) + (fCaption2.LineH + 2) * 2 + 14 + 40 + 24;
                updH = Math.Max(250, Math.Min(H - 40, need));
            }
            float dy = (1 - a) * CardSlide; var box = UpdBox; box.Y += dy;
            using (var path = Draw.RR(box, 22))
            {
                using (var b = CardBrush(path, a)) g.FillPath(b, path);
                using (var pen = new Pen(C.A(C.Yellow, a), 2.5f)) g.DrawPath(pen, path);
            }
            // a ribbon at the top
            { string rb = "NEW VERSION"; float rw = Draw.W(g, fBadge, rb) + 28; var rr = new RectangleF(box.X + (box.Width - rw) / 2, box.Y - 12, rw, 24);
              using (var p = Draw.RR(rr, 12)) using (var b = new SolidBrush(C.A(C.Yellow, a))) g.FillPath(b, p); Draw.Center(g, fBadge, rb, C.A(C.Ink, a), new RectangleF(rr.X, rr.Y + 0.5f, rr.Width, rr.Height)); }
            // the version jump: v1.2.0 -> v1.3.0
            var nv = Ver(prefs.UpdateSeen); string from = "v" + MyVer, to = "v" + nv, arrow = "  \u2192  ";
            float fw = Draw.W(g, fChip, from), aw = Draw.W(g, fChip, arrow), tw = Draw.W(g, fDetailTitle, to);
            float vx = box.X + (box.Width - (fw + aw + tw)) / 2, vy = box.Y + 26;
            Draw.Txt(g, fChip, from, C.A(C.Muted, a), vx, vy + fDetailTitle.LineH - fChip.LineH - 4);
            Draw.Txt(g, fChip, arrow, C.A(C.Muted, a), vx + fw, vy + fDetailTitle.LineH - fChip.LineH - 4);
            Draw.Txt(g, fDetailTitle, to, C.A(C.Yellow, a), vx + fw + aw, vy);
            float y = vy + fDetailTitle.LineH + 4;
            // the release's own name and highlights (from its notes on GitHub)
            string title = string.IsNullOrEmpty(prefs.UpdateTitle) || prefs.UpdateTitle == prefs.UpdateSeen ? null : prefs.UpdateTitle;
            if (title != null) { var tc = title.IndexOf(':'); if (tc > 0 && tc < title.Length - 2 && Ver(title.Substring(0, tc)) != null) title = title.Substring(tc + 1).Trim(); } // "v1.3.0: The Theme Update" -> "The Theme Update"
            if (title != null) { Draw.CenterFit(g, fPlaySmall, title, box.Width - 60, C.A(Color.White, a), new RectangleF(box.X, y, box.Width, fPlaySmall.LineH + 4)); y += fPlaySmall.LineH + 10; }
            var notes = string.IsNullOrEmpty(prefs.UpdateNotes) ? new string[0] : prefs.UpdateNotes.Split('\n');
            if (updState == 0 && notes.Length > 0)
            {
                float nx = box.X + 54, nw = box.Width - 54 - 40;
                foreach (var n in notes.Take(4))
                {
                    using (var b = new SolidBrush(C.A(C.Teal, a))) g.FillEllipse(b, nx - 16, y + fSmall.LineH / 2 - 3.5f, 7, 7);
                    Draw.Fit(g, fSmall, n, C.A(C.Text, a), nx, y, nw);
                    y += fSmall.LineH + 5;
                }
                y += 6;
            }
            string line = updState == 1 ? "Downloading... " + (int)(updProgress * 100) + "%" : updState == 2 ? "All set. Restarting with v" + nv + "..." : updState == 3 ? updMsg
                        : prefs.UpdateExe != null ? "The launcher downloads it for you and restarts. Your settings and history stay." : "Get it from the release page.";
            float ly = updState == 0 ? box.Bottom - 62 - 10 - (fCaption2.LineH + 1) * 2 : y + 10;
            var lines = WrapTwo(g, updState == 0 ? fCaption2 : fSmall, line ?? "", box.Width - 80);
            for (int i = 0; i < lines.Count; i++) Draw.Center(g, updState == 0 ? fCaption2 : fSmall, lines[i], C.A(updState == 3 ? C.Pink : C.Muted, a), new RectangleF(box.X, ly + i * (fCaption2.LineH + 1), box.Width, fCaption2.LineH + 2));
            if (updState == 1 || updState == 2)
            {
                var bar = new RectangleF(box.X + 60, box.Bottom - 54, box.Width - 120, 10);
                using (var p = Draw.RR(bar, 5)) using (var b = new SolidBrush(C.A(C.T(Color.FromArgb(50, 255, 255, 255)), a))) g.FillPath(b, p);
                if (updProgress > 0.01f) using (var p = Draw.RR(new RectangleF(bar.X, bar.Y, Math.Max(10, bar.Width * updProgress), bar.Height), 5)) using (var b = new SolidBrush(C.A(C.Yellow, a))) g.FillPath(b, p);
                FullFor(200);
                return;
            }
            var l = UpdLabels();
            for (int i = 0; i < l.Length; i++)
            {
                var r = UpdBtn(i); r.Y += dy;
                bool on = i == updSel, hov = i == updOver;
                var fill = on ? C.Yellow : hov ? C.T(Color.FromArgb(82, 72, 120)) : C.T(Color.FromArgb(56, 48, 86));
                using (var p = Draw.RR(r, r.Height / 2)) using (var b = new SolidBrush(C.A(fill, a))) g.FillPath(b, p);
                Draw.Center(g, fBadge, l[i], C.A(on ? C.Ink : Color.White, a), r);
            }
            if (a < 1) FullFor(100);
        }
        bool UpdKey(Keys k)
        {
            if (!updOpen) return false;
            int n = UpdLabels().Length;
            switch (k & Keys.KeyCode)
            {
                case Keys.Escape: if (updState != 1 && updState != 2) { updOpen = false; Sfx.Play("click"); } break;
                case Keys.Enter: case Keys.Space: UpdPress(updSel); break;
                case Keys.Left: case Keys.Up: updSel = (updSel + n - 1) % n; Sfx.Play("hover"); break;
                case Keys.Right: case Keys.Down: case Keys.Tab: updSel = (updSel + 1) % n; Sfx.Play("hover"); break;
            }
            FullFor(200); return true;
        }
    }
}
