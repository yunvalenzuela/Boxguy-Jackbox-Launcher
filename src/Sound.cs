// Sound effects (made by the launcher itself) and the launcher music.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace JackboxPartyLauncher
{
    // Sound effects, made in code (no sound files needed) and played through Windows PlaySound
    static class Sfx
    {
        [DllImport("winmm.dll", SetLastError = true)] static extern bool PlaySound(IntPtr data, IntPtr mod, uint flags);
        const uint SND_ASYNC = 0x1, SND_NODEFAULT = 0x2, SND_MEMORY = 0x4;
        public static bool On = true;
        public static float Volume = 1; // 0 to 1, from the General settings
        // the theme's sound: 0 the usual, 1 8-bit (square waves), 2 cardboard (lower, with a papery rasp), 3 soft
        // (pure and quieter), 4 spooky (lower and wobbly). The same sounds, played on a different instrument
        public static int Style; // 0 party, 1 8-bit, 2 cardboard, 3 soft, 4 spooky, 5 bell, 6 marimba, 7 brass, 8 sleigh bells, 9 warm, 10 terminal, 11 pencil, 12 pop, 13 music box, 14 cinema (BINGE)
        static bool broken;
        const int Rate = 22050;
        static readonly Dictionary<string, GCHandle> sounds = new Dictionary<string, GCHandle>();
        static double lastHover;
        static readonly Stopwatch clock = Stopwatch.StartNew();

        // one note: frequency slides from f0 to f1; a little second harmonic makes it rounder
        static void Tone(List<float> buf, int start, double ms, double f0, double f1, double vol, double attackMs = 3, double harm = 0.25, double noise = 0)
        {
            double decay = 2.2; // how fast a note dies away (lower rings longer)
            if (Style == 2) { f0 *= 0.6; f1 *= 0.6; harm = 0.1; noise = Math.Max(noise, 0.35); }
            else if (Style == 3) { harm = 0; noise *= 0.3; vol *= 0.65; attackMs = Math.Max(attackMs, 4); }
            else if (Style == 5) { noise *= 0.3; decay = 1.3; ms *= 1.25; }
            else if (Style == 8) { f0 *= 1.25; f1 *= 1.25; noise = Math.Max(noise, 0.12); decay = 1.6; vol *= 0.75; }
            else if (Style == 9) { f0 *= 0.85; f1 *= 0.85; harm = 0; noise *= 0.5; }
            else if (Style == 14) { f0 *= 0.72; f1 *= 0.72; harm = 0.08; noise *= 0.15; decay = 2.0; }
            else if (Style == 10) { f0 *= 0.7; f1 *= 0.7; noise = 0; ms *= 0.8; }
            else if (Style == 11) { f0 *= 0.95; f1 *= 0.95; harm = 0; noise = Math.Max(noise, 0.25); decay = 2.8; vol *= 0.85; }
            // high notes are kept from getting shrill (the ear is most sensitive around 2 to 4 kHz), and every note
            // fades in over a few milliseconds: a note that starts at full level is heard as a click
            f0 = Tame(f0); f1 = Tame(f1); attackMs = Math.Max(attackMs, 4);
            int n = (int)(Rate * ms / 1000), atk = Math.Max(1, (int)(Rate * attackMs / 1000));
            while (buf.Count < start + n) buf.Add(0);
            double ph = 0; var rnd = new Random(7);
            for (int i = 0; i < n; i++)
            {
                double t = (double)i / n;
                double f = f0 + (f1 - f0) * t;
                ph += 2 * Math.PI * f / Rate;
                double env = (i < atk ? (double)i / atk : 1) * Math.Pow(1 - t, decay);
                double nz = noise * (rnd.NextDouble() * 2 - 1), v;
                switch (Style)
                {
                    case 1: case 10: v = SoftSquare(ph) + nz * 0.5; break;                                        // square wave
                    case 5: v = Math.Sin(ph) + 0.45 * Math.Sin(2.76 * ph) * Math.Pow(1 - t, 3) + nz; break;       // bell: a ringing off-key partial
                    case 8: v = Math.Sin(ph) + 0.6 * Math.Sin(ph * 1.008 + 1) + 0.25 * Math.Sin(3 * ph) + nz; v *= 0.6; break; // sleigh bells: shimmer
                    case 9: v = 2 / Math.PI * Math.Asin(Math.Sin(ph)) + nz; break;                                // warm: a triangle wave
                    case 14: v = Math.Sin(ph) + 0.18 * Math.Sin(2 * ph) * Math.Pow(1 - t, 2) + nz * 0.25; break;  // cinema: warm deep sub-rounded sine
                    case 11: { double sc = 0.7 + 0.3 * Math.Sin(2 * Math.PI * 47 * i / Rate); v = Math.Sin(ph) * sc + nz * sc; break; } // pencil: a scratchy, uneven stroke
                    default: v = Math.Sin(ph) + harm * Math.Sin(2 * ph) + nz; break;
                }
                buf[start + i] += (float)(v * env * vol);
            }
        }

        static double Tame(double f) { return f <= 1200 ? f : 1200 * Math.Pow(f / 1200, 0.55); }
        // a square wave made of its first three odd harmonics: the 8-bit sound without the fizz of a perfect square
        static double SoftSquare(double ph) { return 0.42 * (Math.Sin(ph) + Math.Sin(3 * ph) / 3 + Math.Sin(5 * ph) / 5); }

        // a held note whose pitch follows f(t) (t from 0 to 1), with vibrato and a buzzy edge (0 smooth, 1 brassy)
        static void Voice(List<float> buf, int start, double ms, Func<double, double> f, double vibHz, double vibDepth, double vol, double buzz)
        {
            int n = (int)(Rate * ms / 1000), atk = Math.Max(1, Rate * 6 / 1000);
            while (buf.Count < start + n) buf.Add(0);
            double ph = 0;
            for (int i = 0; i < n; i++)
            {
                double t = (double)i / n, sec = (double)i / Rate;
                double fr = f(t) * (1 + vibDepth * Math.Sin(2 * Math.PI * vibHz * sec));
                ph += 2 * Math.PI * fr / Rate;
                double env = (i < atk ? (double)i / atk : 1) * (t > 0.8 ? (1 - t) / 0.2 : 1);
                double v = Math.Sin(ph);
                if (Style == 1 || Style == 10) v = SoftSquare(ph) * 1.2; // 8-bit: a square wave
                else for (int k = 2; k <= 6; k++) v += buzz * Math.Sin(k * ph) / k;
                buf[start + i] += (float)(v * env * vol / (1 + buzz));
            }
        }

        static List<float> Make(string name)
        {
            var b = new List<float>();
            int ms = Rate / 1000;
            // BINGE #8: dedicated cinema sound style — ultra-subtle deep bass clicks + two-hit low boom ("ta-dum" vibe) on open/launch
            if (Style == 14)
            {
                switch (name)
                {
                    case "hover": Tone(b, 0, 26, 170, 125, 0.09, 3, 0, 0); Finish(b); return b;
                    case "click": case "tick": Tone(b, 0, 36, 220, 130, 0.20, 2, 0.05, 0.04); Finish(b); return b;
                    case "back": Tone(b, 0, 110, 210, 110, 0.22, 4, 0.05, 0); Finish(b); return b;
                    case "open":
                        // subtle two-hit cinema boom ("ta-dum")
                        Tone(b, 0, 110, 146.8, 98.0, 0.28, 3, 0.12, 0.05);
                        Tone(b, 115 * ms, 340, 102.0, 98.0, 0.34, 6, 0.15, 0.04);
                        Tone(b, 115 * ms, 320, 146.8, 146.8, 0.18, 10, 0.08, 0);
                        Tone(b, 115 * ms, 280, 220.0, 220.0, 0.10, 14, 0, 0);
                        Finish(b); return b;
                    case "launch":
                        // fuller cinema boom + resonant chord swell
                        Tone(b, 0, 130, 146.8, 92.0, 0.36, 3, 0.15, 0.06);
                        Tone(b, 135 * ms, 520, 98.0, 92.5, 0.42, 8, 0.18, 0.04);
                        Tone(b, 135 * ms, 480, 146.8, 146.8, 0.24, 14, 0.10, 0);
                        Tone(b, 135 * ms, 440, 220.0, 220.0, 0.14, 20, 0.05, 0);
                        Tone(b, 135 * ms, 420, 293.7, 293.7, 0.08, 26, 0, 0);
                        Finish(b); return b;
                }
            }
            switch (name)
            {
                case "hover": Tone(b, 0, 30, 1500, 1650, 0.08, 1, 0.1); break;
                case "click": Tone(b, 0, 40, 1300, 1100, 0.22, 1, 0.3); break;
                case "open": Tone(b, 0, 110, 420, 980, 0.30, 2, 0.35); Tone(b, 55 * ms, 90, 980, 1250, 0.18); break;
                case "back": Tone(b, 0, 110, 900, 430, 0.26, 2, 0.35); break;
                case "favon": Tone(b, 0, 70, 1320, 1320, 0.22, 1, 0.4); Tone(b, 60 * ms, 140, 1760, 1760, 0.22, 1, 0.4); break;
                case "favoff": Tone(b, 0, 110, 760, 520, 0.20, 2, 0.3); break;
                case "tick": Tone(b, 0, 34, 1300, 1050, 0.20, 0.5, 0.2, 0.1); break;
                case "win":
                    {
                        double[] notes = { 523.25, 659.25, 783.99, 1046.5 };
                        for (int i = 0; i < 4; i++) Tone(b, i * 85 * ms, i == 3 ? 420 : 150, notes[i], notes[i], 0.22, 2, 0.4);
                        Tone(b, 255 * ms, 420, 1318.5, 1318.5, 0.10, 4, 0.2);
                        break;
                    }
                case "launch": Tone(b, 0, 380, 180, 900, 0.16, 30, 0.2, 0.55); Tone(b, 120 * ms, 260, 660, 1320, 0.14, 10, 0.3); break;
                case "nope": Tone(b, 0, 90, 220, 180, 0.22, 2, 0.6); Tone(b, 110 * ms, 120, 200, 160, 0.22, 2, 0.6); break;
                case "swoosh": Tone(b, 0, 160, 300, 700, 0.10, 20, 0.1, 0.5); break;
                case "boing": Tone(b, 0, 90, 240, 620, 0.28, 2, 0.5); Tone(b, 80 * ms, 220, 620, 420, 0.18, 2, 0.5); break;
                case "goodbye":
                    {
                        // the box guy's goodbye leap, timed to the animation: a cork pop out of the box,
                        // a slide whistle as he flies at players, then a big cartoon honk and a spring wobble
                        Tone(b, 0, 70, 180, 520, 0.30, 1, 0.6, 0.5);                                         // pop out of the box
                        Voice(b, 160 * ms, 170, t => 260 + 520 * Math.Sin(t * Math.PI), 0, 0, 0.22, 0.4);    // boing
                        Voice(b, 380 * ms, 170, t => 340 + 680 * Math.Sin(t * Math.PI), 0, 0, 0.22, 0.4);    // BOING, higher
                        Voice(b, 850 * ms, 70, t => 420 + 120 * t, 0, 0, 0.18, 0.3);                       // "huh?"...
                        Voice(b, 925 * ms, 90, t => 560 + 260 * t, 0, 0, 0.20, 0.3);                       // ..."HUH?!" (the double-take)
                        Tone(b, 930 * ms, 100, 62, 40, 0.6, 2, 0.2);                                        // heartbeat
                        Voice(b, 1000 * ms, 620, t => 1150 - 600 * t, 16, 0.06, 0.15, 0.7);                 // SHRIEK
                        Voice(b, 1000 * ms, 620, t => 1210 - 640 * t, 13, 0.05, 0.10, 0.7);                 // (a second voice, slightly off: harsher)
                        Tone(b, 1000 * ms, 520, 340, 90, 0.22, 1, 0.5, 0.6);                                // noise burst
                        Tone(b, 1230 * ms, 260, 70, 34, 0.60, 1, 0.3, 0.2);                                 // the thud when he hits the screen
                        Voice(b, 1560 * ms, 300, t => 1800 - 1500 * t, 6, 0.03, 0.20, 0.05);               // fwoooop, back into the screen
                        Tone(b, 1850 * ms, 60, 900, 1400, 0.28, 0.5, 0.3, 0.3);                             // pop
                        break;
                    }
                default:
                    if (name.StartsWith("p")) { double f = 520 + int.Parse(name.Substring(1)) * 45; Tone(b, 0, 55, f, f * 1.06, 0.22, 1, 0.3); }
                    break;
            }
            Finish(b);
            return b;
        }

        // a gentle low-pass (rounds off hiss and the edges of square and sawtooth waves), short fades at both ends,
        // and a soft limit instead of hard clipping where notes overlap
        static void Finish(List<float> b)
        {
            double a = 1 - Math.Exp(-2 * Math.PI * 5000.0 / Rate), y = 0;
            int fade = Rate * 3 / 1000;
            for (int i = 0; i < b.Count; i++)
            {
                y += a * (b[i] - y);
                double v = y;
                if (i < fade) v *= (double)i / fade;
                if (i >= b.Count - fade) v *= (double)(b.Count - 1 - i) / fade;
                b[i] = (float)(Math.Abs(v) < 0.5 ? v : Math.Sign(v) * (0.5 + 0.45 * Math.Tanh((Math.Abs(v) - 0.5) / 0.45)));
            }
        }

        static GCHandle Wave(List<float> samples)
        {
            int n = samples.Count;
            var data = new byte[44 + n * 2];
            Action<int, string> str = (o, v) => { for (int i = 0; i < 4; i++) data[o + i] = (byte)v[i]; };
            // written straight into the buffer (no small array per number: this runs for every sample of every sound)
            Action<int, int> i32 = (o, v) => System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(o), v);
            Action<int, short> i16 = (o, v) => System.Buffers.Binary.BinaryPrimitives.WriteInt16LittleEndian(data.AsSpan(o), v);
            str(0, "RIFF"); i32(4, 36 + n * 2); str(8, "WAVE"); str(12, "fmt "); i32(16, 16); i16(20, 1); i16(22, 1);
            i32(24, Rate); i32(28, Rate * 2); i16(32, 2); i16(34, 16); str(36, "data"); i32(40, n * 2);
            for (int i = 0; i < n; i++)
            {
                float v = Math.Max(-1f, Math.Min(1f, samples[i]));
                i16(44 + i * 2, (short)(v * 32000));
            }
            return GCHandle.Alloc(data, GCHandleType.Pinned); // stays put while Windows plays it
        }

        public static void Play(string name)
        {
            if (!On || broken) return;
            try
            {
                if (name == "hover")
                {
                    double now = clock.Elapsed.TotalMilliseconds;
                    if (now - lastHover < 70) return; // sweeping across tiles should not rattle
                    lastHover = now;
                }
                if (Volume <= 0.01f) return;
                GCHandle h;
                string key = name + "|" + (int)Math.Round(Volume * 20) + "|" + Style; // each volume step and style made once (kept: one may still be playing)
                if (!sounds.TryGetValue(key, out h)) { var buf = Make(name); for (int i = 0; i < buf.Count; i++) buf[i] *= Volume * Volume; h = Wave(buf); sounds[key] = h; }
                // PlaySound opens the sound device on every call, which can hold the caller for several
                // milliseconds; on the drawing thread that was a hitch on every click, so it runs on its own thread
                lock (queueLock) { queued = h.AddrOfPinnedObject(); }
                if (player == null)
                {
                    player = new System.Threading.Thread(() =>
                    {
                        while (true)
                        {
                            wake.WaitOne();
                            IntPtr next; lock (queueLock) { next = queued; queued = IntPtr.Zero; }
                            if (next == IntPtr.Zero) continue;
                            try { PlaySound(next, IntPtr.Zero, SND_ASYNC | SND_MEMORY | SND_NODEFAULT); }
                            catch (Exception ex) { broken = true; Paths.Trace("sound effects off: " + ex.GetType().Name); return; }
                        }
                    }) { IsBackground = true, Name = "sounds", Priority = System.Threading.ThreadPriority.AboveNormal };
                    player.Start();
                }
                wake.Set();
            }
            catch (Exception ex) { broken = true; Paths.Trace("sound effects off: " + ex.GetType().Name); }
        }
        static System.Threading.Thread player; static readonly object queueLock = new object(); static IntPtr queued;
        static readonly System.Threading.AutoResetEvent wake = new System.Threading.AutoResetEvent(false);

        public static void Stop() { try { if (!broken) PlaySound(IntPtr.Zero, IntPtr.Zero, 0); } catch { } }
    }

    // =====================================================================
    // Background music (Windows MCI, plays mp3 and loops)
    // =====================================================================
    class Music
    {
        [DllImport("winmm.dll", CharSet = CharSet.Unicode)]
        static extern int mciSendString(string cmd, StringBuilder ret, int retLen, IntPtr cb);
        const string Alias = "jbpl_bgm";
        const int MaxVol = 550; // MCI volume range is 0 to 1000
        bool ok, playing; int lastVol = -1;
        public float Vol;
        public static float Level = 1; // 0 to 1, from the General settings
        public bool Available { get { return ok; } }

        public Music() : this(Paths.MusicFile) { }
        bool ready; string file;
        // ---- a playlist (v1.3): the tracks in data\music, one after another (shuffled, or in name order), with Next()
        List<string> tracks; int at = -1; bool shuffle; readonly Random rng = new Random(); double nextCheck;
        public bool IsPlaylist { get { return tracks != null; } }
        public int TrackCount { get { return tracks != null ? tracks.Count : 0; } }
        public string Title { get { return file == null ? null : Path.GetFileNameWithoutExtension(file); } }
        public event Action<string> TrackChanged; // a new track started (its title)
        public Music(List<string> files, bool shuffle)
        {
            this.shuffle = shuffle;
            tracks = new List<string>(files);
            if (shuffle) Shuffle(null); else tracks.Sort(StringComparer.OrdinalIgnoreCase);
            ok = tracks.Count > 0; at = 0; file = ok ? tracks[0] : null;
        }
        void Shuffle(string notFirst)
        {
            for (int i = tracks.Count - 1; i > 0; i--) { int j = rng.Next(i + 1); var t = tracks[i]; tracks[i] = tracks[j]; tracks[j] = t; }
            if (notFirst != null && tracks.Count > 1 && tracks[0] == notFirst) { var t = tracks[0]; tracks[0] = tracks[1]; tracks[1] = t; } // never the same track twice in a row
        }
        public void SetShuffle(bool on)
        {
            if (tracks == null || on == shuffle) return;
            shuffle = on; string cur = file;
            if (on) Shuffle(null); else tracks.Sort(StringComparer.OrdinalIgnoreCase);
            at = Math.Max(0, tracks.IndexOf(cur)); // the track playing stays; the order after it changes
        }
        /// <summary>Skips to the next track (a playlist only). Tracks Windows cannot play are passed over.</summary>
        public void Next()
        {
            if (tracks == null || tracks.Count == 0) return;
            bool wasPlaying = playing; float v = Vol;
            bool nested = openingNext; openingNext = true; // Open() must not start another Next() while this one looks for a track that plays
            try
            {
            for (int tries = 0; tries < tracks.Count; tries++)
            {
                at++;
                if (at >= tracks.Count) { at = 0; if (shuffle) Shuffle(file); }
                Send("stop " + Alias); Send("close " + Alias);
                file = tracks[at]; ready = false; playing = false; ok = true;
                Open();
                if (ok) break;
            }
            }
            finally { openingNext = nested; }
            if (!ok) return;
            Vol = v; lastVol = -1; SetVol(Vol * Vol);
            if (wasPlaying) { Cmd("play " + Alias); playing = true; }
            var h = TrackChanged; if (h != null) h(Title);
        }
        // the file is opened by Open(), called a moment after the launcher has opened (opening it takes Windows
        // about 0.1 s, which froze the opening animation). It has to be the window's own thread: the music
        // device did not open from a thread of its own.
        public Music(string file)
        {
            this.file = file;
            try { ok = File.Exists(file); } catch { ok = false; } // no music file: the music button is hidden
        }
        public void Open()
        {
            if (!ok || ready) return;
            try
            {
                Send("close " + Alias);
                ok = Send("open \"" + file + "\" type mpegvideo alias " + Alias) == 0;
                if (ok) { lastVol = -1; SetVol(Vol * Vol); ready = true; }
                else if (tracks != null && tracks.Count > 1 && !openingNext) { openingNext = true; try { Next(); } finally { openingNext = false; } } // a track it cannot play: the next one
            }
            catch { ok = false; }
        }
        bool openingNext;

        static int Send(string cmd) { try { return mciSendString(cmd, null, 0, IntPtr.Zero); } catch { return -1; } }
        static void Cmd(string c) { Send(c); }

        void SetVol(float v)
        {
            int n = (int)(Math.Max(0, Math.Min(1, v)) * MaxVol * Level * Level);
            if (n == lastVol) return;
            lastVol = n;
            Cmd("setaudio " + Alias + " volume to " + n);
        }

        public void Update(float target, float dt, float fadeSeconds)
        {
            if (!ok || !ready) return; // still opening: the fade starts once it is open
            float step = dt / fadeSeconds;
            if (Vol < target) Vol = Math.Min(target, Vol + step); else if (Vol > target) Vol = Math.Max(target, Vol - step);
            if (target > 0 && !playing) { Cmd("play " + Alias + (tracks == null || tracks.Count == 1 ? " repeat" : "")); playing = true; }
            SetVol(Vol * Vol);
            // a playlist: when a track has played to its end, the next one starts (looked at twice a second)
            if (tracks != null && tracks.Count > 1 && playing)
            {
                nextCheck -= dt;
                if (nextCheck <= 0)
                {
                    nextCheck = 0.5;
                    var sb = new StringBuilder(32);
                    try { mciSendString("status " + Alias + " mode", sb, sb.Capacity, IntPtr.Zero); } catch { }
                    if (sb.ToString() == "stopped") Next();
                }
            }
            if (Vol <= 0 && target <= 0 && playing) { Cmd("pause " + Alias); playing = false; }
        }

        public void Close() { if (ok && ready) { Send("stop " + Alias); Send("close " + Alias); } ok = false; ready = false; }
    }
}
