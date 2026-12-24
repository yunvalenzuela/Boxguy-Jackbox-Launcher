// Drawing frames: the box guy, partial redraws, the frame buffer and lite mode.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Linq;
using System.Windows.Forms;

namespace JackboxPartyLauncher
{
    partial class Launcher
    {
        // ---- speed check: Ctrl+Shift+P writes frames per second and drawing time to data\startup.log
        bool perfOn; int perfFrames, perfFull; double perfMs, perfFrom;
        void PerfFrame(double ms, bool full)
        {
            if (!perfOn) return;
            perfFrames++; perfMs += ms; if (full) perfFull++;
            double now = clock.Elapsed.TotalMilliseconds;
            if (now - perfFrom >= 1000)
            {
                Paths.Trace(string.Format("speed: {0} frames/s, {1:0.0} ms drawing each ({2} whole-window), window {3}x{4}, scale {5:0.00}{6}",
                    perfFrames, perfMs / Math.Max(1, perfFrames), perfFull, ClientSize.Width, ClientSize.Height, scale, lite ? ", lite mode" : ""));
                perfFrames = 0; perfFull = 0; perfMs = 0; perfFrom = now;
            }
        }

        // ---- the box guy outside the window (Windows only; in full screen he stays in the header)
        GuyWindow guyWin; bool guyWinFailed; double guyNextHop; float guyHoverWiggle;
        bool GuyOut { get { return guyWin != null && !guyWinFailed && !fullscreen; } }

        void CreateGuyWindow()
        {
            if (IsMono || guyWin != null) return;
            try
            {
                guyWin = new GuyWindow(guy, baseScale);
                guyWin.Pressed = GuyPressed;
                guyWin.Show(this); // owned: stays above the launcher, minimizes with it
                guyNextHop = clock.Elapsed.TotalMilliseconds + 6000;
                DropLayers(); // the header is redrawn for the guy being outside (title spacing)
                Paths.Trace("box guy window shown");
            }
            catch (Exception ex) { guyWinFailed = true; Paths.Log(ex, "box guy window"); try { if (guyWin != null) guyWin.Dispose(); } catch { } guyWin = null; }
        }

        // grab him to move the launcher; a plain click makes him jump
        void GuyPressed()
        {
            var before = Location;
            try { var dragFrom = Bounds; Native.ReleaseCapture(); Native.SendMessage(Handle, 0xA1, (IntPtr)2, IntPtr.Zero); if (Bounds.Location != dragFrom.Location) EdgeSnap(); } catch { } // the drag ends when SendMessage returns: let go at a screen edge, it snaps
            if (Location == before) { if (guyPerch > 0.999f) PerchPoke(); else { guyJump = 0f; Sfx.Play("boing"); } }
            try { Activate(); } catch { }
        }

        float lastGuyX = float.NaN, lastGuyY, lastGuyT, lastGuyS, lastGuyA = -1, lastGuyZ, lastGuySpin; Point lastGuyPos;

        // ---- the box guy in Settings: he leaps onto the top edge of the panel and hangs out there.
        // He looks at the mouse, wanders along the edge, dances, cheers when something is saved,
        // slumps when something goes wrong, and does tricks when players poke him.
        float guyPerch;                 // 0 = at home by the title, 1 = sitting on the Settings panel
        float perchX = 410;             // where along the panel top he sits (launcher units)
        float hopFrom, hopTo; double hopStart = -1; const double HopMs = 640;
        string trick; double trickStart; double nextIdle;
        bool faceLeft; double lastTurn; int showOff;
        // he stands on the panel's top edge, above it, so he can wander along most of it without covering the title,
        // the page tabs or the close button
        static RectangleF PerchRange { get { return new RectangleF(ModalR.X + 90, 0, ModalR.Width - 180, 0); } }
        const float PerchSink = 14; // how far his box sinks into the panel's top edge

        PointF GuyHomeFeet(out float size)
        {
            if (!fullscreen) { size = 1f; return new PointF(GuyWindow.OX + GuyWindow.GuyX + guyWin.GuyW / 2, GuyWindow.OY + GuyWindow.Ground); }
            // full screen: he lives in the header, smaller
            float gh = HeaderH - 6, gw = guy.Width * gh / guy.Height;
            size = gh * scale / (GuyWindow.GH * baseScale);
            return new PointF(16 - EX + gw / 2, 4 + gh);
        }

        void StartTrick(string name) { trick = name; trickStart = clock.Elapsed.TotalMilliseconds; }

        // a poke while he sits on the panel: one of a few tricks
        void PerchPoke()
        {
            string[] tricks = { "flip", "triple", "shake", "spin" };
            StartTrick(tricks[rng.Next(tricks.Length)]);
            Sfx.Play("boing");
            nextIdle = clock.Elapsed.TotalMilliseconds + 2500;
        }

        // a cheer or a slump, for messages in Settings
        void GuyReact(bool good) { if (guyPerch > 0.98f && hopStart < 0) StartTrick(good ? "cheer" : "slump"); }

