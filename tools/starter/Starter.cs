// The starter (v1.3): the exe people download, run and update. It runs on the .NET Framework that every Windows 10
// and 11 PC already has, and carries the launcher (built for .NET 10) inside it.
//
// When it starts (a new download, or the first start after an update) it:
//   1. checks that Microsoft's .NET 10 Desktop Runtime is installed. If not, it explains and offers to install it
//      (the official installer, checked against the SHA-512 Microsoft publishes for it; Windows asks for permission),
//   2. puts the launcher it carries in its own place, under its own file name (it is kept as "<name>.starter" until
//      the launcher clears it away), and starts it. From then on the exe IS the launcher: no starter, no delay.
//   Only where its folder cannot be changed does it keep the launcher in data\app and start it from there each time,
//   telling it the real folder (BOXGUY_HOME) and this exe (BOXGUY_EXE, which updates replace).
// It also passes the checks of the v1.2.0 updater (a .NET Framework program named Boxguy Launcher for Jackbox,
// version 1.3.0, over 500 KB), so v1.2.0 can update to it in one click.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;

[assembly: AssemblyTitle("Boxguy Launcher for Jackbox")]
[assembly: AssemblyProduct("Boxguy Launcher for Jackbox")]
[assembly: AssemblyVersion("1.3.0.0")]
[assembly: AssemblyFileVersion("1.3.0.0")]

namespace BoxguyStarter
{
    static class Program
    {
        [STAThread]
        static int Main(string[] args)
        {
            // the usual start (.NET 10 is there, the launcher already unpacked) touches no window code at all, so
            // Windows Forms is never even loaded: the starter adds as little as possible before the launcher opens
            if (!SetupForm.RuntimeOnDisk() && !InstallRuntime(args)) return 1;
            // .NET 10 is there: this starter steps aside for good and the launcher takes its file name, so from now on
            // the exe opens the launcher directly. Where the folder cannot be changed, it keeps going through data\app.
            int r;
            if (Become(args, out r)) return r;
            return Run(args);
        }

