// Settings: Play Stats, Themes, backup, controller use and the General tips.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Windows.Forms;

namespace JackboxPartyLauncher
{
    partial class Launcher
    {
        // ---- Play Stats: what has been played, how much, and what is waiting to be tried (all from this PC's history)
        static RectangleF StatsDataR { get { var M = ModalR; return new RectangleF(M.Right - 24 - 344, M.Bottom - 24 - 116, 344, 116); } }
        // ---- the Themes page: a small picture of the launcher in each theme. A click puts it on and plays a sound in it.
        static string ThemeLabel(C.Theme t) { return t.Name.Substring(0, 1) + t.Name.Substring(1).ToLowerInvariant(); }
        // indexed by Theme.Sound (Sfx.Style). Some instruments are not used by any theme right now (spooky, marimba, brass,
        // pop, chimes); their names stay so the numbers of the others do not shift
        static readonly string[] SoundNames = { "original", "8-bit", "boxy", "soft", "spooky", "bells", "marimba", "brass", "sleigh", "warm", "beeps", "pencil", "pop", "chimes", "cinema" }; // the theme's own sounds
        // ---- the Themes page: a showroom. One theme at a time on a big stage, a small picture of the launcher as it
        // looks in that theme (its lettering, its header, your covers, its own PLAY button), with the themes before and
        // after it peeking in at the sides. The arrows, the mouse wheel, the arrow keys or a controller flip through
        // them; the strip of swatches under it holds all of them, so any one is a click away. Each theme sounds its own
        // instrument as it comes up, and PUT IT ON (or a click on the picture) puts it on. What is on the stage only
        // changes when you flip or pick, never on its own when the mouse moves
        const float MiniW = 520, MiniH = 300; // the picture is drawn as half the launcher, then shown a little bigger (StageW)
        const float StageW = 470, StageH = StageW * MiniH / MiniW;
        static RectangleF ThemeArea { get { return new RectangleF(ModalR.X + 30, ModalR.Y + 96, ModalR.Width - 60, ModalR.Height - 96 - 22); } }
        // top to bottom, everything lined up with the stage's edges: the stage; 20 below it its name with the button
        // at the right; its line; then the strip of swatches as wide as the stage, with the name of the one pointed at
        // under it. The spaces are even, and the whole block sits between the page title and the bottom of the card
        static RectangleF ThemeStageR { get { var ar = ThemeArea; return new RectangleF(ar.X + (ar.Width - StageW) / 2, ModalR.Y + 92, StageW, StageH); } }
        static RectangleF ThemeCardR(int i) // a swatch in the strip (keeps the "th:" name for clicks, focus and the tour)
        {
            // bigger than the stage is wide: the strip uses the width of the card, centered under the stage
            var st = ThemeStageR; int n = C.Themes.Length; const float gap = 8;
            float w = Math.Min(54, (ModalR.Width - 80 - (n - 1) * gap) / n), tot = n * w + (n - 1) * gap;
            return new RectangleF(st.X + (st.Width - tot) / 2 + i * (w + gap), st.Bottom + 120, w, 40);
        }
        // what a click on a swatch reaches: the swatch and half the gap on each side (and the name under it), so
        // moving along the strip never passes over nothing (which made the name under it blink)
        static RectangleF ThemeSwatchHitR(int i) { var r = ThemeCardR(i); return new RectangleF(r.X - 4, r.Y - 6, r.Width + 8, r.Height + 30); }
        // the faded cards at the sides are the way back and forward: the whole side is the button, with a round
        // arrow in its middle
        static RectangleF ThemePrevR { get { var st = ThemeStageR; return new RectangleF(ModalR.X + 1, st.Y, st.X - 14 - (ModalR.X + 1), st.Height); } }
        static RectangleF ThemeNextR { get { var st = ThemeStageR; float x = st.Right + 14; return new RectangleF(x, st.Y, ModalR.Right - 1 - x, st.Height); } }
        // the name, its line and the button line up with the stage's edges
        static RectangleF ThemeInfoR { get { var st = ThemeStageR; return new RectangleF(st.X, st.Bottom + 18, st.Width, 40); } }
        RectangleF ThemePutR { get { var ir = ThemeInfoR; float w = Draw.W(null, fBadge, "PUT IT ON") + 40; return new RectangleF(ir.Right - w, ir.Y + 4, w, 32); } }

        // which theme is on the stage. themeAt counts on past the last theme (it wraps), so flipping from the last to
        // the first keeps going the same way; themeCar is where the stage is drawn, sliding toward themeAt
        int themeAt, themeWheel; float themeCar; bool themesWasOn; double themeBurstAt = -1e9;
        static int ThemeMod(int i) { int n = C.Themes.Length; return ((i % n) + n) % n; }
        int ThemeNearest(int i) { int n = C.Themes.Length, d = ThemeMod(i - themeAt); if (d > n / 2) d -= n; return themeAt + d; }
        int ThemeShown()
        {
            int ti; // a controller on a swatch: that one
            if (padNav && setFocus != null && setFocus.StartsWith("th:") && int.TryParse(setFocus.Substring(3), out ti) && ti >= 0 && ti < C.Themes.Length) return ti;
            return ThemeMod(themeAt);
        }
        // a theme's sound, played on its own instrument (the one in use stays the launcher's)
        void ThemeSound(C.Theme t, string name) { int keep = Sfx.Style; Sfx.Style = t.Sound; try { Sfx.Play(name); } finally { Sfx.Style = keep; } }
        void FlipTheme(int dir) { themeAt += dir; ThemeSound(C.Themes[ThemeMod(themeAt)], "tick"); settingsDirty = true; }
        void ShowTheme(int i) { int to = ThemeNearest(i); if (to == themeAt) return; themeAt = to; ThemeSound(C.Themes[i], "tick"); settingsDirty = true; }
        void PutOnTheme(int t)
        {
            if (t != prefs.Theme || C.Cur != C.Themes[t]) { prefs.Theme = t; prefs.ThemeName = C.Themes[t].Name; prefs.Save(); ApplyTheme(); }
            var nt = C.Themes[t]; // ApplyTheme waits until Settings is drawn again, so C.Cur may still be the old one here
            Sfx.Style = nt.Sound; Sfx.Play("favon");
            themeBurstAt = clock.Elapsed.TotalMilliseconds; // a burst of its confetti, snow or bubbles on the stage
            Msg(ThemeLabel(nt) + (t == 0 ? ", the original look and sounds." : " is on, with its own sounds."), true);
        }
        // the stage keeps drawing while the theme there has bits floating (on the graphics card only: on the processor
        // a redraw of all of Settings every frame costs too much) and for the burst after a theme goes on
        bool ThemeBitsLive
        {
            get
            {
                if (prefs.LessMotion) return false;
                var t = C.Themes[ThemeShown()];
                return clock.Elapsed.TotalMilliseconds - themeBurstAt < 1500 || (!lite && card != null && !t.Calm);
            }
        }
        // the stage's movement, once a frame (see the settings part of the frame update); true: keep drawing
        bool UpdateThemeStage(float dt)
        {
            bool on = settingsOpen && settingsTab == 4;
            if (on && !themesWasOn)
            {
                // opened on the theme in use
                themeAt = Math.Max(0, Array.IndexOf(C.Themes, C.Cur)); themeCar = themeAt; themeWheel = 0;
            }
            themesWasOn = on;
            if (!on) return false;
            int fi = ThemeShown();
            if (fi != ThemeMod(themeAt)) themeAt = ThemeNearest(fi); // a controller moved along the swatches
            bool moving = false;
            if (Math.Abs(themeCar - themeAt) > 0.0008f) { themeCar += (themeAt - themeCar) * (prefs.LessMotion ? 1f : Rate(dt, 7.5f)); moving = true; }
            else themeCar = themeAt;
            // the pictures not made yet are made one a frame; then the rest of the themes, ahead of flipping to them
            if (!themePicsPending && !moving && themePicFresh.Count < C.Themes.Length && themePicSize.Width > 0) { themePicsPending = true; }
            return moving || ThemeBitsLive || themePicsPending;
        }

        // each theme's lettering, made once: 0 its name under the stage, 1 the title in the picture, 2 the small labels
        // in the picture, 3 the word PLAY (drawn at half size with the button)
        readonly Dictionary<string, TF> themeFonts = new Dictionary<string, TF>();
        TF ThemeFont(C.Theme t, int role)
        {
            string key = t.Name + "|" + role; TF tf;
            if (themeFonts.TryGetValue(key, out tf)) return tf;
            FontFamily hf = null, tfam = null;
            if (t.HeadFont != null) foreach (var n in t.HeadFont.Split('|')) { hf = Fam(n); if (hf != null) break; }
            if (t.TitleFont != null && t.TitleFont != "Supria") foreach (var n in t.TitleFont.Split('|')) { tfam = Fam(n); if (tfam != null) break; }
            TF.PreferBold = t.HeadBold;
            try
            {
                if (role == 1)
                {
                    if (t.TitleFont == "Supria" || (hf == null && tfam == null)) tf = new TF(famBlack, "Segoe UI", 15, FontStyle.Bold) { LineH = 15 * 1.25f };
                    else if (tfam != null) tf = Head(tfam, 15, 1, 1);
                    else tf = Head(hf, 15, 1, WidthK(hf));
                }
                else
                {
                    float px = role == 0 ? 34 : role == 2 ? 6.5f : 28;
                    if (hf == null) tf = new TF(role == 2 ? famHeavy : famBlack, "Segoe UI", px, FontStyle.Bold) { LineH = px * 1.25f };
                    else tf = Head(hf, px, 1, role == 2 ? Math.Max(WidthK(hf), 0.7f) : WidthK(hf));
                }
            }
            finally { TF.PreferBold = false; }
            themeFonts[key] = tf;
            return tf;
        }

        // theme preview pictures are built ahead of time, one at a time (during the splash and in calm idle moments,
        // see PrewarmThemesTick), and kept across Settings opening and closing so the Themes page never waits on them.
        // They are only freed by TrimMemory (while a game runs or the launcher is minimized) and made again afterwards.
        void FreeThemePics()
        {
            foreach (var b in themePics.Values) b.Dispose(); themePics.Clear(); themePicFresh.Clear();
            foreach (var b in swatchPics.Values) b.Dispose(); swatchPics.Clear();
            if (themeFadeL != null) { themeFadeL.Dispose(); themeFadeL = null; }
            if (themeFadeR != null) { themeFadeR.Dispose(); themeFadeR = null; }
            themeFadeKey = null;
        }
        Bitmap themeFadeL, themeFadeR; string themeFadeKey;
        void EnsureThemeFades(RectangleF M, RectangleF st, float fl)
        {
            int fw = Math.Max(4, (int)Math.Ceiling(fl)), fh = Math.Max(4, (int)Math.Ceiling(st.Height + 16));
            string key = C.Cur.Name + "|" + fw + "|" + fh + "|" + (int)Math.Round(M.Y) + "|" + (int)Math.Round(M.Height) + "|" + (int)Math.Round(st.Y);
            if (themeFadeL != null && themeFadeR != null && themeFadeKey == key) return;
            if (themeFadeL != null) themeFadeL.Dispose();
            if (themeFadeR != null) themeFadeR.Dispose();
            themeFadeKey = key;
            Color baseC = C.T(Color.FromArgb(28, 21, 52));
            themeFadeL = new Bitmap(fw, fh, PixelFormat.Format32bppPArgb);
            themeFadeR = new Bitmap(fw, fh, PixelFormat.Format32bppPArgb);
            using (var gl = Graphics.FromImage(themeFadeL))
            using (var gr = Graphics.FromImage(themeFadeR))
            {
                gl.Clear(Color.Transparent); gr.Clear(Color.Transparent);
                for (int y = 0; y < fh; y += 2)
                {
                    float ym = (st.Y - 8) + y + 1;
                    float pa = 0.07f * Draw.Clamp01(1 - (ym - M.Y) / (M.Height * 0.55f));
                    float pk = 0.02f * Draw.Clamp01((ym - (M.Bottom - M.Height * 0.4f)) / (M.Height * 0.4f));
                    var bc = C.Lerp(C.Lerp(baseC, C.Purple, pa), C.Pink, pk);
                    using (var b = new LinearGradientBrush(new RectangleF(-1, y, fw + 2, 2), Color.FromArgb(255, bc), Color.FromArgb(0, bc), LinearGradientMode.Horizontal)) gl.FillRectangle(b, 0, y, fw, 2);
                    using (var b = new LinearGradientBrush(new RectangleF(-1, y, fw + 2, 2), Color.FromArgb(0, bc), Color.FromArgb(255, bc), LinearGradientMode.Horizontal)) gr.FillRectangle(b, 0, y, fw, 2);
                }
            }
        }
        // each theme's picture, made once at the size it is shown (pixels) and kept until the size or the packs change
        readonly Dictionary<C.Theme, Bitmap> themePics = new Dictionary<C.Theme, Bitmap>(); Size themePicSize;
        static readonly ImageAttributes themePicAttr = new ImageAttributes();
        // Out of date pictures (another size, new covers) are not thrown away at once: each keeps being shown, stretched,
        // until its new one is made (one a frame, see below). Throwing them all away made the side cards blink empty
        // for a few frames, for example when a theme was put on (that redraws everything at the window's size)
        readonly HashSet<C.Theme> themePicFresh = new HashSet<C.Theme>();
        void DropThemePics() { themePicFresh.Clear(); foreach (var b in swatchPics.Values) b.Dispose(); swatchPics.Clear(); }
        // at most one picture is made per frame (each takes a moment at full screen sizes): the stage's own first, the
        // neighbors and the rest on the following frames, so opening the page or flipping never stalls the animations
        int themePicBudget; bool themePicsPending;
        double nextThemePrewarmAt;
        Size ThemePicTargetSize()
        {
            float ps = Math.Min(scale, 1.35f); // crisp on stage while keeping render time & RAM 3-4x lower at high-DPI/fullscreen
            return new Size(Math.Max(1, (int)Math.Round(StageW * ps)), Math.Max(1, (int)Math.Round(StageH * ps)));
        }
        Size SwatchTargetSize(RectangleF r)
        {
            float ps = Math.Min(scale, 1.5f);
            return new Size(Math.Max(1, (int)Math.Round(r.Width * ps)), Math.Max(1, (int)Math.Round(r.Height * ps)));
        }
        // Pre-builds swatches, side-fade textures, theme fonts, and preview cards ahead of time (1 small unit per call)
        // during the splash screen and calm idle moments so opening Settings > Themes is instant on the very first visit.
        bool PrewarmThemesStep(bool duringSplash)
        {
            if (IsDisposed || layerSave != null || packs == null) return false;
            var px = ThemePicTargetSize();
            var sr = ThemeCardR(0);
            var spx = SwatchTargetSize(sr);
            string fadePrefix = C.Cur.Name + "|";
            bool fadesReady = themeFadeL != null && themeFadeR != null && themeFadeKey != null && themeFadeKey.StartsWith(fadePrefix);
            if (themePicSize == px && themePicFresh.Count >= C.Themes.Length && swatchSize == spx && swatchPics.Count >= C.Themes.Length && fadesReady)
                return false;
            // 1) tiny swatches first (very fast, eliminates the 13-swatch frame-1 burst)
            if (swatchSize != spx || swatchPics.Count < C.Themes.Length)
            {
                int batch = duringSplash ? 4 : 2, built = 0;
                for (int i = 0; i < C.Themes.Length && built < batch; i++)
                {
                    var t = C.Themes[i];
                    if (swatchSize == spx && swatchPics.ContainsKey(t)) continue;
                    SwatchPicture(t, sr);
                    built++;
                }
                return true;
            }
            // 2) cached side-fade textures for the current theme
            if (!fadesReady)
            {
                var M = ModalR; var st = ThemeStageR; float fl = st.X - 20 - (M.X + 1);
                EnsureThemeFades(M, st, fl);
                return true;
            }
            // 3) one theme preview + its title font in center-out order from the active theme (active, +1, -1, +2, -2...)
            int cur = Math.Max(0, Array.IndexOf(C.Themes, C.Cur)), n = C.Themes.Length;
            for (int d = 0; d < n; d++)
            {
                int idx = d == 0 ? cur : ThemeMod(cur + ((d & 1) == 1 ? (d + 1) / 2 : -(d / 2)));
                var t = C.Themes[idx];
                if (themePicSize == px && themePicFresh.Contains(t)) continue;
                themePicBudget = 1;
                ThemePicture(t);
                ThemeFont(t, 0);
                return true;
            }
            return false;
        }
        void PrewarmThemesTick(double now, bool calm)
        {
            if (!calm || closing || launching || inSizeMove || WindowState == FormWindowState.Minimized || (settingsOpen && settingsTab == 4)) return;
            if (now < nextThemePrewarmAt) return;
            if (PrewarmThemesStep(false))
                nextThemePrewarmAt = now + (settingsOpen ? 55 : 110); // brisker while already inside Settings (General/Library/Stats), gentle on main screen
            else
                nextThemePrewarmAt = now + 500; // all cached: check rarely in case scale/theme changed
        }
        Bitmap ThemePicture(C.Theme t)
        {
            float ps = Math.Min(scale, 1.35f); // crisp on stage while keeping render time & RAM 3-4x lower at high-DPI/fullscreen
            var px = new Size(Math.Max(1, (int)Math.Round(StageW * ps)), Math.Max(1, (int)Math.Round(StageH * ps)));
            if (px != themePicSize) { themePicFresh.Clear(); themePicSize = px; }
            Bitmap old;
            bool have = themePics.TryGetValue(t, out old);
            if (have && themePicFresh.Contains(t) && old.Size == px) return old;
            if (themePicBudget <= 0) { themePicsPending = true; return have ? old : null; } // the old one meanwhile
            themePicBudget--;
            var bmp = new Bitmap(px.Width, px.Height, PixelFormat.Format32bppPArgb);
            int keep = Math.Max(0, Array.IndexOf(C.Themes, C.Cur));
            var by = bulbYellow; var bc = bulbCream; // the PLAY bulbs are made in the colors of the theme in use: the picture draws its own
            using (var raw = Gfx.Open(bmp))
            {
                raw.SmoothingMode = SmoothingMode.AntiAlias; raw.PixelOffsetMode = PixelOffsetMode.HighQuality;
                raw.InterpolationMode = InterpolationMode.HighQualityBilinear; raw.TextRenderingHint = TextRenderingHint.AntiAlias;
                float rad = 12 * ps; // rounded corners, cut into the picture itself
                using (var path = new GraphicsPath())
                {
                    path.AddArc(0, 0, rad * 2, rad * 2, 180, 90); path.AddArc(px.Width - rad * 2, 0, rad * 2, rad * 2, 270, 90);
                    path.AddArc(px.Width - rad * 2, px.Height - rad * 2, rad * 2, rad * 2, 0, 90); path.AddArc(0, px.Height - rad * 2, rad * 2, rad * 2, 90, 90);
                    path.CloseFigure(); raw.SetClip(path);
                }
                raw.ScaleTransform(px.Width / MiniW, px.Height / MiniH);
                Gfx gr = raw;
                // drawn in the theme itself: every color, corner and tint is that theme's for the moment
                try { bulbYellow = bulbCream = null; C.Apply(Array.IndexOf(C.Themes, t)); DrawThemeMini(gr, t); }
                catch (Exception ex) { Paths.Log(ex, "theme picture"); }
                finally { C.Apply(keep); bulbYellow = by; bulbCream = bc; }
            }
            themePics[t] = bmp; themePicFresh.Add(t);
            if (have) old.Dispose();
            return bmp;
        }
        // text at any size in the picture (drawn as shapes, so it stays sharp at any zoom)
        static void MiniTxt(Gfx g, TF tf, string s, Color c, float x, float y, float k)
        {
            var st = g.Save(); g.TranslateTransform(x, y); g.ScaleTransform(k, k);
            Draw.TxtVector(g, tf, s, c, 0, 0);
            g.Restore(st);
        }
        static void MiniCover(Gfx g, Bitmap cv, RectangleF r, float rad)
        {
            // the middle of the cover, filled into the rounded shape (a picture brush, not a clip: the drawing library
            // on some systems misplaces a clipped picture under a scaled view)
            float sa = (float)cv.Width / cv.Height, da = r.Width / r.Height;
            var sr = sa > da ? new RectangleF((cv.Width - cv.Height * da) / 2, 0, cv.Height * da, cv.Height) : new RectangleF(0, (cv.Height - cv.Width / da) / 2, cv.Width, cv.Width / da);
            using (var tb = new TextureBrush(cv, WrapMode.Clamp, sr))
            using (var p = Draw.RR(r, rad))
            {
                tb.TranslateTransform(r.X, r.Y); tb.ScaleTransform(r.Width / sr.Width, r.Height / sr.Height);
                g.FillPath(tb, p);
            }
        }
        // the little launcher, in the theme C.Apply has put on: header and title, its decoration, its backdrop, the
        // toolbar, two rows of your covers, and a picked pack with the theme's PLAY button. Half the real size
        void DrawThemeMini(Gfx g, C.Theme t)
        {
            const float W2 = MiniW, H2 = MiniH, HH = 48;
            Color white = t.Mono ? C.T(Color.White) : Color.White;
            Color stage = C.T(Color.FromArgb(23, 12, 46)), stageTop = C.T(Color.FromArgb(59, 26, 122));
            var covers = packs == null ? new List<Pack>() : packs.Where(p => p.Cover != null).OrderBy(p => p.Installed ? 0 : 1).Take(8).ToList();
            // the picked pack: Party Pack 3 when it is there (the third tile), else the second tile's
            int pickAt = covers.FindIndex(p => p.Short == "Party Pack 3");
            if (pickAt < 0) pickAt = covers.Count > 1 ? 1 : 0;
            g.Clear(C.Bg);
            // the page behind: the theme's own backdrop
            var page = new RectangleF(0, HH, W2, H2 - HH);
            switch (t.Backdrop)
            {
                case 12: // a big blurred-looking cover across the top, fading into the dark
                    if (covers.Count > 0)
                    {
                        var hr = new RectangleF(0, 0, W2, H2 * 0.7f);
                        // blurred like the real one: the middle of the cover, small, blurred, then stretched over the top
                        var cv = covers[0].Cover; const int bw = 208; int bh = (int)(bw * hr.Height / hr.Width);
                        float sk = Math.Max((float)bw / cv.Width, (float)bh / cv.Height), sw = bw / sk, sh = bh / sk;
                        using (var soft = new Bitmap(bw, bh, PixelFormat.Format32bppArgb))
                        {
                            using (var sg = Graphics.FromImage(soft)) { sg.InterpolationMode = InterpolationMode.HighQualityBilinear; sg.DrawImage(cv, new Rectangle(0, 0, bw, bh), new RectangleF((cv.Width - sw) / 2, (cv.Height - sh) / 2, sw, sh), GraphicsUnit.Pixel); }
                            BoxBlur(soft, 4, 3);
                            using (var ia = new ImageAttributes())
                            {
                                Gfx.SetAlpha(ia, 0.4f);
                                g.DrawImage(soft, new[] { new PointF(0, 0), new PointF(hr.Right, 0), new PointF(0, hr.Bottom) }, new RectangleF(0, 0, bw, bh), GraphicsUnit.Pixel, ia);
                            }
                        }
                        var fade = new RectangleF(0, hr.Bottom * 0.3f, W2, hr.Bottom * 0.7f + 1);
                        using (var b = Gfx.Lin(fade, Color.FromArgb(0, C.Bg), C.Bg, LinearGradientMode.Vertical)) g.FillRectangle(b, fade);
                        var side = new RectangleF(0, 0, W2 * 0.45f, hr.Bottom);
                        using (var b = Gfx.Lin(side, Color.FromArgb(170, C.Bg), Color.FromArgb(0, C.Bg), LinearGradientMode.Horizontal)) g.FillRectangle(b, side);
                    }
                    break;
                case 5: // ruled paper with a margin line
                    using (var b = new SolidBrush(C.A(C.Teal, 0.16f))) for (float y = HH + 14; y < H2; y += 15) g.FillRectangle(b, 0, y, W2, 1);
                    using (var b = new SolidBrush(C.A(C.Pink, 0.35f))) g.FillRectangle(b, 14, HH, 1.5f, H2 - HH);
                    break;
                case 10: // dirt blocks
                    using (var bb = new SolidBrush(Color.FromArgb(26, 0, 0, 0)))
                        for (int gy = 0; HH + gy * 20 < H2; gy++) for (int gx = 0; gx * 20 < W2; gx++) if ((gx * 7 + gy * 3) % 3 == 0) g.FillRectangle(bb, gx * 20, HH + gy * 20, 18, 18);
                    break;
                case 11: // a sky
                    using (var b = Gfx.Lin(page, Color.FromArgb(70, 120, 200, 255), Color.FromArgb(0, 120, 200, 255), LinearGradientMode.Vertical)) g.FillRectangle(b, page);
                    break;
                case 8:
                    { var tr0 = new RectangleF(0, HH, W2, (H2 - HH) * 0.7f); using (var b = Gfx.Lin(tr0, C.A(stageTop, 0.5f), C.A(stageTop, 0), LinearGradientMode.Vertical)) g.FillRectangle(b, tr0); }
                    break;
                case 2: case 3: case 9:
                    break;
                default: // the party glows
                    Glow(g, 70, H2 - 20, 190, C.Purple, 0.22f);
                    Glow(g, W2 - 60, HH + 60, 150, C.Pink, 0.12f);
                    break;
            }
            if (t.Decor == 2) using (var b = new SolidBrush(Color.FromArgb(14, 255, 230, 190))) for (float y = HH + 8; y < H2; y += 13) g.FillRectangle(b, 0, y, W2, 5);
            if (t.Backdrop == 3 || t.Backdrop == 9) using (var b = new SolidBrush(Color.FromArgb(40, 0, 0, 0))) for (float y = HH + 2; y < H2; y += 4) g.FillRectangle(b, 0, y, W2, 1.5f);
            // the header
            var hdr = new RectangleF(0, 0, W2, HH);
            bool marq = t.Decor == 0 || t.Decor == 3;
            if (t.Decor == 9) using (var b = Gfx.Lin(new RectangleF(0, 0, W2, HH + 1), t.BarA, t.BarB, t.BarVertical ? LinearGradientMode.Vertical : LinearGradientMode.Horizontal)) g.FillRectangle(b, hdr);
            else if (t.Backdrop == 12) { }
            else using (var b = Gfx.Lin(new RectangleF(0, 0, W2, HH + 1), marq ? stageTop : stage, stage, LinearGradientMode.Vertical)) g.FillRectangle(b, hdr);
            // the title, in the theme's own lettering, fitted to the left half
            {
                var tf = ThemeFont(t, 1); string title = Branding.Title;
                float w = Draw.W(null, tf, title), k = Math.Min(1f, 250f / Math.Max(1f, w));
                // the line over the title and the title, as one block centered in the header with a small gap
                // between them, like the real header (each placed by the top and bottom of its capitals)
                var ci = Draw.CapInk(tf); var of = ThemeFont(t, 2); var oci = Draw.CapInk(of); const float ok = 0.85f;
                float capT = k * (ci.Y - ci.X), capO = ok * (oci.Y - oci.X), gapTO = 3.5f;
                float top = HH / 2 - (capO + gapTO + capT) / 2;
                float y0 = top + capO + gapTO - k * ci.X;
                // the line over the title, spaced out in yellow like the real header
                {
                    string over = Branding.Over;
                    const float sp = 1.6f;
                    float ox = 19, oy = top - ok * oci.X;
                    var overCol = t.Backdrop == 12 && BingeStyle.NeutralAndRedTitle ? Color.FromArgb(212, 212, 212) : C.Yellow;
                    foreach (var ch in over)
                    {
                        if (ch != ' ') MiniTxt(g, of, ch.ToString(), overCol, ox, oy, ok);
                        ox += (ch == ' ' ? 3.2f : Draw.W(null, of, ch.ToString()) * ok) + sp;
                    }
                }
                if (!t.PlainTitle) MiniTxt(g, tf, title, C.A(C.Pink, 0.85f), 19.5f, y0 + 1.5f, k); // the pink drop under the title
                else if (t.Aero) MiniTxt(g, tf, title, Color.FromArgb(145, 0, 32, 110), 19f, y0 + 1f, k); // XP Luna title bar shadow
                else if (t.Backdrop == 12 && BingeStyle.NeutralAndRedTitle) MiniTxt(g, tf, title, Color.FromArgb(165, 0, 0, 0), 19f, y0 + 1.2f, k);
                MiniTxt(g, tf, title, t.Backdrop == 12 && BingeStyle.NeutralAndRedTitle ? t.TitleInk : white, 18, y0, k);
            }
            var lab = ThemeFont(t, 2); var lci = Draw.CapInk(lab);
            Action<RectangleF, string, Color, Color, bool> pill = (r, s, fill, ink, outline) =>
            {
                using (var p = Draw.RR(r, r.Height / 2))
                {
                    using (var b = new SolidBrush(fill)) g.FillPath(b, p);
                    if (outline) using (var pen = new Pen(C.A(C.Soft, 0.25f), 1f)) g.DrawPath(pen, p);
                }
                if (s != null) MiniTxt(g, lab, s, ink, r.X + (r.Width - Draw.W(null, lab, s)) / 2, r.Y + r.Height / 2 - (lci.X + lci.Y) / 2, 1);
            };
            // the search field
            pill(new RectangleF(W2 - 180, 13, 162, 22), null, C.Panel2, C.Muted, true);
            MiniTxt(g, lab, "Search games", C.Muted, W2 - 166, 24 - (lci.X + lci.Y) / 2, 1.1f);
            // the line under the header, its own way
            float ly = HH;
            if (t.Decor == 1 && !(t.Backdrop == 12 && BingeStyle.FloatingHeader)) using (var b = new SolidBrush(t.WhiteAccent ? C.Pink : C.A(C.Yellow, 0.6f))) g.FillRectangle(b, 0, ly - 1, W2, 2);
            else if (t.Decor == 7) using (var b = new SolidBrush(C.A(C.Soft, 0.12f))) g.FillRectangle(b, 0, ly - 0.5f, W2, 1);
            else if (t.Decor == 9) using (var b = new SolidBrush(Color.FromArgb(60, 0, 0, 0))) g.FillRectangle(b, 0, ly, W2, 2);
            else if (t.Decor == 8)
            {
                using (var b = new SolidBrush(Color.FromArgb(112, 78, 48))) g.FillRectangle(b, 0, ly - 2, W2, 8);
                using (var b = new SolidBrush(Color.FromArgb(92, 168, 58))) g.FillRectangle(b, 0, ly - 6, W2, 5);
            }
            else if (t.Decor == 4)
            {
                var pts = new List<PointF>(); for (float x = 0; x <= W2 + 6; x += 4) pts.Add(new PointF(x, ly + (float)Math.Sin(x * 0.12) * 2.5f));
                using (var pen = new Pen(C.A(Color.FromArgb(255, 246, 208), 0.85f), 2f)) g.DrawLines(pen, pts.ToArray());
            }
            else if (t.Decor == 2) using (var b = new SolidBrush(C.A(Color.FromArgb(214, 170, 96), 0.7f))) g.FillRectangle(b, 0, ly - 6, W2, 12);
            else
            {
                // marquee bulbs: a soft glow and a bright core
                var bcols = t.Decor == 3 && t.Bulbs != null ? t.Bulbs : new[] { C.Yellow, Color.FromArgb(255, 246, 208) };
                int k = 0; for (float x = 10; x < W2; x += 18, k++)
                {
                    var bcol = bcols[k % bcols.Length];
                    using (var b = new SolidBrush(C.A(bcol, 0.25f))) g.FillEllipse(b, x - 6, ly - 6, 12, 12);
                    using (var b = new SolidBrush(bcol)) g.FillEllipse(b, x - 3.2f, ly - 3.2f, 6.4f, 6.4f);
                }
            }
            // the toolbar
            {
                float x = 18, y = 62, h = 18;
                foreach (var s in new[] { "ALL GAMES", "PACKS", "FAVORITES" })
                {
                    float w = Draw.W(null, lab, s) + 18; bool sel = s == "ALL GAMES";
                    pill(new RectangleF(x, y, w, h), s, sel ? C.Yellow : C.Panel, sel ? C.Ink : C.Soft, !sel);
                    x += w + 6;
                }
                float sw = Draw.W(null, lab, "SURPRISE ME") + 18;
                pill(new RectangleF(W2 - 18 - sw, y, sw, h), "SURPRISE ME", C.Pink, C.OnPink, false);
            }
            MiniTxt(g, ThemeFont(t, 2), "GOOD FOR TONIGHT", C.Yellow, 18, 90, 1);
            // two rows of covers
            float tw = (W2 - 36 - 3 * 10) / 4, th = tw * 215f / 460f;
            for (int row = 0; row < 2; row++)
                for (int q = 0; q < 4; q++)
                {
                    var tr = new RectangleF(18 + q * (tw + 10), 102 + row * (th + 10), tw, th);
                    using (var p = Draw.RR(new RectangleF(tr.X, tr.Y + 3, tr.Width, tr.Height), 7)) using (var b = new SolidBrush(Color.FromArgb(70, 0, 0, 0))) g.FillPath(b, p);
                    int ci = row * 4 + q;
                    if (covers.Count > 0) MiniCover(g, CoverSmall(covers[ci % covers.Count]), tr, 7);
                    else
                    {
                        using (var p = Draw.RR(tr, 7)) using (var b = new SolidBrush(C.Panel)) g.FillPath(b, p);
                        using (var p = Draw.RR(new RectangleF(tr.X + 8, tr.Y + 8, tw * 0.4f, 6), 3)) using (var b = new SolidBrush(C.Chips[ci % C.Chips.Length])) g.FillPath(b, p);
                    }
                    if (covers.Count > 0 && ci == pickAt) using (var p = Draw.RR(RectangleF.Inflate(tr, 2, 2), 8)) using (var pen = new Pen(C.Yellow, 2f)) g.DrawPath(pen, p); // the picked one
                }
            // a picked pack with the theme's PLAY button
            {
                var bar = new RectangleF(18, 230, W2 - 36, 58);
                using (var p = Draw.RR(bar, 10)) using (var b = new SolidBrush(C.A(C.Panel, 0.96f))) g.FillPath(b, p);
                var pk = covers.Count > 0 ? covers[pickAt] : null;
                float nx = bar.X + 12;
                if (pk != null)
                {
                    var cr = new RectangleF(bar.X + 9, bar.Y + 9, 86, 40);
                    MiniCover(g, CoverSmall(pk), cr, 6);
                    nx = cr.Right + 12;
                    string nm = (pk.Short ?? pk.Name ?? "").ToUpperInvariant();
                    var nf = ThemeFont(t, 2);
                    float nk = Math.Min(1.8f, 170f / Math.Max(1f, Draw.W(null, nf, nm)));
                    MiniTxt(g, nf, nm, white, nx, bar.Y + 13, nk);
                    int gn = pk.Games != null ? pk.Games.Length : 0;
                    MiniTxt(g, nf, gn == 1 ? "1 GAME" : gn + " GAMES", C.Muted, nx, bar.Y + 35, 1.1f);
                }
                // the button itself, drawn at its real size at half scale
                const float bw = 260, bh = 62;
                var st = g.Save();
                g.TranslateTransform(bar.Right - 10 - bw / 2, bar.Y + (bar.Height - bh / 2) / 2); g.ScaleTransform(0.5f, 0.5f);
                var r = new RectangleF(0, 0, bw, bh);
                Color textCol, triCol, discCol; bool disc;
                var face = DrawPlayChrome(g, ref r, t.Play, 0, 1, 0, out textCol, out triCol, out discCol, out disc);
                if (t.Play == 0)
                {
                    // the Party button's marquee bulbs (the real ones are pictures made for the theme in use)
                    int n = (int)((r.Width - 32) / 19) + 1; float gap = (r.Width - 32) / Math.Max(1, n - 1);
                    for (int row = 0; row < 2; row++)
                        for (int i = 0; i < n; i++)
                        {
                            float bx = r.X + 16 + i * gap, by2 = row == 0 ? r.Y + 4.5f : r.Bottom - 4.5f;
                            var col = (i & 1) == 0 ? Color.FromArgb(255, 246, 208) : C.Yellow;
                            using (var b = new SolidBrush(C.A(col, 0.3f))) g.FillEllipse(b, bx - 7, by2 - 7, 14, 14);
                            using (var b = new SolidBrush(col)) g.FillEllipse(b, bx - 3.5f, by2 - 3.5f, 7, 7);
                        }
                }
                float cx = face.X + 10 + 19, cy = face.Y + face.Height / 2;
                DrawPlayIcon(g, t.Play, cx, cy, 0, 1, 0, triCol, discCol, disc);
                var pf = ThemeFont(t, 3); var pci = Draw.CapInk(pf);
                float tx = cx + 19 + 14, py = cy - (pci.X + pci.Y) / 2;
                if (t.Play == 3) Draw.TxtVector(g, pf, "PLAY", Color.FromArgb(63, 63, 63), tx + 2, py + 2);
                Draw.TxtVector(g, pf, "PLAY", textCol, tx, py);
                g.Restore(st);
            }
        }