        void UpdateGuyWindow(double now, float dt)
        {
            if (guyWin == null || guyWinFailed) return;
            // in Settings he comes along (even at full screen, where he normally lives in the header)
            float want = settingsOpen && !fullscreen ? 1f : 0f;
            if (prefs.LessMotion) guyPerch = want;
            // (moves toward 'want' and stops there; easing from the current value every frame would slip back from 1 and climb again,
            //  which was the endless little bounce on the spot)
            else if (want > guyPerch) guyPerch = Math.Min(1, guyPerch + dt / 0.62f);
            else if (want < guyPerch) guyPerch = Math.Max(0, guyPerch - dt / 0.55f);
            bool perching = guyPerch > 0.001f;
            if (perching) moving = true;
            bool show = (!fullscreen || perching) && !hiddenForGame && WindowState != FormWindowState.Minimized && Visible;
            float alpha = show ? Math.Min(appear, closeFade) : 0f;
            var lay = perching && settingsOpen ? UseLayer(NeedSettings.Width, NeedSettings.Height) : NoLayer; // the panel as it is drawn
            try
            {
                if (alpha < 0.01f)
                {
                    if (guyWin.Visible) guyWin.Hide();
                    lastGuyA = -1;
                    return;
                }
                if (!guyWin.Visible) guyWin.Show(this);
                float sec = (float)(now / 1000.0);
                float intro = Draw.EaseBack(Draw.Clamp01((float)(now - 150) / 750f));
                if (prefs.LessMotion) intro = 1;
                float bob = prefs.LessMotion ? 0 : (float)Math.Sin(sec * 2.2) * 2.5f;
                float dy = bob - (1 - intro) * 140;
                float dx = 0, tilt = 0, squash = 0, spin = 0, lift = 0;
                bool mirror = false;

                float homeSize; var home = GuyHomeFeet(out homeSize);
                float perchSize = 1.75f; // bigger on the panel: the panel is closer to players than the launcher behind it
                var feet = home; float size = homeSize;

                if (perching)
                {
                    // ---- the leap between home and the panel: a big arc with a flip, a squash on landing
                    float pe = Draw.EaseInOut(guyPerch);
                    var perch = new PointF(perchX, ModalR.Y + PerchSink);
                    feet = new PointF(home.X + (perch.X - home.X) * pe, (home.Y + bob * (1 - pe)) + (perch.Y - (home.Y + bob * (1 - pe))) * pe);
                    size = homeSize + (perchSize - homeSize) * pe;
                    if (guyPerch < 0.999f)
                    {
                        lift = (float)Math.Sin(guyPerch * Math.PI) * 150;
                        spin = (settingsOpen ? 1 : -1) * 360 * Draw.EaseInOut(Draw.Clamp01((guyPerch - 0.15f) / 0.7f));
                        mirror = !settingsOpen; // faces the way he flies
                        trick = null; hopStart = -1; nextIdle = now + 1800;
                    }
                    else if (!prefs.LessMotion)
                    {
                        // just landed: he shows off right away (two moves in his first seconds), so it is clear he is alive
                        if (lastGuyZ < 0.999f) { StartTrick("land"); Sfx.Play("hover"); nextIdle = now + 550; showOff = 2; }
                        // ---- sitting on the panel
                        // he looks at the mouse
                        var m = PointToClient(Cursor.Position);
                        float mx = (m.X - offX) / scale;
                        // turns only when the mouse is clearly to one side, and not more than about twice a second
                        // (with a small margin he kept flipping back and forth while the mouse was over him)
                        if (Math.Abs(mx - perchX) > 140 && (mx < perchX) != faceLeft && now - lastTurn > 900 && trick == null && hopStart < 0) { faceLeft = mx < perchX; lastTurn = now; }
                        mirror = faceLeft;

                        // now and then: wander along the edge, or a little dance
                        if (trick == null && hopStart < 0 && now > nextIdle)
                        {
                            int pick = showOff == 2 ? 0 : showOff == 1 ? 3 : rng.Next(4); // show-off: a hop, then a dance
                            if (pick <= 2)
                            {
                                // one clear hop to the other part of the edge (never a hop on the spot)
                                hopFrom = perchX;
                                // a hop of 110 to 260 units, toward the side with room (now and then the other way when both have it)
                                var pr = PerchRange; float dist = 110 + (float)rng.NextDouble() * 150;
                                bool right = perchX + dist <= pr.Right && (perchX - dist < pr.X || rng.Next(3) > 0 == (perchX < pr.X + pr.Width / 2));
                                hopTo = Math.Max(pr.X, Math.Min(pr.Right, right ? perchX + dist : perchX - dist));
                                hopStart = now;
                            }
                            else StartTrick("dance");
                            if (showOff > 0) { showOff--; nextIdle = now + 900 + rng.Next(300); }
                            else nextIdle = now + 1600 + rng.Next(1200);
                        }
                        if (hopStart >= 0)
                        {
                            float f = (float)((now - hopStart) / HopMs);
                            if (f >= 1) { perchX = hopTo; hopStart = -1; StartTrick("land"); }
                            else
                            {
                                // one smooth arc: crouch a little, fly, land (then the landing squash)
                                float e = Draw.EaseInOut(f);
                                perchX = hopFrom + (hopTo - hopFrom) * e;
                                lift += (float)Math.Sin(f * Math.PI) * 60;
                                mirror = hopTo < hopFrom; if (faceLeft != mirror) { faceLeft = mirror; lastTurn = now; }
                                tilt = (hopTo > hopFrom ? 1 : -1) * 7 * (float)Math.Sin(f * Math.PI);
                            }
                            feet.X = perchX;
                        }
                        if (trick != null)
                        {
                            float tt = (float)(now - trickStart) / 1000f;
                            switch (trick)
                            {
                                case "land": // squash and wobble after the leap
                                    if (tt > 0.45f) { trick = null; break; }
                                    squash = 0.22f * (float)Math.Sin(tt / 0.45f * Math.PI) * (1 - tt / 0.45f * 0.5f);
                                    tilt = (float)Math.Sin(tt * 30) * 6 * (1 - tt / 0.45f);
                                    break;
                                case "flip": // a big backflip
                                    if (tt > 0.85f) { trick = null; break; }
                                    { float f = tt / 0.85f; lift += (float)Math.Sin(f * Math.PI) * 110; spin = (faceLeft ? 360 : -360) * Draw.EaseInOut(f); }
                                    break;
                                case "spin": // spins on the spot like a top
                                    if (tt > 0.9f) { trick = null; break; }
                                    { float f = tt / 0.9f; mirror = ((int)(f * 4) & 1) == 1 ? !faceLeft : faceLeft; squash = -0.05f * (float)Math.Sin(f * Math.PI); lift += (float)Math.Sin(f * Math.PI) * 18; }
                                    break;
                                case "triple": // three quick bounces, each higher
                                    if (tt > 1.1f) { trick = null; break; }
                                    { int n = Math.Min(2, (int)(tt / 0.3667f)); float f = (tt - n * 0.3667f) / 0.3667f; lift += (float)Math.Sin(f * Math.PI) * (25 + n * 22); squash = f < 0.12f ? 0.15f : 0; }
                                    break;
                                case "shake": // shakes his head no
                                    if (tt > 0.8f) { trick = null; break; }
                                    tilt = (float)Math.Sin(tt * 34) * 14 * (1 - tt / 0.8f);
                                    break;
                                case "dance": // sways side to side
                                    if (tt > 1.6f) { trick = null; break; }
                                    { float f = tt / 1.6f; tilt = (float)Math.Sin(tt * 9) * 11 * (float)Math.Sin(f * Math.PI); lift += Math.Abs((float)Math.Sin(tt * 9)) * 8 * (float)Math.Sin(f * Math.PI); if (tt > 0.5f && tt < 1.1f) mirror = !faceLeft; } // one turn in the middle of the dance
                                    break;
                                case "cheer": // two happy jumps
                                    if (tt > 0.8f) { trick = null; break; }
                                    { float f = (tt / 0.4f) % 1f; lift += (float)Math.Sin(f * Math.PI) * 45; tilt = (float)Math.Sin(tt * 16) * 8; }
                                    break;
                                case "slump": // droops and sighs
                                    if (tt > 1.3f) { trick = null; break; }
                                    { float f = (float)Math.Sin(Math.Min(1, tt / 1.3f) * Math.PI); squash = 0.16f * f; tilt = -12 * f; }
                                    break;
                            }
                        }
                    }
                    if (guyPerch >= 0.999f && guyJump >= 0) guyJump = -1; // the poke tricks replace the plain jump here
                }
                else if (guyJump >= 0)
                {
                    // jump: crouch, fly up with a spin of the head, land with a squash
                    float j = guyJump;
                    if (j < 0.12f) squash = 0.12f * (float)Math.Sin(j / 0.12f * Math.PI);
                    else if (j < 0.85f) { float f = (j - 0.12f) / 0.73f; dy -= (float)Math.Sin(f * Math.PI) * 70; tilt = (float)Math.Sin(f * Math.PI * 2) * 12; }
                    else squash = 0.18f * (float)Math.Sin((j - 0.85f) / 0.15f * Math.PI);
                }
                else if (now > guyNextHop && !prefs.LessMotion)
                {
                    // every so often a little hop on his own
                    guyJump = 0.0f; guyNextHop = now + 7000 + rng.Next(6000);
                }
                guyHoverWiggle += ((guyWin.Hovered ? 1f : 0f) - guyHoverWiggle) * Rate(dt, 10f);
                // pointed at: a quick wiggle at home; on the panel (where he is big and the mouse is often over him) a slow lean
                if (!prefs.LessMotion) tilt += perching ? (float)Math.Sin(sec * 3) * 4 * guyHoverWiggle : (float)Math.Sin(sec * 18) * 5 * guyHoverWiggle;

                // where his window goes: his feet land on 'feet' (launcher units), lifted by 'lift'
                var origin = PointToScreen(Point.Empty);
                // in a window he grows and shrinks with it (k: how big the launcher is drawn now, against its usual size)
                float k = fullscreen ? 1f : Math.Max(0.4f, Math.Min(1.6f, scale * rf / baseScale));
                // when perched and stationary on Settings (dance/spin/idle), animate small lifts inside GuyWindow's float transform
                // instead of moving the HWND, eliminating DWM position/bitmap desync jitter
                bool inWinLift = perching && guyPerch >= 0.999f && hopStart < 0 && lift <= 48f;
                float winLift = inWinLift ? 0f : lift;
                float sx = origin.X + rf * (offX + feet.X * scale), sy = origin.Y + rf * (offY + (feet.Y - winLift) * scale);
                if (!perching && !fullscreen)
                {
                    // at home: his feet stay at the same spot of the window's top-left corner, at the window's size;
                    // keep bobbing inside GuyWindow (dy) so it renders with silky sub-pixel interpolation at full monitor Hz
                    sx = origin.X + (GuyWindow.OX + GuyWindow.GuyX + guyWin.GuyW / 2) * baseScale * k;
                    sy = origin.Y + (GuyWindow.OY + GuyWindow.Ground) * baseScale * k;
                }
                if (!fullscreen) size = Math.Min(1.9f, size * k); // (his own window has room for about this much)
                int x = (int)Math.Round(sx - (GuyWindow.GuyX + guyWin.GuyW / 2) * baseScale);
                int y = (int)Math.Round(sy - GuyWindow.Ground * baseScale);
                var pos = new Point(x, y);
                // turning is never instant: he squeezes through a quick turn (about a tenth of a second),
                // and a turn that would last only a frame or two never shows at all (no flicker)
                float wantFace = mirror ? -1f : 1f;
                if (guyPerch < 0.999f || prefs.LessMotion) faceX = wantFace;
                else { float stepF = dt / 0.11f * 2f; faceX += Math.Max(-stepF, Math.Min(stepF, wantFace - faceX)); }
                lastGuyZ = guyPerch;
                float drawDy = perching ? (inWinLift ? -lift * scale * rf / baseScale : 0f) : dy * (fullscreen ? 1f : k);
                // redraw only when something changed
                if (Math.Abs(dx - lastGuyX) < 0.01f && Math.Abs(drawDy - lastGuyY) < 0.01f && Math.Abs(tilt - lastGuyT) < 0.02f && Math.Abs(squash - lastGuyS) < 0.002f
                    && Math.Abs(alpha - lastGuyA) < 0.004f && pos == lastGuyPos && Math.Abs(size - lastGuyZ2) < 0.001f && faceX == lastGuyF && Math.Abs(spin - lastGuySpin) < 0.05f) return;
                lastGuyX = dx; lastGuyY = drawDy; lastGuyT = tilt; lastGuyS = squash; lastGuyA = alpha; lastGuyPos = pos; lastGuyZ2 = size; lastGuyF = faceX; lastGuySpin = spin;
                guyWin.Show(x, y, dx, drawDy, tilt, squash, alpha, size, faceX, spin);
            }
            catch (Exception ex) { guyWinFailed = true; Paths.Log(ex, "box guy window"); try { guyWin.Hide(); } catch { } DropLayers(); }
            finally { lay.Dispose(); }
        }
        float lastGuyZ2, lastGuyF = 9, faceX = 1;