        static bool Become(string[] args, out int result)
        {
            result = 0;
            string me = Me, tmp = me + ".new", aside = me + ".starter"; // not ".old": that name is the previous version, kept by updates to go back to
            try
            {
                using (var rs = Assembly.GetExecutingAssembly().GetManifestResourceStream("app.exe"))
                using (var fs = File.Create(tmp)) rs.CopyTo(fs);
                try { if (File.Exists(aside)) File.Delete(aside); } catch { }
                File.Move(me, aside); // a running program can be renamed
                try { File.Move(tmp, me); }
                catch { File.Move(aside, me); throw; }
            }
            catch { try { if (File.Exists(tmp)) File.Delete(tmp); } catch { } return false; }
            try
            {
                Process.Start(new ProcessStartInfo(me, string.Join(" ", args.Select(Quote))) { UseShellExecute = false, WorkingDirectory = Home });
                return true;
            }
            catch (Exception ex) { Warn("Boxguy Launcher could not start:\n" + ex.Message); result = 1; return true; }
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        static bool InstallRuntime(string[] args)
        {
            ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072; // TLS 1.2
            {
                try { SetProcessDPIAware(); } catch { }
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                bool updated = args.Any(a => a.Equals("--updated", StringComparison.OrdinalIgnoreCase));
                string wait = Path.Combine(Path.Combine(Home, "data"), "update_wait.txt");
                try { if (updated) { Directory.CreateDirectory(Path.GetDirectoryName(wait)); File.WriteAllText(wait, "installing .NET 10"); } } catch { }
                var f = new SetupForm();
                Application.Run(f);
                try { if (File.Exists(wait)) File.Delete(wait); } catch { }
                return f.Ready;
            }
        }

        static string Me { get { return Path.GetFullPath(Assembly.GetExecutingAssembly().Location); } }
        static string Home { get { return Path.GetDirectoryName(Me); } }

        // ---- the launcher inside: put in data\app when missing or different, then started
        static int Run(string[] args)
        {
            string dir = Path.Combine(Path.Combine(Home, "data"), "app"), app = Path.Combine(dir, "Boxguy Launcher for Jackbox.exe");
            try
            {
                Directory.CreateDirectory(dir);
                foreach (var old in Directory.GetFiles(dir, "*.old-*")) try { File.Delete(old); } catch { } // versions that were still running last time
                // a quick look first: this starter exactly as it was when it last unpacked (size and time) and the
                // launcher still there. Only otherwise is the launcher inside read and compared (5 MB, a few ms more)
                var meInfo = new FileInfo(Me);
                string stamp = meInfo.Length + "|" + meInfo.LastWriteTimeUtc.Ticks, stampFile = Path.Combine(dir, "starter.stamp");
                if (File.Exists(app) && File.Exists(stampFile) && File.ReadAllText(stampFile) == stamp) goto start;
                byte[] inside; string sum;
                using (var rs = Assembly.GetExecutingAssembly().GetManifestResourceStream("app.exe"))
                using (var ms = new MemoryStream()) { rs.CopyTo(ms); inside = ms.ToArray(); }
                using (var sha = SHA256.Create()) sum = BitConverter.ToString(sha.ComputeHash(inside)).Replace("-", "");
                string sumFile = Path.Combine(dir, "app.sha256");
                bool same = File.Exists(app) && File.Exists(sumFile) && File.ReadAllText(sumFile).Trim() == sum && new FileInfo(app).Length == inside.Length;
                if (!same)
                {
                    string tmp = app + ".new";
                    File.WriteAllBytes(tmp, inside);
                    if (File.Exists(app))
                    {
                        try { File.Delete(app); }
                        catch { File.Move(app, app + ".old-" + DateTime.Now.Ticks); } // still running (an update in progress): a running program can be renamed
                    }
                    File.Move(tmp, app);
                    File.WriteAllText(sumFile, sum);
                }
                File.WriteAllText(stampFile, stamp);
            }
            catch (Exception ex)
            {
                if (!File.Exists(app)) { Warn("Boxguy Launcher could not be set up in this folder:\n" + ex.Message + "\n\nMove it to a folder you can change (not Program Files) and open it again."); return 1; }
            }
            start:
            // the launcher inherits these from this process: its real folder, and the exe that updates replace
            Environment.SetEnvironmentVariable("BOXGUY_HOME", Home);
            Environment.SetEnvironmentVariable("BOXGUY_EXE", Me);
            var psi = new ProcessStartInfo(app, string.Join(" ", args.Select(Quote))) { UseShellExecute = false, WorkingDirectory = Home };
            try
            {
                using (var p = Process.Start(psi)) { p.WaitForExit(); return p.ExitCode; }
            }
            catch (Exception ex)
            {
                Warn("Boxguy Launcher could not start:\n" + ex.Message);
                return 1;
            }
        }
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        static void Warn(string text) { MessageBox.Show(text, "Boxguy Launcher", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
        static string Quote(string a) { return a.Length > 0 && a.IndexOfAny(new[] { ' ', '"' }) < 0 ? a : "\"" + a.Replace("\"", "\\\"") + "\""; }
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool SetProcessDPIAware();
    }

    sealed class SetupForm : Form
    {
        // where things come from (the environment overrides are only for testing)
        static readonly string DotnetMeta = Environment.GetEnvironmentVariable("BOXGUY_SETUP_DOTNET") ?? "https://builds.dotnet.microsoft.com/dotnet/release-metadata/10.0/releases.json";
        const string DotnetPage = "https://dotnet.microsoft.com/download/dotnet/10.0";
        const int NeedMajor = 10;

        static readonly Color Bg = Color.FromArgb(27, 16, 54), Panel = Color.FromArgb(42, 28, 82), Yellow = Color.FromArgb(255, 210, 63), Soft = Color.FromArgb(196, 181, 240), Pink = Color.FromArgb(255, 60, 142);
        public bool Ready; // .NET 10 is there now
        readonly Image guy;
        string title = "Getting Boxguy Launcher v1.3 ready", line = "", detail = "";
        float progress = -1; // -1: no bar
        readonly Pill go = new Pill(), later = new Pill();
        Action goAction, laterAction;

        public SetupForm()
        {
            Text = "Boxguy Launcher";
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
            try { using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("guy.png")) guy = Image.FromStream(s); } catch { }
            FormBorderStyle = FormBorderStyle.FixedSingle; MaximizeBox = false; StartPosition = FormStartPosition.CenterScreen;
            AutoScaleMode = AutoScaleMode.Dpi; Font = new Font("Segoe UI", 10f);
            Fonts.Load();
            ClientSize = new Size(560, 330); BackColor = Bg; DoubleBuffered = true;
            foreach (var b in new[] { go, later })
            {
                b.Font = Fonts.Get("Supria Bold", 11f, FontStyle.Bold);
                b.Height = 40; b.Top = 268; b.Cursor = Cursors.Hand; b.Visible = false; Controls.Add(b);
            }
            go.BackColor = Yellow; go.ForeColor = Bg; go.Width = 200; go.Left = 336;
            later.BackColor = Panel; later.ForeColor = Color.White; later.Width = 140; later.Left = 186;
            go.Click += delegate { var a = goAction; if (a != null) a(); };
            later.Click += delegate { var a = laterAction; if (a != null) a(); };
            Shown += delegate { Begin(); };
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            float k = DeviceDpi / 96f;
            if (guy != null) g.DrawImage(guy, 20 * k, 26 * k, 150 * k, 120 * k);
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            using (var f = Fonts.Get("Supria Black", 8.5f, FontStyle.Bold)) using (var b = new SolidBrush(Yellow)) Fonts.Draw(g, "BOXGUY LAUNCHER FOR JACKBOX", f, b, 186 * k, 30 * k, 1.6f * k);
            float tp = 17f; // the headline is one line: a long one gets a little smaller instead of wrapping
            for (; tp > 12f; tp -= 0.5f) using (var f = Fonts.Get("Supria Black", tp, FontStyle.Bold)) if (Fonts.Width(g, title, f) <= 352 * k) break;
            using (var f = Fonts.Get("Supria Black", tp, FontStyle.Bold)) using (var b = new SolidBrush(Color.White)) Fonts.Draw(g, title, f, b, 185 * k, 48 * k + (17f - tp) * k, 0);
            using (var f = new Font("Segoe UI", 10f)) using (var b = new SolidBrush(Soft)) g.DrawString(line, f, b, new RectangleF(186 * k, 94 * k, 354 * k, 110 * k));
            if (progress >= 0)
            {
                var r = new RectangleF(186 * k, 214 * k, 350 * k, 10 * k);
                using (var b = new SolidBrush(Panel)) g.FillRectangle(b, r);
                using (var b = new SolidBrush(Yellow)) g.FillRectangle(b, r.X, r.Y, r.Width * Math.Max(0, Math.Min(1, progress)), r.Height);
            }
            using (var f = new Font("Segoe UI", 8.5f)) using (var b = new SolidBrush(Color.FromArgb(169, 155, 214))) g.DrawString(detail, f, b, new RectangleF(186 * k, 230 * k, 354 * k, 34 * k));
        }

        void Ui(Action a) { try { if (IsHandleCreated && !IsDisposed) BeginInvoke(a); } catch { } }
        void Say(string t, string l, float p = -1, string d = "") { Ui(() => { title = t; line = l; progress = p; detail = d; Invalidate(); }); }
        void Buttons(string goText, Action goA, string laterText, Action laterA)
        {
            Ui(() =>
            {
                go.Text = goText; goAction = goA; go.Visible = goText != null;
                later.Text = laterText; laterAction = laterA; later.Visible = laterText != null;
                if (go.Visible) go.Focus();
            });
        }

        void Begin()
        {
            Say("One more thing: .NET 10",
                "Boxguy Launcher v1.3 runs on Microsoft .NET 10, which this PC does not have yet. It is free, from Microsoft, and about 60 MB. Windows asks for permission to install it.");
            Buttons("Install .NET 10", () => { Buttons(null, null, null, null); new Thread(InstallDotnet) { IsBackground = true }.Start(); }, "Not now", () => Close());
        }

        // ---- 1. the .NET 10 Desktop Runtime, the newest release Microsoft lists
        void InstallDotnet()
        {
            string tmp = null;
            try
            {
                Say("Downloading .NET 10", "From Microsoft. This can take a minute.", 0);
                var meta = (Dictionary<string, object>)new JavaScriptSerializer { MaxJsonLength = 64 * 1024 * 1024 }.DeserializeObject(Get(DotnetMeta));
                var rel = (Dictionary<string, object>)((object[])meta["releases"])[0];
                var wd = (Dictionary<string, object>)rel["windowsdesktop"];
                Dictionary<string, object> file = null;
                foreach (Dictionary<string, object> f in (object[])wd["files"])
                    if ((string)f["rid"] == "win-x64" && ((string)f["name"]).EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) { file = f; break; }
                if (file == null) throw new Exception("Microsoft's list had no installer for this PC");
                string url = (string)file["url"], hash = ((string)file["hash"]).ToLowerInvariant();
                if (!url.StartsWith("https://builds.dotnet.microsoft.com/", StringComparison.OrdinalIgnoreCase) && !url.StartsWith("https://download.visualstudio.microsoft.com/", StringComparison.OrdinalIgnoreCase))
                    throw new Exception("the installer was not on Microsoft's site");
                tmp = Path.Combine(Path.GetTempPath(), "windowsdesktop-runtime-" + wd["version"] + "-win-x64.exe");
                Download(url, tmp, p => Say("Downloading .NET 10", "From Microsoft. This can take a minute.", p, (int)(p * 100) + "%"));
                string got;
                using (var sha = SHA512.Create()) using (var fs = File.OpenRead(tmp)) got = BitConverter.ToString(sha.ComputeHash(fs)).Replace("-", "").ToLowerInvariant();
                if (got != hash) throw new Exception("the download did not match Microsoft's checksum");

                Say("Installing .NET 10", "Click Yes if Windows asks for permission. Microsoft's installer shows its own progress.", -1);
                var p0 = Process.Start(new ProcessStartInfo(tmp, "/install /passive /norestart") { UseShellExecute = true });
                p0.WaitForExit();
                int code = p0.ExitCode;
                if (code == 1602 || code == 1223) throw new OperationCanceledException();
                if (!RuntimeOnDisk() && code != 0 && code != 3010) throw new Exception("the installer stopped (code " + code + ")");
                if (!RuntimeOnDisk())
                {
                    // Windows thinks it is installed but its files are gone (a broken install): Microsoft's installer repairs it
                    var p1 = Process.Start(new ProcessStartInfo(tmp, "/repair /passive /norestart") { UseShellExecute = true });
                    p1.WaitForExit();
                }
                if (!RuntimeOnDisk()) throw new Exception(".NET 10 was not found after installing");
                Say("All set", "Opening Boxguy Launcher.", 1);
                Thread.Sleep(500);
                Ui(() => { Ready = true; Close(); });
            }
            catch (OperationCanceledException)
            {
                Say("Installing .NET 10 was cancelled", "The launcher needs it to run. You can try again, or get it yourself from Microsoft's site.");
                Buttons("Try again", () => { Buttons(null, null, null, null); new Thread(InstallDotnet) { IsBackground = true }.Start(); }, "Open the site", () => Open(DotnetPage));
            }
            catch (Exception ex)
            {
                string why = ex is WebException ? "this PC could not reach Microsoft's site. Is it online?" : ex.Message.TrimEnd('.') + ".";
                Say(".NET 10 could not be installed", "The reason: " + why + " You can also get it yourself from Microsoft's site (the .NET Desktop Runtime 10, x64), then open the launcher again.");
                Buttons("Open the site", () => Open(DotnetPage), "Close", () => Close());
            }
            finally { try { if (tmp != null && File.Exists(tmp)) File.Delete(tmp); } catch { } }
        }

        // ---- helpers
        static string Get(string url)
        {
            using (var wc = new WebClient()) { wc.Headers["User-Agent"] = "Boxguy-Launcher/1.3"; wc.Encoding = System.Text.Encoding.UTF8; return wc.DownloadString(url); }
        }
        static void Download(string url, string file, Action<float> progress)
        {
            var rq = (HttpWebRequest)WebRequest.Create(url);
            rq.UserAgent = "Boxguy-Launcher/1.3"; rq.Timeout = 20000; rq.ReadWriteTimeout = 20000; rq.AllowAutoRedirect = true;
            using (var rs = (HttpWebResponse)rq.GetResponse())
            using (var src = rs.GetResponseStream())
            using (var dst = File.Create(file))
            {
                long total = rs.ContentLength, got = 0; var buf = new byte[81920]; int n; var last = Stopwatch.StartNew();
                while ((n = src.Read(buf, 0, buf.Length)) > 0)
                {
                    dst.Write(buf, 0, n); got += n;
                    if (total > 0 && last.ElapsedMilliseconds > 100) { progress((float)got / total); last.Restart(); }
                }
            }
            progress(1);
        }
        static void Open(string url) { try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); } catch { } }