        // ---- the swatches: each theme's signature in small, so they tell apart at a glance (Party's marquee bulbs,
        // Win XP's blue title bar over green hills, a grass block for Blocks, kraft paper for Cardboard...). Drawn in the
        // theme itself and kept, like the pictures
        readonly Dictionary<C.Theme, Bitmap> swatchPics = new Dictionary<C.Theme, Bitmap>(); Size swatchSize;
        Bitmap SwatchPicture(C.Theme t, RectangleF r)
        {
            var px = SwatchTargetSize(r);
            if (px != swatchSize) { foreach (var b in swatchPics.Values) b.Dispose(); swatchPics.Clear(); swatchSize = px; }
            Bitmap bmp;
            if (swatchPics.TryGetValue(t, out bmp)) return bmp;
            bmp = new Bitmap(px.Width, px.Height, PixelFormat.Format32bppPArgb);
            int keep = Math.Max(0, Array.IndexOf(C.Themes, C.Cur));
            using (var raw = Gfx.Open(bmp))
            {
                raw.SmoothingMode = SmoothingMode.AntiAlias; raw.PixelOffsetMode = PixelOffsetMode.HighQuality;
                float rad = 6 * Math.Min(scale, 1.5f);
                using (var path = new GraphicsPath())
                {
                    path.AddArc(0, 0, rad * 2, rad * 2, 180, 90); path.AddArc(px.Width - rad * 2, 0, rad * 2, rad * 2, 270, 90);
                    path.AddArc(px.Width - rad * 2, px.Height - rad * 2, rad * 2, rad * 2, 0, 90); path.AddArc(0, px.Height - rad * 2, rad * 2, rad * 2, 90, 90);
                    path.CloseFigure(); raw.SetClip(path);
                }
                raw.ScaleTransform(px.Width / r.Width, px.Height / r.Height);
                Gfx gr = raw;
                try { C.Apply(Array.IndexOf(C.Themes, t)); DrawSwatchArt(gr, t, r.Width, r.Height); }
                catch (Exception ex) { Paths.Log(ex, "theme swatch"); }
                finally { C.Apply(keep); }
            }
            swatchPics[t] = bmp;
            return bmp;
        }
        static void DrawSwatchArt(Gfx g, C.Theme t, float w, float h)
        {
            Color stageTop = C.T(Color.FromArgb(59, 26, 122));
            Action<Color, float, float, float, float> rect = (c, x, y, rw, rh) => { using (var b = new SolidBrush(c)) g.FillRectangle(b, x, y, rw, rh); };
            Action<Color, float, float, float> dot = (c, x, y, d) => { using (var b = new SolidBrush(c)) g.FillEllipse(b, x - d / 2, y - d / 2, d, d); };
            Action<Color, Color> vgrad = (c1, c2) => { using (var b = Gfx.Lin(new RectangleF(0, -1, w, h + 2), c1, c2, LinearGradientMode.Vertical)) g.FillRectangle(b, 0, 0, w, h); };
            Action<Color[], float> bulbs = (cols, y) =>
            {
                int k = 0; for (float x = 3; x < w; x += 5, k++) { var c = cols[k % cols.Length]; dot(C.A(c, 0.3f), x, y, 4.2f); dot(c, x, y, 2f); }
            };
            switch (t.Name)
            {
                case "PARTY": case "BLACKOUT":
                    // a marquee: the stage color above a row of bulbs, confetti below
                    vgrad(t.Name == "PARTY" ? stageTop : C.Panel, C.Bg);
                    bulbs(new[] { C.Yellow, Color.FromArgb(255, 246, 208) }, h * 0.38f);
                    rect(C.Pink, w * 0.25f, h * 0.68f, 3, 1.6f); rect(C.Teal, w * 0.55f, h * 0.78f, 3, 1.6f); rect(C.Yellow, w * 0.75f, h * 0.62f, 2.4f, 1.6f);
                    if (t.Name == "BLACKOUT") using (var b = new SolidBrush(Color.FromArgb(110, 0, 0, 0))) g.FillRectangle(b, 0, h * 0.5f, w, h * 0.5f); // the lights mostly off
                    break;
                case "SUNSET":
                    // a sun going down over the horizon
                    vgrad(C.Lerp(C.Pink, C.Yellow, 0.35f), C.Bg);
                    dot(C.Yellow, w / 2, h * 0.78f, 13);
                    rect(C.A(C.Bg, 0.9f), 0, h * 0.78f, w, h);
                    rect(C.A(C.Yellow, 0.5f), w * 0.2f, h * 0.84f, w * 0.6f, 1);
                    break;
                case "MIDNIGHT":
                    // a crescent moon and a few stars
                    vgrad(C.Panel, C.Bg);
                    dot(Color.FromArgb(240, 236, 210), w * 0.68f, h * 0.38f, 9); dot(C.Panel, w * 0.68f + 3, h * 0.38f - 2, 8);
                    foreach (var p in new[] { new PointF(0.18f, 0.3f), new PointF(0.3f, 0.7f), new PointF(0.5f, 0.2f), new PointF(0.85f, 0.75f), new PointF(0.12f, 0.82f) }) dot(Color.White, w * p.X, h * p.Y, 1.3f);
                    break;
                case "FESTIVE":
                    // string lights hanging in a curve, snow falling
                    vgrad(C.Panel, C.Bg);
                    var cols = t.Bulbs ?? new[] { C.Yellow };
                    var pts = new List<PointF>(); for (float x = -2; x <= w + 2; x += 2) pts.Add(new PointF(x, h * 0.22f + (float)Math.Sin((x / w) * Math.PI) * 5));
                    using (var pen = new Pen(Color.FromArgb(120, 20, 40, 20), 0.8f)) g.DrawLines(pen, pts.ToArray());
                    for (int i = 0; i < 6; i++) { float x = 3 + i * (w - 6) / 5; dot(C.A(cols[i % cols.Length], 0.35f), x, h * 0.22f + (float)Math.Sin((x / w) * Math.PI) * 5 + 2, 5); dot(cols[i % cols.Length], x, h * 0.22f + (float)Math.Sin((x / w) * Math.PI) * 5 + 2, 2.6f); }
                    foreach (var p in new[] { new PointF(0.2f, 0.7f), new PointF(0.45f, 0.85f), new PointF(0.7f, 0.62f), new PointF(0.88f, 0.88f) }) dot(Color.White, w * p.X, h * p.Y, 1.5f);
                    break;
                case "MINIMAL":
                {
                    // a game store page: slate blue, a big capsule picture with smaller ones beside it, and the green
                    // PLAY bar under it
                    rect(C.Bg, 0, 0, w, h);
                    rect(Color.FromArgb(60, 120, 170, 210), 0, 0, w, 5); // the store's top bar
                    var big = new RectangleF(4, 8, w * 0.6f, h * 0.5f);
                    using (var b = Gfx.Lin(new RectangleF(big.X, big.Y - 1, big.Width, big.Height + 2), Color.FromArgb(102, 192, 244), Color.FromArgb(42, 71, 94), LinearGradientMode.ForwardDiagonal)) g.FillRectangle(b, big);
                    for (int i = 0; i < 3; i++) rect(Color.FromArgb(i == 0 ? 150 : 90, 103, 193, 245), big.Right + 3, big.Y + i * (big.Height / 3f), w - big.Right - 7, big.Height / 3f - 1.5f);
                    using (var p = Draw.RR(new RectangleF(w * 0.52f, h - 12, w * 0.44f, 8), 1.5f)) using (var b = new SolidBrush(Color.FromArgb(117, 183, 36))) g.FillPath(b, p);
                    rect(Color.FromArgb(120, 199, 213, 224), 4, h - 10, w * 0.32f, 2); rect(Color.FromArgb(70, 199, 213, 224), 4, h - 6, w * 0.22f, 1.5f);
                    break;
                }
                case "WIN XP":
                    // the blue title bar, sky, and the green hill
                    rect(Color.FromArgb(150, 200, 245), 0, 0, w, h);
                    using (var b = Gfx.Lin(new RectangleF(0, -1, w, h * 0.32f + 2), t.BarA, t.BarB, t.BarVertical ? LinearGradientMode.Vertical : LinearGradientMode.Horizontal)) g.FillRectangle(b, 0, 0, w, h * 0.32f);
                    dot(Color.FromArgb(232, 80, 60), w - 5, h * 0.16f, 4.5f); // the close button
                    using (var b = new SolidBrush(Color.FromArgb(78, 160, 52))) g.FillEllipse(b, -w * 0.3f, h * 0.62f, w * 1.6f, h * 0.9f);
                    break;
                case "ARCADE":
                    // scan lines, a stepped pixel frame and a few pixels of a high score
                    rect(C.Bg, 0, 0, w, h);
                    float px2 = 2f;
                    rect(C.Pink, 2, 2, w - 4, px2); rect(C.Pink, 2, h - 4, w - 4, px2); rect(C.Pink, 2, 2, px2, h - 4); rect(C.Pink, w - 4, 2, px2, h - 4);
                    for (int i = 0; i < 4; i++) rect(C.Yellow, w * 0.25f + i * 4.5f, h * 0.45f, 3, 3);
                    using (var b = new SolidBrush(Color.FromArgb(50, 0, 0, 0))) for (float y = 1; y < h; y += 2.5f) g.FillRectangle(b, 0, y, w, 1);
                    break;
                case "TERMINAL":
                    // a green phosphor frame, a prompt and its cursor, scan lines
                    rect(C.Bg, 0, 0, w, h);
                    using (var p = Draw.RR(new RectangleF(1.5f, 1.5f, w - 3, h - 3), 3)) using (var pen = new Pen(C.Yellow, 1.4f)) g.DrawPath(pen, p);
                    using (var pen = new Pen(C.Yellow, 1.4f)) g.DrawLines(pen, new[] { new PointF(w * 0.22f, h * 0.35f), new PointF(w * 0.34f, h * 0.5f), new PointF(w * 0.22f, h * 0.65f) });
                    rect(C.Yellow, w * 0.42f, h * 0.58f, 6, 2);
                    using (var b = new SolidBrush(Color.FromArgb(50, 0, 0, 0))) for (float y = 1; y < h; y += 2.5f) g.FillRectangle(b, 0, y, w, 1);
                    break;
                case "BLOCKS":
                {
                    // a grass block: green on top with its jagged edge, dirt with darker and lighter specks below
                    float cell = w / 10f;
                    var dirt = new[] { Color.FromArgb(134, 96, 67), Color.FromArgb(114, 80, 54), Color.FromArgb(150, 108, 74), Color.FromArgb(96, 66, 44) };
                    var grass = new[] { Color.FromArgb(106, 170, 62), Color.FromArgb(90, 150, 50), Color.FromArgb(124, 189, 75) };
                    int rows = (int)Math.Ceiling(h / cell);
                    for (int gy = 0; gy < rows; gy++)
                        for (int gx = 0; gx < 10; gx++)
                        {
                            int hsh = (gx * 73 + gy * 151) % 97;
                            bool isGrass = gy < 2 || (gy == 2 && hsh % 3 == 0);
                            var c = isGrass ? grass[hsh % grass.Length] : dirt[hsh % dirt.Length];
                            rect(c, gx * cell, gy * cell, cell + 0.2f, cell + 0.2f);
                        }
                    break;
                }
                case "CARDBOARD":
                    // kraft paper with its flutes and a strip of packing tape
                    rect(Color.FromArgb(196, 150, 96), 0, 0, w, h);
                    using (var b = new SolidBrush(Color.FromArgb(40, 90, 60, 30))) for (float x = 1; x < w; x += 3.5f) g.FillRectangle(b, x, 0, 1, h);
                    rect(Color.FromArgb(150, 236, 220, 180), 0, h * 0.38f, w, h * 0.22f);
                    using (var pen = new Pen(Color.FromArgb(120, 80, 50), 1.1f)) { g.DrawLine(pen, w * 0.78f, h * 0.88f, w * 0.78f, h * 0.68f); g.DrawLines(pen, new[] { new PointF(w * 0.72f, h * 0.75f), new PointF(w * 0.78f, h * 0.68f), new PointF(w * 0.84f, h * 0.75f) }); } // this side up
                    break;
                case "DOODLE":
                {
                    // ruled notebook paper, the margin line and a pen squiggle
                    rect(C.Bg, 0, 0, w, h);
                    using (var b = new SolidBrush(C.A(C.Teal, 0.35f))) for (float y = 5; y < h; y += 5) g.FillRectangle(b, 0, y, w, 0.8f);
                    rect(C.A(C.Pink, 0.7f), 6, 0, 1, h);
                    var sq = new List<PointF>(); for (float x = 10; x <= w - 3; x += 1.5f) sq.Add(new PointF(x, h * 0.5f + (float)Math.Sin(x * 0.7) * 3.5f));
                    using (var pen = new Pen(Color.FromArgb(255, 246, 208), 1.3f) { StartCap = LineCap.Round, EndCap = LineCap.Round }) g.DrawLines(pen, sq.ToArray());
                    break;
                }
                case "BINGE":
                {
                    // a streaming row: black, a shelf of tall posters with the one picked bigger and framed in white, and
                    // the red bar of how much of it you have watched
                    rect(C.Bg, 0, 0, w, h);
                    var pcols = new[] { Color.FromArgb(120, 40, 44), Color.FromArgb(52, 70, 110), Color.FromArgb(150, 110, 40), Color.FromArgb(60, 100, 80) };
                    float pw = w * 0.2f, ph = h * 0.62f, y0 = (h - ph) / 2 - 2;
                    for (int i = 0; i < 4; i++)
                    {
                        float px0 = 3 + i * (pw + 3);
                        var r0 = i == 1 ? new RectangleF(px0 - 1.5f, y0 - 2, pw + 3, ph + 4) : new RectangleF(px0, y0, pw, ph);
                        using (var b = Gfx.Lin(new RectangleF(r0.X, r0.Y - 1, r0.Width, r0.Height + 2), pcols[i], Color.FromArgb(18, 18, 18), LinearGradientMode.Vertical)) g.FillRectangle(b, r0);
                        if (i == 1) using (var pen = new Pen(Color.FromArgb(240, 240, 240), 1.2f)) g.DrawRectangle(pen, r0.X, r0.Y, r0.Width, r0.Height);
                    }
                    float by = y0 + ph + 4;
                    rect(Color.FromArgb(70, 70, 70), 3 + pw + 1.5f, by, pw, 1.6f);
                    rect(C.Pink, 3 + pw + 1.5f, by, pw * 0.6f, 1.6f); // watched this far
                    break;
                }
                default:
                    // a theme without its own picture yet: its background and three of its colors
                    vgrad(stageTop, C.Bg);
                    for (int q = 0; q < 3; q++) dot(new[] { C.Pink, C.Yellow, C.Teal }[q], w / 2 - 8 + q * 8, h / 2, 5);
                    break;
            }
        }

