// Layers (cards drawn in their own view), focus, and the pack page with a controller.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace JackboxPartyLauncher
{
    partial class Launcher
    {
        // ---- layers: a screen with a fixed shape (a card, Settings) is drawn and clicked in a view zoomed only as far as
        // it still fits. The view is swapped while that screen draws or handles the mouse, so its own code is unchanged:
        // it simply sees a larger H and EX (more room) and a smaller scale.
        sealed class ViewSave { public float Scale, OffX, OffY, Ex, DScale; public int H; }
        ViewSave layerSave; // the real (main) view while a layer is in use
        sealed class LayerScope : IDisposable
        {
            readonly Launcher l; readonly ViewSave s;
            public LayerScope(Launcher l, ViewSave s) { this.l = l; this.s = s; }
            public void Dispose() { if (s != null) l.RestoreView(s); }
        }
        ViewSave SaveView() { return new ViewSave { Scale = scale, OffX = offX, OffY = offY, Ex = EX, H = H, DScale = Draw.Scale }; }
        void RestoreView(ViewSave v) { scale = v.Scale; offX = v.OffX; offY = v.OffY; EX = v.Ex; H = v.H; Draw.Scale = v.DScale; layerSave = null; }
        // how much a screen needing needW x needH must shrink to fit the current view (1: not at all)
        float LayerFit(float needW, float needH, float top)
        {
            float wv = W + 2 * EX;
            return Math.Min(1f, Math.Min(wv / needW, (H - top) / Math.Max(1f, needH - top)));
        }
        // top: the part above it that stays as it is (the pack page sits under the header)
        static readonly IDisposable NoLayer = new LayerScope(null, null); // nothing to swap: shared, so no garbage per frame
        IDisposable UseLayer(float needW, float needH, float top = 0)
        {
            var sv = EnterView(needW, needH, top);
            return sv == null ? NoLayer : new LayerScope(this, sv);
        }
        // swaps to the layer's view when it has to shrink; returns the main view to restore, or null (nothing changed)
        ViewSave EnterView(float needW, float needH, float top)
        {
            if (layerSave != null) return null; // already inside one
            float f = LayerFit(needW, needH, top);
            if (f >= 0.999f) return null;
            var sv = SaveView();
            float wv = W + 2 * sv.Ex;
            float exv = (wv / f - W) / 2;
            offX = sv.OffX + sv.Scale * (exv * f - sv.Ex);
            offY = sv.OffY + sv.Scale * top * (1 - f);
            scale = sv.Scale * f;
            EX = exv;
            H = (int)Math.Floor(top + (sv.H - top) / f);
            layerSave = sv;
            Draw.Scale = scale;
            return sv;
        }
        // drawing one layer: Enter, draw, then Leave in a finally (only a layer that shrinks swaps the view and its transform)
        ViewSave EnterLayer(Gfx g, SizeF need) { var sv = EnterView(need.Width, need.Height, 0); if (sv != null) ApplyView(g); return sv; }
        void LeaveLayer(Gfx g, ViewSave sv) { if (sv == null) return; RestoreView(sv); ApplyView(g); }
        // runs something in the main view while a layer is in use (layout of the grid behind a card or Settings)
        void InMain(Action a)
        {
            var main = layerSave; if (main == null) { a(); return; }
            var cur = SaveView();
            scale = main.Scale; offX = main.OffX; offY = main.OffY; EX = main.Ex; H = main.H; Draw.Scale = main.DScale; layerSave = null;
            try { a(); }
            finally { scale = cur.Scale; offX = cur.OffX; offY = cur.OffY; EX = cur.Ex; H = cur.H; Draw.Scale = cur.DScale; layerSave = main; }
        }
        // header and window buttons, placed in the main view, as the current layer sees them
        RectangleF FromMain(RectangleF r)
        {
            var main = layerSave; if (main == null) return r;
            float sx = main.OffX + r.X * main.Scale, sy = main.OffY + r.Y * main.Scale;
            return new RectangleF((sx - offX) / scale, (sy - offY) / scale, r.Width * main.Scale / scale, r.Height * main.Scale / scale);
        }
        RectangleF RMain(RectangleF r0) { if (layerSave == null) return R(r0); r0.X += layerSave.Ex; return FromMain(r0); }
        RectangleF ExtMain(RectangleF r0) { if (layerSave == null) return Ext(r0); r0.X += layerSave.OffX / layerSave.Scale; return FromMain(r0); }
        // a rectangle of the main view (window buttons, header buttons) where the current layer sees it
        RectangleF MainRect(Func<RectangleF> get)
        {
            if (layerSave == null) return get();
            var cur = SaveView(); var main = layerSave;
            scale = main.Scale; offX = main.OffX; offY = main.OffY; EX = main.Ex; H = main.H; layerSave = null;
            RectangleF r;
            try { r = get(); }
            finally { scale = cur.Scale; offX = cur.OffX; offY = cur.OffY; EX = cur.Ex; H = cur.H; layerSave = main; }
            float sx = main.OffX + r.X * main.Scale, sy = main.OffY + r.Y * main.Scale;
            return new RectangleF((sx - offX) / scale, (sy - offY) / scale, r.Width * main.Scale / scale, r.Height * main.Scale / scale);
        }

        void RelayoutWidth()
        {
            if (layerSave != null) { InMain(RelayoutWidth); return; } // asked from a card or Settings: laid out in the main view
            PickCols();
            curW = tgtW;
            UpdateFilter();
            for (int i = 0; i < items.Length; i++) { int sl = SlotOf(i); if (sl >= 0) { var r = SlotRect(sl); px[i] = r.X; py[i] = r.Y; } } // settle straight into the new places
        }

        void SetFullscreen(bool on)
        {
            if (layerSave != null) { BeginInvoke((Action)(() => SetFullscreen(on))); return; } // run outside TopLayer so the new view is not overwritten on return
            if (on == fullscreen || closing) return;
            fullscreen = on;
            prefs.Fullscreen = on; prefs.Save();
            if (on)
            {
                restoreBounds = Bounds;
                var scr = Screen.FromControl(this).Bounds;
                sizingSelf = true; Bounds = scr; sizingSelf = false;
                FitView(scr.Width, scr.Height);
            }
            else
            {
                var scr = Screen.FromControl(this).WorkingArea;
                var size = restoreBounds.Width > 0 ? restoreBounds.Size : new Size((int)(W * baseScale), (int)(640 * baseScale));
                var loc = restoreBounds.Width > 0 ? restoreBounds.Location : new Point(scr.X + (scr.Width - size.Width) / 2, scr.Y + (scr.Height - size.Height) / 2);
                sizingSelf = true; Bounds = new Rectangle(loc, size); sizingSelf = false;
                if (winGrowFor != prefs.TextSize) { try { FitWindowToTextSize(); } catch (Exception ex) { Paths.Log(ex, "fit window"); } } // the text size changed in full screen
                FitView(ClientSize.Width, ClientSize.Height);
            }
            heavyAt = clock.Elapsed.TotalMilliseconds;
            iconRects = null; toolCacheKey = null;
            if (settingsOpen) { DropSnapshot(); settingsDirty = true; panelSnapStale = true; }
            RescaleCaches();
            RelayoutWidth();
            fittedSize = ClientSize;
            if (shownAt >= 0 && !Detail) WarmTiles(250); // no stutter of tiles being remade during the first frames at the new size
            FullFor(800);
            Sfx.Play("swoosh");
            Paths.Trace("fullscreen " + (on ? "on, scale " + scale.ToString("0.00") : "off"));
            Invalidate();
        }

        // everything drawn ahead of time at the old size is redrawn at the new one
        void RescaleCaches() { RescaleCaches(true); }
        void RescaleCaches(bool tiles)
        {
            if (toolCache != null) { toolCache.Dispose(); toolCache = null; }
            iconRects = null;
            Draw.Scale = scale;
            Draw.ClearTextCache();
            if (tiles) DropTileImages();
            DropLayers();
            if (glowPurple != null) { glowPurple.Dispose(); glowPurple = null; }
            if (glowStage != null) { glowStage.Dispose(); glowStage = null; }
            if (glowPink != null) { glowPink.Dispose(); glowPink = null; }
            if (glowCloud != null) { glowCloud.Dispose(); glowCloud = null; }
            // (the Themes page pictures are not dropped here: they belong to their own themes, not the one in use, and
            // notice a new size themselves; dropping them made the side cards blink when a theme was put on)
            if (xpWall != null) { xpWall.Dispose(); xpWall = null; }
            ClearHeroWalls();
            if (shadowSprite != null) { shadowSprite.Dispose(); shadowSprite = null; }
            if (previewRounded != null) { previewRounded.Dispose(); previewRounded = null; }
            LayoutTextBoxes();
        }

        static bool InCircle(RectangleF c, PointF pt)
        {
            float dx = pt.X - (c.X + c.Width / 2), dy = pt.Y - (c.Y + c.Height / 2), rr = c.Width / 2;
            return dx * dx + dy * dy <= rr * rr;
        }

        // the mouse is worked out in the view of the card on top (see UseLayer)
        protected override void OnMouseWheel(MouseEventArgs e) { idleCalm = false; MouseUsed(); using (TopLayer()) MouseWheelCore(e); }
        // the mouse or keyboard took over from a controller: its button hints give way to the keyboard and mouse ones
        // (the TV layout itself follows its own rule: on after a controller, off after a click or a key)
        void MouseUsed()
        {
            if (!padNav) return;
            padNav = false; uiFocus = null; detailFocus = null; HideMouse(false); FullFor(200); Invalidate();
        }
        void MouseWheelCore(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            if (helpOpen || tourStep >= 0) return; // nothing scrolls behind the controls page or the tour
            if (quitAsk) return; // no scrolling behind the exit box
            if (settingsOpen)
            {
                if (ListR.Contains(Unscale(e.Location))) { listScroll -= e.Delta * 0.5f; settingsDirty = true; }
                // the Themes page: the wheel flips through the themes (a notch at a time, touchpads add up)
                if (settingsTab == 4 && ThemeArea.Contains(Unscale(e.Location)))
                {
                    themeWheel += e.Delta;
                    while (themeWheel >= 120) { themeWheel -= 120; FlipTheme(-1); }
                    while (themeWheel <= -120) { themeWheel += 120; FlipTheme(1); }
                }
                return;
            }
            FullFor();
            if (Detail)
            {
                if (gameListMax > 0 && gameListR.Contains(Unscale(e.Location))) { gameListTarget = Math.Max(0, Math.Min(gameListMax, gameListTarget - e.Delta * 0.5f)); FullFor(400); }
                return;
            }
            var wp = Unscale(e.Location);
            if (PlayersR.Contains(wp)) { SetPlayers(players + (e.Delta > 0 ? 1 : -1)); return; }
            if ((ModifierKeys & Keys.Control) != 0) { ResizeTiles(e.Delta > 0 ? 1 : -1); return; } // Ctrl + wheel: tile size
            scrollTarget = Math.Max(0, Math.Min(MaxScroll(), scrollTarget - e.Delta * 0.6f));
        }

        int TileAt(PointF pt)
        {
            if (pt.Y < GridClipTop || pt.Y > GridBottom + 4) return -1;
            foreach (int i in visible)
            {
                if (tileVis[i] < 0.5f) continue;
                var r = TileNow(i); r.Height += CapH - 4;
                if (r.Contains(pt)) return i;
            }
            return -1;
        }

        // which toolbar control is under the pointer
        string ToolAt(PointF pt)
        {
            if (Detail || t > 0.05f) return null;
            if (ViewR.Contains(pt)) return pt.X < ViewR.X + ViewR.Width / 2 ? "view0" : "view1";
            if (FilterR.Contains(pt)) return "f" + Math.Min(2, (int)((pt.X - FilterR.X) / (FilterR.Width / 3)));
            if (InCircle(Draw.Grow(MinusR, 1.25f), pt)) return "minus";
            if (InCircle(Draw.Grow(PlusR, 1.25f), pt)) return "plus";
            if (SurpriseR.Contains(pt)) return "surprise";
            if (gamesView)
            {
                for (int i = 0; i < GameInfo.BaseTags.Length; i++) if (TagIconR(i).Contains(pt)) return "t:" + GameInfo.BaseTags[i];
                if (CatR.Contains(pt)) return "cat";
                if (catSel.Count >= 2 && MatchR.Contains(pt)) return pt.X < MatchR.X + MatchR.Width / 2 ? "any" : "all";
            }
            return null;
        }

        void ToolClick(string id)
        {
            if (id != "minus" && id != "plus" && id != "surprise") Sfx.Play("click");
            if (spinning && id != "surprise") StopSpin();
            switch (id)
            {
                case "view0": SetView(false); break;
                case "view1": SetView(true); break;
                case "f0": case "f1": case "f2": SetFilter(id[1] - '0'); break;
                case "minus": SetPlayers(players - 1); break;
                case "plus": SetPlayers(players + 1); break;
                case "surprise": if (!spinning) Surprise(); break;
                case "cat": catOpen = !catOpen; break;
                case "any": case "all": ToggleCat(id == "all" ? "\u0000all" : "\u0000any"); break;
                default: if (id.StartsWith("t:")) ToggleCat(id.Substring(2)); break;
            }
            if (id != "cat") catOpen = false;
        }

        void SetView(bool games)
        {
            if (games == gamesView) return;
            gamesView = games;
            heavyAt = clock.Elapsed.TotalMilliseconds;
            prefs.GamesView = games; prefs.Save();
            if (uiFocus != null && (uiFocus.StartsWith("t:") || uiFocus == "cat" || uiFocus == "any" || uiFocus == "all")) uiFocus = games ? "view1" : "view0";
            Sfx.Play("swoosh");
            scroll = scrollTarget = 0;
            heroItem = -1;
            introBase = clock.Elapsed.TotalMilliseconds - 60; introStep = games ? 22 : 40;
            RebuildItems(false);
        }

        void SetSort(int m)
        {
            if (filter == 2) SetFilter(0); // RECENT has its own order; picking a sort means players want that order
            if (m == sortMode) return;
            sortMode = m; prefs.Sort = m; prefs.Save();
            scroll = scrollTarget = 0;
            introBase = clock.Elapsed.TotalMilliseconds - 60; introStep = 18;
            UpdateFilter();
            for (int i = 0; i < items.Length; i++) if (match[i]) { var r = SlotRect(SlotOf(i)); px[i] = r.X; py[i] = r.Y; }
        }

        void SetFilter(int f)
        {
            if (f == filter) return;
            filter = f; prefs.Filter = f; prefs.Save();
            scrollTarget = 0;
            UpdateFilter();
        }

        // changes that come in quick runs (volume drags, stepping the player count) are written once, 0.6 s after the last
        double saveDue;
        void SaveSoon() { saveDue = clock.Elapsed.TotalMilliseconds + 600; }
        void SetPlayers(int n)
        {
            n = Math.Max(0, Math.Min(16, n));
            if (n == players) return;
            players = n; prefs.Players = n; SaveSoon(); // the stick and the buttons step quickly: saved once it settles
            Sfx.Play("p" + n);
            UpdateFilter();
        }

        bool Detail { get { return tTarget > 0.5f; } }

        // the mouse is worked out in the view of the card on top (see UseLayer)
        void ClearHoverBehind()
        {
            if (hoverTile >= 0 || overTool != null || footHover || infoItem >= 0 || infoPending >= 0) { hoverTile = -1; overTool = null; footHover = false; infoItem = -1; infoPending = -1; FullFor(200); Invalidate(); }
        }
        protected override void OnMouseMove(MouseEventArgs e) { idleCalm = false; using (TopLayer()) MouseMoveCore(e); }
        void MouseMoveCore(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            var pt = Unscale(e.Location);
            if (tourStep >= 0)
            {
                // the tour covers the screen: only its buttons react
                string th = TourHit(TourPt(pt)); if (th != tourHover) { tourHover = th; FullFor(150); Invalidate(); }
                Cursor = th != null ? Cursors.Hand : Cursors.Default;
                if (hoverTile >= 0 || overTool != null || footHover) { hoverTile = -1; overTool = null; footHover = false; infoItem = -1; infoPending = -1; FullFor(200); }
                overGear = overSfx = overPoll = overMusic = overSearch = overPlay = overBack = false;
                return;
            }
            if (settingsOpen && settingsTab == 1)
            {
                bool gi = GamesInfoR.Contains(pt) || (gamesInfoHover && Draw.Grow(GamesInfoR, 1.6f).Contains(pt));
                if (gi != gamesInfoHover) { gamesInfoHover = gi; settingsDirty = true; panelSnapStale = true; Invalidate(); }
            }
            else gamesInfoHover = false;
            {   // Phone remote row: pointing at it shows the QR code to scan
                bool rq = settingsOpen && settingsTab == 1 && prefs.PhoneRemote && RemoteNote() != null && CardCtl(3, 7).Contains(pt);
                if (rq != remoteQrHover) { remoteQrHover = rq; settingsDirty = true; panelSnapStale = true; FullFor(200); Invalidate(); }
            }
            if (settingsOpen && sliderDrag != null) { if ((MouseButtons & MouseButtons.Left) != 0) { SetSlider(sliderDrag, pt.X); settingsDirty = true; } else sliderDrag = null; }
            overClose = CloseR.Contains(pt);
            overMin = MinR.Contains(pt);
            overFull = FullR.Contains(pt);
            overMusic = HasMusic && InCircle(MusicR, pt);
            overSearch = SearchR.Contains(pt);
            overGear = InCircle(GearR, pt);
            overSfx = InCircle(SfxR, pt) && !settingsOpen;
            overPoll = InCircle(PollR, pt) && !settingsOpen;
            if (welcPage >= 0 || recapOpen)
            {
                overGear = overSfx = overPoll = overMusic = overSearch = overFull = overPlay = overBack = false; hoverTile = -1; overTool = null; footHover = false;
                var up = Unscale(e.Location);
                if (welcPage >= 0) { var h = WelcHit(up); if (h != welcOver) { welcOver = h; if (h != null && h[0] == 'b') { welcSel = h[1] - '0'; Sfx.Play("hover"); } FullFor(150); } Cursor = h != null ? Cursors.Hand : Cursors.Default; }
                else { int o = -1; var rl = RecapLabels(); for (int i = 0; i < rl.Length; i++) if (RecapBtn(i).Contains(up)) o = i; if (o != recapOver) { recapOver = o; if (o >= 0) { recapSel = o; Sfx.Play("hover"); } FullFor(150); } Cursor = o >= 0 ? Cursors.Hand : Cursors.Default; }
                return;
            }
            if (MoreUp)
            {
                overGear = overSfx = overPoll = overMusic = overSearch = overFull = overPlay = overBack = false; hoverTile = -1; overTool = null; footHover = false;
                var h = MoreHit(Unscale(e.Location)); int to = h != null && h[0] == 't' ? h[1] - '0' : -1; string bo = h != null && h[0] == 'b' ? h : null;
                if (to != moreOver || bo != moreBtnOver) { moreOver = to; moreBtnOver = bo; if (to >= 0) moreSel = to; if (h != null) Sfx.Play("hover"); FullFor(150); }
                Cursor = h != null ? Cursors.Hand : Cursors.Default; return;
            }
            if (updOpen)
            {
                overGear = overSfx = overPoll = overMusic = overSearch = overFull = overPlay = overBack = false; hoverTile = -1; overTool = null; footHover = false;
                var up = Unscale(e.Location); int o = -1; var ul = UpdLabels();
                if (updState == 0 || updState == 3) for (int i = 0; i < ul.Length; i++) if (UpdBtn(i).Contains(up)) o = i;
                if (o != updOver) { updOver = o; if (o >= 0) { updSel = o; Sfx.Play("hover"); } FullFor(150); }
                Cursor = o >= 0 ? Cursors.Hand : Cursors.Default; return;
            }
            if ((NextUp) || queueOpen)
            {
                overGear = overSfx = overPoll = overMusic = overSearch = overFull = overPlay = overBack = false; hoverTile = -1; overTool = null; footHover = false;
                var up = Unscale(e.Location);
                if (nextOpen) { int o = -1; for (int i = 0; i < 3; i++) if (NextBtn(i).Contains(up)) o = i; if (o != nextOver) { nextOver = o; if (o >= 0) { nextSel = o; Sfx.Play("hover"); } FullFor(150); } Cursor = o >= 0 ? Cursors.Hand : Cursors.Default; }
                else { var h = QueueHit(up); if (h != queueOver) { queueOver = h; if (h != null && h[0] == 'b') { queueSel = h[1] - '0'; Sfx.Play("hover"); } FullFor(150); } Cursor = h != null ? Cursors.Hand : Cursors.Default; }
                return;
            }
            { bool qh = !settingsOpen && !quitAsk && !pollOpen && !queuePillR.IsEmpty && queuePillR.Contains(Unscale(e.Location)); if (qh != queuePillHover) { queuePillHover = qh; FullFor(200); } if (qh) { Cursor = Cursors.Hand; hoverTile = -1; return; } }
            { bool rh = !settingsOpen && !quitAsk && !pollOpen && !recapOpen && !recapPillR.IsEmpty && recapPillR.Contains(Unscale(e.Location)); if (rh != recapPillHover) { recapPillHover = rh; FullFor(200); } if (rh) { Cursor = Cursors.Hand; hoverTile = -1; return; } }
            if (pollOpen) { overGear = overSfx = overPoll = overMusic = overSearch = overFull = overPlay = overBack = false; if (hoverTile >= 0 || overTool != null || footHover) { hoverTile = -1; overTool = null; footHover = false; infoItem = -1; infoPending = -1; } PollMouseMove(Unscale(e.Location)); return; }
            if (gsOpen && !helpOpen && !quitAsk)
            {
                var gp0 = Unscale(e.Location); int gh = GsHit(gp0);
                if (gh != gsOver) { gsOver = gh; FullFor(150); }
                Cursor = gh >= 0 ? Cursors.Hand : Cursors.Default; padNav = false;
                if (hoverTile >= 0 || overTool != null || footHover) { hoverTile = -1; overTool = null; footHover = false; infoItem = -1; infoPending = -1; FullFor(200); }
                overGear = overSfx = overPoll = overMusic = overSearch = overClose = overMin = overFull = overPlay = overBack = overPackMenu = false;
                return;
            }
            if (helpOpen)
            {
                // the controls page covers everything: nothing behind it reacts to the mouse
                bool lh = helpLinkR.Contains(Unscale(e.Location)); if (lh != helpLinkHover) { helpLinkHover = lh; FullFor(150); Invalidate(); }
                bool vh = helpVerR.Contains(Unscale(e.Location)); if (vh != helpVerHover) { helpVerHover = vh; FullFor(150); Invalidate(); }
                Cursor = lh || vh ? Cursors.Hand : Cursors.Default;
                if (hoverTile >= 0 || overTool != null || footHover) { hoverTile = -1; overTool = null; footHover = false; infoItem = -1; infoPending = -1; FullFor(200); }
                overGear = overSfx = overPoll = overMusic = overSearch = overClose = overMin = overFull = overPlay = overBack = false;
                return;
            }
            { bool uh = !settingsOpen && !quitAsk && !updR.IsEmpty && updR.Contains(Unscale(e.Location)); if (uh != updHover) { updHover = uh; FullFor(200); } if (uh) { Cursor = Cursors.Hand; hoverTile = -1; return; } }
            { bool fh = (!Detail || t > 0.9f) && !settingsOpen && !quitAsk && footR.Contains(Unscale(e.Location)); if (fh != footHover) { footHover = fh; FullFor(200); } if (fh) { Cursor = Cursors.Hand; hoverTile = -1; return; } }
            // over the "Who won?" or "Did the room like it?" card: nothing behind it reacts (no tile hover, no game info card)
            if (winAsk) { WinHover(Unscale(e.Location)); if (winOver >= 0) { ClearHoverBehind(); Cursor = winOver == 50 ? Cursors.Default : Cursors.Hand; return; } }
            if (voteAsk) { VoteHover(Unscale(e.Location)); if (voteOver >= 0) { ClearHoverBehind(); Cursor = voteOver == 9 ? Cursors.Default : Cursors.Hand; return; } }
            if (quitAsk)
            {
                // the exit box takes the mouse: nothing behind it lights up or reacts
                int qo = -1; for (int qi = 0; qi < QuitBtnCount; qi++) if (QuitBtn(qi).Contains(Unscale(e.Location))) qo = qi;
                if (qo != quitOver) { quitOver = qo; if (qo >= 0) Sfx.Play("hover"); }
                hoverTile = -1; overTool = null; overCatChip = null; overClose = overMin = overFull = overMusic = overSearch = overGear = overSfx = overPlay = overBack = overSteam = false;
                if (padNav && e.Location != lastMouse && lastMouse != Point.Empty) { padNav = false; HideMouse(false); FullFor(200); }
                lastMouse = e.Location;
                Cursor = qo >= 0 ? Cursors.Hand : Cursors.Default;
                return;
            }
            if (settingsOpen)
            {
                hoverTile = -1; overPlay = overBack = overSteam = overSearch = overMusic = overGear = false;
                var nb = SettingsButtonAt(pt);
                if (nb != overBtn)
                {
                    overBtn = nb; overBtnAt = clock.Elapsed.TotalMilliseconds; settingsDirty = true;
                    // the Themes page: pointing at a swatch plays a note on that theme's instrument (the stage stays put)
                    int ti;
                    if (settingsTab == 4 && nb != null && nb.StartsWith("th:") && int.TryParse(nb.Substring(3), out ti) && ti >= 0 && ti < C.Themes.Length) ThemeSound(C.Themes[ti], "hover");
                }
                Cursor = (overBtn != null || overClose || overMin) ? Cursors.Hand : Cursors.Default;
                return;
            }
            bool inHeader = pt.Y < HeaderH;
            if (padNav && e.Location != lastMouse && lastMouse != Point.Empty) { padNav = false; uiFocus = null; detailFocus = null; HideMouse(false); FullFor(200); }
            lastMouse = e.Location;
            if (dragThumb)
            {
                // dragging the scrollbar
                float ms = MaxScroll();
                float span = trackR.Height - thumbR.Height;
                if (span > 1) scroll = scrollTarget = Math.Max(0, Math.Min(ms, (pt.Y - dragOff - trackR.Y) / span * ms));
                hoverTile = -1; Cursor = Cursors.Hand;
                return;
            }
            overThumb = !Detail && t < 0.05f && trackR.Contains(pt);
            overCatChip = null;
            bool inCat = catOpen && catPanelR.Contains(pt);
            if (inCat) foreach (var kv in catChips) if (kv.Value.Contains(pt)) { overCatChip = kv.Key; break; }
            overTool = inCat ? null : ToolAt(pt);
            int prevHover = hoverTile;
            hoverTile = !Detail && !inHeader && overTool == null && !spinning && !inCat && !overThumb ? TileAt(pt) : -1;
            if (hoverTile >= 0 && hoverTile != prevHover && t < 0.01f) Sfx.Play("hover");
            if (hoverTile >= 0) focusTile = -1;
            overPlay = Detail && PlayR.Contains(pt) && packs[sel].Installed;
            overBack = Detail && BackR.Contains(pt);
            overSteam = Detail && steamR.Contains(pt);
            overPackSurprise = Detail && t > 0.9f && !packSurpriseR.IsEmpty && packSurpriseR.Contains(pt);
            overFav = Detail && t > 0.9f && InCircle(FavR, pt);
            overPackMenu = Detail && packMenuR.Contains(pt);
            { bool gl = Detail && !gsLinkR.IsEmpty && gsLinkR.Contains(pt); if (gl != gsLinkHover) { gsLinkHover = gl; FullFor(150); } }
            overPrevPack = Detail && t > 0.9f && prevPackR.Contains(pt); overNextPack = Detail && t > 0.9f && nextPackR.Contains(pt);
            overChip = -1; overChipHeart = -1; overChipQueue = -1;
            { bool oh = Detail && t > 0.9f && !hidToggleR.IsEmpty && hidToggleR.Contains(pt); if (oh != overHidToggle) { overHidToggle = oh; FullFor(150); } }
            if (Detail && t > 0.99f)
                for (int ci = 0; ci < chipRects.Count; ci++)
                    if (chipRects[ci].Contains(pt))
                    {
                        if (ci < chipHeartR.Count && chipHeartR[ci].Contains(pt)) overChipHeart = ci;
                        else if (ci < chipQueueR.Count && !chipQueueR[ci].IsEmpty && chipQueueR[ci].Contains(pt)) overChipQueue = ci;
                        else if (packs[sel].Installed) overChip = ci;
                        break;
                    }
            if (overSearch) Cursor = Cursors.IBeam;
            else Cursor = (hoverTile >= 0 || overFull || overSfx || overPoll || (pt.Y < HeaderH && pt.X >= 16 && pt.X < 96) || overTool != null || overThumb || overCatChip != null || overPlay || overBack || overSteam || overMusic || overClose || overMin || overGear || overChip >= 0 || overChipHeart >= 0 || overChipQueue >= 0 || overFav || overPackMenu || overPrevPack || overNextPack || overHidToggle || overPackSurprise) ? Cursors.Hand : Cursors.Default;
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            hoverTile = -1; overPlay = overBack = overSteam = overMusic = overClose = overMin = overSearch = overFav = overPackMenu = false;
            overTool = null; overChip = -1; overChipHeart = -1;
            // the mouse left the window: the Themes page shows the theme in use again, not the last one pointed at
            if (overBtn != null && overBtn.StartsWith("th")) { overBtn = null; settingsDirty = true; FullFor(200); }
        }

        Point lastMouse;
        bool downHandled; // the press already did something: the click that follows must not open a tile

        protected override void OnMouseUp(MouseEventArgs e)
        {
            FullFor();
            base.OnMouseUp(e);
            dragThumb = false; if (sliderDrag != null) { sliderDrag = null; try { Capture = false; } catch { } }
        }

        // the mouse is worked out in the view of the card on top (see UseLayer)
        protected override void OnMouseDown(MouseEventArgs e) { idleCalm = false; MouseUsed(); if (tvAuto) BeginInvoke(new Action(() => SetTvAuto(false))); // after this click, so it lands where it was aimed
            using (TopLayer()) MouseDownCore(e); }
        void MouseDownCore(MouseEventArgs e)
        {
            FullFor();
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left) downHandled = false; // a fresh press: nothing left over from an earlier one
            if (tourStep >= 0)
            {
                // the tour takes every click (the window buttons still work): its buttons, or anywhere else to go on
                var lp = Unscale(e.Location); var tp = TourPt(lp); // lp: in the view of the card on top, like the window buttons; tp: the main view
                if (CloseR.Contains(lp) || MinR.Contains(lp) || FullR.Contains(lp)) { }
                else { if (e.Button == MouseButtons.Left) { downHandled = true; TourPress(TourHit(tp) ?? "next"); } return; }
            }
            if (welcPage >= 0)
            {
                var wp = Unscale(e.Location);
                if (e.Button == MouseButtons.Left && !CloseR.Contains(wp) && !MinR.Contains(wp)) { downHandled = true; WelcPress(WelcHit(wp)); return; }
            }
            if (recapOpen && !quitAsk)
            {
                var rp = Unscale(e.Location);
                if (e.Button == MouseButtons.Left && !CloseR.Contains(rp) && !MinR.Contains(rp)) { downHandled = true; var rl = RecapLabels(); for (int i = 0; i < rl.Length; i++) if (RecapBtn(i).Contains(rp)) { recapSel = i; RecapPress(i); } return; }
            }
            if (MoreUp && !quitAsk)
            {
                var mp2 = Unscale(e.Location);
                if (e.Button == MouseButtons.Left && !CloseR.Contains(mp2) && !MinR.Contains(mp2))
                {
                    downHandled = true; var h = MoreHit(mp2);
                    if (h != null && h[0] == 't') { int ti = h[1] - '0'; if (ti == moreSel && e.Clicks >= 2) MorePress(0); moreSel = ti; Sfx.Play("tick"); FullFor(200); }
                    else if (h != null) MorePress(h[1] - '0');
                    return;
                }
            }
            if (updOpen && !quitAsk)
            {
                var up = Unscale(e.Location);
                if (e.Button == MouseButtons.Left && !CloseR.Contains(up) && !MinR.Contains(up)) { downHandled = true; var ul = UpdLabels(); for (int i = 0; i < ul.Length; i++) if (UpdBtn(i).Contains(up) && (updState == 0 || updState == 3)) { updSel = i; UpdPress(i); } return; }
            }
            if (((NextUp) || queueOpen) && !quitAsk)
            {
                var qp = Unscale(e.Location);
                if (!(CloseR.Contains(qp) || MinR.Contains(qp)))
                {
                    if (e.Button == MouseButtons.Left)
                    {
                        downHandled = true;
                        if (nextOpen) { for (int i = 0; i < 3; i++) if (NextBtn(i).Contains(qp)) { nextSel = i; NextPress(i); } }
                        else { var h = QueueHit(qp); if (h != null) QueueAct(h); else if (!QueueBox.Contains(qp)) ToggleQueueList(); }
                    }
                    return;
                }
            }
            if (!settingsOpen && !quitAsk && !pollOpen && e.Button == MouseButtons.Left && !queuePillR.IsEmpty && queuePillR.Contains(Unscale(e.Location))) { downHandled = true; ToggleQueueList(); return; }
            if (!settingsOpen && !quitAsk && !pollOpen && !recapOpen && e.Button == MouseButtons.Left && !recapPillR.IsEmpty && recapPillR.Contains(Unscale(e.Location))) { downHandled = true; recapPillHover = false; OpenRecap(false); return; }
            if (pollOpen && !quitAsk)
            {
                var pp = Unscale(e.Location);
                if (CloseR.Contains(pp) || MinR.Contains(pp)) { } // the window buttons still work
                else { if (e.Button == MouseButtons.Left) { downHandled = true; PollMouseDown(pp); } return; }
            }
            if (helpOpen)
            {
                // the controls page takes every click: the link opens GitHub, anything else closes the page
                if (e.Button == MouseButtons.Left) downHandled = true;
                if (helpLinkR.Contains(Unscale(e.Location)) && e.Button == MouseButtons.Left) { try { Process.Start(new ProcessStartInfo(DevUrl) { UseShellExecute = true }); } catch { } return; }
                if (helpVerR.Contains(Unscale(e.Location)) && e.Button == MouseButtons.Left) { helpVerHover = false; ToggleHelp(); ShowWhatsNew(); return; }
                for (int ti = 0; ti < 2; ti++) if (helpTabR[ti].Contains(Unscale(e.Location))) { if (e.Button == MouseButtons.Left) HelpPress(false, false, false, ti - helpPage); return; }
                ToggleHelp(); return;
            }
            var pt = Unscale(e.Location);
            if (e.Button == MouseButtons.XButton1 && Detail) { Back(); return; }
            // a volume slider grabs the mouse the moment it is pressed (other Settings buttons act on release)
            if (e.Button == MouseButtons.Left && settingsOpen && settingsTab == 1 && settingsAnim > 0.97f)
            {
                var sid = SettingsButtonAt(pt);
                if (sid == "g:sfx" || sid == "g:mus") { downHandled = true; sliderDrag = sid; try { Capture = true; } catch { } SetSlider(sid, pt.X); settingsDirty = true; return; }
            }
            if (e.Button == MouseButtons.Right && !settingsOpen && !quitAsk && HasMusic && InCircle(MusicR, pt)) { NextTrack(); return; } // right-click the music button: next track
            if (e.Button == MouseButtons.Right && !settingsOpen && !quitAsk)
            {
                // right-click a pack or a game: edit it right there
                EditHere(false); // (no downHandled here: a right click never gets a click event to clear it, so it swallowed the next left click)
                return;
            }
            if (e.Button != MouseButtons.Left) return;
            if (oskOpen)
            {
                for (int i = 0; i < OskCount; i++) if (OskKeyR(i).Contains(pt)) { oskSel = i; OskPress(i); return; }
                if (!OskR.Contains(pt) && !SearchR.Contains(pt)) CloseOsk(false);
                else return;
            }
            if (gsOpen && !helpOpen && !quitAsk && !CloseR.Contains(pt) && !MinR.Contains(pt)) { downHandled = true; if (e.Button == MouseButtons.Left) { int gh = GsHit(pt); if (gh >= 0) GsPress(gh); else if (!GsBox.Contains(pt)) CloseGameSettings(); } return; }
            if (helpOpen && helpLinkR.Contains(pt)) { downHandled = true; try { Process.Start(new ProcessStartInfo(DevUrl) { UseShellExecute = true }); } catch { } return; } // the GitHub link opens in the browser
            if (helpOpen && helpVerR.Contains(pt)) { downHandled = true; helpVerHover = false; ToggleHelp(); ShowWhatsNew(); return; } // the version: "What's new" again
            if (helpOpen) { downHandled = true; ToggleHelp(); return; }
            if ((!Detail || t > 0.9f) && !settingsOpen && !quitAsk && footR.Contains(pt)) { downHandled = true; ToggleHelp(); return; }
            if (!settingsOpen && !quitAsk && !updR.IsEmpty && updR.Contains(pt)) { downHandled = true; OpenUpdateCard(); return; }
            if (!quitAsk && !settingsOpen && voteAsk && VoteClick(pt)) { downHandled = true; return; }
            if (!quitAsk && !settingsOpen && winAsk && WinClick(pt)) { downHandled = true; return; }
            if (quitAsk)
            {
                downHandled = true; // this press belonged to the exit box: its release must not click what is behind it
                int qb = -1; for (int qi = 0; qi < QuitBtnCount; qi++) if (QuitBtn(qi).Contains(pt)) qb = qi;
                if (qb >= 0) AnswerButton(qb);
                else if (!QuitBox.Contains(pt)) AnswerQuit(false);
                return;
            }
            if (settingsOpen)
            {
                if (pt.Y < 30 && !CloseR.Contains(pt) && !MinR.Contains(pt) && !FullR.Contains(pt))
                    try { var dragFrom = Bounds; Native.ReleaseCapture(); Native.SendMessage(Handle, 0xA1, (IntPtr)2, IntPtr.Zero); if (Bounds.Location != dragFrom.Location) EdgeSnap(); } catch { } // the drag ends when SendMessage returns: let go at a screen edge, it snaps
                return;
            }
            if (SearchR.Contains(pt))
            {
                if (query.Length > 0 && ClearR.Contains(pt)) SetQuery("");
                searchFocused = true;
                return;
            }
            searchFocused = false;
            downHandled = false;
            if (catOpen && !closing)
            {
                downHandled = true;
                // category panel: chips toggle; a press anywhere else closes it
                if (catPanelR.Contains(pt))
                {
                    foreach (var kv in catChips) if (kv.Value.Contains(pt)) { ToggleCat(kv.Key); break; }
                    return;
                }
                if (ToolAt(pt) != "cat") { catOpen = false; if (pt.Y > HeaderH) return; }
                downHandled = false;
            }
            if (!closing && !launching)
            {
                // toolbar acts on press: every press counts, even quick repeats on + and -
                var tool = ToolAt(pt);
                if (tool != null) { ToolClick(tool); downHandled = true; return; }
                if (!Detail && t < 0.05f && trackR.Contains(pt))
                {
                    downHandled = true;
                    if (thumbR.Contains(pt)) dragOff = pt.Y - thumbR.Y;
                    else
                    {
                        // press on the track: jump there and keep dragging from the middle of the thumb
                        dragOff = thumbR.Height / 2;
                        float span = trackR.Height - thumbR.Height;
                        if (span > 1) scroll = scrollTarget = Math.Max(0, Math.Min(MaxScroll(), (pt.Y - dragOff - trackR.Y) / span * MaxScroll()));
                    }
                    dragThumb = true;
                    return;
                }
            }
            if (pt.Y < HeaderH && !fullscreen && !(pt.X >= 16 && pt.X < 96) && !InCircle(SfxR, pt) && !InCircle(PollR, pt) && !FullR.Contains(pt) && !CloseR.Contains(pt) && !MinR.Contains(pt) && !(HasMusic && InCircle(MusicR, pt)) && !InCircle(GearR, pt))
            {
                // drag the window by its header
                try { var dragFrom = Bounds; Native.ReleaseCapture(); Native.SendMessage(Handle, 0xA1, (IntPtr)2, IntPtr.Zero); if (Bounds.Location != dragFrom.Location) EdgeSnap(); } catch { } // the drag ends when SendMessage returns: let go at a screen edge, it snaps
            }
        }

        // the mouse is worked out in the view of the card on top (see UseLayer)
        protected override void OnMouseClick(MouseEventArgs e) { using (TopLayer()) MouseClickCore(e); }
        void MouseClickCore(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            if (e.Button != MouseButtons.Left || closing || launching) return;
            if (downHandled) { downHandled = false; return; }
            var pt = Unscale(e.Location);
            if (CloseR.Contains(pt)) { if (!quitAsk) AskQuitOrRecap(); return; }
            if (MinR.Contains(pt)) { WindowState = FormWindowState.Minimized; return; }
            if (FullR.Contains(pt)) { SetFullscreen(!fullscreen); return; }
            if (settingsOpen) { SettingsClick(pt); settingsDirty = true; return; }
            if (InCircle(GearR, pt)) { OpenSettings(); return; }
            if (HasMusic && InCircle(MusicR, pt)) { musicOn = !musicOn; prefs.MusicOff = !musicOn; prefs.Save(); Sfx.Play("click"); ShowToast(musicOn ? "Music on" : "Music off"); return; }
            if (InCircle(SfxR, pt) && !settingsOpen) { ToggleSfx(); return; }
            if (InCircle(PollR, pt) && !settingsOpen) { OpenPoll(); return; }
            if (!settingsOpen && pt.Y < HeaderH && pt.X >= 16 && pt.X < 16 + 80) { guyJump = 0f; Sfx.Play("boing"); return; }
            if (pt.Y < HeaderH) return;
            if (!Detail)
            {
                if (ToolAt(pt) != null || spinning) return;
                int i = TileAt(pt);
                if (i >= 0 && t < 0.05f)
                {
                    if (!heartR[i].IsEmpty && Draw.Grow(heartR[i], 1.2f).Contains(pt))
                    {
                        var hm = Mid(heartR[i]);
                        ToggleFav(items[i].FavKey, hm.X, hm.Y); favPop[i] = 1f;
                        if (filter == 1) UpdateFilter();
                        return;
                    }
                    Open(i);
                }
            }
            else
            {
                if (t < 0.9f) return;
                var game = sel < packs.Length ? packs[sel].Games : new Game[0];
                if (!hidToggleR.IsEmpty && hidToggleR.Contains(pt)) ToggleHiddenRows();
                else if (overChipQueue >= 0 && overChipQueue < game.Length) ToggleQueue(packs[sel], game[overChipQueue]);
                else if (overChipHeart >= 0 && overChipHeart < game.Length) { var hm = Mid(chipHeartR[overChipHeart]); ToggleFav(FavKey(packs[sel], game[overChipHeart]), hm.X, hm.Y); if (filter == 1) UpdateFilter(); }
                else if (InCircle(FavR, pt)) { var fm = Mid(FavR); ToggleFav(FavKey(packs[sel], null), fm.X, fm.Y); detailFavPop = 1f; if (filter == 1) UpdateFilter(); }
                else if (!packSurpriseR.IsEmpty && packSurpriseR.Contains(pt)) PackSurprise();
                else if (prevPackR.Contains(pt)) SwitchPack(-1);
                else if (nextPackR.Contains(pt)) SwitchPack(1);
                else if (overChip >= 0 && overChip < game.Length) PlayGame(game[overChip]);
                else if (PlayR.Contains(pt)) Play();
                else if (packMenuR.Contains(pt)) PlayGame(null);
                else if (!gsLinkR.IsEmpty && gsLinkR.Contains(pt)) OpenGameSettings(packs[sel], selGame >= 0 && selGame < game.Length ? game[selGame] : null);
                else if (BackR.Contains(pt)) Back();
                else if (steamR.Contains(pt) || CoverR.Contains(pt)) Steam();
            }
        }

        bool searchAll; // Ctrl+A in the search box: the next key replaces or deletes everything
        void SetQuery(string q)
        {
            searchAll = false; headerChanged = true;
            query = q;
            UpdateFilter();
            if (Detail && q.Length > 0) Back();
        }

        // the nearest tile in the row above or below (rows can be uneven when grouped under headings)
        int SlotAbove(int s, bool up)
        {
            var cur = SlotRect(s);
            float cx = cur.X + cur.Width / 2;
            int best = -1; float bestRow = float.MaxValue, bestX = float.MaxValue;
            for (int k = 0; k < visible.Count; k++)
            {
                var r = SlotRect(k);
                float dy = up ? cur.Y - r.Y : r.Y - cur.Y;
                if (dy < cur.Height * 0.5f) continue;
                float dx = Math.Abs(r.X + r.Width / 2 - cx);
                if (dy < bestRow - 1 || (Math.Abs(dy - bestRow) <= 1 && dx < bestX)) { best = k; bestRow = dy; bestX = dx; }
            }
            return best;
        }

        // ---- controller / keyboard focus on the toolbar and header buttons
        string uiFocus;
        List<string[]> UiRows()
        {
            var rows = new List<string[]>();
            rows.Add(new[] { "min", "full", "close" });        // window buttons along the top edge
            var head = new List<string> { "search", "poll", "sfx", "gear" };      // search and the round header buttons
            if (HasMusic) head.Add("music");
            rows.Add(head.ToArray());
            rows.Add(new[] { "view0", "view1", "f0", "f1", "f2", "minus", "plus", "surprise" });
            if (gamesView)
            {
                rows.Add(GameInfo.BaseTags.Select(x => "t:" + x).Concat(new[] { "cat" }).ToArray());
                if (catSel.Count >= 2) rows.Add(new[] { "any", "all" }); // sits under the sort button
            }
            // Left/Right follow what players see: each row in screen order, left to right
            for (int i = 0; i < rows.Count; i++) rows[i] = rows[i].OrderBy(id => UiRect(id).X).ThenBy(id => UiRect(id).Y).ToArray();
            return rows;
        }

        RectangleF UiRect(string id)
        {
            switch (id)
            {
                case "sfx": return SfxR; case "poll": return PollR; case "music": return MusicR; case "gear": return GearR; case "search": return SearchR;
                case "min": return MinR; case "full": return FullR; case "close": return CloseR;
                case "view0": return new RectangleF(ViewR.X, ViewR.Y, ViewR.Width / 2, ViewR.Height);
                case "view1": return new RectangleF(ViewR.X + ViewR.Width / 2, ViewR.Y, ViewR.Width / 2, ViewR.Height);
                case "minus": return MinusR; case "plus": return PlusR; case "surprise": return SurpriseR;
                case "cat": return CatR;
                case "any": return new RectangleF(MatchR.X, MatchR.Y, MatchR.Width / 2, MatchR.Height);
                case "all": return new RectangleF(MatchR.X + MatchR.Width / 2, MatchR.Y, MatchR.Width / 2, MatchR.Height);
            }
            if (id.Length == 2 && id[0] == 'f') { float w = FilterR.Width / 3; return new RectangleF(FilterR.X + (id[1] - '0') * w, FilterR.Y, w, FilterR.Height); }
            if (id.Length == 2 && id[0] == 's') { foreach (var kv in catChips) if (kv.Key == id) return kv.Value; return CatR; }
            if (id.StartsWith("t:")) { int i = Array.IndexOf(GameInfo.BaseTags, id.Substring(2)); if (i >= 0) return TagIconR(i); }
            return RectangleF.Empty;
        }

        void EnterUi(float x)
        {
            var rows = UiRows();
            uiFocus = Nearest(rows[rows.Count - 1], x);
            focusTile = -1; hoverTile = -1;
            Sfx.Play("hover");
        }

        string Nearest(string[] row, float x)
        {
            string best = row[0]; float bd = float.MaxValue;
            foreach (var id in row) { var r = UiRect(id); float d = Math.Abs(r.X + r.Width / 2 - x); if (d < bd) { bd = d; best = id; } }
            return best;
        }

        bool UiKey(Keys k)
        {
            if (Detail || settingsOpen) { uiFocus = null; return false; }
            // the sort menu is a little list of its own
            if (catOpen && uiFocus.Length == 2 && uiFocus[0] == 's')
            {
                int i = uiFocus[1] - '0';
                int row = Array.IndexOf(SortOrder, i);
                if (k == Keys.Up) i = SortOrder[Math.Max(0, row - 1)];
                else if (k == Keys.Down) i = SortOrder[Math.Min(3, row + 1)];
                else if (k == Keys.Enter || k == Keys.Space) { SetSort(i); catOpen = false; uiFocus = "cat"; Sfx.Play("click"); return true; }
                else if (k == Keys.Escape) { catOpen = false; uiFocus = "cat"; return true; }
                else return true;
                uiFocus = "s" + i; Sfx.Play("hover");
                return true;
            }
            var rows = UiRows();
            int r = rows.FindIndex(row => row.Contains(uiFocus));
            if (r < 0) { uiFocus = null; return false; }
            int c = Array.IndexOf(rows[r], uiFocus);
            var cur = UiRect(uiFocus); float cx = cur.X + cur.Width / 2;
            string next = uiFocus;
            switch (k)
            {
                case Keys.Left: next = rows[r][Math.Max(0, c - 1)]; break;
                case Keys.Right: next = rows[r][Math.Min(rows[r].Length - 1, c + 1)]; break;
                case Keys.Up: if (r > 0) next = Nearest(rows[r - 1], cx); break;
                case Keys.Down:
                    // ANY / ALL sit under the sort button only, so the category icons go straight down to the games
                    if (uiFocus.StartsWith("t:")) { LeaveUi(cx); return true; }
                    if (r < rows.Count - 1) next = Nearest(rows[r + 1], cx);
                    else { LeaveUi(cx); return true; }
                    break;
                case Keys.Escape: LeaveUi(cx); return true;
                case Keys.Enter: case Keys.Space: UiActivate(uiFocus); return true;
                default: return false; // other keys (typing, shortcuts) work as usual
            }
            if (next != uiFocus) { uiFocus = next; Sfx.Play("hover"); }
            return true;
        }

        void LeaveUi(float x)
        {
            uiFocus = null;
            if (visible.Count == 0) return;
            // the tile nearest to where players were, in the top row players can see
            int best = visible[0]; float bd = float.MaxValue;
            for (int k = 0; k < visible.Count; k++)
            {
                var r = SlotRect(k);
                if (r.Y - scrollTarget < GridY - 10) continue;
                float d = Math.Abs(r.Y - scrollTarget - GridY) * 4 + Math.Abs(r.X + r.Width / 2 - x);
                if (d < bd) { bd = d; best = visible[k]; }
            }
            focusTile = best;
            Sfx.Play("hover");
        }

        void UiActivate(string id)
        {
            switch (id)
            {
                case "search": uiFocus = null; OpenOsk(); return;
                case "sfx": ToggleSfx(); return;
                case "poll": uiFocus = null; OpenPoll(); return;
                case "music": musicOn = !musicOn; prefs.MusicOff = !musicOn; prefs.Save(); Sfx.Play("click"); ShowToast(musicOn ? "Music on" : "Music off"); return;
                case "gear": uiFocus = null; OpenSettings(); return;
                case "min": WindowState = FormWindowState.Minimized; return;
                case "full": SetFullscreen(!fullscreen); return;
                case "close": uiFocus = null; AskQuitOrRecap(); return;
                case "cat": ToolClick("cat"); if (catOpen) uiFocus = "s" + sortMode; return;
            }
            ToolClick(id);
            if (!UiRows().Any(row => row.Contains(uiFocus))) uiFocus = null; // e.g. the category row left with the Games view
        }

        // ---- pack page with a controller or arrow keys: the game list on the right, and a left column
        // with ALL PACKS, PLAY, "Open the pack menu instead" and "View on Steam"; the heart sits above the games
        string detailFocus;

        bool openedFromGame;
        int descRow = -1; double descStart; RectangleF descDirty; // the sliding description on the pack page // opened from a game tile: B goes straight back to the grid

        // Pack page with a controller or arrows. The pack itself or one of its games is highlighted
        // (PLAY follows it, so PLAY needs no ring of its own). Up / Down walk the games; past either end
        // of the list players are back on the pack. Left from the pack reaches the links on the left.
        List<string> DetailLeft()
        {
            var l = new List<string> { "back" };
            if (!packMenuR.IsEmpty) l.Add("packmenu");
            if (!steamR.IsEmpty) l.Add("steam");
            return l;
        }

        bool DetailKey(Keys k)
        {
            int ng = packs[sel].Games.Length;
            if (detailFocus == null)
            {
                switch (k)
                {
                    case Keys.Up: case Keys.Down:
                        // above the pack itself is its heart (top right)
                        if (k == Keys.Up && (selGame < 0 || ng == 0)) { detailFocus = "fav"; Sfx.Play("hover"); return true; }
                        if (ng == 0) return true;
                        if (k == Keys.Down)
                        {
                            int nd = NextRow(selGame, 1);
                            if (nd >= ng) { if (!hidToggleR.IsEmpty) { detailFocus = "hid"; selGame = -1; } else selGame = -1; } // past the last: SHOW HIDDEN, or back to the pack
                            else selGame = nd;
                        }
                        else selGame = NextRow(selGame, -1);
                        Sfx.Play("hover"); return true;
                    case Keys.Left:
                        // the row reads PLAY, dice, games: from a game, left stops on the dice first, then PLAY
                        if (selGame >= 0) { selGame = -1; if (!DiceR.IsEmpty) detailFocus = "dice"; }
                        else detailFocus = DetailLeft().Count > 1 ? DetailLeft()[1] : "back";
                        Sfx.Play("hover"); return true;
                    case Keys.Right:
                        if (selGame < 0 && !DiceR.IsEmpty) { detailFocus = "dice"; Sfx.Play("hover"); return true; } // PLAY, then the dice beside it
                        if (selGame < 0 && ng > 0)
                        {
                            int f0 = NextRow(-1, 1);
                            if (f0 < ng) selGame = f0; else if (!hidToggleR.IsEmpty) detailFocus = "hid";
                            Sfx.Play("hover");
                        }
                        return true;
                    case Keys.Escape:
                        // a game picked inside the pack: B first returns to the pack
                        if (selGame >= 0 && !openedFromGame) { selGame = -1; Sfx.Play("hover"); return true; }
                        return false; // back to the grid
                }
                return false;
            }
            if (detailFocus == "hid")
            {
                switch (k)
                {
                    case Keys.Escape: detailFocus = null; Sfx.Play("hover"); return true;
                    case Keys.Up: detailFocus = null; selGame = NextRow(packs[sel].Games.Length, -1); Sfx.Play("hover"); return true;
                    case Keys.Enter: case Keys.Space: ToggleHiddenRows(); return true;
                }
                return true;
            }
            if (detailFocus == "dice")
            {
                // the dice between PLAY (left) and the games (right): A rolls it
                switch (k)
                {
                    case Keys.Escape: case Keys.Left: detailFocus = null; Sfx.Play("hover"); return true;
                    case Keys.Right:
                        {
                            detailFocus = null;
                            int f0 = NextRow(-1, 1);
                            if (f0 < ng) selGame = f0; else if (!hidToggleR.IsEmpty) detailFocus = "hid";
                            Sfx.Play("hover"); return true;
                        }
                    case Keys.Enter: case Keys.Space: PackSurprise(); return true;
                }
                return true;
            }
            if (detailFocus == "fav")
            {
                switch (k)
                {
                    case Keys.Escape: case Keys.Down: detailFocus = null; Sfx.Play("hover"); return true;
                    case Keys.Left: detailFocus = "back"; Sfx.Play("hover"); return true;
                    case Keys.Enter: case Keys.Space:
                        { var fm = Mid(FavR); ToggleFav(FavKey(packs[sel], null), fm.X, fm.Y); detailFavPop = 1f; if (filter == 1) UpdateFilter(); }
                        return true;
                }
                return true;
            }
            if (k == Keys.Escape || k == Keys.Right) { detailFocus = null; Sfx.Play("hover"); return true; }
            var left = DetailLeft();
            int i = Math.Max(0, left.IndexOf(detailFocus));
            switch (k)
            {
                case Keys.Up: if (i > 0) { detailFocus = left[i - 1]; Sfx.Play("hover"); } return true;
                case Keys.Down: if (i < left.Count - 1) { detailFocus = left[i + 1]; Sfx.Play("hover"); } return true;
                case Keys.Left: return true;
                case Keys.Enter: case Keys.Space:
                    string f = detailFocus;
                    if (f == "back") { detailFocus = null; Back(); }
                    else if (f == "packmenu") PlayGame(null);
                    else if (f == "steam") Steam();
                    return true;
            }
            return false;
        }

        void DrawDetailFocus(Gfx g)
        {
            if (!Detail || t < 0.9f || settingsOpen) return;
            if (detailFocus == null)
            {
                // the pack itself is highlighted: a ring around its cover
                return; // the pack itself needs no ring: PLAY lighting up says it all
            }
            RectangleF r;
            switch (detailFocus)
            {
                case "back": r = BackR; break;
                case "packmenu": r = packMenuR; break;
                case "steam": r = steamR; break;
                case "dice": r = DiceR; break;
                case "fav": r = FavR; break;
                default: return;
            }
            if (r.IsEmpty) { detailFocus = null; return; }
            // the focused button lights up on its own (see backSel, favHover, packMenuHover, steamHover)
        }

        // the arrow disappears while the controller is in use and comes back when the mouse moves
        bool mouseHidden;
        void HideMouse(bool hide)
        {
            if (hide == mouseHidden) return;
            mouseHidden = hide;
            try { if (hide) Cursor.Hide(); else Cursor.Show(); } catch { }
        }

        void ToggleSfx()
        {
            Sfx.On = !Sfx.On; prefs.SoundsOff = !Sfx.On; prefs.Save();
            if (Sfx.On) Sfx.Play("click"); else Sfx.Stop();
            ShowToast(Sfx.On ? "Sound effects on" : "Sound effects off");
        }

        void DrawUiFocus(Gfx g)
        {
            if (uiFocus == null || Detail || settingsOpen) return;
            bool sortItem = catOpen && uiFocus.Length == 2 && uiFocus[0] == 's';
            if (!sortItem && !UiRows().Any(row => row.Contains(uiFocus))) { uiFocus = null; return; } // e.g. a category after switching to Packs
            var r = UiRect(uiFocus);
            if (r.IsEmpty) return;
            float pulse = 0.65f + 0.35f * (float)Math.Sin(clock.Elapsed.TotalSeconds * 6);
            // the ring hugs what players see: segment pills sit 3 inside their cell
            bool seg = uiFocus.StartsWith("view") || (uiFocus.Length == 2 && uiFocus[0] == 'f');
            if (uiFocus == "min" || uiFocus == "full" || uiFocus == "close")
            {
                // around the hanging cardboard tag itself
                int ti = uiFocus == "min" ? 0 : uiFocus == "full" ? 1 : 2;
                float ax = r.X + r.Width / 2, str = 0.5f + ti * 0.8f;
                bool flat = C.Cur.FlatButtons;
                r = flat ? new RectangleF(ax - 13.5f, 3.6f, 27, 21.6f) : new RectangleF(ax - 12.15f, str, 24.3f, 17.1f); // the button or tag itself (size 0.9)
                using (var pen = new Pen(C.A(C.Yellow, 0.65f + 0.35f * (float)Math.Sin(clock.Elapsed.TotalSeconds * 6)), 2.5f)) using (var path = Draw.Hug(r, flat ? 3.6f : 4.5f, 2.5f)) g.DrawPath(pen, path);
                return;
            }
            else if (seg) r.Inflate(-3, -3); // the pill itself (3 inside its cell)
            else if (uiFocus == "any" || uiFocus == "all") r.Inflate(0.5f, 0.5f);
            else if (uiFocus.StartsWith("t:"))
            {
                // a category: hug the icon and its label, not the whole stretched cell
                // one ring, right on the category's own outline (no second ring around a picked one)
                r = TagHug(Array.IndexOf(GameInfo.BaseTags, uiFocus.Substring(2)));
                using (var pen = new Pen(C.A(C.Yellow, 0.7f + 0.3f * (float)Math.Sin(clock.Elapsed.TotalSeconds * 6)), 2.5f)) using (var path = Draw.RR(r, 12)) g.DrawPath(pen, path);
                return;
            }
            bool round = uiFocus == "sfx" || uiFocus == "music" || uiFocus == "gear";
            using (var pen = new Pen(C.A(C.Yellow, pulse), 2.5f))
            {
                if (round) { r.Inflate(0.9f, 0.9f); g.DrawEllipse(pen, r); }
                else using (var path = Draw.Hug(r, r.Height / 2, 2.5f)) g.DrawPath(pen, path);
            }
        }

        void ScrollToSlot(int s)
        {
            if (s < 0) return;
            var fr = SlotRect(s);
            if (fr.Y - scrollTarget < GridY) scrollTarget = fr.Y - GridY;
            if (fr.Y + fr.Height + CapH - scrollTarget > GridBottom) scrollTarget = fr.Y + fr.Height + CapH - GridBottom;
            scrollTarget = Math.Max(0, Math.Min(MaxScroll(), scrollTarget));
        }
    }
}