        // ---- partial redraws
        readonly List<Rectangle> dirtyRects = new List<Rectangle>();
        bool dirtyToolbar, dirtyScrollbar, dirtyToast, forceFull, headerChanged;
        double fullUntil; float lastPaintScroll = -1;
        void FullFor(double ms = 450) { fullUntil = Math.Max(fullUntil, clock.Elapsed.TotalMilliseconds + ms); }
        Rectangle ToWin(Rectangle r) { if (rf == 1f) return r; return Rectangle.FromLTRB((int)Math.Floor(r.Left * rf) - 1, (int)Math.Floor(r.Top * rf) - 1, (int)Math.Ceiling(r.Right * rf) + 1, (int)Math.Ceiling(r.Bottom * rf) + 1); }
        void ClearDirty() { dirtyRects.Clear(); dirtyToolbar = dirtyScrollbar = dirtyToast = headerChanged = tileLookChanged = false; }
        void Dirty(RectangleF r)
        {
            dirtyRects.Add(Rectangle.FromLTRB((int)Math.Floor(offX + r.Left * scale) - 2, (int)Math.Floor(offY + r.Top * scale) - 2,
                (int)Math.Ceiling(offX + r.Right * scale) + 2, (int)Math.Ceiling(offY + r.Bottom * scale) + 2));
        }
        // a tile, its glow, shadow, heart and caption
        void DirtyTile(int i)
        {
            if (t > 0.01f) { forceFull = true; return; }
            var r = TileNow(i);
            Dirty(new RectangleF(r.X - 26, Math.Max(GridClipTop - 2, r.Y - 24), r.Width + 52, r.Height + CapH + 48));
        }
        // the detail panel can sit on either side of the tile
        void DirtyInfo()
        {
            int it = infoItem >= 0 ? infoItem : infoPending;
            if (it < 0 || it >= items.Length) { forceFull = true; return; }
            var r = TileNow(it);
            Dirty(new RectangleF(r.X - 340, GridClipTop - 2, r.Width + 680, GridBottom - GridClipTop + 10));
        }