        // the theme's floating bits on the stage (its confetti, snow, embers, bubbles...), drawn in the theme. Where each
        // one is comes from the clock alone, so nothing is kept between frames. boost: the burst after a theme goes on
        void DrawStageBits(Gfx g, C.Theme t, RectangleF st, float a, float boost)
        {
            int kind = t.Bits;
            if (t.Calm && boost <= 0) return;
            if (t.Calm) kind = 0;
            float sec = (float)clock.Elapsed.TotalSeconds;
            int n = 14 + (int)(26 * boost);
            Func<int, int, float> R = (j, k) => { double v = Math.Sin(j * 12.9898 + k * 78.233) * 43758.5453; return (float)(v - Math.Floor(v)); };
            var cols = ConfettiColsFor(t); var pts = confPts;
            var oldClip = g.Clip;
            g.SetClip(RectangleF.Inflate(st, -2, -2), CombineMode.Intersect);
            using (var br = new SolidBrush(Color.White))
            using (var pen = (kind == 6 || kind == 7 || kind == 9) ? new Pen(Color.White, 1.1f) : null)
            {
                if (pen != null && (kind == 6 || kind == 7)) { pen.StartCap = LineCap.Round; pen.EndCap = LineCap.Round; }
                var b = new Bit();
                for (int j = 0; j < n; j++)
                {
                    float vy = (kind == 9 ? 7 + R(j, 3) * 9 : kind == 1 ? 10 + R(j, 3) * 12 : kind == 8 ? 3 + R(j, 3) * 4 : kind == 7 ? 8 + R(j, 3) * 8 : kind == 2 ? 14 + R(j, 3) * 18 : 12 + R(j, 3) * 16) * (1 + boost * 2.5f);
                    float span = st.Height + 24, p = R(j, 2) + sec * vy * 0.7f / span; p -= (float)Math.Floor(p);
                    b.X = st.X + R(j, 1) * st.Width;
                    b.Y = kind == 1 ? st.Y - 12 + p * span : st.Bottom + 12 - p * span;
                    b.Sway = ((kind == 1 ? 14 : 6) + R(j, 4) * 10) * 0.6f; b.Phase = R(j, 5) * 6.28f;
                    b.Rot = R(j, 6) * 360 + sec * (kind == 4 || kind == 8 || kind == 2 ? 0 : R(j, 7) * 160 - 80);
                    b.Size = (kind == 9 ? 3.5f + R(j, 8) * 5f : kind == 1 ? 1.5f + R(j, 8) * 1.8f : kind == 2 ? 1.4f + R(j, 8) * 1.2f : kind == 8 ? 1f + R(j, 8) * 1.2f : kind == 4 ? 2.5f + R(j, 8) : kind == 6 ? 3f + R(j, 8) * 2 : 3.5f + R(j, 8) * 2.5f) * 0.8f;
                    b.Col = (int)(R(j, 9) * cols.Length) % cols.Length;
                    float x = b.X + (float)Math.Sin(sec * 0.9 + b.Phase) * b.Sway, y = b.Y;
                    float ba = Draw.Clamp01((st.Bottom - y) / 40f) * Draw.Clamp01((y - st.Y) / 40f) * (0.55f + 0.45f * boost) * a;
                    if (ba < 0.02f) continue;
                    if (kind == 4) y = (float)Math.Round(y / 4) * 4;
                    if (kind != 0 && DrawBit(g, kind, b, x, y, ba, sec, br, pen, cols)) continue;
                    float flip = (float)Math.Abs(Math.Cos(sec * 2.2 + b.Phase));
                    float hw = b.Size, hh = b.Size * 0.55f * (0.35f + 0.65f * flip);
                    br.Color = C.A(cols[b.Col], ba);
                    if (g.OnCard)
                    {
                        var st0 = g.Save();
                        g.TranslateTransform(x, y); g.RotateTransform(b.Rot);
                        g.FillRectangle(br, -hw, -hh, hw * 2, hh * 2);
                        g.Restore(st0);
                        continue;
                    }
                    double rr = b.Rot * Math.PI / 180;
                    float c = (float)Math.Cos(rr), sn = (float)Math.Sin(rr);
                    pts[0] = new PointF(x + (-hw * c - -hh * sn), y + (-hw * sn + -hh * c)); pts[1] = new PointF(x + (hw * c - -hh * sn), y + (hw * sn + -hh * c));
                    pts[2] = new PointF(x + (hw * c - hh * sn), y + (hw * sn + hh * c)); pts[3] = new PointF(x + (-hw * c - hh * sn), y + (-hw * sn + hh * c));
                    g.FillPolygon(br, pts);
                }
            }
            g.Clip = oldClip;
        }

