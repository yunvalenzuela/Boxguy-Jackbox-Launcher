// The background and header: confetti, twinkles, the marquee, backdrops and themes' decorations.

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;

namespace JackboxPartyLauncher
{
    partial class Launcher
    {
        // ---- confetti drifting up behind everything (Background B). Each piece only redraws the few
        // pixels around it, so it costs very little even at full screen.
        struct Bit { public float X, Y, VY, Sway, Phase, Rot, VR, Size; public int Col; }
        Bit[] confetti;
        readonly List<Rectangle> confettiDirty = new List<Rectangle>();
        static Color[] confettiCols; static C.Theme confettiFor;
        static readonly Dictionary<C.Theme, Color[]> confettiColsMap = new Dictionary<C.Theme, Color[]>();
        static readonly Color[] confettiBase = { Color.FromArgb(255, 210, 63), Color.FromArgb(255, 60, 142), Color.FromArgb(140, 90, 255), Color.FromArgb(255, 246, 208), Color.FromArgb(70, 224, 255) };
        static Color[] ConfettiCols { get { if (confettiFor != C.Cur) { confettiFor = C.Cur; confettiCols = ConfettiColsFor(C.Cur); } return confettiCols; } }
        static Color[] ConfettiColsFor(C.Theme t)
        {
            Color[] cols;
            if (confettiColsMap.TryGetValue(t, out cols)) return cols;
            cols = new Color[confettiBase.Length];
            for (int i = 0; i < cols.Length; i++) cols[i] = C.TFor(t, confettiBase[i]);
            confettiColsMap[t] = cols;
            return cols;
        }
        readonly Random confRng = new Random();
        const float ConfTop = HeaderH + 10;

        static bool BitsFall { get { return C.Cur.Bits == 1; } } // snow comes down; the rest rise
        void NewBit(ref Bit b, bool anywhere)
        {
            int k = C.Cur.Bits; Func<float> rnd = () => (float)confRng.NextDouble();
            b.X = -EX + rnd() * (W + 2 * EX);
            b.Y = anywhere ? ConfTop + rnd() * (H - ConfTop) : BitsFall ? ConfTop - 6 : H + 8;
            b.VY = k == 9 ? 7 + rnd() * 9 : k == 1 ? 10 + rnd() * 12 : k == 8 ? 3 + rnd() * 4 : k == 7 ? 8 + rnd() * 8 : k == 2 ? 14 + rnd() * 18 : 12 + rnd() * 16;
            b.Sway = (k == 1 ? 14 : 6) + rnd() * 10; b.Phase = rnd() * 6.28f;
            b.Rot = rnd() * 360; b.VR = (k == 4 || k == 8 || k == 2 ? 0 : rnd() * 160 - 80);
            b.Size = k == 9 ? 3.5f + rnd() * 5f : k == 1 ? 1.5f + rnd() * 1.8f : k == 2 ? 1.4f + rnd() * 1.2f : k == 8 ? 1f + rnd() * 1.2f : k == 4 ? 2.5f + rnd() : k == 6 ? 3f + rnd() * 2 : 3.5f + rnd() * 2.5f;
            b.Col = confRng.Next(ConfettiCols.Length);
        }

        RectangleF BitRect(ref Bit b, float sec)
        {
            float x = b.X + (float)Math.Sin(sec * 0.9 + b.Phase) * b.Sway, pad = C.Cur.Bits == 2 || C.Cur.Bits == 8 || C.Cur.Bits == 9 ? b.Size * 3 : b.Size; // glowing ones reach further
            return new RectangleF(x - pad - 2, b.Y - pad - 2, pad * 2 + 4, pad * 2 + 4);
        }

        void UpdateConfetti(float dt)
        {
            confettiDirty.Clear();
            if (lite || hiddenForGame) return;
            int n = fullscreen ? 46 : 32;
            if (confetti == null || confetti.Length != n) { confetti = new Bit[n]; for (int i = 0; i < n; i++) NewBit(ref confetti[i], true); }
            float sec = (float)clock.Elapsed.TotalSeconds;
            bool trackDirty = card == null;
            for (int i = 0; i < confetti.Length; i++)
            {
                var before = trackDirty ? BitRect(ref confetti[i], sec - dt) : RectangleF.Empty;
                if (BitsFall) { confetti[i].Y += confetti[i].VY * dt; if (confetti[i].Y > H + 8) NewBit(ref confetti[i], false); }
                else { confetti[i].Y -= confetti[i].VY * dt; if (confetti[i].Y < ConfTop) NewBit(ref confetti[i], false); }
                confetti[i].Rot += confetti[i].VR * dt;
                if (trackDirty) { confettiDirty.Add(ToScreen(before)); confettiDirty.Add(ToScreen(BitRect(ref confetti[i], sec))); }
            }
        }

        Rectangle ToScreen(RectangleF r)
        {
            return Rectangle.FromLTRB((int)Math.Floor(r.X * scale + offX) - 1, (int)Math.Floor(r.Y * scale + offY) - 1, (int)Math.Ceiling(r.Right * scale + offX) + 1, (int)Math.Ceiling(r.Bottom * scale + offY) + 1);
        }

        readonly PointF[] confPts = new PointF[4];
        void DrawConfetti(Gfx g)
        {
            if (lite || confetti == null || (settingsAnim > 0.98f && !g.OnCard) || C.Cur.Calm) return;
            float sec = (float)clock.Elapsed.TotalSeconds;
            var pts = confPts;
            int kind = C.Cur.Bits;
            using (var br = new SolidBrush(Color.White))
            using (var pen = (kind == 6 || kind == 7 || kind == 9) ? new Pen(Color.White, 1.1f) : null)
            {
                if (pen != null && (kind == 6 || kind == 7)) { pen.StartCap = LineCap.Round; pen.EndCap = LineCap.Round; }
                for (int i = 0; i < confetti.Length; i++)
                {
                    var b = confetti[i];
                    float x = b.X + (float)Math.Sin(sec * 0.9 + b.Phase) * b.Sway, y = b.Y;
                    // fades in at the bottom and out before the header
                    float a = Draw.Clamp01((y - ConfTop) / 90f) * Draw.Clamp01((H + 8 - y) / 40f) * 0.5f;
                    if (a < 0.02f) continue;
                    if (kind == 4) y = (float)Math.Round(y / 4) * 4; // pixels move in steps, like an old game
                    if (kind != 0 && DrawBit(g, kind, b, x, y, a, sec, br, pen, ConfettiCols)) continue;
                    float flip = (float)Math.Abs(Math.Cos(sec * 2.2 + b.Phase)); // a little flutter
                    float hw = b.Size, hh = b.Size * 0.55f * (0.35f + 0.65f * flip);
                    br.Color = C.A(ConfettiCols[b.Col], a);
                    if (g.OnCard)
                    {
                        var st = g.Save();
                        g.TranslateTransform(x, y); g.RotateTransform(b.Rot);
                        g.FillRectangle(br, -hw, -hh, hw * 2, hh * 2);
                        g.Restore(st);
                        continue;
                    }
                    double r = b.Rot * Math.PI / 180;
                    float c = (float)Math.Cos(r), sn = (float)Math.Sin(r);
                    pts[0] = new PointF(x + (-hw * c - -hh * sn), y + (-hw * sn + -hh * c));
                    pts[1] = new PointF(x + (hw * c - -hh * sn), y + (hw * sn + -hh * c));
                    pts[2] = new PointF(x + (hw * c - hh * sn), y + (hw * sn + hh * c));
                    pts[3] = new PointF(x + (-hw * c - hh * sn), y + (-hw * sn + hh * c));
                    g.FillPolygon(br, pts);
                }
            }
        }

        // the other kinds of bits (see Theme.Bits); false: drawn as confetti
        bool DrawBit(Gfx g, int kind, Bit b, float x, float y, float a, float sec, SolidBrush br, Pen pen, Color[] cols)
        {
            float s = b.Size;
            switch (kind)
            {
                case 9: // a glassy bubble: a thin bright rim, a faint inside, a shine at the top left
                {
                    float rr = s * 1.6f;
                    br.Color = Color.FromArgb((int)(60 * a), 200, 235, 255); g.FillEllipse(br, x - rr, y - rr, rr * 2, rr * 2);
                    pen.Color = Color.FromArgb((int)(255 * Math.Min(1, a * 1.6f)), 230, 248, 255); g.DrawEllipse(pen, x - rr, y - rr, rr * 2, rr * 2);
                    br.Color = Color.FromArgb((int)(255 * Math.Min(1, a * 1.8f)), 255, 255, 255); g.FillEllipse(br, x - rr * 0.55f, y - rr * 0.6f, rr * 0.5f, rr * 0.35f);
                    return true;
                }
                case 1: // snow
                    br.Color = Color.FromArgb((int)(255 * Math.Min(1, a * 1.6f)), 245, 250, 255); g.FillEllipse(br, x - s, y - s, s * 2, s * 2);
                    return true;
                case 2: // embers: warm, glowing, flickering
                {
                    float fl = 0.6f + 0.4f * (float)Math.Sin(sec * 7 + b.Phase * 3);
                    var col = cols[b.Col % 2 == 0 ? 0 : 1];
                    br.Color = C.A(col, a * 0.35f * fl); g.FillEllipse(br, x - s * 3, y - s * 3, s * 6, s * 6);
                    br.Color = C.A(Color.FromArgb(255, 240, 200), Math.Min(1, a * 2f) * fl); g.FillEllipse(br, x - s, y - s, s * 2, s * 2);
                    return true;
                }
                case 4: // pixels: plain squares, no turning
                    br.Color = C.A(cols[b.Col], a * 1.4f); g.FillRectangle(br, (float)Math.Round(x / 2) * 2 - s / 2, y - s / 2, s, s);
                    return true;
                case 6: // pen sparkles: a small hand-drawn star
                {
                    var st = g.Save(); g.TranslateTransform(x, y); g.RotateTransform(b.Rot);
                    pen.Width = 1.3f; pen.Color = C.A(cols[b.Col], a * 1.6f);
                    g.DrawLine(pen, -s, 0, s, 0); g.DrawLine(pen, 0, -s, 0, s); g.DrawLine(pen, -s * 0.6f, -s * 0.6f, s * 0.6f, s * 0.6f);
                    g.Restore(st);
                    return true;
                }
                case 7: // packing peanuts: little cream curls
                {
                    var st = g.Save(); g.TranslateTransform(x, y); g.RotateTransform(b.Rot);
                    pen.Width = s * 0.9f; pen.Color = Color.FromArgb((int)(255 * Math.Min(1, a * 1.7f)), 240, 228, 200);
                    g.DrawArc(pen, -s, -s * 0.6f, s * 2, s * 1.6f, 200, 140);
                    g.Restore(st);
                    return true;
                }
                case 8: // stars: tiny points of light that twinkle
                {
                    float tw = 0.35f + 0.65f * (float)Math.Pow(Math.Sin(sec * 1.7 + b.Phase * 2) * 0.5 + 0.5, 3);
                    br.Color = C.A(Color.FromArgb(220, 230, 255), Math.Min(1, a * 2) * tw * 0.35f); g.FillEllipse(br, x - s * 3, y - s * 3, s * 6, s * 6);
                    br.Color = C.A(Color.FromArgb(240, 245, 255), Math.Min(1, a * 2) * tw); g.FillEllipse(br, x - s, y - s, s * 2, s * 2);
                    return true;
                }
            }
            return false;
        }

        // ---- the header's sign board dots twinkle now and then (Background C)
        void DrawTwinkles(Gfx g) { }
        void DrawHeaderTwinkles(Gfx g, float ext, float sec)
        {
            if (lite || bulbCream == null || C.Cur.Calm) return;
            const int Slots = 22; const double Period = 3.2;
            int cols = (int)((W + 2 * ext) / 14), rows = (int)((HeaderH - 30) / 14);
            for (int k = 0; k < Slots; k++)
            {
                double ph = sec / Period + k * 0.618;
                long cyc = (long)Math.Floor(ph); double f = ph - cyc;
                if (f > 0.35) continue; // each slot is lit for a short moment, then waits
                uint h = (uint)(cyc * 2654435761L + k * 40503L);
                h ^= h >> 13; h *= 0x5bd1e995; h ^= h >> 15;
                int cx = (int)(h % (uint)Math.Max(1, cols)), cy = (int)((h / 7919) % (uint)Math.Max(1, rows));
                float x = -ext - (ext % 14) + 7 + cx * 14, y = 7 + cy * 14;
                if (!titleKeepOut.IsEmpty && titleKeepOut.Contains(x, y)) continue; // not over the title (it is drawn underneath now)
                float lvl = (float)Math.Sin(f / 0.35 * Math.PI);
                int step = Math.Max(0, Math.Min(BulbSteps - 1, (int)Math.Round(lvl * (BulbSteps - 1))));
                var spr = ((k & 1) == 0 ? bulbYellow : bulbCream)[step];
                float sz = 12 * (0.5f + 0.5f * lvl);
                g.DrawImage(spr, new RectangleF(x - sz / 2, y - sz / 2, sz, sz));
            }
        }

        // a soft blur, done on the pixels themselves so it looks the same everywhere: a box blur across, then down,
        // repeated (three boxes in a row come out close to a smooth, round blur)
        static void BoxBlur(Bitmap bmp, int radius, int passes)
        {
            var rect = new Rectangle(0, 0, bmp.Width, bmp.Height);
            var data = bmp.LockBits(rect, ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb);
            try
            {
                int w = bmp.Width, h = bmp.Height, n = w * h;
                var px = new int[n]; Marshal.Copy(data.Scan0, px, 0, n);
                var tmp = new int[n];
                for (int pass = 0; pass < passes; pass++)
                {
                    BlurLine(px, tmp, w, h, radius, 1, w);  // across each row
                    BlurLine(tmp, px, h, w, radius, w, 1);  // down each column
                }
                Marshal.Copy(px, 0, data.Scan0, n);
            }
            finally { bmp.UnlockBits(data); }
        }
        // one blur direction: len pixels a line (step apart), lines lines (lineStep apart); a running sum per channel
        static void BlurLine(int[] src, int[] dst, int len, int lines, int r, int step, int lineStep)
        {
            int win = r * 2 + 1;
            for (int l = 0; l < lines; l++)
            {
                int o = l * lineStep; long sa = 0, sr = 0, sg = 0, sb = 0;
                for (int i = -r; i <= r; i++) { int c = src[o + Math.Max(0, Math.Min(len - 1, i)) * step]; sa += (c >> 24) & 255; sr += (c >> 16) & 255; sg += (c >> 8) & 255; sb += c & 255; }
                for (int i = 0; i < len; i++)
                {
                    dst[o + i * step] = (int)((sa / win) << 24 | (sr / win) << 16 | (sg / win) << 8 | (sb / win));
                    int cOut = src[o + Math.Max(0, i - r) * step], cIn = src[o + Math.Min(len - 1, i + r + 1) * step];
                    sa += ((cIn >> 24) & 255) - ((cOut >> 24) & 255); sr += ((cIn >> 16) & 255) - ((cOut >> 16) & 255);
                    sg += ((cIn >> 8) & 255) - ((cOut >> 8) & 255); sb += (cIn & 255) - (cOut & 255);
                }
            }
        }
        // the BINGE backdrop picture (Backdrop 12): a pack cover, cropped to the shape of the top of the page, blurred
        // and darkened. With BingeStyle.DynamicHero, dynamically follows the hovered or opened pack with async blur + smooth crossfade.
        readonly Dictionary<Pack, Bitmap> heroCache = new Dictionary<Pack, Bitmap>();
        readonly ImageAttributes heroFadeAttr = new ImageAttributes();
        Pack heroPack, heroWantPack; double heroWantAt; Bitmap heroPrev; float heroFade = 1f; int heroGen; bool heroBuilding;

