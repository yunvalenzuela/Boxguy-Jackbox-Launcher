using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

namespace JackboxPartyLauncher
{
    // ---- "Who won?" (v1.3): after a game closes, a small card at the bottom left lists the players by the names their
    // phones used in the vote. The host taps the winners of each round (several names for a team or a tie, "+ ROUND"
    // for another match in the same session). Each win is a point; the night's recap shows the leaderboard.
    // The launcher cannot see inside a game, so results are only what the host enters, and the card never blocks
    // anything: it waits 30 seconds (longer while pointed at) and is skipped when no phone has a name.
    partial class Launcher
    {
        bool winAsk; string winKey, winName; double winAt, winDoneAt, winPaused; int winOver = -1; bool winSaved;
        List<string> winNames = new List<string>(); List<HashSet<string>> winRounds = new List<HashSet<string>>();
        const double WinShowMs = 30000;
        readonly List<KeyValuePair<RectangleF, string>> winChipR = new List<KeyValuePair<RectangleF, string>>();
        static float winH = 140;
        static RectangleF WinBox { get { return R(new RectangleF(26 - EX, H - 52 - winH, 380, winH)); } }

        // the names of tonight's phones (from the vote), oldest first
        List<string> NamesTonight()
        {
            var l = new List<string>();
            if (poll == null) return l;
            lock (poll.Sync) foreach (var kv in poll.Names) if (!poll.Removed.Contains(kv.Key) && !l.Contains(kv.Value)) l.Add(kv.Value);
            return l;
        }
        void OfferWinners(string key, string name)
        {
            var names = NamesTonight(); if (names.Count < 2) return; // a win needs at least two players to mean anything
            winAsk = true; winKey = key; winName = name; winNames = names; winSaved = false;
            winRounds = new List<HashSet<string>> { new HashSet<string>() };
            winAt = clock.Elapsed.TotalMilliseconds + 1100; winOver = -1; winPaused = 0;
            FullFor(1500);
        }
        void SaveWinners()
        {
            if (winSaved) return; winSaved = true; winDoneAt = clock.Elapsed.TotalMilliseconds;
            var rounds = winRounds.Where(r => r.Count > 0).Select(r => string.Join(",", r.OrderBy(x => x))).ToList();
            if (rounds.Count == 0) { FullFor(500); return; }
            if (prefs.Wins == null) prefs.Wins = new List<WinRecord>();
            prefs.Wins.Add(new WinRecord { T = DateTime.UtcNow.Ticks, K = winKey, R = rounds });
            if (prefs.Wins.Count > 2000) prefs.Wins.RemoveRange(0, prefs.Wins.Count - 2000);
            prefs.Save(); recapPillFor = -1; // the recap is worked out again with the new result
            Sfx.Play("win"); FullFor(700);
        }
        bool WinVisible { get { return winAsk && clock.Elapsed.TotalMilliseconds >= winAt; } }
        RectangleF WinBtn(int i) { var b = WinBox; float w = i == 0 ? 96 : 76; return new RectangleF(i == 0 ? b.Right - 16 - 76 - 8 - 96 : b.Right - 16 - 76, b.Bottom - 42, w, 28); }
        RectangleF WinClose { get { var b = WinBox; return new RectangleF(b.Right - 26, b.Y + 8, 18, 18); } }
        void DrawWinners(Gfx g)
        {
            if (!winAsk) return;
            double now = clock.Elapsed.TotalMilliseconds;
            if (now < winAt) { FullFor(100); return; }
            if (winOver >= 0 && !winSaved) { winAt += now - (winPaused > 0 ? winPaused : now); winPaused = now; } else winPaused = 0;
            float a = Draw.EaseOut(Draw.Clamp01((float)(now - winAt) / 220f));
            if (winSaved) a *= 1 - Draw.Clamp01((float)(now - winDoneAt - 700) / 220f);
            else if (now - winAt > WinShowMs) a *= 1 - Draw.Clamp01((float)(now - winAt - WinShowMs) / 300f);
            if (a <= 0.001f && (winSaved || now - winAt > WinShowMs)) { winAsk = false; FullFor(200); return; }
            // chips first (their rows decide the card's height)
            winChipR.Clear();
            float cw = 380 - 32, x = 0, y = 0, chH = fChip.LineH + 8, gap = 6; int row = 0;
            var cur = winRounds[winRounds.Count - 1];
            var place = new List<KeyValuePair<RectangleF, string>>();
            foreach (var n in winNames)
            {
                float w = Draw.W(g, fBadge, n.ToUpperInvariant()) + 26;
                if (x > 0 && x + w > cw) { row++; x = 0; y += chH + gap; if (row > 2) break; }
                place.Add(new KeyValuePair<RectangleF, string>(new RectangleF(x, y, w, chH), n)); x += w + gap;
            }
            winH = 48 + (row + 1) * (chH + gap) + (winRounds.Count > 1 ? 20 : 0) + 50;
            var box = WinBox; float dy = (1 - a) * 12; box.Y += dy;
            using (var path = Draw.RR(box, 14))
            {
                using (var b = CardBrush(path, a * 0.96f)) g.FillPath(b, path);
                using (var pen = new Pen(C.A(C.T(Color.FromArgb(90, 255, 255, 255)), a), 1.2f)) g.DrawPath(pen, path);
            }
            string q = winSaved ? "Saved! It is in tonight's recap" : winRounds.Count > 1 ? "Who won round " + winRounds.Count + "?" : "Who won " + winName + "?";
            Draw.TxtFit(g, fChip, q, box.Width - 52, C.A(winSaved ? C.Yellow : Color.White, a), box.X + 16, box.Y + 14);
            var cr = WinClose; cr.Y += dy;
            using (var pen = new Pen(C.A(winOver == 99 ? Color.White : C.Muted, a), 1.6f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            { float x0 = cr.X + 9, y0 = cr.Y + 9; g.DrawLine(pen, x0 - 4, y0 - 4, x0 + 4, y0 + 4); g.DrawLine(pen, x0 + 4, y0 - 4, x0 - 4, y0 + 4); }
            float top = box.Y + 44;
            for (int i = 0; i < place.Count; i++)
            {
                var r = place[i].Key; r.X += box.X + 16; r.Y += top;
                bool on = cur.Contains(place[i].Value), hv = winOver == 10 + i;
                var fill = on ? C.Yellow : hv ? C.T(Color.FromArgb(82, 72, 120)) : C.T(Color.FromArgb(56, 48, 86));
                using (var p = Draw.RR(r, r.Height / 2)) using (var b = new SolidBrush(C.A(fill, a))) g.FillPath(b, p);
                Draw.Center(g, fBadge, place[i].Value.ToUpperInvariant(), C.A(on ? C.Ink : Color.White, a), r);
                winChipR.Add(new KeyValuePair<RectangleF, string>(new RectangleF(r.X, r.Y - dy, r.Width, r.Height), place[i].Value));
            }
            if (winRounds.Count > 1)
            {
                var done = winRounds.Take(winRounds.Count - 1).Select((rs, k) => "R" + (k + 1) + " " + (rs.Count == 0 ? "-" : string.Join(" + ", rs))).ToArray();
                Draw.TxtFit(g, fCaption2, string.Join("   ", done), box.Width - 32, C.A(C.Muted, a), box.X + 16, box.Bottom - 66);
            }
            string[] labels = { "+ ROUND", "DONE" };
            for (int i = 0; i < 2; i++)
            {
                var r = WinBtn(i); r.Y += dy; bool hv = winOver == i, off = winSaved || (i == 0 && cur.Count == 0);
                var fill = i == 1 && !off ? (hv ? Color.White : C.Yellow) : hv && !off ? C.T(Color.FromArgb(82, 72, 120)) : C.T(Color.FromArgb(56, 48, 86));
                using (var p = Draw.RR(r, r.Height / 2)) using (var b = new SolidBrush(C.A(fill, a * (off ? 0.5f : 1f)))) g.FillPath(b, p);
                Draw.Center(g, fBadge, labels[i], C.A(i == 1 && !off ? C.Ink : C.Soft, a), r);
            }
            Draw.Txt(g, fCaption2, "Tap the winners", C.A(C.Muted, a), box.X + 16, WinBtn(0).Y + dy + (28 - fCaption2.LineH) / 2);
            if (!winSaved)
            {
                float left = 1 - Draw.Clamp01((float)((now - winAt) / WinShowMs));
                using (var b = new SolidBrush(C.A(C.T(Color.FromArgb(120, 255, 255, 255)), a * 0.5f))) g.FillRectangle(b, box.X + 14, box.Bottom - 8, (box.Width - 28) * left, 1.5f);
            }
            Dirty(Draw.Grow(WinBox, 1.15f)); FullFor(100);
        }
        int WinHit(PointF pt)
        {
            if (!WinVisible || winSaved) return -1;
            if (WinClose.Contains(pt)) return 99;
            for (int i = 0; i < 2; i++) if (WinBtn(i).Contains(pt)) return i;
            for (int i = 0; i < winChipR.Count; i++) if (winChipR[i].Key.Contains(pt)) return 10 + i;
            return WinBox.Contains(pt) ? 50 : -1;
        }
        bool WinClick(PointF pt)
        {
            int h = WinHit(pt); if (h < 0) return false;
            if (h == 99) { winSaved = true; winDoneAt = clock.Elapsed.TotalMilliseconds - 700; FullFor(400); return true; } // skipped: nothing saved
            var cur = winRounds[winRounds.Count - 1];
            if (h >= 10 && h - 10 < winChipR.Count) { string n = winChipR[h - 10].Value; if (!cur.Remove(n)) cur.Add(n); Sfx.Play("tick"); }
            else if (h == 0 && cur.Count > 0) { winRounds.Add(new HashSet<string>()); Sfx.Play("swoosh"); }
            else if (h == 1) SaveWinners();
            FullFor(300); return true;
        }
        void WinHover(PointF pt) { int o = WinHit(pt); if (o != winOver) { winOver = o; FullFor(150); } }

        // the night's leaderboard for the recap: names by wins since the night started (null when nobody won)
        List<KeyValuePair<string, int>> WinsSince(long sinceTicks)
        {
            if (prefs.Wins == null) return null;
            var d = new Dictionary<string, int>();
            foreach (var w in prefs.Wins) if (w.T >= sinceTicks && w.R != null) foreach (var r in w.R) foreach (var n in r.Split(',')) if (n.Length > 0) { int c; d.TryGetValue(n, out c); d[n] = c + 1; }
            if (d.Count == 0) return null;
            return d.OrderByDescending(kv => kv.Value).ThenBy(kv => kv.Key).ToList();
        }
    }
}
