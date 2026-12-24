// The toolbar and the detail panel beside a tile.

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace JackboxPartyLauncher
{
    partial class Launcher
    {
        // ---- toolbar: PACKS / GAMES, ALL / FAVORITES / RECENT, players, SURPRISE ME
        float TH(string k) { float v; return toolHover.TryGetValue(k, out v) ? v : 0; }
        static readonly string[] ToolKeys = new[] { "view0", "view1", "f0", "f1", "f2", "minus", "plus", "surprise", "cat", "any", "all" }
            .Concat(GameInfo.BaseTags.Select(x => "t:" + x)).ToArray();
        bool overThumb; string overCatChip;
        float viewVel, filterVel, sortVel, guyJump = -1, sfxHover; bool overSfx;
        // damped spring, stepped in small pieces so it behaves the same at any frame rate; true while moving
        static bool Bouncy(ref float x, ref float v, float target, float dt)
        {
            if (Snap > 100) { bool ch = x != target; x = target; v = 0; return ch; }
            if (Math.Abs(x - target) < 0.001f && Math.Abs(v) < 0.01f) { x = target; v = 0; return false; }
            float rem = Math.Min(dt, 0.1f);
            while (rem > 0)
            {
                float h = Math.Min(rem, 1f / 240f); rem -= h;
                v += ((target - x) * 380f - v * 24f) * h;
                x += v * h;
            }
            return true;
        }
        // hover detail panel
        int infoPending = -1, infoItem = -1; double infoSince; float infoAnim; bool padNav;
        // controller
        int padIndex = -1; double padScanAt; ushort padPrev; bool padConnected;
        Keys padHeld = Keys.None; double padRepeatAt; byte ltPrev, rtPrev; int rxHeld; double rxRepeatAt;

        bool fromPad;
        void PadKey(Keys k)
        {
            var m = Message.Create(Handle, 0x0100, IntPtr.Zero, IntPtr.Zero);
            fromPad = true;
            try { ProcessCmdKey(ref m, k); } finally { fromPad = false; }
        }

        void PollPad(double now)
        {
            if (hiddenForGame || closing || launching) return;
            Pad.State st;
            ushort vb; bool virt = RemoteVirtual(now, out vb);
            if (virt) { st = new Pad.State { Buttons = vb }; goto haveState; } // the phone remote works even when another window is in front
            if (Form.ActiveForm != this) { padHeld = Keys.None; return; } // only the window players are using listens
            if (padIndex < 0)
            {
                if (now < padScanAt) return;
                padScanAt = now + 2000; // looking for a controller is slow, so only every 2 seconds
                for (int i = 0; i < 4; i++) if (Pad.Read(i, out st)) { padIndex = i; padPrev = st.Buttons; padConnected = true; Paths.Trace("controller " + i + " connected"); PadIsSony = DetectSony(); toolCacheKey = null; break; }
                return;
            }
            if (!Pad.Read(padIndex, out st)) { padIndex = -1; padConnected = false; padScanAt = now + 1000; return; }
            haveState:
            ushort b = st.Buttons, pressed = (ushort)(b & ~padPrev), released = (ushort)(padPrev & ~b);
            padPrev = b;
            // directions: d-pad or left stick, repeating while held
            const int dead = 16000;
            Keys dir = Keys.None;
            if ((b & Pad.Up) != 0 || st.LY > dead) dir = Keys.Up;
            else if ((b & Pad.Down) != 0 || st.LY < -dead) dir = Keys.Down;
            else if ((b & Pad.Left) != 0 || st.LX < -dead) dir = Keys.Left;
            else if ((b & Pad.Right) != 0 || st.LX > dead) dir = Keys.Right;
            // the tour takes the controller to itself: A or right goes on, left or LB goes back, B skips it
            if (tourStep >= 0)
            {
                if (dir != padHeld)
                {
                    padHeld = dir;
                    if (dir == Keys.Right) { PadNav(); TourPress("next"); } else if (dir == Keys.Left) { PadNav(); TourPress("back"); }
                }
                if ((pressed & (Pad.A | Pad.RB)) != 0) { PadNav(); TourPress("next"); }
                else if ((pressed & Pad.LB) != 0) { PadNav(); TourPress("back"); }
                else if ((pressed & Pad.B) != 0) { PadNav(); TourPress("skip"); }
                xDownAt = yDownAt = startDownAt = selectDownAt = lbDownAt = rbDownAt = 0; xUsed = yUsed = startUsed = selectUsed = lbUsed = rbUsed = lbRbUsed = true;
                rxHeld = 0; rzHeld = 0; ltPrev = st.LT; rtPrev = st.RT; return;
            }
            // the Controls page takes the controller to itself. Only its own parts work: the two pages (left / right,
            // LB / RB), the links (up / down to pick What's new? or Yun Valenzuela, A to open) and B to close. Every other
            // button, trigger and stick does nothing while it is up, and holds started before it opened are dropped
            if (helpOpen)
            {
                if (dir != padHeld)
                {
                    padHeld = dir;
                    if (dir != Keys.None) { PadNav(); HelpPress(dir == Keys.Up || dir == Keys.Down, dir == Keys.Down, false, dir == Keys.Left ? -1 : dir == Keys.Right ? 1 : 0); }
                }
                if ((pressed & Pad.LB) != 0) HelpPress(false, false, false, -1);
                else if ((pressed & Pad.RB) != 0) HelpPress(false, false, false, 1);
                else if ((pressed & Pad.A) != 0) { if (helpFocus != 0) HelpPress(false, false, true); }
                else if ((pressed & Pad.B) != 0) ToggleHelp();
                xDownAt = yDownAt = startDownAt = selectDownAt = lbDownAt = rbDownAt = 0; xUsed = yUsed = startUsed = selectUsed = lbUsed = rbUsed = lbRbUsed = true;
                rxHeld = 0; rzHeld = 0; ltPrev = st.LT; rtPrev = st.RT; return;
            }
            if (dir != padHeld)
            {
                padHeld = dir;
                if (dir != Keys.None)
                {
                    // nothing picked yet in the grid (just started, or after switching Packs / Games): the first press
                    // only lights up the first tile, without moving (a move would land on the second row)
                    bool justPicked = !Detail && !settingsOpen && !oskOpen && !quitAsk && !catOpen && !helpOpen && uiFocus == null && focusTile < 0;
                    PadNav();
                    if (!(justPicked && focusTile >= 0)) PadKey(dir); else Sfx.Play("hover");
                    padRepeatAt = now + 380;
                }
            }
            else if (dir != Keys.None && now >= padRepeatAt) { PadKey(dir); padRepeatAt = now + 110; }
            // right stick scrolls the grid
            // right stick left / right changes the player count (hold to keep stepping)
            int rx = 0;
            bool lbHeld = (st.Buttons & Pad.LB) != 0 && lbDownAt > 0;
            // the stick only reaches the grid when nothing is over it: not the Controls page, a menu, the keyboard,
            // the quit question or any card (it used to change the player count behind the Controls page)
            bool gridFree = !Detail && !settingsOpen && !helpOpen && !quitAsk && !voteAsk && !catOpen && !oskOpen && !OverlayUp;
            if (gridFree && !lbHeld && Math.Abs((int)st.RX) > 20000 && Math.Abs((int)st.RX) > Math.Abs((int)st.RY)) rx = st.RX > 0 ? 1 : -1;
            if (rx != rxHeld) { rxHeld = rx; if (rx != 0) { PadNav(); SetPlayers(players + rx); rxRepeatAt = now + 450; } }
            else if (rx != 0 && now >= rxRepeatAt) { SetPlayers(players + rx); rxRepeatAt = now + 220; }
            if (gridFree && rx == 0 && !lbHeld && Math.Abs((int)st.RY) > 9000)
                scrollTarget = Math.Max(0, Math.Min(MaxScroll(), scrollTarget - st.RY / 32768f * 14f));
            // LB held + right stick up or down: bigger or smaller tiles (hold to keep stepping)
            int rz = gridFree && lbHeld && Math.Abs((int)st.RY) > 20000 ? (st.RY > 0 ? 1 : -1) : 0;
            if (rz != rzHeld) { rzHeld = rz; if (rz != 0) { lbUsed = true; PadNav(); ResizeTiles(rz); rzRepeatAt = now + 450; } }
            else if (rz != 0 && now >= rzRepeatAt) { ResizeTiles(rz); rzRepeatAt = now + 260; }
            bool selectWaiting = (selectDownAt > 0 && !selectUsed && (st.Buttons & Pad.Back) != 0) || (startDownAt > 0 && !startUsed && (st.Buttons & Pad.Start) != 0)
                || (xDownAt > 0 && !xUsed && (st.Buttons & Pad.X) != 0) || (yDownAt > 0 && !yUsed && (st.Buttons & Pad.Y) != 0); // SELECT held: keep checking, nothing new is pressed meanwhile
            if (pressed == 0 && released == 0 && !selectWaiting && !(st.LT > 120 && ltPrev <= 120) && !(st.RT > 120 && rtPrev <= 120)) { ltPrev = st.LT; rtPrev = st.RT; return; }
            if (gsOpen && !quitAsk)
            {
                PadNav();
                if ((pressed & Pad.B) != 0) CloseGameSettings();
                else if ((pressed & Pad.A) != 0) GsKey(Keys.Enter);
                else if ((pressed & Pad.Up) != 0) GsKey(Keys.Up);
                else if ((pressed & Pad.Down) != 0) GsKey(Keys.Down);
                else if ((pressed & (Pad.Left | Pad.LB)) != 0) GsKey(Keys.Left);
                else if ((pressed & (Pad.Right | Pad.RB)) != 0) GsKey(Keys.Right);
                lbDownAt = rbDownAt = 0; lbUsed = rbUsed = true; ltPrev = st.LT; rtPrev = st.RT; return;
            }
            if (pollOpen && !quitAsk) { PadNav(); PollPad(pressed); lbDownAt = rbDownAt = 0; lbUsed = rbUsed = true; ltPrev = st.LT; rtPrev = st.RT; return; }
            if ((welcPage >= 0 || recapOpen) && !quitAsk)
            {
                PadNav();
                if ((pressed & Pad.A) != 0) PadKey(Keys.Enter); else if ((pressed & Pad.B) != 0) PadKey(Keys.Escape);
                xDownAt = yDownAt = lbDownAt = rbDownAt = 0; lbUsed = rbUsed = true; ltPrev = st.LT; rtPrev = st.RT; return;
            }
            if (MoreUp && !quitAsk)
            {
                PadNav();
                if ((pressed & Pad.A) != 0) PadKey(Keys.Enter); else if ((pressed & Pad.B) != 0) PadKey(Keys.Escape); else if ((pressed & Pad.X) != 0) PadKey(Keys.Q);
                xDownAt = yDownAt = lbDownAt = rbDownAt = 0; lbUsed = rbUsed = true; ltPrev = st.LT; rtPrev = st.RT; return;
            }
            if (updOpen && !quitAsk)
            {
                PadNav();
                if ((pressed & Pad.A) != 0) PadKey(Keys.Enter); else if ((pressed & Pad.B) != 0) PadKey(Keys.Escape);
                xDownAt = yDownAt = lbDownAt = rbDownAt = 0; lbUsed = rbUsed = true; ltPrev = st.LT; rtPrev = st.RT; return;
            }
            if (((NextUp) || queueOpen) && !quitAsk)
            {
                PadNav();
                if ((pressed & Pad.A) != 0) PadKey(Keys.Enter); else if ((pressed & Pad.B) != 0) PadKey(Keys.Escape);
                else if (queueOpen && (pressed & Pad.Back) != 0) { ToggleQueueList(); selectDownAt = 0; selectUsed = true; } // tapping View again closes the queue
                else if (queueOpen && (pressed & Pad.X) != 0) PadKey(Keys.Delete);                 // remove the highlighted game
                else if (queueOpen && (pressed & Pad.LB) != 0) PadKey(Keys.Control | Keys.Up);     // move it earlier
                else if (queueOpen && (pressed & Pad.RB) != 0) PadKey(Keys.Control | Keys.Down);   // move it later
                xDownAt = yDownAt = lbDownAt = rbDownAt = 0; lbUsed = rbUsed = true;
                ltPrev = st.LT; rtPrev = st.RT; return;
            }
            PadNav();
            if (quitAsk && (pressed & Pad.A) != 0) AnswerQuit(true); // exit box: A leaves, B stays
            else if ((pressed & Pad.A) != 0) PadKey(Keys.Enter);
            if ((pressed & Pad.B) != 0)
            {
                // B on the main screen with nothing left to back out of: offer to leave
                if (!quitAsk && !Detail && !settingsOpen && !spinning && !catOpen && uiFocus == null && query.Length == 0 && !searchFocused) AskQuitOrRecap();
                else PadKey(Keys.Escape);
            }
            if (oskOpen)
            {
                if ((pressed & Pad.X) != 0) OskPress(OskBack);  // backspace
                if ((pressed & Pad.Y) != 0 && OskText.Length > 0) { OskSet(""); Sfx.Play("tick"); } // clear
                lbDownAt = rbDownAt = 0; lbUsed = rbUsed = true; ltPrev = st.LT; rtPrev = st.RT; return;
            }
            if (settingsOpen)
            {
                // LB + RB together: toggle fullscreen even while in Settings; alone on release: switch Settings tabs
                if ((pressed & Pad.LB) != 0) { lbDownAt = clock.Elapsed.TotalMilliseconds; lbUsed = false; }
                if ((pressed & Pad.RB) != 0) { rbDownAt = clock.Elapsed.TotalMilliseconds; rbUsed = false; }
                if ((st.Buttons & Pad.LB) != 0 && (st.Buttons & Pad.RB) != 0 && !lbRbUsed && lbDownAt > 0 && rbDownAt > 0)
                {
                    lbRbUsed = lbUsed = rbUsed = true;
                    SetFullscreen(!fullscreen);
                }
                if ((released & (Pad.LB | Pad.RB)) != 0)
                {
                    bool isRb = (released & Pad.RB) != 0;
                    bool fire = isRb ? (!rbUsed && rbDownAt > 0) : (!lbUsed && lbDownAt > 0);
                    if (isRb) rbDownAt = 0; else lbDownAt = 0;
                    if (fire && settingsTab != 2 && !oskOpen)
                    {
                        int[] order = { 1, 4, 0, 3 }; int at = Math.Max(0, Array.IndexOf(order, settingsTab == 2 ? 0 : settingsTab));
                        int nx = order[(at + (isRb ? 1 : 3)) % 4];
                        SettingsActivate("tab:" + nx);
                        setFocus = "tab:" + settingsTab; Sfx.Play("tick");
                    }
                }
                if ((st.Buttons & (Pad.LB | Pad.RB)) == 0) lbRbUsed = false;
                ltPrev = st.LT; rtPrev = st.RT; return;
            }
            // X: a tap likes it, held half a second it joins (or leaves) the queue.
            // Y: a tap is Surprise me, held half a second it opens voting from phones.
            double tnow = clock.Elapsed.TotalMilliseconds;
            if ((pressed & Pad.X) != 0) { xDownAt = tnow; xUsed = false; }
            if ((st.Buttons & Pad.X) != 0 && !xUsed && xDownAt > 0 && tnow - xDownAt > 500 && !quitAsk) { xUsed = true; QueueHere(); }
            if ((released & Pad.X) != 0) { if (!xUsed && xDownAt > 0 && !quitAsk) FavFocused(); xDownAt = 0; }
            if ((pressed & Pad.Y) != 0) { yDownAt = tnow; yUsed = false; }
            if ((st.Buttons & Pad.Y) != 0 && !yUsed && yDownAt > 0 && tnow - yDownAt > 500 && !quitAsk) { yUsed = true; OpenPoll(); }
            if ((released & Pad.Y) != 0) { if (!yUsed && yDownAt > 0 && !quitAsk) PadKey(Keys.Control | Keys.R); yDownAt = 0; }
            if (quitAsk) { lbDownAt = rbDownAt = 0; lbUsed = rbUsed = true; ltPrev = st.LT; rtPrev = st.RT; return; }
            // SELECT (View / Create): a tap opens or closes the queue, held half a second it opens the controls list
            if ((pressed & Pad.Back) != 0) { selectDownAt = clock.Elapsed.TotalMilliseconds; selectUsed = false; }
            if ((st.Buttons & Pad.Back) != 0 && !selectUsed && selectDownAt > 0 && clock.Elapsed.TotalMilliseconds - selectDownAt > 500) { selectUsed = true; if (!helpOpen) ToggleHelp(); }
            if ((released & Pad.Back) != 0) { if (!selectUsed && selectDownAt > 0 && !oskOpen) ToggleQueueFromPad(); selectDownAt = 0; }
            // START (Menu / Options): a tap opens or closes Settings, held half a second it edits what is highlighted
            if ((pressed & Pad.Start) != 0) { startDownAt = clock.Elapsed.TotalMilliseconds; startUsed = false; }
            if ((st.Buttons & Pad.Start) != 0 && !startUsed && startDownAt > 0 && clock.Elapsed.TotalMilliseconds - startDownAt > 500) { startUsed = true; if (!settingsOpen) EditHere(true); }
            if ((released & Pad.Start) != 0) { if (!startUsed && startDownAt > 0 && !oskOpen) { if (settingsOpen) CloseSettings(); else OpenSettings(); } startDownAt = 0; }
            // LB + RB together: full screen (works on both the grid and a pack page). Alone, each acts on release so
            // pressing both never switches a filter or pack first (and LB + RS still resizes tiles)
            if ((pressed & Pad.LB) != 0) { lbDownAt = clock.Elapsed.TotalMilliseconds; lbUsed = false; }
            if ((pressed & Pad.RB) != 0) { rbDownAt = clock.Elapsed.TotalMilliseconds; rbUsed = false; }
            if ((st.Buttons & Pad.LB) != 0 && (st.Buttons & Pad.RB) != 0 && !lbRbUsed && lbDownAt > 0 && rbDownAt > 0)
            {
                lbRbUsed = lbUsed = rbUsed = true;
                SetFullscreen(!fullscreen);
            }
            if ((released & Pad.LB) != 0)
            {
                if (!lbUsed && lbDownAt > 0) { if (Detail) SwitchPack(-1); else SetFilter((filter + 2) % 3); }
                lbDownAt = 0;
            }
            if ((released & Pad.RB) != 0)
            {
                if (!rbUsed && rbDownAt > 0) { if (Detail) SwitchPack(1); else SetFilter((filter + 1) % 3); }
                rbDownAt = 0;
            }
            if ((st.Buttons & (Pad.LB | Pad.RB)) == 0) lbRbUsed = false;
            if (!Detail)
            {
                if (st.LT > 120 && ltPrev <= 120) SetView(false); // LT: packs
                if (st.RT > 120 && rtPrev <= 120) SetView(true);  // RT: games
                if ((pressed & Pad.RS) != 0 && (st.Buttons & Pad.LB) != 0 && lbDownAt > 0) { lbUsed = true; ResizeTiles(0); } // LB + right stick click: automatic tile size
                else if ((pressed & Pad.LS) != 0 && !oskOpen) { if (Detail) Back(); OpenOsk(); } // left stick click: search
                else if ((pressed & Pad.RS) != 0 && !oskOpen) OpenRecap(false); // right stick click: Tonight's recap
            }
            ltPrev = st.LT; rtPrev = st.RT;
        }

        double lbDownAt, rbDownAt, rzRepeatAt; bool lbUsed, rbUsed, lbRbUsed; int rzHeld;
        double xDownAt, yDownAt; bool xUsed, yUsed; // X and Y: tap or hold (see PollPad)
        void PadNav()
        {
            SetTvAuto(true);
            if (!padNav) { padNav = true; Cursor = Cursors.Default; hoverTile = -1; overTool = null; overPlay = false; HideMouse(true); }
            hoverTile = -1;
            if (!Detail && uiFocus == null && focusTile < 0 && visible.Count > 0) focusTile = heroItem >= 0 && heroItem < match.Length && match[heroItem] ? heroItem : visible[0];
        }

        // X on a controller: favorite what is selected
        void FavFocused()
        {
            if (Detail)
            {
                var p = packs[sel];
                if (selGame >= 0 && selGame < p.Games.Length)
                {
                    var hr = selGame < chipHeartR.Count ? Mid(chipHeartR[selGame]) : new PointF(-1, -1);
                    ToggleFav(FavKey(p, p.Games[selGame]), hr.X, hr.Y);
                }
                else { var fm = Mid(FavR); ToggleFav(FavKey(p, null), fm.X, fm.Y); detailFavPop = 1f; }
            }
            else if (focusTile >= 0 && focusTile < items.Length)
            {
                var tr = TileNow(focusTile);
                ToggleFav(items[focusTile].FavKey, tr.Right - 20, tr.Y + 20); favPop[focusTile] = 1f;
            }
            else return;
            if (filter == 1) UpdateFilter();
        }

        void Segmented(Gfx g, RectangleF r, string[] labels, string keyPrefix, float pos, float a)
        {
            float seg = r.Width / labels.Length;
            if (C.IsBinge && BingeStyle.CrispGeometryAndTabs)
            {
                // BINGE #4: Netflix navbar tabs — clean text + sliding #E50914 red bottom indicator bar
                using (var rb = new SolidBrush(C.A(Color.FromArgb(34, 255, 255, 255), a)))
                    g.FillRectangle(rb, r.X + 4, r.Bottom - 1f, r.Width - 8, 1f);
                float pad = Math.Min(12f, seg * 0.16f);
                var bar = new RectangleF(r.X + pos * seg + pad, r.Bottom - 3f, Math.Max(12f, seg - pad * 2), 3f);
                using (var bp = Draw.RR(bar, 1.5f))
                using (var bb = new SolidBrush(C.A(Color.FromArgb(229, 9, 20), a))) g.FillPath(bb, bp);
                for (int i = 0; i < labels.Length; i++)
                {
                    var cell = new RectangleF(r.X + i * seg, r.Y, seg, r.Height - 2);
                    float on = Draw.Clamp01(1 - Math.Abs(pos - i));
                    float hv = TH(keyPrefix + i);
                    var col = C.Lerp(C.Lerp(Color.FromArgb(164, 164, 164), Color.FromArgb(224, 224, 224), hv), Color.White, on);
                    Draw.Center(g, fTool, labels[i], C.A(col, a), cell);
                }
                return;
            }
            using (var path = Draw.RR(r, r.Height / 2)) using (var b = new SolidBrush(C.A(C.Panel, a))) g.FillPath(b, path);
            var hl = new RectangleF(r.X + 3 + pos * seg, r.Y + 3, seg - 6, r.Height - 6);
            using (var path = Draw.RR(hl, hl.Height / 2)) using (var b = new SolidBrush(C.A(C.Yellow, a))) g.FillPath(b, path);
            if (C.Cur.Aero)
            {
                // a glassy shine across the top half
                var sh = new RectangleF(hl.X + 3, hl.Y + 1, hl.Width - 6, hl.Height * 0.48f);
                using (var path = Draw.RR(sh, sh.Height / 2)) using (var b = Gfx.Lin(sh, C.A(Color.FromArgb(150, 255, 255, 255), a), C.A(Color.FromArgb(10, 255, 255, 255), a), LinearGradientMode.Vertical)) g.FillPath(b, path);
            }
            for (int i = 0; i < labels.Length; i++)
            {
                var cell = new RectangleF(r.X + i * seg, r.Y, seg, r.Height);
                float on = Draw.Clamp01(1 - Math.Abs(pos - i));
                float hv = TH(keyPrefix + i);
                if (hv > 0.01f && on < 0.99f)
                    using (var path = Draw.RR(new RectangleF(cell.X + 3, cell.Y + 3, cell.Width - 6, cell.Height - 6), (cell.Height - 6) / 2))
                    using (var b = new SolidBrush(C.A(C.T(Color.FromArgb(40, 255, 255, 255)), hv * (1 - on) * a))) g.FillPath(b, path);
                Draw.Center(g, fTool, labels[i], C.A(C.Lerp(C.Lerp(C.Soft, Color.White, hv), C.Ink, on), a), cell);
            }
        }

        // The toolbar rarely changes, so it is drawn once into a picture and reused until something on it moves.
        Bitmap toolCache; string toolCacheKey; double toolCacheAt = -1e9;
        const float ToolTop = ToolY - 8, ToolBottom = Row2Y + Row2H + 6;

        string ToolbarKey(float a)
        {
            var sb = new StringBuilder(160);
            sb.Append(gamesView).Append(viewAnim.ToString("0.000")).Append('|').Append(filterAnim.ToString("0.000")).Append('|').Append(sortAnim.ToString("0.000"))
              .Append('|').Append(players).Append('|').Append(filter).Append('|').Append(sortMode).Append('|').Append(catAll).Append('|').Append(catAnim.ToString("0.00"))
              .Append('|').Append(visible.Count).Append('|').Append(string.Join(",", catSel)).Append('|').Append(a.ToString("0.00")).Append('|').Append(scale).Append('|').Append(EX);
            foreach (var k in ToolKeys) sb.Append('|').Append(TH(k).ToString("0.00"));
            return sb.ToString();
        }

        void DrawToolbar(Gfx g)
        {
            float gridA0 = 1 - Draw.EaseOut(Draw.Clamp01(t / 0.38f));
            float ta0 = Draw.EaseOut(Draw.Clamp01((float)(SinceShown - 40) / 320f));
            // on Direct2D draw live directly (a handful of GPU draw calls, zero GDI+ cache rebuild hitch after springs settle);
            // on GDI+ cache only the settled toolbar
            if (g.OnCard || lite || spinning || ta0 < 1f || gridA0 < 1f) { DrawToolbarLive(g); return; }
            string key = ToolbarKey(gridA0 * ta0);
            double tnow = clock.Elapsed.TotalMilliseconds;
            if (toolCache != null && key != toolCacheKey && tnow - toolCacheAt < 120) { toolCacheAt = tnow; DrawToolbarLive(g); return; } // mid-animation: no point caching
            if (toolCache == null || key != toolCacheKey)
            {
                toolCacheAt = tnow;
                int w = (int)Math.Ceiling((W + 2 * EX) * scale), h = (int)Math.Ceiling((ToolBottom - ToolTop) * scale);
                if (toolCache == null || toolCache.Width != w || toolCache.Height != h) { if (toolCache != null) toolCache.Dispose(); toolCache = new Bitmap(w, h, PixelFormat.Format32bppPArgb); }
                using (var tg = Gfx.Open(toolCache))
                {
                    tg.Clear(Color.Transparent);
                    tg.SmoothingMode = SmoothingMode.AntiAlias;
                    tg.TextRenderingHint = TextRenderingHint.AntiAlias;
                    tg.InterpolationMode = InterpolationMode.Bilinear;
                    tg.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    tg.ScaleTransform(scale, scale);
                    tg.TranslateTransform(EX, -ToolTop);
                    DrawToolbarLive(tg);
                }
                toolCacheKey = key;
            }
            Draw.ImageAt(g, toolCache, -EX, ToolTop, 1);
        }

        void DrawToolbarLive(Gfx g)
        {
            float gridA = 1 - Draw.EaseOut(Draw.Clamp01(t / 0.38f));
            float ta = Draw.EaseOut(Draw.Clamp01((float)(SinceShown - 40) / 320f));
            float a = gridA * ta;
            if (a < 0.01f) return;
            float oy = (1 - ta) * -8;
            var st = g.Save();
            g.TranslateTransform(0, oy);
            Segmented(g, ViewR, new[] { "PACKS", "GAMES" }, "view", viewAnim, a);
            Segmented(g, FilterR, new[] { "ALL", "FAVORITES", "RECENT" }, "f", filterAnim, a);

            // players: - [ANY PLAYERS] +
            using (var path = Draw.RR(PlayersR, PlayersR.Height / 2))
            {
                using (var b = new SolidBrush(C.A(players > 0 ? C.Panel2 : C.Panel, a))) g.FillPath(b, path);
                if (players > 0) using (var pen = new Pen(C.A(C.Yellow, a * 0.9f), 2)) g.DrawPath(pen, path);
            }
            foreach (var key in new[] { "minus", "plus" })
            {
                var br = key == "minus" ? MinusR : PlusR;
                bool enabled = key == "minus" ? players > 0 : players < 16;
                float hv = TH(key);
                using (var bp = Draw.RR(br, br.Height / 2)) using (var b = new SolidBrush(C.A(C.Lerp(C.T(Color.FromArgb(50, 255, 255, 255)), C.Yellow, hv), a * (enabled ? 1f : 0.4f)))) g.FillPath(b, bp);
                using (var pen = new Pen(C.A(C.Lerp(Color.White, C.Ink, hv), a * (enabled ? 1f : 0.5f)), 2.2f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                {
                    float cx = br.X + br.Width / 2, cy = br.Y + br.Height / 2;
                    g.DrawLine(pen, cx - 5.5f, cy, cx + 5.5f, cy);
                    if (key == "plus") g.DrawLine(pen, cx, cy - 5.5f, cx, cy + 5.5f);
                }
            }
            string pl = players == 0 ? "ANY PLAYERS" : players == 1 ? "1 PLAYER" : players + " PLAYERS";
            Draw.Center(g, fTool, pl, C.A(players > 0 ? C.Yellow : C.Soft, a), new RectangleF(MinusR.Right, PlayersR.Y, PlusR.X - MinusR.Right, PlayersR.Height));

            // surprise me
            {
                float hv = TH("surprise");
                var r = Draw.Grow(SurpriseR, 1 + 0.04f * hv);
                using (var sp = Draw.RR(new RectangleF(r.X, r.Y + 3, r.Width, r.Height), r.Height / 2))
                using (var sb = new SolidBrush(C.A(C.T(Color.FromArgb(150, 120, 20, 70)), a))) g.FillPath(sb, sp);
                using (var path = Draw.RR(r, r.Height / 2))
                using (var b = new SolidBrush(C.A(C.Lerp(C.Pink, C.T(Color.FromArgb(255, 96, 166)), hv), a))) g.FillPath(b, path);
                // a die that tumbles while spinning or hovered
                float ang = spinning ? (float)(clock.Elapsed.TotalSeconds * 540 % 360) : hv * 20f;
                float dx = ToolCompact ? r.X + r.Width / 2 : r.X + 24, dy = r.Y + r.Height / 2;
                var dst = g.Save();
                g.TranslateTransform(dx, dy); g.RotateTransform(ang);
                using (var dp = Draw.RR(new RectangleF(-9, -9, 18, 18), 4.5f)) using (var db = new SolidBrush(C.A(C.OnPink, a))) g.FillPath(db, dp);
                using (var pb = new SolidBrush(C.A(C.Pink, a)))
                    foreach (var pt in new[] { new PointF(-4.5f, -4.5f), new PointF(0, 0), new PointF(4.5f, 4.5f) })
                        g.FillEllipse(pb, pt.X - 1.9f, pt.Y - 1.9f, 3.8f, 3.8f);
                g.Restore(dst);
                if (!ToolCompact) Draw.Center(g, fTool, "SURPRISE ME", C.A(C.OnPink, a), new RectangleF(r.X + 36, r.Y, r.Width - 44, r.Height));
            }
            if (gamesView) { if (ta >= 1f && !lite && !spinning) DrawRow2Cached(g, a); else DrawRow2(g, a); }
            g.Restore(st);
        }

        // the category row only changes when players pick or hover something in it, so it keeps its own picture:
        // switching All / Favorites / Recent then only redraws the pills that move (much less work at 1440p)
        Bitmap row2Cache; string row2Key;
        const float Row2Top = Row2Y - 12;
        void DrawRow2Cached(Gfx g, float a)
        {
            var sb = new StringBuilder(120);
            sb.Append(sortAnim.ToString("0.000")).Append('|').Append(sortMode).Append('|').Append(catAll).Append('|').Append(catAnim.ToString("0.00"))
              .Append('|').Append(visible.Count).Append('|').Append(string.Join(",", catSel)).Append('|').Append(a.ToString("0.00")).Append('|').Append(scale).Append('|').Append(EX);
            foreach (var k in ToolKeys) sb.Append('|').Append(TH(k).ToString("0.00"));
            string key = sb.ToString();
            if (row2Cache == null || key != row2Key)
            {
                int w = (int)Math.Ceiling((W + 2 * EX) * scale), h = (int)Math.Ceiling((ToolBottom - Row2Top) * scale);
                if (row2Cache == null || row2Cache.Width != w || row2Cache.Height != h) { if (row2Cache != null) row2Cache.Dispose(); row2Cache = new Bitmap(w, h, PixelFormat.Format32bppPArgb); }
                using (var tg = Gfx.Open(row2Cache))
                {
                    tg.Clear(Color.Transparent);
                    tg.SmoothingMode = SmoothingMode.AntiAlias;
                    tg.TextRenderingHint = TextRenderingHint.AntiAlias;
                    tg.InterpolationMode = InterpolationMode.Bilinear;
                    tg.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    tg.ScaleTransform(scale, scale);
                    tg.TranslateTransform(EX, -Row2Top);
                    DrawRow2(tg, a);
                }
                row2Key = key;
            }
            Draw.ImageAt(g, row2Cache, -EX, Row2Top, 1);
        }

        string CatLabel()
        {
            if (catSel.Count == 0) return "ALL CATEGORIES";
            if (catSel.Count == 1) return catSel[0].ToUpperInvariant();
            string j = catAll ? " + " : " or ";
            if (catSel.Count == 2) return (catSel[0] + j + catSel[1]).ToUpperInvariant();
            return catSel.Count + (catAll ? " CATEGORIES (ALL)" : " CATEGORIES (ANY)");
        }

        static readonly string[] SortNames = { "ALPHABETICAL", "PARTY PACK", "POPULARITY", "CATEGORY" };
        static readonly int[] SortOrder = { 2, 0, 3, 1 }; // menu order: popular, alphabetical, category, pack

        void DrawRow2(Gfx g, float a)
        {
            // category icons, like the Megapicker: pick as many as players like
            var tags = GameInfo.BaseTags;
            for (int i = 0; i < tags.Length; i++)
            {
                var r = TagIconR(i);
                bool on = catSel.Contains(tags[i], StringComparer.OrdinalIgnoreCase);
                float hv = TH("t:" + tags[i]);
                var col = GenreColor(tags[i]);
                var hug = TagHug(i);
                if (on || hv > 0.01f)
                    using (var path = Draw.RR(hug, 12))
                    using (var b = new SolidBrush(C.A(on ? Color.FromArgb(60, col) : C.T(Color.FromArgb(28, 255, 255, 255)), a * (on ? 1 : hv)))) g.FillPath(b, path);
                if (on) using (var path = Draw.RR(hug, 12)) using (var pen = new Pen(C.A(col, a), 2)) g.DrawPath(pen, path);
                float lift = hv * 2;
                var ic = on ? col : C.Lerp(C.T(Color.FromArgb(200, 190, 230)), Color.White, hv);
                if (catSel.Count > 0 && !on) ic = C.Lerp(C.T(Color.FromArgb(120, 110, 150)), Color.White, hv);
                DrawTagIcon(g, tags[i], r.X + r.Width / 2, r.Y + 17 - lift, 11, C.A(ic, a));
                string lbl = tags[i].ToUpperInvariant();
                Draw.Center(g, iconFont ?? fIcon, lbl, C.A(on ? Color.White : C.Lerp(C.Soft, Color.White, hv), a * (catSel.Count > 0 && !on ? 0.7f : 1)), new RectangleF(r.X, r.Y + 31, r.Width, 16));
            }
            using (var pen = new Pen(C.A(C.T(Color.FromArgb(50, 255, 255, 255)), a), 1.5f)) g.DrawLine(pen, TagIconR(10).X - 7, Row2Y + 8, TagIconR(10).X - 7, Row2Y + Row2H - 8);

            // sort menu button
            float hvs = TH("cat");
            using (var path = Draw.RR(CatR, CatR.Height / 2))
            {
                using (var b = new SolidBrush(C.A(C.Lerp(C.Panel, C.Panel2, hvs), a))) g.FillPath(b, path);
                if (catOpen) using (var pen = new Pen(C.A(C.Yellow, a * 0.9f), 2)) g.DrawPath(pen, path);
            }
            string sl = filter == 2 ? "RECENT" : SortNames[sortMode];
            var lc = C.A(C.Lerp(C.Soft, Color.White, hvs), a);
            {
                // a sort mark before the name: three bars getting shorter, with a little down arrow
                float ix = CatR.X + 14, iy = CatR.Y + CatR.Height / 2;
                using (var pen = new Pen(lc, 2f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                {
                    g.DrawLine(pen, ix, iy - 5, ix + 9, iy - 5);
                    g.DrawLine(pen, ix, iy, ix + 6, iy);
                    g.DrawLine(pen, ix, iy + 5, ix + 3, iy + 5);
                    g.DrawLine(pen, ix + 13, iy - 6, ix + 13, iy + 5);
                    g.DrawLines(pen, new[] { new PointF(ix + 10.5f, iy + 2.5f), new PointF(ix + 13, iy + 5.5f), new PointF(ix + 15.5f, iy + 2.5f) });
                }
            }
            if (!catCompact)
            {
                sl = Draw.FitText(g, fTool, sl, CatR.Width - 14 - 22 - 34);
                Draw.Txt(g, fTool, sl, lc, CatR.X + 14 + 22, CatR.Y + (CatR.Height - fTool.LineH) / 2);
            }
            using (var pen = new Pen(C.A(C.Soft, a), 2f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
            {
                float cx = CatR.Right - 18, cy = CatR.Y + CatR.Height / 2;
                float f = 1 - 2 * Draw.EaseInOut(catAnim);
                g.DrawLines(pen, new[] { new PointF(cx - 5, cy - 2.5f * f), new PointF(cx, cy + 2.5f * f), new PointF(cx + 5, cy - 2.5f * f) });
            }
            int n = visible.Count(i => !items[i].Rec);
            if (catSel.Count >= 2)
            {
                // with two or more categories picked: games with ANY of them, or only games with ALL of them
                using (var mp = Draw.RR(MatchR, 9.5f)) using (var mb = new SolidBrush(C.A(C.Panel, a))) g.FillPath(mb, mp);
                var onR = new RectangleF(MatchR.X + (catAll ? MatchR.Width / 2 : 0) + 2, MatchR.Y + 2, MatchR.Width / 2 - 4, MatchR.Height - 4);
                using (var mp = Draw.RR(onR, onR.Height / 2)) using (var mb = new SolidBrush(C.A(C.Yellow, a))) g.FillPath(mb, mp);
                Draw.Center(g, fIcon, "ANY", C.A(catAll ? C.Soft : C.Ink, a), new RectangleF(MatchR.X, MatchR.Y, MatchR.Width / 2, MatchR.Height));
                Draw.Center(g, fIcon, "ALL", C.A(catAll ? C.Ink : C.Soft, a), new RectangleF(MatchR.X + MatchR.Width / 2, MatchR.Y, MatchR.Width / 2, MatchR.Height));
                if (!catCompact) Draw.Right(g, fIcon, n == 1 ? "1 GAME" : n + " GAMES", C.A(C.Soft, a * 0.85f), CatR.Right - 4, Row2Y + 34); // the count stays, beside ANY / ALL (no room for it beside the small sort button)
            }
            else Draw.Center(g, fIcon, n == 1 ? "1 GAME" : n + " GAMES", C.A(C.Soft, a * 0.85f), new RectangleF(CatR.X, Row2Y + 31, CatR.Width, 16)); // on the category names' line
        }

        // simple drawn icons for the categories
        // Every icon is drawn the same height and centered on the same middle line: each one is measured once
        // (drawn small off screen, its inked area found), then moved and scaled to fit a common box.
        static readonly Dictionary<string, float[]> tagIconFit = new Dictionary<string, float[]>();
        static void DrawTagIcon(Gfx g, string tag, float cx, float cy, float s, Color col)
        {
            float[] fit;
            if (!tagIconFit.TryGetValue(tag ?? "", out fit))
            {
                fit = new float[] { 0, 0, 1 };
                try
                {
                    const int N = 96; const float S0 = 30;
                    using (var bmp = new Bitmap(N, N, PixelFormat.Format32bppArgb))
                    {
                        using (var bg = Gfx.Open(bmp)) { bg.SmoothingMode = SmoothingMode.AntiAlias; DrawTagIconRaw(bg, tag, N / 2f, N / 2f, S0, Color.White); }
                        int x0 = N, y0 = N, x1 = -1, y1 = -1;
                        var d = bmp.LockBits(new Rectangle(0, 0, N, N), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
                        var px = new byte[d.Stride * N];
                        Marshal.Copy(d.Scan0, px, 0, px.Length);
                        bmp.UnlockBits(d);
                        for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
                            if (px[y * d.Stride + x * 4 + 3] > 60) { if (x < x0) x0 = x; if (x > x1) x1 = x; if (y < y0) y0 = y; if (y > y1) y1 = y; }
                        if (x1 > x0 && y1 > y0)
                        {
                            float w = (x1 - x0 + 1) / S0, h = (y1 - y0 + 1) / S0;   // in units of s
                            float k = Math.Min(1.9f / h, 2.15f / w);                // all the same height, very wide ones a bit smaller
                            float mx = ((x0 + x1 + 1) / 2f - N / 2f) / S0, my = ((y0 + y1 + 1) / 2f - N / 2f) / S0;
                            fit = new float[] { -mx * k, -my * k, k };
                        }
                    }
                }
                catch { }
                tagIconFit[tag ?? ""] = fit;
            }
            DrawTagIconRaw(g, tag, cx + fit[0] * s, cy + fit[1] * s, s * fit[2], col);
        }
        static void DrawTagIconRaw(Gfx g, string tag, float cx, float cy, float s, Color col)
        {
            using (var pen = new Pen(col, 2.2f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
            using (var b = new SolidBrush(col))
            {
                switch (tag)
                {
                    case "Drawing": // pencil
                        g.DrawPolygon(pen, new[] { new PointF(cx - s * 0.75f, cy + s * 0.75f), new PointF(cx - s * 0.55f, cy + s * 0.15f), new PointF(cx + s * 0.45f, cy - s * 0.85f),
                            new PointF(cx + s * 0.85f, cy - s * 0.45f), new PointF(cx - s * 0.15f, cy + s * 0.55f) });
                        g.DrawLine(pen, cx - s * 0.55f, cy + s * 0.15f, cx - s * 0.15f, cy + s * 0.55f);
                        break;
                    case "Trivia": // light bulb
                        g.DrawEllipse(pen, cx - s * 0.6f, cy - s * 0.95f, s * 1.2f, s * 1.2f);
                        g.DrawLine(pen, cx - s * 0.32f, cy + s * 0.45f, cx + s * 0.32f, cy + s * 0.45f);
                        g.DrawLine(pen, cx - s * 0.22f, cy + s * 0.8f, cx + s * 0.22f, cy + s * 0.8f);
                        break;
                    case "Deception": // masked eyes
                        using (var path = new GraphicsPath())
                        {
                            path.AddBezier(cx - s, cy - s * 0.35f, cx - s * 0.4f, cy - s * 0.6f, cx + s * 0.4f, cy - s * 0.6f, cx + s, cy - s * 0.35f);
                            path.AddBezier(cx + s, cy - s * 0.35f, cx + s * 0.9f, cy + s * 0.5f, cx + s * 0.3f, cy + s * 0.5f, cx, cy + s * 0.15f);
                            path.AddBezier(cx, cy + s * 0.15f, cx - s * 0.3f, cy + s * 0.5f, cx - s * 0.9f, cy + s * 0.5f, cx - s, cy - s * 0.35f);
                            g.DrawPath(pen, path);
                        }
                        g.FillEllipse(b, cx - s * 0.62f, cy - s * 0.25f, s * 0.42f, s * 0.3f);
                        g.FillEllipse(b, cx + s * 0.2f, cy - s * 0.25f, s * 0.42f, s * 0.3f);
                        break;
                    case "Writing": // a sheet of paper with a folded corner and lines of writing
                        g.DrawLines(pen, new[] { new PointF(cx + s * 0.25f, cy - s * 0.95f), new PointF(cx - s * 0.7f, cy - s * 0.95f), new PointF(cx - s * 0.7f, cy + s * 0.95f),
                            new PointF(cx + s * 0.7f, cy + s * 0.95f), new PointF(cx + s * 0.7f, cy - s * 0.5f), new PointF(cx + s * 0.25f, cy - s * 0.95f),
                            new PointF(cx + s * 0.25f, cy - s * 0.5f), new PointF(cx + s * 0.7f, cy - s * 0.5f) });
                        g.DrawLine(pen, cx - s * 0.35f, cy - s * 0.1f, cx + s * 0.35f, cy - s * 0.1f);
                        g.DrawLine(pen, cx - s * 0.35f, cy + s * 0.25f, cx + s * 0.35f, cy + s * 0.25f);
                        g.DrawLine(pen, cx - s * 0.35f, cy + s * 0.6f, cx + s * 0.1f, cy + s * 0.6f);
                        break;
                    case "Sound": // waveform
                        float[] hs = { 0.3f, 0.7f, 1f, 0.55f, 0.85f, 0.35f };
                        for (int i = 0; i < hs.Length; i++) { float x = cx - s * 0.9f + i * s * 0.36f; g.DrawLine(pen, x, cy - s * hs[i] * 0.85f, x, cy + s * hs[i] * 0.85f); }
                        break;
                    case "Puzzle": // puzzle piece
                        using (var path = new GraphicsPath())
                        {
                            float l = cx - s * 0.75f, t2 = cy - s * 0.55f, r2 = cx + s * 0.75f, bt = cy + s * 0.85f;
                            path.AddLine(l, t2, cx - s * 0.25f, t2);
                            path.AddArc(cx - s * 0.3f, t2 - s * 0.45f, s * 0.6f, s * 0.6f, 160, 220);
                            path.AddLine(cx + s * 0.25f, t2, r2, t2);
                            path.AddLine(r2, t2, r2, cy - s * 0.05f);
                            path.AddArc(r2 - s * 0.15f, cy - s * 0.1f, s * 0.55f, s * 0.55f, 250, 220);
                            path.AddLine(r2, cy + s * 0.4f, r2, bt);
                            path.AddLine(r2, bt, l, bt);
                            path.CloseFigure();
                            g.DrawPath(pen, path);
                        }
                        break;
                    case "Speaking": // megaphone
                        g.DrawPolygon(pen, new[] { new PointF(cx - s * 0.85f, cy - s * 0.3f), new PointF(cx + s * 0.55f, cy - s * 0.85f),
                            new PointF(cx + s * 0.55f, cy + s * 0.85f), new PointF(cx - s * 0.85f, cy + s * 0.3f) });
                        g.DrawLine(pen, cx - s * 0.5f, cy + s * 0.35f, cx - s * 0.35f, cy + s * 0.95f);
                        g.DrawArc(pen, cx + s * 0.55f, cy - s * 0.35f, s * 0.5f, s * 0.7f, -70, 140);
                        break;
                    case "Action": // burst
                        {
                            var pts = new PointF[16];
                            for (int i = 0; i < 16; i++) { double an = i * Math.PI / 8 - Math.PI / 2; float rr = i % 2 == 0 ? s : s * 0.45f; pts[i] = new PointF(cx + (float)Math.Cos(an) * rr, cy + (float)Math.Sin(an) * rr); }
                            g.DrawPolygon(pen, pts);
                        }
                        break;
                    case "Role Play": // pointed hat
                        g.DrawPolygon(pen, new[] { new PointF(cx - s * 0.55f, cy + s * 0.5f), new PointF(cx + s * 0.1f, cy - s), new PointF(cx + s * 0.55f, cy + s * 0.5f) });
                        g.DrawLine(pen, cx - s * 0.95f, cy + s * 0.75f, cx + s * 0.95f, cy + s * 0.75f);
                        g.FillEllipse(b, cx - s * 0.12f, cy - s * 0.05f, s * 0.24f, s * 0.24f);
                        break;
                    case "Strategy": // castle tower
                        g.DrawLines(pen, new[] { new PointF(cx - s * 0.7f, cy + s * 0.9f), new PointF(cx - s * 0.7f, cy - s * 0.8f), new PointF(cx - s * 0.35f, cy - s * 0.8f),
                            new PointF(cx - s * 0.35f, cy - s * 0.5f), new PointF(cx, cy - s * 0.5f), new PointF(cx, cy - s * 0.8f), new PointF(cx + s * 0.35f, cy - s * 0.8f),
                            new PointF(cx + s * 0.35f, cy - s * 0.5f), new PointF(cx + s * 0.7f, cy - s * 0.5f), new PointF(cx + s * 0.7f, cy - s * 0.8f), new PointF(cx + s * 0.7f, cy + s * 0.9f),
                            new PointF(cx - s * 0.7f, cy + s * 0.9f) });
                        g.DrawArc(pen, cx - s * 0.22f, cy + s * 0.2f, s * 0.44f, s * 0.6f, 180, 180);
                        break;
                    case "Solo Play": // one player
                        g.DrawEllipse(pen, cx - s * 0.35f, cy - s * 0.95f, s * 0.7f, s * 0.7f);
                        g.DrawArc(pen, cx - s * 0.75f, cy - s * 0.05f, s * 1.5f, s * 1.6f, 180, 180);
                        break;
                    case "Team Play": // two players
                        g.DrawEllipse(pen, cx - s * 0.95f, cy - s * 0.85f, s * 0.6f, s * 0.6f);
                        g.DrawEllipse(pen, cx + s * 0.35f, cy - s * 0.85f, s * 0.6f, s * 0.6f);
                        g.DrawArc(pen, cx - s * 1.15f, cy - s * 0.05f, s * 1.0f, s * 1.4f, 180, 180);
                        g.DrawArc(pen, cx + s * 0.15f, cy - s * 0.05f, s * 1.0f, s * 1.4f, 180, 180);
                        break;
                    default:
                        g.FillEllipse(b, cx - s * 0.4f, cy - s * 0.4f, s * 0.8f, s * 0.8f);
                        break;
                }
            }
        }

        // sort menu (drawn above the grid)
        void DrawCatPanel(Gfx g)
        {
            catChips.Clear();
            if (catAnim < 0.01f || !gamesView) { catPanelR = RectangleF.Empty; return; }
            float gridA = 1 - Draw.EaseOut(Draw.Clamp01(t / 0.38f));
            float a = Draw.EaseOut(catAnim) * gridA;
            string[] notes = { "by game name", "packs in order, with headings", "critics\u2019 lists, your plays and hearts", "grouped by category" };
            float pw = 250, rowH = 40, pad = 8;
            var pr = new RectangleF(CatR.Right - pw, CatR.Bottom + 8 - (1 - Draw.EaseOut(catAnim)) * 8, pw, pad * 2 + rowH * 4);
            catPanelR = pr;
            DrawShadow(g, pr, a, 0);
            using (var path = Draw.RR(pr, 14))
            {
                using (var b = new SolidBrush(C.A(C.Panel2, a))) g.FillPath(b, path);
                using (var pen = new Pen(C.A(C.T(Color.FromArgb(60, 255, 255, 255)), a), 1.5f)) g.DrawPath(pen, path);
            }
            for (int row = 0; row < 4; row++)
            {
                int i = SortOrder[row];
                var rr = new RectangleF(pr.X + pad, pr.Y + pad + row * rowH, pw - pad * 2, rowH);
                string key = "s" + i;
                catChips.Add(new KeyValuePair<string, RectangleF>(key, rr));
                bool cur = sortMode == i && filter != 2;
                if (overCatChip == key || uiFocus == key || cur)
                    using (var hp = Draw.RR(rr, 10)) using (var hb = new SolidBrush(C.A(cur ? C.T(Color.FromArgb(50, 255, 213, 61)) : C.T(Color.FromArgb(30, 255, 255, 255)), a))) g.FillPath(hb, hp);
                Draw.Txt(g, fTool, SortNames[i], C.A(cur ? C.Yellow : Color.White, a), rr.X + 12, rr.Y + 5);
                Draw.Txt(g, fCaption2, notes[i], C.A(C.Muted, a), rr.X + 12, rr.Y + 21);
            }
        }

        // ---- detail panel next to a tile players rest on
        void DrawInfoPanel(Gfx g)
        {
            if (infoItem < 0 || infoItem >= items.Length || infoAnim < 0.01f || !match[infoItem]) return;
            float gridA = 1 - Draw.EaseOut(Draw.Clamp01(t / 0.38f));
            float a = Draw.EaseOut(infoAnim) * gridA;
            var it = items[infoItem]; var p = it.P; var gm = it.G;
            var tr = TileNow(infoItem);
            float pw = 300 * textK; const float pad = 16; // wider with bigger text, so it says as much
            float iw = pw - pad * 2;
            // measure
            string title = gm != null ? gm.Name : p.Name;
            var titleLines = WrapTwo(g, fChip, title, iw);
            string desc = gm != null ? gm.Desc : p.Desc;
            float descH = string.IsNullOrEmpty(desc) ? 0 : Draw.MixedHeight(fChipDesc, desc, iw, (gm != null ? 60f : 76f) * textK);
            float h = pad + titleLines.Count * fChip.LineH + 2 + fCaption2.LineH + 10;
            List<RectangleF> tagR = new List<RectangleF>();
            if (gm != null)
            {
                float x = 0, y = 0;
                foreach (var tg in gm.Tags)
                {
                    float w = Draw.W(g, fBadge, tg.ToUpperInvariant()) + 16;
                    if (x > 0 && x + w > iw) { x = 0; y += 24; }
                    tagR.Add(new RectangleF(x, y, w, 20)); x += w + 6;
                }
                if (tagR.Count > 0) h += y + 20 + 8;
                h += 22 + 10; // players and length pills
            }
            h += descH + 8;
            int lists = gm != null ? GameInfo.CriticLists(gm.Norm) : 0;
            if (lists > 0 || (gm != null && GameInfo.PlayerRank(gm.Norm) > 0)) h += fCaption2.LineH + 4;
            int shownGames = 0;
            if (gm == null && p.Games.Length > 0) { shownGames = Math.Min(p.Games.Length, 6); h += 6 + fLabel.LineH + 4 + shownGames * 20 * textK; }
            h += pad - 4;
            // place beside the tile, on whichever side has room
            float px0 = tr.Right + 14;
            if (px0 + pw > W + EX - 12) px0 = tr.X - 14 - pw;
            float slide = (1 - Draw.EaseOut(infoAnim)) * (px0 > tr.X ? -10 : 10);
            float py0 = Math.Max(GridClipTop + 4, Math.Min(tr.Y - 6, GridBottom - h));
            var r = new RectangleF(px0 + slide, py0, pw, h);
            DrawShadow(g, r, a * 0.9f, 0);
            using (var path = Draw.RR(r, 14))
            {
                using (var b = new SolidBrush(C.A(C.T(Color.FromArgb(255, 44, 30, 78)), Math.Min(1f, a * 1.6f)))) g.FillPath(b, path);
                using (var pen = new Pen(C.A(C.T(Color.FromArgb(70, 255, 255, 255)), a), 1.5f)) g.DrawPath(pen, path);
            }
            float cy = r.Y + pad, cx = r.X + pad;
            foreach (var ln in titleLines) { Draw.Txt(g, fChip, ln, C.A(Color.White, a), cx, cy); cy += fChip.LineH; }
            cy += 2;
            Draw.Txt(g, fCaption2, gm != null ? p.Name : (p.Installed ? "Installed" : "Not installed"), C.A(C.Muted, a), cx, cy);
            cy += fCaption2.LineH + 10;
            if (gm != null)
            {
                for (int i = 0; i < tagR.Count; i++)
                {
                    var tg = gm.Tags[i]; var col = GenreColor(tg);
                    var rr = new RectangleF(cx + tagR[i].X, cy + tagR[i].Y, tagR[i].Width, tagR[i].Height);
                    using (var pp = Draw.RR(rr, 10)) using (var pb = new SolidBrush(C.A(col, a))) g.FillPath(pb, pp);
                    Draw.Center(g, fBadge, tg.ToUpperInvariant(), C.A(OnColor(col), a), rr);
                }
                if (tagR.Count > 0) cy += tagR[tagR.Count - 1].Y + 20 + 10;
                // players and length, as two pills on one line (same style and height as the categories)
                float px2 = cx;
                string pls = gm.PMax <= 0 ? "Players not listed" : gm.PlayersText();
                foreach (var pill in new[] { pls, gm.Minutes > 0 ? Game.Duration(gm.Minutes) : null })
                {
                    if (pill == null) continue;
                    bool isPl = pill == pls;
                    float tw = Draw.W(g, fBadge, pill.ToUpperInvariant());
                    var pr = new RectangleF(px2, cy, tw + 36, 22);
                    using (var pp = Draw.RR(pr, 11))
                    {
                        using (var pb = new SolidBrush(C.A(C.T(Color.FromArgb(40, 255, 255, 255)), a))) g.FillPath(pb, pp);
                        if (isPl && !Fits(gm)) using (var pen = new Pen(C.A(C.Pink, a), 1.5f)) g.DrawPath(pen, pp);
                    }
                    var ic = C.A(isPl && !Fits(gm) ? C.Pink : Color.White, a);
                    if (isPl) DrawTagIcon(g, "Team Play", pr.X + 15, pr.Y + 11, 6.2f, ic);
                    else using (var pen = new Pen(ic, 1.6f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    {
                        g.DrawEllipse(pen, pr.X + 9, pr.Y + 5, 12, 12);
                        g.DrawLine(pen, pr.X + 15, pr.Y + 8, pr.X + 15, pr.Y + 11);
                        g.DrawLine(pen, pr.X + 15, pr.Y + 11, pr.X + 17.5f, pr.Y + 12.5f);
                    }
                    Draw.Txt(g, fBadge, pill.ToUpperInvariant(), ic, pr.X + 26, pr.Y + (pr.Height - fBadge.LineH) / 2);
                    px2 = pr.Right + 6;
                }
                cy += 22 + 10;
            }
            if (descH > 0) { Draw.MixedBlock(g, fChipDesc, desc, C.A(C.Soft, a), cx, cy, iw, (gm != null ? 60f : 76f) * textK); cy += descH + 8; }
            {
                int prk = gm != null ? GameInfo.PlayerRank(gm.Norm) : 0;
                string rk = prk > 0 ? "Players rank it #" + prk + " of " + GameInfo.PlayerVoteCount : null;
                string cl = lists > 0 ? lists + " of " + GameInfo.CriticListCount + " critic lists" : null;
                string line = rk != null && cl != null ? rk + "  \u2022  " + cl : rk ?? (cl != null ? "On " + cl : null);
                if (line != null) { Draw.TxtFit(g, fCaption2, "\u2605  " + line, iw, C.A(C.Yellow, a), cx, cy); cy += fCaption2.LineH + 4; }
            }
            if (shownGames > 0)
            {
                cy += 6;
                Draw.Txt(g, fLabel, p.Games.Length + (p.Games.Length == 1 ? " GAME" : " GAMES"), C.A(C.Yellow, a), cx, cy);
                cy += fLabel.LineH + 4;
                for (int i = 0; i < shownGames; i++)
                {
                    var pg = p.Games[i];
                    string line = pg.Name + (i == shownGames - 1 && p.Games.Length > shownGames ? "  +" + (p.Games.Length - shownGames) + " more" : "");
                    float ga = Fits(pg) ? 1f : 0.4f;
                    using (var b = new SolidBrush(C.A(GenreColor(pg.Genre), a * ga))) g.FillEllipse(b, cx, cy + 6 * textK, 7, 7);
                    Draw.TxtFit(g, fCaption2, line, iw - 14, C.A(C.Text, a * ga), cx + 14, cy + 1);
                    cy += 20 * textK;
                }
            }
        }

        void ToggleCat(string tag)
        {
            if (tag == "\u0000clear") catSel.Clear();
            else if (tag == "\u0000any" || tag == "\u0000all") { catAll = tag == "\u0000all"; prefs.CatAll = catAll; }
            else if (tag.Length == 2 && tag[0] == 's') { catOpen = false; SetSort(tag[1] - '0'); return; }
            else
            {
                int i = catSel.FindIndex(x => string.Equals(x, tag, StringComparison.OrdinalIgnoreCase));
                if (i >= 0) catSel.RemoveAt(i); else catSel.Add(tag);
            }
            prefs.Categories = new List<string>(catSel); prefs.Save();
            Sfx.Play("click");
            scrollTarget = 0;
            UpdateFilter();
        }
    }
}