        void ClearHeroWalls()
        {
            heroGen++;
            bool wallInCache = false;
            foreach (var b in heroCache.Values) { if (b == heroWall) wallInCache = true; if (b != null) b.Dispose(); }
            heroCache.Clear();
            if (heroWall != null && !wallInCache) heroWall.Dispose();
            heroWall = null; heroPrev = null; heroPack = null; heroWantPack = null; heroFade = 1f; heroBuilding = false;
        }
        static Bitmap CropHeroRaw(Image src, float aspect)
        {
            const int bw = 520; int bh = Math.Max(1, (int)(bw / Math.Max(0.5f, aspect)));
            float sk = Math.Max((float)bw / src.Width, (float)bh / src.Height), sw = bw / sk, sh = bh / sk;
            var crop = new RectangleF((src.Width - sw) / 2, (src.Height - sh) / 2, sw, sh);
            var big = new Bitmap(bw, bh, PixelFormat.Format32bppArgb);
            using (var bg = Graphics.FromImage(big))
            {
                bg.InterpolationMode = InterpolationMode.HighQualityBilinear;
                bg.DrawImage(src, new RectangleF(0, 0, bw, bh), crop, GraphicsUnit.Pixel);
            }
            return big;
        }
        static void BlurHeroRaw(Bitmap big, Color bgCol)
        {
            BoxBlur(big, 14, 3);
            using (var ia = new ImageAttributes())
            using (var gray = (Bitmap)big.Clone())
            using (var gg = Graphics.FromImage(big))
            {
                const float k0 = 0.5f, kr = 0.5f * 0.3f, kg = 0.5f * 0.59f, kb = 0.5f * 0.11f;
                ia.SetColorMatrix(new ColorMatrix(new[] {
                    new float[] { k0 + kr, kr, kr, 0, 0 }, new float[] { kg, k0 + kg, kg, 0, 0 }, new float[] { kb, kb, k0 + kb, 0, 0 },
                    new float[] { 0, 0, 0, 1, 0 }, new float[] { 0, 0, 0, 0, 1 } }));
                gg.DrawImage(gray, new Rectangle(0, 0, big.Width, big.Height), 0, 0, big.Width, big.Height, GraphicsUnit.Pixel, ia);
                using (var b = new SolidBrush(Color.FromArgb(204, bgCol))) gg.FillRectangle(b, 0, 0, big.Width, big.Height);
            }
        }
        Bitmap MakeHeroWall(float aspect)
        {
            try
            {
                var pool = packs.Where(p => p.Installed && p.Cover != null).ToList();
                if (pool.Count == 0) return null;
                var pk = pool[(heroPick & int.MaxValue) % pool.Count];
                var big = CropHeroRaw(pk.Cover, aspect);
                BlurHeroRaw(big, C.Bg);
                heroPack = pk; heroCache[pk] = big;
                return big;
            }
            catch { return null; }
        }
        void UpdateHeroWall(float dt, double now)
        {
            if (!C.IsBinge || !BingeStyle.DynamicHero || lite) return;
            if (heroFade < 1f)
            {
                heroFade = Math.Min(1f, heroFade + dt / 0.32f);
                if (heroFade >= 1f) heroPrev = null;
                if (card == null && bgLayer != null) { bgLayer.Dispose(); bgLayer = null; }
                moving = true;
            }
            Pack want = null;
            if (Detail && sel >= 0 && sel < packs.Length && packs[sel].Cover != null) want = packs[sel];
            else if (!settingsOpen && !OverlayUp)
            {
                int hi = padNav ? focusTile : hoverTile;
                if (hi >= 0 && hi < items.Length && items[hi].P != null && items[hi].P.Cover != null) want = items[hi].P;
            }
            if (want == null || want == heroPack) { heroWantPack = null; return; }
            if (want != heroWantPack) { heroWantPack = want; heroWantAt = now; }
            if (!Detail && now - heroWantAt < 140) return;
            Bitmap cached;
            if (heroCache.TryGetValue(want, out cached))
            {
                heroPrev = heroWall; heroWall = cached; heroPack = want; heroFade = heroPrev != null ? 0f : 1f;
                if (card == null && bgLayer != null) { bgLayer.Dispose(); bgLayer = null; }
                FullFor(380);
                return;
            }
            if (heroBuilding) return;
            float aspect = Math.Max(0.5f, (W + 2 * EX) / Math.Max(1f, H * 0.7f));
            Bitmap raw;
            try { raw = CropHeroRaw(want.Cover, aspect); } catch { return; }
            int gen = heroGen; Color bgCol = C.Bg; var targetPack = want;
            heroBuilding = true;
            System.Threading.ThreadPool.QueueUserWorkItem(_ =>
            {
                try { BlurHeroRaw(raw, bgCol); }
                catch { raw.Dispose(); raw = null; }
                try
                {
                    BeginInvoke((Action)(() =>
                    {
                        heroBuilding = false;
                        if (raw == null || IsDisposed || gen != heroGen || !C.IsBinge) { if (raw != null) raw.Dispose(); return; }
                        if (heroCache.Count >= 10)
                        {
                            Pack drop = null;
                            foreach (var k in heroCache.Keys) if (k != heroPack && k != targetPack) { drop = k; break; }
                            if (drop != null) { if (heroPrev == heroCache[drop]) heroPrev = null; heroCache[drop].Dispose(); heroCache.Remove(drop); }
                        }
                        heroCache[targetPack] = raw;
                        heroPrev = heroWall; heroWall = raw; heroPack = targetPack; heroFade = heroPrev != null ? 0f : 1f;
                        if (card == null && bgLayer != null) { bgLayer.Dispose(); bgLayer = null; }
                        FullFor(380);
                    }));
                }
                catch { if (raw != null) raw.Dispose(); heroBuilding = false; }
            });
        }
        Bitmap backdropTex; string backdropKey;
        static readonly PointF[] xpBeams = { new PointF(0.62f, 120), new PointF(0.74f, 80), new PointF(0.86f, 140) };
        // caches repeating horizontal lines / scanlines / stone blocks as a single bitmap on Direct2D (1 draw call instead of 300-2500)
        Bitmap EnsureBackdropPattern(int bd, int w, int h, Action<Graphics> paint)
        {
            string key = bd + "|" + C.Cur.Name + "|" + w + "|" + h;
            if (backdropTex != null && backdropKey == key) return backdropTex;
            if (backdropTex != null) { backdropTex.Dispose(); backdropTex = null; }
            backdropKey = key;
            var bmp = new Bitmap(Math.Max(1, w), Math.Max(1, h), PixelFormat.Format32bppPArgb);
            using (var gg = Graphics.FromImage(bmp)) { gg.Clear(Color.Transparent); paint(gg); }
            return backdropTex = bmp;
        }
        void DrawBandPattern(Gfx g, int bd, Color col, float startOff, float step, float thickness, float pad)
        {
            float bh = Math.Max(1, H + pad - HeaderH);
            if (!g.OnCard)
            {
                using (var b = new SolidBrush(col))
                    for (float y = HeaderH + startOff; y < H + pad; y += step) g.FillRectangle(b, -EX, y, W + 2 * EX, thickness);
                return;
            }
            int ih = (int)Math.Ceiling(bh);
            var tex = EnsureBackdropPattern(bd, 4, ih * 2, gg =>
            {
                gg.ScaleTransform(1, 2);
                using (var b = new SolidBrush(col))
                    for (float y = startOff; y < ih; y += step) gg.FillRectangle(b, 0, y, 4, thickness);
            });
            g.DrawImage(tex, -EX, HeaderH, W + 2 * EX, ih);
        }
        void DrawBackdrop(Gfx g)
        {
            int bd = C.Cur.Backdrop;
            if (bd == 5)
            {
                // notebook paper: faint ruled lines and a red margin line
                DrawBandPattern(g, bd, C.A(C.Teal, 0.07f), 26, 28, 1.2f, 4);
                using (var b = new SolidBrush(C.A(C.Pink, 0.16f))) g.FillRectangle(b, -EX + 34, HeaderH, 1.5f, H - HeaderH + 4);
                return;
            }
            if (bd == 10)
            {
                // blocks: the page as faint squares of slightly different shades, like a wall of stone
                const int bs = 32;
                int cols = Math.Max(1, (int)Math.Ceiling((W + 2 * EX) / (double)bs));
                int rows = Math.Max(1, (int)Math.Ceiling((H + 4 - HeaderH) / (double)bs));
                if (g.OnCard)
                {
                    var tex = EnsureBackdropPattern(bd, cols * bs, rows * bs, gg =>
                    {
                        using (var dk = new SolidBrush(Color.FromArgb(22, 0, 0, 0))) using (var lt = new SolidBrush(Color.FromArgb(8, 255, 255, 255)))
                            for (int gy = 0; gy < rows; gy++)
                                for (int gx = 0; gx < cols; gx++)
                                {
                                    uint h = (uint)(gx * 73856093) ^ (uint)(gy * 19349663); h ^= h >> 13; h *= 0x5bd1e995; h ^= h >> 15;
                                    if (h % 3 == 0) continue;
                                    gg.FillRectangle(h % 3 == 1 ? dk : lt, gx * bs, gy * bs, bs - 1, bs - 1);
                                }
                    });
                    g.DrawImage(tex, -EX, HeaderH, cols * bs, rows * bs);
                    return;
                }
                using (var dk = new SolidBrush(Color.FromArgb(22, 0, 0, 0))) using (var lt = new SolidBrush(Color.FromArgb(8, 255, 255, 255)))
                    for (int gy = 0; gy < rows; gy++)
                        for (int gx = 0; gx < cols; gx++)
                        {
                            uint h = (uint)(gx * 73856093) ^ (uint)(gy * 19349663); h ^= h >> 13; h *= 0x5bd1e995; h ^= h >> 15;
                            if (h % 3 == 0) continue;
                            g.FillRectangle(h % 3 == 1 ? dk : lt, -EX + gx * bs, HeaderH + gy * bs, bs - 1, bs - 1);
                        }
                return;
            }
            if (bd == 9)
            {
                // an old phosphor screen: a faint glow in the middle, scan lines, and corners that fall off into the dark
                Glow(g, W / 2f, H / 2f, Math.Max(W, H) * 0.6f, C.T(Color.White), 0.06f);
                DrawBandPattern(g, bd, Color.FromArgb(22, 0, 0, 0), 0, 3, 1.3f, 4);
                const float v = 90;
                var edge = Color.FromArgb(120, 0, 0, 0);
                using (var b = Gfx.Lin(new RectangleF(-EX, H - v, W + 2 * EX, v + 1), Color.FromArgb(0, 0, 0, 0), edge, LinearGradientMode.Vertical)) g.FillRectangle(b, -EX, H - v, W + 2 * EX, v);
                using (var b = Gfx.Lin(new RectangleF(-EX, 0, v + 1, H), edge, Color.FromArgb(0, 0, 0, 0), LinearGradientMode.Horizontal)) g.FillRectangle(b, -EX, HeaderH, v, H - HeaderH);
                using (var b = Gfx.Lin(new RectangleF(W + EX - v - 1, 0, v + 1, H), Color.FromArgb(0, 0, 0, 0), edge, LinearGradientMode.Horizontal)) g.FillRectangle(b, W + EX - v, HeaderH, v, H - HeaderH);
                return;
            }
            if (bd == 12)
            {
                // streaming night: one installed pack's cover (another one each launch), blurred and dim across the top of
                // the page like the featured show of a streaming app, fading into black at the bottom and on the left,
                // with a low red glow coming up from below
                var top = new RectangleF(-EX, 0, W + 2 * EX, H * 0.7f);
                if (heroWall == null) heroWall = MakeHeroWall(top.Width / top.Height);
                if (heroPrev != null && heroFade < 0.999f)
                {
                    g.DrawImage(heroPrev, top);
                    if (heroWall != null) g.DrawImageAlpha(heroWall, top, Draw.EaseOut(heroFade), heroFadeAttr);
                }
                else if (heroWall != null) g.DrawImage(heroWall, top);
                var clear = Color.FromArgb(0, C.Bg);
                // the fade ends a few pixels early and solid background covers the rest, so no edge of the picture shows
                var fadeR = new RectangleF(top.X, top.Y + top.Height * 0.3f, top.Width, top.Height * 0.7f - 3);
                using (var b = Gfx.Lin(new RectangleF(fadeR.X, fadeR.Y - 1, fadeR.Width, fadeR.Height + 2), clear, C.Bg, LinearGradientMode.Vertical)) g.FillRectangle(b, fadeR);
                using (var b = new SolidBrush(C.Bg)) g.FillRectangle(b, top.X, fadeR.Bottom - 0.5f, top.Width, top.Bottom - fadeR.Bottom + 2);
                var leftR = new RectangleF(top.X, top.Y, top.Width * 0.55f, top.Height);
                using (var b = Gfx.Lin(leftR, Color.FromArgb(190, C.Bg), clear, LinearGradientMode.Horizontal)) g.FillRectangle(b, leftR);
                Glow(g, W / 2f, H + 60, W * 0.75f, C.Pink, 0.07f); // just a warm hint of red from below
                return;
            }
            if (bd == 11)
            {
                // a sunny sky over green hills, faint behind the page: the picture is blended into the theme's background
                // once (so the tiles stay easy to read) and then only drawn
                var sky = new RectangleF(-EX, HeaderH, W + 2 * EX, H - HeaderH);
                if (xpWall == null)
                {
                    try
                    {
                        using (var src = Native.Res("bg_xp.jpg"))
                        {
                            xpWall = new Bitmap(src.Width, src.Height, PixelFormat.Format32bppPArgb);
                            using (var wg = Graphics.FromImage(xpWall))
                            {
                                wg.DrawImage(src, 0, 0, src.Width, src.Height);
                                using (var b = new SolidBrush(Color.FromArgb(205, C.Bg))) wg.FillRectangle(b, 0, 0, src.Width, src.Height); // about a fifth of the picture shows
                            }
                        }
                    }
                    catch { xpWall = null; }
                }
                if (xpWall != null)
                {
                    // fills the page, cropping whatever does not fit, anchored at the bottom so the hills stay in view
                    float k = Math.Max(sky.Width / xpWall.Width, sky.Height / xpWall.Height), dw = xpWall.Width * k, dh = xpWall.Height * k;
                    g.DrawImage(xpWall, sky.X + (sky.Width - dw) / 2, sky.Bottom - dh, dw, dh);
                }
                // soft beams of light fanning down from the top right, like a glossy desktop from those years
                for (int i = 0; i < xpBeams.Length; i++)
                {
                    var bm = xpBeams[i];
                    float sx = W * 0.98f, sy = HeaderH - 20, ex = W * bm.X - 260, ey = H + 10;
                    var beam = new[] { new PointF(sx - 10, sy), new PointF(sx + 10, sy), new PointF(ex + bm.Y / 2, ey), new PointF(ex - bm.Y / 2, ey) };
                    using (var b = Gfx.Lin(new RectangleF(ex - 200, sy, sx - ex + 400, ey - sy), Color.FromArgb(26, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), LinearGradientMode.Vertical)) g.FillPolygon(b, beam);
                }
                return;
            }
            if (bd == 8)
            {
                // store-app: a soft light from the top of the page, nothing else
                var top = new RectangleF(-EX, HeaderH, W + 2 * EX, 260);
                using (var b = Gfx.Lin(top, C.A(StageTop, 0.28f), C.A(StageTop, 0f), LinearGradientMode.Vertical)) g.FillRectangle(b, top);
                return;
            }
            if (bd == 3)
            {
                // scan lines, like an old screen
                DrawBandPattern(g, bd, Color.FromArgb(11, 0, 0, 0), 0, 3, 1.2f, 4);
            }
            if (bd == 2)
            {
                // Cardboard: the flutes inside a box, as faint bands across the page
                DrawBandPattern(g, bd, Color.FromArgb(9, 255, 230, 190), 0, 12, 5, 10);
            }
            if (glowPurple == null) { glowPurple = GlowSprite(260, C.Purple, 0.16f); glowPink = GlowSprite(220, C.Pink, 0.10f); }
            // the header's purple spotlight carries on down onto the page
            if (glowStage == null) glowStage = GlowSprite(380, StageTop, 0.22f);
            g.DrawImage(glowStage, W * 0.18f - 380, 30 - 380, 760, 760);
            g.DrawImage(glowPurple, 900 - 260, 520 - 260, 520, 520);
            g.DrawImage(glowPink, 120 - 220, 560 - 220, 440, 440);
        }

