// Tonight's recap, the recap poster and More like this.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace JackboxPartyLauncher
{
    partial class Launcher
    {
        // ---- tonight's recap: when players leave after a few games, a card sums up the night (and can be saved as a picture)
        bool recapOpen, recapShown, recapQuit; double recapAt; int recapSel; int recapOver = -1; string recapSaved;
        class RecapGame { public Item It; public int Plays, Secs; }
        List<RecapGame> recapGames = new List<RecapGame>(); int recapSecs, recapPlays; DateTime recapDay; List<KeyValuePair<string, int>> recapWins;
        // the card on screen: the poster itself on the left (what SAVE PICTURE saves), the buttons on the right
        const float recapH = 548, PosterW = 540, PosterH = 675, PosterShowW = 400; // the poster: 4 by 5, like a feed post (1080 x 1350 saved)
        static RectangleF RecapBox { get { return new RectangleF((W - 690) / 2f, Math.Max(12, (H - recapH) / 2f), 690, recapH); } }
        static RectangleF PosterR(RectangleF box) { return new RectangleF(box.X + 24, box.Y + 24, PosterShowW, PosterShowW * PosterH / PosterW); }
        // the sessions of tonight: the latest one ended in the last 6 hours, and each earlier one started at most 3 hours before the next
        bool BuildRecap()
        {
            recapGames.Clear(); recapSecs = 0; recapPlays = 0;
            var sess = prefs.Sessions; if (sess == null || sess.Count == 0) return false;
            var list = sess.OrderByDescending(x => x.T).ToList();
            var lastEnd = new DateTime(list[0].T, DateTimeKind.Utc).AddSeconds(list[0].S);
            if ((DateTime.UtcNow - lastEnd).TotalHours > 6) return false;
            var night = new List<PlaySession> { list[0] };
            for (int i = 1; i < list.Count; i++)
            {
                var prevStart = new DateTime(night[night.Count - 1].T, DateTimeKind.Utc);
                var end = new DateTime(list[i].T, DateTimeKind.Utc).AddSeconds(list[i].S);
                if ((prevStart - end).TotalHours > 3) break;
                night.Add(list[i]);
            }
            var byKey = new Dictionary<string, Item>();
            for (int pi = 0; pi < packs.Length; pi++) for (int gi = 0; gi < packs[pi].Games.Length; gi++) { var k = FavKey(packs[pi], packs[pi].Games[gi]); if (!byKey.ContainsKey(k)) byKey[k] = new Item { P = packs[pi], G = packs[pi].Games[gi], PI = pi, GI = gi, Key = "g:" + k, FavKey = k }; }
            foreach (var se in night)
            {
                Item it; if (se.K == null || !byKey.TryGetValue(se.K, out it)) continue;
                var rg = recapGames.FirstOrDefault(x => x.It.FavKey == se.K);
                if (rg == null) recapGames.Add(rg = new RecapGame { It = it });
                rg.Plays++; rg.Secs += se.S; recapSecs += se.S; recapPlays++;
            }
            recapGames = recapGames.OrderByDescending(x => x.Secs).ThenByDescending(x => x.Plays).ToList();
            recapDay = new DateTime(night[night.Count - 1].T, DateTimeKind.Utc).ToLocalTime();
            recapWins = WinsSince(night[night.Count - 1].T); // who won tonight (v1.3), from the Who won? card
            return recapPlays >= 1;
        }
        void OpenRecap(bool fromQuit)
        {
            if (!BuildRecap()) { if (!fromQuit) { ShowToast("No games played tonight yet"); Sfx.Play("nope"); } return; }
            if (posterBmp != null) { posterBmp.Dispose(); posterBmp = null; } posterKey = null;
            recapOpen = true; recapShown = true; recapQuit = fromQuit; recapAt = clock.Elapsed.TotalMilliseconds; recapSel = 0; recapOver = -1; recapSaved = null;
            hoverTile = -1; infoItem = -1; infoPending = -1;
            Sfx.Play("swoosh"); FullFor(500);
        }
        string[] RecapLabels() { return recapQuit ? new[] { "COPY & SAVE", "GOODNIGHT", "STAY" } : new[] { "COPY & SAVE", "CLOSE" }; }
        RectangleF RecapBtn(int i)
        {
            // stacked in the right column, under the words
            var b = RecapBox; float x0 = PosterR(b).Right + 24, w = b.Right - 24 - x0;
            return new RectangleF(x0, b.Y + 290 + i * 52, w, 42);
        }
        static string HM(int secs) { return secs < 3600 ? Math.Max(1, secs / 60) + "m" : (secs / 3600) + "h " + (secs % 3600 / 60) + "m"; }
        // ---- the recap poster: made to be shared. One picture in the launcher's look: the box guy and the bulbs on top,
        // the game of the night big, the night in three numbers, the rest of the games, and the launcher's name at the bottom.
        // Drawn in poster units (540 x 675) at any pixel size k, with the launcher's scale set to k while it draws, so text and
        // covers are made sharp at that size.
        Bitmap posterBmp; string posterKey;
        Bitmap RenderPoster(float k)
        {
            float keepScale = scale, keepDraw = Draw.Scale;
            var bmp = new Bitmap((int)Math.Round(PosterW * k), (int)Math.Round(PosterH * k), PixelFormat.Format32bppPArgb);
            try
            {
                scale = k; Draw.Scale = k;
                using (var gr = Graphics.FromImage(bmp))
                {
                    gr.SmoothingMode = SmoothingMode.AntiAlias; gr.TextRenderingHint = TextRenderingHint.AntiAlias;
                    gr.InterpolationMode = InterpolationMode.HighQualityBicubic; gr.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    gr.ScaleTransform(k, k);
                    DrawPoster(gr);
                }
            }
            finally { scale = keepScale; Draw.Scale = keepDraw; foreach (var x in queueThumbs.Values) if (x != null) x.Dispose(); queueThumbs.Clear(); } // its covers were made at the poster's size
            Gfx.Touch(bmp);
            return bmp;
        }
        void DrawPoster(Gfx g)
        {
            float PW = PosterW, PH = PosterH;
            // the stage: a deep gradient, three soft lights, and confetti along the edges
            using (var b = Gfx.Lin(new RectangleF(0, 0, PW, PH), C.T(Color.FromArgb(46, 22, 96)), C.Bg, LinearGradientMode.Vertical)) g.FillRectangle(b, 0, 0, PW, PH);
            Glow(g, 80, 30, 320, C.Purple, 0.30f);
            Glow(g, PW + 20, PH * 0.55f, 300, C.Pink, 0.14f);
            Glow(g, -30, PH - 40, 260, C.Teal, 0.10f);
            {
                var rnd = new Random(recapDay.DayOfYear * 31 + recapPlays);
                var cols = new[] { C.Pink, C.Yellow, C.Teal, C.Purple, C.Orange };
                for (int n = 0; n < 46; n++)
                {
                    float cx = (float)rnd.NextDouble() * PW, cy = 128 + (float)rnd.NextDouble() * (PH - 160);
                    if (cx > 34 && cx < PW - 34 && n % 5 != 0) cx = rnd.Next(2) == 0 ? (float)rnd.NextDouble() * 30 : PW - (float)rnd.NextDouble() * 30; // mostly along the sides
                    var st = g.Save(); g.TranslateTransform(cx, cy); g.RotateTransform((float)rnd.NextDouble() * 360);
                    using (var b = new SolidBrush(C.A(cols[n % cols.Length], 0.55f))) g.FillRectangle(b, -4, -1.6f, 8, 3.2f);
                    g.Restore(st);
                }
            }
            // the top: the box guy, the date line and a big title, then a row of bulbs
            float gh = 108, gw = guy.Width * gh / guy.Height;
            g.DrawImage(guy, new RectangleF(16, 14, gw, gh));
            float tx = 16 + gw + 6;
            {
                const string over = "TONIGHT'S RECAP"; float ox = tx + 2;
                foreach (var ch in over) { string cs = ch.ToString(); if (ch != ' ') Draw.Txt(g, fOverline, cs, C.Yellow, ox, 30); ox += (ch == ' ' ? 6 : Draw.W(g, fOverline, cs)) + 3.2f; }
                if (!C.Cur.PlainTitle) TitleTxt(g, "GAME NIGHT", C.Pink, tx + 3, 51);
                TitleTxt(g, "GAME NIGHT", Color.White, tx, 48);
                Draw.Txt(g, fSmall, recapDay.ToString("dddd, MMMM d, yyyy"), C.Soft, tx + 1, 92);
            }
            if (C.Cur.Calm) using (var b = new SolidBrush(C.A(C.Yellow, 0.55f))) g.FillRectangle(b, 0, 134, PW, 1.5f);
            else
            {
                var bc = C.Cur.Decor == 3 && C.Cur.Bulbs != null ? C.Cur.Bulbs : new[] { C.Yellow, Cream };
                int n = 0;
                for (float x = 10; x < PW; x += 19, n++)
                {
                    var c = bc[n % bc.Length];
                    using (var b = new SolidBrush(C.A(c, 0.22f))) g.FillEllipse(b, x - 7, 134 - 7, 14, 14);
                    using (var b = new SolidBrush(c)) g.FillEllipse(b, x - 3.6f, 134 - 3.6f, 7.2f, 7.2f);
                }
            }
            if (recapGames.Count == 0) return;
            // the game of the night: big, with its own light
            var top = recapGames[0];
            Draw.Center(g, fLabel, "\u2605  GAME OF THE NIGHT  \u2605", C.Yellow, new RectangleF(0, 150, PW, 20));
            var cr = new RectangleF((PW - 392) / 2, 176, 392, 392 * 215f / 460f);
            Glow(g, cr.X + cr.Width / 2, cr.Y + cr.Height / 2, 260, C.Yellow, 0.16f);
            using (var sp = Draw.RR(new RectangleF(cr.X, cr.Y + 8, cr.Width, cr.Height), 14)) using (var sb = new SolidBrush(Color.FromArgb(110, 0, 0, 0))) g.FillPath(sb, sp);
            DrawQueueCover(g, top.It, cr, 1);
            using (var p = Draw.Hug(cr, 9, 3)) using (var pen = new Pen(C.Yellow, 3)) g.DrawPath(pen, p);
            float ny = cr.Bottom + 12;
            var nf = Draw.Pick(g, fDetailTitle, top.It.G.Name, PW - 60);
            Draw.CenterFit(g, nf, top.It.G.Name, PW - 60, Color.White, new RectangleF(30, ny, PW - 60, fDetailTitle.LineH));
            string sub = ShortPack(top.It.P) + "   \u2022   " + (top.Plays == 1 ? "played once" : "played " + top.Plays + " times") + "   \u2022   " + HM(top.Secs);
            Draw.CenterFit(g, fSmall, sub, PW - 60, C.Soft, new RectangleF(30, ny + fDetailTitle.LineH + 2, PW - 60, fSmall.LineH + 2));
            // the night in three numbers
            var stats = new[] { new[] { recapPlays.ToString(), recapPlays == 1 ? "game played" : "games played" }, new[] { HM(recapSecs), "of party games" }, new[] { recapGames.Count.ToString(), recapGames.Count == 1 ? "different game" : "different games" } };
            var scol = new[] { C.Yellow, C.Pink, C.Teal };
            float sy = 448, tw = 150, tgap = 15, sx = (PW - 3 * tw - 2 * tgap) / 2;
            for (int i = 0; i < 3; i++)
            {
                var r = new RectangleF(sx + i * (tw + tgap), sy, tw, 82);
                using (var p = Draw.RR(r, 16))
                {
                    using (var b = new SolidBrush(C.A(C.Panel, 0.88f))) g.FillPath(b, p);
                    using (var pen = new Pen(C.A(scol[i], 0.5f), 1.5f)) g.DrawPath(pen, p);
                }
                if (i == 2 && recapWins != null)
                {
                    // the night's champion takes the third tile: most wins (ties share the crown)
                    int best = recapWins[0].Value; var champs = recapWins.Where(kv => kv.Value == best).Select(kv => kv.Key.ToUpperInvariant()).ToList();
                    string nm = champs.Count == 1 ? champs[0] : champs.Count + " CHAMPS";
                    Draw.CenterFit(g, fPlay, nm, r.Width - 16, scol[i], new RectangleF(r.X + 8, r.Y + 10, r.Width - 16, 40));
                    Draw.Center(g, fCaption2, (champs.Count > 1 ? "champions, " : "champion, ") + best + (best == 1 ? " win" : " wins") + (champs.Count > 1 ? " each" : ""), C.Soft, new RectangleF(r.X, r.Y + 52, r.Width, 18));
                    continue;
                }
                Draw.Center(g, fPlay, stats[i][0], scol[i], new RectangleF(r.X, r.Y + 10, r.Width, 40));
                Draw.Center(g, fCaption2, stats[i][1], C.Soft, new RectangleF(r.X, r.Y + 52, r.Width, 18));
            }
            // the rest of the night
            float ay = 546;
            if (recapGames.Count > 1)
            {
                float sw = 100, sh = sw * 215f / 460f, gap = 14;
                int show = Math.Min(4, recapGames.Count - 1);
                string more = recapGames.Count - 1 > show ? "+" + (recapGames.Count - 1 - show) : null;
                float rowW = show * sw + (show - 1) * gap + (more != null ? gap + 34 : 0), rx = (PW - rowW) / 2;
                Draw.Center(g, fLabel, "ALSO PLAYED", C.Muted, new RectangleF(0, ay, PW, 18));
                for (int i = 0; i < show; i++)
                {
                    var rg = recapGames[i + 1]; var r = new RectangleF(rx + i * (sw + gap), ay + 22, sw, sh);
                    DrawQueueCover(g, rg.It, r, 1);
                    Draw.CenterFit(g, fCaption2, rg.It.G.Name, sw + 6, Color.White, new RectangleF(r.X - 3, r.Bottom + 3, sw + 6, fCaption2.LineH + 1));
                }
                if (more != null)
                {
                    var mr = new RectangleF(rx + show * (sw + gap), ay + 22 + (sh - 34) / 2, 34, 34);
                    using (var b = new SolidBrush(C.Panel2)) g.FillEllipse(b, mr);
                    Draw.Center(g, fBadge, more, Color.White, mr);
                }
            }
            else Draw.Center(g, fSmall, "One game all night, and it was a good one.", C.Soft, new RectangleF(0, ay + 30, PW, 20));
            // the launcher's name, small, at the bottom
            Draw.Center(g, fCaption2, "Made with Boxguy Launcher for Jackbox", C.A(C.Muted, 0.9f), new RectangleF(0, PH - 26, PW, 16));
        }
        void DrawRecap(Gfx g)
        {
            if (!recapOpen) return;
            float a = Draw.EaseOut(Draw.Clamp01((float)(clock.Elapsed.TotalMilliseconds - recapAt) / CardInMs));
            DrawDim(g, a);
            var box = RecapBox; float dy = (1 - a) * CardSlide; box.Y += dy;
            using (var path = Draw.RR(box, 22))
            {
                using (var b = CardBrush(path, a)) g.FillPath(b, path);
                using (var pen = new Pen(C.A(C.Yellow, a), 2.5f)) g.DrawPath(pen, path);
            }
            // the poster, made once at the size it is shown
            var pr = PosterR(box);
            string key = scale.ToString("0.0000") + "|" + prefs.Theme + "|" + recapPlays + "|" + recapSecs + "|" + (recapWins == null ? 0 : recapWins.Sum(kv => kv.Value));
            if (posterBmp == null || posterKey != key) { if (posterBmp != null) posterBmp.Dispose(); posterBmp = RenderPoster(scale * PosterShowW / PosterW); posterKey = key; }
            using (var sp = Draw.RR(new RectangleF(pr.X, pr.Y + 6, pr.Width, pr.Height), 12)) using (var sb = new SolidBrush(Color.FromArgb((int)(120 * a), 0, 0, 0))) g.FillPath(sb, sp);
            {
                var st = g.Save();
                using (var clip = Draw.RR(pr, 12)) g.SetClip(clip, CombineMode.Intersect);
                Draw.ImageAt(g, posterBmp, pr.X, pr.Y, a);
                g.Restore(st);
            }
            // the right column: a few words, then the buttons
            float x0 = pr.Right + 24, w = box.Right - 24 - x0;
            Draw.Txt(g, fLabel, "TONIGHT'S RECAP", C.A(C.Yellow, a), x0, box.Y + 40);
            Draw.MixedBlock(g, fDetailTitle, recapPlays >= 3 ? "What a night!" : "Nice night!", C.A(Color.White, a), x0, box.Y + 62, w, 80);
            Draw.MixedBlock(g, fSmall, "One click copies it, ready to paste into the group chat, and saves it as a picture sized for a post or a story.", C.A(C.Soft, a), x0, box.Y + 140, w, 100);
            var l = RecapLabels();
            for (int i = 0; i < l.Length; i++)
            {
                var r = RecapBtn(i); r.Y += dy;
                bool on = i == recapSel, hov = i == recapOver;
                using (var p = Draw.RR(r, r.Height / 2)) using (var b = new SolidBrush(C.A(on ? C.Yellow : hov ? C.T(Color.FromArgb(82, 72, 120)) : C.T(Color.FromArgb(56, 48, 86)), a))) g.FillPath(b, p);
                Draw.Center(g, fBadge, l[i], C.A(on ? C.Ink : Color.White, a), r);
            }
            if (recapSaved != null)
            {
                var lr = RecapBtn(l.Length - 1); lr.Y += dy;
                Draw.MixedBlock(g, fCaption2, recapSaved, C.A(C.Teal, a), x0, lr.Bottom + 12, w, 60);
            }
            if (a < 1) FullFor(100);
        }
        void RecapPress(int i)
        {
            var l = RecapLabels(); if (i < 0 || i >= l.Length) return;
            switch (l[i])
            {
                case "COPY & SAVE": SaveRecapPicture(); break;
                case "GOODNIGHT": Sfx.Play("back"); Leave(false); break; // straight from the recap: the Pack It Up card would only flash up and vanish
                default: recapOpen = false; Sfx.Play("click"); break;
            }
            FullFor(300);
        }
        // the card as a PNG in Pictures\Boxguy Launcher (then shown in File Explorer), drawn at twice the size
        void SaveRecapPicture()
        {
            try
            {
                using (var bmp = RenderPoster(2f)) // 1080 x 1350
                {
                    string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "Boxguy Launcher");
                    if (string.IsNullOrEmpty(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures))) dir = Path.Combine(Paths.Data, "recaps");
                    Directory.CreateDirectory(dir);
                    string file = Path.Combine(dir, "Game night " + recapDay.ToString("yyyy-MM-dd") + ".png");
                    bmp.Save(file, ImageFormat.Png);
                    bool copied = false;
                    try { using (var opaque = new Bitmap(bmp.Width, bmp.Height, PixelFormat.Format24bppRgb)) { using (var cg = Graphics.FromImage(opaque)) cg.DrawImage(bmp, 0, 0, bmp.Width, bmp.Height); Clipboard.SetImage(opaque); copied = true; } }
                    catch (Exception ex) { Paths.Log(ex, "recap to clipboard"); } // the clipboard can be busy in another app: the file is still saved
                    recapSaved = (copied ? "Copied, so Ctrl + V pastes it into a chat. Also saved to " : "Saved to ") + file;
                    Paths.Trace("recap saved: " + file);
                    if (!IsMono) try { Process.Start("explorer.exe", "/select,\"" + file + "\""); } catch { }
                }
                Sfx.Play("favon");
            }
            catch (Exception ex) { recapSaved = "Could not save the picture: " + ex.Message; Paths.Log(ex, "recap picture"); Sfx.Play("nope"); }
        }
        bool RecapKey(Keys k)
        {
            if (!recapOpen) return false;
            int n = RecapLabels().Length;
            switch (k & Keys.KeyCode)
            {
                case Keys.Escape: recapOpen = false; Sfx.Play("click"); break;
                case Keys.Enter: case Keys.Space: RecapPress(recapSel); break;
                case Keys.Left: case Keys.Up: recapSel = (recapSel + n - 1) % n; Sfx.Play("hover"); break;
                case Keys.Right: case Keys.Down: case Keys.Tab: recapSel = (recapSel + 1) % n; Sfx.Play("hover"); break;
            }
            FullFor(200); return true;
        }

        // every floating card (voting, queue, up next, update, recap, welcome, controls, questions): the same gradient,
        // a lighter purple at the top fading darker at the bottom
        // the cards all come in the same way: a fade and a short rise over CardInMs, over the same dimmed screen
        const float CardInMs = 220f, CardSlide = 14f, CardDim = 0.72f;
        void DrawDim(Gfx g, float alpha)
        {
            using (var b = new SolidBrush(C.A(C.T(Color.FromArgb(10, 6, 22)), CardDim * alpha)))
            {
                float ex = offX / scale, ey = offY / scale;
                g.FillRectangle(b, -ex - 2, -ey - 2, W + ex * 2 + 4, H + ey * 2 + 4);
            }
        }
        static Brush CardBrush(GraphicsPath path, float a)
        {
            var r = path.GetBounds();
            return Gfx.Lin(new RectangleF(r.X, r.Y - 1, Math.Max(1, r.Width), Math.Max(1, r.Height + 2)), C.A(C.T(Color.FromArgb(60, 31, 95)), a), C.A(C.T(Color.FromArgb(29, 16, 50)), a), LinearGradientMode.Vertical); // through Gfx.Lin: the graphics card draws it top to bottom too
        }
        // ---- "More like this": after players say players LOVED a game (and nothing is queued), three picks that share its
        // categories and suit the same group: their player count, or with ANY players the game's own player range
        bool moreOpen; double moreAt; int moreSel, moreOver = -1; string moreBtnOver; List<Item> morePicks = new List<Item>(); string moreFrom;
        static float moreH = 340; // fitted: title, the three covers with their words, one line, the buttons
        static RectangleF MoreBox { get { return new RectangleF((W - 640) / 2f, (H - moreH) / 2f, 640, moreH); } }
        static readonly string[] MoreLabels = { "PLAY IT", "ADD TO QUEUE", "NOT NOW" };
        bool moreLoved = true;
        void OfferMoreLikeThis(string key)
        {
            if (prefs.Queue != null && prefs.Queue.Count > 0) return; // the queue already says what is next
            Item played = null;
            for (int pi = 0; pi < packs.Length && played == null; pi++) for (int gi = 0; gi < packs[pi].Games.Length; gi++) if (FavKey(packs[pi], packs[pi].Games[gi]) == key) { played = new Item { P = packs[pi], G = packs[pi].Games[gi], PI = pi, GI = gi, FavKey = key }; break; }
            if (played == null) return;
            var tags = played.G.Tags ?? new string[0];
            var aff = TagAffinity();
            var cands = new List<KeyValuePair<Item, double>>();
            double maxPop = 1;
            for (int pi = 0; pi < packs.Length; pi++)
            {
                var p = packs[pi]; if (!p.Installed || (prefs.FamilyFriendly && IsNaughty(p))) continue;
                for (int gi = 0; gi < p.Games.Length; gi++)
                {
                    var gm = p.Games[gi]; string k = FavKey(p, gm);
                    if (k == key || RowHidden(p, gm)) continue;
                    // the same group: their player count, or (ANY) a range that covers most of the game players just played
                    if (players > 0) { if (!Fits(gm)) continue; }
                    else if (played.G.PMax > 0 && gm.PMax > 0)
                    {
                        int lo = Math.Max(played.G.PMin, gm.PMin), hi = Math.Min(played.G.PMax, gm.PMax);
                        if (hi - lo + 1 < Math.Max(2, (played.G.PMax - played.G.PMin + 1) / 2)) continue;
                    }
                    int shared = (gm.Tags ?? new string[0]).Count(t => tags.Contains(t));
                    if (shared == 0) continue;
                    var it = new Item { P = p, G = gm, PI = pi, GI = gi, Key = "g:" + k, FavKey = k };
                    double pop = Math.Max(0, PopScore(it)); maxPop = Math.Max(maxPop, pop);
                    cands.Add(new KeyValuePair<Item, double>(it, shared * 2 + GameAffinity(aff, gm) + pop / 1e9 + (Played(it) == 0 ? 0.3 : 0) + rng.NextDouble() * 0.6));
                }
            }
            cands = cands.Select(c => new KeyValuePair<Item, double>(c.Key, c.Value + 1.2 * Math.Max(0, PopScore(c.Key)) / maxPop)).OrderByDescending(c => c.Value).ToList();
            var picks = new List<Item>();
            foreach (var c in cands) { if (picks.Count >= 3) break; if (picks.Count(x => x.P == c.Key.P) >= 1 && cands.Count > 6) continue; picks.Add(c.Key); } // different packs when there is choice
            if (picks.Count == 0) return;
            morePicks = picks; moreFrom = played.G.Name;
            moreOpen = true; moreAt = clock.Elapsed.TotalMilliseconds + 900; moreSel = 0; moreOver = -1; moreBtnOver = null;
            FullFor(1500);
        }
        RectangleF MoreTile(int i)
        {
            var b = MoreBox; int n = morePicks.Count; float tw = 170, th = tw * 215f / 460f, gap = 18;
            float x0 = b.X + (b.Width - (n * tw + (n - 1) * gap)) / 2;
            return new RectangleF(x0 + i * (tw + gap), b.Y + 92, tw, th);
        }
        RectangleF MoreBtn(int i)
        {
            var b = MoreBox; float[] ws = MoreLabels.Select(l => Draw.W(null, fBadge, l) + 44).ToArray();
            float gap = 12, x0 = b.X + (b.Width - ws.Sum() - gap * 2) / 2;
            for (int k = 0; k < i; k++) x0 += ws[k] + gap;
            return new RectangleF(x0, b.Bottom - 62, ws[i], 40);
        }
        void DrawMore(Gfx g)
        {
            if (!moreOpen) return;
            double now = clock.Elapsed.TotalMilliseconds; if (now < moreAt) { FullFor(100); return; }
            if (VoteVisible) { moreAt = now + 50; FullFor(100); return; } // after the rating box has gone
            moreH = 92 + 170 * 215f / 460f + 8 + fChip.LineH + fCaption2.LineH * 2 + 16 + fCaption2.LineH + 12 + 62;
            float a = Draw.EaseOut(Draw.Clamp01((float)(now - moreAt) / CardInMs));
            DrawDim(g, a);
            float dy = (1 - a) * CardSlide; var box = MoreBox; box.Y += dy;
            using (var path = Draw.RR(box, 22))
            {
                using (var b = CardBrush(path, a)) g.FillPath(b, path);
                using (var pen = new Pen(C.A(C.Pink, a), 2.5f)) g.DrawPath(pen, path);
            }
            Draw.Center(g, fLabel, (moreLoved ? "YOU LOVED " + moreFrom.ToUpperInvariant() + ", SO TRY" : "AFTER " + moreFrom.ToUpperInvariant() + ", TRY"), C.A(C.Pink, a), new RectangleF(box.X + 20, box.Y + 20, box.Width - 40, 20));
            string sub = players > 0 ? "More like it, for " + players + (players == 1 ? " player" : " players") : "More like it, for about the same group";
            Draw.Center(g, fDetailTitle, "More like this", C.A(Color.White, a), new RectangleF(box.X, box.Y + 40, box.Width, 40));
            for (int i = 0; i < morePicks.Count; i++)
            {
                var r = MoreTile(i); r.Y += dy; var it = morePicks[i];
                bool on = i == moreSel, hov = i == moreOver;
                if (on || hov) { float pw = on ? 3f : 1.5f; using (var p = Draw.Hug(r, 9, pw)) using (var pen = new Pen(C.A(on ? C.Yellow : C.Soft, a), pw)) g.DrawPath(pen, p); }
                DrawQueueCover(g, it, r, a);
                Draw.CenterFit(g, fChip, it.G.Name, r.Width + 10, C.A(on ? C.Yellow : Color.White, a), new RectangleF(r.X - 5, r.Bottom + 8, r.Width + 10, fChip.LineH + 2));
                string meta = it.G.PlayersText() + (it.G.Minutes > 0 ? "  •  " + Game.Duration(it.G.Minutes) : "");
                Draw.CenterFit(g, fCaption2, meta, r.Width + 10, C.A(C.Muted, a), new RectangleF(r.X - 5, r.Bottom + 8 + fChip.LineH, r.Width + 10, fCaption2.LineH + 2));
                var shared = (it.G.Tags ?? new string[0]).FirstOrDefault();
                if (shared != null) Draw.CenterFit(g, fCaption2, ShortPack(it.P), r.Width + 10, C.A(C.Soft, a), new RectangleF(r.X - 5, r.Bottom + 8 + fChip.LineH + fCaption2.LineH, r.Width + 10, fCaption2.LineH + 2));
            }
            Draw.Center(g, fCaption2, sub, C.A(C.Muted, a), new RectangleF(box.X, box.Bottom - 62 - 12 - fCaption2.LineH, box.Width, fCaption2.LineH + 2));
            for (int i = 0; i < MoreLabels.Length; i++)
            {
                var r = MoreBtn(i); r.Y += dy; bool hov = moreBtnOver == "b" + i;
                bool primary = i == 0;
                var fill = primary ? C.Yellow : hov ? C.T(Color.FromArgb(82, 72, 120)) : C.T(Color.FromArgb(56, 48, 86));
                using (var p = Draw.RR(r, r.Height / 2)) using (var b = new SolidBrush(C.A(hov && primary ? C.T(Color.FromArgb(255, 226, 110)) : fill, a))) g.FillPath(b, p);
                Draw.Center(g, fBadge, MoreLabels[i], C.A(primary ? C.Ink : Color.White, a), r);
            }
            if (a < 1) FullFor(100);
        }
        void MorePress(int i)
        {
            if (moreSel < 0 || moreSel >= morePicks.Count) moreSel = 0;
            var it = morePicks.Count > 0 ? morePicks[moreSel] : null;
            if (i == 0 && it != null) { moreOpen = false; sel = it.PI; selGame = it.GI; PlayGame(it.P.Games[it.GI]); }
            else if (i == 1 && it != null) { if (QueuePos(it.FavKey) < 0) ToggleQueue(it.P, it.G); else ShowToast(it.G.Name + " is already queued"); }
            else { moreOpen = false; Sfx.Play("click"); }
            FullFor(300);
        }
        string MoreHit(PointF pt)
        {
            for (int i = 0; i < morePicks.Count; i++) if (Draw.Grow(MoreTile(i), 1.06f).Contains(pt)) return "t" + i;
            for (int i = 0; i < MoreLabels.Length; i++) if (MoreBtn(i).Contains(pt)) return "b" + i;
            return null;
        }
        bool MoreUp { get { return moreOpen && clock.Elapsed.TotalMilliseconds >= moreAt && !VoteVisible; } }
        bool MoreKey(Keys k)
        {
            if (!MoreUp) return false;
            switch (k & Keys.KeyCode)
            {
                case Keys.Escape: moreOpen = false; Sfx.Play("click"); break;
                case Keys.Enter: case Keys.Space: MorePress(0); break;
                case Keys.Q: MorePress(1); break;
                case Keys.Left: case Keys.Up: if (morePicks.Count > 0) { moreSel = (moreSel + morePicks.Count - 1) % morePicks.Count; Sfx.Play("hover"); } break;
                case Keys.Right: case Keys.Down: case Keys.Tab: if (morePicks.Count > 0) { moreSel = (moreSel + 1) % morePicks.Count; Sfx.Play("hover"); } break;
            }
            FullFor(200); return true;
        }
    }
}