        bool moving, settingsDirty;
        int boilTick; // the last tick of the hand-drawn highlight (Draw.Hug)
        readonly List<RectangleF> chipRects = new List<RectangleF>();
        // hidden games are left off their pack's page too, until "SHOW n HIDDEN" (at the top right of the list) is used
        bool showHiddenRows, overHidToggle; RectangleF hidToggleR;
        bool RowHidden(Pack p, Game g) { return prefs.HiddenGames != null && prefs.HiddenGames.Contains(FavKey(p, g)); }
        bool RowShown(Pack p, int i) { return showHiddenRows || !RowHidden(p, p.Games[i]); }
        int HiddenCount(Pack p) { int n = 0; foreach (var g in p.Games) if (RowHidden(p, g)) n++; return n; }
        // the next row on the page in that direction, skipping hidden ones (-1 above the first, the game count below the last)
        int NextRow(int from, int dir)
        {
            var p = packs[sel]; int i = from + dir;
            while (i >= 0 && i < p.Games.Length && !RowShown(p, i)) i += dir;
            return Math.Max(-1, Math.Min(p.Games.Length, i));
        }
        void ToggleHiddenRows()
        {
            showHiddenRows = !showHiddenRows; Sfx.Play("click");
            if (!showHiddenRows && selGame >= 0 && selGame < packs[sel].Games.Length && !RowShown(packs[sel], selGame)) selGame = -1;
            FullFor(400); Invalidate();
        }
        readonly float[] chipHover = new float[12];
        int overChip = -1;
        double lastIdlePaint;
        static float Rate(float dt, float speed) { return 1f - (float)Math.Exp(-speed * dt * Snap); }
        // how fast everything moves: normal is snappy, Less motion is close to instant
        static float Snap = 1.5f;

        // snappy spring: starts moving immediately and settles in about 0.15 s with a small overshoot
        void Spring(ref float x, ref float v, float target, float dt)
        {
            if (Snap > 100 || (Math.Abs(target - x) < 0.002f && Math.Abs(v) < 0.02f)) { x = target; v = 0; return; }
            const float stiffness = 700f, damping = 34f;
            float left = Math.Min(dt, 0.05f);
            while (left > 0)
            {
                float h = Math.Min(left, 1f / 240f); // small steps keep it stable on any refresh rate
                v += ((target - x) * stiffness - v * damping) * h;
                x += v * h;
                left -= h;
            }
            moving = true;
        }
        void Ease(ref float v, float target, float k, float eps)
        {
            if (Math.Abs(target - v) <= eps) { v = target; return; }
            v += (target - v) * k;
            moving = true;
        }

        // tiles appear one after another (by their place in the grid), when the launcher opens or the view changes
        float IntroP(int slot) { if (prefs.LessMotion) return 1f; return Draw.Clamp01((float)(clock.Elapsed.TotalMilliseconds - introBase - Math.Min(Math.Max(slot, 0), 20) * introStep * 0.5f) / 220f); }

