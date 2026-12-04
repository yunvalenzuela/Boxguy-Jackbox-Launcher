// The controls list and the game's own settings card.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace JackboxPartyLauncher
{
    partial class Launcher
    {
        // ---- shortcuts overlay (F1 or ?)
        // ---- the game's own settings card (see GameSettings): opened from a pack page
        bool gsOpen; double gsAt; Pack gsPack; string gsFile, gsMsg; bool gsMsgOk; List<GameSettings.Group> gsGroups; int gsGroup, gsSel, gsOver = -1;
        readonly Dictionary<string, KeyValuePair<double, bool>> gsHas = new Dictionary<string, KeyValuePair<double, bool>>();
        bool HasGameSettings(Pack p)
        {
            // checked at most every few seconds per pack (it looks at the disk)
            KeyValuePair<double, bool> c; double now = clock.Elapsed.TotalMilliseconds;
            if (p == null || p.Custom) return false;
            if (gsHas.TryGetValue(p.Name, out c) && now - c.Key < 4000) return c.Value;
            bool has = GameSettings.FileFor(p.Name) != null; gsHas[p.Name] = new KeyValuePair<double, bool>(now, has); return has;
        }
        string GsTitle(Pack p, string prefix)
        {
            string np = Search.Norm(prefix).Replace(" ", "");
            foreach (var g in p.Games) if (g.Norm.Replace(" ", "") == np) return g.Name;
            return System.Text.RegularExpressions.Regex.Replace(prefix, "([a-z])([A-Z0-9])", "$1 $2"); // "FakinIt" -> "Fakin It"
        }
        void OpenGameSettings(Pack p, Game focus)
        {
            gsPack = p; gsFile = GameSettings.FileFor(p.Name); gsMsg = null; gsSel = 0; gsOver = -1; gsGroup = 0;
            gsGroups = gsFile == null ? null : GameSettings.Read(gsFile, x => GsTitle(p, x));
            if (gsGroups != null && focus != null) { int fi = gsGroups.FindIndex(x => x.Title == focus.Name); if (fi >= 0) gsGroup = fi; }
            gsOpen = true; gsAt = clock.Elapsed.TotalMilliseconds; hoverTile = -1; infoItem = -1; infoPending = -1;
            Sfx.Play("swoosh"); FullFor(400);
        }
        void CloseGameSettings() { gsOpen = false; Sfx.Play("click"); FullFor(300); }
        const float GsW = 520;
        // off: writing the file was tried on Windows and the games did not pick it up, so the link stays hidden until that is solved
        static readonly bool GameSettingsLink = false;
        int GsRowCount { get { return gsGroups != null && gsGroup < gsGroups.Count ? gsGroups[gsGroup].Items.Count : 0; } }
        float GsH { get { return 150 + Math.Max(2, GsRowCount) * 40 + 96; } }
        RectangleF GsBox { get { return new RectangleF((W - GsW) / 2f, Math.Max(12, (H - GsH) / 2f), GsW, GsH); } }
        SizeF NeedGs { get { return new SizeF(GsW + 40, GsH + 24); } }
        RectangleF GsRow(int i) { var b = GsBox; return new RectangleF(b.X + 28, b.Y + 140 + i * 40, b.Width - 56, 36); }
        RectangleF GsClose { get { var b = GsBox; return new RectangleF(b.X + (b.Width - 120) / 2, b.Bottom - 58, 120, 38); } }
        RectangleF GsArrow(int d) { var b = GsBox; return new RectangleF(d < 0 ? b.X + 26 : b.Right - 26 - 34, b.Y + 92, 34, 30); }
        void GsToggle(int i)
        {
            if (gsGroups == null || gsGroup >= gsGroups.Count || i < 0 || i >= GsRowCount) return;
            if (hiddenForGame) { gsMsg = "Close the game first: it saves its own settings when it quits."; gsMsgOk = false; Sfx.Play("nope"); return; }
            var gp = gsGroups[gsGroup]; var it = gp.Items[i];
            string err = GameSettings.Set(gsFile, gsPack.Name, gp.Key, gp.Prefix + it.Key, !it.Value);
            if (err != null) { gsMsg = err; gsMsgOk = false; Sfx.Play("nope"); return; }
            gp.Items[i] = new KeyValuePair<string, bool>(it.Key, !it.Value);
            gsMsg = "Saved. Start the game to see it there."; gsMsgOk = true;
            Sfx.Play(!it.Value ? "favon" : "favoff"); FullFor(300);
        }
        void DrawGameSettings(Gfx g)
        {
            if (!gsOpen) return;
            float a = Draw.EaseOut(Draw.Clamp01((float)(clock.Elapsed.TotalMilliseconds - gsAt) / CardInMs));
            DrawDim(g, a);
            var st = g.Save(); g.TranslateTransform(0, (1 - a) * CardSlide);
            try
            {
                var box = GsBox;
                using (var path = Draw.RR(box, 22)) { using (var b = CardBrush(path, a)) g.FillPath(b, path); using (var pen = new Pen(C.A(C.Yellow, a), 2.5f)) g.DrawPath(pen, path); }
                Draw.Center(g, fLabel, "GAME SETTINGS", C.A(C.Yellow, a), new RectangleF(box.X, box.Y + 22, box.Width, 20));
                Draw.CenterFit(g, fDetailTitle, gsPack != null ? ShortPack(gsPack) : "", box.Width - 60, C.A(Color.White, a), new RectangleF(box.X, box.Y + 42, box.Width, fDetailTitle.LineH));
                bool any = gsGroups != null && gsGroups.Count > 0;
                if (any)
                {
                    var gp = gsGroups[gsGroup];
                    string sub = gp.Title ?? "For every game in this pack";
                    if (gsGroups.Count > 1) sub += "   (" + (gsGroup + 1) + " of " + gsGroups.Count + ")";
                    Draw.CenterFit(g, fChip, sub, box.Width - 140, C.A(C.Soft, a), new RectangleF(box.X, box.Y + 96, box.Width, 24));
                    if (gsGroups.Count > 1)
                        for (int d = -1; d <= 1; d += 2)
                        {
                            var ar = GsArrow(d); bool h = gsOver == (d < 0 ? 100 : 101);
                            using (var p = Draw.RR(ar, 12)) using (var b = new SolidBrush(C.A(h ? C.Panel2 : C.Panel, a))) g.FillPath(b, p);
                            Draw.Center(g, fChip, d < 0 ? "\u2039" : "\u203A", C.A(h ? C.Yellow : C.Soft, a), ar);
                        }
                    for (int i = 0; i < gp.Items.Count; i++)
                    {
                        var r = GsRow(i); var it = gp.Items[i];
                        bool hov = i == gsOver || (padNav && i == gsSel);
                        using (var p = Draw.RR(r, 10)) using (var b = new SolidBrush(C.A(hov ? C.Panel2 : C.Panel, a * (hov ? 1 : 0.7f)))) g.FillPath(b, p);
                        string label = GameSettings.Known.First(k => k[0] == it.Key)[1];
                        Draw.Txt(g, fSmall, label, C.A(Color.White, a), r.X + 14, r.Y + (r.Height - fSmall.LineH) / 2);
                        var sw = new RectangleF(r.Right - 14 - 44, r.Y + (r.Height - 24) / 2, 44, 24);
                        using (var p = Draw.RR(sw, 12)) using (var b = new SolidBrush(C.A(it.Value ? C.Yellow : C.T(Color.FromArgb(70, 62, 104)), a))) g.FillPath(b, p);
                        float kx = it.Value ? sw.Right - 21 : sw.X + 3;
                        using (var b = new SolidBrush(C.A(it.Value ? C.Ink : Cream, a))) g.FillEllipse(b, kx, sw.Y + 3, 18, 18);
                        Draw.Right(g, fLabel, it.Value ? "ON" : "OFF", C.A(it.Value ? C.Yellow : C.Muted, a), sw.X - 10, r.Y + (r.Height - fLabel.LineH) / 2);
                    }
                }
                else
                {
                    string why = gsFile == null ? "This pack has no settings file yet." : gsGroups == null ? "The settings file could not be read, so it is left alone." : "No settings saved yet.";
                    Draw.Center(g, fChip, why, C.A(Color.White, a), new RectangleF(box.X, box.Y + 120, box.Width, 26));
                    Draw.MixedBlock(g, fSmall, "Start the pack, open a game's settings and change anything once. The game then saves its settings, and they show up here.", C.A(C.Soft, a), box.X + 50, box.Y + 152, box.Width - 100, 80);
                }
                string foot = gsMsg ?? "Changed in the game's own settings file. A copy is kept before every change.";
                Draw.CenterFit(g, fCaption2, foot, box.Width - 50, C.A(gsMsg == null ? C.Muted : gsMsgOk ? C.Teal : C.Pink, a), new RectangleF(box.X, GsClose.Y - 26, box.Width, 18));
                var cr = GsClose; bool ch = gsOver == 200;
                using (var p = Draw.RR(cr, cr.Height / 2)) using (var b = new SolidBrush(C.A(ch ? C.T(Color.FromArgb(82, 72, 120)) : C.T(Color.FromArgb(56, 48, 86)), a))) g.FillPath(b, p);
                Draw.Center(g, fBadge, "CLOSE", C.A(Color.White, a), cr);
            }
            finally { g.Restore(st); }
            if (a < 1) FullFor(100);
        }
        int GsHit(PointF p)
        {
            if (GsClose.Contains(p)) return 200;
            if (gsGroups != null && gsGroups.Count > 1) { if (GsArrow(-1).Contains(p)) return 100; if (GsArrow(1).Contains(p)) return 101; }
            for (int i = 0; i < GsRowCount; i++) if (GsRow(i).Contains(p)) return i;
            return -1;
        }
        void GsPress(int hit)
        {
            if (hit == 200) { CloseGameSettings(); return; }
            if (hit == 100 || hit == 101) { gsGroup = (gsGroup + (hit == 100 ? -1 : 1) + gsGroups.Count) % gsGroups.Count; gsSel = 0; gsMsg = null; Sfx.Play("tick"); FullFor(200); return; }
            if (hit >= 0) { gsSel = hit; GsToggle(hit); }
        }
        bool GsKey(Keys k)
        {
            if (!gsOpen) return false;
            int n = GsRowCount;
            switch (k & Keys.KeyCode)
            {
                case Keys.Escape: CloseGameSettings(); break;
                case Keys.Up: if (n > 0) { gsSel = (gsSel + n - 1) % n; Sfx.Play("hover"); } break;
                case Keys.Down: case Keys.Tab: if (n > 0) { gsSel = (gsSel + 1) % n; Sfx.Play("hover"); } break;
                case Keys.Left: if (gsGroups != null && gsGroups.Count > 1) GsPress(100); break;
                case Keys.Right: if (gsGroups != null && gsGroups.Count > 1) GsPress(101); break;
                case Keys.Enter: case Keys.Space: if (n > 0) GsToggle(gsSel); else CloseGameSettings(); break;
            }
            padNav = (k & Keys.KeyCode) != Keys.Escape; FullFor(200); return true;
        }
        bool helpOpen; double helpAt; RectangleF helpVerR; bool helpVerHover;
        void ShowWhatsNew()
        {
            welcPage = 0; whatsNew = true; whatsNewAfter = false; welcAt = clock.Elapsed.TotalMilliseconds; welcSel = 0;
            hoverTile = -1; infoItem = -1; infoPending = -1; Sfx.Play("swoosh"); FullFor(500);
        }
        RectangleF helpLinkR; bool helpLinkHover; const string DevUrl = "https://github.com/yunvalenzuela";
        bool footHover; RectangleF footR; // the hint line at the bottom: points to the shortcuts list
        // the two links on the controls page, for the controller and arrow keys: 0 none, 1 "What's new?", 2 the GitHub page
        int helpFocus;
        void HelpGo(int f)
        {
            if (f == 1) { helpVerHover = false; ToggleHelp(); ShowWhatsNew(); }
            else if (f == 2) { try { Process.Start(new ProcessStartInfo(DevUrl) { UseShellExecute = true }); } catch { } }
        }
        // a press on the controls page: left or right (or up, down, Tab) picks a link, A or Enter opens it, anything else closes
        void HelpPress(bool move, bool fwd, bool go, int page = 0)
        {
            if (page != 0) { int np = Math.Max(0, Math.Min(1, helpPage + page)); if (np != helpPage) { helpPage = np; Sfx.Play("hover"); FullFor(250); } return; }
            if (move) { helpFocus = helpFocus == 0 ? (fwd ? 1 : 2) : helpFocus == 1 ? 2 : 1; Sfx.Play("hover"); FullFor(200); return; }
            if (go && helpFocus != 0) { HelpGo(helpFocus); return; }
            ToggleHelp();
        }
        int helpPage; RectangleF[] helpTabR = new RectangleF[2]; // the list is two pages: playing, and getting around
        void ToggleHelp() { helpFocus = 0; helpPage = 0; helpOpen = !helpOpen; if (helpOpen) { hoverTile = -1; infoItem = -1; infoPending = -1; overTool = null; } helpAt = clock.Elapsed.TotalMilliseconds; Sfx.Play(helpOpen ? "swoosh" : "click"); FullFor(400); }
        const float HelpW = 640, HelpH = 444; // compact: it should not fill a small window
        void DrawHelp(Gfx g)
        {
            if (!helpOpen) return;
            float a = Draw.EaseOut(Draw.Clamp01((float)(clock.Elapsed.TotalMilliseconds - helpAt) / CardInMs));
            DrawDim(g, a);
            var box = new RectangleF((W - HelpW) / 2f, Math.Max(10, (H - HelpH) / 2f), HelpW, HelpH); box.Y += (1 - a) * CardSlide; // centered in the window
            using (var path = Draw.RR(box, 22))
            {
                using (var b = CardBrush(path, a)) g.FillPath(b, path);
                using (var pen = new Pen(C.A(C.Yellow, a), 2.5f)) g.DrawPath(pen, path);
            }
            Draw.Center(g, fDetailTitle, "CONTROLS", C.A(Color.White, a), new RectangleF(box.X, box.Y + 16, box.Width, 40));
            // two pages, picked with the tabs, left and right, or LB and RB: what you do on a game night, then the rest
            {
                string[] tabs = { "GAME NIGHT", "GETTING AROUND" };
                float tw0 = Draw.W(g, fLabel, tabs[0]) + 36, tw1 = Draw.W(g, fLabel, tabs[1]) + 36, tx = box.X + (box.Width - tw0 - tw1 - 8) / 2;
                for (int ti = 0; ti < 2; ti++)
                {
                    var tr = new RectangleF(tx, box.Y + 62, ti == 0 ? tw0 : tw1, 28); tx += tr.Width + 8;
                    helpTabR[ti] = tr;
                    bool on = ti == helpPage;
                    using (var p = Draw.RR(tr, 14))
                    {
                        using (var b = new SolidBrush(C.A(on ? C.Yellow : C.Panel2, a))) g.FillPath(b, p);
                        if (!on) using (var pen = new Pen(C.A(C.T(Color.FromArgb(90, 80, 130)), a), 1.4f)) g.DrawPath(pen, p);
                    }
                    Draw.Center(g, fLabel, tabs[ti], C.A(on ? C.Ink : C.Soft, a), tr);
                }
            }
            // one row per action: what it does, then its key, then its controller button
            var rows = helpPage == 0 ? new[] {
                new[] { "Open or play", "Enter", "A" },
                new[] { "Back", "Esc", "B" },
                new[] { "Favorite", "Click the heart", "X" },
                new[] { "Surprise me", "Ctrl + R", "Y" },
                new[] { "Vote from phones", "Ctrl + P", "Y:hold" },
                new[] { "Queue a game", "Ctrl + Q", "X:hold" },
                new[] { "See the queue", "Ctrl + Shift + Q", "SEL:tap" },
                new[] { "Tonight's recap", "Ctrl + T", "RS:click" } } : new[] {
                new[] { "Packs or games", "Tab", "LT|RT" },
                new[] { "Next or previous pack", "< >  or  Page Up / Down", "LB|RB" },
                new[] { "Search", "Type", "LS:click" },
                new[] { "Bigger or smaller tiles", "Ctrl + / -", "LB|RS" },
                new[] { "Edit a pack or game", "Right-click", "START:hold" },
                new[] { "Settings", "Ctrl + ,", "START:tap" },
                new[] { "Full screen", "F11", "LB|RB:together" },
                new[] { "This list", "F1", "SEL:hold" } };
            float c0 = box.X + 32, c1 = box.X + 262, c2 = box.X + 436, y0 = box.Y + 106, rh = 23;
            Draw.Txt(g, fLabel, "ACTION", C.A(C.Yellow, a), c0, y0);
            Draw.Txt(g, fLabel, "KEYBOARD", C.A(C.Yellow, a), c1, y0);
            Draw.Txt(g, fLabel, PadPS ? "PLAYSTATION" : "CONTROLLER", C.A(C.Yellow, a), c2, y0);
            for (int i = 0; i < rows.Length; i++)
            {
                float y = y0 + 22 + i * rh;
                if (i % 2 == 0) using (var b = new SolidBrush(C.A(C.T(Color.FromArgb(18, 255, 255, 255)), a))) g.FillRectangle(b, box.X + 18, y - 2, box.Width - 36, rh);
                Draw.Txt(g, fSmall, rows[i][0], C.A(C.Text, a), c0, y + 1);
                string k = rows[i][1];
                if (k == "Type" || k == "Click the heart") Draw.Txt(g, fSmall, k, C.A(C.Soft, a), c1, y + 1);
                else
                {
                    float kw = Draw.W(g, fBadge, k) + 16;
                    var kr = new RectangleF(c1, y, kw, 20);
                    using (var p = Draw.RR(kr, 6))
                    {
                        using (var b = new SolidBrush(C.A(C.T(Color.FromArgb(62, 54, 92)), a))) g.FillPath(b, p);
                        using (var pen = new Pen(C.A(C.T(Color.FromArgb(120, 110, 160)), a), 1f)) g.DrawPath(pen, p);
                    }
                    Draw.Center(g, fBadge, k, C.A(Color.White, a), kr);
                }
                string m = rows[i][2]; if (m.Length == 0) { Draw.Txt(g, fSmall, "\u2014", C.A(C.Muted, a), c2, y + 1); continue; }
                string note = ""; int ci = m.IndexOf(':'); if (ci > 0) { note = m.Substring(ci + 1); m = m.Substring(0, ci); } // "hold", "tap" or "click" after the button
                float x = c2;
                foreach (var mk in m.Split('|'))
                {
                    if (mk == "START")
                    {
                        string st = PadPS ? "OPTIONS" : "MENU";
                        var sr = new RectangleF(x, y, Draw.W(g, fBadge, st) + 14, 20);
                        using (var p = Draw.RR(sr, 10)) using (var b = new SolidBrush(C.A(C.T(Color.FromArgb(70, 62, 104)), a))) g.FillPath(b, p);
                        Draw.Center(g, fBadge, st, C.A(Color.White, a), sr); x += sr.Width + 4; continue;
                    }
                    float mw = mk.Length == 1 ? 20 : 30;
                    DrawPadMark(g, mk, new RectangleF(x, y, mw, 20), a); x += mw + 4;
                }
                Draw.Txt(g, fCaption2, note.Length > 0 ? note : m == "LB|RS" ? "hold, up or down" : "", C.A(C.Muted, a), x + 4, y + 3);
            }
            {
                // a thin line, then three centered lines with even spacing: the build, the credit, the games' owner
                float lineY = box.Bottom - 104;
                using (var pen = new Pen(C.A(C.T(Color.FromArgb(70, 255, 255, 255)), a), 1f)) g.DrawLine(pen, box.X + 140, lineY, box.Right - 140, lineY);
                var ver = Assembly.GetExecutingAssembly().GetName().Version;
                // every line is placed the same way (by its top edge) and 20 apart, so the gaps are even
                Action<string, Color, float> line = (txt, col, y) => Draw.Txt(g, fCaption2, txt, col, box.X + (box.Width - Draw.W(g, fCaption2, txt)) / 2, y);
                {
                    // the version, and a link that opens "What's new" again
                    string vs = "Boxguy Launcher for Jackbox v" + ver.Major + "." + ver.Minor + "." + ver.Build + " \u2022 ", wn = "What's new?"; // a dot between, as in the footer
                    float vw = Draw.W(g, fCaption2, vs), nw = Draw.W(g, fCaption2, wn), vx = box.X + (box.Width - vw - nw) / 2;
                    Draw.Txt(g, fCaption2, vs, C.A(C.Muted, a), vx, lineY + 12);
                    bool vOn = helpVerHover || helpFocus == 1; // pointed at, or picked with a controller or the arrow keys
                    var vc = C.A(vOn ? Color.White : C.Yellow, a);
                    Draw.Txt(g, fCaption2, wn, vc, vx + vw, lineY + 12);
                    helpVerR = new RectangleF(vx + vw - 4, lineY + 9, nw + 8, 22);
                    if (vOn) using (var pen = new Pen(vc, 1f)) g.DrawLine(pen, vx + vw, lineY + 28, vx + vw + nw, lineY + 28);
                }
                const string by = "Launcher developed and designed by ", gh = "Yun Valenzuela"; // the name opens the GitHub page
                float bw = Draw.W(g, fCaption2, by), gw = Draw.W(g, fCaption2, gh), aw = 12, cx0 = box.X + (box.Width - bw - gw - aw) / 2, cy0 = lineY + 32;
                Draw.Txt(g, fCaption2, by, C.A(C.Soft, a), cx0, cy0);
                bool lOn = helpLinkHover || helpFocus == 2;
                var lc = C.A(lOn ? Color.White : C.Yellow, a);
                Draw.Txt(g, fCaption2, gh, lc, cx0 + bw, cy0);
                {
                    // a small drawn arrow (the font's own arrow sign came out tiny and blurry)
                    float ax = cx0 + bw + gw + 5, ay = cy0 + 4;
                    using (var pen = new Pen(lc, 1.4f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    { g.DrawLine(pen, ax, ay + 7, ax + 7, ay); g.DrawLine(pen, ax + 2.5f, ay, ax + 7, ay); g.DrawLine(pen, ax + 7, ay, ax + 7, ay + 4.5f); }
                }
                helpLinkR = new RectangleF(cx0 + bw - 4, cy0 - 3, gw + aw + 8, 22);
                if (lOn) using (var pen = new Pen(lc, 1f)) g.DrawLine(pen, cx0 + bw, cy0 + 16, cx0 + bw + gw, cy0 + 16);
                line("All games are by Jackbox Games, Inc.", C.A(C.Muted, a), lineY + 52);
                line(PadPS || padNav ? "Left or right picks a link, A opens it, any other button closes" : "Press any key to close", C.A(Color.FromArgb(120, C.Muted), a), lineY + 78);
            }
            FullFor(100);
        }

        double startDownAt; bool startUsed;
        bool quitAsk, quitLeaving; int quitOver = -1; double quitAt, quitLeaveAt;
        // a question with a longer explanation gets a taller box, so its text is never cut off
        RectangleF QuitBox { get { float h = askDo != null ? 240 : 196; return new RectangleF((W - 440) / 2f, 230 - (h - 196) / 2, 440, h); } }
        int QuitBtnCount { get { return askThird != null && askDo != null ? 3 : 2; } }
        RectangleF QuitBtn(int i)
        {
            var b = QuitBox; int n = QuitBtnCount;
            float gap = 12, w = n == 3 ? 118 : 178, x0 = b.X + (b.Width - n * w - (n - 1) * gap) / 2;
            return new RectangleF(x0 + i * (w + gap), b.Bottom - 68, w, 46);
        }
        void AskQuitOrRecap() { if (!recapShown && BuildRecap() && recapPlays >= 2) OpenRecap(true); else AskQuit(); }
        void AskQuit() { askDo = null; quitAsk = true; quitLeaving = false; quitOver = -1; quitAt = clock.Elapsed.TotalMilliseconds; Sfx.Play("swoosh"); FullFor(400); }

        // the same box, for any question (like removing a pack): the box guy peeks over it too
        Action askDo; string askTitle, askText, askNo, askYes;
        Action askNoDo; // the left button's own action (null: it just closes the box)
        string askThird; // with three buttons: KEEP (closes), the left action (askNoDo), and the right one (askDo)
        void Confirm(string title, string text, string no, string yes, Action onYes) { Confirm(title, text, no, yes, onYes, null); }
        void Confirm(string title, string text, string no, string yes, Action onYes, Action onNo)
        {
            askTitle = title; askText = text; askNo = no; askYes = yes; askDo = onYes; askNoDo = onNo; askThird = null;
            quitAsk = true; quitLeaving = false; quitOver = -1; quitAt = clock.Elapsed.TotalMilliseconds;
            if (settingsOpen) foreach (var tb in AllBoxes) tb.Visible = false; // real Windows boxes would show through the card
            controlsShown = false;
            Sfx.Play("swoosh"); FullFor(400); settingsDirty = true; RepaintAll();
        }
        // three answers: KEEP IT, a middle one and a right one
        void Confirm3(string title, string text, string keep, string mid, string right, Action onRight, Action onMid)
        {
            Confirm(title, text, mid, right, onRight, onMid); askThird = keep;
        }
        void AnswerButton(int i)
        {
            if (QuitBtnCount == 3)
            {
                if (i == 0) { AnswerQuit(false); return; }        // keep: nothing happens
                if (i == 1) { AnswerQuit(false, true); return; }  // the middle action
                AnswerQuit(true, false); return;                  // the right action (straight in: the one-argument version treats a yes from the keyboard as keep)
            }
            if (i == 0) AnswerQuit(false, true); else AnswerQuit(true);
        }
        void AnswerQuit(bool leave) { if (leave && QuitBtnCount == 3) leave = false; AnswerQuit(leave, false); } // keys and A: never the risky choice
        void AnswerQuit(bool leave, bool leftButton)
        {
            if (quitLeaving) return;
            if (askDo != null)
            {
                var act = askDo; var noAct = askNoDo; askDo = null; askNoDo = null; askThird = null; quitAsk = false; FullFor(300); settingsDirty = true; panelSnapStale = true;
                Sfx.Play(leave ? "back" : "click");
                if (leave) act();
                else if (leftButton && noAct != null) noAct(); // Esc or a click outside the box only closes it
                return;
            }
            if (leave) { quitLeaving = true; quitLeaveAt = clock.Elapsed.TotalMilliseconds; Sfx.Play("back"); FullFor(900); return; } // he ducks, then the window closes
            quitAsk = false; FullFor(300); Sfx.Play("click");
        }
        void DrawQuitAsk(Gfx g)
        {
            if (!quitAsk) return;
            g.CompositingMode = CompositingMode.SourceOver;
            g.ResetClip();
            double now = clock.Elapsed.TotalMilliseconds;
            float a = Draw.EaseOut(Draw.Clamp01((float)(now - quitAt) / (prefs.LessMotion ? 1f : 140f)));
            using (var b = new SolidBrush(C.A(C.T(Color.FromArgb(10, 6, 22)), 0.74f * a))) { float ey = offY / scale; g.FillRectangle(b, -offX / scale - 2, -ey - 2, W + offX / scale * 2 + 4, H + ey * 2 + 4); }
            var box = QuitBox; box.Y += (1 - Draw.EaseBack(a)) * 24;

            // the guy: pops up behind the card, now and then ducks halfway, and ducks all the way when players leave
            float gw = 176, gh = guy.Height * gw / guy.Width;
            float pop = Draw.EaseBack(Draw.Clamp01((float)(now - quitAt - 120) / 420f));
            double cyc = ((now - quitAt) / 2400.0) % 1.0;
            float duck = cyc < 0.4 ? 0 : cyc < 0.55 ? Draw.EaseInOut((float)((cyc - 0.4) / 0.15)) * 0.32f : cyc < 0.75 ? 0.32f : cyc < 0.9 ? (1 - Draw.EaseInOut((float)((cyc - 0.75) / 0.15))) * 0.32f : 0;
            if (quitLeaving) { float q = Draw.Clamp01((float)(now - quitLeaveAt) / 380f); duck = Math.Max(duck, q * q); }
            if (quitOver == 1 && !quitLeaving) duck = Math.Max(duck, 0.12f); // nervous when players point at PACK IT UP
            float peek = gh * 0.72f; // how much of him shows above the card
            float gy = box.Y + 8 - peek * pop + duck * (peek + 6);
            float wob = (float)Math.Sin(now / 160.0) * (quitOver == 1 && !quitLeaving ? 1.5f : 0);
            var gr = new RectangleF(box.X + box.Width / 2 - gw / 2 + wob, gy, gw, gh);
            var st0 = g.Save();
            g.SetClip(new RectangleF(box.X - 40, -400, box.Width + 80, box.Y + 10 + 400)); // he never shows below the card's top
            g.InterpolationMode = InterpolationMode.Bilinear;
            g.DrawImage(guy, gr);
            g.Restore(st0);

            // the card
            bool xpDialog = C.Cur.Aero;
            bool asking = askDo != null;
            string title = asking ? askTitle : "PACK IT UP?";
            string[] labels = asking ? (QuitBtnCount == 3 ? new[] { askThird, askNo, askYes } : new[] { askNo, askYes }) : new[] { "NOT YET", "PACK IT UP" };
            if (xpDialog)
            {
                // Windows XP "Turn off computer" dialog: deep navy top/bottom bands, glowing pale-blue divider streak,
                // cornflower-blue center panel, crisp white title with dark-blue XP shadow, and glossy XP buttons
                const float rad = 8f, hdrH = 28f, footH = 12f;
                using (var sp = Draw.RR(new RectangleF(box.X + 2, box.Y + 6, box.Width, box.Height), rad))
                using (var sb = new SolidBrush(Color.FromArgb((int)(120 * a), 0, 12, 40))) g.FillPath(sb, sp);
                using (var path = Draw.RR(box, rad))
                {
                    var st = g.Save();
                    g.SetClip(path, CombineMode.Intersect);
                    // middle cornflower-blue body
                    var bodyR = new RectangleF(box.X, box.Y + hdrH, box.Width, box.Height - hdrH - footH);
                    using (var b = Gfx.Lin(new RectangleF(bodyR.X, bodyR.Y - 1, bodyR.Width, bodyR.Height + 2), C.A(Color.FromArgb(90, 128, 222), a), C.A(Color.FromArgb(50, 86, 184), a), LinearGradientMode.Vertical)) g.FillRectangle(b, bodyR);
                    // soft upper-left sky highlight (characteristic of the XP shutdown box)
                    Glow(g, box.X + box.Width * 0.24f, box.Y + hdrH + 26, 175, Color.FromArgb(170, 208, 255), 0.24f * a);
                    // deep XP navy top header bar
                    var hdrR = new RectangleF(box.X, box.Y, box.Width, hdrH);
                    using (var b = Gfx.Lin(new RectangleF(hdrR.X, hdrR.Y - 1, hdrR.Width, hdrR.Height + 2), C.A(Color.FromArgb(0, 58, 174), a), C.A(Color.FromArgb(0, 42, 136), a), LinearGradientMode.Vertical)) g.FillRectangle(b, hdrR);
                    using (var b = new SolidBrush(C.A(Color.FromArgb(62, 255, 255, 255), a))) g.FillRectangle(b, box.X, box.Y + 1, box.Width, 1.5f);
                    string barCaption = "Boxguy Launcher";
                    float capY = box.Y + (hdrH - fCaption2.LineH) / 2;
                    Draw.Txt(g, fCaption2, barCaption, C.A(Color.FromArgb(165, 0, 20, 74), a), box.X + 13, capY + 1);
                    Draw.Txt(g, fCaption2, barCaption, C.A(Color.FromArgb(238, 246, 255), a), box.X + 12, capY);
                    // iconic glowing horizontal light streak under the top navy bar
                    float splitX = box.X + box.Width * 0.42f;
                    var glL = new RectangleF(box.X, box.Y + hdrH - 1, splitX - box.X, 2);
                    var glR = new RectangleF(splitX, box.Y + hdrH - 1, box.Right - splitX, 2);
                    using (var b = Gfx.Lin(glL, C.A(Color.FromArgb(0, 175, 215, 255), a), C.A(Color.FromArgb(235, 218, 240, 255), a), LinearGradientMode.Horizontal)) g.FillRectangle(b, glL);
                    using (var b = Gfx.Lin(glR, C.A(Color.FromArgb(235, 218, 240, 255), a), C.A(Color.FromArgb(0, 175, 215, 255), a), LinearGradientMode.Horizontal)) g.FillRectangle(b, glR);
                    // deep XP navy bottom bar
                    var footR = new RectangleF(box.X, box.Bottom - footH, box.Width, footH);
                    using (var b = Gfx.Lin(new RectangleF(footR.X, footR.Y - 1, footR.Width, footR.Height + 2), C.A(Color.FromArgb(0, 48, 152), a), C.A(Color.FromArgb(0, 32, 114), a), LinearGradientMode.Vertical)) g.FillRectangle(b, footR);
                    using (var b = new SolidBrush(C.A(Color.FromArgb(115, 175, 215, 255), a))) g.FillRectangle(b, box.X, box.Bottom - footH, box.Width, 1);
                    g.Restore(st);
                    // crisp Luna outer frame
                    using (var pen = new Pen(C.A(Color.FromArgb(0, 44, 146), a), 2f)) g.DrawPath(pen, path);
                }
                var titleR = new RectangleF(box.X, box.Y + 38, box.Width, 40);
                Draw.Center(g, fDetailTitle, title, C.A(Color.FromArgb(165, 0, 26, 92), a), new RectangleF(titleR.X + 1.5f, titleR.Y + 1.5f, titleR.Width, titleR.Height));
                Draw.Center(g, fDetailTitle, title, C.A(Color.White, a), titleR);
                var subCol = C.A(Color.FromArgb(228, 240, 255), a);
                if (asking) using (var sf = new StringFormat { Alignment = StringAlignment.Center }) using (var tb2 = new SolidBrush(subCol)) g.DrawString(askText, fChipDesc.F, tb2, new RectangleF(box.X + 28, box.Y + 80, box.Width - 56, box.Bottom - 80 - (box.Y + 80)), sf);
                else Draw.Center(g, fChipDesc, "He gets back in the box until next time.", subCol, new RectangleF(box.X, box.Y + 80, box.Width, 22));
                for (int i = 0; i < labels.Length; i++)
                {
                    string mark = i == 0 ? "B" : labels.Length == 3 ? null : "A";
                    var br = QuitBtn(i); br.Y += (1 - Draw.EaseBack(a)) * 24;
                    bool hov = i == quitOver;
                    bool isLeave = i == labels.Length - 1;
                    // glossy XP Start green (stay), glossy XP Turn-Off red-orange (leave), glossy XP blue (middle 3-button choice)
                    Color cTop = i == 0 ? (hov ? Color.FromArgb(118, 214, 96) : Color.FromArgb(92, 192, 72))
                               : isLeave ? (hov ? Color.FromArgb(250, 126, 90) : Color.FromArgb(236, 102, 66))
                               : (hov ? Color.FromArgb(108, 168, 255) : Color.FromArgb(78, 138, 238));
                    Color cBot = i == 0 ? (hov ? Color.FromArgb(56, 156, 42) : Color.FromArgb(42, 134, 30))
                               : isLeave ? (hov ? Color.FromArgb(216, 62, 34) : Color.FromArgb(192, 46, 22))
                               : (hov ? Color.FromArgb(34, 98, 222) : Color.FromArgb(22, 78, 192));
                    Color txtSh = i == 0 ? Color.FromArgb(145, 16, 68, 10) : isLeave ? Color.FromArgb(145, 92, 16, 8) : Color.FromArgb(145, 10, 36, 102);
                    using (var sp = Draw.RR(new RectangleF(br.X, br.Y + 2, br.Width, br.Height), 7))
                    using (var sb = new SolidBrush(Color.FromArgb((int)(85 * a), 0, 18, 64))) g.FillPath(sb, sp);
                    using (var path = Draw.RR(br, 7))
                    {
                        using (var b = Gfx.Lin(new RectangleF(br.X, br.Y - 1, br.Width, br.Height + 2), C.A(cTop, a), C.A(cBot, a), LinearGradientMode.Vertical)) g.FillPath(b, path);
                        // glossy upper-half shine
                        var shine = new RectangleF(br.X + 2, br.Y + 1.5f, br.Width - 4, br.Height * 0.46f);
                        using (var shp = Draw.RR(shine, 5))
                        using (var shb = Gfx.Lin(shine, C.A(Color.FromArgb(hov ? 135 : 110, 255, 255, 255), a), C.A(Color.FromArgb(12, 255, 255, 255), a), LinearGradientMode.Vertical)) g.FillPath(shb, shp);
                        using (var pen = new Pen(C.A(hov ? Color.FromArgb(235, 255, 255, 255) : Color.FromArgb(175, 235, 245, 255), a), hov ? 1.8f : 1.3f)) g.DrawPath(pen, path);
                    }
                    var ink = C.A(Color.White, a);
                    if (padNav && mark != null)
                    {
                        float lw = Draw.W(g, fChip, labels[i]), tot = 20 + 8 + lw, x0 = br.X + (br.Width - tot) / 2, ty = br.Y + (br.Height - fChip.LineH) / 2;
                        DrawPadMark(g, mark, new RectangleF(x0, br.Y + br.Height / 2 - 10, 20, 20), a);
                        Draw.Txt(g, fChip, labels[i], C.A(txtSh, a), x0 + 29, ty + 1);
                        Draw.Txt(g, fChip, labels[i], ink, x0 + 28, ty);
                    }
                    else
                    {
                        Draw.Center(g, fChip, labels[i], C.A(txtSh, a), new RectangleF(br.X + 1, br.Y + 1, br.Width, br.Height));
                        Draw.Center(g, fChip, labels[i], ink, br);
                    }
                }
            }
            else if (C.IsBinge && BingeStyle.NetflixModal)
            {
                // BINGE #7: Netflix "Are you still watching?" modal — neutral #181818 surface, subtle 1px white/14 rim,
                // crisp white 4px-rounded primary CTA (dark text) + translucent gray secondary button
                const float rad = 6f;
                using (var sp = Draw.RR(new RectangleF(box.X + 2, box.Y + 8, box.Width, box.Height), rad))
                using (var sb = new SolidBrush(Color.FromArgb((int)(145 * a), 0, 0, 0))) g.FillPath(sb, sp);
                using (var path = Draw.RR(box, rad))
                {
                    using (var b = new SolidBrush(C.A(Color.FromArgb(24, 24, 24), a))) g.FillPath(b, path);
                    using (var pen = new Pen(C.A(Color.FromArgb(36, 255, 255, 255), a), 1f)) g.DrawPath(pen, path);
                }
                var titleR = new RectangleF(box.X, box.Y + 24, box.Width, 40);
                Draw.Center(g, fDetailTitle, title, C.A(Color.White, a), titleR);
                var subCol = C.A(Color.FromArgb(179, 179, 179), a);
                if (asking) using (var sf = new StringFormat { Alignment = StringAlignment.Center }) using (var tb2 = new SolidBrush(subCol)) g.DrawString(askText, fChipDesc.F, tb2, new RectangleF(box.X + 28, box.Y + 66, box.Width - 56, box.Bottom - 80 - (box.Y + 66)), sf);
                else Draw.Center(g, fChipDesc, "He gets back in the box until next time.", subCol, new RectangleF(box.X, box.Y + 66, box.Width, 22));
                for (int i = 0; i < labels.Length; i++)
                {
                    string mark = i == 0 ? "B" : labels.Length == 3 ? null : "A";
                    var br = QuitBtn(i); br.Y += (1 - Draw.EaseBack(a)) * 24;
                    bool hov = i == quitOver;
                    var fill = i == 0
                        ? (hov ? Color.FromArgb(217, 217, 217) : Color.White)
                        : Color.FromArgb(hov ? 215 : 180, 109, 109, 110);
                    using (var path = Draw.RR(br, 4f))
                    using (var b = new SolidBrush(C.A(fill, a))) g.FillPath(b, path);
                    var ink = C.A(i == 0 ? Color.FromArgb(20, 20, 20) : Color.White, a);
                    if (padNav && mark != null)
                    {
                        float lw = Draw.W(g, fChip, labels[i]), tot = 20 + 8 + lw, x0 = br.X + (br.Width - tot) / 2;
                        DrawPadMark(g, mark, new RectangleF(x0, br.Y + br.Height / 2 - 10, 20, 20), a);
                        Draw.Txt(g, fChip, labels[i], ink, x0 + 28, br.Y + (br.Height - fChip.LineH) / 2);
                    }
                    else Draw.Center(g, fChip, labels[i], ink, br);
                }
            }
            else
            {
                using (var path = Draw.RR(box, 22))
                {
                    using (var b = CardBrush(path, a)) g.FillPath(b, path);
                    using (var pen = new Pen(C.A(C.Yellow, a), 2.5f)) g.DrawPath(pen, path);
                }
                var titleR = new RectangleF(box.X, box.Y + 24, box.Width, 40);
                if (!C.Cur.PlainTitle && !C.Cur.NoShadow) Draw.Center(g, fDetailTitle, title, C.A(C.Pink, a), new RectangleF(titleR.X + 3, titleR.Y + 3, titleR.Width, titleR.Height));
                Draw.Center(g, fDetailTitle, title, C.A(Color.White, a), titleR);
                if (asking) using (var sf = new StringFormat { Alignment = StringAlignment.Center }) using (var tb2 = new SolidBrush(C.A(C.Muted, a))) g.DrawString(askText, fChipDesc.F, tb2, new RectangleF(box.X + 28, box.Y + 66, box.Width - 56, box.Bottom - 80 - (box.Y + 66)), sf);
                else Draw.Center(g, fChipDesc, "He gets back in the box until next time.", C.A(C.Muted, a), new RectangleF(box.X, box.Y + 66, box.Width, 22));
                for (int i = 0; i < labels.Length; i++)
                {
                    string mark = i == 0 ? "B" : labels.Length == 3 ? null : "A"; // B stays, A leaves (with three, only B is marked)
                    var br = QuitBtn(i); br.Y += (1 - Draw.EaseBack(a)) * 24;
                    bool f = false, hov = i == quitOver;
                    var fill = i == 0 ? C.Yellow : C.T(Color.FromArgb(62, 54, 92));
                    if (hov && i > 0) fill = C.T(Color.FromArgb(82, 72, 120));
                    using (var path = Draw.RR(br, br.Height / 2))
                    {
                        using (var b = new SolidBrush(C.A(fill, a))) g.FillPath(b, path);
                        if (f && !padConnected || f && padNav) { float pulse = 0.65f + 0.35f * (float)Math.Sin(now / 1000.0 * 6); using (var fp = Draw.Hug(br, br.Height / 2, 2.5f)) using (var pen = new Pen(C.A(Cream, a * pulse), 2.5f)) g.DrawPath(pen, fp); }
                    }
                    var ink = C.A(i == 0 ? C.Ink : C.Text, a);
                    if (padNav && mark != null)
                    {
                        float lw = Draw.W(g, fChip, labels[i]), tot = 20 + 8 + lw, x0 = br.X + (br.Width - tot) / 2;
                        DrawPadMark(g, mark, new RectangleF(x0, br.Y + br.Height / 2 - 10, 20, 20), a);
                        Draw.Txt(g, fChip, labels[i], ink, x0 + 28, br.Y + (br.Height - fChip.LineH) / 2);
                    }
                    else Draw.Center(g, fChip, labels[i], ink, br);
                }
            }
            if (quitLeaving && now - quitLeaveAt > 430 && !closing) Leave(true);
            FullFor(100); // keep him and the focus ring moving
        }

        // timing of each part of a frame, written to startup.log when JBPL_PROFILE=1 (for tuning)
        static readonly bool profOn = (Environment.GetEnvironmentVariable("JBPL_PROFILE") ?? "").Trim() == "1"; // trimmed: "set X=1 && app" in cmd leaves a space
        double profTick, profUpdate, profPaint; int profFrames, profPaints;
        readonly double[] profSum = new double[5]; int profN; readonly Stopwatch profSw = new Stopwatch(); double profLast;
        void Prof(int part)
        {
            if (!profOn) return;
            double now = profSw.Elapsed.TotalMilliseconds;
            if (part == 0) { profSum[4] += now - profLast; }
            else profSum[part] += now - profLast;
            profLast = now;
            if (part == 3 && ++profN >= 120)
            {
                Paths.Trace(string.Format("frame ms: backdrop {0:0.0}  grid {1:0.0}  toolbar {2:0.0}  rest+header {3:0.0}  (scale {4:0.00}{5})",
                    profSum[4] / profN, profSum[1] / profN, profSum[2] / profN, profSum[3] / profN, scale, fullscreen ? ", full screen" : ""));
                // the whole frame: the step (animations, input), the drawing call itself, and the drawing plus copying to the screen
                if (profFrames > 0) Paths.Trace(string.Format("  whole frame ms: step {0:0.0}  paint {1:0.0}  paint+copy to screen {2:0.0}  frames {3}",
                    profTick / profFrames, profPaints > 0 ? profPaint / profPaints : 0, profUpdate / profFrames, profFrames));
                profTick = profUpdate = profPaint = 0; profFrames = profPaints = 0;
                Array.Clear(profSum, 0, 5); profN = 0;
            }
        }

        Bitmap bgSharp, bgBlur;

        // one still picture of the launcher, plus a blurred and dimmed copy for behind the Settings panel
        void TakeSnapshot()
        {
            DropSnapshot();
            int w = Math.Max(1, ClientSize.Width), h = Math.Max(1, ClientSize.Height);
            bgSharp = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
            using (var g = Gfx.Open(bgSharp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = TextRenderingHint.AntiAlias;
                g.InterpolationMode = InterpolationMode.HighQualityBilinear;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                ApplyView(g);
                RenderScene(g);
            }
            // (Settings sits on this still picture with a dark layer over it)
        }

        public static void BlurSmall(Bitmap b) { BoxBlur(b, 2); BoxBlur(b, 2); BoxBlur(b, 2); }

        // simple separable box blur on a small 32-bit image
        static void BoxBlur(Bitmap bmp, int r)
        {
            var rect = new Rectangle(0, 0, bmp.Width, bmp.Height);
            var data = bmp.LockBits(rect, ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb);
            try
            {
                int w = bmp.Width, h = bmp.Height, stride = data.Stride;
                var px = new byte[stride * h];
                Marshal.Copy(data.Scan0, px, 0, px.Length);
                var tmp = new byte[px.Length];
                for (int pass = 0; pass < 2; pass++)
                {
                    var src = pass == 0 ? px : tmp; var dst = pass == 0 ? tmp : px;
                    int lines = pass == 0 ? h : w, len = pass == 0 ? w : h;
                    for (int line = 0; line < lines; line++)
                        for (int i = 0; i < len; i++)
                            for (int ch = 0; ch < 4; ch++)
                            {
                                int sum = 0, n = 0;
                                for (int k = -r; k <= r; k++)
                                {
                                    int j = Math.Max(0, Math.Min(len - 1, i + k));
                                    int idx = pass == 0 ? line * stride + j * 4 + ch : j * stride + line * 4 + ch;
                                    sum += src[idx]; n++;
                                }
                                int o = pass == 0 ? line * stride + i * 4 + ch : i * stride + line * 4 + ch;
                                dst[o] = (byte)(sum / n);
                            }
                }
                Marshal.Copy(px, 0, data.Scan0, px.Length);
            }
            finally { bmp.UnlockBits(data); Gfx.Touch(bmp); }
        }

        void DropSnapshot()
        {
            if (bgSharp != null) { bgSharp.Dispose(); bgSharp = null; }
            if (bgBlur != null) { bgBlur.Dispose(); bgBlur = null; }
        }

        Bitmap glowPurple, glowPink;
    }
}