        // the PLAY button in a theme's own style (Theme.Play): draws the button and returns the area its icon and words sit in
        // the big PLAY button of the theme in use, without its words: the face (with the marquee bulbs of the Party
        // button), and the colors its words, disc and arrow take. Also drawn small on the Themes page, for each theme
        RectangleF DrawPlayChrome(Gfx g, ref RectangleF r, int ps, float h, float a, float sec, out Color textCol, out Color triCol, out Color discCol, out bool disc)
        {
            const float rad = 16, rim = 9;
            RectangleF face;
            textCol = C.Ink; triCol = C.Yellow; discCol = C.Ink; disc = true;
            if (ps == 0)
            {
                r.Y -= 3 * h;
                using (var sp = Draw.RR(new RectangleF(r.X, r.Y + 6 + 3 * h, r.Width, r.Height), rad))
                using (var sb = new SolidBrush(C.A(C.T(Color.FromArgb(179, 138, 28)), a))) g.FillPath(sb, sp);
                using (var path = Draw.RR(r, rad)) using (var b = new SolidBrush(C.A(C.T(Color.FromArgb(190, 128, 18)), a))) g.FillPath(b, path);
                face = new RectangleF(r.X + rim, r.Y + rim, r.Width - rim * 2, r.Height - rim * 2);
                using (var path = Draw.RR(face, rad - rim + 2)) using (var b = new SolidBrush(C.A(C.Lerp(C.Yellow, C.T(Color.FromArgb(255, 226, 110)), h), a))) g.FillPath(b, path);
                if (bulbYellow != null)
                {
                    int n = (int)((r.Width - rad * 2) / 19) + 1;
                    float gap = (r.Width - rad * 2) / Math.Max(1, n - 1);
                    for (int row = 0; row < 2; row++)
                        for (int i = 0; i < n; i++)
                        {
                            int idx = row == 0 ? i : 2 * n - 1 - i;
                            float lvl;
                            if (h > 0.02f && !lite) { double w = Math.Cos(idx * 0.7 - sec * 9) * 0.5 + 0.5; lvl = 0.3f + 0.7f * (float)Math.Pow(w, 2); lvl = 0.45f + (lvl - 0.45f) * h; }
                            else lvl = ((idx & 1) == 0 ? 0.55f : 0.4f) + (lite ? 0 : 0.1f * (float)Math.Sin(sec * 1.6 + idx));
                            int step = Math.Max(0, Math.Min(BulbSteps - 1, (int)Math.Round(lvl * (BulbSteps - 1))));
                            var spr = ((idx & 1) == 0 ? bulbCream : bulbYellow)[step];
                            float bx = r.X + rad + i * gap, by = row == 0 ? r.Y + rim / 2 : r.Bottom - rim / 2;
                            var bd = new RectangleF(bx - 8.5f, by - 8.5f, 17, 17);
                            if (a >= 0.998f) g.DrawImage(spr, bd);
                            else using (var ia = new ImageAttributes())
                            {
                                Gfx.SetAlpha(ia, a);
                                g.DrawImage(spr, new[] { bd.Location, new PointF(bd.Right, bd.Y), new PointF(bd.X, bd.Bottom) }, new RectangleF(0, 0, spr.Width, spr.Height), GraphicsUnit.Pixel, ia);
                            }
                        }
                }
            }
            else
            {
                face = DrawPlayFace(g, ref r, ps, h, a);
                if (ps == 1 || ps == 3) { textCol = Color.White; triCol = Color.White; disc = false; }
                else if (ps == 10) { textCol = Color.White; triCol = Color.White; disc = false; }
                else if (ps == 16) { textCol = Color.FromArgb(20, 20, 20); triCol = textCol; disc = false; } // black on the white button
                else if (ps == 2) { textCol = C.Yellow; triCol = C.Yellow; disc = false; }
                else if (ps == 5) { textCol = C.T(Color.FromArgb(70, 42, 20)); discCol = textCol; triCol = C.T(Color.FromArgb(226, 190, 128)); }
            }
            return face;
        }
        // the round disc and the play arrow at the left of the PLAY button
        void DrawPlayIcon(Gfx g, int ps, float cx, float cy, float h, float a, float sec, Color triCol, Color discCol, bool disc)
        {
            const float d = 38;
            float ds = 1 + 0.06f * h * (float)Math.Sin(sec * 8);
            if (disc) using (var b = new SolidBrush(C.A(discCol, a))) g.FillEllipse(b, cx - d / 2 * ds, cy - d / 2 * ds, d * ds, d * ds);
            using (var tp = new GraphicsPath())
            {
                float tk = disc ? 1f : 1.25f * ds;
                tp.AddPolygon(new[] { new PointF(cx - 6 * tk, cy - 9 * tk), new PointF(cx + 10 * tk, cy), new PointF(cx - 6 * tk, cy + 9 * tk) });
                if (ps == 3) using (var sh = new SolidBrush(C.A(Color.FromArgb(63, 63, 63), a))) using (var m = new Matrix()) { m.Translate(2, 2); using (var tp2 = (GraphicsPath)tp.Clone()) { tp2.Transform(m); g.FillPath(sh, tp2); } }
                using (var tb = new SolidBrush(C.A(triCol, a))) g.FillPath(tb, tp);
            }
        }

        RectangleF DrawPlayFace(Gfx g, ref RectangleF r, int ps, float h, float a)
        {
            const float rad = 16;
            if (ps == 16)
            {
                // a streaming button: plain white, a little gray on hover, softly rounded
                using (var path = Draw.RR(r, 6)) using (var b = new SolidBrush(C.A(C.Lerp(Color.FromArgb(244, 244, 244), Color.FromArgb(206, 206, 206), h), a))) g.FillPath(b, path);
                return new RectangleF(r.X + 6, r.Y + 6, r.Width - 12, r.Height - 12);
            }
            if (ps == 1)
            {
                // a store button: a flat green bar, a little brighter on hover
                using (var path = Draw.RR(r, 6))
                using (var b = Gfx.Lin(r, C.A(C.Lerp(Color.FromArgb(117, 183, 36), Color.FromArgb(140, 205, 60), h), a), C.A(C.Lerp(Color.FromArgb(78, 138, 24), Color.FromArgb(96, 160, 32), h), a), LinearGradientMode.Vertical)) g.FillPath(b, path);
                return new RectangleF(r.X + 6, r.Y + 6, r.Width - 12, r.Height - 12);
            }
            if (ps == 2)
            {
                // a phosphor readout: dark inside, a double bright edge, filled in faintly on hover
                using (var path = Draw.RR(r, 10)) using (var b = new SolidBrush(C.A(C.Lerp(C.Panel, C.Yellow, 0.06f + 0.12f * h), a))) g.FillPath(b, path);
                using (var path = Draw.RR(r, 10)) using (var pen = new Pen(C.A(C.Yellow, a), 2.2f)) g.DrawPath(pen, path);
                var inner = r; inner.Inflate(-5, -5);
                using (var path = Draw.RR(inner, 7)) using (var pen = new Pen(C.A(C.Yellow, a * 0.45f), 1f)) g.DrawPath(pen, path);
                return inner;
            }
            if (ps == 3)
            {
                // a stone button: gray face, light top and left edges, dark bottom and right, a black outline; blue-ish on hover
                var face = C.Lerp(Color.FromArgb(111, 111, 111), Color.FromArgb(126, 136, 191), h);
                using (var b = new SolidBrush(C.A(Color.Black, a))) g.FillRectangle(b, r);
                var inR = r; inR.Inflate(-2, -2);
                using (var b = new SolidBrush(C.A(face, a))) g.FillRectangle(b, inR);
                using (var b = new SolidBrush(C.A(C.Lerp(face, Color.White, 0.35f), a))) { g.FillRectangle(b, inR.X, inR.Y, inR.Width, 3); g.FillRectangle(b, inR.X, inR.Y, 3, inR.Height); }
                using (var b = new SolidBrush(C.A(C.Lerp(face, Color.Black, 0.45f), a))) { g.FillRectangle(b, inR.X, inR.Bottom - 4, inR.Width, 4); g.FillRectangle(b, inR.Right - 3, inR.Y, 3, inR.Height); }
                return new RectangleF(r.X + 6, r.Y + 6, r.Width - 12, r.Height - 12);
            }
            if (ps == 4)
            {
                // an arcade button: a hard shadow in the second color that the button presses into on hover
                float off = 7 * (1 - h);
                r.X -= 3 * (1 - h); r.Y -= 3 * (1 - h);
                using (var path = Draw.RR(new RectangleF(r.X + off, r.Y + off, r.Width, r.Height), rad)) using (var b = new SolidBrush(C.A(C.Pink, a))) g.FillPath(b, path);
                using (var path = Draw.RR(r, rad)) using (var b = new SolidBrush(C.A(C.Yellow, a))) g.FillPath(b, path);
                using (var path = Draw.RR(r, rad)) using (var pen = new Pen(C.A(C.Ink, a), 3f)) g.DrawPath(pen, path);
                return new RectangleF(r.X + 6, r.Y + 6, r.Width - 12, r.Height - 12);
            }
            if (ps == 5)
            {
                // a kraft paper label: a shadow, a cut line inside the edge, and a strip of tape over one corner
                r.Y -= 2 * h;
                using (var path = Draw.RR(new RectangleF(r.X + 2, r.Y + 5 + 2 * h, r.Width, r.Height), 8)) using (var b = new SolidBrush(C.A(Color.FromArgb(90, 0, 0, 0), a))) g.FillPath(b, path);
                using (var path = Draw.RR(r, 8)) using (var b = new SolidBrush(C.A(C.Lerp(C.T(Color.FromArgb(214, 170, 104)), C.T(Color.FromArgb(232, 192, 126)), h), a))) g.FillPath(b, path);
                var cut = r; cut.Inflate(-6, -6);
                using (var path = Draw.RR(cut, 5)) using (var pen = new Pen(C.A(C.T(Color.FromArgb(120, 80, 40)), a * 0.6f), 1.2f) { DashPattern = new[] { 4f, 3f } }) g.DrawPath(pen, path);
                var st = g.Save(); g.TranslateTransform(r.Right - 30, r.Y + 2); g.RotateTransform(28);
                using (var b = new SolidBrush(C.A(Color.FromArgb(150, 236, 226, 196), a))) g.FillRectangle(b, -26, -8, 52, 16);
                g.Restore(st);
                return cut;
            }
            if (ps == 10)
            {
                // an XP green button: glossy, evenly rounded all round, lighter on hover
                using (var path = Draw.RR(r, 12))
                {
                    using (var b = Gfx.Lin(r, C.A(C.Lerp(Color.FromArgb(92, 184, 74), Color.White, 0.12f * h), a), C.A(C.Lerp(Color.FromArgb(48, 128, 38), Color.White, 0.10f * h), a), LinearGradientMode.Vertical)) g.FillPath(b, path);
                    var top = new RectangleF(r.X + 4, r.Y + 2, r.Width - 8, r.Height * 0.42f);
                    using (var tp = Draw.RR(top, 9)) using (var b = Gfx.Lin(top, C.A(Color.FromArgb(90, 255, 255, 255), a), C.A(Color.FromArgb(0, 255, 255, 255), a), LinearGradientMode.Vertical)) g.FillPath(b, tp);
                    using (var pen = new Pen(C.A(Color.FromArgb(30, 90, 24), a), 1.2f)) g.DrawPath(pen, path);
                }
                return new RectangleF(r.X + 6, r.Y + 6, r.Width - 12, r.Height - 12);
            }
            // a highlighter swipe across the page with a pen outline drawn twice, slightly off, like a sketch
            using (var path = Draw.RR(r, rad)) using (var b = new SolidBrush(C.A(C.Lerp(C.Yellow, C.T(Color.FromArgb(255, 232, 120)), h), a * 0.92f))) g.FillPath(b, path);
            var o1 = r; o1.Offset(-1.5f, 1); var o2 = r; o2.Offset(1.5f, -1); o2.Inflate(1, 0);
            using (var pen = new Pen(C.A(Color.FromArgb(255, 246, 208), a * 0.85f), 1.8f))
            {
                using (var path = Draw.RR(o1, rad)) g.DrawPath(pen, path);
                using (var path = Draw.RR(o2, rad + 2)) g.DrawPath(pen, path);
            }
            return new RectangleF(r.X + 6, r.Y + 6, r.Width - 12, r.Height - 12);
        }