        // ---------- painting ----------
        // ---- the frame is drawn into a picture kept in memory that Windows can copy straight to the screen.
        // GDI+ draws into a plain memory picture several times faster than through a Windows drawing handle, which
        // is what Windows Forms' own double buffering gave it; at 1440p full screen that was about half of each frame.
        bool dibOn = !IsMono && Environment.GetEnvironmentVariable("JBPL_OLDPAINT") != "1";
        IntPtr dibDc, dibBmp, dibOld; Bitmap dibPic; int dibW, dibH; Region paintRgn;
        D2DCore card; bool lastCard; // drawing on the graphics card
        bool EnsureDib()
        {
            int w = Math.Max(1, (int)Math.Ceiling(ClientSize.Width / rf)), h = Math.Max(1, (int)Math.Ceiling(ClientSize.Height / rf));
            if (dibPic != null && dibW == w && dibH == h) return true;
            FreeBackDib();
            IntPtr sdc = Native.GetDC(IntPtr.Zero);
            try
            {
                var bi = new Native.BIH { biSize = 40, biWidth = w, biHeight = -h, biPlanes = 1, biBitCount = 32 };
                IntPtr bits; dibBmp = Native.CreateDib(sdc, ref bi, 0, out bits, IntPtr.Zero, 0);
                if (dibBmp == IntPtr.Zero || bits == IntPtr.Zero) return false;
                dibDc = Native.CreateCompatibleDC(sdc); dibOld = Native.SelectObject(dibDc, dibBmp);
                dibPic = new Bitmap(w, h, w * 4, PixelFormat.Format32bppPArgb, bits);
                dibW = w; dibH = h;
                forceFull = true; // a new picture starts empty: the first frame on it is a whole one
                return true;
            }
            finally { Native.ReleaseDC(IntPtr.Zero, sdc); }
        }
        void FreeBackDib()
        {
            if (dibPic != null) { dibPic.Dispose(); dibPic = null; }
            if (dibDc != IntPtr.Zero) { Native.SelectObject(dibDc, dibOld); Native.DeleteDC(dibDc); dibDc = IntPtr.Zero; }
            if (dibBmp != IntPtr.Zero) { Native.DeleteObject(dibBmp); dibBmp = IntPtr.Zero; }
            dibW = dibH = 0;
        }
        void DibFailed(Exception ex)
        {
            Paths.Log(ex, "fast drawing"); Paths.Trace("fast drawing off: " + ex.Message);
            dibOn = false; FreeBackDib();
            SetStyle(ControlStyles.OptimizedDoubleBuffer, true); SetStyle(ControlStyles.Opaque, false);
            Invalidate();
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            // a paint asked for in the middle of a click in Settings (RepaintAll) would find the Settings layer's view
            // swapped in, and drew the launcher behind the panel at that view's size (bigger, at Big and Chonky) until
            // the next frame: it is drawn from the main view, like every other frame
            if (layerSave != null) { InMain(() => OnPaintMain(e)); return; }
            OnPaintMain(e);
        }
        void OnPaintMain(PaintEventArgs e)
        {
            long p0 = profOn ? Stopwatch.GetTimestamp() : 0;
            RetryCard();
            if (card != null && card.Ok && Opacity >= 0.999 && !controlsShown && clock.Elapsed.TotalMilliseconds > gdiUntil)
            {
                if (PaintOnCard(e.ClipRectangle)) { if (profOn) { profPaint += (Stopwatch.GetTimestamp() - p0) * 1000.0 / Stopwatch.Frequency; profPaints++; } return; }
            }
            else if (lastCard) { lastCard = false; forceFull = true; } // the old way draws everything once after the card
            if (dibOn)
            {
                try
                {
                    if (!EnsureDib()) throw new Exception("no memory picture");
                    var wc = e.ClipRectangle; // window pixels; the frame may be drawn smaller (rf)
                    var cl0 = rf == 1f ? wc : Rectangle.FromLTRB((int)Math.Floor(wc.Left / rf) - 1, (int)Math.Floor(wc.Top / rf) - 1, (int)Math.Ceiling(wc.Right / rf) + 1, (int)Math.Ceiling(wc.Bottom / rf) + 1);
                    var clip = Rectangle.Intersect(cl0, new Rectangle(0, 0, dibW, dibH));
                    if (forceFull) clip = new Rectangle(0, 0, dibW, dibH);
                    if (rf != 1f && paintRgn != null) { paintRgn.Dispose(); paintRgn = null; } // (the exact spots are in window pixels)
                    if (clip.Width <= 0 || clip.Height <= 0) return;
                    using (var bg = Gfx.Open(dibPic))
                    {
                        if (paintRgn != null && !forceFull) { bg.SetClip(paintRgn, CombineMode.Replace); bg.SetClip(clip, CombineMode.Intersect); } else bg.SetClip(clip);
                        if (paintRgn != null) { paintRgn.Dispose(); paintRgn = null; }
                        try { PaintCore(bg, clip); }
                        catch (Exception ex2)
                        {
                            Paths.Log(ex2, "paint");
                            if (!lite) { lite = true; DropLayers(); }
                            try { bg.ResetTransform(); bg.Clear(C.Bg); } catch { }
                        }
                    }
                    Native.GdiFlush();
                    // to the screen: the processor's picture is copied in (with a graphics card everything is drawn there instead)
                    {
                        IntPtr hdc = e.Graphics.GetHdc();
                        try
                        {
                            if (rf == 1f) Native.BitBlt(hdc, clip.X, clip.Y, clip.Width, clip.Height, dibDc, clip.X, clip.Y, 0x00CC0020); // SRCCOPY
                            else
                            {
                                Native.SetStretchBltMode(hdc, 4); // HALFTONE: smooth stretching
                                Native.StretchBlt(hdc, (int)(clip.X * rf), (int)(clip.Y * rf), (int)Math.Ceiling(clip.Width * rf), (int)Math.Ceiling(clip.Height * rf), dibDc, clip.X, clip.Y, clip.Width, clip.Height, 0x00CC0020);
                            }
                        }
                        finally { e.Graphics.ReleaseHdc(hdc); }
                    }
                    if (profOn) { profPaint += (Stopwatch.GetTimestamp() - p0) * 1000.0 / Stopwatch.Frequency; profPaints++; }
                    return;
                }
                catch (Exception ex) { DibFailed(ex); return; }
            }
            try { PaintCore(e.Graphics, e.ClipRectangle); if (profOn) { profPaint += (Stopwatch.GetTimestamp() - p0) * 1000.0 / Stopwatch.Frequency; profPaints++; } }
            catch (Exception ex)
            {
                Paths.Log(ex, "paint");
                if (!lite) { lite = true; DropLayers(); } // fall back to the simplest drawing
                try { e.Graphics.ResetTransform(); e.Graphics.Clear(C.Bg); } catch { }
            }
        }

