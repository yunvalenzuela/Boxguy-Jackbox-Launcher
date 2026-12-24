// Where the launcher starts.

using System;
using System.Diagnostics;
using System.Drawing;
using System.Reflection;
using System.Windows.Forms;
[assembly: AssemblyTitle("Boxguy Launcher for Jackbox")]
[assembly: AssemblyDescription("Boxguy: an unofficial launcher for Jackbox Party Packs")]
[assembly: AssemblyProduct("Boxguy Launcher for Jackbox")]
[assembly: AssemblyCompany("Yun Valenzuela")]
[assembly: AssemblyCopyright("Jackbox Games, Inc.")]
[assembly: AssemblyVersion("1.3.0.0")]
[assembly: AssemblyFileVersion("1.3.0.0")]

namespace JackboxPartyLauncher
{
    static class Program
    {
        [STAThread]
        static void Main()
        {
            // any error is written to data\crash.log; the launcher keeps going instead of closing
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += (s, e) => Paths.Log(e.Exception, "ui");
            AppDomain.CurrentDomain.UnhandledException += (s, e) => Paths.Log(e.ExceptionObject as Exception ?? new Exception("unknown"), "fatal");

            Native.TryDpiAware();
            // Windows Forms keeps its drawing buffer only up to 225 x 96 pixels and makes a new one every frame
            // above that; at full screen that is megabytes per frame. Let it keep one as big as any screen.
            try
            {
                int mw = 0, mh = 0;
                foreach (var sc in Screen.AllScreens) { mw = Math.Max(mw, sc.Bounds.Width); mh = Math.Max(mh, sc.Bounds.Height); }
                BufferedGraphicsManager.Current.MaximumBuffer = new Size(Math.Max(mw, 1920) + 1, Math.Max(mh, 1080) + 1);
            }
            catch { }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Paths.Migrate();

            Paths.Trace("start");
            GameList.LoadSaved(); // packs from the last downloaded game list, before the pack list is made
            Launcher.CleanOldExeAtStart();
            GpuWarm.Start();
            // the first time a font is looked up by name, Windows' drawing library lists every installed font
            // (about a third of a second with many fonts). Done now on its own thread, while the launcher gets ready.
            try { new System.Threading.Thread(() => { var sw = Stopwatch.StartNew(); try { using (var f = new Font("Segoe UI", 12f, FontStyle.Bold, GraphicsUnit.Pixel)) { } } catch { } Paths.Trace("fonts listed early in " + sw.ElapsedMilliseconds + " ms"); }) { IsBackground = true, Name = "font warm" }.Start(); } catch { }
            // game art is loaded on demand per visible tile (avoids decoding 100+ unused covers into RAM at startup)
            // the splash plays on its own thread while the launcher loads behind it, so the launcher is ready
            // (loaded, its first frames drawn) the moment the splash ends: no gap with only the desktop showing
            bool skipIntro = false;
            try { skipIntro = Prefs.Load().SkipSplash; } catch { }
            if (Environment.GetEnvironmentVariable("JBPL_NO_SPLASH") != "1" && !skipIntro)
            {
                Launcher.SplashGate = new System.Threading.ManualResetEvent(false);
                var st = new System.Threading.Thread(() =>
                {
                    try { using (var s = new Splash()) Application.Run(s); Paths.Trace("splash done"); }
                    catch (Exception ex) { Paths.Log(ex, "splash"); Paths.Trace("splash failed: " + ex.Message); } // a splash problem never stops the launcher
                    finally { Launcher.SplashGate.Set(); }
                }) { IsBackground = true, Name = "splash" };
                st.SetApartmentState(System.Threading.ApartmentState.STA);
                st.Start();
            }
            try
            {
                Paths.Trace("creating launcher");
                var launcher = new Launcher();
                Paths.Trace("launcher created");
                Application.Run(launcher);
                Paths.Trace("launcher closed normally");
            }
            catch (Exception ex)
            {
                Paths.Log(ex, "launcher");
                Paths.Trace("launcher failed: " + ex.Message);
                MessageBox.Show("The launcher ran into a problem and has to close.\n\nDetails were saved to:\n" + Paths.CrashLog,
                    "Jackbox Party Pack Launcher", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }
}
