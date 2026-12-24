// The small windows: the box guy outside the main window, his jump, the splash screen.

using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace JackboxPartyLauncher
{
    // =====================================================================
    // The box guy, popping out of the launcher: his own see-through window sitting on the launcher's
    // top-left corner, so he can stick out past its edge. Clicks on the empty space around him go
    // through to whatever is underneath (Windows does that for fully see-through pixels).
    // =====================================================================
    sealed class GuyWindow : Form
    {
        public const float LW = 520, LH = 510;        // size in launcher units (room to grow, flip and jump)
        public const float OX = -222, OY = -314;      // top-left, relative to the launcher's inside
        public const float GH = 176;                  // the box guy's height
        public const float GuyX = 146, Ground = 410;   // where he stands inside this window (feet at y 96 of the launcher)
        readonly float scale;
        readonly Bitmap guyBmp;
        Bitmap frame;
        Graphics frameG;
        Rectangle lastClear;
        public Action Pressed;                        // set by the launcher
        public Bitmap Frame { get { return frame; } }  // what he looks like right now (premultiplied), for screenshots
        public bool Hovered;

        public GuyWindow(Image guy, float scale)
        {
            this.scale = scale;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            AutoScaleMode = AutoScaleMode.None;
            StartPosition = FormStartPosition.Manual;
            Text = "";
            float gw = guy.Width * GH / guy.Height;
            guyBmp = new Bitmap(Math.Max(1, (int)Math.Round(gw * scale)), Math.Max(1, (int)Math.Round(GH * scale)), PixelFormat.Format32bppPArgb);
            using (var g = Gfx.Open(guyBmp))
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.DrawImage(guy, new Rectangle(0, 0, guyBmp.Width, guyBmp.Height));
            }
            int fw = Math.Max(1, (int)Math.Ceiling(LW * scale)), fh = Math.Max(1, (int)Math.Ceiling(LH * scale));
            // the picture is drawn straight into the bitmap Windows shows (no copying every frame)
            IntPtr sdc = Native.GetDC(IntPtr.Zero);
            try
            {
                var bi = new BITMAPINFOHEADER { biSize = 40, biWidth = fw, biHeight = -fh, biPlanes = 1, biBitCount = 32 };
                dibBmp = CreateDIBSection(sdc, ref bi, 0, out dibBits, IntPtr.Zero, 0);
                if (dibBmp != IntPtr.Zero) { dibDc = Native.CreateCompatibleDC(sdc); dibOld = Native.SelectObject(dibDc, dibBmp); }
            }
            finally { Native.ReleaseDC(IntPtr.Zero, sdc); }
            frame = dibBmp != IntPtr.Zero ? new Bitmap(fw, fh, fw * 4, PixelFormat.Format32bppPArgb, dibBits) : new Bitmap(fw, fh, PixelFormat.Format32bppPArgb);
            frameG = Graphics.FromImage(frame);
            frameG.InterpolationMode = InterpolationMode.HighQualityBilinear;
            frameG.PixelOffsetMode = PixelOffsetMode.HighQuality;
            frameG.SmoothingMode = SmoothingMode.AntiAlias;
            Size = frame.Size;
        }

        public float GuyW { get { return guyBmp.Width / scale; } }

        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                cp.ExStyle |= 0x80000 | 0x80 | 0x08000000; // layered (see-through), tool window (no taskbar), no focus steal
                return cp;
            }
        }
        protected override bool ShowWithoutActivation { get { return true; } }

        // draws him and puts the window at (screen) x, y
        public void Show(int x, int y, float dx, float dy, float tilt, float squash, float alpha) { Show(x, y, dx, dy, tilt, squash, alpha, 1f, false, 0f); }
        // Fast path: when only his place on screen changes (most of a hop), the window is just moved;
        // Windows keeps the picture, so nothing is redrawn and old and new pictures can never mix.
        float pDx = float.NaN, pDy, pTilt, pSquash, pSize, pSpin, pFace; byte pAlpha; bool pushedOnce;
        [DllImport("user32.dll", EntryPoint = "SetWindowPos")] static extern bool MoveOnly(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
        public void Show(int x, int y, float dx, float dy, float tilt, float squash, float alpha, float size, bool mirror, float spin)
        { Show(x, y, dx, dy, tilt, squash, alpha, size, mirror ? -1f : 1f, spin); }
        // faceX: 1 = facing right, -1 = mirrored; in between he is turning (squeezed sideways, like a card flipping)
        public void Show(int x, int y, float dx, float dy, float tilt, float squash, float alpha, float size, float faceX, float spin)
        {
            bool mirror = faceX < 0;
            byte op = (byte)Math.Max(0, Math.Min(255, (int)(alpha * 255)));
            if (pushedOnce && dx == pDx && dy == pDy && tilt == pTilt && squash == pSquash && size == pSize && spin == pSpin && faceX == pFace && op == pAlpha)
            {
                if (Left != x || Top != y) MoveOnly(Handle, IntPtr.Zero, x, y, 0, 0, 0x0001 | 0x0004 | 0x0010); // no size, no z-order, no activate
                return;
            }
            pDx = dx; pDy = dy; pTilt = tilt; pSquash = squash; pSize = size; pSpin = spin; pFace = faceX; pAlpha = op; pushedOnce = true;
            var g = frameG;
            g.ResetTransform();
            if (!lastClear.IsEmpty)
            {
                g.CompositingMode = CompositingMode.SourceCopy;
                g.FillRectangle(Brushes.Transparent, lastClear);
                g.CompositingMode = CompositingMode.SourceOver;
            }
            else g.Clear(Color.Transparent);
            float w = GuyW, h = GH;
            // he turns and squashes around his feet (the bottom of the box)
            float fx = (GuyX + w / 2 + dx) * scale, fy = (Ground + dy) * scale;
            g.TranslateTransform(fx, fy);
            if (Math.Abs(spin) > 0.01f)
            {
                // a flip: turns around his middle, not his feet
                float mid = h / 2 * size * scale;
                g.TranslateTransform(0, -mid); g.RotateTransform(spin); g.TranslateTransform(0, mid);
            }
            g.RotateTransform(tilt);
            float sx = (1 + squash * 0.5f) * size * (Math.Abs(faceX) < 0.06f ? (mirror ? -0.06f : 0.06f) : faceX);
            float sy = (1 - squash) * size;
            g.ScaleTransform(sx, sy);
            g.DrawImage(guyBmp, new RectangleF(-w / 2 * scale, -h * scale, w * scale, h * scale));
            // compute conservative bounding box of what we just drew so next frame only clears that region instead of the whole 520x510 DIB
            float maxR = (float)Math.Sqrt(w * w / 4 + h * h) * Math.Max(Math.Abs(sx), Math.Abs(sy)) * scale + 8;
            lastClear = Rectangle.Intersect(new Rectangle(0, 0, frame.Width, frame.Height),
                Rectangle.FromLTRB((int)Math.Floor(fx - maxR), (int)Math.Floor(fy - maxR), (int)Math.Ceiling(fx + maxR), (int)Math.Ceiling(fy + maxR)));
            Push(x, y, op);
        }

        // one bitmap kept for the window's whole life (making a new one every frame was slow, so frames came late)
        IntPtr dibBmp = IntPtr.Zero, dibDc = IntPtr.Zero, dibBits = IntPtr.Zero, dibOld = IntPtr.Zero;
        void Push(int x, int y, byte opacity)
        {
            if (dibBmp == IntPtr.Zero) { PushLayered(this, frame, x, y, opacity); return; }
            IntPtr screenDc = Native.GetDC(IntPtr.Zero);
            try
            {
                Native.GdiFlush();
                if (Width != frame.Width || Height != frame.Height)
                    SetWindowPos(Handle, IntPtr.Zero, x, y, frame.Width, frame.Height, 0x0010 | 0x0004);
                var size = new Native.SIZE(frame.Width, frame.Height);
                var src = new Native.POINT(0, 0);
                var top = new Native.POINT(x, y);
                var blend = new Native.BLENDFUNCTION { BlendOp = 0, BlendFlags = 0, SourceConstantAlpha = opacity, AlphaFormat = 1 };
                if (!Native.UpdateLayeredWindow(Handle, screenDc, ref top, ref size, dibDc, ref src, 0, ref blend, 2))
                    throw new Exception("layered window failed");
            }
            finally { Native.ReleaseDC(IntPtr.Zero, screenDc); }
        }
        void FreeDib()
        {
            try
            {
                if (dibDc != IntPtr.Zero) { Native.SelectObject(dibDc, dibOld); Native.DeleteDC(dibDc); dibDc = IntPtr.Zero; }
                if (dibBmp != IntPtr.Zero) { Native.DeleteObject(dibBmp); dibBmp = IntPtr.Zero; }
            }
            catch { }
        }

        // puts a premultiplied picture on a see-through (layered) window at screen x, y
        internal static void PushLayered(Form f, Bitmap frame, int x, int y, byte opacity)
        {
            IntPtr Handle = f.Handle;
            IntPtr screenDc = Native.GetDC(IntPtr.Zero);
            IntPtr memDc = Native.CreateCompatibleDC(screenDc);
            IntPtr hBmp = IntPtr.Zero, old = IntPtr.Zero;
            try
            {
                // Windows wants pre-blended (premultiplied) pixels here; the frame is drawn in exactly that
                // format, so its pixels are copied straight into a matching bitmap (soft edges stay clean)
                var bi = new BITMAPINFOHEADER { biSize = 40, biWidth = frame.Width, biHeight = -frame.Height, biPlanes = 1, biBitCount = 32 };
                IntPtr bits;
                hBmp = CreateDIBSection(screenDc, ref bi, 0, out bits, IntPtr.Zero, 0);
                if (hBmp == IntPtr.Zero) throw new Exception("no bitmap for the box guy");
                var data = frame.LockBits(new Rectangle(0, 0, frame.Width, frame.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
                try
                {
                    var row = new byte[frame.Width * 4];
                    for (int r = 0; r < frame.Height; r++)
                    {
                        Marshal.Copy(IntPtr.Add(data.Scan0, r * data.Stride), row, 0, row.Length);
                        Marshal.Copy(row, 0, IntPtr.Add(bits, r * frame.Width * 4), row.Length);
                    }
                }
                finally { frame.UnlockBits(data); }
                old = Native.SelectObject(memDc, hBmp);
                // only a size change needs SetWindowPos; the move happens inside UpdateLayeredWindow together with the new picture
                // (moving first, then drawing, showed the old picture at the new place for a moment: a double image)
                if (f.Width != frame.Width || f.Height != frame.Height)
                    SetWindowPos(Handle, IntPtr.Zero, x, y, frame.Width, frame.Height, 0x0010 | 0x0004); // no activate, keep order
                var size = new Native.SIZE(frame.Width, frame.Height);
                var src = new Native.POINT(0, 0);
                var top = new Native.POINT(x, y);
                var blend = new Native.BLENDFUNCTION { BlendOp = 0, BlendFlags = 0, SourceConstantAlpha = opacity, AlphaFormat = 1 };
                if (!Native.UpdateLayeredWindow(Handle, screenDc, ref top, ref size, memDc, ref src, 0, ref blend, 2))
                    throw new Exception("layered window failed");
            }
            finally
            {
                Native.ReleaseDC(IntPtr.Zero, screenDc);
                if (hBmp != IntPtr.Zero) { Native.SelectObject(memDc, old); Native.DeleteObject(hBmp); }
                Native.DeleteDC(memDc);
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        struct BITMAPINFOHEADER { public int biSize, biWidth, biHeight; public short biPlanes, biBitCount; public int biCompression, biSizeImage, biXPelsPerMeter, biYPelsPerMeter, biClrUsed, biClrImportant; }
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
        [DllImport("gdi32.dll")] static extern IntPtr CreateDIBSection(IntPtr hdc, ref BITMAPINFOHEADER bmi, uint usage, out IntPtr bits, IntPtr section, uint offset);

        protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); if (e.Button == MouseButtons.Left && Pressed != null) Pressed(); }
        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); Hovered = true; Cursor = Cursors.Hand; }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); Hovered = false; }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { if (frameG != null) frameG.Dispose(); guyBmp.Dispose(); frame.Dispose(); }
            FreeDib();
            base.Dispose(disposing);
        }
    }

    // =====================================================================
    // The window buttons as cardboard tags hanging over the launcher's top edge
    // =====================================================================

    // =====================================================================
    // Goodbye joke: when players leave, the box guy leaps out of the monitor at players
    // =====================================================================
    sealed class GuyJump : Form
    {
        readonly Image guy; readonly Rectangle scr; readonly PointF start; readonly float h0;
        readonly Stopwatch sw = new Stopwatch();
        readonly Timer timer = new Timer { Interval = 15 };
        public Action Done;
        bool finished; Rectangle lastR;
        const double Pop = 0.16, Hop = 0.22, Crouch = 0.42, Leap = 0.24, Hold = 0.30, Fade = 0.30; // Crouch: the stare; Fade: he gets sucked back into the screen
        const double Rise = Pop + Hop * 2 + Crouch; // everything before the lunge

        public GuyJump(Image guy, PointF startCenter, float startHeight, Rectangle screen)
        {
            this.guy = guy; start = startCenter; h0 = startHeight; scr = screen;
            FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual;
            AutoScaleMode = AutoScaleMode.None; TopMost = true; Text = "";
            Bounds = new Rectangle((int)start.X, (int)start.Y, 1, 1);
            timer.Tick += delegate { Step(); };
        }
        protected override CreateParams CreateParams { get { var cp = base.CreateParams; cp.ExStyle |= 0x80000 | 0x80 | 0x08000000 | 0x20 | 0x8; return cp; } } // layered, tool, no focus, click-through, topmost
        protected override bool ShowWithoutActivation { get { return true; } }

        // one picture the size of the screen, shared with Windows: each frame is drawn straight into it
        // (no new picture and no copying per frame, which is what made the jump stutter)
        IntPtr screenDc, memDc, hBmp, oldBmp, bits;
        [StructLayout(LayoutKind.Sequential)]
        struct BIH { public int biSize, biWidth, biHeight; public short biPlanes, biBitCount; public int biCompression, biSizeImage, biXPelsPerMeter, biYPelsPerMeter, biClrUsed, biClrImportant; }
        [DllImport("gdi32.dll")] static extern IntPtr CreateDIBSection(IntPtr hdc, ref BIH bmi, uint usage, out IntPtr bits, IntPtr section, uint offset);

        public void Begin()
        {
            screenDc = Native.GetDC(IntPtr.Zero);
            memDc = Native.CreateCompatibleDC(screenDc);
            var bi = new BIH { biSize = 40, biWidth = scr.Width, biHeight = -scr.Height, biPlanes = 1, biBitCount = 32 };
            hBmp = CreateDIBSection(screenDc, ref bi, 0, out bits, IntPtr.Zero, 0);
            if (hBmp == IntPtr.Zero) throw new Exception("no picture for the goodbye jump");
            oldBmp = Native.SelectObject(memDc, hBmp);
            Show(); sw.Start(); timer.Interval = 10; timer.Start();
            Sfx.Play("goodbye");
            Step();
        }

        void Step()
        {
            if (finished) return;
            double t = sw.Elapsed.TotalSeconds;
            float aspect = (float)guy.Width / guy.Height;
            float cx, cy, h, rot = 0, alpha = 1, sq = 0;
            float bigH = scr.Height * 1.35f;
            var mid = new PointF(scr.X + scr.Width / 2f, scr.Y + scr.Height * 0.55f);
            // pops out, hops toward players twice (bigger each time), crouches, then LUNGES at their face
            float baseY = start.Y - h0 * 0.35f;
            Func<float, float> hopSize = k => h0 * (1 + 0.35f * k + 0.25f * k * k);
            if (t < Pop)
            {
                float f = (float)(t / Pop);
                cx = start.X; cy = start.Y - (float)Math.Sin(f * Math.PI * 0.5) * h0 * 0.35f;
                h = h0; sq = -0.15f * (float)Math.Sin(f * Math.PI); // stretches as he pops up
            }
            else if (t < Pop + Hop * 2)
            {
                int k = t < Pop + Hop ? 0 : 1;
                float f = (float)((t - Pop - Hop * k) / Hop);
                float k0 = k, k1 = k + 1;
                h = hopSize(k0) + (hopSize(k1) - hopSize(k0)) * f;
                // each hop lands a bit closer to the middle of the screen
                float pp = (k0 + f) / 3f;
                cx = start.X + (mid.X - start.X) * pp;
                cy = baseY + (mid.Y - baseY) * pp - (float)Math.Sin(f * Math.PI) * h0 * (0.7f + 0.3f * k);
                sq = f < 0.15f ? 0.22f * (1 - f / 0.15f) : f > 0.85f ? 0.25f * (f - 0.85f) / 0.15f : -0.12f * (float)Math.Sin((f - 0.15f) / 0.7f * Math.PI);
                rot = (k == 0 ? -1 : 1) * 10 * (float)Math.Sin(f * Math.PI);
            }
            else if (t < Pop + Hop * 2 + Crouch)
            {
                // the stare: tilts his head one way, then the other (curious)... a double-take... then trembles
                float f = (float)((t - Pop - Hop * 2) / Crouch);
                h = hopSize(2); cx = start.X + (mid.X - start.X) * (2 / 3f); cy = baseY + (mid.Y - baseY) * (2 / 3f);
                if (f < 0.6f) rot = (float)Math.Sin(f / 0.6f * Math.PI * 2) * 12;                               // curious head tilts
                else if (f < 0.75f) { float d = (f - 0.6f) / 0.15f; rot = (float)Math.Sin(d * Math.PI * 3) * 7 * (1 - d); sq = -0.1f * (1 - d); cy -= h0 * 0.12f * (float)Math.Sin(d * Math.PI); } // double-take
                else { float tr = (f - 0.75f) / 0.25f; cx += (float)Math.Sin(t * 120) * 5 * tr; sq = 0.3f * tr; } // trembling, squashing down to spring
            }
            else if (t < Rise + Leap)
            {
                // LUNGE: grows faster and faster toward their face, stretched with speed, wobbling
                float f = (float)((t - Rise) / Leap), e = f * f * f;
                float sx0 = start.X + (mid.X - start.X) * (2 / 3f), sy0 = baseY + (mid.Y - baseY) * (2 / 3f);
                cx = sx0 + (mid.X - sx0) * (float)Math.Sqrt(f);
                cy = sy0 + (mid.Y - sy0) * (float)Math.Sqrt(f) - (float)Math.Sin(f * Math.PI) * h0 * 0.6f;
                h = hopSize(2) + (bigH - hopSize(2)) * e;
                sq = -0.25f * (float)Math.Sin(f * Math.PI);
                rot = (float)Math.Sin(f * 22) * 9 * (1 - f);
            }
            else if (t < Rise + Leap + Hold)
            {
                // right in their face: the picture drawn last stays as it is; only the window shakes
                // (redrawing a screen-sized picture every frame is what made the end stutter)
                float f = (float)((t - Rise - Leap) / Hold);
                if (lastR.Width > 0)
                {
                    var rnd = new Random((int)(t * 1000));
                    int shake = (int)((1 - f * 0.6f) * scr.Height * 0.02f);
                    int sx = rnd.Next(-shake, shake + 1), sy = rnd.Next(-shake, shake + 1);
                    var size0 = new Native.SIZE(lastR.Width - Math.Abs(sx), lastR.Height - Math.Abs(sy));
                    var src0 = new Native.POINT(lastR.X - scr.X + Math.Max(0, -sx), lastR.Y - scr.Y + Math.Max(0, -sy));
                    var top0 = new Native.POINT(lastR.X + Math.Max(0, sx), lastR.Y + Math.Max(0, sy));
                    var bl = new Native.BLENDFUNCTION { BlendOp = 0, BlendFlags = 0, SourceConstantAlpha = 255, AlphaFormat = 1 };
                    try { Native.UpdateLayeredWindow(Handle, screenDc, ref top0, ref size0, memDc, ref src0, 0, ref bl, 2); } catch { }
                }
                return;
            }
            else
            {
                // ...then he is sucked back into the screen like water down a drain, spinning, and is gone
                float f = (float)((t - Rise - Leap - Hold) / Fade);
                if (f >= 1) { Finish(); return; }
                float e = f * f;
                h = bigH * (1 - e) + 2;
                cx = mid.X; cy = mid.Y - (float)Math.Sin(f * Math.PI) * h0 * 0.3f;
                rot = 720 * e;
            }
            float w = h * aspect * (1 + sq * 0.5f); float hh = h * (1 - sq);
            // the picture's box on screen (with room for the tilt), cut to the screen
            float pad = Math.Max(w, hh) * 0.08f;
            var want = Rectangle.FromLTRB((int)(cx - w / 2 - pad), (int)(cy - hh / 2 - pad), (int)(cx + w / 2 + pad), (int)(cy + hh / 2 + pad));
            var r = Rectangle.Intersect(want, scr);
            if (r.Width < 2 || r.Height < 2) return;
            try
            {
                int lx = r.X - scr.X, ly = r.Y - scr.Y; // where this frame sits inside the screen-sized picture
                using (var frame = new Bitmap(r.Width, r.Height, scr.Width * 4, PixelFormat.Format32bppPArgb, IntPtr.Add(bits, (ly * scr.Width + lx) * 4)))
                using (var g = Gfx.Open(frame))
                {
                    g.Clear(Color.Transparent);
                    g.InterpolationMode = InterpolationMode.Bilinear;
                    g.PixelOffsetMode = PixelOffsetMode.HighSpeed;
                    g.CompositingQuality = CompositingQuality.HighSpeed;
                    g.CompositingMode = CompositingMode.SourceCopy;
                    g.TranslateTransform(cx - r.X, cy - r.Y);
                    g.RotateTransform(rot);
                    g.DrawImage(guy, new RectangleF(-w / 2, -hh / 2, w, hh));
                }
                var size = new Native.SIZE(r.Width, r.Height);
                var src = new Native.POINT(lx, ly);
                var top = new Native.POINT(r.X, r.Y);
                var blend = new Native.BLENDFUNCTION { BlendOp = 0, BlendFlags = 0, SourceConstantAlpha = (byte)(alpha * 255), AlphaFormat = 1 };
                if (!Native.UpdateLayeredWindow(Handle, screenDc, ref top, ref size, memDc, ref src, 0, ref blend, 2)) throw new Exception("layered window failed");
                lastR = r;
            }
            catch (Exception ex) { Paths.Log(ex, "goodbye jump"); Finish(); }
        }

        void Finish()
        {
            if (finished) return;
            finished = true; timer.Stop();
            try { Hide(); } catch { }
            try
            {
                if (hBmp != IntPtr.Zero) { Native.SelectObject(memDc, oldBmp); Native.DeleteObject(hBmp); hBmp = IntPtr.Zero; }
                if (memDc != IntPtr.Zero) { Native.DeleteDC(memDc); memDc = IntPtr.Zero; }
                if (screenDc != IntPtr.Zero) { Native.ReleaseDC(IntPtr.Zero, screenDc); screenDc = IntPtr.Zero; }
            }
            catch { }
            if (Done != null) Done();
        }
    }

    // =====================================================================
    // Splash: the box guy fades in and out on a see-through window
    // =====================================================================
    class Splash : Form
    {
        readonly Bitmap art;
        readonly Timer timer = new Timer { Interval = 15 };
        readonly Stopwatch clock = new Stopwatch();
        double offset;
        const double FadeIn = 0.35, Hold = 0.55, FadeOut = 0.3;
        readonly int cw, ch, aw, ah;

        // the splash is the window in front; as it closes it hands that spot to the launcher. Without this, Windows
        // gave the front to whatever app was open before, and the launcher opened behind everything.
        // (Windows only lets the app that is already in front choose who comes next, so this must happen here.)
        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            try { if (Launcher.MainHwnd != IntPtr.Zero && !IsMono) Native.SetForegroundWindow(Launcher.MainHwnd); } catch { }
            base.OnFormClosing(e);
        }
        static readonly bool IsMono = Type.GetType("Mono.Runtime") != null;
        public Splash()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = true;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            Text = "Boxguy Launcher";
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            float scale = Native.DpiScale();
            var src = Native.Splash();
            aw = (int)(420 * scale); ah = src.Height * aw / src.Width;
            art = new Bitmap(aw, ah, PixelFormat.Format32bppPArgb);
            using (var g = Gfx.Open(art))
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.DrawImage(src, new Rectangle(0, 0, aw, ah));
            }
            src.Dispose();
            cw = (int)(aw * 1.12f); ch = (int)(ah * 1.12f) + (int)(10 * scale);
            var wa = Screen.PrimaryScreen.WorkingArea;
            Bounds = new Rectangle(wa.X + (wa.Width - cw) / 2, wa.Y + (wa.Height - ch) / 2, cw, ch);
            timer.Tick += (s, e) => { if (!Frame() && failed && !IsDisposed) Close(); };
            Click += delegate { Skip(); };
            KeyDown += delegate { Skip(); };
        }

        protected override CreateParams CreateParams
        {
            get { var cp = base.CreateParams; cp.ExStyle |= 0x80000; /* WS_EX_LAYERED */ return cp; }
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            Paths.Trace("splash shown");
            clock.Start();
            if (!Frame()) { Close(); return; }
            timer.Interval = 10;
            timer.Start();
        }

        void Unhook() { }

        protected override void OnFormClosed(FormClosedEventArgs e) { timer.Stop(); base.OnFormClosed(e); }

        void Skip()
        {
            double t = clock.Elapsed.TotalSeconds + offset;
            if (t < FadeIn + Hold) offset += (FadeIn + Hold) - t;
        }

        Bitmap canvas;
        bool failed;
        bool Frame()
        {
            double t = clock.Elapsed.TotalSeconds + offset;
            float alpha, s, bob = 0;
            if (t < FadeIn) { float k = (float)(t / FadeIn); alpha = Draw.EaseOut(k); s = 0.86f + 0.14f * Draw.EaseBack(k); }
            else if (t < FadeIn + Hold) { alpha = 1; s = 1; bob = (float)Math.Sin((t - FadeIn) * 3.2) * 4f; }
            else if (t < FadeIn + Hold + FadeOut)
            {
                float k = (float)((t - FadeIn - Hold) / FadeOut); alpha = 1 - Draw.EaseOut(k); s = 1 + 0.08f * Draw.EaseOut(k);
                // the launcher starts fading in under the splash as it fades out: one smooth hand-over, no empty desktop between
                if (Launcher.SplashLeaving != null) Launcher.SplashLeaving.Set();
            }
            else { Unhook(); timer.Stop(); Close(); return false; }

            try
            {
                if (canvas == null) canvas = new Bitmap(cw, ch, PixelFormat.Format32bppArgb);
                using (var g = Gfx.Open(canvas))
                {
                    g.Clear(Color.Transparent);
                    g.InterpolationMode = InterpolationMode.Bilinear;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    float w = aw * s, h = ah * s;
                    g.DrawImage(art, new RectangleF((cw - w) / 2, (ch - h) / 2 + bob, w, h));
                }
                SetBits(canvas, (byte)(255 * Draw.Clamp01(alpha)));
                return true;
            }
            catch (Exception ex) { Paths.Log(ex, "splash frame"); Unhook(); timer.Stop(); failed = true; return false; }
        }

        void SetBits(Bitmap bmp, byte opacity)
        {
            IntPtr screenDc = Native.GetDC(IntPtr.Zero);
            IntPtr memDc = Native.CreateCompatibleDC(screenDc);
            IntPtr hBmp = IntPtr.Zero, old = IntPtr.Zero;
            try
            {
                hBmp = bmp.GetHbitmap(Color.FromArgb(0));
                old = Native.SelectObject(memDc, hBmp);
                var size = new Native.SIZE(bmp.Width, bmp.Height);
                var src = new Native.POINT(0, 0);
                var top = new Native.POINT(Left, Top);
                var blend = new Native.BLENDFUNCTION { BlendOp = 0, BlendFlags = 0, SourceConstantAlpha = opacity, AlphaFormat = 1 };
                if (!Native.UpdateLayeredWindow(Handle, screenDc, ref top, ref size, memDc, ref src, 0, ref blend, 2))
                    throw new Exception("layered window failed");
            }
            finally
            {
                Native.ReleaseDC(IntPtr.Zero, screenDc);
                if (hBmp != IntPtr.Zero) { Native.SelectObject(memDc, old); Native.DeleteObject(hBmp); }
                Native.DeleteDC(memDc);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { timer.Dispose(); art.Dispose(); if (canvas != null) canvas.Dispose(); }
            base.Dispose(disposing);
        }
    }
}