        bool firstPaintLogged;
        // hardware acceleration on or off (Settings remembers it, Ctrl+Shift+G is for this run only)
        bool noGpu; // no graphics card could be used here
        void SwitchCard(bool on, bool remember)
        {
            string msg;
            cardRetries = 0; cardRetryAt = 0;
            if (!on) { if (card != null) { card.Dispose(); card = null; } cardRetryAt = 0; lastCard = false; msg = "Hardware acceleration off: the processor draws"; }
            else
            {
                if (card == null)
                {
                    card = new D2DCore(Handle);
                    if (card.Ok) card.Prepare(ClientSize.Width, ClientSize.Height);
                    if (!card.Ok) { card.Dispose(); card = null; noGpu = true; msg = "No graphics card found: the processor keeps drawing"; on = false; remember = false; }
                    else msg = "Hardware acceleration on: the graphics card draws";
                }
                else msg = "Hardware acceleration on: the graphics card draws";
            }
            if (remember) { prefs.NoCard = !on; prefs.Save(); }
            if (settingsOpen) Msg(msg + ".", card != null); else ShowToast(msg + " (Ctrl+Shift+G to switch)");
            Paths.Trace(card != null ? "hardware acceleration on" : "hardware acceleration off");
            forceFull = true; FullFor(300); settingsDirty = true; panelSnapStale = true; Invalidate();
        }

        // one frame drawn by the graphics card; false: the card gave up, the old way takes over
        int cardErrors;
        // when the card gives up in the middle of a run (a resize to full screen the driver refused, a reset, a run of
        // errors), the processor draws for a moment and the card is tried again a few seconds later, up to three times
        // and then less and less often (5, 10, 20 seconds, then every 30), so a hiccup never leaves hardware acceleration
        // off for the rest of the run. Settings keeps showing it on meanwhile; it is never turned off in Settings this way
        int cardRetries; double cardRetryAt, cardBackAt;
        void CardGaveUp(string why)
        {
            Paths.Trace("Direct2D drawing off: " + why + " (trying the graphics card again shortly)");
            if (card != null) { card.Dispose(); card = null; }
            forceFull = true; Invalidate();
            if (!prefs.NoCard) cardRetryAt = clock.Elapsed.TotalMilliseconds + CardRetryWait();
        }
        double CardRetryWait() { return cardRetries < 1 ? 2500 : cardRetries < 4 ? 5000 * (1 << (cardRetries - 1)) : 30000; }
        // what Settings shows: on while the card draws, and while it is only paused and about to be tried again
        bool CardOnForSettings { get { return card != null || (cardRetryAt > 0 && !prefs.NoCard); } }
        void RetryCard()
        {
            if (card != null || cardRetryAt <= 0 || prefs.NoCard || clock.Elapsed.TotalMilliseconds < cardRetryAt) return;
            cardRetryAt = 0; cardRetries++; cardErrors = 0;
            var c = new D2DCore(Handle);
            if (c.Ok) c.Prepare(ClientSize.Width, ClientSize.Height);
            if (c.Ok) { card = c; cardBackAt = clock.Elapsed.TotalMilliseconds; lastCard = false; forceFull = true; Paths.Trace("Direct2D drawing back on (try " + cardRetries + ")"); Invalidate(); settingsDirty = true; }
            else { Paths.Trace("Direct2D drawing still not working: " + c.Why); c.Dispose(); cardRetryAt = clock.Elapsed.TotalMilliseconds + CardRetryWait(); }
        }
        bool PaintOnCard(Rectangle clip)
        {
            if (card.InFrame) return true; // a frame is already being drawn (asked again from inside it)
            bool fresh;
            if (!card.Begin(ClientSize.Width, ClientSize.Height, out fresh)) { CardGaveUp(card.Why); return false; }
            var full = new Rectangle(0, 0, ClientSize.Width, ClientSize.Height);
            if (fresh || !lastCard || forceFull) clip = full; // what is on the card's screen is old: all of it is drawn
            clip = Rectangle.Intersect(clip, full);
            if (paintRgn != null) { paintRgn.Dispose(); paintRgn = null; }
            var g = new Gfx(card);
            g.SetClip(clip); g.BaseDepth = 1;
            bool frameOk = true;
            try { PaintCore(g, clip); }
            catch (Exception ex)
            {
                frameOk = false;
                Paths.Log(ex, "card paint");
                if (++cardErrors > 3) { g.PopTo(0); bool l0; card.End(out l0); CardGaveUp("errors in a row: " + ex.Message); return false; }
            }
            g.PopTo(0);
            bool lost;
            if (!card.End(out lost)) { CardGaveUp(card.Why); return false; }
            if (lost) { forceFull = true; Invalidate(); }
            else if (frameOk) cardErrors = 0; // errors only count when they come one after another
            if (cardRetries > 0 && clock.Elapsed.TotalMilliseconds - cardBackAt > 60000) cardRetries = 0; // a good minute: the three tries are there again
            lastCard = true;
            return true;
        }

