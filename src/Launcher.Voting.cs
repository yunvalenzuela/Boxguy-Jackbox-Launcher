// Voting from phones: the card, the games phones can suggest, and input while it is open.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace JackboxPartyLauncher
{
    partial class Launcher
    {
        // ---- vote from phones: the launcher picks a few games, phones on the same Wi-Fi scan a QR code and vote,
        // the votes fill in live. A tie offers VOTE AGAIN (only the tied games) or PICK FOR US (a quick spin).
        PollServer poll; bool pollOpen; double pollAt;
        int pollPhase;          // 0 voting, 1 result, 2 picking (the spin)
        Item[] pollItems = new Item[0];
        int[] pollCounts = new int[0]; float[] pollBars = new float[0];
        int pollWinner = -1; int[] pollTied = new int[0];
        int pollSeenVer = -1, pollJoined, pollVoted; double pollNewAt = -1e9;
        int pollSel, pollOver = -1; // the highlighted button (keys, controller, mouse)
        Bitmap pollQr; float pollQrScale; Bitmap[] pollThumbs = new Bitmap[0]; float pollThumbScale;
        List<int> pollSpin; int pollSpinStep; double pollNextHop; int pollHop = -1;
        RectangleF PollR { get { return PollR0.IsEmpty ? PollR0 : RMain(PollR0); } }
        RectangleF PollR0;
        float pollHover; bool overPoll;
        const float PollBoxW = 760, PollBoxH = 470; // with room around it, so the launcher still shows behind
        RectangleF PollBox { get { return new RectangleF((W - PollBoxW) / 2f, Math.Max(12, (H - PollBoxH) / 2f), PollBoxW, PollBoxH); } }

        // ---- Show on Discord while in the launcher (v1.3): "Picking a game" with the library size, or "Voting on the
        // next game" while phones vote. A running game replaces it (RememberPlayed) and it comes back when the game closes.
        static readonly DateTime launcherOpenedUtc = DateTime.UtcNow;
        DateTime pollOpenedUtc; int presenceJoined = -1;
        string presenceSig; Timer presenceTimer;
        void LauncherPresence()
        {
            if (prefs == null || !prefs.Discord || !DiscordPresence.Ready || launching || gameOn) return; // a game is on: its own status stays
            try
            {
                string details, state; DateTime since;
                if (pollOpen)
                {
                    details = "Voting on the next game"; since = pollOpenedUtc;
                    state = pollJoined > 0 ? pollJoined + (pollJoined == 1 ? " player voting" : " players voting") + " from their phones" : "Waiting for phones to join";
                }
                else
                {
                    var q = QueueItems(); since = launcherOpenedUtc;
                    if (q.Count > 0)
                    {
                        // a queue means a game night with a plan: friends see what is coming
                        var it = q[0]; string next = it.G != null ? it.G.Name : it.P.Name;
                        details = "Game night"; state = "Next up: " + next + (q.Count > 1 ? " (+" + (q.Count - 1) + " more)" : "");
                    }
                    else { int games = PlayableItems().Count; details = "Picking a game"; state = "Browsing " + games + (games == 1 ? " Jackbox game" : " Jackbox games"); }
                }
                if (state.Length > 120) state = state.Substring(0, 117) + "...";
                string sig = details + "|" + state + "|" + since.Ticks;
                if (sig != presenceSig) { presenceSig = sig; DiscordPresence.Set(details, state, since); }
                // the queue can change at any time: looked at every few seconds, sent only when the words change
                if (presenceTimer == null) { presenceTimer = new Timer { Interval = 4000 }; presenceTimer.Tick += delegate { LauncherPresence(); }; presenceTimer.Start(); }
            }
            catch (Exception ex) { Paths.Log(ex, "discord presence"); }
        }
        void OpenPoll()
        {
            if (pollOpen || closing || launching) return;
            pollOpenedUtc = DateTime.UtcNow; presenceJoined = -1;
            if (settingsOpen) CloseSettings();
            if (oskOpen) CloseOsk(false);
            if (spinning) StopSpin();
            // the list starts empty: only games the players suggest are voted on
            if (!packs.Any(p => p.Installed)) { ShowToast("No installed games to vote on"); Sfx.Play("nope"); return; }
            if (poll == null)
            {
                poll = new PollServer();
                if (!poll.Start()) Paths.Trace("voting page failed: " + poll.Error);
            }
            pollOpen = true; pollAt = clock.Elapsed.TotalMilliseconds; uiFocus = null;
            BeginInvoke(new Action(LauncherPresence)); // Discord: "Voting on the next game"
            hoverTile = -1; infoItem = -1; infoPending = -1; overTool = null; searchFocused = false;
            if (pollQr == null && poll.Url != null) { pollQr = null; pollQrScale = 0; }
            BuildPollCatalog();
            NewPollRound(new List<Item>());
            Sfx.Play("swoosh"); FullFor(400);
        }

        // ---- phone remote (v1.3): the voting page's little server also serves /r while the setting is on
        void ApplyPhoneRemote()
        {
            if (prefs.PhoneRemote && poll == null)
            {
                poll = new PollServer();
                if (!poll.Start()) Paths.Trace("phone remote failed: " + poll.Error);
            }
            if (poll != null) poll.RemoteOn = prefs.PhoneRemote;
            if (poll != null && poll.RemoteOn && remoteTimer == null)
            {
                // the remote's Games and Queue tabs: the catalog (and its pictures, a few at a time) and the queue and music
                remoteTimer = new Timer { Interval = 400 };
                remoteTimer.Tick += delegate { RemoteTick(); };
                remoteTimer.Start();
            }
            settingsDirty = true;
        }
        Timer remoteTimer; object remoteCatPacks; string remoteSig;
        void RemoteTick()
        {
            if (poll == null || !poll.RemoteOn || closing) return;
            try
            {
                if (!pollOpen)
                {
                    if (!ReferenceEquals(remoteCatPacks, packs) || pollCat.Count == 0) { remoteCatPacks = packs; BuildPollCatalog(); }
                    PollMakeThumbs();
                }
                var q = QueueItems();
                string sig = queueVer + "|" + q.Count + "|" + poll.CatVer + "|" + musicOn + "|" + prefs.MusicCut + "|" + (music != null ? music.Title : "") + "|" + launching;
                if (sig == remoteSig) return;
                remoteSig = sig;
                var sb = new System.Text.StringBuilder("{\"cv\":").Append(poll.CatVer).Append(",\"q\":[");
                for (int i = 0; i < q.Count; i++)
                {
                    if (i > 0) sb.Append(',');
                    sb.Append("{\"c\":").Append(PollCatIndex(q[i])).Append(",\"n\":").Append(PollServer.J(q[i].G.Name)).Append(",\"p\":").Append(PollServer.J(ShortPack(q[i].P))).Append('}');
                }
                sb.Append("],\"m\":{\"has\":").Append(HasMusic ? 1 : 0).Append(",\"on\":").Append(musicOn ? 1 : 0).Append(",\"v\":").Append(100 - prefs.MusicCut)
                  .Append(",\"mix\":").Append(music != null && music.IsPlaylist ? 1 : 0).Append(",\"t\":").Append(PollServer.J(music != null && music.IsPlaylist ? music.Title ?? "" : "")).Append("},\"busy\":").Append(launching ? 1 : 0).Append('}');
                lock (poll.Sync) poll.RemoteState = sb.ToString();
            }
            catch (Exception ex) { Paths.Log(ex, "remote state"); }
        }
        // the remote's direct commands (its Games and Queue tabs)
        bool RemoteDirect(string k)
        {
            int c = k.IndexOf(':'); string op = c > 0 ? k.Substring(0, c) : k; int n = 0;
            if (c > 0 && !int.TryParse(k.Substring(c + 1), out n)) return false;
            switch (op)
            {
                case "g": case "a":
                    {
                        if (n < 0 || n >= pollCat.Count) return true;
                        var it = pollCat[n];
                        if (op == "a") { if (QueuePos(it.FavKey) < 0) ToggleQueue(it.P, it.G); else ShowToast(it.G.Name + " is already in the queue"); }
                        else if (!launching && !pollOpen) { CloseOverlaysForRemote(); sel = it.PI; selGame = it.GI; PlayGame(it.G); }
                        break;
                    }
                case "qu": case "qd": case "qx": case "qp":
                    {
                        var q = QueueItems(); if (n < 0 || n >= q.Count) return true;
                        if (op == "qx") { prefs.Queue.Remove(q[n].FavKey); queueVer++; prefs.Save(); ShowToast(q[n].G.Name + " left the queue"); Sfx.Play("favoff"); }
                        else if (op == "qp") { if (!launching && !pollOpen) { CloseOverlaysForRemote(); PlayQueued(q[n]); } }
                        else
                        {
                            int m = op == "qu" ? n - 1 : n + 1; if (m < 0 || m >= q.Count) return true;
                            int a = prefs.Queue.IndexOf(q[n].FavKey), b = prefs.Queue.IndexOf(q[m].FavKey);
                            if (a >= 0 && b >= 0) { var t = prefs.Queue[a]; prefs.Queue[a] = prefs.Queue[b]; prefs.Queue[b] = t; queueVer++; prefs.Save(); Sfx.Play("tick"); }
                        }
                        break;
                    }
                case "qc": if (prefs.Queue != null && prefs.Queue.Count > 0) { prefs.Queue.Clear(); queueVer++; prefs.Save(); nextOpen = false; ShowToast("The queue is empty"); Sfx.Play("click"); } break;
                case "vol": ApplyVolume("g:mus", Math.Max(0, Math.Min(100, n))); SaveSoon(); break;
                case "mn": NextTrack(); break;
                case "mt": if (HasMusic) { musicOn = !musicOn; prefs.MusicOff = !musicOn; prefs.Save(); ShowToast(musicOn ? "Music on" : "Music off"); } break;
                default: return false;
            }
            FullFor(300); Invalidate(); RemoteTick();
            return true;
        }
        // a game started from the phone: whatever is open on the big screen steps aside first
        void CloseOverlaysForRemote()
        {
            queueOpen = false; nextOpen = false; helpOpen = false;
            if (settingsOpen) CloseSettings();
        }
        string RemoteNote() { return poll != null && poll.Url != null && poll.RemoteOn ? poll.Url.Substring(7) + "/r   code " + poll.RemoteCode : poll != null && poll.Error != null ? "not on a network" : null; }
        // a remote button becomes a short controller press (about 3 frames), one at a time
        ushort remoteMask; double remoteUntil, remoteGapUntil;
        bool RemoteVirtual(double now, out ushort buttons)
        {
            buttons = 0;
            if (poll == null || !poll.RemoteOn) return false;
            if (now < remoteUntil) { buttons = remoteMask; return true; }
            if (remoteMask != 0) { remoteMask = 0; remoteGapUntil = now + 40; return true; } // a release between two presses
            if (now < remoteGapUntil) return true;
            string k = poll.RemoteTake(); if (k == null) return false;
            switch (k)
            {
                case "up": remoteMask = Pad.Up; break; case "down": remoteMask = Pad.Down; break; case "left": remoteMask = Pad.Left; break; case "right": remoteMask = Pad.Right; break;
                case "a": remoteMask = Pad.A; break; case "b": remoteMask = Pad.B; break; case "x": remoteMask = Pad.X; break; case "y": remoteMask = Pad.Y; break;
                case "lb": remoteMask = Pad.LB; break; case "rb": remoteMask = Pad.RB; break; case "start": remoteMask = Pad.Start; break; case "sel": remoteMask = Pad.Back; break;
                default: RemoteAction(k); remoteGapUntil = now + 80; FullFor(300); return true; // not a controller button: done here
            }
            remoteUntil = now + 60; buttons = remoteMask; idleCalm = false; FullFor(300);
            return true;
        }

        // remote buttons with no single controller button: Packs, Games, all controls (help), tonight's recap, and search
        // typed on the phone (q: and the words). Each only where it makes sense, like the controller's own.
        void RemoteAction(string k)
        {
            idleCalm = false;
            if (RemoteDirect(k)) return; // the Games and Queue tabs: no controller hints for those
            PadNav();
            bool free = !settingsOpen && !helpOpen && !oskOpen && !pollOpen;
            if (k == "packs" || k == "games") { if (free) { if (Detail) Back(); SetView(k == "games"); } }
            else if (k == "help") { if (!settingsOpen && !oskOpen) ToggleHelp(); }
            else if (k == "recap") { if (free && !Detail) OpenRecap(false); }
            else if (k.StartsWith("q:") && free)
            {
                if (Detail) Back();
                query = k.Substring(2); searchFocused = false; UpdateFilter(); headerChanged = true; Sfx.Play("hover");
            }
            Invalidate();
        }

        void ClosePoll()
        {
            if (!pollOpen) return;
            pollOpen = false; pollSpin = null; pollHop = -1;
            BeginInvoke(new Action(LauncherPresence)); // back to "Picking a game" (or the game that just started)
            if (poll != null) lock (poll.Sync) { poll.Phase = 2; poll.Version++; }
            // the page stays up a while so phones see "Voting is closed"; the next vote reuses it
            Sfx.Play("click"); FullFor(400); Invalidate();
        }

        // a fresh set of choices (or the tied ones again): votes start over
        void NewPollRound(List<Item> picks, List<string> keepBy = null)
        {
            var idx = picks.Select(PollCatIndex).Where(x => x >= 0).ToList();
            foreach (var ci in idx) PollThumbNow(ci); // the starting choices' pictures right away; the rest follow a few per frame
            SetPollChoices(idx, keepBy ?? idx.Select(x => (string)null).ToList());
            pollWinner = -1; pollTied = new int[0]; pollPhase = 0; pollSel = 1; pollSpin = null; pollHop = -1;
            if (poll != null)
                lock (poll.Sync)
                {
                    poll.Choices = new List<int>(idx); poll.SuggestedBy = keepBy != null ? new List<string>(keepBy) : idx.Select(x => (string)null).ToList();
                    poll.Votes.Clear(); poll.Vetoes.Clear(); poll.Winner = -1; poll.Tied = new int[0];
                    poll.Phase = 0; poll.Round++; poll.Version++;
                }
            pollSeenVer = -1;
            FullFor(300);
        }

        // ---- every game a phone can browse and suggest: installed, not hidden, family mode respected (fit or not)
        List<Item> pollCat = new List<Item>(); int pollThumbNext, pollPackNext;
        int[] pollChoiceCat = new int[0]; bool[] pollSuggested = new bool[0];
        bool[] pollVetoed = new bool[0]; List<KeyValuePair<string, string>> pollPeople = new List<KeyValuePair<string, string>>();
        int pollPeopleSet = -1; string pollRemoveAsk; // the player count last set from the phones; a name clicked once (a second click removes it)
        readonly List<KeyValuePair<RectangleF, string>> pollNameR = new List<KeyValuePair<RectangleF, string>>();
        bool PollVetoed(int k) { return k >= 0 && k < pollVetoed.Length && pollVetoed[k]; }
        void BuildPollCatalog()
        {
            pollCat = new List<Item>();
            var packNames = new List<string>(); var packOf = new Dictionary<Pack, int>();
            for (int pi = 0; pi < packs.Length; pi++)
            {
                var p = packs[pi];
                if (!p.Installed || (prefs.FamilyFriendly && IsNaughty(p))) continue;
                for (int gi = 0; gi < p.Games.Length; gi++)
                {
                    var gm = p.Games[gi]; if (RowHidden(p, gm)) continue;
                    if (!packOf.ContainsKey(p)) { packOf[p] = packNames.Count; packNames.Add(ShortPack(p)); }
                    pollCat.Add(new Item { P = p, G = gm, PI = pi, GI = gi, Key = "g:" + FavKey(p, gm), FavKey = FavKey(p, gm) });
                }
            }
            var cat = pollCat.Select(it => new PollServer.CatGame { Name = it.G.Name, Pack = packOf[it.P], Line = PollDetails(it, false), Desc = it.G.Desc ?? "", Players = it.G.PlayersText(), Minutes = it.G.Minutes, Tags = it.G.Tags ?? new string[0], Fits = Fits(it.G) }).ToList();
            pollThumbNext = 0; pollPackNext = 0; pollPackItems = packOf.OrderBy(kv => kv.Value).Select(kv => kv.Key).ToArray();
            if (poll == null) return;
            lock (poll.Sync)
            {
                poll.Cat = cat; poll.CatPacks = packNames.ToArray(); poll.CatVer++;
                poll.CatJson = PollServer.MakeCatJson(cat, poll.CatPacks, poll.CatVer);
                poll.GameThumbs = new byte[cat.Count][]; poll.PackThumbs = new byte[packNames.Count][];
                poll.MaxChoices = 16;
            }
        }
        Pack[] pollPackItems = new Pack[0];
        int PollCatIndex(Item it) { for (int i = 0; i < pollCat.Count; i++) if (pollCat[i].P == it.P && pollCat[i].GI == it.GI) return i; return -1; }
        void PollThumbNow(int ci)
        {
            if (poll == null || ci < 0 || ci >= pollCat.Count) return;
            bool have; lock (poll.Sync) have = ci < poll.GameThumbs.Length && poll.GameThumbs[ci] != null;
            if (have) return;
            var pic = PollPicture(pollCat[ci].P, pollCat[ci].G);
            lock (poll.Sync) if (ci < poll.GameThumbs.Length) poll.GameThumbs[ci] = pic;
        }
        // phones' pictures, a few per frame while the vote is open (about 4 ms of work at most), games first, then pack covers
        void PollMakeThumbs()
        {
            if (poll == null || poll.Url == null) return;
            var sw = Stopwatch.StartNew();
            while (sw.ElapsedMilliseconds < 4 && pollThumbNext < pollCat.Count) PollThumbNow(pollThumbNext++);
            while (sw.ElapsedMilliseconds < 4 && pollThumbNext >= pollCat.Count && pollPackNext < pollPackItems.Length)
            {
                int k = pollPackNext++; byte[] pic = null;
                try { var cov = CoverSmall(pollPackItems[k]); if (cov != null) pic = PollJpeg(cov); } catch { }
                lock (poll.Sync) if (k < poll.PackThumbs.Length) poll.PackThumbs[k] = pic;
            }
        }
        // the launcher's own lists follow the server's choices (a phone may have added or swapped one)
        void SetPollChoices(List<int> cats, List<string> by)
        {
            var oldCat = pollChoiceCat; var oldBars = pollBars;
            pollChoiceCat = cats.ToArray();
            pollSuggested = by.Select(x => x != null).ToArray();
            pollItems = pollChoiceCat.Select(ci => pollCat[ci]).ToArray();
            pollCounts = new int[pollItems.Length]; pollBars = new float[pollItems.Length];
            for (int i = 0; i < pollChoiceCat.Length; i++) { int was = Array.IndexOf(oldCat, pollChoiceCat[i]); if (was >= 0 && was < oldBars.Length) pollBars[i] = oldBars[was]; } // bars keep their place
            foreach (var b in pollThumbs) if (b != null) b.Dispose();
            pollThumbs = new Bitmap[pollItems.Length]; pollThumbScale = 0;
            if (pollSel >= PollButtons().Length) pollSel = 0;
        }

        // "Party Pack 7  •  3-8 players  •  15 min  •  Drawing" (whatever is known)
        static string PollDetails(Item it, bool withPack)
        {
            var parts = new List<string>();
            if (withPack) parts.Add(ShortPack(it.P));
            var pl = it.G.PlayersText(); if (pl.Length > 0) parts.Add(pl);
            var du = Game.Duration(it.G.Minutes); if (du.Length > 0) parts.Add(du);
            if (!string.IsNullOrEmpty(it.G.Genre)) parts.Add(it.G.Genre);
            return string.Join("  \u2022  ", parts);
        }
        static string ShortPack(Pack p) { if (!string.IsNullOrEmpty(p.Short)) return p.Short; var n = p.Name ?? ""; return n.StartsWith("The Jackbox ") ? n.Substring(12) : n; } // the same short name the launcher shows ("Party Pack 1")

        // up to n installed games that fit the player count, are not hidden and pass family mode;
        // popular ones come up more often, and no two from the same pack when there are enough packs
        List<Item> PollChoices(int n, Item[] keepOut)
        {
            var pool = new List<KeyValuePair<Item, double>>();
            for (int pi = 0; pi < packs.Length; pi++)
            {
                var p = packs[pi];
                if (!p.Installed || (prefs.FamilyFriendly && IsNaughty(p))) continue;
                for (int gi = 0; gi < p.Games.Length; gi++)
                {
                    var gm = p.Games[gi];
                    if (!Fits(gm) || RowHidden(p, gm)) continue;
                    if (keepOut != null && keepOut.Any(k => k.P == p && k.GI == gi)) continue;
                    pool.Add(new KeyValuePair<Item, double>(new Item { P = p, G = gm, PI = pi, GI = gi, Key = "g:" + FavKey(p, gm), FavKey = FavKey(p, gm) }, 0));
                }
            }
            {
                var aff = TagAffinity();
                double maxPop = Math.Max(1, pool.Count > 0 ? pool.Max(x => PopScore(x.Key)) : 1);
                pool = pool.Select(x => new KeyValuePair<Item, double>(x.Key, 1 + 2 * Math.Max(0, PopScore(x.Key)) / maxPop + 1.5 * GameAffinity(aff, x.Key.G))).ToList();
            }
            var res = new List<Item>();
            for (int pass = 0; pass < 2 && res.Count < n; pass++)
            {
                var left = pool.Where(x => !res.Contains(x.Key) && (pass == 1 || !res.Any(r => r.P == x.Key.P))).ToList();
                while (res.Count < n && left.Count > 0)
                {
                    double sum = left.Sum(x => x.Value), r = rng.NextDouble() * sum; int k = 0;
                    for (; k < left.Count - 1; k++) { r -= left[k].Value; if (r <= 0) break; }
                    var it = left[k].Key; res.Add(it);
                    left = left.Where(x => x.Key != it && (pass == 1 || x.Key.P != it.P)).ToList();
                }
            }
            return res;
        }

        // the picture sent to phones: the game's art (or its pack cover), cropped to the tile shape, as a JPEG
        // a phone picture: the game's art (or its pack cover), cropped to the tile shape, as a small JPEG
        byte[] PollPicture(Pack p, Game gm)
        {
            try
            {
                Image art = null; string path;
                if (gameArt.TryGetValue(gm.Norm, out path)) art = LoadArtSource(path);
                var src = art ?? CoverSmall(p);
                return src == null ? null : PollJpeg(src);
            }
            catch { return null; }
        }
        static ImageCodecInfo jpegEnc; static bool jpegLooked;
        static byte[] PollJpeg(Image src)
        {
            using (var bmp = new Bitmap(368, 172, PixelFormat.Format24bppRgb)) // sharp on a phone row, small over Wi-Fi
            {
                using (var g = Graphics.FromImage(bmp)) DrawCover(g, src, new Rectangle(0, 0, bmp.Width, bmp.Height));
                using (var ms = new MemoryStream())
                {
                    if (!jpegLooked) { jpegLooked = true; jpegEnc = ImageCodecInfo.GetImageEncoders().FirstOrDefault(c => c.MimeType == "image/jpeg"); }
                    if (jpegEnc == null) { bmp.Save(ms, ImageFormat.Png); return ms.ToArray(); }
                    using (var ep = new EncoderParameters(1)) { ep.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, 80L); bmp.Save(ms, jpegEnc, ep); }
                    return ms.ToArray();
                }
            }
        }
        static void DrawCover(Graphics g, Image src, Rectangle dst)
        {
            g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            float sa = (float)src.Width / src.Height, da = (float)dst.Width / dst.Height;
            var sr = sa > da ? new RectangleF((src.Width - src.Height * da) / 2, 0, src.Height * da, src.Height) : new RectangleF(0, (src.Height - src.Width / da) / 2, src.Width, src.Width / da);
            using (var ia = new ImageAttributes()) { ia.SetWrapMode(WrapMode.TileFlipXY); g.DrawImage(src, dst, sr.X, sr.Y, sr.Width, sr.Height, GraphicsUnit.Pixel, ia); }
        }

        // the buttons along the bottom, for what is happening now
        string[] PollButtons()
        {
            if (pollPhase == 2) return new string[0];
            if (pollPhase == 0) return new[] { "PICK FOR US", "END VOTING", "CLOSE" };
            if (pollWinner >= 0) return new[] { "VOTE AGAIN", "PLAY IT", "CLOSE" };
            return new[] { "VOTE AGAIN", "PICK FOR US", "CLOSE" };
        }
        RectangleF PollBtnR(int i)
        {
            var labels = PollButtons(); var box = PollBox;
            float[] ws = labels.Select(l => Draw.W(null, fBadge, l) + 48).ToArray();
            float gap = 12, total = ws.Sum() + gap * (ws.Length - 1), x = box.X + (box.Width - total) / 2;
            for (int k = 0; k < i; k++) x += ws[k] + gap;
            return new RectangleF(x, box.Bottom - 62, ws[i], 40);
        }

        void PollPress(int i)
        {
            var labels = PollButtons(); if (i < 0 || i >= labels.Length) return;
            switch (labels[i])
            {
                case "CLOSE": ClosePoll(); return;
                case "END VOTING": if (pollVoted == 0) { ShowToast("No votes yet: wait for phones, or PICK FOR US"); Sfx.Play("nope"); return; } EndPoll(); return;
                case "VOTE AGAIN":
                    {
                        // a tie: only the tied games go again; after a result: the same choices start over
                        var keep = pollWinner < 0 && pollTied.Length >= 2 ? pollTied.ToList() : Enumerable.Range(0, pollItems.Length).ToList();
                        List<string> by; lock (poll.Sync) by = keep.Select(k => k < poll.SuggestedBy.Count ? poll.SuggestedBy[k] : null).ToList();
                        NewPollRound(keep.Select(k => pollItems[k]).ToList(), by); Sfx.Play("swoosh"); return;
                    }
                case "PICK FOR US":
                    if (pollPhase == 0)
                    {
                        // skip the vote: a spin between the games on the list (all of them were suggested by players)
                        PollRead();
                        if (pollItems.Length == 0) { ShowToast("No games suggested yet"); Sfx.Play("nope"); return; }
                        pollTied = Enumerable.Range(0, pollItems.Length).Where(k => !PollVetoed(k)).ToArray();
                        if (pollTied.Length == 0) { ShowToast("Every game on the list was vetoed"); Sfx.Play("nope"); return; }
                        if (pollTied.Length == 1) { pollPhase = 1; pollWinner = pollTied[0]; pollTied = new int[0]; Landed(); pollSel = 1; if (poll != null) lock (poll.Sync) { poll.Phase = 1; poll.Winner = pollWinner; poll.Tied = new int[0]; poll.Version++; } FullFor(400); return; }
                        if (poll != null) lock (poll.Sync) { poll.Phase = 1; poll.Winner = -1; poll.Tied = pollTied; poll.Version++; }
                    }
                    StartPollSpin(); return;
                case "PLAY IT": PlayPollWinner(); return;
            }
        }

        void EndPoll()
        {
            PollRead();
            var ok = Enumerable.Range(0, pollCounts.Length).Where(k => !PollVetoed(k)).ToArray(); // a vetoed game cannot win
            int max = ok.Length == 0 ? 0 : ok.Max(k => pollCounts[k]);
            if (max == 0) { ShowToast("No votes yet"); Sfx.Play("nope"); return; }
            var top = ok.Where(k => pollCounts[k] == max).ToArray();
            pollPhase = 1;
            if (top.Length == 1) { pollWinner = top[0]; pollTied = new int[0]; Landed(); }
            else { pollWinner = -1; pollTied = top; Sfx.Play("boing"); }
            pollSel = 1;
            if (poll != null) lock (poll.Sync) { poll.Phase = 1; poll.Winner = pollWinner; poll.Tied = pollTied; poll.Version++; }
            FullFor(400);
        }

        // like Surprise me, between the tied games only: quick hops first, then slower, then the winner
        void StartPollSpin()
        {
            if (pollTied.Length < 2) return;
            int win = pollTied[rng.Next(pollTied.Length)];
            pollSpin = new List<int>(); int prev = -1, hops = 12 + rng.Next(4);
            for (int k = 0; k < hops; k++) { int c = pollTied[rng.Next(pollTied.Length)]; while (c == prev) c = pollTied[rng.Next(pollTied.Length)]; pollSpin.Add(c); prev = c; }
            if (pollSpin[pollSpin.Count - 1] == win) pollSpin.RemoveAt(pollSpin.Count - 1);
            pollSpin.Add(win);
            pollSpinStep = 0; pollPhase = 2; pollNextHop = clock.Elapsed.TotalMilliseconds; pollOver = -1;
            FullFor(300);
        }

        void Landed()
        {
            Sfx.Play("win"); guyJump = 0f;
            if (pollWinner >= 0) { var r = PollRowR(pollWinner); Confetti(r.X + r.Width / 2, r.Y + r.Height / 2, 70, 2.2f); }
        }

        void PlayPollWinner()
        {
            if (pollWinner < 0 || pollWinner >= pollItems.Length) return;
            var it = pollItems[pollWinner];
            ClosePoll();
            if (it.PI < 0 || it.PI >= packs.Length || packs[it.PI] != it.P) return; // the library changed meanwhile
            sel = it.PI; selGame = it.GI;
            PlayGame(it.P.Games[it.GI]);
        }

        // the votes as the phones have them now
        void PollRead()
        {
            if (poll == null) return;
            lock (poll.Sync)
            {
                pollSeenVer = poll.Version;
                if (!poll.Choices.SequenceEqual(pollChoiceCat) || poll.SuggestedBy.Count(x => x != null) != pollSuggested.Count(x => x))
                {
                    int before = pollChoiceCat.Length;
                    SetPollChoices(poll.Choices, poll.SuggestedBy);
                    if (pollPhase == 0) { Sfx.Play(poll.Choices.Count > before ? "favon" : "tick"); pollNewAt = clock.Elapsed.TotalMilliseconds; }
                }
                for (int k = 0; k < pollCounts.Length; k++) pollCounts[k] = 0;
                foreach (var v in poll.Votes.Values) if (v >= 0 && v < pollCounts.Length) pollCounts[v]++;
                pollVetoed = Enumerable.Range(0, pollCounts.Length).Select(k => poll.Vetoed(k)).ToArray();
                pollPeople = poll.Active();
                pollJoined = Math.Max(pollPeople.Count, 0); pollVoted = poll.Votes.Count;
                if (pollJoined != presenceJoined) { presenceJoined = pollJoined; if (pollOpen) LauncherPresence(); } // Discord: how many players are voting
            }
            // the room's player count follows the phones with a name (only upward from what was set, so a phone
            // dropping off Wi-Fi for a moment does not change the filters back and forth)
            if (pollJoined > 0 && pollJoined != pollPeopleSet && pollJoined > players)
            {
                pollPeopleSet = pollJoined; SetPlayers(pollJoined);
                ShowToast(pollJoined + (pollJoined == 1 ? " player" : " players") + " from the phones");
            }
        }

        // every frame while open: new votes, the bars, the spin
        void PollTick(double now, float dt)
        {
            if (!pollOpen) return;
            PollMakeThumbs();
            if (poll != null && poll.Version != pollSeenVer) { int before = pollVoted; PollRead(); if (pollVoted > before && pollPhase == 0) Sfx.Play("tick"); FullFor(300); }
            int total = Math.Max(1, pollCounts.Sum());
            for (int k = 0; k < pollBars.Length; k++)
            {
                float target = pollCounts[k] / (float)total;
                if (Math.Abs(pollBars[k] - target) > 0.002f) { pollBars[k] += (target - pollBars[k]) * Math.Min(1f, dt * 9f); FullFor(60); }
                else pollBars[k] = target;
            }
            if (pollPhase == 2 && pollSpin != null && now >= pollNextHop)
            {
                if (pollSpinStep < pollSpin.Count)
                {
                    pollHop = pollSpin[pollSpinStep++];
                    float f = (float)pollSpinStep / pollSpin.Count;
                    pollNextHop = now + 55 + 300 * f * f * f;
                    if (pollSpinStep < pollSpin.Count) Sfx.Play("tick");
                    else { pollWinner = pollHop; Landed(); pollNextHop = now + 500; }
                }
                else
                {
                    pollPhase = 1; pollSpin = null; pollHop = -1; pollTied = new int[0]; pollSel = 1;
                    if (poll != null) lock (poll.Sync) { poll.Winner = pollWinner; poll.Tied = new int[0]; poll.Version++; }
                }
                FullFor(200);
            }
            if (now - pollAt < 400) FullFor(100);
        }

        RectangleF PollRowR(int k)
        {
            // up to 4 choices: big rows; up to 8: compact rows; up to 16: two columns of compact rows
            const float listH = 290;
            var box = PollBox; float x0 = box.X + 280, w = box.Right - 32 - x0;
            int n = Math.Max(1, pollItems.Length), cols = n > 8 ? 2 : 1, per = (n + cols - 1) / cols;
            float gap = n > 4 ? 6 : 10, rh = n <= 4 ? Math.Min(70, (listH - gap * (n - 1)) / n) : (listH - gap * (per - 1)) / per;
            float cw = cols == 1 ? w : (w - 10) / 2;
            float top = box.Y + 100 + (listH - (rh * per + gap * (per - 1))) / 2;
            int col = k / per, row = k % per;
            return new RectangleF(x0 + col * (cw + 10), top + row * (rh + gap), cw, rh);
        }

        void DrawPollButton(Gfx g, float a)
        {
            var r = Draw.Grow(PollR, 1 + 0.08f * pollHover);
            using (var b = new SolidBrush(C.A(C.Yellow, (0.08f + 0.14f * pollHover + (pollOpen ? 0.2f : 0)) * a))) using (var dp = Draw.Disc(r)) g.FillPath(b, dp);
            using (var pen = new Pen(C.A(C.Yellow, (0.45f + 0.5f * pollHover) * a), 1.5f)) using (var dp = Draw.Disc(r)) g.DrawPath(pen, dp);
            float cx = r.X + r.Width / 2, cy = r.Y + r.Height / 2;
            var ink = C.A(C.Yellow, a);
            // a phone with a check mark on its screen
            var ph = new RectangleF(cx - 6.5f, cy - 10, 13, 20);
            using (var p = Draw.RR(ph, 3)) using (var pen = new Pen(ink, 1.8f)) g.DrawPath(pen, p);
            using (var b = new SolidBrush(ink)) g.FillRectangle(b, cx - 2, cy + 6.2f, 4, 1.6f);
            using (var pen = new Pen(ink, 2f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                g.DrawLines(pen, new[] { new PointF(cx - 3.2f, cy - 1.5f), new PointF(cx - 0.8f, cy + 1f), new PointF(cx + 3.4f, cy - 4f) });
        }

        void DrawPoll(Gfx g)
        {
            if (!pollOpen) return;
            float a = Draw.EaseOut(Draw.Clamp01((float)(clock.Elapsed.TotalMilliseconds - pollAt) / CardInMs));
            DrawDim(g, a);
            var box = PollBox; box.Y += (1 - a) * CardSlide; float dy = (1 - a) * CardSlide;
            using (var path = Draw.RR(box, 22))
            {
                using (var b = CardBrush(path, a)) g.FillPath(b, path);
                using (var pen = new Pen(C.A(C.Yellow, a), 2.5f)) g.DrawPath(pen, path);
            }
            string title, sub;
            if (pollPhase == 0)
            {
                title = "VOTE FOR THE NEXT GAME";
                int ideas = pollSuggested.Count(x => x);
                sub = clock.Elapsed.TotalMilliseconds - pollNewAt < 2500 ? "A new suggestion just came in!" : pollItems.Length == 0 ? "Scan the code and suggest games from your phone, then everyone votes" : pollVoted == 0 ? "Scan the code to vote, or suggest any game from your phone" : ideas > 0 ? ideas + (ideas == 1 ? " game suggested by a player. " : " games suggested by players. ") + "Votes can change until you end voting" : "Votes can change, and anyone can still suggest a game";
                if (clock.Elapsed.TotalMilliseconds - pollNewAt < 2600) FullFor(200);
            }
            else if (pollPhase == 2) { title = "PICKING FOR YOU..."; sub = pollTied.Length == pollItems.Length ? "Between all the games" : "Between your picks"; }
            else if (pollWinner >= 0) { title = "UP NEXT"; sub = pollItems[pollWinner].G.Name; }
            else { title = "IT IS A TIE!"; sub = "Vote again between the tied games, or let the launcher pick"; }
            Draw.Center(g, fDetailTitle, title, C.A(Color.White, a), new RectangleF(box.X, box.Y + 18, box.Width, 40));
            Draw.CenterFit(g, fSmall, sub, box.Width - 80, C.A(pollPhase == 1 && pollWinner >= 0 ? C.Yellow : C.Soft, a), new RectangleF(box.X, box.Y + 58, box.Width, 24));

            // left: the QR code and the address
            var sq = new RectangleF(box.X + 32, box.Y + 100, 216, 216);
            if (poll != null && poll.Url != null)
            {
                using (var p = Draw.RR(sq, 14)) using (var b = new SolidBrush(C.A(Color.White, a))) g.FillPath(b, p);
                if (pollQr == null || Math.Abs(pollQrScale - scale) > 0.001f) BuildPollQr(sq.Width - 16);
                if (pollQr != null) Draw.ImageAt(g, pollQr, (float)Math.Round(sq.X + (sq.Width - pollQr.Width / scale) / 2), (float)Math.Round(sq.Y + (sq.Height - pollQr.Height / scale) / 2), a);
                string addr = poll.Url.Substring(7);
                Draw.CenterFit(g, fChip, addr, sq.Width, C.A(Color.White, a), new RectangleF(sq.X, sq.Bottom + 10, sq.Width, 26));
                Draw.Center(g, fCaption2, "Phones must be on the same Wi-Fi", C.A(C.Muted, a), new RectangleF(sq.X, sq.Bottom + 38, sq.Width, 18));
                pollNameR.Clear();
                if (pollPeople.Count == 0) Draw.Center(g, fCaption2, "No phones yet", C.A(C.Muted, a), new RectangleF(sq.X, sq.Bottom + 58, sq.Width, 18));
                else
                {
                    // the players by name, like a Jackbox lobby: up to two rows of chips. Click one, then again, to remove that phone.
                    float cx = 0, cy = sq.Bottom + 58, chH = fCaption2.LineH + 6, gap = 5; int row = 0, shown = 0;
                    var rowsX = new List<List<KeyValuePair<RectangleF, int>>> { new List<KeyValuePair<RectangleF, int>>() };
                    for (int i = 0; i < pollPeople.Count; i++)
                    {
                        string nm = pollRemoveAsk == pollPeople[i].Key ? "Remove?" : pollPeople[i].Value.ToUpperInvariant();
                        float w = Draw.W(g, fCaption2, nm) + 14;
                        if (cx > 0 && cx + w > sq.Width) { row++; cx = 0; if (row > 1) break; rowsX.Add(new List<KeyValuePair<RectangleF, int>>()); }
                        rowsX[row].Add(new KeyValuePair<RectangleF, int>(new RectangleF(cx, cy + row * (chH + 4), w, chH), i)); cx += w + gap; shown++;
                    }
                    foreach (var rw in rowsX)
                    {
                        if (rw.Count == 0) continue;
                        float tot = rw[rw.Count - 1].Key.Right, off = sq.X + (sq.Width - tot) / 2;
                        foreach (var kv in rw)
                        {
                            var r = kv.Key; r.X += off; bool ask = pollRemoveAsk == pollPeople[kv.Value].Key;
                            bool voted; lock (poll.Sync) voted = poll.Votes.ContainsKey(pollPeople[kv.Value].Key);
                            using (var p = Draw.RR(r, r.Height / 2)) using (var b = new SolidBrush(C.A(ask ? C.Pink : voted ? C.Teal : C.T(Color.FromArgb(62, 50, 100)), a))) g.FillPath(b, p);
                            string nm = ask ? "Remove?" : pollPeople[kv.Value].Value.ToUpperInvariant();
                            Draw.Center(g, fCaption2, nm, C.A(voted && !ask ? C.Ink : Color.White, a), r);
                            pollNameR.Add(new KeyValuePair<RectangleF, string>(r, pollPeople[kv.Value].Key));
                        }
                    }
                    if (shown < pollPeople.Count) Draw.Center(g, fCaption2, "+" + (pollPeople.Count - shown) + " more", C.A(C.Muted, a), new RectangleF(sq.X, cy + 2 * (chH + 4), sq.Width, 16));
                }
            }
            else
            {
                using (var p = Draw.RR(sq, 14)) using (var b = new SolidBrush(C.A(C.T(Color.FromArgb(48, 38, 84)), a))) g.FillPath(b, p);
                Draw.Center(g, fChip, "Phones cannot join", C.A(Color.White, a), new RectangleF(sq.X, sq.Y + 80, sq.Width, 26));
                var lines = WrapTwo(g, fCaption2, poll != null && poll.Error != null ? poll.Error : "The voting page did not start.", sq.Width - 30);
                for (int i = 0; i < lines.Count; i++) Draw.Center(g, fCaption2, lines[i], C.A(C.Soft, a), new RectangleF(sq.X, sq.Y + 112 + i * 18, sq.Width, 18));
                Draw.Center(g, fCaption2, "Games are suggested from phones", C.A(C.Muted, a), new RectangleF(sq.X, sq.Bottom + 12, sq.Width, 18));
            }

            // right: the choices with live bars (none until a player suggests one)
            if (pollItems.Length == 0 && pollPhase == 0)
            {
                var er = new RectangleF(sq.Right + 32, sq.Y, box.Right - 32 - sq.Right - 32, sq.Height + 76);
                using (var p = Draw.RR(er, 16)) using (var pen = new Pen(C.A(C.T(Color.FromArgb(90, 80, 130)), a), 2f) { DashStyle = DashStyle.Dash }) g.DrawPath(pen, p);
                Draw.Center(g, fChip, "Waiting for suggestions", C.A(Color.White, a), new RectangleF(er.X, er.Y + er.Height / 2 - 30, er.Width, 26));
                Draw.Center(g, fCaption2, "Each player can suggest a game from their phone.", C.A(C.Soft, a), new RectangleF(er.X, er.Y + er.Height / 2 + 2, er.Width, 18));
                Draw.Center(g, fCaption2, "Then everyone votes on the list, for any game on it.", C.A(C.Soft, a), new RectangleF(er.X, er.Y + er.Height / 2 + 22, er.Width, 18));
            }
            if (pollThumbs.Length != pollItems.Length || Math.Abs(pollThumbScale - scale) > 0.001f) { foreach (var t in pollThumbs) if (t != null) t.Dispose(); pollThumbs = new Bitmap[pollItems.Length]; pollThumbScale = scale; }
            for (int k = 0; k < pollItems.Length; k++)
            {
                var r = PollRowR(k); r.Y += dy;
                bool win = pollPhase == 1 && pollWinner == k, hop = pollPhase == 2 && pollHop == k, tied = pollPhase == 1 && pollWinner < 0 && pollTied.Contains(k);
                bool vet = PollVetoed(k) && pollPhase == 0;
                bool dim = vet || (pollPhase == 1 && !win && !tied) || (pollPhase == 2 && !pollTied.Contains(k) && !hop);
                float ra = a * (dim ? 0.4f : 1f);
                using (var p = Draw.RR(r, 14))
                {
                    using (var b = new SolidBrush(C.A(win || hop ? C.T(Color.FromArgb(72, 52, 110)) : C.T(Color.FromArgb(48, 36, 80)), ra))) g.FillPath(b, p);
                    if (win || hop || tied) using (var pen = new Pen(C.A(C.Yellow, a * (tied ? 0.7f : 1f)), win || hop ? 2.5f : 1.5f)) g.DrawPath(pen, p);
                }
                bool compact = pollItems.Length > 4, twoCol = pollItems.Length > 8;
                bool idea = k < pollSuggested.Length && pollSuggested[k];
                if (idea) using (var b = new SolidBrush(C.A(C.Teal, ra))) g.FillRectangle(b, r.X + 1, r.Y + 8, 3.5f, r.Height - 16); // a player's idea: teal edge
                float pad = compact ? 4 : 6, th = r.Height - pad * 2, tw = th * 460f / 215f;
                var tr = new RectangleF(r.X + pad + 2, r.Y + pad, tw, th);
                if (pollThumbs[k] == null) pollThumbs[k] = BuildPollThumb(pollItems[k], tw, th);
                if (pollThumbs[k] != null) Draw.ImageAt(g, pollThumbs[k], (float)Math.Round(tr.X * scale) / scale, (float)Math.Round(tr.Y * scale) / scale, ra);
                float tx = tr.Right + (compact ? 10 : 14), right = r.Right - (compact ? 10 : 16);
                string num = vet ? "VETOED" : pollCounts[k].ToString();
                var nf = vet ? fBadge : fChip;
                float nw = Math.Max(compact ? 18 : 26, Draw.W(g, nf, num));
                Draw.Txt(g, nf, num, C.A(vet ? C.Pink : pollCounts[k] > 0 ? C.Yellow : C.Muted, vet ? a : ra), right - Draw.W(g, nf, num), r.Y + (r.Height - nf.LineH) / 2);
                float textW = right - nw - (compact ? 8 : 12) - tx;
                if (compact)
                {
                    // one line: the name (and its pack when there is room), a thin vote bar under it
                    float ny = r.Y + (r.Height - fChip.LineH - 8) / 2;
                    string nm = pollItems[k].G.Name;
                    Draw.Fit(g, fChip, nm, C.A(Color.White, ra), tx, ny, textW);
                    float used = Math.Min(Draw.W(g, fChip, nm), textW);
                    if (!twoCol && used + 30 < textW) Draw.Fit(g, fCaption2, ShortPack(pollItems[k].P), C.A(C.Muted, ra), tx + used + 10, ny + (fChip.LineH - fCaption2.LineH) / 2 + 1, textW - used - 10);
                    var cb = new RectangleF(tx, ny + fChip.LineH + 4, textW, 3);
                    using (var b = new SolidBrush(C.A(C.T(Color.FromArgb(30, 255, 255, 255)), ra))) g.FillRectangle(b, cb);
                    if (pollBars[k] > 0.004f) using (var b = new SolidBrush(C.A(C.Yellow, ra))) g.FillRectangle(b, cb.X, cb.Y, cb.Width * pollBars[k], cb.Height);
                    continue;
                }
                // name, then pack, players, length and category, then the vote bar: stacked by the fonts' own heights
                float blockH = fChip.LineH + fCaption2.LineH + 9, ty = r.Y + (r.Height - blockH) / 2;
                Draw.Fit(g, fChip, pollItems[k].G.Name, C.A(Color.White, ra), tx, ty, textW);
                Draw.Fit(g, fCaption2, PollDetails(pollItems[k], true), C.A(C.Muted, ra), tx, ty + fChip.LineH, textW);
                var bar = new RectangleF(tx, ty + fChip.LineH + fCaption2.LineH + 4, textW, 5);
                using (var b = new SolidBrush(C.A(C.T(Color.FromArgb(30, 255, 255, 255)), ra))) g.FillRectangle(b, bar);
                if (pollBars[k] > 0.004f) using (var b = new SolidBrush(C.A(C.Yellow, ra))) g.FillRectangle(b, bar.X, bar.Y, bar.Width * pollBars[k], bar.Height);
            }

            // bottom: the buttons
            var labels = PollButtons();
            for (int i = 0; i < labels.Length; i++)
            {
                var r = PollBtnR(i); r.Y += dy;
                bool off = (labels[i] == "END VOTING" && pollVoted == 0) || (labels[i] == "PICK FOR US" && pollPhase == 0 && pollItems.Length == 0); // nothing to end yet: never lit, even when it is the one picked
                bool on = i == pollSel && !off, hov = i == pollOver && !off;
                if (off && i == pollSel && padNav) using (var p = Draw.Hug(r, r.Height / 2, 1.5f)) using (var pen = new Pen(C.A(C.Muted, a), 1.5f)) g.DrawPath(pen, p);
                var fill = on ? C.Yellow : hov ? C.T(Color.FromArgb(82, 72, 120)) : C.T(Color.FromArgb(56, 48, 86));
                using (var p = Draw.RR(r, r.Height / 2)) using (var b = new SolidBrush(C.A(fill, a * (off ? 0.55f : 1f)))) g.FillPath(b, p);
                Draw.Center(g, fBadge, labels[i], C.A(on ? C.Ink : off ? C.Muted : Color.White, a), r);
            }
            if (padNav && labels.Length > 0)
            {
                // which controller buttons do what, under the buttons
                string hint = pollPhase == 0 ? "A choose    B close    X pick for us    Y new games" : pollWinner >= 0 ? "A choose    B close" : "A choose    B close    X vote again    Y pick for us";
                Draw.Center(g, fCaption2, hint, C.A(C.Muted, a), new RectangleF(box.X, box.Bottom - 22, box.Width, 16));
            }
        }

        void BuildPollQr(float maxLogical)
        {
            if (pollQr != null) { pollQr.Dispose(); pollQr = null; }
            pollQrScale = scale;
            pollQr = MakeQr(poll.Url, maxLogical);
        }
        Bitmap MakeQr(string text, float maxLogical)
        {
            var m = Qr.Encode(text); if (m == null) return null;
            int n = m.GetLength(0), cells = n + 2; // a small quiet border here: the white square around it does the rest
            int px = Math.Max(1, (int)Math.Floor(maxLogical * scale / cells)), size = px * cells;
            var b = new Bitmap(size, size, PixelFormat.Format32bppPArgb);
            using (var g = Graphics.FromImage(b))
            {
                g.Clear(Color.White);
                using (var ink = new SolidBrush(Color.Black))
                    for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) if (m[y, x]) g.FillRectangle(ink, (x + 1) * px, (y + 1) * px, px, px);
            }
            return b;
        }

        Bitmap BuildPollThumb(Item it, float lw, float lh)
        {
            try
            {
                Image art = null; string path;
                if (gameArt.TryGetValue(it.G.Norm, out path)) art = LoadArtSource(path);
                var src = art ?? CoverSmall(it.P); if (src == null) return null;
                int w = Math.Max(1, (int)Math.Round(lw * scale)), h = Math.Max(1, (int)Math.Round(lh * scale));
                using (var flat = new Bitmap(w, h, PixelFormat.Format32bppPArgb))
                {
                    using (var g = Graphics.FromImage(flat)) DrawCover(g, src, new Rectangle(0, 0, w, h));
                    var bmp = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
                    using (var g = Graphics.FromImage(bmp))
                    using (var tb = new TextureBrush(flat, WrapMode.Clamp))
                    using (var p = Draw.RR(new RectangleF(0, 0, w, h), 9 * scale))
                    { g.SmoothingMode = SmoothingMode.AntiAlias; g.FillPath(tb, p); }
                    return bmp;
                }
            }
            catch { return null; }
        }

        // ---- input while the vote is open: it takes everything
        bool PollMouseMove(PointF pt)
        {
            if (!pollOpen) return false;
            int o = -1; var labels = PollButtons();
            for (int i = 0; i < labels.Length; i++) if (PollBtnR(i).Contains(pt)) o = i;
            if (o >= 0 && ((labels[o] == "END VOTING" && pollVoted == 0) || (labels[o] == "PICK FOR US" && pollPhase == 0 && pollItems.Length == 0))) o = -1;
            if (o != pollOver) { pollOver = o; if (o >= 0) { pollSel = o; Sfx.Play("hover"); } FullFor(150); }
            Cursor = o >= 0 ? Cursors.Hand : Cursors.Default;
            return true;
        }
        bool PollMouseDown(PointF pt)
        {
            if (!pollOpen) return false;
            var labels = PollButtons();
            for (int i = 0; i < labels.Length; i++) if (PollBtnR(i).Contains(pt)) { pollSel = i; PollPress(i); return true; }
            foreach (var kv in pollNameR)
                if (kv.Key.Contains(pt))
                {
                    if (pollRemoveAsk == kv.Value) { if (poll != null) poll.RemovePhone(kv.Value); pollRemoveAsk = null; Sfx.Play("nope"); PollRead(); }
                    else { pollRemoveAsk = kv.Value; Sfx.Play("click"); }
                    FullFor(300); return true;
                }
            if (pollRemoveAsk != null) { pollRemoveAsk = null; FullFor(200); }
            return true; // a click beside the buttons does nothing (no closing by accident mid-vote)
        }
        bool PollKey(Keys k)
        {
            if (!pollOpen) return false;
            var labels = PollButtons();
            switch (k & Keys.KeyCode)
            {
                case Keys.Escape: ClosePoll(); break;
                case Keys.Enter: case Keys.Space: PollPress(pollSel); break;
                case Keys.Left: case Keys.Up: case Keys.Right: case Keys.Down: case Keys.Tab:
                    if (labels.Length > 0)
                    {
                        int d = (k & Keys.KeyCode) == Keys.Left || (k & Keys.KeyCode) == Keys.Up ? -1 : 1;
                        for (int t2 = 0; t2 < labels.Length; t2++) { pollSel = (pollSel + d + labels.Length) % labels.Length; if (!(labels[pollSel] == "END VOTING" && pollVoted == 0) && !(labels[pollSel] == "PICK FOR US" && pollPhase == 0 && pollItems.Length == 0)) break; } // skips END VOTING until there is a vote
                        Sfx.Play("hover");
                    }
                    break;
            }
            FullFor(200);
            return true;
        }
        // controller: A presses, B closes, X votes again on a tie, Y gives new games (voting) or picks (tie)
        bool PollPad(int pressed)
        {
            if (!pollOpen) return false;
            if (pressed == 0) return true;
            var labels = PollButtons();
            if ((pressed & Pad.A) != 0) PollPress(pollSel);
            else if ((pressed & Pad.B) != 0) ClosePoll();
            else if ((pressed & Pad.X) != 0 && pollPhase == 1 && pollWinner < 0) PollPress(Array.IndexOf(labels, "VOTE AGAIN"));
            else if ((pressed & Pad.X) != 0 && pollPhase == 0) PollPress(Array.IndexOf(labels, "PICK FOR US"));
            else if ((pressed & Pad.Y) != 0) PollPress(Array.IndexOf(labels, "PICK FOR US"));
            FullFor(200);
            return true;
        }
    }
}
