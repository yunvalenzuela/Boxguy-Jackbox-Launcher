// First run: the welcome pages and the tour.

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

namespace JackboxPartyLauncher
{
    partial class Launcher
    {
        // ---- first run: a short welcome (what was found, players, text size, the ways to play). Upgraders get "What's new".
        static readonly Game welcDummy = new Game("\u0001pack cover", ""); // stands in for a game, so the pack's own cover is drawn
        int welcPage = -1; double welcAt; int welcSel = 2; string welcOver; bool whatsNew; // welcPage: -1 closed
        static float welcH = 440; static readonly float[] welcHs = { 440, 440, 440 }; // each welcome page's fitted height (from the last frame drawn) // the welcome pages: 440; What's new: fitted to its list (set while drawing)
        static RectangleF WelcBox { get { return new RectangleF((W - 640) / 2f, Math.Max(14, (H - welcH) / 2f), 640, welcH); } }
        const int WelcPages = 3; // what was found, text size, ways to play (the player count is set each night at the top, so it is not asked here)
        // ---- the first-start tour: after the welcome pages, a spotlight moves over the launcher one part at a time, each
        // with a short note: the main screen, then Settings (the tour opens it on the Themes and Library tabs itself and
        // closes it again). Next / Back / Skip, or anywhere to go on; arrows, Enter and Esc on a keyboard; A, B and the
        // d-pad on a controller. Shown once (prefs.TourDone); everything else waits while it is up (see OverlayUp)
        sealed class TourStop { public string Title, Text; public Func<RectangleF> Target; public int Tab = -1; public bool Pack, Games; } // Tab: a Settings tab; Pack: a pack page; Games: the Games view; none: the main screen as it was
        int TourScreen(TourStop st) { return st.Pack ? 100 : st.Games ? 200 : st.Tab; } // which screen a stop is on
        List<TourStop> tourList = new List<TourStop>();
        int tourStep = -1; double tourAt, tourStartAt; RectangleF tourFrom; bool tourAfter;
        bool tourOpenedSettings; int tourTabBefore; // Settings as the tour found it, put back when it ends
        bool tourOpenedPack; int tourPackItem = -1; // the pack the tour opens to show a pack page (a tile with several games)
        bool tourSwitchedView; // the tour switched to the Games view to show it, and switches back after
        // a rectangle of the Settings panel (its own coordinates) where the main view sees it: the panel is drawn in a
        // layer that shrinks to fit at big text sizes (see EnterView)
        RectangleF SettingsToMain(RectangleF r)
        {
            if (layerSave != null) return r;
            var sv = EnterView(NeedSettings.Width, NeedSettings.Height, 0);
            if (sv == null) return r;
            float ls = scale, lx = offX, ly = offY;
            RestoreView(sv);
            return new RectangleF((lx + r.X * ls - offX) / scale, (ly + r.Y * ls - offY) / scale, r.Width * ls / scale, r.Height * ls / scale);
        }
        // the mouse as the main view sees it, whatever card's view it was worked out in (see TopLayer)
        PointF TourPt(PointF pt)
        {
            var main = layerSave; if (main == null) return pt;
            return new PointF((offX + pt.X * scale - main.OffX) / main.Scale, (offY + pt.Y * scale - main.OffY) / main.Scale);
        }
        // shows what a stop points at: its Settings tab (opening Settings if the tour has to), or the main screen
        void TourShow(TourStop st)
        {
            // a pack page: the tour opens one, and goes back to the grid when a stop is on another screen
            if (st.Pack) { if (!Detail && tourPackItem >= 0) { Open(tourPackItem, -1); tourOpenedPack = true; } }
            else if (tourOpenedPack && Detail) { Back(); tourOpenedPack = false; }
            // the Games view: the tour switches to it for its stop, and back to Packs for the rest
            if (st.Games) { if (!gamesView) { SetView(true); tourSwitchedView = true; } }
            else if (tourSwitchedView && gamesView) { SetView(false); tourSwitchedView = false; }
            if (st.Tab >= 0)
            {
                if (!settingsOpen) { tourTabBefore = settingsTab; OpenSettings(); tourOpenedSettings = true; }
                if (settingsTab != st.Tab) { settingsTab = st.Tab; panelSnapStale = true; settingsDirty = true; }
                setFocus = null;
            }
            else if (settingsOpen && tourOpenedSettings) { settingsTab = tourTabBefore; CloseSettings(); tourOpenedSettings = false; }
        }
        RectangleF tourNextR, tourBackR, tourSkipR; string tourHover;
        void StartTour()
        {
            if (Detail || settingsOpen) { prefs.TourDone = true; prefs.Save(); return; } // only over the main screen
            Func<RectangleF> firstTile = () => { if (visible.Count == 0) return RectangleF.Empty; var r = TileNow(visible[0]); r.Height += CapH - 4; return r; };
            // the pack page: the first installed pack on the grid with several games (Packs view); its list and PLAY
            tourPackItem = -1;
            foreach (int v in visible)
                if (v < items.Length && items[v].G == null && items[v].P.Installed && items[v].P.Games.Length > 1) { tourPackItem = v; break; }
            // the Games view: its first row (Good for tonight, when it is on) and the label over it
            Func<RectangleF> gamesRow = () =>
            {
                if (visible.Count == 0) return RectangleF.Empty;
                var first = TileNow(visible[0]); var u = first;
                foreach (int v in visible) { var r = TileNow(v); if (Math.Abs(r.Y - first.Y) < 4) u = RectangleF.Union(u, r); }
                u.Y -= 26; u.Height += 26 + CapH - 4;
                return u;
            };
            Func<RectangleF> packList = () =>
            {
                var rows = chipRects.Where(r => !r.IsEmpty).ToList();
                if (rows.Count == 0) return new RectangleF(RightX, 140 + DY, RightW, 200);
                var u = rows[0]; foreach (var r in rows) u = RectangleF.Union(u, r);
                u.Y -= 24; u.Height += 24; // and the GAMES IN THIS PACK line over it
                return u;
            };
            // Settings: the theme cards, the list of packs and games, and the form that adds one
            Func<RectangleF> themeGrid = () => SettingsToMain(ThemeArea); // the list and the big picture
            Func<RectangleF> libList = () => SettingsToMain(new RectangleF(LX - 4, ModalR.Y + 96, LW + 8, ListR.Bottom - (ModalR.Y + 96) + 4));
            Func<RectangleF> libForm = () => SettingsToMain(new RectangleF(RX - 4, ModalR.Y + 98, RWd + 8, FSteam.Bottom - (ModalR.Y + 98) + 4));
            var all = new List<TourStop> {
                new TourStop { Title = "Pick a pack", Text = "Click a pack to open it and see every game inside.", Target = firstTile },
                new TourStop { Title = "Every game in the pack", Text = "Pick any game here to read what it is about, who it fits and how long it takes.", Target = packList, Pack = true },
                new TourStop { Title = "Play it directly", Text = "PLAY starts the game you picked straight away, with no pack menu to click through. With none picked, the pack opens as usual.", Target = () => PlayR, Pack = true },
                new TourStop { Title = "Packs or games", Text = "Switch between whole packs and every game inside them.", Target = () => ViewR },
                new TourStop { Title = "Every game, organized", Text = "Games puts every game from every pack in one grid, sorted into groups, with picks for tonight on top. Click any of them, then PLAY starts it directly.", Target = gamesRow, Games = true },
                new TourStop { Title = "All, favorites, recent", Text = "Heart a game to make it a favorite. Recent shows what you played lately.", Target = () => FilterR },
                new TourStop { Title = "How many are playing?", Text = "Set the player count to see the games that fit.", Target = () => PlayersR },
                new TourStop { Title = "Surprise me", Text = "Stuck? It picks a game that fits for you.", Target = () => SurpriseR },
                new TourStop { Title = "Search", Text = "Start typing anywhere to find any pack or game.", Target = () => SearchR },
                new TourStop { Title = "Vote from phones", Text = "Everyone scans a code with their phone, suggests games and votes.", Target = () => PollR },
                new TourStop { Title = "Sound effects", Text = "Turn the launcher sounds on or off.", Target = () => SfxR },
                new TourStop { Title = "Edit any game", Text = "Right-click a tile, or press F2, to change its name, cover, categories or player count. On a controller, hold START.", Target = firstTile },
                new TourStop { Title = "Settings", Text = "Themes, launcher size, your library and play stats. Here is a look inside.", Target = () => GearR },
                new TourStop { Title = "Themes", Text = "Flip through them, or pick one from the strip, then put it on: its own look and sounds.", Target = themeGrid, Tab = 4 },
                new TourStop { Title = "Your library", Text = "Every pack and game the launcher knows. Click one to edit it. The X hides or removes it.", Target = libList, Tab = 0 },
                new TourStop { Title = "Add anything", Text = "Add a game the scanner missed: a name and its game file. CHECK fills in the rest from Steam.", Target = libForm, Tab = 0 },
                new TourStop { Title = "Controls", Text = "Every shortcut and controller button, any time. Or press F1.", Target = () => footR } };
            // stops on the main screen must point at something there right now; Settings stops always can
            tourList = all.Where(st => { if (st.Tab >= 0 || st.Games) return true; if (st.Pack) return tourPackItem >= 0; try { var r = st.Target(); return !r.IsEmpty && r.Width > 0; } catch { return false; } }).ToList();
            if (tourList.Count == 0) { prefs.TourDone = true; prefs.Save(); return; }
            tourStep = 0; tourOpenedSettings = false; tourOpenedPack = false; tourSwitchedView = false; TourShow(tourList[0]);
            tourStartAt = tourAt = clock.Elapsed.TotalMilliseconds; tourFrom = TourHole(0); tourHover = null;
            hoverTile = -1; infoItem = -1; infoPending = -1; overTool = null;
            Sfx.Play("swoosh"); FullFor(500); Invalidate();
        }
        RectangleF TourHole(int i)
        {
            RectangleF r = RectangleF.Empty;
            try { if (i >= 0 && i < tourList.Count) r = tourList[i].Target(); } catch { }
            if (r.IsEmpty) return new RectangleF(W / 2f, H / 2f, 0, 0);
            return new RectangleF(r.X - 8, r.Y - 8, r.Width + 16, r.Height + 16);
        }
        void TourGo(int to)
        {
            if (tourStep < 0) return;
            if (to < 0) return;
            if (to >= tourList.Count) { EndTour(); return; }
            float k = Draw.EaseInOut(Draw.Clamp01((float)((clock.Elapsed.TotalMilliseconds - tourAt) / 260)));
            tourFrom = Draw.Lerp(tourFrom, TourHole(tourStep), k); // from wherever the spotlight is right now
            bool sameScreen = TourScreen(tourList[to]) == TourScreen(tourList[tourStep]);
            tourStep = to; tourAt = clock.Elapsed.TotalMilliseconds;
            TourShow(tourList[to]);
            if (!sameScreen) tourFrom = TourHole(to); // another screen: the spotlight starts right there instead of sliding across
            Sfx.Play("hover"); FullFor(400); Invalidate();
        }
        void EndTour()
        {
            if (tourOpenedSettings && settingsOpen) { settingsTab = tourTabBefore; CloseSettings(); }
            if (tourOpenedPack && Detail) Back();
            if (tourSwitchedView && gamesView) SetView(false);
            tourOpenedSettings = false; tourOpenedPack = false; tourSwitchedView = false;
            tourStep = -1; tourHover = null; tourList = new List<TourStop>();
            prefs.TourDone = true; prefs.Save();
            Cursor = Cursors.Default; Sfx.Play("click"); FullFor(400); Invalidate();
        }
        void TourPress(string id)
        {
            if (id == "skip") EndTour();
            else if (id == "back") TourGo(tourStep - 1);
            else TourGo(tourStep + 1);
        }
        string TourHit(PointF pt)
        {
            if (tourNextR.Contains(pt)) return "next";
            if (!tourBackR.IsEmpty && tourBackR.Contains(pt)) return "back";
            if (tourSkipR.Contains(pt)) return "skip";
            return null;
        }
        void DrawTour(Gfx g, bool overSettings = false)
        {
            if (tourStep < 0 || tourStep >= tourList.Count) return;
            if (settingsAnim > 0f && !overSettings) return; // Settings is up: drawn after its panel instead (see PaintCore)
            double now = clock.Elapsed.TotalMilliseconds;
            float a = Draw.EaseOut(Draw.Clamp01((float)((now - tourStartAt) / 220)));
            float k = Draw.EaseInOut(Draw.Clamp01((float)((now - tourAt) / 260)));
            if (k < 1 || a < 1) FullFor(60);
            var hole = Draw.Lerp(tourFrom, TourHole(tourStep), k);
            // the dim around the spotlight: four bands, so the part pointed at stays exactly as it is
            using (var b = new SolidBrush(C.A(C.T(Color.FromArgb(10, 6, 22)), 0.66f * a)))
            {
                const float far = 4000;
                g.FillRectangle(b, -far, -far, W + 2 * far, hole.Y + far);
                g.FillRectangle(b, -far, hole.Bottom, W + 2 * far, H + far);
                g.FillRectangle(b, -far, hole.Y, hole.X + far, hole.Height);
                g.FillRectangle(b, hole.Right, hole.Y, W + far, hole.Height);
            }
            using (var path = Draw.RR(hole, Math.Min(14, hole.Height / 2)))
            using (var pen = new Pen(C.A(C.Yellow, a), 2.5f)) g.DrawPath(pen, path);
            // the note: under the spotlight when it fits, otherwise over it
            var st = tourList[tourStep];
            const float cw = 340, pad = 18;
            // the note wraps to as many lines as it needs (WrapTwo would cut a longer one short)
            var lines = new List<string>(); string cur = "";
            foreach (var word in st.Text.Split(' '))
            {
                string tryLine = cur.Length == 0 ? word : cur + " " + word;
                if (cur.Length > 0 && Draw.W(g, fCaption2, tryLine) > cw - 2 * pad) { lines.Add(cur); cur = word; } else cur = tryLine;
            }
            if (cur.Length > 0) lines.Add(cur);
            float ch = pad + fBadge.LineH + 4 + fChip.LineH + 2 + lines.Count * fCaption2.LineH + 14 + 30 + pad;
            float cx = Math.Max(16 - EX, Math.Min(W + EX - 16 - cw, hole.X + hole.Width / 2 - cw / 2)); // 16 from the window edges
            float cy = hole.Bottom + 12 + ch <= H - 8 ? hole.Bottom + 12 : Math.Max(8, hole.Y - 12 - ch);
            var card = new RectangleF(cx, cy, cw, ch);
            using (var path = Draw.RR(card, 18))
            {
                using (var b = CardBrush(path, a)) g.FillPath(b, path);
                using (var pen = new Pen(C.A(C.Yellow, a), 2f)) g.DrawPath(pen, path);
            }
            float y = card.Y + pad;
            Draw.Txt(g, fBadge, (tourStep + 1) + " OF " + tourList.Count, C.A(C.Yellow, a), card.X + pad, y); y += fBadge.LineH + 4;
            Draw.Txt(g, fChip, st.Title, C.A(Color.White, a), card.X + pad, y); y += fChip.LineH + 2;
            foreach (var l in lines) { Draw.Txt(g, fCaption2, l, C.A(C.Soft, a), card.X + pad, y); y += fCaption2.LineH; }
            // buttons: SKIP on the left, BACK and NEXT (DONE on the last stop) on the right
            float by = card.Bottom - pad - 30;
            bool last = tourStep == tourList.Count - 1;
            string nx = last ? "DONE" : "NEXT";
            float nw = Draw.W(g, fBadge, nx) + 36, bw = Draw.W(g, fBadge, "BACK") + 32;
            tourNextR = new RectangleF(card.Right - pad - nw, by, nw, 30);
            tourBackR = tourStep > 0 ? new RectangleF(tourNextR.X - 8 - bw, by, bw, 30) : RectangleF.Empty;
            float sw = Draw.W(g, fBadge, "SKIP TOUR") + 8;
            tourSkipR = last ? RectangleF.Empty : new RectangleF(card.X + pad - 4, by, sw, 30);
            using (var path = Draw.RR(tourNextR, 15))
            using (var b = new SolidBrush(C.A(tourHover == "next" ? C.Lerp(C.Yellow, Color.White, 0.25f) : C.Yellow, a))) g.FillPath(b, path);
            Draw.Center(g, fBadge, nx, C.A(C.Ink, a), tourNextR);
            if (!tourBackR.IsEmpty)
            {
                using (var path = Draw.RR(tourBackR, 15))
                using (var pen = new Pen(C.A(tourHover == "back" ? C.Yellow : C.Muted, a), 1.5f)) g.DrawPath(pen, path);
                Draw.Center(g, fBadge, "BACK", C.A(tourHover == "back" ? C.Yellow : Color.White, a), tourBackR);
            }
            if (!tourSkipR.IsEmpty) Draw.Center(g, fBadge, "SKIP TOUR", C.A(tourHover == "skip" ? C.Yellow : C.Muted, a), tourSkipR);
        }

