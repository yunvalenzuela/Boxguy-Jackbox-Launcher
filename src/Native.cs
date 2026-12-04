// Windows calls, embedded pictures and the launcher's name.

using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Reflection;
using System.Runtime.InteropServices;

namespace JackboxPartyLauncher
{
    // ---- what the launcher calls itself
    static class Branding
    {
        public const string Over = "COMPLETE COLLECTION LAUNCHER";
        public const string Title = "THE JACKBOX PARTY PACK";
        public const string Footer = "\u00A9 2026 Jackbox Games, Inc.";
    }

    static class Native
    {
        [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
        [DllImport("user32.dll")] public static extern bool ReleaseCapture();
        [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
        [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
        public static bool OursInFront()
        {
            try { uint pid; GetWindowThreadProcessId(GetForegroundWindow(), out pid); return pid == (uint)Process.GetCurrentProcess().Id; }
            catch { return true; }
        }
        [DllImport("user32.dll")] public static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr w, IntPtr l);
        [DllImport("dwmapi.dll")] public static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int val, int size);

        [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; public POINT(int x, int y) { X = x; Y = y; } }
        [StructLayout(LayoutKind.Sequential)] public struct SIZE { public int W, H; public SIZE(int w, int h) { W = w; H = h; } }
        [StructLayout(LayoutKind.Sequential, Pack = 1)] public struct BLENDFUNCTION { public byte BlendOp, BlendFlags, SourceConstantAlpha, AlphaFormat; }
        [DllImport("gdi32.dll")] public static extern bool GdiFlush();
        [DllImport("user32.dll")] public static extern bool UpdateLayeredWindow(IntPtr hwnd, IntPtr hdcDst, ref POINT pptDst, ref SIZE psize, IntPtr hdcSrc, ref POINT pprSrc, int crKey, ref BLENDFUNCTION pblend, int dwFlags);
        [DllImport("user32.dll")] public static extern IntPtr GetDC(IntPtr hWnd);
        [DllImport("user32.dll")] public static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);
        [DllImport("gdi32.dll")] public static extern IntPtr CreateCompatibleDC(IntPtr hDC);
        [DllImport("gdi32.dll")] public static extern bool DeleteDC(IntPtr hdc);
        [DllImport("gdi32.dll")] public static extern IntPtr SelectObject(IntPtr hDC, IntPtr hObject);
        [DllImport("gdi32.dll")] public static extern bool DeleteObject(IntPtr hObject);
        [DllImport("user32.dll")] public static extern int GetUpdateRgn(IntPtr hWnd, IntPtr hRgn, bool erase);
        [DllImport("gdi32.dll")] public static extern IntPtr CreateRectRgn(int x1, int y1, int x2, int y2);
        [DllImport("gdi32.dll")] public static extern bool StretchBlt(IntPtr hdc, int x, int y, int cx, int cy, IntPtr hdcSrc, int x1, int y1, int cx1, int cy1, uint rop);
        [DllImport("gdi32.dll")] public static extern int SetStretchBltMode(IntPtr hdc, int mode);
        [DllImport("gdi32.dll")] public static extern bool BitBlt(IntPtr hdc, int x, int y, int cx, int cy, IntPtr hdcSrc, int x1, int y1, uint rop);
        [StructLayout(LayoutKind.Sequential)] public struct BIH { public int biSize, biWidth, biHeight; public short biPlanes, biBitCount; public int biCompression, biSizeImage, biXPelsPerMeter, biYPelsPerMeter, biClrUsed, biClrImportant; }
        [DllImport("gdi32.dll", EntryPoint = "CreateDIBSection")] public static extern IntPtr CreateDib(IntPtr hdc, ref BIH bmi, uint usage, out IntPtr bits, IntPtr section, uint offset);

        public static void TryDpiAware() { try { SetProcessDPIAware(); } catch { } }

        // --- frame pacing: wait for the desktop compositor, which runs at the monitor refresh rate
        [DllImport("dwmapi.dll")] static extern int DwmFlush();
        [DllImport("dwmapi.dll")] static extern int DwmIsCompositionEnabled(out bool enabled);
        [StructLayout(LayoutKind.Sequential)] struct NativeMsg { public IntPtr hwnd; public uint msg; public IntPtr wParam, lParam; public uint time; public int x, y; }
        [DllImport("user32.dll")] static extern bool PeekMessage(out NativeMsg msg, IntPtr hWnd, uint min, uint max, uint remove);

        static readonly bool fakeVsync = Environment.GetEnvironmentVariable("JBPL_FAKE_VSYNC") == "1";
        public static bool VsyncAvailable()
        {
            if (fakeVsync) return true;
            try { bool on; return DwmIsCompositionEnabled(out on) == 0 && on; } catch { return false; }
        }
        public static bool WaitForVsync()
        {
            if (fakeVsync) { System.Threading.Thread.Sleep(7); return true; }
            try { return DwmFlush() == 0; } catch { return false; }
        }
        public static bool AppIdle() { try { NativeMsg m; return !PeekMessage(out m, IntPtr.Zero, 0, 0, 0); } catch { return false; } }

        public static float DpiScale()
        {
            try { using (var g = Graphics.FromHwnd(IntPtr.Zero)) return Math.Max(1f, g.DpiX / 96f); } catch { return 1f; }
        }

        // The box guy picture is stored as a photo (JPEG, small) plus its see-through outline (a tiny PNG),
        // put back together here: about a quarter of the size of one PNG, and it looks the same.
        public static Image Splash()
        {
            using (var rgb = (Bitmap)Res("splash_rgb.jpg"))
            using (var al = (Bitmap)Res("splash_a.png"))
            {
                int w = rgb.Width, h = rgb.Height;
                var outB = new Bitmap(w, h, PixelFormat.Format32bppArgb);
                var r0 = new Rectangle(0, 0, w, h);
                var dc = rgb.LockBits(r0, ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
                var da = al.LockBits(r0, ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
                var dout = outB.LockBits(r0, ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
                try
                {
                    var pc = new byte[dc.Stride * h]; var pa = new byte[da.Stride * h];
                    Marshal.Copy(dc.Scan0, pc, 0, pc.Length); Marshal.Copy(da.Scan0, pa, 0, pa.Length);
                    for (int y = 0; y < h; y++)
                        for (int x = 0; x < w; x++)
                            pc[y * dc.Stride + x * 4 + 3] = pa[y * da.Stride + x * 4]; // the outline's grey level becomes the alpha
                    for (int y = 0; y < h; y++) Marshal.Copy(pc, y * dc.Stride, IntPtr.Add(dout.Scan0, y * dout.Stride), w * 4);
                }
                finally { rgb.UnlockBits(dc); al.UnlockBits(da); outB.UnlockBits(dout); }
                return outB;
            }
        }

        public static bool HasRes(string name) { return Assembly.GetExecutingAssembly().GetManifestResourceInfo(name) != null; }
        public static Image Res(string name)
        {
            using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
            {
                if (s == null) return new Bitmap(16, 16);
                using (var img = Image.FromStream(s)) return new Bitmap(img);
            }
        }
    }
}
