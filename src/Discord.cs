using System;
using System.IO;
using System.IO.Pipes;
using System.Text;
using System.Threading;

namespace JackboxPartyLauncher
{
    // ---- Discord Rich Presence (v1.3): "Playing Quiplash 3, Party Pack 7" on the player's Discord profile.
    // Talks to the Discord app running on this PC through its local pipe (discord-ipc-0 to 9): no account, no
    // internet calls of our own, and nothing happens unless the setting is on and Discord is running.
    // Everything runs on one background thread; the launcher only calls Set() and Clear().
    static class DiscordPresence
    {
        // The application id from the Discord Developer Portal (discord.com/developers/applications). Its name is what
        // Discord shows as "Playing ...". Kept here so a fork can use its own; data\discord.txt overrides it.
        public const string DefaultAppId = "1583699660344918079"; // "Boxguy Launcher" on the Discord Developer Portal
        public static string AppId { get { return appId ?? (appId = ReadAppId()); } } // read once, not on every update
        static string appId;
        static string ReadAppId()
        {
            try { var f = Path.Combine(Paths.Data, "discord.txt"); if (File.Exists(f)) { var t = File.ReadAllText(f).Trim(); if (t.Length > 0) return t; } } catch { }
            return DefaultAppId;
        }
        static readonly AutoResetEvent wake = new AutoResetEvent(false); // a new status wakes the thread at once
        public static bool Ready { get { return AppId.Length > 0; } }

        static readonly object sync = new object();
        static string wantDetails, wantState; static long wantStart; static bool dirty, clear;
        static Thread th; static volatile bool stop; static string lastTraced;

        public static void Set(string details, string state, DateTime startUtc)
        {
            if (!Ready) return;
            lock (sync) { wantDetails = details; wantState = state; wantStart = (long)(startUtc - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalSeconds; dirty = true; clear = false; } wake.Set();
            EnsureThread();
        }
        public static void Clear()
        {
            lock (sync) { if (wantDetails == null && !dirty) return; wantDetails = null; dirty = true; clear = true; } wake.Set();
            EnsureThread();
        }
        public static void Stop() { stop = true; }

        static void EnsureThread()
        {
            lock (sync)
            {
                if (th != null && th.IsAlive) return;
                stop = false;
                th = new Thread(Loop) { IsBackground = true, Name = "discord" };
                th.Start();
            }
        }

        static void Loop()
        {
            NamedPipeClientStream pipe = null; int nonce = 0; var since = System.Diagnostics.Stopwatch.StartNew();
            while (!stop)
            {
                try
                {
                    bool d; lock (sync) d = dirty;
                    // every 30 s the current status is sent again: it notices Discord closing or restarting (a broken pipe
                    // only shows when written to), and puts the status back once Discord is open again
                    if (!d && since.Elapsed.TotalSeconds >= 30) { lock (sync) { if (wantDetails != null) { dirty = true; d = true; } } since.Restart(); }
                    if (!d) { wake.WaitOne(1000); continue; } // asleep until there is something to send (or the 30 s re-send)
                    if (pipe == null || !pipe.IsConnected)
                    {
                        pipe = Connect();
                        if (pipe == null) { Thread.Sleep(15000); continue; } // Discord is not running: look again later
                        Write(pipe, 0, "{\"v\":1,\"client_id\":\"" + AppId + "\"}");
                        Read(pipe); // READY (or an error; either way the next frame tells)
                    }
                    string details, state; long start; bool cl;
                    lock (sync) { details = wantDetails; state = wantState; start = wantStart; cl = clear; dirty = false; }
                    int pid = Environment.ProcessId;
                    string activity = cl || details == null ? "null"
                        : "{\"details\":" + PollServer.J(details) + ",\"state\":" + PollServer.J(state ?? "") + ",\"timestamps\":{\"start\":" + start + "},\"assets\":{\"large_image\":\"boxguy\",\"large_text\":\"Boxguy Launcher for Jackbox\"}}";
                    Write(pipe, 1, "{\"cmd\":\"SET_ACTIVITY\",\"args\":{\"pid\":" + pid + ",\"activity\":" + activity + "},\"nonce\":\"" + (++nonce) + "\"}");
                    Read(pipe); since.Restart();
                    if (details != lastTraced || cl) { lastTraced = cl ? null : details; Paths.Trace("discord: " + (cl ? "cleared" : "showing " + details)); }
                }
                catch (Exception ex)
                {
                    Paths.Trace("discord: " + ex.GetType().Name);
                    try { if (pipe != null) pipe.Dispose(); } catch { }
                    pipe = null; lock (sync) { if (wantDetails != null || clear) dirty = true; } // send it again once connected
                    Thread.Sleep(5000);
                }
            }
            try { if (pipe != null) pipe.Dispose(); } catch { }
        }
        static NamedPipeClientStream Connect()
        {
            for (int i = 0; i < 10; i++)
            {
                var p = new NamedPipeClientStream(".", "discord-ipc-" + i, PipeDirection.InOut, PipeOptions.None);
                try { p.Connect(300); return p; } catch { p.Dispose(); }
            }
            return null;
        }
        // a frame: opcode (4 bytes, little endian), length (4 bytes), then the JSON
        static void Write(Stream s, int op, string json)
        {
            var body = Encoding.UTF8.GetBytes(json);
            var buf = new byte[8 + body.Length];
            BitConverter.GetBytes(op).CopyTo(buf, 0); BitConverter.GetBytes(body.Length).CopyTo(buf, 4); body.CopyTo(buf, 8);
            s.Write(buf, 0, buf.Length); s.Flush();
        }
        static string Read(Stream s)
        {
            var head = new byte[8]; int n = 0;
            while (n < 8) { int r = s.Read(head, n, 8 - n); if (r <= 0) throw new IOException("closed"); n += r; }
            int len = BitConverter.ToInt32(head, 4); if (len < 0 || len > 1 << 20) throw new IOException("bad frame");
            var body = new byte[len]; n = 0;
            while (n < len) { int r = s.Read(body, n, len - n); if (r <= 0) throw new IOException("closed"); n += r; }
            return Encoding.UTF8.GetString(body);
        }
    }
}