        void PaintCore(Gfx g0, Rectangle clipRect)
        {
            if (inSizeMove && sizeSnap != null)
            {
                // mid-drag: the last picture as it is, and the launcher color around it (never black)
                var sg = g0; sg.ResetTransform();
                sg.CompositingMode = CompositingMode.SourceCopy;
                sg.DrawImageUnscaled(sizeSnap, 0, 0);
                using (var b = new SolidBrush(C.Bg))
                {
                    if (ClientSize.Width > sizeSnap.Width) sg.FillRectangle(b, sizeSnap.Width, 0, ClientSize.Width - sizeSnap.Width, ClientSize.Height);
                    if (ClientSize.Height > sizeSnap.Height) sg.FillRectangle(b, 0, sizeSnap.Height, ClientSize.Width, ClientSize.Height - sizeSnap.Height);
                }
                sg.CompositingMode = CompositingMode.SourceOver;
                return;
            }
            // a tile picture made last frame may have been drawn only inside a small dirty spot (like a confetti piece),
            // leaving bits of the new picture over the old one: redraw everything once so every tile matches
            if (buildsThisFrame > 0) { FullFor(120); Invalidate(); }
            buildsThisFrame = 0;
            if (buildsPending) { buildsPending = false; FullFor(120); } // keep drawing until every tile has its new picture
            if (!firstPaintLogged) { firstPaintLogged = true; Paths.Trace("first frame drawn"); }
            var g = g0;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAlias;
            g.InterpolationMode = InterpolationMode.Bilinear;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.CompositingQuality = CompositingQuality.HighSpeed;

            if (settingsAnim > 0f && g.OnCard)
            {
                // Settings on the graphics card: the launcher itself is drawn under the panel (about a millisecond),
                // so opening Settings does not stall on a full screen still picture first
                ApplyView(g);
                RenderScene(g);
                g.ResetTransform(); ApplyView(g);
                DrawSettingsLayer(g);
                DrawTour(g, true);
                DrawQuitLayer(g);
                return;
            }
            if (settingsAnim > 0f && bgSharp == null) TakeSnapshot(); // the processor draws Settings: a still picture underneath, made once
            if (settingsAnim > 0f && bgSharp != null)
            {
                // Settings: a still picture of the launcher sits underneath and only a dark layer fades over it.
                // (The old way redrew the whole live launcher and blended a full screen blurred picture on
                // every frame of the fade, three full screen passes, which is what made it lag at full screen.)
                g.ResetTransform();
                g.InterpolationMode = InterpolationMode.NearestNeighbor;
                if (!IsMono) g.CompositingMode = CompositingMode.SourceCopy;
                g.DrawImageUnscaled(bgSharp, 0, 0);
                g.CompositingMode = CompositingMode.SourceOver;
                g.InterpolationMode = InterpolationMode.Bilinear;
                ApplyView(g);
                DrawSettingsLayer(g);
                DrawTour(g, true);
                DrawQuitLayer(g); // a question asked from Settings (like removing a pack) sits on top
                return;
            }

            ApplyView(g);
            var sw = Stopwatch.StartNew();
            RenderScene(g);
            WatchFrameTime(sw.Elapsed.TotalMilliseconds, clipRect);
            PerfFrame(sw.Elapsed.TotalMilliseconds, clipRect.Width >= ClientSize.Width * 0.9f && clipRect.Height >= ClientSize.Height * 0.9f);
        }

        // ---- automatic "lite" mode for slow PCs: if full frames are too slow, drop the costly effects
        bool autoLite = Environment.GetEnvironmentVariable("JBPL_LITE") == "1";
        bool lite { get { return autoLite || (prefs != null && prefs.LessMotion); } set { autoLite = value; } }
        int slowFrames, fastFrames; double heavyAt = -1e9;
        void WatchFrameTime(double ms, Rectangle clip)
        {
            if (lite) return;
            bool full = clip.Width >= ClientSize.Width * 0.9f && clip.Height >= ClientSize.Height * 0.9f;
            if (!full || SinceShown < 1500) return; // ignore partial repaints and the first frames
            // frames that make tile pictures, or right after switching views or full screen, are slow on purpose:
            // they must not push the launcher into the plain mode for good
            if (buildsThisFrame > 0 || buildsPending || clock.Elapsed.TotalMilliseconds - heavyAt < 1500) return;
            if (ms > 28) slowFrames++; else fastFrames++;
            if (slowFrames >= 45 && slowFrames > fastFrames) GoLite("drawing too slow");
            if (fastFrames > 600) { fastFrames = 0; slowFrames = 0; }
        }

        // the whole frame (animations, drawing and copying to the screen), not only the drawing: on a weak laptop
        // (a Celeron, say) the copying and the rest can be the slow part. Under about 30 frames a second most of
        // the time, the costly decoration goes (confetti, twinkles, chasing bulbs, backdrop detail) so movement stays smooth.
        int wholeSlow, wholeFast;
        void WatchWholeFrame(double ms)
        {
            if (lite || SinceShown < 2500 || settingsAnim > 0f) return;
            if (buildsThisFrame > 0 || buildsPending || clock.Elapsed.TotalMilliseconds - heavyAt < 1500) return;
            if (ms > 30) wholeSlow++; else if (ms > 8) wholeFast++; // tiny frames (a blinking spot) say nothing about speed
            if (wholeSlow >= 60 && wholeSlow > wholeFast) GoLite("whole frames " + frameMsAvg.ToString("0") + " ms");
            if (wholeSlow + wholeFast > 500) { wholeSlow = wholeFast = 0; }
        }
        void GoLite(string why)
        {
            if (lite) return;
            lite = true; DropLayers(); toolCacheKey = null; FullFor(300);
            Paths.Trace("plain mode: " + why);
            ShowToast("Lighter effects on, so this PC stays smooth");
        }

        void DropLayers()
        {
            if (bgLayer != null) { bgLayer.Dispose(); bgLayer = null; }
            if (backdropTex != null) { backdropTex.Dispose(); backdropTex = null; backdropKey = null; }
            if (decorStrip != null) { decorStrip.Dispose(); decorStrip = null; decorStripKey = null; }
            if (headerBg != null) { headerBg.Dispose(); headerBg = null; }
            if (headerStripes != null) { headerStripes.Dispose(); headerStripes = null; }
            if (guySmall != null) { guySmall.Dispose(); guySmall = null; }
            if (titleLayer != null) { titleLayer.Dispose(); titleLayer = null; }
            if (guyGlow != null) { guyGlow.Dispose(); guyGlow = null; }
            if (bulbYellow != null) { foreach (var bb in bulbYellow.Concat(bulbCream)) bb.Dispose(); bulbYellow = bulbCream = null; }
            if (bulbFestive != null) { foreach (var row in bulbFestive) foreach (var bb in row) bb.Dispose(); bulbFestive = null; }
        }