        /// <summary>Is the .NET Desktop Runtime 10 or newer (64-bit) installed?</summary>
        public static bool RuntimeOnDisk()
        {
            var roots = new List<string>();
            try { var r = Environment.GetEnvironmentVariable("DOTNET_ROOT"); if (!string.IsNullOrEmpty(r)) roots.Add(r); } catch { }
            try { var pf = Environment.GetEnvironmentVariable("ProgramW6432"); if (string.IsNullOrEmpty(pf)) pf = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles); roots.Add(Path.Combine(pf, "dotnet")); } catch { }
            foreach (var root in roots)
                try
                {
                    var d = Path.Combine(Path.Combine(root, "shared"), "Microsoft.WindowsDesktop.App");
                    if (!Directory.Exists(d)) continue;
                    foreach (var v in Directory.GetDirectories(d))
                    {
                        var n = Path.GetFileName(v); int dot = n.IndexOf('.'); int major;
                        if (dot > 0 && int.TryParse(n.Substring(0, dot), out major) && major >= NeedMajor && n.IndexOf('-') < 0) return true; // not a preview
                    }
                }
                catch { }
            return false;
        }
    }

    // the launcher's own lettering (Supria, embedded) for the headline, the small overline and the buttons, so this
    // screen looks like the launcher. The embedded Supria has letters, digits and a little punctuation only, so any
    // other character (a colon, say) is drawn in Segoe UI in the same spot; the body text stays Segoe UI.
    static class Fonts
    {
        static readonly PrivateFontCollection pfc = new PrivateFontCollection();
        static readonly string Covered = " !,-.?0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz";
        static bool loaded;
        public static void Load()
        {
            if (loaded) return; loaded = true;
            foreach (var w in new[] { "Bold", "Black" })
                try
                {
                    using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("supria_" + w + ".ttf"))
                    {
                        if (s == null) continue;
                        var data = new byte[s.Length]; s.Read(data, 0, data.Length);
                        IntPtr mem = System.Runtime.InteropServices.Marshal.AllocCoTaskMem(data.Length); // kept for the life of the process
                        System.Runtime.InteropServices.Marshal.Copy(data, 0, mem, data.Length);
                        pfc.AddMemoryFont(mem, data.Length);
                    }
                }
                catch { }
        }
        public static Font Get(string family, float pt, FontStyle style)
        {
            try { foreach (var f in pfc.Families) if (f.Name == family) return new Font(f, pt, FontStyle.Regular, GraphicsUnit.Point); } catch { }
            return new Font("Segoe UI", pt, style);
        }
        static bool IsSupria(Font f) { return f.FontFamily.Name.StartsWith("Supria"); }
        // one line, in runs: the covered characters in Supria, the rest in Segoe UI. spacing adds letter spacing (px)
        public static void Draw(Graphics g, string text, Font f, Brush b, float x, float y, float spacing)
        {
            if (string.IsNullOrEmpty(text)) return;
            var sf = StringFormat.GenericTypographic; sf.FormatFlags |= StringFormatFlags.MeasureTrailingSpaces;
            using (var fb = new Font("Segoe UI", f.SizeInPoints * 0.92f, FontStyle.Bold))
            {
                bool sup = IsSupria(f);
                if (spacing <= 0 && (!sup || text.All(c => Covered.IndexOf(c) >= 0))) { g.DrawString(text, sup ? f : fb, b, x, y, sf); return; }
                float dy = (f.GetHeight(g) - fb.GetHeight(g)) * 0.6f;
                foreach (char c in text)
                {
                    bool ok = sup && Covered.IndexOf(c) >= 0; var ff = ok ? f : fb; string t = c.ToString();
                    g.DrawString(t, ff, b, x, ok ? y : y + dy, sf);
                    x += g.MeasureString(t, ff, 1000, sf).Width + spacing;
                }
            }
        }
        public static float Width(Graphics g, string text, Font f)
        {
            var sf = StringFormat.GenericTypographic; sf.FormatFlags |= StringFormatFlags.MeasureTrailingSpaces;
            return g.MeasureString(text, f, 2000, sf).Width;
        }
    }

    // a rounded button like the launcher's own (a flat Windows button looked out of place on this screen)
    sealed class Pill : Control
    {
        bool hover, down;
        public Pill()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor | ControlStyles.Selectable, true);
            TabStop = true;
        }
        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; down = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { down = true; Invalidate(); base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { down = false; Invalidate(); base.OnMouseUp(e); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
        protected override void OnTextChanged(EventArgs e) { Invalidate(); base.OnTextChanged(e); }
        protected override bool IsInputKey(Keys k) { return k == Keys.Enter || k == Keys.Space || base.IsInputKey(k); }
        protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space) { OnClick(EventArgs.Empty); e.Handled = true; } base.OnKeyDown(e); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            var r = new RectangleF(1, 1, Width - 2, Height - 2 - (down ? 0 : 3));
            if (down) r.Offset(0, 2);
            Color c = BackColor; if (hover && !down) c = Color.FromArgb(Math.Min(255, c.R + 18), Math.Min(255, c.G + 18), Math.Min(255, c.B + 18));
            // the shape is drawn three times larger and scaled down, so its edges are smooth everywhere
            // (some GDI+ versions draw filled curves without smoothing)
            const int S = 3;
            using (var bmp = new Bitmap(Width * S, Height * S))
            {
                using (var hg = Graphics.FromImage(bmp))
                {
                    hg.SmoothingMode = SmoothingMode.AntiAlias; hg.ScaleTransform(S, S);
                    using (var bg = new SolidBrush(Parent != null ? Parent.BackColor : Color.Black)) hg.FillRectangle(bg, 0, 0, Width, Height);
                    if (!down) using (var sh = Path(new RectangleF(1, 4, Width - 2, Height - 5))) using (var b = new SolidBrush(Color.FromArgb(70, 0, 0, 0))) hg.FillPath(b, sh);
                    using (var p = Path(r)) using (var b = new SolidBrush(c)) hg.FillPath(b, p);
                    if (Focused && ShowFocusCues)
                        using (var p = Path(RectangleF.Inflate(r, -3, -3))) using (var pen = new Pen(Color.FromArgb(110, ForeColor), 1.5f)) hg.DrawPath(pen, p);
                }
                g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.DrawImage(bmp, new Rectangle(0, 0, Width, Height));
            }
            float w = Fonts.Width(g, Text, Font), h = Font.GetHeight(g);
            using (var b = new SolidBrush(ForeColor)) Fonts.Draw(g, Text, Font, b, r.X + (r.Width - w) / 2, r.Y + (r.Height - h) / 2 + 1, 0);
        }
        static GraphicsPath Path(RectangleF r)
        {
            float d = r.Height; var p = new GraphicsPath();
            p.AddArc(r.X, r.Y, d, d, 90, 180); p.AddArc(r.Right - d, r.Y, d, d, 270, 180); p.CloseFigure(); return p;
        }
    }
}