        void MaybeWelcome()
        {
            string cur = MyVer.Major + "." + MyVer.Minor;
            // never seen the welcome (a first run, or coming from v1.1 or older): the welcome pages, then "What's new"
            // for anyone who used an older version; later updates show only "What's new"
            if (!prefs.WelcomeDone) { welcPage = 0; whatsNew = false; whatsNewAfter = !prefs.Fresh && prefs.SeenVersion != cur; tourAfter = !prefs.TourDone; }
            else if (prefs.SeenVersion != cur && !prefs.Fresh) { welcPage = 0; whatsNew = true; whatsNewAfter = false; }
            else { if (prefs.SeenVersion != cur || !prefs.WelcomeDone) { prefs.SeenVersion = cur; prefs.WelcomeDone = true; prefs.Save(); } return; }
            welcAt = clock.Elapsed.TotalMilliseconds; welcSel = 2; hoverTile = -1; infoItem = -1; infoPending = -1;
            Sfx.Play("swoosh"); FullFor(500);
        }
        // this version's own release: its title ("The Game Night & Themes Update") and highlights, split as "Name: what it does"
        KeyValuePair<string, string[][]>? ReleaseItemsForThisVersion()
        {
            var v = Ver(prefs.UpdateSeen);
            if (v == null || v != MyVer || string.IsNullOrEmpty(prefs.UpdateNotes)) return null;
            string title = prefs.UpdateTitle;
            if (title != null) { var tc = title.IndexOf(':'); if (tc > 0 && Ver(title.Substring(0, tc)) != null) title = title.Substring(tc + 1).Trim(); if (title.Length == 0 || Ver(title) != null) title = null; }
            var items = prefs.UpdateNotes.Split('\n').Take(7).Select(n => { int c = n.IndexOf(": "); if (!(c > 0 && c < 40)) return new[] { n, "" }; string d = n.Substring(c + 2); if (d.Length > 0) d = char.ToUpper(d[0]) + d.Substring(1); return new[] { n.Substring(0, c), d }; }).ToArray();
            return new KeyValuePair<string, string[][]>(title, items);
        }
        bool whatsNewAfter; // the welcome pages first, then "What's new" (people updating from v1.1 or older)
        void CloseWelcome()
        {
            if (whatsNewAfter && !whatsNew) { whatsNewAfter = false; whatsNew = true; welcPage = 0; welcSel = 0; welcAt = clock.Elapsed.TotalMilliseconds - 60; prefs.WelcomeDone = true; prefs.Save(); Sfx.Play("swoosh"); FullFor(400); return; }
            welcPage = -1; prefs.WelcomeDone = true; prefs.SeenVersion = MyVer.Major + "." + MyVer.Minor; prefs.Save();
            Sfx.Play("click"); FullFor(400);
            if (tourAfter) { tourAfter = false; StartTour(); } // the welcome pages are done: the tour of the main screen
        }
        string[] WelcButtons() { return whatsNew ? new[] { "GOT IT" } : welcPage == 0 ? new[] { "SKIP", "", "NEXT" } : welcPage == WelcPages - 1 ? new[] { "BACK", "", "LET'S PLAY" } : new[] { "BACK", "SKIP", "NEXT" }; }
        RectangleF WelcBtn(int i)
        {
            var l = WelcButtons(); var b = WelcBox;
            float[] ws = l.Select(x => x.Length == 0 ? 0 : Draw.W(null, fBadge, x) + 48).ToArray();
            var shown = Enumerable.Range(0, l.Length).Where(k => ws[k] > 0).ToList();
            float gap = 12, total = shown.Sum(k => ws[k]) + gap * (shown.Count - 1), x0 = b.X + (b.Width - total) / 2;
            foreach (var k in shown) { if (k == i) return new RectangleF(x0, b.Bottom - 62, ws[k], 40); x0 += ws[k] + gap; }
            return RectangleF.Empty;
        }
        void WelcPress(string id)
        {
            if (id == null) return;
            if (id.StartsWith("ts:")) { int si = id[3] - '0'; int want = TextSizeAt[si]; if (want != prefs.TextSize) { prefs.TextSize = want; prefs.Save(); ApplyZoom(); Sfx.Play("click"); } FullFor(400); return; }
            if (id == "folder") { ChooseGamesFolder(false); FullFor(400); return; }
            var l = WelcButtons(); int bi = id[0] == 'b' ? id[1] - '0' : -1; if (bi < 0 || bi >= l.Length) return;
            switch (l[bi])
            {
                case "NEXT": welcPage = Math.Min(WelcPages - 1, welcPage + 1); welcSel = 2; Sfx.Play("tick"); break;
                case "BACK": welcPage = Math.Max(0, welcPage - 1); welcSel = welcPage == 0 ? 2 : 2; Sfx.Play("tick"); break;
                default: CloseWelcome(); break;
            }
            welcAt = clock.Elapsed.TotalMilliseconds - 120; FullFor(400);
        }
        // the controls inside a page: player buttons, text size buttons, the folder button
        List<KeyValuePair<string, RectangleF>> WelcControls()
        {
            var l = new List<KeyValuePair<string, RectangleF>>(); var b = WelcBox;
            if (whatsNew) return l;
            if (welcPage == 0 && packs.Count(p => p.Installed) == 0) l.Add(new KeyValuePair<string, RectangleF>("folder", new RectangleF(b.X + (b.Width - 230) / 2, b.Y + 250, 230, 40)));
            if (welcPage == 1)
            {
                float w = 116, gap = 10, x0 = b.X + (b.Width - (w * 4 + gap * 3)) / 2;
                for (int i = 0; i < 4; i++) l.Add(new KeyValuePair<string, RectangleF>("ts:" + i, new RectangleF(x0 + i * (w + gap), WelcTsY, w, 44))); // right under the page's words
            }
            return l;
        }
        void DrawWelcome(Gfx g)
        {
            if (welcPage < 0) return;
            if (whatsNew) { var rn = ReleaseItemsForThisVersion(); int ni = rn.HasValue ? rn.Value.Value.Length : 7; welcH = Math.Min(H - 28, 104 + ni * (fChip.LineH + fCaption2.LineH + 8) + 86); }
            else welcH = welcHs[Math.Max(0, Math.Min(WelcPages - 1, welcPage))];
            float a = Draw.EaseOut(Draw.Clamp01((float)(clock.Elapsed.TotalMilliseconds - welcAt) / CardInMs));
            DrawDim(g, a);
            var box = WelcBox;
            using (var path = Draw.RR(box, 22))
            {
                using (var b = CardBrush(path, 1f)) g.FillPath(b, path);
                using (var pen = new Pen(C.Yellow, 2.5f)) g.DrawPath(pen, path);
            }
            Func<string, float, Color, TF, float> line = (t, y, c, f) =>
            {
                // up to two lines, wrapped; the big titles shrink to fit instead
                var ls = f == fDetailTitle ? new List<string> { t } : WrapTwo(g, f, t, box.Width - 80);
                foreach (var ln in ls) { Draw.CenterFit(g, f, ln, box.Width - 70, C.A(c, a), new RectangleF(box.X, y, box.Width, f.LineH + 4)); y += f.LineH + 2; }
                return y + 4;
            };
            if (whatsNew)
            {
                // from this version's release notes on GitHub when the launcher has them (the update check saved them);
                // otherwise the list built into this version
                var relN = ReleaseItemsForThisVersion();
                line("WHAT'S NEW IN v" + MyVer.Major + "." + MyVer.Minor, box.Y + 22, C.Yellow, fLabel);
                line(relN.HasValue && relN.Value.Key != null ? relN.Value.Key : ".NET 10 & Couch Update", box.Y + 46, Color.White, fDetailTitle);
                var items = relN.HasValue ? relN.Value.Value : new[] {
                    // the same seven highlights as the top of the v1.3.0 release notes on GitHub
                    new[] { "Now on .NET 10", "Faster and ready for the future. Needs the free .NET 10 Desktop Runtime." },
                    new[] { "Phone remote", "Scan a QR code and drive the launcher from your phone. Settings, General." },
                    new[] { "TV layout", "Controller hints and a slightly bigger full screen, on by itself with a controller." },
                    new[] { "Names and vetoes", "Phones join the vote with a name, and each can veto one game a round." },
                    new[] { "Who won?", "Tap the winners after a game. The recap crowns the champion of the night." },
                    new[] { "Playlists", "Ready-made and saved queues, one click from the queue card." },
                    new[] { "Discord Rich Presence", "Friends see your game night: what is next, and what you play." } };
                float y = box.Y + 104;
                foreach (var it in items)
                {
                    using (var b = new SolidBrush(C.A(C.Teal, a))) g.FillEllipse(b, box.X + 44, y + 6, 8, 8);
                    Draw.Txt(g, fChip, it[0], C.A(Color.White, a), box.X + 62, y);
                    Draw.Fit(g, fCaption2, it[1], C.A(C.Soft, a), box.X + 62, y + fChip.LineH, box.Width - 96);
                    y += fChip.LineH + fCaption2.LineH + 8;
                }
            }
            else
            {
                // page dots
                for (int i = 0; i < WelcPages; i++) using (var b = new SolidBrush(C.A(i == welcPage ? C.Yellow : C.T(Color.FromArgb(80, 70, 120)), a))) g.FillEllipse(b, box.X + box.Width / 2 - WelcPages * 9 + i * 18 + 4, box.Y + 22, 9, 9);
                float endY;
                if (welcPage == 0)
                {
                    int np = packs.Count(p => p.Installed), ng = packs.Where(p => p.Installed).Sum(p => p.Games.Length);
                    float y = line("Welcome to Boxguy Launcher", box.Y + 52, Color.White, fDetailTitle);
                    y = line("Your Jackbox games, all in one place.", y + 4, C.Soft, fSmall);
                    if (np > 0)
                    {
                        // the packs it found, as two rows of covers (the last spot says how many more when there are lots)
                        var all = packs.Where(p => p.Installed).ToList();
                        int per = 6, rowsN = all.Count > per ? 2 : 1, slots = per * rowsN;
                        float cw = 88, chh = cw * 215f / 460f, cg = 8;
                        for (int i = 0; i < Math.Min(all.Count, slots); i++)
                        {
                            int row = i / per, inRow = Math.Min(per, all.Count - row * per);
                            float cx = box.X + (box.Width - (inRow * cw + (inRow - 1) * cg)) / 2 + (i % per) * (cw + cg), cy = y + 16 + row * (chh + cg);
                            var cr = new RectangleF(cx, cy, cw, chh);
                            if (i == slots - 1 && all.Count > slots)
                            {
                                using (var p = Draw.RR(cr, 9)) using (var b2 = new SolidBrush(C.A(C.T(Color.FromArgb(70, 56, 112)), a))) g.FillPath(b2, p);
                                Draw.Center(g, fChip, "+" + (all.Count - slots + 1), C.A(Color.White, a), cr);
                            }
                            else DrawQueueCover(g, new Item { P = all[i], G = welcDummy, FavKey = "pack:" + CoverKey(all[i]) }, cr, a);
                        }
                        float ly = line(np + (np == 1 ? " pack" : " packs") + " with " + ng + (ng == 1 ? " game" : " games") + " found on this PC", y + 16 + rowsN * (chh + cg) + 12, C.Yellow, fChip);
                        endY = line("From your games folder, Steam and the Epic Games Store. More are added by themselves when you install them.", ly + 2, C.Muted, fCaption2);
                    }
                    else
                    {
                        line("No Jackbox games found yet.", y + 30, C.Pink, fChip);
                        line("Point to the folder that holds them, or add them later in Settings, Library.", y + 60, C.Muted, fCaption2);
                        endY = box.Y + 300;
                    }
                }
                else if (welcPage == 1)
                {
                    float y = line("How big should the launcher be?", box.Y + 52, Color.White, fDetailTitle);
                    line("Chonky is for the couch. Everything grows, and it changes as you pick.", y + 4, C.Soft, fSmall);
                    // a live preview: one game row as the pack page draws it, in the size picked right now
                    var ex = packs.Where(p => p.Installed && p.Games.Length > 0).Select(p => new Item { P = p, G = p.Games[0], FavKey = FavKey(p, p.Games[0]) }).FirstOrDefault(it => it.G.Tags != null && it.G.Tags.Length >= 2)
                             ?? packs.Where(p => p.Games.Length > 0).Select(p => new Item { P = p, G = p.Games[0], FavKey = FavKey(p, p.Games[0]) }).FirstOrDefault();
                    float py = WelcTsY + 44 + 20;
                    if (ex != null)
                    {
                        float rh = (float)Math.Ceiling(6 + fChip.LineH + fChipDesc.LineH + 2 + 17 + 6), rw = 470;
                        var rr = new RectangleF(box.X + (box.Width - rw) / 2, py, rw, rh);
                        using (var p = Draw.RR(rr, 12)) using (var b2 = new SolidBrush(C.A(C.Panel, a))) g.FillPath(b2, p);
                        float thH = rh - 12, thW = thH * 1.6f;
                        DrawQueueCover(g, ex, new RectangleF(rr.X + 6, rr.Y + 6, thW, thH), a);
                        float tx = rr.X + 6 + thW + 12, tmax = rr.Right - 12 - tx;
                        string meta = ex.G.PlayersText() + (ex.G.Minutes > 0 ? "  \u2022  " + Game.Duration(ex.G.Minutes) : "");
                        float mw = Draw.W(g, fCaption2, meta);
                        Draw.Fit(g, fChip, ex.G.Name, C.A(Color.White, a), tx, rr.Y + 6, tmax - mw - 10);
                        Draw.Right(g, fCaption2, meta, C.A(C.Muted, a), rr.Right - 12, rr.Y + 6 + (fChip.LineH - fCaption2.LineH) / 2);
                        Draw.Fit(g, fChipDesc, ex.G.Desc ?? "", C.A(C.Soft, a), tx, rr.Y + 6 + fChip.LineH, tmax);
                        float px = tx;
                        foreach (var tg in (ex.G.Tags ?? new string[0]).Take(3))
                        {
                            string lbl = tg.ToUpperInvariant(); float pw = Draw.W(g, fBadge, lbl) + 14;
                            if (px + pw > rr.Right - 12) break;
                            var pr = new RectangleF(px, rr.Y + 6 + fChip.LineH + fChipDesc.LineH + 2, pw, 17); var pc = GenreColor(tg);
                            using (var pp = Draw.RR(pr, 8.5f)) using (var pb = new SolidBrush(C.A(pc, a))) g.FillPath(pb, pp);
                            Draw.Center(g, fBadge, lbl, C.A(OnColor(pc), a), new RectangleF(pr.X, pr.Y + 0.5f, pr.Width, pr.Height));
                            px = pr.Right + 5;
                        }
                        py = rr.Bottom;
                    }
                    endY = line("Everything grows together, so fewer tiles fit in a row.", py + 10, C.Muted, fCaption2) + fCaption2.LineH + 10;
                }
                else
                {
                    float y = line("Ways to play tonight", box.Y + 52, Color.White, fDetailTitle);
                    var tips = new[] {
                        new[] { "Surprise me", "The launcher picks a game that fits. Ctrl + R, or Y." },
                        new[] { "Vote from phones", "Everyone scans a code, votes and suggests games. The phone button at the top, Ctrl + P, or hold Y." },
                        new[] { "Queue games", "Line up the night; the next one is offered after each game. Ctrl + Q, or hold X." },
                        new[] { "All controls", "F1, or hold the view button on a controller." } };
                    y += 10;
                    float ix = box.X + 56, tx = ix + 52, tmax = box.Right - 50 - tx;
                    for (int ti = 0; ti < tips.Length; ti++)
                    {
                        var dl = WrapTwo(g, fCaption2, tips[ti][1], tmax);
                        float bh = fChip.LineH + fCaption2.LineH * dl.Count, ic = 40, icy = y + (bh - ic) / 2;
                        WelcTipIcon(g, ti, new RectangleF(ix, icy, ic, ic), a);
                        Draw.Txt(g, fChip, tips[ti][0], C.A(Color.White, a), tx, y);
                        for (int di = 0; di < dl.Count; di++) Draw.Txt(g, fCaption2, dl[di], C.A(C.Soft, a), tx, y + fChip.LineH + di * fCaption2.LineH);
                        y += Math.Max(bh, ic) + 12;
                    }
                    endY = y;
                }
                welcHs[welcPage] = Math.Min(H - 28, endY - box.Y + 18 + 62 + (welcPage == 1 ? 6 : 0));
                foreach (var kv in WelcControls())
                {
                    var r = kv.Value; bool hov = welcOver == kv.Key;
                    if (kv.Key.StartsWith("ts:"))
                    {
                        bool on = prefs.TextSize == TextSizeAt[kv.Key[3] - '0'];
                        string[] tsz = { "TINY", "NORMAL", "BIG", "CHONKY" };
                        using (var p = Draw.RR(r, r.Height / 2)) using (var b = new SolidBrush(C.A(on ? C.Yellow : hov ? C.T(Color.FromArgb(82, 72, 120)) : C.T(Color.FromArgb(56, 48, 86)), a))) g.FillPath(b, p);
                        Draw.Center(g, fBadge, tsz[kv.Key[3] - '0'], C.A(on ? C.Ink : Color.White, a), r);
                    }
                    else if (kv.Key == "folder")
                    {
                        using (var p = Draw.RR(r, r.Height / 2)) using (var b = new SolidBrush(C.A(hov ? Color.White : C.Yellow, a))) g.FillPath(b, p);
                        Draw.Center(g, fBadge, "CHOOSE GAMES FOLDER", C.A(C.Ink, a), r);
                    }
                    else
                    {
                        using (var b = new SolidBrush(C.A(hov ? C.Yellow : C.T(Color.FromArgb(56, 48, 86)), a))) g.FillEllipse(b, r);
                        using (var pen = new Pen(C.A(hov ? C.Ink : Color.White, a), 3f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                        {
                            float cx = r.X + r.Width / 2, cy = r.Y + r.Height / 2;
                            g.DrawLine(pen, cx - 9, cy, cx + 9, cy); if (kv.Key == "pl+") g.DrawLine(pen, cx, cy - 9, cx, cy + 9);
                        }
                    }
                }
            }
            var l = WelcButtons();
            for (int i = 0; i < l.Length; i++)
            {
                if (l[i].Length == 0) continue;
                var r = WelcBtn(i); bool on = i == welcSel || l.Length == 1, hov = welcOver == "b" + i;
                using (var p = Draw.RR(r, r.Height / 2)) using (var b = new SolidBrush(C.A(on ? C.Yellow : hov ? C.T(Color.FromArgb(82, 72, 120)) : C.T(Color.FromArgb(56, 48, 86)), a))) g.FillPath(b, p);
                Draw.Center(g, fBadge, l[i], C.A(on ? C.Ink : Color.White, a), r);
            }
            if (!whatsNew && welcPage == 1)
                Draw.Center(g, fCaption2, padNav ? "Left / Right to change, A for next" : "Left / Right arrows change it, Enter for next", C.A(C.Muted, a), new RectangleF(box.X, box.Bottom - 70 - fCaption2.LineH, box.Width, fCaption2.LineH + 2));
            if (a < 1) FullFor(100);
        }
        string WelcHit(PointF pt)
        {
            foreach (var kv in WelcControls()) if (kv.Value.Contains(pt)) return kv.Key;
            var l = WelcButtons(); for (int i = 0; i < l.Length; i++) if (l[i].Length > 0 && WelcBtn(i).Contains(pt)) return "b" + i;
            return null;
        }
        bool WelcKey(Keys k)
        {
            if (welcPage < 0) return false;
            var l = WelcButtons();
            switch (k & Keys.KeyCode)
            {
                case Keys.Escape: CloseWelcome(); break;
                case Keys.Enter: case Keys.Space: WelcPress("b" + (l.Length == 1 ? 0 : welcSel)); break;
                case Keys.Left: case Keys.Right:
                    {
                        int d = (k & Keys.KeyCode) == Keys.Left ? -1 : 1;
                        if (!whatsNew && welcPage == 1) { int si = Array.IndexOf(TextSizeAt, prefs.TextSize); si = Math.Max(0, Math.Min(3, si + d)); WelcPress("ts:" + si); }
                        else { var idx = Enumerable.Range(0, l.Length).Where(i => l[i].Length > 0).ToList(); int at = Math.Max(0, idx.IndexOf(welcSel)); at = Math.Max(0, Math.Min(idx.Count - 1, at + d)); welcSel = idx[at]; Sfx.Play("hover"); }
                        break;
                    }
                case Keys.Tab: { var idx = Enumerable.Range(0, l.Length).Where(i => l[i].Length > 0).ToList(); int at = Math.Max(0, idx.IndexOf(welcSel)); welcSel = idx[(at + 1) % idx.Count]; Sfx.Play("hover"); break; }
            }
            FullFor(200); return true;
        }

        // the ways-to-play icons: the dice, the phone, the queue list, the controls
        float WelcTsY { get { return WelcBox.Y + 52 + fDetailTitle.LineH + 6 + fSmall.LineH + 26; } }
        void WelcTipIcon(Gfx g, int k, RectangleF r, float a)
        {
            var col = k == 0 ? C.Pink : k == 1 ? C.Yellow : k == 2 ? C.Teal : C.T(Color.FromArgb(124, 92, 230));
            if (k == 0) using (var p = Draw.RR(r, 11)) using (var b = new SolidBrush(C.A(col, a))) g.FillPath(b, p);
            else using (var b = new SolidBrush(C.A(col, a))) g.FillEllipse(b, r);
            float cx = r.X + r.Width / 2, cy = r.Y + r.Height / 2; var ink = k == 0 || k == 3 ? Color.White : C.Ink;
            if (k == 0)
            {
                var st = g.Save(); g.TranslateTransform(cx, cy); g.RotateTransform(-12);
                using (var dp = Draw.RR(new RectangleF(-10, -10, 20, 20), 5)) using (var db = new SolidBrush(C.A(Color.White, a))) g.FillPath(db, dp);
                using (var pb = new SolidBrush(C.A(col, a))) foreach (var pt in new[] { new PointF(-5, -5), new PointF(0, 0), new PointF(5, 5) }) g.FillEllipse(pb, pt.X - 2.1f, pt.Y - 2.1f, 4.2f, 4.2f);
                g.Restore(st);
            }
            else if (k == 1)
            {
                using (var p = Draw.RR(new RectangleF(cx - 7, cy - 11, 14, 22), 3)) using (var pen = new Pen(C.A(ink, a), 2f)) g.DrawPath(pen, p);
                using (var pen = new Pen(C.A(ink, a), 2.2f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                    g.DrawLines(pen, new[] { new PointF(cx - 3.5f, cy - 1), new PointF(cx - 1, cy + 1.8f), new PointF(cx + 3.8f, cy - 3.5f) });
            }
            else if (k == 2)
            {
                using (var pen = new Pen(C.A(ink, a), 2.2f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                {
                    g.DrawLine(pen, cx - 9, cy - 6, cx + 3, cy - 6); g.DrawLine(pen, cx - 9, cy, cx + 3, cy); g.DrawLine(pen, cx - 9, cy + 6, cx - 2, cy + 6);
                    g.DrawLine(pen, cx + 6, cy + 2, cx + 6, cy + 10); g.DrawLine(pen, cx + 2, cy + 6, cx + 10, cy + 6);
                }
            }
            else Draw.Center(g, fChip, "?", C.A(ink, a), r);
        }
    }
}