        Bitmap GlowSprite(float r, Color c, float a)
        {
            int px2 = (int)(r * 2 * scale);
            var bmp = new Bitmap(px2, px2, PixelFormat.Format32bppPArgb);
            using (var g = Gfx.Open(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.ScaleTransform(scale, scale);
                Glow(g, r, r, r, c, a);
            }
            return bmp;
        }

        static void Glow(Gfx g, float cx, float cy, float r, Color c, float a)
        {
            g.FillRadialGlow(cx, cy, r, C.A(c, a), Color.FromArgb(0, c));
        }

        Bitmap headerBg, headerStripes, guySmall, glowStage, glowCloud, xpWall, heroWall, decorStrip;
        string decorStripKey;
        readonly int heroPick = new Random().Next(); // which pack is the featured picture behind BINGE (a different one each launch)

        // ---- the Marquee header: a dark stage, a row of chasing light bulbs along the bottom, a glowing title.
        // Everything that does not move is drawn once into pictures; only the bulbs change each frame.
        static Color Cream { get { return C.T(Color.FromArgb(255, 246, 208)); } }
        static Color StageTop { get { return C.T(Color.FromArgb(59, 26, 122)); } }
        static Color StageMid { get { return C.T(Color.FromArgb(29, 16, 56)); } }
        static Color StageEdge { get { return C.T(Color.FromArgb(23, 12, 46)); } }
        Bitmap titleLayer, guyGlow;
        Bitmap[] bulbYellow, bulbCream; // each in several brightness steps
        Bitmap[][] bulbFestive;
        const int BulbSteps = 24;
        const float BulbY = 85, BulbGap = 20; // just under the title

        void BuildHeaderLayers()
        {
            float ext = ExtX;
            int w = (int)Math.Ceiling((W + 2 * ext) * scale) + 2, h = (int)Math.Ceiling(HeaderH * scale);
            headerBg = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
            using (var g = Gfx.Open(headerBg))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.ScaleTransform(scale, scale);
                g.TranslateTransform(ext, 0); // launcher x 0 sits ext in
                if (C.IsBinge && BingeStyle.FloatingHeader)
                {
                    // floating streaming navbar: dark vignette at the top fading seamlessly into the blurred hero art below
                    var bar = new RectangleF(-ext - 1, -1, W + 2 * ext + 2, HeaderH + 2);
                    using (var b = Gfx.Lin(bar, Color.FromArgb(215, 16, 16, 16), Color.FromArgb(0, 16, 16, 16), LinearGradientMode.Vertical)) g.FillRectangle(b, bar);
                }
                else using (var b = new SolidBrush(StageEdge)) g.FillRectangle(b, -ext - 1, -1, W + 2 * ext + 2, HeaderH + 2);
                if (C.Decor == 9)
                {
                    // an old Windows title bar across the whole header: solid navy for 95; XP is glossy, light at the top and
                    // deep blue below, with a bright line along the top edge
                    var bar = new RectangleF(-ext - 1, -1, W + 2 * ext + 2, HeaderH + 2);
                    using (var b = Gfx.Lin(bar, C.Cur.BarA, C.Cur.BarB, C.Cur.BarVertical ? LinearGradientMode.Vertical : LinearGradientMode.Horizontal)) g.FillRectangle(b, bar);
                    if (C.Cur.BarVertical) using (var b = new SolidBrush(Color.FromArgb(120, 255, 255, 255))) g.FillRectangle(b, -ext - 1, 0, W + 2 * ext + 2, 2);
                }
                if (C.Decor == 2)
                    using (var b = new SolidBrush(Color.FromArgb(12, 255, 230, 190)))
                        for (float x = -ext - (ext % 9); x < W + ext; x += 9) g.FillRectangle(b, x, 0, 3.5f, HeaderH); // the cut edge of corrugated board
                // a purple spotlight from the top left, fading to the dark stage
                if (C.Marquee)
                using (var path = new GraphicsPath())
                {
                    path.AddEllipse(W * 0.18f - W * 0.75f, -HeaderH * 1.6f, W * 1.5f, HeaderH * 3.2f);
                    using (var pb = new PathGradientBrush(path) { CenterPoint = new PointF(W * 0.18f, 0), CenterColor = StageTop, SurroundColors = new[] { StageEdge } })
                    {
                        var blend = new ColorBlend(3) { Colors = new[] { StageEdge, StageMid, StageTop }, Positions = new[] { 0f, 0.4f, 1f } };
                        pb.InterpolationColors = blend;
                        g.FillPath(pb, path);
                    }
                }
                if (C.Decor == 4)
                    using (var b = new SolidBrush(C.A(C.Teal, 0.06f)))
                        for (float y = 18; y < HeaderH; y += 22) g.FillRectangle(b, -ext, y, W + 2 * ext, 1); // ruled paper, also up here
                // a fine grid of dots, like a sign board
                if (C.Marquee)
                using (var b = new SolidBrush(C.T(Color.FromArgb(16, 255, 255, 255))))
                    for (float y = 7; y < HeaderH; y += 14)
                        for (float x = -ext - (ext % 14) + 7; x < W + ext; x += 14) g.FillEllipse(b, x - 1.3f, y - 1.3f, 2.6f, 2.6f);
            }
            // the stage fades out at the bottom (to see-through, not to a flat color), so the light that
            // spills onto the page below shows through and there is no edge under the bulbs. The store-app look keeps
            // a solid bar with a clean edge instead (see DrawBulbs)
            if (C.Decor != 7 && C.Decor != 9 && !(C.IsBinge && BingeStyle.FloatingHeader))
            {
                const float fade = 46;
                var rect = new Rectangle(0, 0, headerBg.Width, headerBg.Height);
                var d = headerBg.LockBits(rect, ImageLockMode.ReadWrite, PixelFormat.Format32bppPArgb);
                var px = new byte[d.Stride * d.Height];
                Marshal.Copy(d.Scan0, px, 0, px.Length);
                int y0 = (int)((HeaderH - fade) * scale);
                for (int y = Math.Max(0, y0); y < d.Height; y++)
                {
                    float f = 1 - Draw.Clamp01((y - y0) / (fade * scale));
                    f = f * f * (3 - 2 * f); // smooth
                    int row = y * d.Stride;
                    for (int i = row; i < row + d.Width * 4; i++) px[i] = (byte)(px[i] * f);
                }
                Marshal.Copy(px, 0, d.Scan0, px.Length);
                headerBg.UnlockBits(d); Gfx.Touch(headerBg);
            }
            headerStripes = null;

            float gh = HeaderH - 6, gw = guy.Width * gh / guy.Height;
            guySmall = new Bitmap(Math.Max(1, (int)Math.Round(gw * scale)), Math.Max(1, (int)Math.Round(gh * scale)), PixelFormat.Format32bppPArgb);
            using (var g = Gfx.Open(guySmall))
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.DrawImage(guy, new Rectangle(0, 0, guySmall.Width, guySmall.Height));
            }
            // a pink glow behind the box guy: his shape, blurred, in pink
            {
                const float pad = 18;
                int gw2 = Math.Max(4, (int)((gw + pad * 2) / 4)), gh2 = Math.Max(4, (int)((gh + pad * 2) / 4));
                using (var small = new Bitmap(gw2, gh2, PixelFormat.Format32bppArgb))
                {
                    using (var g = Gfx.Open(small))
                    {
                        g.InterpolationMode = InterpolationMode.HighQualityBilinear;
                        g.DrawImage(guy, new RectangleF(pad / 4, pad / 4, gw / 4, gh / 4));
                    }
                    var rect = new Rectangle(0, 0, gw2, gh2);
                    var d = small.LockBits(rect, ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb);
                    var px = new byte[d.Stride * gh2];
                    Marshal.Copy(d.Scan0, px, 0, px.Length);
                    for (int i = 0; i < px.Length; i += 4) { px[i] = 142; px[i + 1] = 60; px[i + 2] = 255; px[i + 3] = (byte)(px[i + 3] * 0.55); }
                    Marshal.Copy(px, 0, d.Scan0, px.Length);
                    small.UnlockBits(d);
                    BoxBlur(small, 2); BoxBlur(small, 2); BoxBlur(small, 2);
                    guyGlow = new Bitmap(Math.Max(1, (int)((gw + pad * 2) * scale)), Math.Max(1, (int)((gh + pad * 2) * scale)), PixelFormat.Format32bppPArgb);
                    using (var g = Gfx.Open(guyGlow))
                    {
                        g.InterpolationMode = InterpolationMode.HighQualityBilinear;
                        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                        using (var ia = new ImageAttributes()) { ia.SetWrapMode(WrapMode.TileFlipXY); g.DrawImage(small, new Rectangle(0, 0, guyGlow.Width, guyGlow.Height), 0, 0, gw2, gh2, GraphicsUnit.Pixel, ia); }
                    }
                }
            }
            // the title: spaced yellow overline, then the title with a pink glow and a pink offset shadow
            {
                float tw = W - 120, th = 70;
                titleLayer = new Bitmap((int)Math.Ceiling(tw * scale), (int)Math.Ceiling(th * scale), PixelFormat.Format32bppPArgb);
                using (var g = Gfx.Open(titleLayer))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.TextRenderingHint = TextRenderingHint.AntiAlias;
                    float tk = TitleK; // smaller in a narrow view, kept on the same middle line
                    g.ScaleTransform(scale, scale);
                    float keepScale = Draw.Scale;
                    g.TranslateTransform(0, TitleDrop); // the block a little lower (see TitleDrop)
                    if (tk < 1f) { g.TranslateTransform(8, 35 * (1 - tk)); g.ScaleTransform(tk, tk); g.TranslateTransform(-8, 0); Draw.Scale = scale * tk; } // its letters made at that size, so they stay sharp
                    string title = Branding.Title;
                    float x0 = 8, y0 = 19; // a little under the line above it
                    // a theme's own fonts sit at their own heights: the title's capitals start where Supria's do, and the
                    // overline's end where Supria's do, so the gap between the two lines stays the same in every theme
                    float overY = 10;
                    if (fTitle != sTitle && sTitle != null) y0 += Draw.CapInk(sTitle).X - Draw.CapInk(fTitle).X;
                    if (fOverline != sOverline && sOverline != null) overY += Draw.CapInk(sOverline).Y - Draw.CapInk(fOverline).Y;
                    var glow = C.Cur.NoShadow && !C.Cur.Mono ? Color.FromArgb((int)Math.Round(26 * C.Cur.GlowK), 205, 222, 255) : C.T(Color.FromArgb((int)Math.Round(26 * C.Cur.GlowK), 255, 60, 142)); // no shadow: a pale, silver glow
                    if (!C.Cur.PlainTitle && !C.Cur.NoGlow)
                    for (int r = 7; r >= 3; r -= 2)
                        for (int k = 0; k < 16; k++)
                        {
                            double an = k * Math.PI / 8;
                            TitleTxt(g, title, glow, x0 + (float)Math.Cos(an) * r, y0 + (float)Math.Sin(an) * r);
                        }
                    if (C.Cur.Extrude)
                    {
                        // a carved block of letters: dark sides stepped down and right one pixel at a time, then a lit top edge
                        var side = C.T(Color.FromArgb(46, 40, 52)); var edge = C.T(Color.FromArgb(120, 112, 128));
                        for (int i = 5; i >= 1; i--) TitleTxt(g, title, i == 1 ? edge : side, x0 + i * 0.75f, y0 + i);
                    }
                    else if (!C.Cur.PlainTitle && !C.Cur.NoShadow) TitleTxt(g, title, C.Pink, x0 + 3, y0 + 3);
                    else if (C.Cur.Aero) TitleTxt(g, title, Color.FromArgb(150, 0, 32, 110), x0 + 1.5f, y0 + 1.5f); // XP Luna title bar drop shadow
                    else if (C.IsBinge && BingeStyle.NeutralAndRedTitle) TitleTxt(g, title, Color.FromArgb(165, 0, 0, 0), x0 + 1.5f, y0 + 2f); // crisp cinema shadow under red wordmark
                    TitleTxt(g, title, C.Cur.TitleInk, x0, y0);
                    // overline with wide letter spacing
                    // with the big guy outside, his box flap reaches further right at the overline's height
                    // With the big guy outside the window his box flap covers the start of the title row, so the
                    // line ends where the title ends instead (like a sign's tagline); in full screen it starts with it.
                    // the line starts exactly where the title starts, with its usual wide letter spacing
                    string over = Branding.Over;
                    const float gap = 3.6f;
                    float ox = x0 + 2;
                    var overCol = C.IsBinge && BingeStyle.NeutralAndRedTitle ? Color.FromArgb(212, 212, 212) : C.Yellow;
                    foreach (var ch in over)
                    {
                        string cs = ch.ToString();
                        if (ch != ' ') Draw.Txt(g, fOverline, cs, overCol, ox, overY);
                        ox += (ch == ' ' ? 6 : Draw.W(g, fOverline, cs)) + gap;
                    }
                    Draw.Scale = keepScale;
                }
            }
            // the bulbs: a soft glow and a bright core, pre-drawn at several brightness steps
            bulbYellow = new Bitmap[BulbSteps]; bulbCream = new Bitmap[BulbSteps];
            for (int k = 0; k < BulbSteps; k++)
            {
                float lvl = 0.3f + 0.7f * k / (BulbSteps - 1);
                bulbYellow[k] = MakeBulb(C.Yellow, lvl);
                bulbCream[k] = MakeBulb(Cream, lvl);
            }
            // Festive: string lights in four colors
            if (C.Decor == 3 && C.Cur.Bulbs != null)
            {
                var cols = C.Cur.Bulbs;
                bulbFestive = new Bitmap[cols.Length][];
                for (int c = 0; c < cols.Length; c++) { bulbFestive[c] = new Bitmap[BulbSteps]; for (int k = 0; k < BulbSteps; k++) bulbFestive[c][k] = MakeBulb(cols[c], 0.3f + 0.7f * k / (BulbSteps - 1)); }
            }
        }

        Bitmap MakeBulb(Color c, float lvl)
        {
            const float R = 11; // sprite radius
            var bmp = new Bitmap((int)Math.Ceiling(R * 2 * scale), (int)Math.Ceiling(R * 2 * scale), PixelFormat.Format32bppPArgb);
            using (var g = Gfx.Open(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.ScaleTransform(scale, scale);
                using (var path = new GraphicsPath())
                {
                    path.AddEllipse(0, 0, R * 2, R * 2);
                    using (var pb = new PathGradientBrush(path) { CenterColor = Color.FromArgb((int)(150 * lvl * lvl), c), SurroundColors = new[] { Color.FromArgb(0, c) } })
                        g.FillPath(pb, path);
                }
                var core = C.Lerp(C.T(Color.FromArgb(90, 70, 40)), c, 0.35f + 0.65f * lvl);
                using (var b = new SolidBrush(core)) g.FillEllipse(b, R - 4.5f, R - 4.5f, 9, 9);
                if (lvl > 0.7f) using (var b = new SolidBrush(Color.FromArgb((int)(200 * (lvl - 0.7f) / 0.3f), 255, 255, 255))) g.FillEllipse(b, R - 2.2f, R - 3f, 3.4f, 3.4f);
            }
            return bmp;
        }

        void DrawBulbs(Gfx g, float ext, float sec)
        {
            if (C.Decor == 1)
            {
                if (C.IsBinge && BingeStyle.FloatingHeader) return; // floating navbar blends seamlessly into the hero cover
                // Minimal: one thin line in the accent color (a white-accent theme: its red, like a streaming app)
                using (var b = new SolidBrush(C.Cur.WhiteAccent ? C.A(C.Pink, 0.95f) : C.A(C.Yellow, 0.55f))) g.FillRectangle(b, -ext, BulbY - 0.75f, W + 2 * ext, C.Cur.WhiteAccent ? 2f : 1.5f);
                return;
            }
            if (C.Decor == 8)
            {
                // blocks: the side of a grass block, cached into one texture (1 GPU draw call instead of 1,040 rects/frame)
                float y = (float)Math.Round(BulbY - 8); const float px = 4;
                float x0 = (float)Math.Floor(-ext / px) * px, sw = W + ext - x0 + px, sh = px * 4 + 1;
                string dk = "8|" + (int)Math.Round(x0) + "|" + (int)Math.Ceiling(sw) + "|" + (int)Math.Round(scale * 100);
                if (decorStrip == null || decorStripKey != dk)
                {
                    if (decorStrip != null) decorStrip.Dispose();
                    decorStripKey = dk;
                    decorStrip = new Bitmap(Math.Max(1, (int)Math.Ceiling(sw * scale)), Math.Max(1, (int)Math.Ceiling(sh * scale)), PixelFormat.Format32bppPArgb);
                    using (var dg = Graphics.FromImage(decorStrip))
                    {
                        dg.Clear(Color.Transparent); dg.SmoothingMode = SmoothingMode.None; dg.ScaleTransform(scale, scale);
                        var greens = new[] { Color.FromArgb(255, 93, 168, 58), Color.FromArgb(255, 78, 148, 46), Color.FromArgb(255, 112, 186, 72) };
                        var browns = new[] { Color.FromArgb(255, 121, 85, 58), Color.FromArgb(255, 102, 71, 47), Color.FromArgb(255, 136, 98, 67), Color.FromArgb(255, 88, 61, 40) };
                        var gb = greens.Select(c => new SolidBrush(c)).ToArray(); var bb = browns.Select(c => new SolidBrush(c)).ToArray();
                        try
                        {
                            for (int k = 0; x0 + k * px < W + ext; k++)
                                for (int row = 0; row < 4; row++)
                                {
                                    uint h = (uint)(k * 73856093 ^ row * 19349663); h ^= h >> 13; h *= 0x5bd1e995; h ^= h >> 15;
                                    bool grass = row < 2 || (row == 2 && h % 4 == 0);
                                    dg.FillRectangle(grass ? gb[(int)(h % 3)] : bb[(int)((h >> 3) % 4)], k * px, row * px, px + 0.5f, px + 0.5f);
                                }
                        }
                        finally { foreach (var b in gb) b.Dispose(); foreach (var b in bb) b.Dispose(); }
                    }
                }
                g.DrawImage(decorStrip, x0, y, sw, sh);
                return;
            }
            if (C.Decor == 9)
            {
                // the title bar ends on a hard edge: a light line, then a dark one, like the bevel under an old window bar
                using (var b = new SolidBrush(Color.FromArgb(255, 223, 223, 223))) g.FillRectangle(b, -ext, HeaderH - 2, W + 2 * ext, 1);
                using (var b = new SolidBrush(Color.FromArgb(255, 64, 64, 64))) g.FillRectangle(b, -ext, HeaderH - 1, W + 2 * ext, 1);
                return;
            }
            if (C.Decor == 7)
            {
                // store-app: the header is a solid bar that ends in one fine line, and the page starts right under it
                using (var b = new SolidBrush(C.A(C.Panel2, 0.9f))) g.FillRectangle(b, -ext, HeaderH - 1, W + 2 * ext, 1);
                return;
            }
            if (C.Decor == 4)
            {
                // Doodle: a hand-drawn wavy line, cached into one texture (1 GPU draw call instead of tessellating 180+ vertices/frame)
                float sw = W + 2 * ext + 8, sh = 14, y0 = BulbY - 7;
                string dk = "4|" + C.Cur.Name + "|" + (int)Math.Round(ext) + "|" + (int)Math.Round(scale * 100);
                if (decorStrip == null || decorStripKey != dk)
                {
                    if (decorStrip != null) decorStrip.Dispose();
                    decorStripKey = dk;
                    decorStrip = new Bitmap(Math.Max(1, (int)Math.Ceiling(sw * scale)), Math.Max(1, (int)Math.Ceiling(sh * scale)), PixelFormat.Format32bppPArgb);
                    using (var dg = Graphics.FromImage(decorStrip))
                    {
                        dg.Clear(Color.Transparent); dg.SmoothingMode = SmoothingMode.AntiAlias; dg.ScaleTransform(scale, scale);
                        var pts = new List<PointF>();
                        for (float x = -ext; x <= W + ext + 8; x += 6)
                            pts.Add(new PointF(x + ext, 7 + (float)(Math.Sin(x * 0.07) * 2.6 + Math.Sin(x * 0.023 + 1) * 1.6)));
                        using (var pen = new Pen(C.A(Cream, 0.85f), 2.2f) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round }) dg.DrawLines(pen, pts.ToArray());
                    }
                }
                g.DrawImage(decorStrip, -ext, y0, sw, sh);
                return;
            }
            if (C.Decor == 2)
            {
                // Cardboard: a strip of packing tape, a little see-through, with a lighter edge and a torn end
                float y = BulbY - 7;
                using (var b = new SolidBrush(Color.FromArgb(150, 214, 170, 96))) g.FillRectangle(b, -ext, y, W + 2 * ext, 14);
                using (var b = new SolidBrush(Color.FromArgb(70, 255, 236, 190))) g.FillRectangle(b, -ext, y, W + 2 * ext, 2.5f);
                using (var b = new SolidBrush(Color.FromArgb(40, 0, 0, 0))) g.FillRectangle(b, -ext, y + 12.5f, W + 2 * ext, 1.5f);
                return;
            }
            int first = (int)Math.Floor((-ext + 6) / BulbGap), last = (int)Math.Ceiling((W + ext - 6) / BulbGap);
            for (int i = first; i <= last; i++)
            {
                float x = 10 + i * BulbGap;
                if (x < -ext + 4 || x > W + ext - 4) continue;
                float lvl = 1f;
                if (!lite)
                {
                    int bm = C.Cur.BulbMode;
                    if (bm == 1) lvl = ((i + (int)(sec * 2)) & 1) == 0 ? 1f : 0.25f; // arcade: every other bulb, swapping twice a second
                    else if (bm == 2)
                    {
                        // random twinkles: each bulb brightens on its own now and then
                        uint th = (uint)(i * 2246822519u) ^ (uint)((int)(sec * 3) * 3266489917u); th ^= th >> 15; th *= 0x2c1b3c6d; th ^= th >> 12;
                        float tw = (float)(Math.Sin(sec * 3 * Math.PI * 2 + (th % 100) * 0.0628) * 0.5 + 0.5);
                        lvl = (th % 5) == 0 ? 0.35f + 0.65f * tw : 0.45f;
                    }
                    else
                    {
                        // a chase: bright pulses run left to right along the row
                        double ph = i * 0.62 - sec * 7.5;
                        double wave = Math.Cos(ph) * 0.5 + 0.5;
                        lvl = 0.25f + 0.75f * (float)Math.Pow(wave, 2.2);
                    }
                }
                int step = Math.Max(0, Math.Min(BulbSteps - 1, (int)Math.Round(lvl * (BulbSteps - 1))));
                var spr = (C.Decor == 3 && bulbFestive != null ? bulbFestive[((i % bulbFestive.Length) + bulbFestive.Length) % bulbFestive.Length] : (i & 1) == 0 ? bulbYellow : bulbCream)[step];
                Draw.ImageAt(g, spr, x - 11, BulbY - 11, 1);
            }
        }

        // the gear looks the same every 45 degrees. On Direct2D it spins continuously at native monitor Hz;
        // on GDI+ it steps slightly so drawCache stays small.
        float GearAngle
        {
            get
            {
                if (lite) return 0;
                if (card != null) return (gearSpin * 0.25f) % 45f;
                double q = gearHover > 0.05f ? 1.5 : 0.5;
                return (float)((Math.Round(gearSpin * 0.25 / q) * q) % 45.0);
            }
        }
        readonly Dictionary<string, Bitmap> drawCache = new Dictionary<string, Bitmap>();
        float drawCacheScale;
        void CachedDraw(Gfx g, string key, RectangleF area, Action<Gfx> draw)
        {
            if (g.OnCard) { draw(g); return; } // the graphics card draws these shapes directly (and right at any size, also mid-resize)
            if (drawCacheScale != scale) { foreach (var b in drawCache.Values) b.Dispose(); drawCache.Clear(); drawCacheScale = scale; }
            // snap the area to whole screen pixels so the copy lands exactly where the drawing would have
            var el = g.Elements;
            float px0 = (float)Math.Floor(el[0] * area.X + el[4]), py0 = (float)Math.Floor(el[3] * area.Y + el[5]);
            var snapped = new RectangleF((px0 - el[4]) / el[0], (py0 - el[5]) / el[3], area.Width + 2 / scale, area.Height + 2 / scale);
            key += "|" + ((el[4] - Math.Floor(el[4])) * 4).ToString("0") + ((el[5] - Math.Floor(el[5])) * 4).ToString("0");
            Bitmap bmp;
            if (!drawCache.TryGetValue(key, out bmp))
            {
                int w = Math.Max(1, (int)Math.Ceiling(snapped.Width * scale)), h = Math.Max(1, (int)Math.Ceiling(snapped.Height * scale));
                bmp = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
                using (var cg = Gfx.Open(bmp))
                {
                    cg.SmoothingMode = SmoothingMode.AntiAlias; cg.PixelOffsetMode = g.PixelOffsetMode;
                    cg.ScaleTransform(el[0], el[3]); cg.TranslateTransform(-snapped.X, -snapped.Y);
                    draw(cg);
                }
                if (drawCache.Count > 700) { foreach (var b in drawCache.Values) b.Dispose(); drawCache.Clear(); }
                drawCache[key] = bmp;
            }
            var st = g.Save();
            g.ResetTransform();
            var im = g.InterpolationMode; g.InterpolationMode = InterpolationMode.NearestNeighbor;
            g.DrawImage(bmp, new Rectangle((int)px0, (int)py0, bmp.Width, bmp.Height));
            g.InterpolationMode = im;
            g.Restore(st);
        }

        Bitmap headerComp, headerCompFor; float headerCompTx; RectangleF titleKeepOut;
        void DrawHeader(Gfx g)
        {
            if (headerBg == null) BuildHeaderLayers();
            float ext = ExtX;
            var hr = new RectangleF(-ext, 0, W + 2 * ext, HeaderH);
            float s = (float)clock.Elapsed.TotalSeconds;
            float tx0 = (GuyOut ? 150 : 16 + (guy.Width * (HeaderH - 6) / guy.Height) + 6) - EX;
            float ta0 = Draw.EaseOut(Draw.Clamp01((float)(SinceShown - 0) / 320f));
            // once the title has arrived, the header background and the title are one ready-made picture,
            // copied in as-is (no blending): two large see-through layers fewer on every frame
            bool useComp = ta0 >= 1f && !IsMono && !g.OnCard; // (on the card blending is free: no ready-made header picture)
            if (useComp)
            {
                int cw = Math.Max(1, (int)Math.Ceiling((W + 2 * ext) * scale)), chh = Math.Max(1, (int)Math.Ceiling(HeaderH * scale));
                if (headerComp == null || headerCompFor != headerBg || headerComp.Width != cw || headerComp.Height != chh || Math.Abs(headerCompTx - tx0) > 0.01f)
                {
                    if (headerComp != null) headerComp.Dispose();
                    headerComp = new Bitmap(cw, chh, PixelFormat.Format32bppPArgb);
                    using (var cg = Gfx.Open(headerComp))
                    {
                        cg.Clear(StageEdge); // fully solid, so it can be copied in without blending
                        cg.TranslateTransform(ext * scale, 0); cg.ScaleTransform(scale, scale);
                        Draw.ImageAt(cg, headerBg, -ext, 0, 1);
                        Draw.ImageAt(cg, titleLayer, tx0 - 8, 6, 1);
                    }
                    headerCompFor = headerBg; headerCompTx = tx0;
                }
                var st = g.Save();
                var px = g.Elements;
                g.ResetTransform();
                var cm = g.CompositingMode; g.CompositingMode = CompositingMode.SourceCopy;
                var im = g.InterpolationMode; g.InterpolationMode = InterpolationMode.NearestNeighbor;
                g.DrawImage(headerComp, new Rectangle((int)Math.Round(px[4] - ext * scale), (int)Math.Round(px[5]), headerComp.Width, headerComp.Height));
                g.CompositingMode = cm; g.InterpolationMode = im;
                g.Restore(st);
                var oldClip0 = g.Clip;
                g.SetClip(hr, CombineMode.Intersect);
                titleKeepOut = new RectangleF(tx0 - 8, 6, titleLayer.Width / scale, titleLayer.Height / scale);
                DrawHeaderTwinkles(g, ext, s);
                titleKeepOut = RectangleF.Empty;
                g.Clip = oldClip0;
            }
            else
            {
                var oldClip = g.Clip;
                g.SetClip(hr, CombineMode.Intersect);
                Draw.ImageAt(g, headerBg, -ext, 0, 1);
                DrawHeaderTwinkles(g, ext, s);
                g.Clip = oldClip;
            }
            DrawBulbs(g, ext, s); // outside the header's clip, so their glow is not cut off at its bottom edge
            float intro = Draw.EaseBack(Draw.Clamp01((float)clock.Elapsed.TotalMilliseconds / 650f));
            float bob = lite ? 0 : (float)Math.Sin(s * 2.2) * 2.5f;
            float gh = HeaderH - 6, gw = guy.Width * gh / guy.Height;
            float jump = guyJump >= 0 ? (float)Math.Sin(Math.PI * Math.Min(1, guyJump * 1.15f)) * 26 * (1 - guyJump * 0.3f) : 0;
            float wob = guyJump >= 0 ? (float)Math.Sin(guyJump * 30) * 3 * (1 - guyJump) : 0;
            float gy = 4 + bob + (1 - intro) * 50 - jump;
            if (!GuyOut && guyPerch < 0.01f) // at full screen he leaves the header while he is in Settings
            {
                Draw.ImageSmooth(g, guySmall, 16 - EX + wob, gy);
            }


            // the big guy outside: the title starts where his box allows (see the overline note in BuildHeaderLayers)
            float tx = (GuyOut ? 150 : 16 + gw + 6) - EX; // with the big guy outside, room for his box flap
            float ta = Draw.EaseOut(Draw.Clamp01((float)(SinceShown - 0) / 320f));
            float ox = (1 - ta) * 20;
            if (!useComp) Draw.ImageAt(g, titleLayer, tx + ox - 8, 6, ta); // the layer has 8 px room on the left for the glow

            DrawSearch(g, ta);
            // the round buttons are drawn once per look on GDI+ (hover step, turn of the gear, twinkle step) and copied;
            // on Direct2D draw directly to avoid per-frame cache key string and closure allocations
            if (g.OnCard)
            {
                DrawGear(g, ta);
                if (HasMusic) DrawMusicButton(g, ta);
                DrawSfxButton(g, ta);
                DrawPollButton(g, ta);
            }
            else
            {
                float gh0 = gearHover, sh0 = sfxHover, qa = (float)Math.Round(ta * 20) / 20f;
                gearHover = (float)Math.Round(gh0 * 10) / 10f; sfxHover = (float)Math.Round(sh0 * 10) / 10f;
                float tw = Sfx.On && !lite ? (float)Math.Round(Math.Sin(clock.Elapsed.TotalSeconds * 3) * 6) : 99;
                CachedDraw(g, "gear|" + gearHover + "|" + GearAngle + "|" + qa, Draw.Grow(GearR0.IsEmpty ? GearR : GearR, 1.25f), gg => DrawGear(gg, qa));
                if (HasMusic) DrawMusicButton(g, ta);
                CachedDraw(g, "sfx|" + sfxHover + "|" + tw + "|" + Sfx.On + "|" + qa, Draw.Grow(SfxR, 1.25f), gg => DrawSfxButton(gg, qa));
                { float ph0 = pollHover; pollHover = (float)Math.Round(ph0 * 10) / 10f; CachedDraw(g, "poll|" + pollHover + "|" + pollOpen + "|" + qa, Draw.Grow(PollR, 1.25f), gg => DrawPollButton(gg, qa)); pollHover = ph0; }
                gearHover = gh0; sfxHover = sh0;
            }
            DrawWindowButtons(g);
        }

        // minimize, full screen and close: little cardboard tags hanging on strings from the top edge.
        // They sway a touch all the time and swing when players point at them.
        float[] tagSwing = new float[3], tagVel = new float[3];
        void DrawWindowButtons(Gfx g)
        {
            float sec = (float)clock.Elapsed.TotalSeconds;
            for (int i = 0; i < 3; i++)
            {
                var r = i == 0 ? MinR : i == 1 ? FullR : CloseR;
                float axi = r.X + r.Width / 2, sti = 0.5f + i * 0.8f;
                float hv = i == 0 ? minHover : i == 1 ? fullHover : closeHover;
                float ang = TagsStill ? 0 : tagSwing[i] + (float)Math.Sin(sec * 1.3 + i * 1.7) * 2f;
                if (g.OnCard) { DrawTag(g, i, axi, 0, sti, ang, hv, fullscreen, 0.9f); continue; }
                ang = (float)Math.Round(ang * 4) / 4f;
                float hq = (float)Math.Round(hv * 10) / 10f;
                int ii = i;
                CachedDraw(g, "tag|" + i + "|" + ang + "|" + hq + "|" + fullscreen, new RectangleF(axi - 30, -2, 60, sti + 30),
                    gg => DrawTag(gg, ii, axi, 0, sti, ang, hq, fullscreen, 0.9f));
            }
        }

        // the cardboard tags: hanging from (ax, top) on strings of the given lengths; size scales the tags
        internal static bool TagsStill;
        internal static void DrawTags(Gfx g, float[] axs, float top, float[] strs, float[] swing, float[] hov, bool fs, float sec, float size)
        {
            for (int i = 0; i < 3; i++)
                DrawTag(g, i, axs[i], top, strs[i], TagsStill ? 0 : swing[i] + (float)Math.Sin(sec * 1.3 + i * 1.7) * 2f, hov[i], fs, size);
        }
        internal static void DrawTag(Gfx g, int i, float ax, float top, float str, float ang, float hovI, bool fs, float size)
        {
            var cardTop = Color.FromArgb(206, 160, 96); var cardBot = Color.FromArgb(172, 126, 68); var edge = Color.FromArgb(130, 92, 46);
            var ink = Color.FromArgb(62, 38, 16); Color red = Color.FromArgb(196, 36, 58), redHot = Color.FromArgb(232, 52, 72);
            var hov = new float[3]; hov[i] = hovI;
            if (C.Cur.FlatButtons)
            {
                // flat themes: plain buttons along the top, a soft fill on hover (red for close), no strings and no swing
                float bw = 30 * size, bh = 24 * size, cx = ax, cy = top + 4 * size + bh / 2;
                var br = new RectangleF(cx - bw / 2, cy - bh / 2, bw, bh);
                if (C.Cur.Aero)
                {
                    // XP caption buttons: small glossy rounded squares with a white rim and white marks, blue, and
                    // orange-red for close; a little lighter when pointed at
                    var xr = new RectangleF(cx - 10.5f * size, cy - 10.5f * size, 21 * size, 21 * size);
                    Color t0 = i == 2 ? Color.FromArgb(240, 140, 110) : Color.FromArgb(110, 165, 255), t1 = i == 2 ? Color.FromArgb(205, 70, 40) : Color.FromArgb(10, 80, 225);
                    using (var xp = Draw.RR(xr, 3.5f * size))
                    {
                        using (var b = Gfx.Lin(xr, C.Lerp(t0, Color.White, 0.2f * hovI), C.Lerp(t1, Color.White, 0.15f * hovI), LinearGradientMode.Vertical)) g.FillPath(b, xp);
                        using (var pen = new Pen(Color.White, 1.2f * size)) g.DrawPath(pen, xp);
                    }
                    float k = size;
                    using (var b = new SolidBrush(Color.White))
                    using (var pen = new Pen(Color.White, 2f * size) { StartCap = LineCap.Square, EndCap = LineCap.Square })
                    {
                        if (i == 0) g.FillRectangle(b, cx - 5 * k, cy + 3 * k, 6 * k, 2.4f * k);
                        else if (i == 1) { using (var p1 = new Pen(Color.White, 1.4f * k)) g.DrawRectangle(p1, cx - 5 * k, cy - 5 * k, 10 * k, 10 * k); g.FillRectangle(b, cx - 5 * k, cy - 5 * k, 10 * k, 2.4f * k); }
                        else { g.DrawLine(pen, cx - 4 * k, cy - 4 * k, cx + 4 * k, cy + 4 * k); g.DrawLine(pen, cx + 4 * k, cy - 4 * k, cx - 4 * k, cy + 4 * k); }
                    }
                    return;
                }
                if (hovI > 0.01f) using (var bp = Draw.RR(br, 4 * size)) using (var b = new SolidBrush(C.A(i == 2 ? redHot : C.Panel2, hovI))) g.FillPath(b, bp);
                var col = i == 2 ? C.Lerp(C.Soft, Color.White, hovI) : C.Lerp(C.Muted, Color.White, hovI);
                using (var pen = new Pen(col, 1.5f * size) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                {
                    float k = size;
                    if (i == 0) g.DrawLine(pen, cx - 5 * k, cy, cx + 5 * k, cy);
                    else if (i == 1) { if (fs) { g.DrawRectangle(pen, cx - 3 * k, cy - 5 * k, 8 * k, 8 * k); g.DrawRectangle(pen, cx - 5 * k, cy - 3 * k, 8 * k, 8 * k); } else g.DrawRectangle(pen, cx - 5 * k, cy - 5 * k, 10 * k, 10 * k); }
                    else { g.DrawLine(pen, cx - 4.5f * k, cy - 4.5f * k, cx + 4.5f * k, cy + 4.5f * k); g.DrawLine(pen, cx + 4.5f * k, cy - 4.5f * k, cx - 4.5f * k, cy + 4.5f * k); }
                }
                return;
            }
            {
                var st = g.Save();
                g.TranslateTransform(ax, top);
                g.RotateTransform(ang);
                using (var pen = new Pen(Color.FromArgb(220, 214, 180, 120), 1.3f * size)) g.DrawLine(pen, 0, 0, 0, str);
                float tw = 27 * size * (1 + 0.06f * hov[i]), th = 19 * size * (1 + 0.06f * hov[i]);
                var tr = new RectangleF(-tw / 2, str, tw, th);
                using (var sp = Draw.RR(new RectangleF(tr.X + 1, tr.Y + 2.5f * size, tr.Width, tr.Height), 5 * size)) using (var sb = new SolidBrush(C.T(Color.FromArgb(90, 0, 0, 0)))) g.FillPath(sb, sp);
                using (var tp = Draw.RR(tr, 5 * size))
                {
                    using (var lg = Gfx.Lin(new RectangleF(tr.X, tr.Y - 1, tr.Width, tr.Height + 2), C.Lerp(cardTop, Color.FromArgb(232, 194, 128), hov[i] * 0.6f), cardBot, LinearGradientMode.Vertical)) g.FillPath(lg, tp);
                    using (var pen = new Pen(edge, 1f)) g.DrawPath(pen, tp);
                }
                using (var hb = new SolidBrush(Color.FromArgb(150, 90, 60, 30))) g.FillEllipse(hb, -1.6f * size, str + 2.2f * size, 3.2f * size, 3.2f * size); // the hole the string goes through
                float cx = 0, cy = tr.Y + tr.Height / 2 + 1.5f * size;
                var col = i == 2 ? C.Lerp(red, redHot, hov[i]) : ink;
                using (var pen = new Pen(col, 1.9f * size) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                {
                    float k = size;
                    if (i == 0) g.DrawLine(pen, cx - 4.5f * k, cy, cx + 4.5f * k, cy);
                    else if (i == 1)
                    {
                        float d = 4.2f * k, l = 2.8f * k;
                        for (int sx = -1; sx <= 1; sx += 2)
                            for (int sy = -1; sy <= 1; sy += 2)
                            {
                                float x = cx + sx * d, y = cy + sy * d * 0.8f, dir = fs ? 1 : -1;
                                g.DrawLine(pen, x, y, x + sx * l * dir, y);
                                g.DrawLine(pen, x, y, x, y + sy * l * dir);
                            }
                    }
                    else { g.DrawLine(pen, cx - 3.8f * k, cy - 3.8f * k, cx + 3.8f * k, cy + 3.8f * k); g.DrawLine(pen, cx + 3.8f * k, cy - 3.8f * k, cx - 3.8f * k, cy + 3.8f * k); }
                }
                g.Restore(st);
            }
        }

        // the tags swing like a pendulum: pointing at one gives it a push
        bool[] tagWasOver = new bool[3];
        void UpdateTags(float dt)
        {
            bool[] over = { overMin, overFull, overClose };
            for (int i = 0; i < 3; i++)
            {
                if (over[i] && !tagWasOver[i]) { if (!lite) tagVel[i] += (i % 2 == 0 ? 1 : -1) * 260; Sfx.Play("tick"); }
                tagWasOver[i] = over[i];
                float rem = Math.Min(dt, 0.05f);
                while (rem > 0)
                {
                    float h = Math.Min(rem, 1f / 240f); rem -= h; // sub-stepped so pendulum physics stays identical at any refresh rate
                    tagVel[i] += (-tagSwing[i] * 90f - tagVel[i] * 3.2f) * h;
                    tagSwing[i] += tagVel[i] * h;
                }
            }
        }

        void DrawSearch(Gfx g, float a)
        {
            var r = SearchR;
            float f = searchFocusAnim;
            using (var path = Draw.RR(r, r.Height / 2))
            {
                var fill = C.Lerp(C.T(Color.FromArgb(200, 18, 10, 38)), C.T(Color.FromArgb(245, 255, 255, 255)), f);
                using (var b = new SolidBrush(C.A(fill, a))) g.FillPath(b, path);
                using (var pen = new Pen(C.A(C.Yellow, (0.4f + 0.45f * searchHover) * a * (1 - f)), 1.3f)) g.DrawPath(pen, path);
                if (f > 0.01f) using (var pen = new Pen(C.A(C.Yellow, f * a), 2.5f)) g.DrawPath(pen, path);
            }
            var ink = C.Lerp(Cream, C.Ink, f);
            // magnifier
            using (var pen = new Pen(C.A(ink, a), 2.2f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                float my = r.Y + r.Height / 2 - 7;
                g.DrawEllipse(pen, r.X + 14, my, 12, 12);
                g.DrawLine(pen, r.X + 24.5f, my + 10.5f, r.X + 29, my + 15);
            }
            float textX = r.X + 38, maxW = r.Width - 38 - (query.Length > 0 ? 36 : 14);
            float ty = r.Y + (r.Height - fSearch.LineH) / 2;
            if (query.Length == 0)
            {
                Draw.Txt(g, fSearch, searchFocused ? "" : "Search games", C.A(C.Lerp(Cream, C.Muted, f), a), textX, ty); // cream, as in v1.0.0
            }
            else
            {
                string shown = query;
                while (shown.Length > 1 && Draw.W(g, fSearch, shown) > maxW) shown = shown.Substring(1);
                if (searchAll) using (var sb2 = new SolidBrush(C.A(C.T(Color.FromArgb(120, 255, 60, 142)), a))) g.FillRectangle(sb2, textX - 1, r.Y + 8, Draw.W(g, fSearch, shown) + 2, r.Height - 16); // Ctrl+A: all selected
                Draw.Txt(g, fSearch, shown, C.A(C.Ink, a), textX, ty);
                textX += Draw.W(g, fSearch, shown);
                // clear button
                var cr = ClearR;
                using (var b = new SolidBrush(C.A(C.T(Color.FromArgb(40, 40, 22, 60)), a))) g.FillEllipse(b, cr);
                using (var pen = new Pen(C.A(C.Ink, a), 1.8f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                {
                    float cx = cr.X + cr.Width / 2, cy = cr.Y + cr.Height / 2;
                    g.DrawLine(pen, cx - 4, cy - 4, cx + 4, cy + 4); g.DrawLine(pen, cx + 4, cy - 4, cx - 4, cy + 4);
                }
            }
            if (searchFocused && ((int)(clock.Elapsed.TotalMilliseconds / 530) % 2 == 0))
                using (var pen = new Pen(C.A(C.Pink, a), 2)) g.DrawLine(pen, textX + 2, r.Y + 9, textX + 2, r.Bottom - 9);
        }

        // sound effects on/off: a little sparkle (crossed out when off)
        void DrawSfxButton(Gfx g, float a)
        {
            var r = Draw.Grow(SfxR, 1 + 0.08f * sfxHover);
            using (var b = new SolidBrush(C.A(C.Yellow, (0.08f + 0.14f * sfxHover) * a))) using (var dp = Draw.Disc(r)) g.FillPath(b, dp);
            using (var pen = new Pen(C.A(C.Yellow, (0.45f + 0.5f * sfxHover) * a), 1.5f)) using (var dp = Draw.Disc(r)) g.DrawPath(pen, dp);
            float cx = r.X + r.Width / 2, cy = r.Y + r.Height / 2;
            float tw = Sfx.On && !lite ? (g.OnCard ? (float)Math.Sin(clock.Elapsed.TotalSeconds * 3) * 0.12f : (float)Math.Round(Math.Sin(clock.Elapsed.TotalSeconds * 3) * 6) / 6f * 0.12f) : 0; // continuous on GPU; 13 cached steps on GDI+
            using (var path = new GraphicsPath())
            {
                float R = 9 * (1 + tw), rr = 2.6f;
                path.AddPolygon(new[] { new PointF(cx, cy - R), new PointF(cx + rr, cy - rr), new PointF(cx + R, cy), new PointF(cx + rr, cy + rr),
                    new PointF(cx, cy + R), new PointF(cx - rr, cy + rr), new PointF(cx - R, cy), new PointF(cx - rr, cy - rr) });
                using (var b = new SolidBrush(C.A(C.Yellow, a * (Sfx.On ? 1f : 0.6f)))) g.FillPath(b, path);
            }
            if (Sfx.On) using (var b = new SolidBrush(C.A(C.Yellow, a))) g.FillEllipse(b, cx + 6, cy - 10, 4, 4);
            else using (var pen = new Pen(C.A(C.Yellow, a), 2.2f) { StartCap = LineCap.Round, EndCap = LineCap.Round }) g.DrawLine(pen, cx - 9, cy + 9, cx + 9, cy - 9);
        }

        void DrawMusicButton(Gfx g, float a)
        {
            var r = Draw.Grow(MusicR, 1 + 0.08f * musicHover);
            using (var p = Draw.Disc(r))
            {
                using (var b = new SolidBrush(C.A(C.Yellow, (0.08f + 0.14f * musicHover) * a))) g.FillPath(b, p);
                using (var pen = new Pen(C.A(C.Yellow, (0.45f + 0.5f * musicHover) * a), 1.5f)) g.DrawPath(pen, p);
            }
            float cx = r.X + r.Width / 2 - 4, cy = r.Y + r.Height / 2;
            var ink = C.A(C.Yellow, a);
            using (var b = new SolidBrush(ink))
            using (var sp = new GraphicsPath())
            {
                sp.AddPolygon(new[] {
                    new PointF(cx - 8, cy - 4.5f), new PointF(cx - 3.5f, cy - 4.5f), new PointF(cx + 2.5f, cy - 10),
                    new PointF(cx + 2.5f, cy + 10), new PointF(cx - 3.5f, cy + 4.5f), new PointF(cx - 8, cy + 4.5f) });
                g.FillPath(b, sp);
            }
            using (var pen = new Pen(ink, 2f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                if (musicOn)
                {
                    float beat = 0.5f + 0.5f * (float)Math.Sin(clock.Elapsed.TotalSeconds * 6);
                    g.DrawArc(pen, cx + 1, cy - 5, 8, 10, -50, 100);
                    using (var p2 = new Pen(C.A(C.Yellow, a * (0.45f + 0.55f * beat)), 2f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                        g.DrawArc(p2, cx - 2, cy - 10, 16, 20, -50, 100);
                }
                else
                {
                    g.DrawLine(pen, cx + 7, cy - 4.5f, cx + 14, cy + 4.5f);
                    g.DrawLine(pen, cx + 14, cy - 4.5f, cx + 7, cy + 4.5f);
                }
            }
        }

        void DrawFooter(Gfx g)
        {
            float a = Draw.EaseOut(Draw.Clamp01((float)(SinceShown - 900) / 500f));
            float gridA = 1 - Draw.EaseOut(Draw.Clamp01(t / 0.38f));
            string credit = Branding.Footer;
            float hintsW = 0;
            const string fullHints = "Type to search   \u2022   Tab: packs or games   \u2022   Arrows and Enter to pick   \u2022   Right-click edit   \u2022   F11 full screen";
            // with bigger text the hints and the credit may not both fit: then the footer keeps its normal size
            var ff = fCaption2;
            if (ff.Small != null && Draw.W(g, ff, fullHints) + 52 + Draw.W(g, ff, credit) + 24 > W + 2 * EX - 52) ff = ff.Small;
            if (gridA > 0.01f)
            {
                // a "?" circle at the end: it, or the hints themselves, open the full list of shortcuts
                float right = W + EX - 26, cy = H - 25 + ff.LineH / 2;
                var qr = new RectangleF(right - 18, cy - 9, 18, 18);
                using (var b = new SolidBrush(C.A(footHover ? C.Yellow : C.T(Color.FromArgb(62, 54, 92)), a * gridA))) g.FillEllipse(b, qr);
                Draw.Center(g, fBadge, "?", C.A(footHover ? C.Ink : C.Soft, a * gridA), new RectangleF(qr.X, qr.Y + 0.5f, qr.Width, qr.Height));
                right -= 34;
                if (padNav) hintsW = DrawPadHints(g, right, H - 25, a * gridA) + 26;
                else
                {
                    const string full = fullHints;
                    string kb = footHover ? "All controls" : full;
                    hintsW = Draw.W(g, ff, full) + 26;
                    Draw.Right(g, ff, kb, C.A(footHover ? C.Yellow : C.Muted, a * gridA), right, H - 25);
                }
                footR = Draw.Grow(qr, 1.6f); // only the "?" circle (a little bigger to point at) opens the controls list
            }
            // a pack page: its own shortcuts at the bottom right, and the same "?" circle
            float detA = Draw.EaseOut(Draw.Clamp01((t - 0.62f) / 0.38f));
            if (detA > 0.01f && sel < packs.Length)
            {
                float right = W + EX - 26, cy = H - 25 + ff.LineH / 2;
                var qr = new RectangleF(right - 18, cy - 9, 18, 18);
                using (var b = new SolidBrush(C.A(footHover ? C.Yellow : C.T(Color.FromArgb(62, 54, 92)), a * detA))) g.FillEllipse(b, qr);
                Draw.Center(g, fBadge, "?", C.A(footHover ? C.Ink : C.Soft, a * detA), new RectangleF(qr.X, qr.Y + 0.5f, qr.Width, qr.Height));
                right -= 34;
                if (padNav)
                    hintsW = DrawPadHints(g, right, H - 25, a * detA, new[] {
                        new[] { "A", "Play" }, new[] { "B", "Back" }, new[] { "X", "Favorite" }, new[] { "Y", "Surprise" }, // the same word everywhere: on a pack page it picks from that pack (the dice)
                        new[] { "X", "Hold: Add to queue" }, new[] { "SEL", "Hold: All controls" } }) + 26;
                else
                {
                    string full = "Up / Down: pick a game   \u2022   Enter: play   \u2022   1-9: play that game   \u2022   < >: other packs   \u2022   Esc: back";
                    hintsW = Draw.W(g, ff, full) + 26;
                    Draw.Right(g, ff, footHover ? "All controls" : full, C.A(footHover ? C.Yellow : C.Muted, a * detA), right, H - 25);
                }
                if (t > 0.5f) footR = Draw.Grow(qr, 1.6f);
            }
            // the credit only shows when it has room beside the hints
            float cw = Draw.W(g, ff, credit);
            float hintA = Math.Max(gridA, detA);
            float roomA = hintA > 0.01f && 26 - EX + cw + 24 > W + EX - 26 - hintsW ? 1 - hintA : 1;
            // the game night queue, when anything is in it: a pill at the far left that opens the list
            float leftX = 26 - EX;
            // tonight's recap first, then the queue
            recapPillR = RectangleF.Empty;
            if (gridA > 0.01f && RecapReady())
            {
                // just a star (tonight's recap): a round button the size of the QUEUE pill's height
                var pr = new RectangleF(leftX, H - 29, 22, 22);
                recapPillR = pr;
                using (var pp = Draw.RR(pr, 11)) using (var pb = new SolidBrush(C.A(recapPillHover ? Color.White : C.Yellow, a * gridA))) g.FillPath(pb, pp);
                {
                    float cx = pr.X + 11, cy = pr.Y + 11.6f, ro = 6.6f, ri = 2.8f; var pts = new PointF[10];
                    for (int k = 0; k < 10; k++) { double an = -Math.PI / 2 + k * Math.PI / 5; float rr = k % 2 == 0 ? ro : ri; pts[k] = new PointF(cx + rr * (float)Math.Cos(an), cy + rr * (float)Math.Sin(an)); }
                    using (var sb = new SolidBrush(C.A(C.Ink, a * gridA))) g.FillPolygon(sb, pts);
                }
                leftX = pr.Right + 14;
                roomA = leftX + cw + 24 > W + EX - 26 - hintsW ? 0 : roomA;
            }
            queuePillR = RectangleF.Empty;
            if (gridA > 0.01f)
            {
                // always there (v1.3): with nothing queued it is an outline that opens the playlists
                int qn = QueueItems().Count;
                {
                    string ql = qn > 0 ? "QUEUE  " + qn : "QUEUE";
                    var pr = new RectangleF(leftX, H - 29, Draw.W(g, fBadge, ql) + 26, 22);
                    queuePillR = pr;
                    using (var pp = Draw.RR(pr, 11))
                    {
                        if (qn > 0) using (var pb = new SolidBrush(C.A(queuePillHover ? Color.White : C.Teal, a * gridA))) g.FillPath(pb, pp);
                        else using (var pn = new Pen(C.A(queuePillHover ? Color.White : C.Teal, a * gridA * 0.8f), 1.5f)) g.DrawPath(pn, pp);
                    }
                    Draw.Center(g, fBadge, ql, C.A(qn > 0 ? C.Ink : queuePillHover ? Color.White : C.Teal, a * gridA), new RectangleF(pr.X, pr.Y + 0.5f, pr.Width, pr.Height));
                    leftX = pr.Right + 14;
                    roomA = leftX + cw + 24 > W + EX - 26 - hintsW ? 0 : roomA;
                }
            }
            if (UpdateNewer())
            {
                // a newer version: the credit's spot says so (click it for the release page)
                string un = "\u2605  Boxguy Launcher v" + Ver(prefs.UpdateSeen) + " is out: see what is new";
                float uw = Draw.W(g, ff, un);
                updR = new RectangleF(leftX - 6, H - 29, uw + 12, ff.LineH + 8);
                if (leftX + uw + 24 <= W + EX - 26 - hintsW || (roomA > 0.01f && leftX == 26 - EX)) Draw.Txt(g, ff, un, C.A(updHover ? Color.White : C.Yellow, a), leftX, H - 25);
                else updR = RectangleF.Empty;
            }
            else { updR = RectangleF.Empty; if (roomA > 0.01f) Draw.Txt(g, ff, credit, C.A(C.Muted, a * 0.85f * roomA), leftX, H - 25); }
        }

        // Controller hints drawn with Xbox style button marks, right aligned; returns the width used
        static readonly Color XA = Color.FromArgb(96, 178, 56), XB = Color.FromArgb(226, 68, 60), XX = Color.FromArgb(58, 140, 230), XY = Color.FromArgb(240, 192, 48);
        float DrawPadHints(Gfx g, float right, float y, float a) { return DrawPadHints(g, right, y, a, null); }
        float DrawPadHints(Gfx g, float right, float y, float a, string[][] hints)
        {
            // each hint: button marks, then a short label (the main screen's, unless others are given)
            if (hints == null) hints = new[] {
                // only the everyday ones; holding SELECT opens the list of everything else (voting, queuing, editing, recap)
                new[] { "A", "Open" }, new[] { "X", "Favorite" }, new[] { "Y", "Surprise" },
                new[] { "LB", "RB", "Filter" }, new[] { "LT", "RT", "Packs / Games" }, new[] { "RS", "Players" }, new[] { "SEL", "Hold: All controls" } };
            const float gapItem = 16, gapLabel = 5, gapMark = 3;
            float cy = y + fCaption2.LineH / 2 + 0.5f;
            Func<string, float> markW = m => m.Length == 1 || m == "RS" ? 17 : m == "START" ? 26 : 24;
            float total = 0;
            foreach (var h in hints)
            {
                for (int i = 0; i < h.Length - 1; i++) total += markW(h[i]) + (i > 0 ? gapMark : 0);
                total += gapLabel + Draw.W(g, fCaption2, h[h.Length - 1]);
            }
            total += gapItem * (hints.Length - 1);
            float x = right - total;
            foreach (var h in hints)
            {
                for (int i = 0; i < h.Length - 1; i++)
                {
                    if (i > 0) x += gapMark;
                    string m = h[i]; float mw = markW(m);
                    DrawPadMark(g, m, new RectangleF(x, cy - 8.5f, mw, 17), a);
                    x += mw;
                }
                x += gapLabel;
                string label = h[h.Length - 1];
                Draw.Txt(g, fCaption2, label, C.A(C.Text, a * 0.8f), x, y);
                x += Draw.W(g, fCaption2, label) + gapItem;
            }
            return total;
        }

        // PlayStation controllers usually reach Windows through a helper that makes them look like an Xbox pad,
        // so the pad itself cannot say which it is. The real device is still listed by Windows though:
        // Sony's maker number (054C) among the connected game devices means the PlayStation look.
        bool PadIsSony; double selectDownAt; bool selectUsed;
        [StructLayout(LayoutKind.Sequential)] struct RAWINPUTDEVICELIST { public IntPtr hDevice; public uint dwType; }
        [DllImport("user32.dll", SetLastError = true)] static extern uint GetRawInputDeviceList([Out] RAWINPUTDEVICELIST[] list, ref uint num, uint size);
        [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Unicode)] static extern uint GetRawInputDeviceInfo(IntPtr dev, uint cmd, StringBuilder data, ref uint size);
        static bool DetectSony()
        {
            if (IsMono) return false;
            try
            {
                uint n = 0, sz = (uint)Marshal.SizeOf(typeof(RAWINPUTDEVICELIST));
                GetRawInputDeviceList(null, ref n, sz);
                if (n == 0) return false;
                var list = new RAWINPUTDEVICELIST[n];
                if (GetRawInputDeviceList(list, ref n, sz) == uint.MaxValue) return false;
                foreach (var d in list)
                {
                    if (d.dwType != 2) continue; // HID devices (not mouse or keyboard)
                    uint len = 0; GetRawInputDeviceInfo(d.hDevice, 0x20000007, null, ref len);
                    if (len == 0) continue;
                    var sb = new StringBuilder((int)len + 1);
                    GetRawInputDeviceInfo(d.hDevice, 0x20000007, sb, ref len);
                    if (sb.ToString().ToUpperInvariant().Contains("VID_054C")) return true;
                }
            }
            catch { }
            return false;
        }
        bool PadPS { get { return prefs.PadStyle == 2 || (prefs.PadStyle == 0 && PadIsSony); } }

        void DrawPadMark(Gfx g, string m, RectangleF r, float a) { DrawPadMark(g, m, r, a, PadPS); }
        void DrawPadMark(Gfx g, string m, RectangleF r, float a, bool usePs)
        {
            if (m == "START")
            {
                // START: the Menu button (three lines) on Xbox, Options on PlayStation, as a dark pill like SELECT
                using (var path = Draw.RR(r, r.Height / 2))
                {
                    using (var b = new SolidBrush(C.A(C.T(Color.FromArgb(70, 62, 104)), a))) g.FillPath(b, path);
                    using (var pen = new Pen(C.A(C.T(Color.FromArgb(120, 110, 160)), a), 1f)) g.DrawPath(pen, path);
                }
                float sx = r.X + r.Width / 2, sy = r.Y + r.Height / 2;
                using (var pen = new Pen(C.A(Color.White, a), 1.3f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                {
                    if (usePs) { g.DrawLine(pen, sx - 4.5f, sy - 3, sx + 4.5f, sy - 3); g.DrawLine(pen, sx - 4.5f, sy + 3, sx + 4.5f, sy + 3); using (var b = new SolidBrush(C.A(Color.White, a))) g.FillEllipse(b, sx - 1.3f, sy - 1.3f, 2.6f, 2.6f); }
                    else for (int i = -1; i <= 1; i++) g.DrawLine(pen, sx - 4.5f, sy + i * 3.2f, sx + 4.5f, sy + i * 3.2f);
                }
                return;
            }
            if (m == "SEL")
            {
                // SELECT: the View button (two windows) on Xbox, Create / Share (three lines) on PlayStation
                using (var path = Draw.RR(r, r.Height / 2))
                {
                    using (var b = new SolidBrush(C.A(C.T(Color.FromArgb(70, 62, 104)), a))) g.FillPath(b, path);
                    using (var pen = new Pen(C.A(C.T(Color.FromArgb(120, 110, 160)), a), 1f)) g.DrawPath(pen, path);
                }
                float cx = r.X + r.Width / 2, cy = r.Y + r.Height / 2;
                using (var pen = new Pen(C.A(Color.White, a), 1.3f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                {
                    if (usePs) for (int i = -1; i <= 1; i++) g.DrawLine(pen, cx - 4.5f, cy + i * 3.2f, cx + 4.5f, cy + i * 3.2f);
                    else { g.DrawRectangle(pen, cx - 5, cy - 4, 6.5f, 5.5f); g.DrawLine(pen, cx - 1.5f, cy + 4, cx + 5, cy + 4); g.DrawLine(pen, cx + 5, cy + 4, cx + 5, cy - 1.5f); }
                }
                return;
            }
            if (m == "DOWN")
            {
                // the d-pad pushed down: a plus shape with its lower arm lit
                using (var path = Draw.RR(r, r.Height / 2)) using (var b = new SolidBrush(C.A(C.T(Color.FromArgb(70, 62, 104)), a))) g.FillPath(b, path);
                float cx = r.X + r.Width / 2, cy = r.Y + r.Height / 2;
                using (var b = new SolidBrush(C.A(C.T(Color.FromArgb(130, 120, 170)), a))) { g.FillRectangle(b, cx - 2, cy - 7, 4, 14); g.FillRectangle(b, cx - 7, cy - 2, 14, 4); }
                using (var b = new SolidBrush(C.A(Color.White, a))) g.FillRectangle(b, cx - 2, cy + 1, 4, 6);
                return;
            }
            if (usePs)
            {
                if (m.Length == 1)
                {
                    // the PlayStation face buttons: a dark disc with the colored shape
                    using (var b = new SolidBrush(C.A(C.T(Color.FromArgb(40, 36, 58)), a))) g.FillEllipse(b, r);
                    float cx = r.X + r.Width / 2, cy = r.Y + r.Height / 2, k = r.Width * 0.26f;
                    var col = m == "A" ? C.T(Color.FromArgb(124, 178, 232)) : m == "B" ? C.T(Color.FromArgb(255, 102, 102)) : m == "X" ? C.T(Color.FromArgb(242, 140, 220)) : C.T(Color.FromArgb(64, 226, 160));
                    using (var pen = new Pen(C.A(col, a), 1.6f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                    {
                        if (m == "A") { g.DrawLine(pen, cx - k, cy - k, cx + k, cy + k); g.DrawLine(pen, cx + k, cy - k, cx - k, cy + k); }
                        else if (m == "B") g.DrawEllipse(pen, cx - k, cy - k, k * 2, k * 2);
                        else if (m == "X") g.DrawRectangle(pen, cx - k * 0.9f, cy - k * 0.9f, k * 1.8f, k * 1.8f);
                        else g.DrawPolygon(pen, new[] { new PointF(cx, cy - k * 1.05f), new PointF(cx + k * 1.05f, cy + k * 0.8f), new PointF(cx - k * 1.05f, cy + k * 0.8f) });
                    }
                    return;
                }
                string ps = m == "LB" ? "L1" : m == "RB" ? "R1" : m == "LT" ? "L2" : m == "RT" ? "R2" : m == "RS" ? "R3" : m == "LS" ? "L3" : m;
                using (var path = Draw.RR(r, m[1] == 'T' ? 5 : r.Height / 2))
                {
                    using (var b = new SolidBrush(C.A(C.T(Color.FromArgb(70, 62, 104)), a))) g.FillPath(b, path);
                    using (var pen = new Pen(C.A(C.T(Color.FromArgb(120, 110, 160)), a), 1f)) g.DrawPath(pen, path);
                }
                Draw.Center(g, fIcon, ps, C.A(Color.White, a), new RectangleF(r.X, r.Y + 0.5f, r.Width, r.Height));
                return;
            }
            if (m.Length == 1)
            {
                var col = m == "A" ? XA : m == "B" ? XB : m == "X" ? XX : XY;
                using (var b = new SolidBrush(C.A(col, a))) g.FillEllipse(b, r);
                Draw.Center(g, fIcon, m, C.A(m == "Y" ? C.Ink : Color.White, a), new RectangleF(r.X, r.Y + 0.5f, r.Width, r.Height));
                return;
            }
            float rad = m == "RS" ? r.Height / 2 : (m[1] == 'T' ? 5 : r.Height / 2);
            using (var path = Draw.RR(r, rad))
            {
                using (var b = new SolidBrush(C.A(C.T(Color.FromArgb(70, 62, 104)), a))) g.FillPath(b, path);
                using (var pen = new Pen(C.A(C.T(Color.FromArgb(120, 110, 160)), a), 1f)) g.DrawPath(pen, path);
            }
            Draw.Center(g, fIcon, m, C.A(Color.White, a), new RectangleF(r.X, r.Y + 0.5f, r.Width, r.Height));
        }

        void DrawGrid(Gfx g, float te)
        {
            float gridA = 1 - Draw.EaseOut(Draw.Clamp01(t / 0.38f));
            var oldClip = g.Clip;
            g.SetClip(new RectangleF(-EX, GridClipTop, W + 2 * EX, GridBottom - GridClipTop + 8), CombineMode.Intersect);
            float view0 = GridClipTop - 40, view1 = GridBottom + 60;
            for (int i = 0; i < items.Length; i++)
            {
                heartR[i] = RectangleF.Empty;
                if (t > 0 && i == heroItem) continue;
                var it = items[i]; var p = it.P;
                float vis = tileVis[i];
                if (vis < 0.01f) continue;
                int slot = SlotOf(i);
                float ip = IntroP(slot);
                if (ip <= 0) continue;
                float h = tileHover[i];
                var r = TileNow(i);
                if (r.Bottom < view0 || r.Y > view1) continue; // scrolled out of sight
                bool popT = C.Cur.Pop;
                r.Y += (1 - Draw.EaseOut(ip)) * 22 - h * (popT ? 5 : 2) - te * 10;
                // only a hovered tile changes size (resizing pictures is slow). A Pop theme grows it 8%: still inside the
                // gap between tiles, so it never covers its neighbors
                if (h > 0.001f) r = Draw.Grow(r, 1 + (popT ? 0.08f : 0.03f) * h);
                float a = Math.Min(ip * 2.6f, 1f) * gridA * vis;
                // a see-through picture costs several times a solid one: the last few percent of a fade are
                // invisible, so the tile is simply solid from there (the slide still carries the motion)
                if (a > 0.95f) a = 1f;
                if (a < 0.03f) continue;
                // Coming and going without see-through pictures on GDI+ (a see-through tile costs several times a solid one,
                // and 12 at once is what made switching lag at full screen). On Direct2D (GPU), alpha + bilinear scaling is free,
                // so tiles fade and glide smoothly with no NearestNeighbor shimmer.
                if (a < 1f && !lite && gridA > 0.99f)
                {
                    float k = Draw.EaseOut(a);
                    if (k < 0.08f) continue;
                    float sc = match[i] ? 0.88f + 0.12f * k : 0.65f + 0.35f * k;
                    r = Draw.Grow(r, sc);
                    if (!g.OnCard) { a = 1f; quickScale = true; }
                    else quickScale = false;
                }
                else quickScale = false;
                bool scrollingNow = Math.Abs(scroll - scrollTarget) > 0.05f;
                bool slotMoving = match[i] && slot >= 0 && (Math.Abs(px[i] - SlotRect(slot).X) > 0.1f || Math.Abs(py[i] - SlotRect(slot).Y) > 0.1f);
                tileMovingNow = scrollingNow || ip < 1f || slotMoving || t > 0f || h > 0.001f || a < 1f;

                if (a > 0.97f && !quickScale)
                {
                    DrawShadow(g, r, a, h); // no shadow while a tile fades: one less see-through picture per tile
                    if (C.Cur.Pop && h > 0.01f) DrawShadow(g, new RectangleF(r.X, r.Y + 6 * h, r.Width, r.Height), a * h, h); // deeper, lifted off the page
                }
                bool bingeFrame = C.IsBinge && BingeStyle.CrispGeometryAndTabs && !spinning;
                if (h > 0.01f && !bingeFrame)
                {
                    var glowCol = C.A(spinning ? C.Yellow : C.Pink, 0.9f * h * a);
                    using (var gp = Draw.RR(Draw.Grow(r, 1.035f), 15)) using (var gb = new SolidBrush(glowCol)) g.FillPath(gb, gp);
                }

                leavingNow = !match[i];
                if (it.G == null) DrawTile(g, p, r, a);
                else DrawGameTile(g, it, r, a);
                leavingNow = false; quickScale = false;

                // BINGE #3: sleek "Continue Watching" red progress bar along bottom edge of played tiles
                if (C.IsBinge && BingeStyle.ContinueBar && !quickScale)
                {
                    int pSecs = 0, pCnt = 0;
                    if (prefs.PlaySeconds != null) prefs.PlaySeconds.TryGetValue(it.FavKey, out pSecs);
                    if (prefs.Plays != null) prefs.Plays.TryGetValue(it.FavKey, out pCnt);
                    bool playedAny = pSecs > 0 || pCnt > 0 || (prefs.LastPlayed != null && prefs.LastPlayed.ContainsKey(it.FavKey));
                    if (playedAny)
                    {
                        float frac = pSecs > 0 ? Math.Min(0.94f, Math.Max(0.22f, pSecs / 3600f))
                                   : pCnt > 0 ? Math.Min(0.92f, 0.25f + pCnt * 0.14f) : 0.35f;
                        float bw = Math.Max(12f, r.Width - 10f), bx = r.X + 5f, by = r.Bottom - 5f;
                        using (var tb = new SolidBrush(C.A(Color.FromArgb(205, 22, 22, 22), a))) g.FillRectangle(tb, bx, by, bw, 3f);
                        using (var fb = new SolidBrush(C.A(Color.FromArgb(229, 9, 20), a))) g.FillRectangle(fb, bx, by, bw * frac, 3f);
                    }
                }

                // BINGE #6: sharp #E50914 "TOP 10" corner ribbon on top-10 community-ranked games
                if (C.IsBinge && BingeStyle.Top10Badge && it.G != null && !spinning && !quickScale)
                {
                    int rank = GameInfo.PlayerRank(it.G.Norm);
                    if (rank >= 1 && rank <= 10)
                    {
                        var tr = new RectangleF(r.X + 7, r.Y + 6, 30, 28);
                        using (var sh = new SolidBrush(C.A(Color.FromArgb(135, 0, 0, 0), a))) g.FillRectangle(sh, tr.X + 1, tr.Y + 2, tr.Width, tr.Height);
                        using (var tp = Draw.RR(tr, 2.5f)) using (var tb = new SolidBrush(C.A(Color.FromArgb(229, 9, 20), a))) g.FillPath(tb, tp);
                        Draw.Center(g, fIcon, "TOP", C.A(Color.White, a), new RectangleF(tr.X, tr.Y + 1.5f, tr.Width, 12));
                        Draw.Center(g, fBadge, "10", C.A(Color.White, a), new RectangleF(tr.X, tr.Y + 12.5f, tr.Width, 14));
                    }
                }

                // BINGE #4: crisp pure-white 2.5px Netflix TV focus frame on hovered / focused tiles
                if (h > 0.01f && bingeFrame)
                {
                    using (var fp = Draw.Hug(r, 14, 2.5f))
                    using (var pen = new Pen(C.A(Color.White, h * a), 2.5f)) g.DrawPath(pen, fp);
                }

                // favorite heart: always shown when set, otherwise only on hover
                bool fav = IsFav(it.FavKey);
                float ha = Math.Max(fav ? 1f : 0f, h) * a;
                if (ha > 0.02f && !spinning)
                {
                    float pop = favPop[i];
                    var hr = new RectangleF(r.Right - 34, r.Y + 6, 28, 28);
                    heartR[i] = hr;
                    using (var cb = new SolidBrush(C.A(C.T(Color.FromArgb(150, 16, 10, 30)), ha))) g.FillEllipse(cb, hr);
                    DrawHeart(g, hr.X + hr.Width / 2, hr.Y + hr.Height / 2 + 0.5f, 7.5f * (1 + 0.45f * (float)Math.Sin(pop * Math.PI)), fav, ha);
                }

                // captions never get wider than the tile's own slot, so neighbors never overlap
                var slotW = tgtW - 4;
                var cap = new RectangleF(r.X + r.Width / 2 - slotW / 2, r.Bottom + 5, slotW, 22);
                if (it.G != null)
                {
                    var capColor = p.Installed ? (h > 0.5f ? C.Yellow : C.Text) : C.Muted;
                    // pack and players only show on the tile players point at (or pick with the controller)
                    // name, with the player count right under it
                    string pl = it.G.PlayersText();
                    // on Recent: when it was last played and for how long, instead of the player count
                    string played = filter == 2 ? PlayedText(it.FavKey, false) : null;
                    var subCol = played != null ? C.Teal : (Fits(it.G) ? C.Muted : C.Pink);
                    if (played != null) pl = played;
                    // always under the tile: games without their own picture show their pack's cover now, not a name card
                    Draw.CenterFit(g, fCaption, it.G.Name, cap.Width, C.A(capColor, a), cap);
                    if (pl.Length > 0) Draw.CenterFit(g, fCaption2, pl, cap.Width, C.A(subCol, a), new RectangleF(cap.X, cap.Bottom - 2, cap.Width, 18));
                }
                else if (query.Length > 0 && matchGame[i] != null && !nameMatch[i])
                {
                    Draw.CenterFit(g, fCaption, matchGame[i], cap.Width, C.A(C.Yellow, a), cap);
                    Draw.Center(g, fCaption2, "in " + p.Short, C.A(C.Muted, a), new RectangleF(cap.X, cap.Bottom - 2, cap.Width, 18));
                }
                else
                {
                    var capColor = p.Installed ? (h > 0.5f ? C.Yellow : C.Text) : C.Muted;
                    Draw.CenterFit(g, fCaption, p.Short, cap.Width, C.A(capColor, a), cap);
                    string pplayed = filter == 2 ? PlayedText(it.FavKey, false) : null;
                    if (pplayed != null) Draw.CenterFit(g, fCaption2, (p.Games.Length == 1 ? "Standalone  \u2022  " : "") + pplayed, cap.Width, C.A(C.Teal, a), new RectangleF(cap.X, cap.Bottom - 3, cap.Width, 18));
                    else if (p.Games.Length == 1) Draw.Center(g, fCaption2, "Standalone", C.A(C.Muted, a), new RectangleF(cap.X, cap.Bottom - 3, cap.Width, 18)); // a single game, not a pack
                    if (players > 0 && p.Games.Length > 0)
                    {
                        // how many of the pack's games work for the chosen player count
                        int fit = FitCount(p);
                        string sub = fit == p.Games.Length ? "ALL " + fit + " FIT" : fit + " OF " + p.Games.Length + " FIT";
                        float sw = Draw.W(g, fBadge, sub) + 18;
                        var pr = new RectangleF(r.X + 8, r.Bottom - 28, sw, 20);
                        using (var pp = Draw.RR(pr, 10)) using (var pb = new SolidBrush(C.A(C.T(Color.FromArgb(215, 16, 10, 30)), a))) g.FillPath(pb, pp);
                        Draw.Center(g, fBadge, sub, C.A(fit == p.Games.Length ? C.Yellow : Color.White, a), pr);
                    }
                }
            }

            // group headings (sorted by pack or category)
            for (int gi = 0; gi < groupHeads.Count; gi++)
            {
                float hy = groupHeads[gi].Value - scroll;
                if (hy < view0 - 40 || hy > view1) continue;
                float ia = IntroP(0) * gridA;
                string label = groupHeads[gi].Key.ToUpperInvariant();
                var col = groupHeads[gi].Key == RecHead ? C.Pink : sortMode == 3 ? GenreColor(groupHeads[gi].Key) : C.Yellow;
                float lx = slotR.Count > 0 ? slotR[0].X : 26;
                using (var b = new SolidBrush(C.A(col, ia))) g.FillEllipse(b, lx, hy + 7, 10, 10);
                Draw.Txt(g, fLabel, label, C.A(C.Text, ia), lx + 18, hy + 3);
                float lw = Draw.W(g, fLabel, label);
                Draw.Txt(g, fCaption2, groupCounts[gi], C.A(C.Muted, ia), lx + 33 + lw, hy + 4);
                float lineX = lx + 45 + lw + Draw.W(g, fCaption2, groupCounts[gi]);
                using (var pen = new Pen(C.A(C.T(Color.FromArgb(40, 255, 255, 255)), ia), 1)) g.DrawLine(pen, lineX, hy + 12, W - lx, hy + 12);
            }

            g.Clip = oldClip;

            float ms = MaxScroll();
            thumbR = trackR = RectangleF.Empty;
            if (ms > 1 && gridA > 0.01f)
            {
                float trackY = GridY - 4, trackH = GridBottom - GridY;
                float view = GridBottom - GridY;
                float thumbH = Math.Max(40, trackH * view / (view + ms));
                float thumbY = trackY + (trackH - thumbH) * (scroll / ms);
                trackR = new RectangleF(W + EX - 22, trackY, 22, trackH);
                thumbR = new RectangleF(W + EX - 22, thumbY, 22, thumbH);
                float tw = 5 + 4 * thumbHover;
                if (thumbHover > 0.01f)
                    using (var p = Draw.RR(new RectangleF(W + EX - 10 - tw / 2 - 1, trackY, tw + 2, trackH), (tw + 2) / 2))
                    using (var b = new SolidBrush(C.A(C.T(Color.FromArgb(25, 255, 255, 255)), thumbHover * gridA))) g.FillPath(b, p);
                using (var p = Draw.RR(new RectangleF(W + EX - 10 - tw / 2, thumbY, tw, thumbH), tw / 2))
                using (var b = new SolidBrush(C.A(C.Lerp(C.Muted, C.Yellow, thumbHover), (0.6f + 0.4f * thumbHover) * gridA))) g.FillPath(b, p);
            }

            if (visible.Count == 0)
            {
                string title = "No matches", line;
                if (query.Length > 0) line = "Nothing " + (filter == 1 ? "in your favorites " : filter == 2 ? "you played recently " : "in the collection ") + "matches \u201C" + query + "\u201D" + (players > 0 ? " for " + players + (players == 1 ? " player" : " players") : "");
                else if (gamesView && catSel.Count >= 2 && catAll) { title = "No game has all of those"; line = "Switch to ANY to see games with any of them"; }
                else if (filter == 1 && !AnyFav()) { title = "No favorites yet"; line = "Hover a pack or game and click the heart to add it here"; }
                else if (filter == 2 && prefs.Recent.Count == 0) { title = "Nothing played yet"; line = "Games you start from the launcher show up here"; }
                else if (players > 0)
                {
                    string pc = players + (players == 1 ? " player" : " players");
                    title = filter == 1 ? "No favorites for " + pc : filter == 2 ? "Nothing recent for " + pc : "Nothing for " + pc;
                    line = (filter == 0 ? "Change" : "Try ALL, or change") + " the player count above";
                }
                else line = "Try a different filter";
                Draw.Center(g, fDetailTitle, title, C.A(C.Text, gridA), new RectangleF(0, 300, W, 40));
                Draw.Center(g, fSmall, line, C.A(C.Muted, gridA), new RectangleF(0, 342, W, 24));
            }
        }

        bool AnyFav() { foreach (var it in items) if (it.G == null ? PackHasFav(it) : IsFav(it.FavKey)) return true; return false; }

        static void DrawHeart(Gfx g, float cx, float cy, float s, bool filled, float a)
        {
            using (var path = new GraphicsPath())
            {
                // two round lobes meeting in a point
                path.AddBezier(cx, cy + s, cx - s * 1.9f, cy - s * 0.1f, cx - s * 1.05f, cy - s * 1.45f, cx, cy - s * 0.55f);
                path.AddBezier(cx, cy - s * 0.55f, cx + s * 1.05f, cy - s * 1.45f, cx + s * 1.9f, cy - s * 0.1f, cx, cy + s);
                path.CloseFigure();
                if (filled) using (var b = new SolidBrush(C.A(C.Pink, a))) g.FillPath(b, path);
                using (var pen = new Pen(C.A(filled ? C.Pink : Color.White, a), 2f) { LineJoin = LineJoin.Round }) g.DrawPath(pen, path);
            }
        }
    }
}