        void DrawThemes(Gfx g, float a)
        {
            int shown = ThemeShown(), n = C.Themes.Length;
            var st = ThemeStageR; var ar = ThemeArea;
            themePicBudget = 1; themePicsPending = false;
            ThemePicture(C.Themes[ThemeMod((int)Math.Round(themeCar))]); // the one on the stage is made first
            // a darker band under the stage: axis-aligned clip + FillPath keeps the exact rounded bottom of ModalR with zero D2D PushLayer overhead
            {
                var M = ModalR; float rowY = ThemeCardR(0).Y - 16;
                var oldClip = g.Clip;
                g.SetClip(new RectangleF(M.X, rowY, M.Width, M.Bottom - rowY), CombineMode.Intersect);
                using (var mp = Draw.RR(M, 18))
                using (var b = new SolidBrush(C.A(Color.FromArgb(70, 0, 0, 0), a))) g.FillPath(b, mp);
                using (var b = new SolidBrush(C.A(Color.FromArgb(28, 255, 255, 255), a))) g.FillRectangle(b, M.X, rowY, M.Width, 1);
                g.Clip = oldClip;
            }
            // the stage: the theme shown, with its neighbors peeking in at the sides (sliding while it flips)
            {
                var oldClip = g.Clip;
                g.SetClip(new RectangleF(ModalR.X + 1, st.Y - 8, ModalR.Width - 2, st.Height + 16), CombineMode.Intersect); // the neighbors run off the card's edges
                int c0 = (int)Math.Floor(themeCar);
                var cards = new List<KeyValuePair<float, int>>();
                for (int k = c0 - 2; k <= c0 + 3; k++) { float off = k - themeCar; if (Math.Abs(off) < 1.9f) cards.Add(new KeyValuePair<float, int>(off, k)); }
                foreach (var kv in cards.OrderByDescending(x => Math.Abs(x.Key)))
                {
                    float off = kv.Key, ao = Math.Min(1f, Math.Abs(off));
                    float sk = 1 - 0.3f * ao;
                    float cx = st.X + st.Width / 2 + off * (st.Width / 2 + 20 + st.Width * 0.35f);
                    var r = new RectangleF(cx - st.Width * sk / 2, st.Y + st.Height * (1 - sk) / 2, st.Width * sk, st.Height * sk);
                    var t = C.Themes[ThemeMod(kv.Value)];
                    using (var p = Draw.RR(RectangleF.Inflate(r, 5 * sk, 5 * sk), 16 * sk)) using (var b = new SolidBrush(C.A(C.Panel, a))) g.FillPath(b, p);
                    var pic = ThemePicture(t);
                    if (pic != null) g.DrawImageAlpha(pic, r, a, themePicAttr); // not made yet: only its frame this frame
                    if (ao > 0.01f) using (var p = Draw.RR(RectangleF.Inflate(r, 5 * sk, 5 * sk), 16 * sk)) using (var b = new SolidBrush(C.A(C.Bg, a * 0.4f * ao))) g.FillPath(b, p); // further back
                }
                g.Clip = oldClip;
                // when the carousel is settled, Boxguy isn't mid-leap/hop, and nothing else was built this frame, prepare the next off-stage theme preview
                if (themePicBudget > 0 && Math.Abs(themeCar - themeAt) < 0.05f && (guyPerch <= 0.001f || (guyPerch >= 0.999f && hopStart < 0 && trick == null)))
                    for (int d = 1; d < n; d++)
                    {
                        var nt = C.Themes[ThemeMod(shown + ((d & 1) == 1 ? (d + 1) / 2 : -(d / 2)))];
                        if (!themePicFresh.Contains(nt)) { ThemePicture(nt); themePicsPending = themePicFresh.Count < n; break; }
                    }
                // the neighbors fade out toward the card's edges: cached into two small fade textures (2 GPU draw calls instead of 140 gradient brushes per frame)
                {
                    var M = ModalR;
                    float hl, hr2; btnHover.TryGetValue("thprev", out hl); btnHover.TryGetValue("thnext", out hr2);
                    float fadeL = 1 - 0.35f * hl, fadeR = 1 - 0.35f * hr2; // pointed at: that side card comes forward a little
                    float fl = st.X - 20 - (M.X + 1); // the width each fade covers: from the card's edge to the stage's gap
                    EnsureThemeFades(M, st, fl);
                    var lr = new RectangleF(M.X + 1, st.Y - 8, fl, st.Height + 16);
                    var rr = new RectangleF(M.Right - 1 - fl, st.Y - 8, fl, st.Height + 16);
                    if (themeFadeL != null) g.DrawImageAlpha(themeFadeL, lr, a * fadeL, themePicAttr);
                    if (themeFadeR != null) g.DrawImageAlpha(themeFadeR, rr, a * fadeR, themePicAttr);
                }
                // its bits floating over it, and a burst of them when it goes on (uses cached per-theme palette, zero C.Apply thrashing)
                if (Math.Abs(themeCar - themeAt) < 0.05f && !prefs.LessMotion)
                {
                    float boost = Draw.Clamp01(1 - (float)(clock.Elapsed.TotalMilliseconds - themeBurstAt) / 1500f);
                    bool live = card != null && !lite;
                    if (live || boost > 0) DrawStageBits(g, C.Themes[shown], st, a, boost);
                }
            }
            // the arrows: round buttons in the middle of the faded side cards, which light up with them
            foreach (var id in new[] { "thprev", "thnext" })
            {
                var side = id == "thprev" ? ThemePrevR : ThemeNextR;
                float h; if (!btnHover.TryGetValue(id, out h)) btnHover[id] = h = 0;
                float d = 50 * (1 + 0.1f * h), dx = id == "thprev" ? -1 : 1;
                float cx = side.X + side.Width / 2 + dx * -6 * h, cy = side.Y + side.Height / 2; // leans toward the stage on hover
                var r = new RectangleF(cx - d / 2, cy - d / 2, d, d);
                // round, or in a theme with its own corners (Blocks, Terminal, Binge...) a square of that shape
                using (var dp = Draw.Disc(new RectangleF(r.X, r.Y + 4, r.Width, r.Height))) using (var b = new SolidBrush(C.A(Color.FromArgb(110, 0, 0, 0), a))) g.FillPath(b, dp);
                using (var dp = Draw.Disc(r))
                {
                    using (var b = new SolidBrush(C.A(C.Lerp(C.Panel2, C.Yellow, h), a * 0.96f))) g.FillPath(b, dp);
                    using (var pen = new Pen(C.A(C.Lerp(Color.White, C.Yellow, h), a * (0.35f + 0.65f * h)), 2f)) g.DrawPath(pen, dp);
                }
                using (var pen = new Pen(C.A(C.Lerp(Color.White, C.Ink, h), a), 3.4f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                    g.DrawLines(pen, new[] { new PointF(cx - 3 * dx, cy - 9), new PointF(cx + 5 * dx, cy), new PointF(cx - 3 * dx, cy + 9) });
            }
            // its name in its own lettering, what a click does, its line and its sounds
            {
                var t = C.Themes[shown]; bool on = C.Cur == t;
                var nf = ThemeFont(t, 0); var ci = Draw.CapInk(nf);
                var pr = ThemePutR; var ir = ThemeInfoR; float cy = pr.Y + pr.Height / 2;
                float maxW = pr.X - 16 - ir.X - 120, nw = Draw.W(g, nf, t.Name);
                if (nw <= maxW) Draw.Txt(g, nf, t.Name, C.A(Color.White, a), ir.X, cy - (ci.X + ci.Y) / 2);
                else { float k = maxW / nw; var s0 = g.Save(); g.TranslateTransform(ir.X, cy - k * (ci.X + ci.Y) / 2); g.ScaleTransform(k, k); Draw.Txt(g, nf, t.Name, C.A(Color.White, a), 0, 0); g.Restore(s0); }
                if (on)
                {
                    // already on: a tag instead of the button
                    string tag = "IN USE"; float tw = Draw.W(g, fBadge, tag) + 36;
                    var tr = new RectangleF(ir.Right - tw, pr.Y, tw, pr.Height);
                    using (var p = Draw.RR(tr, tr.Height / 2)) using (var pen = new Pen(C.A(C.Yellow, a), 2f)) g.DrawPath(pen, p);
                    Draw.Center(g, fBadge, tag, C.A(C.Yellow, a), tr);
                }
                else
                {
                    Btn(g, "thput", pr, "PUT IT ON", true, a);
                }
                // its sounds just after the name (when there is room), its line under it
                string sn = t.Sound >= 0 && t.Sound < SoundNames.Length ? SoundNames[t.Sound] : SoundNames[0];
                string snd = "\u266A " + sn;
                float nx = ir.X + Math.Min(nw, maxW) + 14;
                if (nx + Draw.W(g, fCaption2, snd) < pr.X - 10) Draw.Txt(g, fCaption2, snd, C.A(C.Muted, a), nx, cy - fCaption2.LineH / 2 + 4);
                var bf = Draw.W(g, fSmall, t.Blurb ?? "") <= ir.Width ? fSmall : fCaption2; // a long line in smaller letters, never cut short
                Draw.Txt(g, bf, Draw.FitText(g, bf, t.Blurb ?? "", ir.Width), C.A(C.Soft, a), ir.X, pr.Bottom + 8 + (fSmall.LineH - bf.LineH) / 2);
            }
            // the swatches: every theme, the one on the stage lifted, the one in use ringed in yellow
            for (int i = 0; i < n; i++)
            {
                var t = C.Themes[i]; var r = ThemeCardR(i); bool on = C.Cur == t, sel = i == shown;
                float h; if (!btnHover.TryGetValue("th:" + i, out h)) btnHover["th:" + i] = h = 0;
                if (sel) r.Y -= 3; // the one on the stage stands up a little (not the one pointed at: moving along must not jiggle)
                g.DrawImageAlpha(SwatchPicture(t, r), r, a, themePicAttr);
                if (on)
                {
                    using (var p = Draw.RR(RectangleF.Inflate(r, 2, 2), 9)) using (var pen = new Pen(C.A(C.Yellow, a), 2f)) g.DrawPath(pen, p);
                    // the one in use also gets a check in the corner, so it stands out on any swatch (green grass included)
                    var cr = new RectangleF(r.Right - 11, r.Y - 6, 17, 17);
                    using (var dp = Draw.Disc(cr))
                    {
                        using (var b = new SolidBrush(C.A(C.Yellow, a))) g.FillPath(b, dp);
                        using (var pen = new Pen(C.A(C.Bg, a), 1.5f)) g.DrawPath(pen, dp);
                    }
                    using (var pen = new Pen(C.A(C.Ink, a), 2f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                        g.DrawLines(pen, new[] { new PointF(cr.X + 4.5f, cr.Y + 8.8f), new PointF(cr.X + 7.5f, cr.Y + 11.6f), new PointF(cr.X + 12.5f, cr.Y + 5.6f) });
                }
                else if (sel || h > 0.01f) using (var p = Draw.RR(RectangleF.Inflate(r, 1.5f, 1.5f), 8.5f)) using (var pen = new Pen(C.A(Color.White, a * Math.Max(h, sel ? 0.85f : 0)), 1.6f)) g.DrawPath(pen, p);
            }
            // under the strip: the name of the swatch under the mouse, else a quiet note on how to browse
            {
                int hi = -1; if (overBtn != null && overBtn.StartsWith("th:")) int.TryParse(overBtn.Substring(3), out hi);
                var r0 = ThemeCardR(0); float y = r0.Bottom + 8;
                if (hi >= 0 && hi < n)
                {
                    var r = ThemeCardR(hi); string nm = C.Themes[hi].Name; float w = Draw.W(g, fCaption2, nm);
                    float x = Math.Max(ModalR.X + 30, Math.Min(ModalR.Right - 30 - w, r.X + r.Width / 2 - w / 2));
                    Draw.Txt(g, fCaption2, nm, C.A(Color.White, a), x, y);
                }
                else
                {
                    string hint = padNav ? "Left and right to browse, A to put it on, LB and RB for the other tabs" : "Left and right arrow keys or the mouse wheel to browse, Enter to put it on";
                    Draw.Center(g, fCaption2, hint, C.A(C.Muted, a), new RectangleF(st.X, y, st.Width, fCaption2.LineH));
                }
            }
        }

        void DrawStats(Gfx g, float a)
        {
            var M = ModalR;
            Action<RectangleF, string> card = (r, title) =>
            {
                using (var p = Draw.RR(r, 14))
                {
                    using (var b = CardFill(r, a)) g.FillPath(b, p);
                    using (var pen = new Pen(C.A(C.T(Color.FromArgb(58, 48, 98)), a), 1.2f)) g.DrawPath(pen, p);
                }
                Draw.Txt(g, fLabel, title, C.A(C.Yellow, a), r.X + 16, r.Y + 10);
            };
            Action<RectangleF, Color, float> bar = (r, col, al) =>
            {
                if (r.Width < 1) return;
                using (var p = Draw.RR(r, Math.Min(r.Height / 2, 4))) using (var b = new SolidBrush(C.A(col, a * al))) g.FillPath(b, p);
            };
            var plays = prefs.Plays ?? new Dictionary<string, int>();
            var secsD = prefs.PlaySeconds ?? new Dictionary<string, int>();
            var lastD = prefs.LastPlayed ?? new Dictionary<string, long>();
            var sess = prefs.Sessions ?? new List<PlaySession>();
            Func<string, string> shortName = n => n != null && n.StartsWith("The Jackbox ", StringComparison.OrdinalIgnoreCase) && n.Length > 16 ? n.Substring(12) : n; // its pack line says the rest
            Func<int, string> hm = t => t < 60 ? "under 1m" : t < 3600 ? (t / 60) + "m" : (t / 3600) + "h " + (t % 3600 / 60) + "m";
            // every game this launcher knows, by its history key
            var rows = new List<Tuple<string, string, int, int, long, Game>>(); // name, pack, plays, seconds, last, game
            int totalSecs = 0, started = 0, tried = 0;
            var never = new List<Tuple<string, string, int>>();
            foreach (var p in packs)
            {
                int ps; if (secsD.TryGetValue(FavKey(p, null), out ps)) totalSecs += ps;
                foreach (var gm in p.Games)
                {
                    string k = FavKey(p, gm); int n, sc; long lt;
                    plays.TryGetValue(k, out n); secsD.TryGetValue(k, out sc); lastD.TryGetValue(k, out lt);
                    if (IsStandalone(p)) { int pn; if (plays.TryGetValue(FavKey(p, null), out pn)) n += pn; if (sc == 0) secsD.TryGetValue(FavKey(p, null), out sc); }
                    if (n > 0) { tried++; rows.Add(Tuple.Create(gm.Name, p.Short, n, sc, lt, gm)); }
                    else if (p.Installed && !(prefs.FamilyFriendly && IsNaughty(p)) && !RowHidden(p, gm))
                    {
                        int rank = GameInfo.PlayerRank(gm.Norm);
                        never.Add(Tuple.Create(gm.Name, p.Short, rank > 0 ? rank : 999));
                    }
                }
            }
            foreach (var v in plays.Values) started += v;
            int longest = 0; var days = new HashSet<DateTime>();
            foreach (var se in sess) { longest = Math.Max(longest, se.S); days.Add(new DateTime(se.T, DateTimeKind.Utc).ToLocalTime().Date); }

            // ---- overview: five big numbers
            var ov = new RectangleF(M.X + 24, M.Y + 92, M.Width - 48, 96);
            card(ov, "OVERVIEW");
            string[] big = { totalSecs < 60 ? "0m" : totalSecs >= 36000 ? (totalSecs / 3600) + "h" : hm(totalSecs), started.ToString(), tried.ToString(), sess.Count == 0 ? "0m" : hm(longest), days.Count.ToString() };
            string[] lbl = { "time played", "games started", "different games played", "longest session", days.Count == 1 ? "day with games" : "days with games" };
            float cw = (ov.Width - 32) / 5;
            for (int i = 0; i < 5; i++)
            {
                // five equal columns, each number and its label centered in its own
                var col = new RectangleF(ov.X + 16 + i * cw, ov.Y, cw, ov.Height);
                Draw.Txt(g, fDetailTitle, big[i], C.A(Color.White, a), col.X + (cw - Draw.W(g, fDetailTitle, big[i])) / 2, ov.Y + 34);
                Draw.Txt(g, fCaption2, lbl[i], C.A(C.Muted, a), col.X + (cw - Draw.W(g, fCaption2, lbl[i])) / 2, ov.Y + 72);
            }

            float midY = ov.Bottom + 12, botY = M.Bottom - 24 - 116, midH = botY - 12 - midY;
            float mpW = 360, catW = 214, nvW = (M.Width - 48) - mpW - catW - 24;

            // ---- most played, with a bar for how much time each one got
            var mp = new RectangleF(M.X + 24, midY, mpW, midH);
            card(mp, "MOST PLAYED");
            var top = rows.OrderByDescending(r => r.Item3).ThenByDescending(r => r.Item4).Take(Math.Max(1, (int)((midH - 44) / 31))).ToList();
            if (top.Count == 0) Draw.Txt(g, fSmall, "Nothing played from the launcher yet.", C.A(C.Muted, a), mp.X + 16, mp.Y + 44);
            int maxN = top.Count > 0 ? top.Max(r => r.Item3) : 1;
            for (int i = 0; i < top.Count; i++)
            {
                var r = top[i]; float y = mp.Y + 36 + i * 31;
                Draw.Txt(g, fCaption, (i + 1) + ".", C.A(C.Yellow, a), mp.X + 16, y);
                string right = r.Item3 + (r.Item3 == 1 ? " time" : " times") + (r.Item4 >= 60 ? "  •  " + hm(r.Item4) : "");
                float rw = Draw.W(g, fCaption2, right);
                Draw.TxtFit(g, fCaption, shortName(r.Item1), mp.Width - 58 - rw - 12, C.A(Color.White, a), mp.X + 38, y);
                Draw.Right(g, fCaption2, right, C.A(C.Soft, a), mp.Right - 16, y + 2);
                float bw = mp.Width - 54;
                bar(new RectangleF(mp.X + 38, y + 21, bw, 4), C.T(Color.FromArgb(52, 42, 92)), 1);
                bar(new RectangleF(mp.X + 38, y + 21, Math.Max(4, bw * r.Item3 / (float)maxN), 4), C.Chips[i % C.Chips.Length], 1);
            }

            // ---- what kind of games: time (or plays, before any time is counted) per category
            var ct = new RectangleF(mp.Right + 12, midY, catW, midH);
            card(ct, "WHAT YOU PLAY");
            var byCat = new Dictionary<string, int>();
            bool useTime = rows.Any(r => r.Item4 >= 60);
            foreach (var r in rows)
                foreach (var tg in r.Item6.Tags ?? new string[0])
                { int had; byCat.TryGetValue(tg, out had); byCat[tg] = had + (useTime ? r.Item4 : r.Item3); }
            var cats = byCat.OrderByDescending(kv => kv.Value).Take(Math.Max(1, (int)((midH - 44) / 26))).ToList();
            if (cats.Count == 0) Draw.Txt(g, fSmall, "Shows once you play.", C.A(C.Muted, a), ct.X + 16, ct.Y + 44);
            int maxC = cats.Count > 0 ? cats[0].Value : 1;
            for (int i = 0; i < cats.Count; i++)
            {
                float y = ct.Y + 36 + i * 26;
                Draw.Txt(g, fCaption2, cats[i].Key.ToUpperInvariant(), C.A(Color.White, a), ct.X + 16, y);
                Draw.Right(g, fCaption2, useTime ? hm(cats[i].Value) : cats[i].Value + "x", C.A(C.Soft, a), ct.Right - 16, y);
                float bw = ct.Width - 32;
                bar(new RectangleF(ct.X + 16, y + 16, bw, 4), C.T(Color.FromArgb(52, 42, 92)), 1);
                bar(new RectangleF(ct.X + 16, y + 16, Math.Max(4, bw * cats[i].Value / (float)maxC), 4), GenreColor(cats[i].Key), 1);
            }

            // ---- never played yet: installed, the players' favorites first
            var wt = new RectangleF(ct.Right + 12, midY, nvW, midH);
            card(wt, "NEVER PLAYED YET");
            {
                var cf = fCaption2.Small ?? fCaption2; string cnt = never.Count + " games"; // beside the title: shown only when they do not meet
                if (never.Count > 0 && Draw.W(g, fLabel, "NEVER PLAYED YET") + 12 + Draw.W(g, cf, cnt) <= wt.Width - 32) Draw.Right(g, cf, cnt, C.A(C.Muted, a), wt.Right - 16, wt.Y + 11);
            }
            float nvRow = 31 * textK;
            var pick = never.OrderBy(x => x.Item3).Take(Math.Max(1, (int)((midH - 44) / nvRow))).ToList();
            if (pick.Count == 0) Draw.Txt(g, fSmall, "You have played everything. Nice.", C.A(C.Muted, a), wt.X + 16, wt.Y + 44);
            for (int i = 0; i < pick.Count; i++)
            {
                float y = wt.Y + 36 + i * nvRow;
                Draw.TxtFit(g, fCaption, shortName(pick[i].Item1), wt.Width - 32, C.A(Color.White, a), wt.X + 16, y);
                Draw.Txt(g, fCaption2, pick[i].Item2, C.A(C.Muted, a), wt.X + 16, y + 15 * textK);
            }

            // ---- play time over time: by day (30 days), by week (12 weeks) or by month (12 months). Most groups play now
            // and then, so with no choice made it shows the shortest range that has more than a few nights in it
            var dy = StatsChartR;
            int range = prefs.StatsRange;
            if (range < 0)
            {
                var nights = sess.Select(se => new DateTime(se.T, DateTimeKind.Utc).ToLocalTime().Date).Distinct().ToList();
                var today0 = DateTime.Now.Date;
                range = nights.Count(d => (today0 - d).TotalDays < 30) >= 6 ? 0 : nights.Count(d => (today0 - d).TotalDays < 84) >= 4 ? 1 : 2;
            }
            card(dy, "PLAY TIME");
            {
                // the three ranges, beside the title
                string[] rl = { "30 DAYS", "12 WEEKS", "12 MONTHS" };
                for (int k = 0; k < 3; k++)
                {
                    var r = StatsRangeR(k); bool on = k == range;
                    float h; if (!btnHover.TryGetValue("g:range:" + k, out h)) btnHover["g:range:" + k] = h = 0;
                    using (var p = Draw.RR(r, r.Height / 2)) using (var b = new SolidBrush(C.A(on ? C.Yellow : C.Lerp(C.Panel2, C.T(Color.FromArgb(70, 62, 104)), h), a))) g.FillPath(b, p);
                    Draw.Center(g, fBadge, rl[k], C.A(on ? C.Ink : C.Soft, a), new RectangleF(r.X, r.Y + 0.5f, r.Width, r.Height));
                }
            }
            {
                var now = DateTime.Now; var today = now.Date;
                int n = range == 0 ? 30 : 12; var mins = new float[n];
                // the start of each slot, oldest first
                Func<int, DateTime> slotStart = k => range == 0 ? today.AddDays(k - (n - 1))
                    : range == 1 ? today.AddDays(-(((int)today.DayOfWeek + 6) % 7)).AddDays(7 * (k - (n - 1)))
                    : new DateTime(today.Year, today.Month, 1).AddMonths(k - (n - 1));
                var first = slotStart(0);
                foreach (var se in sess)
                {
                    var d = new DateTime(se.T, DateTimeKind.Utc).ToLocalTime().Date;
                    if (d < first || d > today) continue;
                    int k = range == 0 ? (int)(d - first).TotalDays : range == 1 ? (int)((d - first).TotalDays / 7) : (d.Year - first.Year) * 12 + d.Month - first.Month;
                    if (k >= 0 && k < n) mins[k] += se.S / 60f;
                }
                float maxM = Math.Max(1, mins.Max()), sum = mins.Sum();
                string per = range == 0 ? "in 30 days" : range == 1 ? "in 12 weeks" : "in 12 months";
                Draw.Txt(g, fCaption2, sum < 1 ? (sess.Count == 0 ? "fills in as you play" : "nothing " + per) : hm((int)(sum * 60)) + " " + per, C.A(C.Soft, a), dy.X + dy.Width / 2 - Draw.W(g, fCaption2, sum < 1 ? (sess.Count == 0 ? "fills in as you play" : "nothing " + per) : hm((int)(sum * 60)) + " " + per) / 2, dy.Bottom - 21); // the total: centered under the bars
                float bx = dy.X + 16, bw2 = dy.Width - 32, slot = bw2 / n, base0 = dy.Bottom - 26, hMax = 54, gapB = range == 0 ? 3 : 6;
                for (int i = 0; i < n; i++)
                {
                    float hh = mins[i] <= 0 ? 3 : Math.Max(5, hMax * mins[i] / maxM);
                    bar(new RectangleF(bx + i * slot + gapB / 2, base0 - hh, slot - gapB, hh), mins[i] <= 0 ? C.T(Color.FromArgb(52, 42, 92)) : (i == n - 1 ? C.Yellow : C.Pink), 1);
                }
                string left = range == 2 ? first.ToString("MMM yyyy") : first.ToString("MMM d");
                Draw.Txt(g, fCaption2, left, C.A(C.Muted, a), bx, base0 + 5);
                Draw.Right(g, fCaption2, range == 0 ? "today" : range == 1 ? "this week" : "this month", C.A(C.Muted, a), bx + bw2, base0 + 5);
            }

            // ---- their data: one file to take to another PC
            var dc = StatsDataR;
            card(dc, "YOUR DATA");
            Draw.TxtFit(g, fCaption2, "Back up or restore everything, or clear the play history", dc.Width - 32, C.A(C.Muted, a), dc.X + 16, dc.Y + 36);
            float bw3 = (dc.Width - 32 - 16) / 3;
            Btn(g, "g:backup", new RectangleF(dc.X + 16, dc.Bottom - 46, bw3, 30), "BACK UP", false, a);
            Btn(g, "g:restore", new RectangleF(dc.X + 16 + bw3 + 8, dc.Bottom - 46, bw3, 30), "RESTORE", false, a);
            bool askingR = resetAsk > 0 && clock.Elapsed.TotalMilliseconds - resetAsk < 4000;
            {
                // clearing the history cannot be undone: a coral button, apart from the safe ones
                var rr = new RectangleF(dc.X + 16 + 2 * (bw3 + 8), dc.Bottom - 46, bw3, 30);
                float h; if (!btnHover.TryGetValue("g:reset", out h)) btnHover["g:reset"] = h = 0;
                var coral = C.T(Color.FromArgb(255, 112, 112));
                using (var p = Draw.RR(rr, rr.Height / 2))
                {
                    using (var b = new SolidBrush(C.A(askingR ? coral : C.Lerp(C.Panel2, C.T(Color.FromArgb(84, 40, 64)), h), a))) g.FillPath(b, p);
                    using (var pen = new Pen(C.A(coral, a * (0.6f + 0.4f * h)), 1.2f)) g.DrawPath(pen, p);
                }
                Draw.CenterLabel(g, fBadge, askingR ? "SURE?" : "RESET", rr.Width - 12, C.A(askingR ? C.Ink : coral, a), rr); // the same lettering and size as the two beside it
            }
            if (askingR) settingsDirty = true;
        }

        // ---- backup and restore: one JSON file
        BackupFile MakeBackup()
        {
            string cats = null; try { if (File.Exists(Paths.CategoriesFile)) cats = File.ReadAllText(Paths.CategoriesFile); } catch { }
            return new BackupFile { Kind = "Boxguy Launcher backup", Version = 1, Made = DateTime.Now.ToString("yyyy-MM-dd HH:mm"), Prefs = prefs, Packs = custom, Categories = cats };
        }
        static void WriteBackup(BackupFile b, string file)
        {
            using (var ms = new MemoryStream())
            {
                using (var w = JsonReaderWriterFactory.CreateJsonWriter(ms, Encoding.UTF8, false, true, "  "))
                    new DataContractJsonSerializer(typeof(BackupFile)).WriteObject(w, b);
                File.WriteAllBytes(file, ms.ToArray());
            }
        }
        void BackUp()
        {
            using (var d = new SaveFileDialog { Title = "Save a backup of the launcher", Filter = "Boxguy backup (*.json)|*.json", FileName = "Boxguy backup " + DateTime.Now.ToString("yyyy-MM-dd") + ".json" })
            {
                try { d.InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments); } catch { }
                if (d.ShowDialog(this) != DialogResult.OK) return;
                try { prefs.Save(); WriteBackup(MakeBackup(), d.FileName); Msg("Backup saved: " + Path.GetFileName(d.FileName), true); }
                catch (Exception ex) { Paths.Log(ex, "backup"); Msg("Could not save the backup there.", false); }
            }
        }
        void Restore()
        {
            string file;
            using (var d = new OpenFileDialog { Title = "Pick a launcher backup", Filter = "Boxguy backup (*.json)|*.json" })
            {
                try { d.InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments); } catch { }
                if (d.ShowDialog(this) != DialogResult.OK) return;
                file = d.FileName;
            }
            BackupFile b = null;
            try { using (var st = File.OpenRead(file)) b = (BackupFile)new DataContractJsonSerializer(typeof(BackupFile)).ReadObject(st); }
            catch (Exception ex) { Paths.Log(ex, "restore read"); }
            if (b == null || b.Kind != "Boxguy Launcher backup" || b.Prefs == null) { Msg("That file is not a Boxguy Launcher backup.", false); return; }
            Confirm("RESTORE THIS BACKUP?", "From " + (b.Made ?? "an earlier date") + ". It replaces your favorites, history, stats and settings here. What you have now is saved in the data folder first. The launcher restarts after.", "KEEP IT", "RESTORE", () =>
            {
                try
                {
                    prefs.Save();
                    WriteBackup(MakeBackup(), Path.Combine(Paths.Data, "before restore " + DateTime.Now.ToString("yyyy-MM-dd HHmm") + ".json"));
                    var np = b.Prefs;
                    // anything the backup does not have (a list, a text setting) keeps what is here now
                    foreach (var fi in typeof(Prefs).GetFields(BindingFlags.Public | BindingFlags.Instance))
                        if (!fi.FieldType.IsValueType && fi.GetValue(np) == null) fi.SetValue(np, fi.GetValue(prefs));
                    if (!string.IsNullOrEmpty(np.MusicFile) && !File.Exists(Path.Combine(Paths.Data, np.MusicFile))) np.MusicFile = null; // music is not in the backup
                    np.Save();
                    if (b.Packs != null) Catalog.Save(baseDir, b.Packs);
                    if (b.Categories != null) File.WriteAllText(Paths.CategoriesFile, b.Categories);
                    prefs = Prefs.Load(); // anything saved before the restart keeps the restored data
                    Paths.Trace("restored a backup from " + (b.Made ?? "?"));
                    try { Process.Start(new ProcessStartInfo(ExePathNow) { UseShellExecute = true, WorkingDirectory = Paths.Base }); } catch { } // through the starter, like a normal start
                    closing = true; Application.Exit();
                }
                catch (Exception ex) { Paths.Log(ex, "restore"); Msg("Could not restore that backup.", false); }
            });
        }
        string AgoText(long t0)
        {
            var ago = DateTime.UtcNow - new DateTime(t0, DateTimeKind.Utc);
            return ago.TotalMinutes < 1 ? "just now" : ago.TotalMinutes < 60 ? (int)ago.TotalMinutes + "m ago" : ago.TotalHours < 24 ? (int)ago.TotalHours + "h ago"
                 : ago.TotalDays < 7 ? (int)ago.TotalDays + "d ago" : new DateTime(t0, DateTimeKind.Utc).ToLocalTime().ToString("MMM d");
        }

        // the cards inside Settings and the editors: lit from the top, a touch darker at the bottom
        static Brush CardFill(RectangleF r, float a)
        {
            return Gfx.Lin(r, C.A(C.T(Color.FromArgb(39, 29, 72)), a), C.A(C.T(Color.FromArgb(34, 26, 64)), a), LinearGradientMode.Vertical);
        }
        void DrawGeneral(Gfx g, float a)
        {
            var gb = GeneralButtons().ToDictionary(kv => kv.Key, kv => kv.Value);
            Action<int, string> card = (i, title) =>
            {
                var r = CardR(i);
                using (var p = Draw.RR(r, 14))
                {
                    using (var b = CardFill(r, a)) g.FillPath(b, p);
                    using (var pen = new Pen(C.A(C.T(Color.FromArgb(58, 48, 98)), a), 1.2f)) g.DrawPath(pen, p);
                }
                Draw.Txt(g, fLabel, title, C.A(C.Yellow, a), r.X + 16, r.Y + 12);
            };
            // a row's name on the left, centered on its control; an optional quiet line under it
            Action<int, int, string, string> name = (c, row, t, sub) =>
            {
                var ctl = CardCtl(c, row); float cy = ctl.Y + ctl.Height / 2;
                if (sub == null) Draw.Txt(g, fSmall, t, C.A(C.Text, a), CardR(c).X + 16, cy - fSmall.LineH / 2);
                else
                {
                    // two lines in one row: the note under the name keeps the normal size, so bigger text still fits the row
                    var sf = fCaption2.Small ?? fCaption2;
                    float tuck = textK > 1 ? 3 : 0, both = fSmall.LineH + sf.LineH - tuck, top = cy - both / 2;
                    Draw.Txt(g, fSmall, t, C.A(C.Text, a), CardR(c).X + 16, top);
                    Draw.Fit(g, sf, sub, C.A(C.Muted, a), CardR(c).X + 16, top + fSmall.LineH - tuck, GenLabelW + 20);
                }
            };
            // thin lines between rows
            Action<int, int> rule = (c, rows) =>
            {
                var r = CardR(c);
                using (var pen = new Pen(C.A(C.T(Color.FromArgb(48, 40, 84)), a), 1f))
                    for (int i = 1; i < rows; i++) { float y = CardRow(c, i); g.DrawLine(pen, r.X + 16, y, r.Right - 16, y); }
            };

            // ---- startup
            // an on/off row: its name, a switch at the right end, the whole row lights up under the pointer
            Action<string, int, int, string, bool> toggle = (id, c, row, label, on) =>
            {
                var rr = gb[id]; float h; if (!btnHover.TryGetValue(id, out h)) btnHover[id] = h = 0;
                if (h > 0.01f) using (var p = Draw.RR(rr, 10)) using (var b = new SolidBrush(C.A(Color.FromArgb((int)(40 * h), 255, 255, 255), a))) g.FillPath(b, p);
                name(c, row, label, null);
                var ctl = CardCtl(c, row);
                var tr = new RectangleF(ctl.Right - 38, ctl.Y + ctl.Height / 2 - 10, 38, 20);
                using (var tp = Draw.RR(tr, 10)) using (var tb = new SolidBrush(C.A(on ? C.Yellow : C.T(Color.FromArgb(80, 70, 120)), a))) g.FillPath(tb, tp);
                float kx = on ? tr.Right - 17 : tr.X + 3;
                using (var kb = new SolidBrush(C.A(on ? C.Ink : C.Soft, a))) g.FillEllipse(kb, kx, tr.Y + 3, 14, 14);
                Draw.Right(g, fCaption2, on ? "ON" : "OFF", C.A(on ? C.Yellow : C.Muted, a), tr.X - 10, ctl.Y + (ctl.Height - fCaption2.LineH) / 2);
            };

            card(0, "WHEN THE LAUNCHER OPENS");
            rule(0, 6);
            name(0, 0, "Screen", null);
            string[] scr = { "LAST TIME", "FULL", "WINDOW" };
            for (int i = 0; i < 3; i++) Seg(g, "g:scr:" + i, gb["g:scr:" + i], scr[i], prefs.StartScreen == i, a);
            name(0, 1, "Opens on", null);
            string[] vw = { "LAST TIME", "PACKS", "GAMES" };
            for (int i = 0; i < 3; i++) Seg(g, "g:view:" + i, gb["g:view:" + i], vw[i], prefs.LaunchView == i, a);
            name(0, 2, "Showing", null);
            string[] ft = { "LAST", "ALL", "FAVS", "RECENT" };
            for (int i = 0; i < 4; i++) Seg(g, "g:filt:" + i, gb["g:filt:" + i], ft[i], prefs.LaunchFilter == i, a);
            name(0, 3, "Players", null);
            foreach (var pm in new[] { "g:pl:-", "g:pl:+" })
            {
                var br = gb[pm]; float hh; if (!btnHover.TryGetValue(pm, out hh)) btnHover[pm] = hh = 0;
                using (var b = new SolidBrush(C.A(C.Lerp(C.Panel2, C.Yellow, hh), a))) g.FillEllipse(b, br);
                using (var pen = new Pen(C.A(hh > 0.5f ? C.Ink : Color.White, a), 2.2f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                {
                    float cx = br.X + br.Width / 2, cy = br.Y + br.Height / 2;
                    g.DrawLine(pen, cx - 6, cy, cx + 6, cy);
                    if (pm.EndsWith("+")) g.DrawLine(pen, cx, cy - 6, cx, cy + 6);
                }
            }
            string pl = prefs.StartPlayers == 0 ? "LAST TIME" : prefs.StartPlayers < 0 ? "ANY" : prefs.StartPlayers + (prefs.StartPlayers == 1 ? " PLAYER" : " PLAYERS");
            Draw.Center(g, fLabel, pl, C.A(Color.White, a), new RectangleF(gb["g:pl:-"].Right, gb["g:pl:-"].Y, gb["g:pl:+"].X - gb["g:pl:-"].Right, gb["g:pl:-"].Height));
            toggle("g:splash", 0, 4, "Splash art", !prefs.SkipSplash);
            toggle("g:upd", 0, 5, "Check for updates", !prefs.NoUpdateCheck);
            { string us = UpdateNote(); if (us != null) { var ctl = CardCtl(0, 5); Draw.Right(g, fCaption2, us, C.A(UpdateNewer() ? C.Yellow : C.Muted, a), ctl.Right - 92, ctl.Y + (ctl.Height - fCaption2.LineH) / 2); } }

            // ---- their games
            card(1, "YOUR GAMES");
            rule(1, 4);
            name(1, 0, "Games folder", string.IsNullOrEmpty(prefs.GamesFolder) ? "Next to the launcher" : prefs.GamesFolder);
            Btn(g, "g:folder", gb["g:folder"], "BROWSE", false, a);
            Btn(g, "g:folder0", gb["g:folder0"], "RESET", false, a);
            name(1, 1, "Packs you lack", null);
            Seg(g, "g:miss:0", gb["g:miss:0"], "SHOW", !prefs.HideMissing, a);
            Seg(g, "g:miss:1", gb["g:miss:1"], "HIDE", prefs.HideMissing, a);
            toggle("g:logo", 1, 2, "Skip game intro", prefs.SkipLogo);
            toggle("g:recs", 1, 3, "Good for tonight", prefs.Recs);
            toggle("g:disc", 1, 4, "Show on Discord", prefs.Discord && DiscordPresence.Ready);
            if (!DiscordPresence.Ready) { var ctl = CardCtl(1, 4); Draw.Right(g, fCaption2, "needs an app id", C.A(C.Muted, a), ctl.Right - 92, ctl.Y + (ctl.Height - fCaption2.LineH) / 2); }
            {
                // a small (i) beside the card title: point at it to see how the launcher finds games and keeps its files
                var ir = GamesInfoR; bool on = gamesInfoHover;
                using (var b = new SolidBrush(C.A(on ? C.Yellow : C.Panel2, a))) g.FillEllipse(b, ir);
                using (var pen = new Pen(C.A(on ? C.Yellow : C.Muted, a), 1.3f)) g.DrawEllipse(pen, ir);
                Draw.Center(g, fBadge, "i", C.A(on ? C.Ink : Color.White, a), new RectangleF(ir.X, ir.Y + 0.5f, ir.Width, ir.Height));
            }

            // ---- sound
            card(2, "SOUND");
            rule(2, 3);
            Action<string, int, string, int> slider = (id, row, label, v) =>
            {
                name(2, row, label, null);
                var r = gb[id]; var tr = SliderTrack(r);
                float h; if (!btnHover.TryGetValue(id, out h)) btnHover[id] = h = 0;
                using (var p = Draw.RR(tr, 4)) using (var b = new SolidBrush(C.A(C.Panel2, a))) g.FillPath(b, p);
                var fr = new RectangleF(tr.X, tr.Y, Math.Max(8, tr.Width * v / 100f), tr.Height);
                using (var p = Draw.RR(fr, 4)) using (var b = new SolidBrush(C.A(v == 0 ? C.Muted : C.Yellow, a))) g.FillPath(b, p);
                float kx = tr.X + tr.Width * v / 100f, ky = tr.Y + tr.Height / 2, kr = 9 + 2 * h;
                using (var b = new SolidBrush(C.A(Cream, a))) g.FillEllipse(b, kx - kr, ky - kr, kr * 2, kr * 2);
                using (var pen = new Pen(C.A(C.Yellow, a), 2f)) g.DrawEllipse(pen, kx - kr, ky - kr, kr * 2, kr * 2);
                Draw.Right(g, fLabel, v == 0 ? "OFF" : v + "%", C.A(v == 0 ? C.Muted : Color.White, a), r.Right - 2, r.Y + (r.Height - fLabel.LineH) / 2);
            };
            slider("g:sfx", 0, "Sound effects", 100 - prefs.SfxCut);
            slider("g:mus", 1, "Music", 100 - prefs.MusicCut);
            if (music != null && music.IsPlaylist)
            {
                // their own mix from data\music: shuffle on or off, and skip to the next track
                name(2, 2, "Launcher music", music.TrackCount + (music.TrackCount == 1 ? " track" : " tracks") + (music.Title != null ? ": " + music.Title : ""));
                Seg(g, "g:music", gb["g:music"], "SHUFFLE", !prefs.MusicNoShuffle, a);
                Btn(g, "g:music0", gb["g:music0"], "NEXT", false, a);
            }
            else
            {
                name(2, 2, "Launcher music", !HasMusic ? "No music file yet" : string.IsNullOrEmpty(prefs.MusicFile) ? "Fibbage 3 lobby music" : "Your own music");
                Btn(g, "g:music", gb["g:music"], "CHOOSE", false, a);
                Btn(g, "g:music0", gb["g:music0"], "RESET", false, a);
            }

            // ---- extras
            card(3, "DISPLAY AND EXTRAS");
            rule(3, 8);
            name(3, 0, "Controller", prefs.PadStyle == 0 ? (PadIsSony ? "PlayStation pad found" : "showing Xbox") : null);
            string[] pads = { "AUTO", "XBOX", "PS" };
            for (int i = 0; i < 3; i++) Seg(g, "g:pad:" + i, gb["g:pad:" + i], pads[i], prefs.PadStyle == i, a);
            name(3, 1, "Launcher size", null);
            string[] tsz = { "TINY", "NORMAL", "BIG", "CHONKY" };
            for (int i = 0; i < 4; i++) Seg(g, "g:ts:" + i, gb["g:ts:" + i], tsz[i], prefs.TextSize == TextSizeAt[i], a);
            name(3, 2, "TV layout", prefs.TvMode == 0 ? (tvOn ? "on: controller in use" : "on with a controller") : null);
            string[] tvs = { "AUTO", "ALWAYS", "NEVER" };
            for (int i = 0; i < 3; i++) Seg(g, "g:tv:" + i, gb["g:tv:" + i], tvs[i], prefs.TvMode == i, a);
            toggle("motion", 3, 3, "Fewer animations", prefs.LessMotion);
            toggle("jump", 3, 4, "Goodbye kiss", !prefs.NoGoodbyeJump);
            toggle("g:fam", 3, 5, "Hide NSFW games", prefs.FamilyFriendly);
            toggle("g:gpu", 3, 6, "Hardware acceleration", CardOnForSettings);
            toggle("g:remote", 3, 7, "Phone remote", prefs.PhoneRemote);
            if (prefs.PhoneRemote) { string rs = RemoteNote(); if (rs != null) { var ctl = CardCtl(3, 7); Draw.Right(g, fCaption2, rs, C.A(C.Yellow, a), ctl.Right - 92, ctl.Y + (ctl.Height - fCaption2.LineH) / 2); } }
            if (noGpu && this.card == null) { var ctl = CardCtl(3, 6); Draw.Right(g, fCaption2, "no graphics card found", C.A(C.Muted, a), ctl.Right - 92, ctl.Y + (ctl.Height - fCaption2.LineH) / 2); }
            if (gamesInfoHover) DrawGamesInfo(g, a);
            if (prefs.PhoneRemote && (remoteQrHover || (padNav && setFocus == "g:remote")) && RemoteNote() != null) DrawRemoteQr(g, a);
        }

        // ---- Phone remote: a QR code to scan, which opens the remote and connects it with the code in one go
        bool remoteQrHover; Bitmap remoteQr; string remoteQrKey;
        void DrawRemoteQr(Gfx g, float a)
        {
            var ctl = CardCtl(3, 7);
            const float w = 270, pad = 16, qs = 168;
            string addr = poll.Url.Substring(7) + "/r", code = poll.RemoteCode;
            float h = pad + fLabel.LineH + 10 + qs + 12 + fChip.LineH + 2 + fCaption2.LineH + pad;
            var r = new RectangleF(ctl.Right - w, ctl.Y - h - 8, w, h);
            using (var p = Draw.RR(Draw.Grow(r, 1.02f), 16)) using (var b = new SolidBrush(C.A(C.T(Color.FromArgb(90, 0, 0, 0)), a))) g.FillPath(b, p);
            using (var p = Draw.RR(r, 14))
            {
                using (var b = new SolidBrush(C.A(C.T(Color.FromArgb(48, 36, 88)), a))) g.FillPath(b, p);
                using (var pen = new Pen(C.A(C.Yellow, a), 1.4f)) g.DrawPath(pen, p);
            }
            Draw.Center(g, fLabel, "SCAN TO CONNECT A PHONE", C.A(C.Yellow, a), new RectangleF(r.X, r.Y + pad, r.Width, fLabel.LineH));
            var sq = new RectangleF(r.X + (r.Width - qs) / 2, r.Y + pad + fLabel.LineH + 10, qs, qs);
            using (var p = Draw.RR(sq, 10)) using (var b = new SolidBrush(C.A(Color.White, a))) g.FillPath(b, p);
            string url = poll.Url + "/r#" + code, key = url + "|" + scale;
            if (remoteQr == null || remoteQrKey != key) { if (remoteQr != null) remoteQr.Dispose(); remoteQr = MakeQr(url, qs - 16); remoteQrKey = key; }
            if (remoteQr != null) Draw.ImageAt(g, remoteQr, (float)Math.Round(sq.X + (sq.Width - remoteQr.Width / scale) / 2), (float)Math.Round(sq.Y + (sq.Height - remoteQr.Height / scale) / 2), a);
            float y = sq.Bottom + 12;
            Draw.Center(g, fChip, addr, C.A(Color.White, a), new RectangleF(r.X, y, r.Width, fChip.LineH));
            Draw.Center(g, fCaption2, "or open that address and type " + code, C.A(C.Soft, a), new RectangleF(r.X, y + fChip.LineH + 2, r.Width, fCaption2.LineH));
        }

        RectangleF GamesInfoR { get { var c = CardR(1); float tw = Draw.W(null, fLabel, "YOUR GAMES"); return new RectangleF(c.X + 16 + tw + 8, c.Y + 12 + fLabel.LineH / 2 - 8.5f, 17, 17); } } // just after the card title, centered on it
        bool gamesInfoHover;
        static readonly string[] GamesInfoLines =
        {
            "Each pack is found by its own game file (like \"The Jackbox Party Pack 3.exe\"), so the folder names do not matter.",
            "It looks in the games folder set here, next to the launcher, and in every Steam library, up to 3 folders deep.",
            "Packs you add in Library keep the game file you picked for them.",
            "Your covers, game pictures, music, play history and settings live in the data folder next to the launcher. Move the launcher folder and they all come along.",
        };
        void DrawGamesInfo(Gfx g, float a)
        {
            var ir = GamesInfoR;
            const float w = 400, pad = 14;
            float lineGap = 6, y = pad + fLabel.LineH + 8, textW = w - pad * 2 - 14;
            var heights = new List<float>();
            foreach (var l in GamesInfoLines) { float hh = Draw.BlockHeight(fCaption2.F, l, textW, 200); heights.Add(hh); y += hh + lineGap; }
            float h = y + pad - lineGap;
            var r = new RectangleF(ir.X - 20, ir.Y - h - 10, w, h); // above the (i), over the card above it
            using (var p = Draw.RR(Draw.Grow(r, 1.02f), 14)) using (var b = new SolidBrush(C.A(C.T(Color.FromArgb(90, 0, 0, 0)), a))) g.FillPath(b, p);
            using (var p = Draw.RR(r, 12))
            {
                using (var b = new SolidBrush(C.A(C.T(Color.FromArgb(48, 36, 88)), a))) g.FillPath(b, p);
                using (var pen = new Pen(C.A(C.Yellow, a), 1.4f)) g.DrawPath(pen, p);
            }
            Draw.Txt(g, fLabel, "HOW YOUR GAMES ARE FOUND", C.A(C.Yellow, a), r.X + pad, r.Y + pad);
            float yy = r.Y + pad + fLabel.LineH + 8;
            for (int i = 0; i < GamesInfoLines.Length; i++)
            {
                using (var b = new SolidBrush(C.A(C.Yellow, a))) g.FillEllipse(b, r.X + pad, yy + 6, 5, 5);
                Draw.Block(g, fCaption2.F, GamesInfoLines[i], C.A(C.T(Color.FromArgb(235, 230, 255)), a), r.X + pad + 14, yy, textW, heights[i] + 2);
                yy += heights[i] + lineGap;
            }
        }

        void UpdateSettingsControls()
        {
            bool show = settingsOpen && settingsAnim > 0.97f && !(oskOpen && oskTarget != null) && !quitAsk && tourStep < 0 && (settingsTab == 0 || settingsTab == 2); // none during the tour: they would take clicks past it
            if (tbName == null) return;
            if (!show)
            {
                // safety: a text box left showing while it should not be (seen at full screen) is hidden and wiped
                bool stray = false;
                foreach (var tb in AllBoxes) if (tb.Visible) { stray = true; break; }
                if (stray && !controlsShown) { ActiveControl = null; Focus(); foreach (var tb in AllBoxes) tb.Visible = false; RepaintAll(); }
            }
            int boxSet = settingsTab * 2 + (steamChoices != null ? 1 : 0); // which boxes: the page, and whether the Steam choices hide the lower ones
            if (show == controlsShown && (!show || controlsTab == boxSet)) return;
            bool tabChanged = show && controlsShown && controlsTab != boxSet; // Library to Edit Game or back: other boxes
            controlsShown = show; controlsTab = boxSet;
            if (tabChanged) { ActiveControl = null; Focus(); }
            if (!show) { ActiveControl = null; Focus(); }
            foreach (var tb in AllBoxes) tb.Visible = false;
            if (!show) { ActiveControl = null; RepaintAll(); return; }
            // the boxes are real windows that Windows draws at once: the page under them is drawn first, or they came up
            // for a moment on top of the page before (seen going from General to Library)
            if (tabChanged || forceFull) RepaintAll();
            LayoutTextBoxes();
            foreach (var tb in Visibles) tb.Visible = true;
            ActiveControl = null; Focus(); // no box takes the typing until it is clicked (or picked with the controller)
        }

        // the whole window is drawn again right away and once more a moment later: the text boxes are real Windows
        // controls, and where one had just been hidden its last picture could stay on screen (seen at full screen)
        double gdiUntil; // a text box was just hidden: drawn the old way for a moment, which always covers where it was
        void RepaintAll() { RepaintAll(700); }
        // gdiMs: how long the plain (slower) drawing is used, so no pixels of the hidden boxes stay behind
        void RepaintAll(int gdiMs)
        {
            if (card != null && gdiMs > 90) gdiMs = 90; // on Direct2D, 1-2 GDI frames clear hidden TextBox pixels without 700ms CPU stutter
            gdiUntil = clock.Elapsed.TotalMilliseconds + gdiMs;
            forceFull = true; FullFor(400); Invalidate(true);
            if (card == null)
            {
                Update();
                var t2 = new System.Windows.Forms.Timer { Interval = 90 };
                t2.Tick += delegate { t2.Stop(); t2.Dispose(); if (IsDisposed) return; forceFull = true; FullFor(300); Invalidate(true); };
                t2.Start();
            }
        }
        // a header button is still easing in or out of its hover look: drawn at the full frame rate even in plain mode
        // (at 30 frames a second, on top of full screen pacing, the hover looked laggy)
        float headerHoverSig; bool tileLookChanged;
        // Less motion (and the plain mode for slow PCs): header buttons switch to their hover look at once.
        // A fade there, drawn at the low idle rate, looked laggy and could stop halfway.
        float HoverK(float k) { return lite ? 1f : k; }
        static bool Mid01(float v) { return v > 0.002f && v < 0.998f; }
        bool HeaderHoverMoving
        {
            get
            {
                return Mid01(gearHover) || Mid01(sfxHover) || Mid01(pollHover) || Mid01(musicHover) || Mid01(searchHover) || Mid01(minHover) || Mid01(fullHover) || Mid01(closeHover);
            }
        }
        void OpenSettings()
        {
            // Settings opens on the tab it was left on (General the first time). Editing one game is not a tab of its
            // own, so leaving from there comes back to Library
            if (settingsTab == 2) { settingsTab = 0; editGame = null; }
            panelSnapStale = true; searchFocused = false; settingsMsg = null; setFocus = padNav ? "tab:" + settingsTab : null;
            if (oskOpen) { oskOpen = false; oskTarget = null; }
            hoverTile = -1; overGear = false; overMusic = overSearch = false;
            DropSnapshot(); // made only if the processor draws Settings (on the card the launcher is drawn live under it)
            settingsOpen = true;
            try { PrefillNewPack(); } catch (Exception ex) { Paths.Log(ex, "prefill new pack"); }
            Invalidate();
        }

        void CloseSettings()
        {
            settingsOpen = false; overBtn = null; setFocus = null;
            if (oskOpen && oskTarget != null) { oskOpen = false; oskTarget = null; }
            // focus leaves the text boxes before they hide: hiding the one being typed in moved Windows' focus
            // to the next box, which selected all of its text
            ActiveControl = null; Focus();
            bool boxesUp = AllBoxes.Any(tb => tb.Visible);
            foreach (var tb in AllBoxes) tb.Visible = false;
            controlsShown = false;
            // only when a text box was really on screen: the safe (slower) drawing for a moment, so none of it stays.
            // Doing it every time made closing Settings stutter at full screen.
            // Closing animates at full screen size, so the plain drawing is kept to the first frames only: for its whole
            // 0.7 s it made leaving Settings (Library and Edit Game, the pages with boxes) stutter at full screen
            if (boxesUp) RepaintAll(fullscreen ? 120 : 700); else { FullFor(400); Invalidate(); }
        }

        // Less motion: no confetti, twinkles or chasing bulbs, no hops from the box guy, and a calmer frame rate
        void ToggleMotion()
        {
            prefs.LessMotion = !prefs.LessMotion; prefs.Save();
            DropLayers(); toolCacheKey = null; FullFor(300);
            Msg(prefs.LessMotion ? "Fewer animations: no confetti, twinkles or bouncing, and moves happen almost at once." : "All animations are back.", true);
        }

        void ToggleJump()
        {
            prefs.NoGoodbyeJump = !prefs.NoGoodbyeJump; prefs.Save();
            Msg(prefs.NoGoodbyeJump ? "Goodbye kiss off: no box guy when you leave." : "Goodbye kiss on: the box guy jumps at you when you leave.", true);
        }

        void Msg(string text, bool ok) { settingsMsg = text; settingsMsgOk = ok; settingsDirty = true; GuyReact(ok); }

        // ---- Settings with a controller: everything gets a highlight, the D-pad moves it, A presses it,
        // and text boxes open the on-screen keyboard
        string setFocus;
        List<KeyValuePair<string, RectangleF>> SettingsFocusables()
        {
            var l = new List<KeyValuePair<string, RectangleF>>();
            if (settingsTab == 1 || settingsTab == 2 || settingsTab == 3 || settingsTab == 4)
            {
                foreach (var b in SettingsButtons()) l.Add(b);
                return l;
            }
            l.Add(new KeyValuePair<string, RectangleF>("f:name", FName));
            l.Add(new KeyValuePair<string, RectangleF>("f:exe", FExe));
            l.Add(new KeyValuePair<string, RectangleF>("f:steam", FSteam));
            l.Add(new KeyValuePair<string, RectangleF>("f:desc", FDesc));
            foreach (var b in SettingsButtons()) if (!b.Key.StartsWith("row:") && !b.Key.StartsWith("rm:") && !b.Key.StartsWith("rs:")) l.Add(b);
            var es = Entries();
            for (int i = 0; i < es.Count; i++)
            {
                var r = RowRect(i); // every row, also ones scrolled out of the list (moving onto one scrolls it in)
                l.Add(new KeyValuePair<string, RectangleF>("row:" + es[i].Key, new RectangleF(r.X, r.Y, r.Width - 40, r.Height)));
                l.Add(new KeyValuePair<string, RectangleF>((es[i].Hidden ? "rs:" : "rm:") + es[i].Key, new RectangleF(r.Right - 32, r.Y + 9, 26, 26)));
            }
            return l;
        }

        bool SettingsPadKey(Keys k)
        {
            var all = SettingsFocusables();
            int at = setFocus == null ? -1 : all.FindIndex(x => x.Key == setFocus);
            if (at < 0) { setFocus = "f:name"; Sfx.Play("hover"); settingsDirty = true; return k != Keys.Escape; }
            var cur = all[at].Value; float cx = cur.X + cur.Width / 2, cy = cur.Y + cur.Height / 2;
            if (k == Keys.Enter || k == Keys.Space) { SettingsActivate(setFocus); return true; }
            if ((k == Keys.Left || k == Keys.Right) && (setFocus == "g:sfx" || setFocus == "g:mus")) { NudgeSlider(setFocus, k == Keys.Right ? 10 : -10); return true; }
            if (settingsTab == 4 && (k == Keys.Left || k == Keys.Right) && setFocus.StartsWith("th:"))
            {
                int ti;
                if (int.TryParse(setFocus.Substring(3), out ti))
                {
                    int dir = k == Keys.Right ? 1 : -1;
                    setFocus = "th:" + ThemeMod(ti + dir);
                    FlipTheme(dir);
                    return true;
                }
            }
            if (k != Keys.Left && k != Keys.Right && k != Keys.Up && k != Keys.Down) return false;
            string best = null; float bd = float.MaxValue;
            foreach (var c in all)
            {
                if (c.Key == setFocus) continue;
                var r = c.Value; float x = r.X + r.Width / 2, y = r.Y + r.Height / 2;
                float along, side;
                switch (k)
                {
                    case Keys.Left: along = cur.X - r.Right + 1; side = Math.Abs(y - cy); if (x >= cx) continue; break;
                    case Keys.Right: along = r.X - cur.Right + 1; side = Math.Abs(y - cy); if (x <= cx) continue; break;
                    case Keys.Up: along = cur.Y - r.Bottom + 1; side = Math.Abs(x - cx); if (y >= cy) continue; break;
                    default: along = r.Y - cur.Bottom + 1; side = Math.Abs(x - cx); if (y <= cy) continue; break;
                }
                // up and down go to the nearest row first: a narrower control just below (Launcher size's four
                // buttons under Controller's three) must not lose to a same-width one two rows down
                float d = Math.Max(0, along) * (k == Keys.Up || k == Keys.Down ? 3f : 1f) + side * 2.2f;
                if (d < bd) { bd = d; best = c.Key; }
            }
            if (best != null)
            {
                setFocus = best; Sfx.Play("hover"); settingsDirty = true;
                // keep a pack row in view
                if (best.StartsWith("row:") || best.StartsWith("rm:") || best.StartsWith("rs:"))
                {
                    var r = all.First(x => x.Key == best).Value;
                    if (r.Y < ListR.Y) listScroll -= ListR.Y - r.Y + 4;
                    else if (r.Bottom > ListR.Bottom) listScroll += r.Bottom - ListR.Bottom + 4;
                    listScroll = Math.Max(0, Math.Min(MaxListScroll(Entries().Count), listScroll));
                }
            }
            return true;
        }

        void SettingsActivate(string id)
        {
            if (GameEditAction(id) || GeneralAction(id)) { settingsDirty = true; panelSnapStale = true; return; }
            // the text fields (picked with a controller): the on-screen keyboard, or the folder picker for the exe
            if (id == "f:name") OpenOsk(tbName);
            else if (id == "f:exe") BrowseFolder();
            else if (id == "f:steam") OpenOsk(tbSteam);
            else if (id == "f:desc") OpenOsk(tbDesc);
            else if (id == "f:games") OpenOsk(tbGames);
            else SettingsButton(id);
            Sfx.Play("click"); settingsDirty = true;
        }

        // what a Settings button does, the same for a click and for A on a controller (SettingsClick, SettingsActivate)
        void SettingsButton(string id)
        {
            if (id == "close") CloseSettings();
            else if (id == "jump") ToggleJump();
            else if (id == "motion") ToggleMotion();
            else if (id == "browse") BrowseFolder();
            else if (id == "scan") ScanNow();
            else if (id == "steam") FetchSteam();
            else if (id == "img") ChooseImage();
            else if (id == "imgauto") { pendingCover = null; Msg("Cover set to automatic.", true); }
            else if (id == "save") SavePack();
            else if (id == "cancel") { ClearForm(); Msg("Stopped editing. The form is ready for a new pack.", true); }
            else if (id == "reset") ResetBuiltin();
            else if (id == "clear") { ClearForm(); Msg("Cleared. Ready for another game.", true); }
            else if (id == "sc:none") PickSteamChoice(-1);
            else if (id.StartsWith("sc:")) { int si; if (int.TryParse(id.Substring(3), out si)) PickSteamChoice(si); }
            else if (id == "eg:add") AddGameToPack();
            else if (id.StartsWith("egx:")) { int gi; if (int.TryParse(id.Substring(4), out gi)) RemoveRowGame(gi); }
            else if (id.StartsWith("eg:")) { int gi; if (int.TryParse(id.Substring(3), out gi)) EditRowGame(gi); }
            else if (id.StartsWith("row:")) BeginEdit(id.Substring(4));
            else if (id.StartsWith("rm:")) RemoveEntry(id.Substring(3));
            else if (id.StartsWith("rs:")) RestoreEntry(id.Substring(3));
        }

        void DrawSettingsFocus(Gfx g)
        {
            if (setFocus == null || !padNav || oskOpen) return;
            var f = SettingsFocusables().FirstOrDefault(x => x.Key == setFocus);
            if (f.Key == null) { setFocus = null; return; }
            var r = f.Value;
            int fti; // a swatch: the ring goes round the swatch itself (what it reaches is bigger, see ThemeSwatchHitR)
            if (setFocus.StartsWith("th:") && int.TryParse(setFocus.Substring(3), out fti) && fti >= 0 && fti < C.Themes.Length) { r = ThemeCardR(fti); if (fti == ThemeShown()) r.Y -= 3; r.Inflate(3, 3); }
            if ((setFocus.StartsWith("row:") || setFocus.StartsWith("rm:") || setFocus.StartsWith("rs:")) && (r.Bottom < ListR.Y || r.Y > ListR.Bottom)) return;
            float pulse = 0.65f + 0.35f * (float)Math.Sin(clock.Elapsed.TotalSeconds * 6);
            bool round = setFocus == "close" || setFocus.StartsWith("rm:") || setFocus.StartsWith("rs:");
            using (var pen = new Pen(C.A(C.Yellow, pulse), 2.5f))
            {
                if (round) { r.Inflate(0.9f, 0.9f); g.DrawEllipse(pen, r); }
                else
                {
                    // pills get a pill-shaped ring; cards and rows (a theme card, a list row) keep their own corners
                    float rad = setFocus.StartsWith("f:") || setFocus.StartsWith("row:") ? 10 : setFocus.StartsWith("th:") ? 9 : r.Height > 44 ? 10 : r.Height / 2;
                    using (var path = Draw.Hug(r, rad, 2.5f)) g.DrawPath(pen, path);
                }
            }
            settingsDirty = true; // keep the ring pulsing
        }

        bool singleFilled;
        void ClearForm()
        {
            autoSteamId = null;
            foreach (var tb in new[] { tbName, tbExe, tbSteam, tbDesc, tbGames }) tb.Text = "";
            tbFolder.Text = "";
            pendingCover = null; editKey = null; editingPack = null; previewKey = null; coverFromSteam = false; rowFromText = false; steamFor = null; steamForLink = null; steamChoices = null;
        }

        void SettingsClick(PointF pt)
        {
            if (!ModalR.Contains(pt)) { CloseSettings(); return; }
            var id = SettingsButtonAt(pt);
            if (id == null) return;
            if (GameEditAction(id) || GeneralAction(id)) { settingsDirty = true; panelSnapStale = true; return; }
            SettingsButton(id);
        }

        void BeginEdit(string key)
        {
            if (key.StartsWith("fd:")) { AnswerFound(int.Parse(key.Substring(3)), true); return; }
            var e = Entries().FirstOrDefault(x => x.Key == key);
            if (e == null) return;
            if (e.Hidden) { Msg("This pack is hidden. Click + to bring it back first.", false); return; }
            var p = e.P; if (p == null) return;
            editKey = key; editingPack = p; previewKey = null;
            {
                var esl = Entries(); int ix = esl.FindIndex(x => x.Key == key);
                if (ix >= 0)
                {
                    float top = ix * (RowH + RowGap), bot = top + RowH;
                    if (top - 3 < listScroll) listScroll = Math.Max(0, top - 3);
                    else if (bot + 3 > listScroll + ListR.Height) listScroll = bot + 3 - ListR.Height;
                    listScroll = Math.Max(0, Math.Min(MaxListScroll(esl.Count), listScroll));
                }
            }
            tbName.Text = p.Name;
            string exe = ExePath(p);
            try { exe = Path.GetFullPath(exe); } catch { }
            tbExe.Text = exe;
            tbFolder.Text = Path.GetDirectoryName(exe);
            tbSteam.Text = p.Steam ?? "";
            tbDesc.Text = p.Desc ?? "";
            tbGames.Text = string.Join("\r\n", p.Games.Select(x => x.Name + (string.IsNullOrEmpty(x.Desc) ? "" : " - " + x.Desc)).ToArray());
            pendingCover = string.IsNullOrEmpty(p.CoverPath) ? null : ResolvePath(p.CoverPath); coverFromSteam = false; steamChoices = null;
            steamFor = SteamForKey(); steamForLink = tbSteam.Text.Trim(); rowFromText = false; // the pack's link belongs to its game as it is now
            Msg("Editing " + p.Name + ". Change anything, then save.", true);
        }

        // a new game file: everything in the form is for the old game, so it starts over from this one. The name comes
        // from the game's folder (more readable than most exe names), skipping folders like bin or x64; CHECK fills the rest
        void GuessName(string exe)
        {
            if (exe == null) return;
            string nm = null;
            try
            {
                var dir = new DirectoryInfo(Path.GetDirectoryName(exe));
                var plain = new[] { "bin", "bin64", "bin32", "x64", "x86", "win64", "win32", "binaries", "game", "games", "release", "retail", "build" };
                while (dir != null && plain.Contains(dir.Name.ToLowerInvariant())) dir = dir.Parent;
                if (dir != null && dir.Parent != null) nm = dir.Name;
            }
            catch { }
            tbName.Text = nm ?? Path.GetFileNameWithoutExtension(exe);
            tbSteam.Text = ""; tbDesc.Text = ""; tbGames.Text = "";
            pendingCover = null; coverFromSteam = false; previewKey = null;
            steamFor = null; steamForLink = null; steamChoices = null; rowFromText = true;
        }

        // "GTAVEnhanced" -> "GTAV Enhanced", "GTA5_Enhanced" -> "GTA 5 Enhanced", "persona4golden" stays as it is
        static string SplitWords(string s)
        {
            if (string.IsNullOrEmpty(s)) return s;
            s = System.Text.RegularExpressions.Regex.Replace(s, "(?i)([_\\-\\. ]?(x64|x86|win64|win32|shipping|launcher))+$", ""); // build words on the end of exe names
            s = System.Text.RegularExpressions.Regex.Replace(s, "[_\\-\\.]+", " ");
            s = System.Text.RegularExpressions.Regex.Replace(s, "([a-z])([A-Z])", "$1 $2");
            s = System.Text.RegularExpressions.Regex.Replace(s, "([A-Z])([A-Z][a-z]{2,})", "$1 $2");
            s = System.Text.RegularExpressions.Regex.Replace(s, "([A-Za-z])([0-9])", "$1 $2");
            s = System.Text.RegularExpressions.Regex.Replace(s, "([0-9])([A-Za-z])", "$1 $2");
            return System.Text.RegularExpressions.Regex.Replace(s, "\\s+", " ").Trim();
        }
        // a Steam app ID the game's own files give: steam_appid.txt beside the exe (or a few folders up), or the Steam
        // library record (appmanifest) whose install folder holds the exe
        static string LocalSteamId(string exe)
        {
            try
            {
                var dir = new DirectoryInfo(Path.GetDirectoryName(Path.GetFullPath(exe)));
                for (int up = 0; dir != null && up < 4; up++, dir = dir.Parent)
                {
                    string f = Path.Combine(dir.FullName, "steam_appid.txt");
                    if (File.Exists(f)) { var m = System.Text.RegularExpressions.Regex.Match(File.ReadAllText(f), "\\d+"); if (m.Success) return m.Value; }
                    // ...\steamapps\common\<game>: the matching appmanifest_<id>.acf in steamapps
                    if (dir.Parent != null && dir.Parent.Name.Equals("common", StringComparison.OrdinalIgnoreCase) && dir.Parent.Parent != null)
                        foreach (var acf in Directory.GetFiles(dir.Parent.Parent.FullName, "appmanifest_*.acf"))
                        {
                            string t = File.ReadAllText(acf);
                            var inst = System.Text.RegularExpressions.Regex.Match(t, "\"installdir\"\\s+\"([^\"]+)\"");
                            var id = System.Text.RegularExpressions.Regex.Match(t, "\"appid\"\\s+\"(\\d+)\"");
                            if (inst.Success && id.Success && inst.Groups[1].Value.Equals(dir.Name, StringComparison.OrdinalIgnoreCase)) return id.Groups[1].Value;
                        }
                }
            }
            catch { }
            return null;
        }

        // the Steam store page for what is in the form, looked up by the pack name, then the exe's name. Only a title with
        // the same name (spaces, case and signs aside) counts, so a near miss never fills in the wrong game
        void FindOnSteam(bool asked)
        {
            if (fetching) return;
            string nm = tbName.Text.Trim(), ex = tbExe.Text.Trim();
            // 1) the game says it itself: steam_appid.txt next to it, or Steam's own record of the folder it installed
            string own = ex.Length > 0 ? LocalSteamId(ex) : null;
            if (own != null)
            {
                tbSteam.Text = "https://store.steampowered.com/app/" + own; steamFor = SteamForKey(); steamForLink = null;
                Msg("Found its Steam ID in the game's folder.", true);
                FetchSteam();
                return;
            }
            // 2) names to search with, best first: the exe's own product name, the pack name, then both split into words
            // ("GTAVEnhanced" -> "GTAV Enhanced", "GTA5_Enhanced" -> "GTA 5 Enhanced")
            var names = new List<string>();
            Action<string> addName = x => { if (!string.IsNullOrWhiteSpace(x) && x.Trim().Length > 1 && !names.Any(n => Search.Norm(n) == Search.Norm(x) && n.Contains(" ") == x.Contains(" "))) names.Add(x.Trim()); };
            if (ex.Length > 0) { try { var vi = FileVersionInfo.GetVersionInfo(ex); addName(vi.ProductName); addName(vi.FileDescription); } catch { } }
            addName(nm); addName(SplitWords(nm));
            if (ex.Length > 0) { try { string en = Path.GetFileNameWithoutExtension(ex); addName(en); addName(SplitWords(en)); } catch { } }
            names = names.Take(6).ToList();
            if (names.Count == 0) { if (asked) Msg("Type the pack name or pick its exe first, or paste its Steam link.", false); return; }
            fetching = true; Msg("Looking for it on Steam...", true);
            new System.Threading.Thread(() =>
            {
                string hit = null, hitName = null; bool failed = false; var options = new List<KeyValuePair<string, string>>();
                try
                {
                    using (var wc = new WebGet())
                        foreach (var n in names)
                        {
                            wc.Headers["User-Agent"] = "Mozilla/5.0";
                            string sj = wc.DownloadString("https://store.steampowered.com/api/storesearch/?term=" + Uri.EscapeDataString(n) + "&l=english&cc=US");
                            int fromThis = 0;
                            foreach (var r in SteamInfo.SearchResults(sj))
                            {
                                if (Search.Norm(r.Value) == Search.Norm(n) || Search.Norm(r.Value) == Search.Norm("The Jackbox " + n)) { hit = r.Key; hitName = r.Value; break; }
                                // no exact match: offered to choose from, the top few of each name, so one search cannot fill the list alone
                                if (fromThis < 3 && options.Count < 5 && !options.Any(o => o.Key == r.Key)) { options.Add(r); fromThis++; }
                            }
                            if (hit != null) break;
                        }
                }
                catch (Exception e) { failed = true; Paths.Log(e, "find on steam"); }
                try
                {
                    BeginInvoke(new Action(() =>
                    {
                        fetching = false;
                        if (hit == null)
                        {
                            if (failed && options.Count == 0) Msg("Could not reach Steam. Check the internet connection, or paste the Steam link.", false);
                            else if (options.Count == 0) Msg("Steam found nothing by that name. Paste its Steam link instead.", false);
                            else { steamChoices = options; Msg("Which one is it? Pick it below.", true); settingsDirty = true; panelSnapStale = true; }
                            return;
                        }
                        if (tbSteam.Text.Trim().Length > 0 && !asked) return; // a link was typed meanwhile
                        tbSteam.Text = "https://store.steampowered.com/app/" + hit; steamFor = SteamForKey();
                        Msg("Found " + hitName + " on Steam.", true);
                        FetchSteam(); // and its description, games and cover
                    }));
                }
                catch { }
            }) { IsBackground = true }.Start();
        }

        // one button: pick the pack folder; only if the game exe is unclear, pick the exe in that folder
        void BrowseFolder()
        {
            using (var d = new FolderBrowserDialog { Description = "Pick the folder that has the game", ShowNewFolderButton = false })
            {
                try { d.SelectedPath = Directory.Exists(tbFolder.Text) ? tbFolder.Text : baseDir; } catch { }
                if (d.ShowDialog(this) != DialogResult.OK) return;
                tbFolder.Text = d.SelectedPath;
                previewKey = null;
                var exe = Catalog.FindExeSure(d.SelectedPath);
                if (exe != null)
                {
                    tbExe.Text = exe;
                    tbFolder.Text = Path.GetDirectoryName(exe);
                    GuessName(exe);
                    Msg("New game file: the form starts over. CHECK fills in the details from Steam.", true);
                    return;
                }
                Msg("Pick the game exe in that folder.", true);
                ChooseExe();
                if (tbExe.Text.Trim().Length > 0 && File.Exists(tbExe.Text.Trim())) Msg("Got it. Check the details, then save.", true);
            }
        }

        void ChooseExe()
        {
            using (var d = new OpenFileDialog { Filter = "Game (*.exe)|*.exe", Title = "Pick the game exe" })
            {
                try { if (Directory.Exists(tbFolder.Text)) d.InitialDirectory = tbFolder.Text; } catch { }
                if (d.ShowDialog(this) != DialogResult.OK) return;
                tbExe.Text = d.FileName;
                tbFolder.Text = Path.GetDirectoryName(d.FileName);
                GuessName(d.FileName);
                settingsMsg = null; previewKey = null;
            }
        }

        void ChooseImage()
        {
            using (var d = new OpenFileDialog { Filter = "Images (*.jpg, *.png)|*.jpg;*.jpeg;*.png;*.bmp", Title = "Pick a cover image, 460 x 215 looks best" })
            {
                try { if (Directory.Exists(tbFolder.Text)) d.InitialDirectory = tbFolder.Text; } catch { }
                if (d.ShowDialog(this) != DialogResult.OK) return;
                pendingCover = d.FileName; coverFromSteam = false;
                settingsMsg = null;
            }
        }

        string RelOrAbs(string path)
        {
            try
            {
                var full = Path.GetFullPath(path).TrimEnd('\\', '/');
                var root = Path.GetFullPath(baseDir).TrimEnd('\\', '/');
                if (full.Equals(root, StringComparison.OrdinalIgnoreCase)) return "";
                if (full.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) return full.Substring(root.Length + 1);
                return full;
            }
            catch { return path; }
        }

        bool IsEditing(Pack p)
        {
            if (editKey == null) return false;
            if (editKey.StartsWith("b:")) return !p.Custom && p.BuiltinKey == editKey.Substring(2);
            return p.Custom && "c:" + p.CustomIndex == editKey;
        }

        void SavePack()
        {
            string name = tbName.Text.Trim(), folder = tbFolder.Text.Trim(), exe = tbExe.Text.Trim();
            if (exe.Length == 0 && Directory.Exists(folder)) exe = Catalog.FindExe(folder) ?? "";
            if (exe.Length > 0 && !Path.IsPathRooted(exe)) exe = Path.Combine(folder.Length > 0 ? folder : baseDir, exe);
            if (name.Length == 0) { Msg("Give the pack a name first.", false); return; }
            if (exe.Length == 0 || !File.Exists(exe)) { Msg("Could not find the game exe. Use Browse or Choose.", false); return; }
            if (packs.Any(p => p.Name.Equals(name, StringComparison.OrdinalIgnoreCase) && !IsEditing(p))) { Msg("A pack with that name is already in the collection.", false); return; }

            var games = new List<CustomGame>();
            foreach (var raw in tbGames.Text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var line = raw.Trim(); if (line.Length == 0) continue;
                int dash = line.IndexOf(" - ", StringComparison.Ordinal);
                games.Add(dash > 0 ? new CustomGame { Name = line.Substring(0, dash).Trim(), Desc = line.Substring(dash + 3).Trim() } : new CustomGame { Name = line, Desc = "" });
            }
            // no game list: it is one game on its own (a standalone, or any game players add), so the list is made for players:
            // its own name, with the first sentence of the description as its one-liner
            if (games.Count == 0) games.Add(new CustomGame { Name = name, Desc = SteamInfo.OneLiner(tbDesc.Text.Trim()) ?? "" });
            // one game on its own with no line of its own takes the first sentence of the description, like the built-in
            // standalone games; with no description either, it stays blank (the game itself is still there)
            else if (games.Count == 1 && string.IsNullOrWhiteSpace(games[0].Desc)) games[0].Desc = SteamInfo.OneLiner(tbDesc.Text.Trim()) ?? "";
            string steam = tbSteam.Text.Trim();
            if (steam.Length > 0 && !steam.StartsWith("http", StringComparison.OrdinalIgnoreCase)) steam = "https://" + steam;

            string coverKey = editKey != null && editKey.StartsWith("b:") ? "builtin_" + editKey.Substring(2) : "pack_" + Search.Norm(name);
            string storedCover = pendingCover != null ? StoreCover(pendingCover, coverKey) ?? pendingCover : null;
            if (storedCover == null)
            {
                var header = Catalog.FindHeader(Path.GetDirectoryName(exe));
                if (header != null) StoreCover(header, coverKey); // remembered automatically, used if the folder disappears
            }
            var cp = new CustomPack
            {
                Name = name, Folder = RelOrAbs(Path.GetDirectoryName(exe)), Exe = Path.GetFileName(exe),
                Cover = storedCover, Steam = steam, Desc = tbDesc.Text.Trim(), Games = games
            };
            string done;
            if (editKey == null) { custom.Add(cp); addedThisSession.Add(name); done = "Added " + name + "! Close Settings to see it."; }
            else if (editKey.StartsWith("c:"))
            {
                int i = int.Parse(editKey.Substring(2));
                if (i >= 0 && i < custom.Count) custom[i] = cp; else custom.Add(cp);
                done = "Saved your changes to " + name + ".";
            }
            else
            {
                string key = editKey.Substring(2);
                cp.Replaces = key;
                int i = custom.FindIndex(c => c.Replaces == key);
                if (i >= 0) custom[i] = cp; else custom.Add(cp);
                done = "Saved your changes to " + name + ".";
            }
            var err = Catalog.Save(baseDir, custom);
            RebuildPacks(true);
            ClearForm();
            if (err != null) Msg("Changed, but " + err.ToLowerInvariant(), false); else Msg(done, true);
        }

        // a new pack is added to the library first, so its games can be edited like any other's. False if that failed
        bool SaveNewPackFirst()
        {
            if (editKey != null && editingPack != null && !rowFromText) return true;
            string nm = tbName.Text.Trim();
            SavePack();
            var p = packs.FirstOrDefault(x => x.Name.Equals(nm, StringComparison.OrdinalIgnoreCase));
            var en = p == null ? null : Entries().FirstOrDefault(x => x.P == p);
            if (en == null) return false; // the save said why
            BeginEdit(en.Key);
            return true;
        }
        void EditRowGame(int gi)
        {
            if (!SaveNewPackFirst()) return;
            if (gi < 0 || gi >= editingPack.Games.Length) return;
            editReturn = editKey; OpenGameEditor(editingPack, editingPack.Games[gi]);
        }
        // + in the games row: the pack is saved with one more game, then that game opens in Edit Game
        void AddGameToPack()
        {
            if (!SaveNewPackFirst()) return;
            if (!editingPack.Installed) { Msg("Install the pack first: a game can only be added to a pack that is here.", false); return; }
            string nm = "New game"; int k = 2;
            while (editingPack.Games.Any(x => x.Name.Equals(nm, StringComparison.OrdinalIgnoreCase))) nm = "New game " + k++;
            string key = editKey, packName = tbName.Text.Trim();
            tbGames.Text = (tbGames.Text.TrimEnd() + "\r\n" + nm).TrimStart();
            SavePack();
            var p = packs.FirstOrDefault(x => x.Name.Equals(packName, StringComparison.OrdinalIgnoreCase));
            var gm = p == null ? null : p.Games.FirstOrDefault(x => x.Name == nm);
            if (gm == null) return; // the save said why
            editReturn = key; OpenGameEditor(p, gm);
            Msg("Added " + nm + ". Give it a name and the rest, then save.", true);
        }

        void ResetBuiltin()
        {
            if (editKey == null || !editKey.StartsWith("b:")) return;
            string key = editKey.Substring(2);
            custom.RemoveAll(c => c.Replaces == key);
            Catalog.Save(baseDir, custom);
            RebuildPacks(true);
            var b = Data.All().First(x => x.BuiltinKey == key);
            ClearForm();
            Msg(b.Name + " is back to the original.", true);
        }

        void RemoveEntry(string key)
        {
            if (key.StartsWith("fd:")) { AnswerFound(int.Parse(key.Substring(3)), false); return; }
            var e = Entries().FirstOrDefault(x => x.Key == key);
            if (e == null) return;
            if (e.IsCustom)
            {
                string nm = e.Name;
                Confirm3("HIDE OR REMOVE?", "Hide takes " + nm + " off the grid but keeps it in your Library, ready to bring back. Remove takes it off the launcher. The game files stay either way.", "KEEP IT", "HIDE", "REMOVE", () =>
                {
                    int ci = custom.FindIndex(c => c.Name == nm && c.Replaces == null);
                    if (ci < 0) return;
                    custom.RemoveAt(ci);
                    Msg("Removed " + nm + ".", true);
                    if (Detail) { tTarget = 0f; t = 0f; }
                    if (editKey != null) ClearForm();
                    Catalog.Save(baseDir, custom);
                    RebuildPacks(true);
                }, () =>
                {
                    // hidden: off the grid, still in the Library list with a + to bring it back
                    int ci = custom.FindIndex(c => c.Name == nm && c.Replaces == null);
                    if (ci < 0) return;
                    custom[ci].Hidden = true;
                    Msg("Hid " + nm + ". Click + to bring it back.", true);
                    if (Detail) { tTarget = 0f; t = 0f; }
                    if (editKey != null) ClearForm();
                    Catalog.Save(baseDir, custom); entriesCache = null;
                    RebuildPacks(true);
                });
                return;
            }
            else
            {
                int i = custom.FindIndex(c => c.Replaces == e.BuiltinKey);
                if (i >= 0) custom[i].Hidden = true;
                else custom.Add(new CustomPack { Name = e.Name, Replaces = e.BuiltinKey, Hidden = true, Games = new List<CustomGame>() });
                Msg("Hid " + e.Name + ". Click + to bring it back.", true);
            }
            if (Detail) { tTarget = 0f; t = 0f; }
            if (editKey != null) ClearForm();
            Catalog.Save(baseDir, custom);
            RebuildPacks(true);
        }

        void RestoreEntry(string key)
        {
            if (key.StartsWith("c:"))
            {
                int ci; if (!int.TryParse(key.Substring(2), out ci) || ci < 0 || ci >= custom.Count) return;
                custom[ci].Hidden = false;
                Msg("Brought back " + custom[ci].Name + ".", true);
                Catalog.Save(baseDir, custom); entriesCache = null; RebuildPacks(true);
                return;
            }
            if (!key.StartsWith("b:")) return;
            string bk = key.Substring(2);
            int i = custom.FindIndex(c => c.Replaces == bk);
            if (i < 0) return;
            if (string.IsNullOrEmpty(custom[i].Exe)) custom.RemoveAt(i); else custom[i].Hidden = false;
            Catalog.Save(baseDir, custom);
            RebuildPacks(true);
            Msg("Brought " + Data.All().First(x => x.BuiltinKey == bk).Name + " back.", true);
        }

        string autoSteamId;
        bool coverFromSteam;   // the cover came with a Steam check (a later check may replace it; one picked by hand stays)
        string steamFor, steamForLink; // the name and exe the Steam link belongs to, and that link: when the game changes (and no new link was pasted), CHECK looks again
        List<KeyValuePair<string, string>> steamChoices;
        static RectangleF SteamChoiceR(int i) { return new RectangleF(RX, ModalR.Y + 292 + i * 32, RWd, 28); }
        string SteamForKey() { return Search.Norm(tbName.Text) + "|" + tbExe.Text.Trim().ToLowerInvariant(); }
        void PickSteamChoice(int i)
        {
            if (steamChoices == null) return;
            if (i < 0 || i >= steamChoices.Count) { steamChoices = null; Msg("Paste its Steam link instead.", true); return; }
            var c = steamChoices[i]; steamChoices = null;
            tbName.Text = c.Value; // the pack takes the name of the game picked
            tbSteam.Text = "https://store.steampowered.com/app/" + c.Key; steamFor = SteamForKey();
            Msg("Using " + c.Value + ".", true);
            FetchSteam();
        }
        void FetchSteam()
        {
            if (fetching) return;
            string id = SteamInfo.AppId(tbSteam.Text);
            bool linkPasted = steamForLink != null && tbSteam.Text.Trim() != steamForLink;
            if (id == null || (!linkPasted && steamFor != null && steamFor != SteamForKey())) { FindOnSteam(true); return; } // no link, or another game picked since: found from the pack name or the exe
            // CHECK fills everything again from Steam: the name, description, games and cover (anything typed or picked before is replaced)
            pendingCover = null; coverFromSteam = false; previewKey = null;
            steamFor = SteamForKey(); steamForLink = "https://store.steampowered.com/app/" + id;
            tbSteam.Text = "https://store.steampowered.com/app/" + id;
            fetching = true;
            Msg("Getting the pack info from Steam...", true);
            string folderHeader = Catalog.FindHeader(tbFolder.Text.Trim());
            bool wantCover = (pendingCover == null || coverFromSteam) && folderHeader == null && (editingPack == null || string.IsNullOrEmpty(editingPack.Res)); // a cover from an earlier check is replaced
            string coverDir = CoversDir();
            var ui = System.Threading.Tasks.TaskScheduler.FromCurrentSynchronizationContext();
            System.Threading.Tasks.Task.Factory.StartNew(() =>
            {
                using (var wc = new WebGet())
                {
                    wc.Headers.Add("User-Agent", "Mozilla/5.0");
                    string json = wc.DownloadString("https://store.steampowered.com/api/appdetails?appids=" + id + "&l=english");
                    var r = SteamInfo.Parse(json, id);
                    string cover = null;
                    if (r != null && wantCover && !string.IsNullOrEmpty(r.HeaderUrl))
                    {
                        foreach (var dir in new[] { coverDir, Path.Combine(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "JackboxPartyLauncher"), "covers") })
                        {
                            try
                            {
                                Directory.CreateDirectory(dir);
                                string f = Path.Combine(dir, id + ".jpg");
                                File.WriteAllBytes(f, wc.DownloadData(r.HeaderUrl));
                                cover = f; break;
                            }
                            catch { }
                        }
                    }
                    return new KeyValuePair<SteamInfo.Result, string>(r, cover);
                }
            }).ContinueWith(task =>
            {
                fetching = false;
                if (task.IsFaulted || task.Result.Key == null)
                {
                    if (newPackPrefill != null) { Msg("Filled in game info. Steam is offline: no cover yet.", false); newPackPrefill = null; return; }
                    Msg("Could not get info from Steam. Check the link and your internet.", false); return;
                }
                var r = task.Result.Key;
                if (!string.IsNullOrEmpty(r.Name)) { tbName.Text = r.Name; steamFor = SteamForKey(); }
                if (!string.IsNullOrEmpty(r.Desc)) tbDesc.Text = r.Desc;
                // Jackbox's own game list (Megapicker) beats reading it out of the Steam page text
                var mpPack = MpCatalog.PackForSteam(id);
                var mpGames = mpPack != null ? MpCatalog.GamesOf(mpPack.Id) : new List<MpCatalog.G>();
                if (mpGames.Count > 0) tbGames.Text = string.Join("\r\n", mpGames.Select(x => x.Title + (string.IsNullOrEmpty(x.Desc) ? "" : " - " + SteamInfo.OneLiner(x.Desc))).ToArray());
                else if (r.Games.Count > 0) tbGames.Text = string.Join("\r\n", r.Games.Select(x => x.Name + (string.IsNullOrEmpty(x.Desc) ? "" : " - " + x.Desc)).ToArray());
                else if (tbName.Text.Trim().Length > 0)
                {
                    // no game list on the page: it is one game on its own, so it lists itself, with a bit of its description
                    string one = SteamInfo.OneLiner(r.Desc ?? tbDesc.Text);
                    tbGames.Text = tbName.Text.Trim() + (string.IsNullOrEmpty(one) ? "" : " - " + one);
                    singleFilled = true;
                }
                if (task.Result.Value != null) { pendingCover = task.Result.Value; coverFromSteam = true; previewKey = null; }
                var got = new List<string>();
                if (!string.IsNullOrEmpty(r.Desc)) got.Add("description");
                if (r.Games.Count > 0) got.Add(r.Games.Count + " games");
                if (task.Result.Value != null) got.Add("cover");
                if (mpGames.Count > 0) { got.RemoveAll(x => x.EndsWith(" games")); got.Add(mpGames.Count + " games"); }
                string folderNote = tbExe.Text.Trim().Length > 0 ? " Its folder is filled in too." : " Pick its folder with BROWSE.";
                if (newPackPrefill != null) { singleFilled = false; Msg("Found " + newPackPrefill + ": filled in " + string.Join(", ", got.ToArray()) + "." + folderNote + " Then save.", true); newPackPrefill = null; }
                else if (singleFilled) { singleFilled = false; Msg("Got the " + (got.Count > 0 ? string.Join(" and ", got.ToArray()) : "page") + ". Added as a single game.", true); }
                else if (r.Games.Count == 0 && mpGames.Count == 0) Msg("Got the " + (got.Count > 0 ? string.Join(" and ", got.ToArray()) : "page") + ", but no game list. Type the games in.", true);
                else Msg("Filled in " + string.Join(", ", got.ToArray()) + ". Check it, then save.", true);
            }, ui);
        }

        string autoFolder, autoHeader;
        Bitmap previewRounded; Image previewRoundedSrc;
        Image PreviewCover()
        {
            string folder = tbFolder.Text.Trim();
            if (folder != autoFolder)
            {
                autoFolder = folder; autoHeader = null;
                try { if (folder.Length > 0 && Directory.Exists(folder)) autoHeader = Catalog.FindHeader(folder); } catch { }
            }
            string auto = autoHeader;
            string remembered = editingPack != null ? StoredCover(CoverKey(editingPack)) : null;
            string key = pendingCover ?? auto ?? remembered ?? (editingPack != null && !string.IsNullOrEmpty(editingPack.Res) ? "res:" + editingPack.Res : "gen:" + tbName.Text.Trim());
            if (key != previewKey)
            {
                previewKey = key;
                if (previewImg != null) previewImg.Dispose();
                previewImg = null;
                if (key.StartsWith("res:")) previewImg = Native.Res("cover_" + key.Substring(4) + ".png");
                else if (!key.StartsWith("gen:")) try { using (var tmp = Image.FromFile(key)) previewImg = new Bitmap(tmp); } catch { }
                if (previewImg == null) previewImg = GeneratedCover(tbName.Text.Trim().Length > 0 ? tbName.Text.Trim() : "New Pack");
            }
            return previewImg;
        }

        // a label with a small on/off switch at its right
        void SwitchBtn(Gfx g, string id, RectangleF r, string label, bool on, float a)
        {
            float h; if (!btnHover.TryGetValue(id, out h)) btnHover[id] = h = 0;
            using (var p = Draw.RR(r, r.Height / 2))
            {
                using (var b = new SolidBrush(C.A(C.Lerp(C.Panel2, C.T(Color.FromArgb(64, 52, 108)), h), a))) g.FillPath(b, p);
                using (var pen = new Pen(C.A(C.Lerp(C.T(Color.FromArgb(90, 80, 130)), C.Yellow, h), a), 1.2f)) g.DrawPath(pen, p);
            }
            var tr = new RectangleF(r.Right - 10 - 26, r.Y + r.Height / 2 - 7.5f, 26, 15);
            // the label never runs into the toggle
            Draw.Fit(g, fBadge, label, C.A(C.Lerp(C.Soft, Color.White, h), a), r.X + 12, r.Y + (r.Height - fBadge.LineH) / 2, tr.X - 8 - (r.X + 12));
            using (var tp = Draw.RR(tr, 7.5f)) using (var tb = new SolidBrush(C.A(on ? C.Yellow : C.T(Color.FromArgb(80, 70, 120)), a))) g.FillPath(tb, tp);
            float kx = on ? tr.Right - 13 : tr.X + 2;
            using (var kb = new SolidBrush(C.A(on ? C.Ink : C.Soft, a))) g.FillEllipse(kb, kx, tr.Y + 2, 11, 11);
        }

        // the buttons in Settings and the game editor: the same pill, font and centering as the choice buttons beside
        // them, so a row of buttons and a row of choices match
        void Btn(Gfx g, string id, RectangleF r, string text, bool primary, float a)
        {
            float h; if (!btnHover.TryGetValue(id, out h)) btnHover[id] = h = 0;
            using (var p = Draw.RR(r, r.Height / 2))
            {
                if (primary)
                {
                    using (var sp = Draw.RR(new RectangleF(r.X, r.Y + 3, r.Width, r.Height), r.Height / 2))
                    using (var sb = new SolidBrush(C.A(C.T(Color.FromArgb(200, 150, 90, 0)), a))) g.FillPath(sb, sp);
                    using (var b = new SolidBrush(C.A(C.Lerp(C.Yellow, C.T(Color.FromArgb(255, 232, 120)), h), a))) g.FillPath(b, p);
                    Draw.CenterLabel(g, fBadge, text, r.Width - 12, C.A(C.Ink, a), r);
                }
                else
                {
                    using (var b = new SolidBrush(C.A(C.Lerp(C.Panel2, C.T(Color.FromArgb(64, 52, 108)), h), a))) g.FillPath(b, p);
                    using (var pen = new Pen(C.A(C.Lerp(C.T(Color.FromArgb(90, 80, 130)), C.Yellow, h), a), 1.2f)) g.DrawPath(pen, p);
                    Draw.CenterLabel(g, fBadge, text, r.Width - 12, C.A(C.Lerp(C.Soft, Color.White, h), a), r);
                }
            }
        }

        void Field(Gfx g, RectangleF r, TextBox tb, float a)
        {
            bool typing = oskOpen && tb != null && oskTarget == tb;
            bool focus = tb != null && (tb.Focused || typing);
            using (var p = Draw.RR(r, 10))
            {
                using (var b = new SolidBrush(C.A(C.Panel2, a))) g.FillPath(b, p);
                using (var pen = new Pen(C.A(focus ? C.Yellow : C.T(Color.FromArgb(90, 80, 130)), a), focus ? 2f : 1.2f)) g.DrawPath(pen, p);
            }
            if (tb != null && tb.Multiline && tb.Visible && !snapping && !IsMono)
            {
                // slim scrollbar, only when the text does not fit
                try
                {
                    int lines = (int)Native.SendMessage(tb.Handle, 0x00BA /* EM_GETLINECOUNT */, IntPtr.Zero, IntPtr.Zero);
                    int first = (int)Native.SendMessage(tb.Handle, 0x00CE /* EM_GETFIRSTVISIBLELINE */, IntPtr.Zero, IntPtr.Zero);
                    int shown = Math.Max(1, (int)(tb.ClientSize.Height / (float)tb.Font.GetHeight()));
                    if (lines > shown)
                    {
                        float trackY = r.Y + 8, trackH = r.Height - 16;
                        float th = Math.Max(12, trackH * shown / lines), ty = trackY + (trackH - th) * Math.Min(1f, first / (float)Math.Max(1, lines - shown));
                        using (var p = Draw.RR(new RectangleF(r.Right - 8, trackY, 3, trackH), 1.5f)) using (var b = new SolidBrush(C.A(C.T(Color.FromArgb(60, 255, 255, 255)), a))) g.FillPath(b, p);
                        using (var p = Draw.RR(new RectangleF(r.Right - 8, ty, 3, th), 1.5f)) using (var b = new SolidBrush(C.A(C.Soft, a))) g.FillPath(b, p);
                    }
                }
                catch { }
            }
            if (tb != null && (!tb.Visible || snapping) && (settingsAnim > 0.97f || snapping))
            {
                // the box itself is hidden (the keyboard is open): show what it holds, ending in a caret when typing
                string txt = tb.Text.Replace("\r\n", "  /  ");
                var tf = fSmall;
                float maxW = r.Width - 28;
                while (txt.Length > 1 && Draw.W(g, tf, txt + (typing ? "|" : "")) > maxW) txt = txt.Substring(1);
                if (tb.Text.Length == 0 && !typing) return;
                float fy = tb.Multiline ? r.Y + 7 : r.Y + r.Height / 2 - (Draw.CapInk(tf).X + Draw.CapInk(tf).Y) / 2;
                Draw.Txt(g, tf, txt + (typing ? "|" : ""), C.A(Color.White, a), r.X + 12, fy);
            }
        }

        void SmallIconButton(Gfx g, string id, RectangleF r, bool plus, float a)
        {
            float h; btnHover.TryGetValue(id, out h);
            if (!btnHover.ContainsKey(id)) btnHover[id] = 0;
            using (var b = new SolidBrush(C.A(C.Lerp(C.Panel2, plus ? C.Teal : C.Pink, h), a))) g.FillEllipse(b, r);
            using (var pen = new Pen(C.A(Color.White, a), 1.8f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                float x0 = r.X + r.Width / 2, y0 = r.Y + r.Height / 2;
                if (plus) { g.DrawLine(pen, x0 - 5, y0, x0 + 5, y0); g.DrawLine(pen, x0, y0 - 5, x0, y0 + 5); }
                else { g.DrawLine(pen, x0 - 4, y0 - 4, x0 + 4, y0 + 4); g.DrawLine(pen, x0 + 4, y0 - 4, x0 - 4, y0 + 4); }
            }
        }

        // While Settings opens or closes, the panel is one finished picture that fades and scales as a whole.
        // (Fading every label, field and button on its own let the launcher show through each of them:
        // the see-through "remnants" of the panel while going back to the menu.)
        // see-through copies of the panel at a few strengths, made once each: a fading copy drawn with a color
        // matrix is one of the slowest things GDI+ does, and at full screen it was most of each Settings frame
        readonly Bitmap[] panelFades = new Bitmap[13];
        Bitmap PanelFade(float a)
        {
            int lv = (int)Math.Round(a * 12);
            if (lv >= 12) return panelSnap;
            if (lv <= 0) return null;
            if (panelFades[lv] == null)
            {
                var bm = new Bitmap(panelSnap.Width, panelSnap.Height, PixelFormat.Format32bppPArgb);
                using (var fg = Gfx.Open(bm))
                using (var ia = new ImageAttributes())
                {
                    fg.Clear(Color.Transparent);
                    Gfx.SetAlpha(ia, lv / 12f);
                    fg.DrawImage(panelSnap, new Rectangle(0, 0, bm.Width, bm.Height), 0, 0, bm.Width, bm.Height, GraphicsUnit.Pixel, ia);
                }
                panelFades[lv] = bm;
            }
            return panelFades[lv];
        }
        Bitmap panelSnap; bool snapping, panelSnapStale = true; double panelQuietSince; int panelSnapX, panelSnapY;
        void MakePanelSnap() { using (UseLayer(NeedSettings.Width, NeedSettings.Height)) MakePanelSnapCore(); }
        void MakePanelSnapCore()
        {
            // only the panel and its shadow are kept (not the whole screen), and it fades and slides without
            // being resized: a plain see-through copy at whole pixels is the cheapest picture GDI+ can draw
            var pr = new RectangleF(ModalR.X - 14, ModalR.Y - 8, ModalR.Width + 28, ModalR.Height + 32);
            int rx = (int)Math.Floor(offX + pr.X * scale), ry = (int)Math.Floor(offY + pr.Y * scale);
            int rw = (int)Math.Ceiling(pr.Width * scale) + 2, rh = (int)Math.Ceiling(pr.Height * scale) + 2;
            if (panelSnap == null || panelSnap.Width != rw || panelSnap.Height != rh)
            {
                if (panelSnap != null) panelSnap.Dispose();
                panelSnap = new Bitmap(Math.Max(1, rw), Math.Max(1, rh), PixelFormat.Format32bppPArgb);
            }
            panelSnapX = rx; panelSnapY = ry;
            for (int k = 0; k < panelFades.Length; k++) if (panelFades[k] != null) { panelFades[k].Dispose(); panelFades[k] = null; }
            using (var pg = Gfx.Open(panelSnap))
            {
                pg.Clear(Color.Transparent);
                pg.SmoothingMode = SmoothingMode.AntiAlias;
                pg.TextRenderingHint = TextRenderingHint.AntiAlias;
                pg.InterpolationMode = InterpolationMode.Bilinear;
                pg.PixelOffsetMode = PixelOffsetMode.HighQuality;
                pg.TranslateTransform(offX - rx, offY - ry); pg.ScaleTransform(scale, scale);
                snapping = true;
                try { DrawSettings(pg); } finally { snapping = false; }
            }
        }
        void DrawSettings(Gfx g)
        {
            if (settingsTab == 2 && editGame == null) { settingsTab = 0; controlsShown = false; } // no game to edit: never an empty editor
            float a = snapping ? 1f : Draw.EaseOut(settingsAnim);
            if (!snapping)
                using (var b = new SolidBrush(C.A(C.T(Color.FromArgb(8, 4, 20)), 170 * a / 255f))) g.FillRectangle(b, -ExtX - 2, -2, W + 2 * ExtX + 4, ClientSize.Height / scale + 4); // whole screen, also in full screen
            if (!snapping && settingsAnim < 0.999f && card == null) // the processor fades a picture of the panel (see MakePanelSnap)
            {
                if (panelSnap == null || panelSnapStale) { MakePanelSnap(); panelSnapStale = false; }
                int rx = panelSnapX, ry = panelSnapY;
                var st = g.Save();
                g.ResetTransform();
                var im0 = g.InterpolationMode;
                g.InterpolationMode = InterpolationMode.NearestNeighbor;
                int sy = ry + (int)Math.Round((1 - a) * 18 * scale);
                var fade = PanelFade(a);
                if (fade != null) g.DrawImageUnscaled(fade, rx, sy);
                g.InterpolationMode = im0;
                g.Restore(st);
                return;
            }

            var state = g.Save();
            float s = 0.94f + 0.06f * a;
            float cx = ModalR.X + ModalR.Width / 2, cy = ModalR.Y + ModalR.Height / 2;
            g.TranslateTransform(cx, cy + (1 - a) * 16); g.ScaleTransform(s, s); g.TranslateTransform(-cx, -cy);

            var M = ModalR;
            for (int i = 6; i >= 1; i--)
                using (var sp = Draw.RR(new RectangleF(M.X - i, M.Y + 6 + i * 2, M.Width + i * 2, M.Height + i), 20))
                using (var sb = new SolidBrush(Color.FromArgb((int)(26 * a), 0, 0, 0))) g.FillPath(sb, sp);
            using (var p = Draw.RR(M, 18))
            {
                using (var b = new SolidBrush(C.A(C.T(Color.FromArgb(28, 21, 52)), a))) g.FillPath(b, p);
                // use fast axis-aligned clips + FillPath(p) instead of a rounded GraphicsPath PushLayer (zero offscreen GPU layer per frame)
                var top = new RectangleF(M.X, M.Y, M.Width, M.Height * 0.55f);
                var bot = new RectangleF(M.X, M.Bottom - M.Height * 0.4f, M.Width, M.Height * 0.4f);
                var strip = new RectangleF(M.X, M.Y, M.Width, 6);
                var clip = g.Clip;
                g.SetClip(top, CombineMode.Intersect);
                using (var wb = Gfx.Lin(top, C.A(C.Purple, 0.07f * a), C.A(C.Purple, 0), LinearGradientMode.Vertical)) g.FillPath(wb, p);
                g.Clip = clip;
                clip = g.Clip;
                g.SetClip(bot, CombineMode.Intersect);
                using (var wb = Gfx.Lin(bot, C.A(C.Pink, 0), C.A(C.Pink, 0.02f * a), LinearGradientMode.Vertical)) g.FillPath(wb, p);
                g.Clip = clip;
                clip = g.Clip;
                g.SetClip(strip, CombineMode.Intersect);
                using (var gb = Gfx.Lin(strip, C.A(C.Purple, a), C.A(C.Pink, a), LinearGradientMode.Horizontal)) g.FillPath(gb, p); // fades with the panel (at full strength it stayed behind as a bright line while the rest faded)
                g.Clip = clip;
                using (var pen = new Pen(C.A(C.T(Color.FromArgb(70, 255, 255, 255)), a), 1.2f)) g.DrawPath(pen, p);
            }

            Draw.Txt(g, fLabel, "SETTINGS", C.A(C.Yellow, a), M.X + 24, M.Y + 20);
            Draw.Txt(g, fDetailTitle, SettingsTitle, C.A(C.Text, a), M.X + 23, M.Y + 38);
            // the two pages of Settings
            // the settings first (General, then how it looks), then the packs, then the numbers (a report, not a setting)
            Seg(g, "tab:1", TabR(0), "GENERAL", settingsTab == 1, a);
            Seg(g, "tab:4", TabR(1), "THEMES", settingsTab == 4, a);
            Seg(g, "tab:0", TabR(2), "LIBRARY", settingsTab == 0, a);
            Seg(g, "tab:3", TabR(3), "STATS", settingsTab == 3, a);
            if (settingsMsg != null)
                {
                    // all the room between the page title and the right edge; a message too long for one line wraps onto two
                    float left = M.X + 29 + Draw.W(g, fDetailTitle, SettingsTitle) + 28, room = M.Right - 30 - left;
                    var mc = C.A(settingsMsgOk ? C.Teal : C.Pink, a);
                    if (Draw.W(g, fSmall, settingsMsg) <= room) Draw.Right(g, fSmall, settingsMsg, mc, M.Right - 30, M.Y + 61);
                    else
                    {
                        var words = settingsMsg.Split(' '); string l1 = "";
                        int wi = 0;
                        for (; wi < words.Length; wi++) { string tryL = l1.Length == 0 ? words[wi] : l1 + " " + words[wi]; if (Draw.W(g, fSmall, tryL) > room) break; l1 = tryL; }
                        string l2 = Draw.FitText(g, fSmall, string.Join(" ", words.Skip(wi)), room);
                        Draw.Right(g, fSmall, l1, mc, M.Right - 30, M.Y + 55 - fSmall.LineH * 0.5f);
                        Draw.Right(g, fSmall, l2, mc, M.Right - 30, M.Y + 55 + fSmall.LineH * 0.5f);
                    }
                }

            // close button
            {
                var r = new RectangleF(M.Right - 56, M.Y + 22, 32, 32);
                float h; if (!btnHover.TryGetValue("close", out h)) btnHover["close"] = 0;
                using (var dp = Draw.Disc(r)) using (var b = new SolidBrush(C.A(C.Lerp(C.Panel2, C.Pink, h), a))) g.FillPath(b, dp); // round, or the theme's own corners
                using (var pen = new Pen(C.A(Color.White, a), 2f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                {
                    float x0 = r.X + r.Width / 2, y0 = r.Y + r.Height / 2;
                    g.DrawLine(pen, x0 - 5, y0 - 5, x0 + 5, y0 + 5); g.DrawLine(pen, x0 + 5, y0 - 5, x0 - 5, y0 + 5);
                }
            }

            if (settingsTab == 1) { DrawGeneral(g, a); goto settingsEnd; }
            if (settingsTab == 2) { DrawGameEdit(g, a); goto settingsEnd; }
            if (settingsTab == 3) { DrawStats(g, a); goto settingsEnd; }
            if (settingsTab == 4) { DrawThemes(g, a); goto settingsEnd; }
            // the catalog page in cards too: their packs, the cover, and the pack's details (the button sits below)
            foreach (var cr in new[] { new RectangleF(LX - 14, M.Y + 92, LW + 28, 240), new RectangleF(LX - 14, M.Y + 344, LW + 28, 148), new RectangleF(RX - 14, M.Y + 92, RWd + 28, 400) }) // same top as General and Edit Game, 12 apart
                using (var cp = Draw.RR(cr, 14))
                {
                    using (var cb = CardFill(cr, a)) g.FillPath(cb, cp);
                    using (var cpen = new Pen(C.A(C.T(Color.FromArgb(58, 48, 98)), a), 1.2f)) g.DrawPath(cpen, cp);
                }
            // ---- left: every pack, click to edit
            Draw.Txt(g, fLabel, "ALL PACKS", C.A(C.Yellow, a), LX, M.Y + 102);
            Btn(g, "scan", ScanR, scanRunning && manualScan ? "SCANNING" : "SCAN", false, a);
            var es = Entries();
            listScroll = Math.Max(0, Math.Min(MaxListScroll(es.Count), listScroll));
            var oldClip = g.Clip;
            g.SetClip(ListR, CombineMode.Intersect);
            for (int i = 0; i < es.Count; i++)
            {
                var e = es[i];
                var row = RowRect(i);
                if (row.Bottom < ListR.Y || row.Y > ListR.Bottom) continue;
                float hh; btnHover.TryGetValue("row:" + e.Key, out hh);
                if (!btnHover.ContainsKey("row:" + e.Key)) btnHover["row:" + e.Key] = 0;
                bool editing = e.Key == editKey;
                using (var p = Draw.RR(row, 10))
                {
                    using (var b = new SolidBrush(C.A(C.Lerp(C.Panel, C.Panel2, Math.Max(hh, editing ? 1 : 0)), a))) g.FillPath(b, p);
                    if (editing) using (var pen = new Pen(C.A(C.Yellow, a), 2)) g.DrawPath(pen, p);
                }
                var th = new RectangleF(row.X + 6, row.Y + 5, 73, 34);
                if (e.P != null) DrawTile(g, e.P, th, a);
                else using (var p = Draw.RR(th, 6)) using (var b = new SolidBrush(C.A(C.T(Color.FromArgb(60, 52, 90)), a))) g.FillPath(b, p);
                float ta = e.Hidden ? 0.5f : 1f;
                Draw.Fit(g, fChip, e.Disp, C.A(C.Text, a * ta), row.X + 88, row.Y + 3, row.Width - 126);
                string sub; Color sc = C.Muted;
                if (e.Found >= 0) { sub = "Found: click to add it"; sc = C.Yellow; }
                else if (e.Hidden) sub = "Hidden from the grid";
                else if (e.P != null && !e.P.Installed) { sub = "Not installed"; sc = C.Pink; }
                else { sub = "Installed"; sc = C.Teal; }
                Draw.Fit(g, fCaption2, sub, C.A(sc, a * (e.Hidden ? 0.8f : 1f)), row.X + 88, row.Y + 25, row.Width - 126);
                SmallIconButton(g, (e.Hidden ? "rs:" : "rm:") + e.Key, new RectangleF(row.Right - 32, row.Y + 9, 26, 26), e.Hidden, a);
            }
            g.Clip = oldClip;
            float mls = MaxListScroll(es.Count);
            if (mls > 0)
            {
                float thumbH = Math.Max(30, ListR.Height * ListR.Height / (ListR.Height + mls));
                float thumbY = ListR.Y + (ListR.Height - thumbH) * (listScroll / mls);
                using (var p = Draw.RR(new RectangleF(ListR.Right - 4, thumbY, 4, thumbH), 2)) using (var b = new SolidBrush(C.A(C.Muted, 0.7f * a))) g.FillPath(b, p);
            }

            // ---- left: cover
            Draw.Txt(g, fLabel, "COVER", C.A(C.Yellow, a), LX, M.Y + 354); // same distance from its card top as ALL PACKS
            var thr = Thumb;
            var img = PreviewCover();
            if (previewRounded == null || previewRoundedSrc != img)
            {
                if (previewRounded != null) previewRounded.Dispose();
                previewRoundedSrc = img;
                int pw = (int)Math.Round(thr.Width * scale), ph = (int)Math.Round(thr.Height * scale);
                previewRounded = new Bitmap(pw, ph, PixelFormat.Format32bppPArgb);
                using (var scaledImg = new Bitmap(pw, ph, PixelFormat.Format32bppPArgb))
                {
                    using (var sg = Gfx.Open(scaledImg)) { sg.InterpolationMode = InterpolationMode.HighQualityBicubic; sg.PixelOffsetMode = PixelOffsetMode.HighQuality; sg.DrawImage(img, new Rectangle(0, 0, pw, ph)); }
                    using (var rg = Gfx.Open(previewRounded))
                    using (var tb = new TextureBrush(scaledImg, WrapMode.Clamp))
                    using (var path = Draw.RR(new RectangleF(0, 0, pw, ph), 8 * scale))
                    { rg.SmoothingMode = SmoothingMode.AntiAlias; rg.FillPath(tb, path); }
                }
            }
            if (a >= 0.998f) g.DrawImage(previewRounded, thr);
            else using (var ia = new ImageAttributes())
            {
                Gfx.SetAlpha(ia, a);
                var pts = new[] { new PointF(thr.X, thr.Y), new PointF(thr.Right, thr.Y), new PointF(thr.X, thr.Bottom) };
                g.DrawImage(previewRounded, pts, new RectangleF(0, 0, previewRounded.Width, previewRounded.Height), GraphicsUnit.Pixel, ia);
            }
            using (var p = Draw.RR(thr, 8)) using (var pen = new Pen(C.A(C.T(Color.FromArgb(90, 255, 255, 255)), a), 1)) g.DrawPath(pen, p);
            Btn(g, "img", new RectangleF(LX + 180, thr.Y, 112, 34), "CHOOSE", false, a);
            Btn(g, "imgauto", new RectangleF(LX + 180, thr.Y + 42, 112, 34), "AUTO", false, a);
            string coverNote = pendingCover != null && coverFromSteam ? "Using the cover from Steam" : pendingCover != null ? "Using the image you picked"
                : previewKey != null && previewKey.StartsWith("res:") ? "Using the built-in cover"
                : previewKey != null && !previewKey.StartsWith("gen:") ? "Found header image in the folder"
                : "No header found, so one is made for you";
            Draw.Fit(g, fCaption2, coverNote, C.A(C.Muted, a), LX, thr.Bottom + 8, LW);

            // ---- right: form
            Draw.Txt(g, fLabel, editKey == null ? "PACK OR STANDALONE GAME NAME" : "PACK NAME", C.A(C.Yellow, a), RX, M.Y + 102); Field(g, FName, tbName, a);
            // a tip in the empty space beside the buttons
            if (editKey == null) Draw.Txt(g, fCaption2, PadPS || padNav ? "Tip: hold START on any pack or game to edit it right there" : "Tip: right-click any pack or game to edit it right there", C.A(C.Muted, a), LX - 2, M.Y + 517);
            Draw.Txt(g, fLabel, "GAME", C.A(C.Yellow, a), RX, M.Y + 166);
            Draw.Txt(g, fCaption2, "only for packs or games the scanner did not find", C.A(C.Muted, a), RX + Draw.W(g, fLabel, "GAME") + 8, M.Y + 168);
            Field(g, FExe, tbExe, a);
            Btn(g, "browse", new RectangleF(RX + RWd - 100, FExe.Y, 100, 34), "BROWSE", false, a);
            Draw.Txt(g, fLabel, "STEAM LINK", C.A(C.Yellow, a), RX, M.Y + 230);
            Draw.Txt(g, fCaption2, editKey == null ? "paste it, or CHECK finds it by the name or exe" : "CHECK fills in the description and games again", C.A(C.Muted, a), RX + Draw.W(g, fLabel, "STEAM LINK") + 8, M.Y + 232);
            Field(g, FSteam, tbSteam, a);
            Btn(g, "steam", new RectangleF(RX + RWd - 100, FSteam.Y, 100, 34), fetching ? "LOADING..." : "CHECK", false, a);
            Draw.Txt(g, fLabel, "DESCRIPTION", C.A(C.Yellow, a), RX, M.Y + 294);
            Draw.Txt(g, fCaption2, "optional", C.A(C.Muted, a), RX + Draw.W(g, fLabel, "DESCRIPTION") + 8, M.Y + 296);
            Field(g, FDesc, tbDesc, a);
            Draw.Txt(g, fLabel, "GAMES", C.A(C.Yellow, a), RX, M.Y + 372);
            Draw.Txt(g, fCaption2, RowGames().Length > 0 ? "click one to edit it, or + to add one" : "none yet: the pack is its own game, or + adds one", C.A(C.Muted, a), RX + Draw.W(g, fLabel, "GAMES") + 8, M.Y + 374);
            if (steamChoices != null)
            {
                // which Steam game the details come from: Steam's results, most relevant first
                var cr0 = new RectangleF(RX - 6, ModalR.Y + 288, RWd + 12, (steamChoices.Count + 1) * 32 + 8);
                using (var p = Draw.RR(cr0, 12)) using (var b = new SolidBrush(C.A(C.T(Color.FromArgb(36, 27, 68)), a))) g.FillPath(b, p);
                for (int i = 0; i <= steamChoices.Count; i++)
                {
                    var r = SteamChoiceR(i); string id = i < steamChoices.Count ? "sc:" + i : "sc:none";
                    float h; if (!btnHover.TryGetValue(id, out h)) btnHover[id] = h = 0;
                    using (var p = Draw.RR(r, 8)) using (var b = new SolidBrush(C.A(C.Lerp(C.Panel, C.Panel2, h), a))) g.FillPath(b, p);
                    if (i < steamChoices.Count)
                    {
                        Draw.Fit(g, fSmall, steamChoices[i].Value, C.A(h > 0.5f ? C.Yellow : Color.White, a), r.X + 12, r.Y + (r.Height - fSmall.LineH) / 2, r.Width - 110);
                        Draw.Right(g, fCaption2, i == 0 ? "most relevant" : "app " + steamChoices[i].Key, C.A(C.Muted, a), r.Right - 12, r.Y + (r.Height - fCaption2.LineH) / 2);
                    }
                    else Draw.Txt(g, fSmall, "None of these: I will paste the link", C.A(C.Soft, a), r.X + 12, r.Y + (r.Height - fSmall.LineH) / 2);
                }
            }
            else
            {
                var names = RowGames(); int n = names.Length; bool real = editKey != null && editingPack != null && !rowFromText;
                for (int i = 0; i <= n; i++)
                {
                    var r = GameRowR(i, n); string id = i < n ? "eg:" + i : "eg:add";
                    float h; if (!btnHover.TryGetValue(id, out h)) btnHover[id] = h = 0;
                    if (i < n)
                    {
                        if (real && HasArt(editingPack.Games[i])) DrawThumb(g, editingPack.Games[i].Norm, r, a);
                        else if (real) DrawTile(g, editingPack, r, a); // no picture of its own: the pack's cover, as on its tile
                        else
                        {
                            // a new pack: its cover (as shown under COVER) stands in until the games have pictures
                            var st0 = g.Save();
                            using (var p = Draw.RR(r, 6)) g.SetClip(p, CombineMode.Intersect);
                            var pim = PreviewCover();
                            if (pim != null) using (var ia = new ImageAttributes()) { Gfx.SetAlpha(ia, a); g.DrawImage(pim, new[] { new PointF(r.X, r.Y), new PointF(r.Right, r.Y), new PointF(r.X, r.Bottom) }, new RectangleF(0, 0, pim.Width, pim.Height), GraphicsUnit.Pixel, ia); }
                            g.Restore(st0);
                        }
                        if (h > 0.01f) using (var p = Draw.Hug(r, 6, 2.5f)) using (var pen = new Pen(C.A(C.Yellow, a * h), 2.5f)) g.DrawPath(pen, p);
                        Draw.CenterFit(g, fCaption2, names[i], r.Width + 6, C.A(h > 0.5f ? C.Yellow : Color.White, a), new RectangleF(r.X - 3, r.Bottom + 4, r.Width + 6, fCaption2.LineH + 1));
                        // the remove x: shown while the picture (or the x) is pointed at, red once armed
                        float hx; btnHover.TryGetValue("egx:" + i, out hx);
                        bool armed = removeArmed == i && clock.Elapsed.TotalMilliseconds - removeArmedAt < 3000;
                        if (armed) settingsDirty = true;
                        float xa = Math.Max(Math.Max(h, hx), armed ? 1 : 0);
                        if (xa > 0.02f)
                        {
                            var xr = GameRowX(r);
                            using (var b = new SolidBrush(C.A(armed ? Color.FromArgb(220, 50, 70) : C.Lerp(Color.FromArgb(200, 20, 14, 36), Color.FromArgb(220, 50, 70), hx), a * xa))) g.FillEllipse(b, xr);
                            using (var pen = new Pen(C.A(Color.White, a * xa), 1.5f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                            { float xcx = xr.X + xr.Width / 2, xcy = xr.Y + xr.Height / 2; g.DrawLine(pen, xcx - 3, xcy - 3, xcx + 3, xcy + 3); g.DrawLine(pen, xcx + 3, xcy - 3, xcx - 3, xcy + 3); }
                        }
                    }
                    else
                    {
                        using (var p = Draw.RR(r, 6))
                        {
                            using (var b = new SolidBrush(C.A(C.Lerp(C.Panel, C.Panel2, h), a))) g.FillPath(b, p);
                            using (var pen = new Pen(C.A(C.Lerp(C.Muted, C.Yellow, h), a), 1.5f) { DashStyle = DashStyle.Dash }) g.DrawPath(pen, p);
                        }
                        Draw.Center(g, fPlay, "+", C.A(C.Lerp(C.Soft, C.Yellow, h), a), new RectangleF(r.X, r.Y - 2, r.Width, r.Height));
                        Draw.CenterFit(g, fCaption2, "Add a game", r.Width + 6, C.A(C.Muted, a), new RectangleF(r.X - 3, r.Bottom + 4, r.Width + 6, fCaption2.LineH + 1));
                    }
                }
            }
            Btn(g, "save", SaveR, editKey == null ? "ADD TO LIBRARY" : "SAVE CHANGES", true, a);
            if (editKey == null) Btn(g, "clear", CancelR, "CLEAR", false, a);
            if (editKey != null)
            {
                Btn(g, "cancel", CancelR, "CANCEL", false, a);
                if (editKey.StartsWith("b:") && custom.Any(c => c.Replaces == editKey.Substring(2)))
                    Btn(g, "reset", ResetR, "RESET TO ORIGINAL", false, a);
            }

        settingsEnd:
            if (!snapping) DrawSettingsFocus(g);
            if (!snapping) DrawSettingTip(g);
            g.Restore(state);
            if (!snapping && oskOpen && oskTarget != null) DrawOsk(g);
        }

        // ---- what each General setting does, shown when the mouse rests on it for a moment
        double overBtnAt;
        static string SettingTip(string id)
        {
            switch (id)
            {
                case "g:scr:0": return "Opens in full screen or in a window, the way you left it last time.";
                case "g:scr:1": return "Always opens in full screen.";
                case "g:scr:2": return "Always opens in a window.";
                case "g:view:0": return "Opens on Packs or Games, whichever you were on last time.";
                case "g:view:1": return "Always opens on Packs: one tile for each pack.";
                case "g:view:2": return "Always opens on Games: every game from every pack.";
                case "g:filt:0": return "Starts on All, Favorites or Recent, whichever you were on last time.";
                case "g:filt:1": return "Starts by showing everything.";
                case "g:filt:2": return "Starts by showing only the packs and games you liked.";
                case "g:filt:3": return "Starts by showing what you played lately.";
                case "g:pl:-": case "g:pl:+": return "The player count the launcher starts with: the one from last time, any, or a set number. Games that do not fit are dimmed.";
                case "g:splash": return "Plays the box guy intro when the launcher starts. Turn it off to open straight away.";
                case "g:recs": return "Shows a row of picks at the top of Games, as many as fit across, chosen for the player count. New picks every time the launcher opens.";
                case "g:folder": return "Pick the folder your games are installed in, if they are not next to the launcher or in Steam.";
                case "g:folder0": return "Look for games next to the launcher again.";
                case "g:miss:0": return "Shows packs you do not have too, marked Not installed.";
                case "g:miss:1": return "Shows only packs and games that are installed.";
                case "g:sfx": return "How loud the clicks and other sound effects are.";
                case "g:mus": return "How loud the background music is.";
                case "g:music": return PlaylistOn ? "Play your mix in a random order, or in the order of the file names. Add or remove tracks in the data\\music folder." : "Pick your own music: one file, or several for a mix (they go into the data\\music folder, played shuffled). MP3, M4A, WMA, WAV and others Windows can play.";
                case "g:music0": return PlaylistOn ? "Skip to the next track. Right-clicking the music button in the header or Ctrl+N skips too. Empty data\\music to get the built-in music back." : "Go back to the built-in music: the Fibbage 3 lobby music from The Jackbox Party Pack 4.";
                case "g:pad:0": return "Shows Xbox or PlayStation buttons to match the controller you use.";
                case "g:pad:1": return "Always shows Xbox buttons:";
                case "g:pad:2": return "Always shows PlayStation buttons:";
                case "jump": return "The box guy jumps out and blows a kiss when you close the launcher.";
                case "motion": return "Turns off the confetti, twinkles, chasing lights and the box guy's hops, and tiles and pages move almost at once. A few quick fades stay. Good for slower PCs.";
                case "g:disc": return DiscordPresence.Ready ? "Your Discord profile shows when you are picking a game in the launcher, and while a game runs, which game and pack, and for how long. On from the start; turn it off to show nothing. Needs the Discord app running on this PC." : "Shows the game you play on your Discord profile. It needs a Discord application id in data\\discord.txt first.";
                case "g:remote": return "Phones on the same Wi-Fi can move around the launcher and start games, like a controller. Point here for a QR code to scan; a phone connects with it in one go. Or open the address and type the 4-digit code.";
                case "g:fam": return "Hides the Naughty Pack and other adults-only games.";
                case "g:ts:0": case "g:ts:1": case "g:ts:2": case "g:ts:3": return "Zooms the whole launcher, like zooming a web page: text, buttons and pictures grow together and fewer tiles fit in a row. Tiny is a little smaller, for a monitor up close. Big is a bit bigger, and Chonky is much bigger, for reading from a couch.";
                case "g:upd": return "Looks on GitHub for a newer Boxguy Launcher each time the launcher opens, and says so when there is one. Nothing else is sent.";
                case "g:gpu": return "The graphics card draws the launcher: much smoother, most of all at full screen. On by itself when a graphics card is found. Turned off here, it stays off until you turn it on again.";
                case "g:logo": return "Skips the Jackbox Games logo video when a pack starts. The video file is moved aside while the pack runs and put back when it closes.";
                case "g:backup": return "Saves your favorites, play history, stats, game edits, hidden games, added packs and settings into one file. Covers and music are not included.";
                case "g:restore": return "Loads a backup file. It replaces what the launcher has now (a copy of that is saved in the data folder first), then the launcher restarts.";
                case "g:reset": return "Clears your Recent list and play history (times played, last played, time spent, the charts). Press twice to confirm.";
                // Library
                case "ge:srcinfo": return "Where Play starts this game. The launcher looks inside the pack's games folder and matches each game to its own folder, so Play goes straight into it. If it opens the pack menu or the wrong game, click PICK and choose its game file: the .swf in its folder inside games (for example games\\triviadeath\\triviadeath.swf), or an .exe for a game that has its own. AUTO lets the launcher find it again.";
                case "scan": return "Looks through Steam, the Epic Games Store and the games folder right now, for games installed or removed since the launcher opened.";
                case "browse": return "Pick the pack or game's exe (or its folder). Only needed for games the scanner did not find.";
                case "steam": return "Fills in the description and games from Steam. With no link, it finds the game on Steam by the pack name or the exe.";
                case "steamold": return "Paste a Steam store link first: this fills in the description, the game list and the cover.";
                case "img": return "Pick your own cover picture (PNG or JPG).";
                case "imgauto": return "Use the automatic cover: the game's own header picture, Steam's cover, or a made-up one.";
                case "save": return "Adds the pack or game to the launcher, or saves your changes to it.";
                case "cancel": return "Stop editing without saving.";
                case "clear": return "Empties the form, to start on another game.";
                case "reset": return "Undo your changes to this built-in pack and go back to the original.";
                // Edit Game
                case "ge:pic": return "Pick a picture for this game. Without one, its pack's cover is used.";
                case "ge:nopic": return "Remove this game's picture and use its pack's cover again.";
                case "ge:pmin-": case "ge:pmin+": return "The fewest players this game needs.";
                case "ge:pmax-": case "ge:pmax+": return "The most players this game allows.";
                case "ge:min-": case "ge:min+": return "About how long the game takes. Small steps for short games, bigger ones for long games (up to 100 hours).";
                case "ge:orig": return "Undo all your changes to this game: name, picture, description, categories, players and length.";
                case "ge:hide": return "Keeps this game out of the Games view, search and picks. It still shows on its pack's page, where you can open it and show it again.";
                case "ge:save": return "Save your changes to this game.";
                case "ge:cancel": return "Close without saving.";
            }
            if (id.StartsWith("row:")) return "Click to edit this pack or game: name, cover, description and game list.";
            if (id.StartsWith("rm:")) return "Hide it or remove it from the launcher. The game itself is not uninstalled.";
            if (id.StartsWith("rs:")) return "Bring it back into the launcher.";
            if (id.StartsWith("ge:tag:")) return "Turn this category on or off for the game. The first one picked is its main category.";
            return null;
        }
        void DrawSettingTip(Gfx g)
        {
            if (overBtn == null || padNav || settingsAnim < 1f || quitAsk) return;
            if (remoteQrHover && overBtn == "g:remote") return; // the QR card says it all there
            string tip = overBtn == "ge:srcpath" ? SourceFullText() : SettingTip(overBtn); if (tip == null) return;
            double held = clock.Elapsed.TotalMilliseconds - overBtnAt;
            if (held < 450) { settingsDirty = true; return; } // a short rest first, so passing over buttons shows nothing
            float a = Draw.Clamp01((float)(held - 450) / 140f); if (a < 1f) settingsDirty = true;
            RectangleF b = RectangleF.Empty; foreach (var kv in SettingsButtons()) if (kv.Key == overBtn) { b = kv.Value; break; } if (b.IsEmpty) return;
            const float tw = 280, pad = 10;
            float th = Draw.MixedHeight(fCaption2, tip, tw - pad * 2, 200f) + pad * 2 - 2;
            bool padIcons = overBtn == "g:pad:1" || overBtn == "g:pad:2"; // the buttons themselves, under the words
            if (padIcons) th += 26;
            // the text boxes are real Windows controls and would cover a tip drawn under them, so the tip goes
            // where none of them is (below or above the button, centered or lined up with either edge)
            var boxes = new List<RectangleF>();
            foreach (var tb in AllBoxes) if (tb.Visible) { var bb = tb.Bounds; boxes.Add(new RectangleF((bb.X / rf - offX) / scale - 4, (bb.Y / rf - offY) / scale - 4, bb.Width / rf / scale + 8, bb.Height / rf / scale + 8)); }
            RectangleF r = RectangleF.Empty;
            foreach (var below in new[] { true, false })
                foreach (var xa in new[] { b.X + b.Width / 2 - tw / 2, b.Right - tw, b.X })
                {
                    float x = Math.Max(ModalR.X + 8, Math.Min(xa, ModalR.Right - 8 - tw));
                    float y = below ? b.Bottom + 8 : b.Y - 8 - th;
                    var c = new RectangleF(x, y, tw, th);
                    if (c.Y < ModalR.Y + 6 || c.Bottom > ModalR.Bottom - 6) continue;
                    if (boxes.Any(bx => bx.IntersectsWith(c))) continue;
                    r = c; goto found;
                }
            {
                // nowhere free beside it: along the bottom of the panel instead, one wide line
                float wide = Math.Min(560, ModalR.Width - 60);
                float h2 = Draw.MixedHeight(fCaption2, tip, wide - pad * 2, 200f) + pad * 2 - 2;
                r = new RectangleF(ModalR.X + 24, ModalR.Bottom - 20 - h2, wide, h2);
                using (var p = Draw.RR(r, 10))
                {
                    using (var sb = new SolidBrush(C.A(C.T(Color.FromArgb(250, 18, 12, 38)), a))) g.FillPath(sb, p);
                    using (var pen = new Pen(C.A(C.Yellow, 0.6f * a), 1.2f)) g.DrawPath(pen, p);
                }
                Draw.MixedBlock(g, fCaption2, tip, C.A(C.Text, a), r.X + pad, r.Y + pad - 1, wide - pad * 2, 200f);
                return;
            }
        found:
            using (var p = Draw.RR(r, 10))
            {
                using (var sb = new SolidBrush(C.A(C.T(Color.FromArgb(240, 18, 12, 38)), a))) g.FillPath(sb, p);
                using (var pen = new Pen(C.A(C.Yellow, 0.6f * a), 1.2f)) g.DrawPath(pen, p);
            }
            Draw.MixedBlock(g, fCaption2, tip, C.A(C.Text, a), r.X + pad, r.Y + pad - 1, tw - pad * 2, 200f);
            if (padIcons)
            {
                string[] marks = { "A", "B", "X", "Y" }; float d = 20;
                for (int k = 0; k < 4; k++) DrawPadMark(g, marks[k], new RectangleF(r.X + pad + k * (d + 6), r.Bottom - pad - d + 1, d, d), a, overBtn == "g:pad:2");
            }
        }

        static readonly GraphicsPath gearTeethPath = MakeGearTeethPath();
        static readonly GraphicsPath gearBodyPath = MakeGearBodyPath();
        static GraphicsPath MakeGearTeethPath()
        {
            var teeth = new GraphicsPath();
            for (int i = 0; i < 8; i++)
                using (var m = new Matrix())
                using (var tp = new GraphicsPath())
                {
                    m.Rotate(i * 45);
                    tp.AddRectangle(new RectangleF(-2.3f, -10.5f, 4.6f, 5));
                    tp.Transform(m);
                    teeth.AddPath(tp, false);
                }
            Gfx.MarkStatic(teeth);
            return teeth;
        }
        static GraphicsPath MakeGearBodyPath()
        {
            var body = new GraphicsPath(FillMode.Alternate);
            body.AddEllipse(-7f, -7f, 14f, 14f);
            body.AddEllipse(-3f, -3f, 6f, 6f);
            Gfx.MarkStatic(body);
            return body;
        }

        void DrawGear(Gfx g, float a)
        {
            var r = Draw.Grow(GearR, 1 + 0.08f * gearHover);
            using (var p = Draw.Disc(r))
            {
                using (var b = new SolidBrush(C.A(C.Yellow, (0.08f + 0.14f * gearHover) * a))) g.FillPath(b, p);
                using (var pen = new Pen(C.A(C.Yellow, (0.45f + 0.5f * gearHover) * a), 1.5f)) g.DrawPath(pen, p);
            }
            float cx = r.X + r.Width / 2, cy = r.Y + r.Height / 2;
            var state = g.Save();
            g.TranslateTransform(cx, cy);
            g.RotateTransform(GearAngle);
            using (var b = new SolidBrush(C.A(C.Yellow, a)))
            {
                g.FillPath(b, gearTeethPath);
                g.FillPath(b, gearBodyPath);
            }
            g.Restore(state);
        }

        string cardMarkPath; bool cardAutoOff; // cardAutoOff: turned off at this start after four stopped starts (told once)
        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            loopDead = true; StopLoop();
            try { if (cardMarkPath != null && File.Exists(cardMarkPath) && File.ReadAllText(cardMarkPath).StartsWith(Process.GetCurrentProcess().Id + "|")) File.Delete(cardMarkPath); } catch { } // closed on purpose in its first seconds: not a crash (and only its own mark)
            if (saveDue > 0) { saveDue = 0; prefs.Save(); } // a change still waiting to be written
            if (poll != null) poll.Dispose();
            music.Close();
            base.OnFormClosed(e);
        }
    }
}