        Bitmap bgLayer;
        void RenderScene(Gfx g)
        {
            if (profOn) { if (!profSw.IsRunning) profSw.Start(); profLast = profSw.Elapsed.TotalMilliseconds; }
            if (g.OnCard)
            {
                // on the card the background is simply drawn (a full window picture copied every frame cost more)
                g.Clear(C.Bg);
                if (!lite) DrawBackdrop(g);
            }
            else if (bgLayer == null)
            {
                // covers the whole window (in fullscreen, also the space beside the launcher)
                bgLayer = new Bitmap(Math.Max(1, ClientSize.Width), Math.Max(1, ClientSize.Height), PixelFormat.Format32bppPArgb);
                using (var bg = Gfx.Open(bgLayer))
                {
                    bg.Clear(C.Bg);
                    bg.SmoothingMode = SmoothingMode.AntiAlias;
                    bg.TranslateTransform(offX, offY);
                    bg.ScaleTransform(scale, scale);
                    if (!lite) DrawBackdrop(bg);
                }
            }
            if (!g.OnCard)
            {
                var st = g.Save();
                g.ResetTransform();
                var im = g.InterpolationMode;
                g.InterpolationMode = InterpolationMode.NearestNeighbor;
                // the background covers everything, so it is copied straight in instead of blended
                // (much faster at full screen); Mono's drawing library mishandles this, so only on Windows
                if (!IsMono) g.CompositingMode = CompositingMode.SourceCopy;
                g.DrawImageUnscaled(bgLayer, 0, 0);
                g.CompositingMode = CompositingMode.SourceOver;
                g.InterpolationMode = im;
                g.Restore(st);
            }
            DrawConfetti(g);
            DrawTwinkles(g);
            Prof(0);
            float te = Draw.EaseInOut(t);
            if (t < 1f) { DrawGrid(g, te); Prof(1); DrawToolbar(g); DrawInfoPanel(g); DrawCatPanel(g); Prof(2); }
            if (t > 0f)
            {
                if (Math.Abs(packSlide) > 0.004f)
                {
                    // the new pack slides in from the side it came from (solid, no see-through: cheap)
                    var st0 = g.Save();
                    g.TranslateTransform(packSlide * 90, 0);
                    DrawDetail(g, te);
                    g.Restore(st0);
                }
                else DrawDetail(g, te);
                DrawPackFlip(g, te);
            }
            DrawFooter(g);
            DrawToast(g);
            // the header is drawn only when this frame's update area reaches it (frames where only the tiles move skip it)
            if (g.IsVisible(new RectangleF(-ExtX, -2, W + 2 * ExtX, HeaderH + 14))) DrawHeader(g);
            Prof(3);
            DrawUiFocus(g);
            DrawDetailFocus(g);
            DrawTour(g); // in the main view's own coordinates, so the spotlight sits right on what it points at
            // the cards: each grows with the Text size only as far as it still fits the window (skip view setup while closed)
            ViewSave sv = null;
            if (pollOpen) try { sv = EnterLayer(g, NeedPoll); DrawPoll(g); } finally { LeaveLayer(g, sv); }
            if (queueOpen || clock.Elapsed.TotalMilliseconds - queueClosedAt < CardOutMs) try { sv = EnterLayer(g, NeedQueue); DrawQueueList(g); } finally { LeaveLayer(g, sv); }
            if (nextOpen) try { sv = EnterLayer(g, NeedNext); DrawNext(g); } finally { LeaveLayer(g, sv); }
            if (moreOpen) try { sv = EnterLayer(g, NeedMore); DrawMore(g); } finally { LeaveLayer(g, sv); }
            if (updOpen) try { sv = EnterLayer(g, NeedUpd); DrawUpdateCard(g); } finally { LeaveLayer(g, sv); }
            if (recapOpen) try { sv = EnterLayer(g, NeedRecap); DrawRecap(g); } finally { LeaveLayer(g, sv); }
            if (welcPage >= 0) try { sv = EnterLayer(g, NeedWelc); DrawWelcome(g); } finally { LeaveLayer(g, sv); }
            DrawParticles(g);
            DrawOsk(g);
            DrawVote(g);
            DrawWinners(g);
            if (gsOpen) try { sv = EnterLayer(g, NeedGs); DrawGameSettings(g); } finally { LeaveLayer(g, sv); }
            if (helpOpen) try { sv = EnterLayer(g, NeedHelp); DrawHelp(g); } finally { LeaveLayer(g, sv); }
            DrawQuitLayer(g);
        }
        // the room each card needs: its box and a margin around it
        SizeF NeedPoll { get { return new SizeF(PollBoxW + 40, PollBoxH + 24); } }
        SizeF NeedQueue { get { return new SizeF(600, queueH + 32); } }
        SizeF NeedNext { get { return new SizeF(560, 386); } }
        SizeF NeedMore { get { return new SizeF(680, moreH + 40); } }
        SizeF NeedUpd { get { return new SizeF(640, updH + 40); } }
        SizeF NeedRecap { get { return new SizeF(730, recapH + 24); } }
        SizeF NeedWelc { get { return new SizeF(680, welcH + 28); } }
        SizeF NeedHelp { get { return new SizeF(HelpW + 40, HelpH + 20); } }
        SizeF NeedQuit { get { return new SizeF(480, 500); } }
        SizeF NeedSettings { get { return new SizeF(880 + 20, 10 + 560 + 10); } } // the panel and the least margin it keeps (see ModalR)
        void DrawQuitLayer(Gfx g) { if (!quitAsk) return; ViewSave sv = null; try { sv = EnterLayer(g, NeedQuit); DrawQuitAsk(g); } finally { LeaveLayer(g, sv); } }
        void DrawSettingsLayer(Gfx g) { ViewSave sv = null; try { sv = EnterLayer(g, NeedSettings); DrawSettings(g); } finally { LeaveLayer(g, sv); } }
        // the card on top, for the mouse: clicks and hovering are worked out in that card's view
        SizeF TopNeed()
        {
            if (quitAsk) return NeedQuit;
            if (helpOpen) return NeedHelp;
            if (gsOpen) return NeedGs;
            if (settingsOpen) return NeedSettings;
            if (welcPage >= 0) return NeedWelc;
            if (recapOpen) return NeedRecap;
            if (MoreUp) return NeedMore;
            if (updOpen) return NeedUpd;
            if (NextUp) return NeedNext;
            if (queueOpen) return NeedQueue;
            if (pollOpen) return NeedPoll;
            return SizeF.Empty;
        }
        IDisposable TopLayer() { var n = TopNeed(); return n.IsEmpty ? NoLayer : UseLayer(n.Width, n.Height); }

        // "Leave the launcher?" box, opened by B on the main screen of a controller
    }
}
