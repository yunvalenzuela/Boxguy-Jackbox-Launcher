// The on-screen keyboard and the "Did the room like it?" card.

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
        // ---- on-screen keyboard for searching with a controller (QWERTY, like Xbox and Steam)
        bool oskOpen, oskTop; int oskSel; double oskAt;
        TextBox oskTarget; // null: the search box
        // a real keyboard's shape: the letter rows are staggered, backspace ends the bottom letter row,
        // and the space bar is in the middle of the last row. Letters and numbers only.
        static readonly string[] OskRows = { "1234567890", "QWERTYUIOP", "ASDFGHJKL", "ZXCVBNM" };
        static readonly float[] OskRowOffset = { 0, 0, 0.5f, 1f }; // in keys
        const float OskKey = 44, OskGap = 7, OskKH = 34;
        const int OskBack = 36, OskClear = 37, OskSpace = 38, OskDone = 39;
        RectangleF OskR { get { float w = 10 * OskKey + 9 * OskGap + 36; float h = 26 + 5 * (OskKH + OskGap) + 30; return new RectangleF(W / 2f - w / 2, oskTop ? HeaderH - 30 : H - 44 - h - 4, w, h); } }
        static int OskCount { get { return 40; } }
        RectangleF OskKeyR(int i)
        {
            var p = OskR; float x0 = p.X + 18, y0 = p.Y + 18, u = OskKey + OskGap;
            Func<float, int, float, RectangleF> at = (col, row, wide) => new RectangleF(x0 + col * u, y0 + row * (OskKH + OskGap), wide * u - OskGap, OskKH);
            int start = 0;
            for (int r = 0; r < 4; r++)
            {
                if (i < start + OskRows[r].Length) return at(OskRowOffset[r] + (i - start), r, 1);
                start += OskRows[r].Length;
            }
            switch (i)
            {
                case OskBack: return at(8f, 3, 1.5f);
                case OskClear: return at(0, 4, 2);
                case OskSpace: return at(2, 4, 6);
                default: return at(8, 4, 2);
            }
        }
        string OskLabel(int i)
        {
            int start = 0;
            for (int r = 0; r < 4; r++) { if (i < start + OskRows[r].Length) return OskRows[r][i - start].ToString(); start += OskRows[r].Length; }
            switch (i)
            {
                case OskBack: return "BKSP";
                case OskClear: return oskTarget != null && oskTarget.Multiline ? "NEW LINE" : "CLEAR";
                case OskSpace: return "SPACE";
                default: return "DONE";
            }
        }
        string OskText { get { return oskTarget == null ? query : oskTarget.Text; } }
        void OskSet(string v)
        {
            if (oskTarget == null) SetQuery(v);
            else { oskTarget.Text = v; oskTarget.SelectionStart = v.Length; settingsDirty = true; }
        }

        void OpenOsk() { OpenOsk(null); }
        void OpenOsk(TextBox target)
        {
            oskTarget = target; oskOpen = true; oskSel = 11; oskAt = clock.Elapsed.TotalMilliseconds;
            if (target == null) { searchFocused = true; uiFocus = null; focusTile = -1; oskTop = false; }
            else
            {
                // keep the box being typed in visible: the keyboard goes to the other half of the screen
                var fr = target == tbName ? FName : target == tbSteam ? FSteam : target == tbDesc ? FDesc : FGames;
                oskTop = fr.Y + fr.Height / 2 > H / 2;
            }
            Sfx.Play("open"); FullFor(400); settingsDirty = true;
            UpdateSettingsControls();
        }
        void CloseOsk(bool toResults)
        {
            oskOpen = false; FullFor(300); Sfx.Play("back"); settingsDirty = true;
            if (oskTarget != null) { oskTarget = null; UpdateSettingsControls(); return; }
            searchFocused = false;
            if (toResults && query.Length > 0 && visible.Count > 0) { focusTile = visible[0]; ScrollToSlot(0); } // straight onto the first result
        }
        void OskPress(int i)
        {
            string l = OskLabel(i), cur = OskText;
            if (l == "SPACE") OskSet(cur + " ");
            else if (l == "BKSP") { if (cur.Length > 0) OskSet(cur.Substring(0, cur.Length - 1)); }
            else if (l == "CLEAR") OskSet("");
            else if (l == "NEW LINE") OskSet(cur + "\r\n");
            else if (l == "DONE") { CloseOsk(true); return; }
            else
            {
                // search: lower case. Pack details: a capital at the start of each word (links stay lower case)
                bool cap = oskTarget != null && oskTarget != tbSteam && (cur.Length == 0 || cur.EndsWith(" ") || cur.EndsWith("\n"));
                OskSet(cur + (cap ? l : l.ToLowerInvariant()));
            }
            Sfx.Play("tick");
        }
        bool OskKeyNav(Keys k)
        {
            var cur = OskKeyR(oskSel); float cx = cur.X + cur.Width / 2;
            int best = oskSel;
            if (k == Keys.Left || k == Keys.Right)
            {
                // along the row, wrapping round
                var row = Enumerable.Range(0, OskCount).Where(i => Math.Abs(OskKeyR(i).Y - cur.Y) < 1).ToList();
                int at = row.IndexOf(oskSel);
                best = row[(at + (k == Keys.Right ? 1 : row.Count - 1)) % row.Count];
            }
            else
            {
                float ty = cur.Y + (k == Keys.Down ? 1 : -1) * (OskKH + OskGap);
                float bd = float.MaxValue;
                for (int i = 0; i < OskCount; i++)
                {
                    var r = OskKeyR(i); if (Math.Abs(r.Y - ty) > 1) continue;
                    float d = Math.Abs(r.X + r.Width / 2 - cx); if (d < bd) { bd = d; best = i; }
                }
            }
            if (best != oskSel) { oskSel = best; Sfx.Play("hover"); }
            return true;
        }
        void DrawOsk(Gfx g)
        {
            if (!oskOpen || (oskTarget != null && !settingsOpen)) return;
            double now = clock.Elapsed.TotalMilliseconds;
            float a = Draw.EaseOut(Draw.Clamp01((float)(now - oskAt) / (prefs.LessMotion ? 1f : 120f)));
            var p = OskR; p.Y += (1 - a) * 30;
            float dy = p.Y - OskR.Y;
            using (var sp = Draw.RR(new RectangleF(p.X, p.Y + 8, p.Width, p.Height), 20)) using (var sb = new SolidBrush(Color.FromArgb((int)(110 * a), 0, 0, 0))) g.FillPath(sb, sp);
            using (var path = Draw.RR(p, 20))
            {
                using (var b = new SolidBrush(C.A(C.T(Color.FromArgb(29, 16, 56)), a))) g.FillPath(b, path);
                using (var pen = new Pen(C.A(C.Yellow, a), 2f)) g.DrawPath(pen, path);
            }
            float pulse = 0.7f + 0.3f * (float)Math.Sin(now / 1000.0 * 6);
            for (int i = 0; i < OskCount; i++)
            {
                var r = OskKeyR(i); r.Y += dy;
                bool on = i == oskSel;
                string l = OskLabel(i);
                var fill = on ? C.Yellow : C.T(Color.FromArgb(52, 38, 94));
                using (var kp = Draw.RR(r, 10))
                {
                    using (var b = new SolidBrush(C.A(fill, a))) g.FillPath(b, kp);
                    if (on) using (var fp = Draw.Hug(r, 10, 2f)) using (var pen = new Pen(C.A(Cream, a * pulse), 2f)) g.DrawPath(pen, fp);
                }
                if (l == "BKSP")
                {
                    // backspace: an arrow-shaped key outline with an x
                    float cx = r.X + r.Width / 2, cy = r.Y + r.Height / 2;
                    var col = C.A(on ? C.Ink : Color.White, a);
                    using (var pen = new Pen(col, 1.8f) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round })
                    {
                        g.DrawPolygon(pen, new[] { new PointF(cx - 13, cy), new PointF(cx - 6, cy - 7), new PointF(cx + 12, cy - 7), new PointF(cx + 12, cy + 7), new PointF(cx - 6, cy + 7) });
                        g.DrawLine(pen, cx - 1, cy - 3, cx + 5, cy + 3); g.DrawLine(pen, cx + 5, cy - 3, cx - 1, cy + 3);
                    }
                }
                else Draw.Center(g, l.Length <= 2 ? fChip : fBadge, l, C.A(on ? C.Ink : Color.White, a), new RectangleF(r.X, r.Y + 1, r.Width, r.Height));
            }
            // what the buttons do
            var hints = new[] { new[] { "A", "Type" }, new[] { "X", "Backspace" }, new[] { "Y", "Clear" }, new[] { "B", "Done" } };
            float tw = 0; foreach (var h in hints) tw += 20 + 5 + Draw.W(g, fCaption2, h[1]) + 16; tw -= 16;
            float hx = p.X + p.Width / 2 - tw / 2, hy = p.Bottom - 26;
            foreach (var h in hints)
            {
                DrawPadMark(g, h[0], new RectangleF(hx, hy, 18, 18), a);
                Draw.Txt(g, fCaption2, h[1], C.A(C.Soft, a), hx + 23, hy + 1);
                hx += 20 + 5 + Draw.W(g, fCaption2, h[1]) + 16;
            }
            FullFor(100);
        }

        // Leaving for real. The box guy jumps out of the monitor at players as a goodbye (Windows only).
        bool jumping;
        new void Leave(bool fromDialog)
        {
            if (closing) return;
            closing = true;
            if (IsMono || prefs.NoGoodbyeJump) return;
            try
            {
                PointF startC; float startH;
                if (fromDialog)
                {
                    // where he just ducked: the top middle of the Pack It Up card
                    startC = new PointF(QuitBox.X + QuitBox.Width / 2, QuitBox.Y); startH = 176 * guy.Height / (float)guy.Width;
                }
                else { startC = new PointF(16 + 50, 46); startH = HeaderH; }
                var sp = PointToScreen(new Point((int)((startC.X * scale + offX) * rf), (int)((startC.Y * scale + offY) * rf)));
                var j = new GuyJump(guy, sp, startH * scale * rf, Screen.FromControl(this).Bounds);
                j.Done = () => { try { Application.Exit(); } catch { } };
                jumping = true;
                j.Begin();
            }
            catch (Exception ex) { jumping = false; Paths.Log(ex, "goodbye jump"); }
        }

        // "Pack it up?": the box guy peeks over the card, and ducks into it when players leave
        // ---- "Did the room like it?" after a game: a small card that goes away on its own
        bool voteAsk, voteChimed; string voteKey, voteName; int voteOver = -1, voteChosen = -1; double voteAt, voteDoneAt;
        // A corner card, mouse only (no key or button can answer it by accident). It stays for 15 seconds, and
        // the countdown pauses while the pointer is on it.
        const double VoteShowMs = 15000; double votePaused;
        static RectangleF VoteBox { get { return R(new RectangleF(W - 26 - 352, H - 136, 352, 92)); } }
        static RectangleF VoteBtn(int i) { var b = VoteBox; float[] w = { 108, 80, 124 }; float x = b.X + 16; for (int k = 0; k < i; k++) x += w[k] + 8; return new RectangleF(x, b.Y + 48, w[i], 30); }
        static RectangleF VoteClose { get { var b = VoteBox; return new RectangleF(b.Right - 26, b.Y + 8, 18, 18); } }
        static readonly string[] VoteLabels = { "LOVED IT", "OK", "NOT FOR US" };
        void AskVote(string key, string name, int mins)
        {
            voteAsk = true; voteKey = key; voteName = name; voteOver = -1; voteChosen = -1;
            voteAt = clock.Elapsed.TotalMilliseconds + 900; // after the launcher has come back
            voteChimed = false;
            FullFor(1500);
        }
        void AnswerVote(int choice)
        {
            if (!voteAsk || voteChosen >= 0) return;
            voteChosen = choice; voteDoneAt = clock.Elapsed.TotalMilliseconds;
            if (choice != 1)
            {
                if (prefs.Votes == null) prefs.Votes = new Dictionary<string, int>();
                int v; prefs.Votes.TryGetValue(voteKey, out v); prefs.Votes[voteKey] = Math.Max(-5, Math.Min(5, v + (choice == 0 ? 1 : -1)));
                prefs.Save();
                if (sortMode == 2) UpdateFilter();
            }
            Sfx.Play(choice == 0 ? "favon" : "click");
            if (choice != 2) { moreLoved = choice == 0; OfferMoreLikeThis(voteKey); } // liked or fine, nothing queued: three more like it
            FullFor(700);
        }
        bool VoteVisible { get { return voteAsk && clock.Elapsed.TotalMilliseconds >= voteAt; } }
        void DrawVote(Gfx g)
        {
            if (!voteAsk) return;
            double now = clock.Elapsed.TotalMilliseconds;
            if (now < voteAt) { FullFor(100); return; }
            if (voteOver >= 0 && voteChosen < 0) { voteAt += now - (votePaused > 0 ? votePaused : now); votePaused = now; } else votePaused = 0; // waits while players point at it
            if (!voteChimed) { voteChimed = true; Sfx.Play("swoosh"); }
            float a = Draw.EaseOut(Draw.Clamp01((float)(now - voteAt) / 220f));
            if (voteChosen >= 0) a *= 1 - Draw.Clamp01((float)(now - voteDoneAt - 350) / 220f);
            else if (now - voteAt > VoteShowMs) a *= 1 - Draw.Clamp01((float)(now - voteAt - VoteShowMs) / 300f);
            if (a <= 0.001f && (voteChosen >= 0 || now - voteAt > VoteShowMs)) { voteAsk = false; FullFor(200); return; }
            var box = VoteBox; float dy = (1 - a) * 12; box.Y += dy;
            using (var path = Draw.RR(box, 14))
            {
                using (var b = CardBrush(path, a * 0.96f)) g.FillPath(b, path);
                using (var pen = new Pen(C.A(C.T(Color.FromArgb(90, 255, 255, 255)), a), 1.2f)) g.DrawPath(pen, path);
            }
            string q = voteChosen == 0 ? "Noted: more of " + voteName : voteChosen == 2 ? "Noted: less of " + voteName : voteChosen == 1 ? "Thanks" : "Did the room like " + voteName + "?";
            Draw.TxtFit(g, fChip, q, box.Width - 52, C.A(Color.White, a), box.X + 16, box.Y + 14);
            // close
            var cr = VoteClose; cr.Y += dy;
            using (var pen = new Pen(C.A(voteOver == 3 ? Color.White : C.Muted, a), 1.6f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            { float x0 = cr.X + 9, y0 = cr.Y + 9; g.DrawLine(pen, x0 - 4, y0 - 4, x0 + 4, y0 + 4); g.DrawLine(pen, x0 + 4, y0 - 4, x0 - 4, y0 + 4); }
            for (int i = 0; i < 3; i++)
            {
                var r = VoteBtn(i); r.Y += dy;
                bool on = voteChosen == i, hov = voteOver == i && voteChosen < 0;
                var fill = on ? C.Yellow : hov ? C.T(Color.FromArgb(82, 72, 120)) : C.T(Color.FromArgb(56, 48, 86));
                using (var p = Draw.RR(r, r.Height / 2)) using (var b = new SolidBrush(C.A(fill, a * (voteChosen >= 0 && !on ? 0.5f : 1f)))) g.FillPath(b, p);
                Draw.Center(g, fBadge, VoteLabels[i], C.A(on ? C.Ink : C.Soft, a), r);
            }
            if (voteChosen < 0)
            {
                float left = 1 - Draw.Clamp01((float)((now - voteAt) / VoteShowMs));
                using (var b = new SolidBrush(C.A(C.T(Color.FromArgb(120, 255, 255, 255)), a * 0.5f))) g.FillRectangle(b, box.X + 14, box.Bottom - 8, (box.Width - 28) * left, 1.5f);
            }
            Dirty(Draw.Grow(VoteBox, 1.15f)); FullFor(100);
        }
        // mouse only; true when the card took the click
        bool VoteClick(PointF pt)
        {
            if (!VoteVisible || voteChosen >= 0) return false;
            if (VoteClose.Contains(pt)) { voteChosen = 1; voteDoneAt = clock.Elapsed.TotalMilliseconds - 350; FullFor(400); return true; }
            for (int i = 0; i < 3; i++) if (VoteBtn(i).Contains(pt)) { AnswerVote(i); return true; }
            return VoteBox.Contains(pt);
        }
        void VoteHover(PointF pt)
        {
            int o = -1;
            if (VoteVisible && voteChosen < 0) { if (VoteClose.Contains(pt)) o = 3; else for (int i = 0; i < 3; i++) if (VoteBtn(i).Contains(pt)) o = i; if (o < 0 && VoteBox.Contains(pt)) o = 9; }
            if (o != voteOver) { voteOver = o; FullFor(150); }
        }
    }
}
