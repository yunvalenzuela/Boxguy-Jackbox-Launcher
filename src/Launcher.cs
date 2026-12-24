// The main window: its state, sizes, full screen and how the layout fits any screen.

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
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace JackboxPartyLauncher
{
    partial class Launcher : Form
    {
        Pack[] packs;
        List<CustomPack> custom;

        // layout (96 dpi units)
        const int W = 1040, HeaderH = 88; static int H = 640; // H grows on tall screens and windows (portrait), so the grid gets the extra room
        internal const int WCONST = W;
        const int ToolY = 108, ToolH = 34;
        static int GridBottom { get { return H - 44; } }
        const int Row2Y = ToolY + ToolH + 8, Row2H = 50; // Games view: category icons and sort
        int GridY { get { return gamesView ? Row2Y + Row2H + 12 : 158; } }
        int GridClipTop { get { return gamesView ? Row2Y + Row2H + 4 : ToolY + ToolH + 2; } }
        // same left and right edges as SURPRISE ME above them
        // when the category row is tight (bigger Text sizes), the sort button keeps only its icon and arrow (the menu it
        // opens still names every sort), leaving the room to the category names
        static bool catCompact;
        static float CatW { get { return catCompact ? 92 : 176; } }
        static RectangleF CatR { get { return R(new RectangleF(W - 26 - CatW, Row2Y + 2, CatW, 26)); } }         // SORT menu button
        static RectangleF MatchR { get { return R(new RectangleF(W - 26 - CatW, Row2Y + 31, 92, 19)); } }      // ANY OF THESE / ALL OF THESE
        // each category icon gets the width its label needs; the spare room is shared out evenly
        RectangleF[] iconRects;
        // just around a category's icon and label (the cell itself is stretched to share out spare room)
        RectangleF TagHug(int i)
        {
            var r = TagIconR(i);
            float w = Math.Min(r.Width - 2, Math.Max(34, Draw.W(null, iconFont ?? fIcon, GameInfo.BaseTags[i].ToUpperInvariant())) + 14);
            return new RectangleF(r.X + r.Width / 2 - w / 2, r.Y + 1, w, r.Height - 2);
        }
        TF iconFont; // the category row's label font (fIcon, or its normal size when the row is tight)
        RectangleF TagIconR(int i)
        {
            if (iconRects == null)
            {
                var tags = GameInfo.BaseTags;
                // the row as made: every name at its size, each cell at least 50 wide. When that does not fit (a bigger
                // Text size makes the view narrower), in this order: the cells hug their names, then the sort button
                // keeps only its icon (its label, like POPULARITY, is worth keeping), then the names get a little
                // smaller. Names are never cut short.
                catCompact = false;
                float avail = CatR.X - 14 - (26 - EX) - 14 - 14;
                iconFont = fIcon;
                var w = tags.Select(tg => Math.Max(50f, Draw.W(null, iconFont, tg.ToUpperInvariant()) + 12)).ToArray();
                if (w.Sum() > avail) w = tags.Select(tg => Draw.W(null, fIcon, tg.ToUpperInvariant()) + 10).ToArray();
                if (w.Sum() > avail)
                {
                    catCompact = true; avail = CatR.X - 14 - (26 - EX) - 14 - 14;
                    foreach (var tf in new[] { fIcon, fIconS, fIconXS })
                    {
                        iconFont = tf; w = tags.Select(tg => Draw.W(null, tf, tg.ToUpperInvariant()) + 10).ToArray();
                        if (w.Sum() <= avail) break;
                    }
                }
                float extra = Math.Max(0, (avail - w.Sum()) / tags.Length);
                iconRects = new RectangleF[tags.Length];
                float x = 26 - EX;
                for (int k = 0; k < tags.Length; k++)
                {
                    if (k == 10) x += 14; // gap before the play modes
                    iconRects[k] = new RectangleF(x, Row2Y, w[k] + extra, Row2H);
                    x += w[k] + extra;
                }
            }
            return iconRects[i];
        }
        int sortMode; float sortAnim;
        readonly List<string> catSel = new List<string>();
        bool catOpen; float catAnim;
        readonly List<KeyValuePair<string, RectangleF>> catChips = new List<KeyValuePair<string, RectangleF>>();
        RectangleF catPanelR;
        // grid layout with optional group headers (Games view sorted by pack or category)
        readonly List<RectangleF> slotR = new List<RectangleF>();
        readonly List<KeyValuePair<string, float>> groupHeads = new List<KeyValuePair<string, float>>();
        readonly List<string> groupCounts = new List<string>();
        float contentBottom;
        // scrollbar dragging
        RectangleF thumbR, trackR; bool dragThumb; float dragOff, thumbHover;
        const int DY = 22, RDY = 11; // the detail page sits a little lower in the taller window
        int Cols = 4; float GapX = 20, tgtW = 232, curW = 232;
        float TileWNow { get { return curW; } }
        float TileHNow { get { return curW * 215f / 460f; } }
        float CapH { get { return gamesView || filter == 2 ? 56 : 44; } } // games: name and player count under every tile; Recent: when it was played, under every pack
        float PitchFor(float w) { return w * 215f / 460f + CapH; }
        float scroll, scrollTarget;
        // ---- the pack page fits the view: at bigger Text sizes the view is narrower and shorter than 1040 x 640, so both
        // columns get narrower and the cover gets smaller (keeping its shape), which moves PLAY and the links up
        static float PkInset { get { return Math.Max(0, -EX); } }                 // how far the view is narrower than 1040, on each side
        static float PkL { get { return 26 + PkInset; } }                         // left edge of the left column
        static float PkLeftW { get { return 460 - PkInset * 2 * 0.42f; } }        // the left column takes 42% of the squeeze
        static float RightX { get { return PkL + PkLeftW + 30; } }
        static float RightW { get { return 1014 - PkInset - RightX; } }
        // the cover: as tall as the column allows, and short enough that the links, their history and the pack buttons
        // still fit above the bottom of the window
        static float PkCoverH { get { return Math.Max(120, Math.Min(PkLeftW * 215f / 460f, 215 - Math.Max(0, 606 - H))); } }
        static float PkDrop { get { return 215 - PkCoverH; } }                    // how far PLAY and the links move up
        static RectangleF CoverR { get { float ch = PkCoverH, cw = ch * 460f / 215f; return new RectangleF(PkL + (PkLeftW - cw) / 2, 152 + DY, cw, ch); } }
        // PLAY, and beside it the square dice button (Surprise me from this pack) when the pack has games to pick from
        static bool diceShown;
        static RectangleF PlayR { get { return new RectangleF(PkL, 388 + DY - PkDrop, diceShown ? PkLeftW - 62 - 10 : PkLeftW, 62); } }
        static RectangleF DiceR { get { return diceShown ? new RectangleF(PkL + PkLeftW - 62, 388 + DY - PkDrop, 62, 62) : RectangleF.Empty; } }
        static RectangleF BackR { get { return new RectangleF(PkL, 106 + DY, 136, 34); } }
        static RectangleF FavR { get { return new RectangleF(RightX + RightW - 38, 104 + RDY, 38, 38); } }

        // toolbar under the header
        // at bigger Text sizes the row is narrower than it was made for: SURPRISE ME becomes a round dice button first,
        // then the three groups shrink a little together (never so much that a word gets cut short)
        static float ToolAvail { get { return W + 2 * EX - 52; } }
        static bool ToolCompact { get { return ToolAvail < 220 + 330 + 206 + 176 + 3 * 14; } }
        static float ToolK { get { return ToolCompact ? Math.Max(0.8f, Math.Min(1f, (ToolAvail - ToolH - 3 * 14) / (220f + 330 + 206))) : 1f; } }
        static RectangleF ViewR { get { return L(new RectangleF(26, ToolY, 220 * ToolK, ToolH)); } }
        static RectangleF FilterR { get { return L(new RectangleF(26 + 220 * ToolK + 14, ToolY, 330 * ToolK, ToolH)); } }
        static RectangleF PlayersR { get { return L(new RectangleF(26 + (220 + 330) * ToolK + 28, ToolY, 206 * ToolK, ToolH)); } }
        static RectangleF SurpriseR { get { float w = ToolCompact ? ToolH : 176; return R(new RectangleF(W - 26 - w, ToolY, w, ToolH)); } }
        static RectangleF MinusR { get { return new RectangleF(PlayersR.X + 4, PlayersR.Y + 4, 26, 26); } }
        static RectangleF PlusR { get { return new RectangleF(PlayersR.Right - 30, PlayersR.Y + 4, 26, 26); } }

        // grid items: a pack (Packs view) or a game (Games view)
        class Item { public Pack P; public Game G; public int PI, GI = -1; public string Key, FavKey; public bool Rec, RecUsed; }
        Item[] items = new Item[0];
        bool gamesView; int players, filter; // filter: 0 all, 1 favorites, 2 recent
        Prefs prefs;
        float viewAnim, filterAnim;
        int heroItem = -1, selGame = -1;
        double introBase = 1e12; float introStep = 55; // set when the window shows (loading takes a moment, and the intro must not play unseen)
        double shownAt = -1;
        public static IntPtr MainHwnd; // so the splash can hand the front spot to the launcher as it closes
        public static System.Threading.ManualResetEvent SplashGate;
        public static System.Threading.ManualResetEvent SplashLeaving = new System.Threading.ManualResetEvent(false); // the splash has started fading out // set when the splash has finished (null: no splash)
        bool waitingSplash;
        // time since the window appeared: the opening animations count from here, not from when loading began
        double SinceShown { get { return shownAt < 0 ? 0 : clock.Elapsed.TotalMilliseconds - shownAt; } }
        RectangleF[] heartR = new RectangleF[0];
        float[] favPop = new float[0];
        string overTool; readonly Dictionary<string, float> toolHover = new Dictionary<string, float>();
        bool overFav, overPackMenu; float favHover, packMenuHover, detailFavPop; RectangleF packMenuR;
        RectangleF gsLinkR; bool gsLinkHover;
        readonly List<RectangleF> chipHeartR = new List<RectangleF>(); int overChipHeart = -1;
        readonly List<RectangleF> chipQueueR = new List<RectangleF>(); int overChipQueue = -1; // the queue button left of each row's heart
        string toast; double toastUntil, toastLen = 2200;
        // Surprise me
        bool spinning; List<int> spinSeq; int spinStep, spinGame; double nextSpin;
        readonly Random rng = new Random();
        static readonly RectangleF CloseR0 = new RectangleF(W - 12 - 36, 0, 36, 30);
        static readonly RectangleF MinR0 = new RectangleF(W - 12 - 108, 0, 36, 30);  // order: minimize, full screen, close (side by side)
        static readonly RectangleF FullR0 = new RectangleF(W - 12 - 72, 0, 36, 30);
        RectangleF CloseR { get { return ExtMain(CloseR0); } }
        RectangleF MinR { get { return ExtMain(MinR0); } }
        RectangleF FullR { get { return ExtMain(FullR0); } }
        RectangleF Ext(RectangleF r) { r.X += ExtX; return r; }
        // at full screen the main screen spreads to the screen edges: left things move left by EX, right things right
        static float EX;
        static RectangleF L(RectangleF r) { r.X -= EX; return r; }
        static RectangleF R(RectangleF r) { r.X += EX; return r; }
        // ---- fullscreen / TV mode: the whole launcher is scaled up to fill the screen
        bool fullscreen; float baseScale = 1f, offX, offY; Rectangle restoreBounds;
        float ExtX { get { return offX / scale; } } // how far the screen reaches past each side, in launcher units
        float fullHover; bool overFull;
        // the search field and the round buttons share one dark pod, centered on the title's height
        const float RowY = 35, HBtn = 34, SearchW = 236; // the header row: search and round buttons, centered on the title
        RectangleF MusicR { get { return MusicR0.IsEmpty ? MusicR0 : RMain(MusicR0); } }
        RectangleF MusicR0 = new RectangleF(W - 26 - HBtn, RowY, HBtn, HBtn);
        RectangleF GearR { get { return GearR0.IsEmpty ? GearR0 : RMain(GearR0); } }
        RectangleF GearR0 = new RectangleF(W - 26 - HBtn * 2 - 8, RowY, HBtn, HBtn);
        RectangleF SfxR { get { return SfxR0.IsEmpty ? SfxR0 : RMain(SfxR0); } }
        RectangleF SfxR0 = new RectangleF(W - 26 - HBtn * 3 - 16, RowY, HBtn, HBtn);
        // with extra width (full screen, a wide window) the search box grows to the left into the free space,
        // up to 180 more; the title moves left by the same extra width, so they never meet
        // the search box grows to the left into the free space up to the title (keeping a gap), at most 440 wide:
        // in full screen and wide windows it gets all of that room; in the normal window it barely changes
        RectangleF SearchR { get { return layerSave == null ? SearchRMain : MainRect(() => SearchRMain); } }
        RectangleF SearchRMain
        {
            get
            {
                if (SearchR0.IsEmpty) return SearchR0;
                var r = R(SearchR0);
                float maxGrow = Math.Max(0, EX * 2); // grow only into real extra width (wide window / fullscreen), never because a theme has a narrower title font
                float left = Math.Max(TitleEnd + 44, Math.Max(r.X - maxGrow, r.Right - 440));
                if (left < r.X) { r.Width += r.X - left; r.X = left; }
                // at big Text sizes the view is narrower: the field gives way to the title instead of covering it
                float minX = TitleEnd + 14;
                if (r.X < minX) { float cut = Math.Min(minX - r.X, r.Width - 120); r.X += cut; r.Width -= cut; }
                return r;
            }
        }
        float TitleX { get { float gw = guy != null ? guy.Width * (HeaderH - 6) / (float)guy.Height : 120; return (GuyOut ? 150 : 16 + gw + 6) - EX; } }
        // the title is drawn a little smaller when the view is too narrow for it and a usable search field
        // (bigger Text sizes): the search field keeps at least 170 units, the title gives up the rest (down to 72%)
        float TitleK
        {
            get
            {
                if (SearchR0.IsEmpty) return 1f;
                float right = R(SearchR0).Right - 168; // the title may come up to about 25 px from the search field (the reference look)
                float tw = TitleW(fTitle, "THE JACKBOX PARTY PACK");
                return Math.Max(0.72f, Math.Min(1f, (right - TitleX) / tw));
            }
        }
        // the whole title block (overline and title) sits TitleDrop px lower than its fonts alone would put it. Set from
        // Yun's reference screenshot of the header: the overline's capitals 18 px under the top of the header
        const float TitleDrop = 3.5f;
        float OverlineW()
        {
            float w = 0; const float gap = 3.6f;
            foreach (var ch in Branding.Over) w += (ch == ' ' ? 6 : Draw.W(null, fOverline, ch.ToString())) + gap;
            return Math.Max(0, w - gap);
        }
        // where the big title block (title or overline, whichever reaches further) ends
        float TitleEnd
        {
            get
            {
                float w = Math.Max(TitleW(fTitle, "THE JACKBOX PARTY PACK"), OverlineW());
                return TitleX + w * TitleK + 10;
            }
        }
        RectangleF SearchR0 = new RectangleF(W - 26 - HBtn * 3 - 16 - 14 - SearchW, RowY, SearchW, HBtn);
        RectangleF ClearR { get { return new RectangleF(SearchR.Right - 32, SearchR.Y + 6, 24, 24); } }
        bool HasMusic { get { return music != null && music.Available; } }
        // every kind of sound file Windows' own player can usually play (a file it cannot play is turned down when picked)
        static readonly string[] MusicTypes = { ".mp3", ".m4a", ".aac", ".mp4", ".wma", ".wav", ".flac", ".ogg", ".opus", ".aif", ".aiff" };
        // data\music: a player's own mix, played as a playlist (shuffled unless turned off), ahead of any single music file
        static string MusicDir { get { return Path.Combine(Paths.Data, "music"); } }
        static List<string> MusicFolderTracks()
        {
            var l = new List<string>();
            try { if (Directory.Exists(MusicDir)) foreach (var f in Directory.GetFiles(MusicDir)) if (MusicTypes.Contains(Path.GetExtension(f).ToLowerInvariant())) l.Add(f); } catch { }
            return l;
        }
        Music MakeMusic()
        {
            var tr = MusicFolderTracks();
            PlaylistOn = tr.Count > 0;
            var m = PlaylistOn ? new Music(tr, !prefs.MusicNoShuffle) : new Music(MusicPath());
            m.TrackChanged += t => { try { BeginInvoke(new Action(() => { if (musicOn && !hiddenForGame && musicSkipToast) ShowToast("\u266A " + t); musicSkipToast = false; settingsDirty = true; Invalidate(); })); } catch { } };
            return m;
        }
        bool musicSkipToast; static bool PlaylistOn;
        void NextTrack()
        {
            if (music == null || !music.IsPlaylist) { ShowToast("Put music in data\\music to make a playlist"); return; }
            musicSkipToast = true; music.Next(); Sfx.Play("click");
        }
        string MusicPath()
        {
            if (!string.IsNullOrEmpty(prefs.MusicFile) && File.Exists(Path.Combine(Paths.Data, prefs.MusicFile))) return Path.Combine(Paths.Data, prefs.MusicFile); // their pick
            foreach (var ext in MusicTypes) { var f = Path.Combine(Paths.Data, "music" + ext); if (File.Exists(f)) return f; } // a music file players put in the data folder
            return BuiltInMusic();
        }

        // the lobby music lives inside the exe. Windows can only play it from a file, so it is unpacked once
        // to the Windows temp folder (not their folders) and played from there.
        static string BuiltInMusic()
        {
            try
            {
                string ext = ".m4a";
                var asm = Assembly.GetExecutingAssembly();
                var rs0 = asm.GetManifestResourceStream("music.m4a");
                if (rs0 == null) { rs0 = asm.GetManifestResourceStream("music.mp3"); ext = ".mp3"; } // older builds
                using (var rs = rs0)
                {
                    if (rs == null) return Paths.MusicFile;
                    string dir = Path.Combine(Path.GetTempPath(), "JackboxPartyLauncher");
                    string f = Path.Combine(dir, "music_" + rs.Length + ext);
                    if (File.Exists(f) && new FileInfo(f).Length == rs.Length) return f;
                    Directory.CreateDirectory(dir);
                    using (var fs = File.Create(f)) rs.CopyTo(fs);
                    return f;
                }
            }
            catch (Exception ex) { Paths.Log(ex, "built-in music"); return Paths.MusicFile; }
        }
        // the round header buttons shift over when there is no music button
        void LayoutHeaderButtons()
        {
            if (HasMusic)
            {
                // sound effects, music, then settings last at the far right (where people look for it)
                GearR0 = new RectangleF(W - 26 - HBtn, RowY, HBtn, HBtn);
                MusicR0 = new RectangleF(W - 26 - HBtn * 2 - 8, RowY, HBtn, HBtn);
                SfxR0 = new RectangleF(W - 26 - HBtn * 3 - 16, RowY, HBtn, HBtn);
            }
            else
            {
                MusicR0 = RectangleF.Empty;
                GearR0 = new RectangleF(W - 26 - HBtn, RowY, HBtn, HBtn);
                SfxR0 = new RectangleF(W - 26 - HBtn * 2 - 8, RowY, HBtn, HBtn);
            }
            PollR0 = new RectangleF(SfxR0.X - HBtn - 8, RowY, HBtn, HBtn); // vote from phones
            SearchR0 = new RectangleF(PollR0.X - 14 - (SearchW - HBtn - 8), RowY, SearchW - HBtn - 8, HBtn);
        }
        void ChooseMusic(bool reset)
        {
            string name = null;
            if (!reset)
                using (var d = new OpenFileDialog { Title = "Pick the launcher music (several files make a mix)", Multiselect = true, Filter = "Music|" + string.Join(";", MusicTypes.Select(x => "*" + x)) + "|All files|*.*" })
                {
                    if (d.ShowDialog(this) != DialogResult.OK) return;
                    if (d.FileNames.Length > 1)
                    {
                        // several files: copied into data\music, which plays them as a shuffled mix
                        int n = 0;
                        try
                        {
                            Directory.CreateDirectory(MusicDir);
                            foreach (var f in d.FileNames) if (MusicTypes.Contains(Path.GetExtension(f).ToLowerInvariant())) { File.Copy(f, Path.Combine(MusicDir, Path.GetFileName(f)), true); n++; }
                        }
                        catch (Exception ex) { Paths.Log(ex, "music folder copy"); }
                        try { music.Close(); } catch { }
                        music = MakeMusic(); music.Open();
                        LayoutHeaderButtons(); DropLayers(); toolCacheKey = null;
                        Msg(n > 0 ? n + " tracks added to your mix (in data\\music)." : "Those files could not be copied.", n > 0);
                        return;
                    }
                    try
                    {
                        // first a quick check that Windows can play it at all
                        var test = new Music(d.FileName); test.Open(); bool plays = test.Available; test.Close();
                        if (!plays) { Msg("Windows cannot play " + Path.GetExtension(d.FileName).TrimStart('.').ToUpperInvariant() + " files here. MP3, M4A, WMA and WAV always work.", false); music = MakeMusic(); music.Open(); return; }
                        // a copy goes into the data folder, so the music keeps working if the original moves
                        name = "music_custom" + Path.GetExtension(d.FileName).ToLowerInvariant();
                        foreach (var old in MusicTypes) { var of = Path.Combine(Paths.Data, "music_custom" + old); if (old != Path.GetExtension(name)) try { if (File.Exists(of)) File.Delete(of); } catch { } }
                        try { music.Close(); } catch { }
                        File.Copy(d.FileName, Path.Combine(Paths.Data, name), true);
                    }
                    catch (Exception ex) { Paths.Log(ex, "music copy"); Msg("Could not copy that file.", false); music = MakeMusic(); music.Open(); return; }
                }
            try { music.Close(); } catch { }
            prefs.MusicFile = name; prefs.Save();
            music = MakeMusic(); music.Open();
            LayoutHeaderButtons(); DropLayers(); toolCacheKey = null;
            Msg(reset ? (HasMusic ? "Back to the original music." : "Music removed.") : HasMusic ? "New music set: " + Path.GetFileName(name) : "That file could not be played.", HasMusic || reset);
        }
        void ChooseGamesFolder(bool reset)
        {
            if (reset) prefs.GamesFolder = null;
            else
                using (var d = new FolderBrowserDialog { Description = "Pick the folder that holds your Jackbox pack folders", ShowNewFolderButton = false })
                {
                    try { d.SelectedPath = GamesDir; } catch { }
                    if (d.ShowDialog(this) != DialogResult.OK) return;
                    // stored relative to the launcher when it is inside it (like .\games), so the whole thing can be moved
                    string full = d.SelectedPath, b = baseDir.TrimEnd('\\') + "\\";
                    prefs.GamesFolder = full.StartsWith(b, StringComparison.OrdinalIgnoreCase) ? ".\\" + full.Substring(b.Length) : full;
                    if (full.TrimEnd('\\').Equals(baseDir.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase)) prefs.GamesFolder = null;
                }
            prefs.Save();
            foundExes.Clear(); FindGames();
            foreach (var p in packs) p.Installed = File.Exists(ExePath(p));
            ScanGameFolders();
            DropTileImages(); UpdateFilter();
            StartWatching(); StartAutoAdd();
            int n = packs.Count(p => p.Installed);
            Msg("Games folder: " + (string.IsNullOrEmpty(prefs.GamesFolder) ? "next to the launcher" : prefs.GamesFolder) + "   (" + n + (n == 1 ? " pack found)" : " packs found)"), n > 0);
        }

        // state
        readonly string baseDir = Paths.Base;
        readonly Stopwatch clock = Stopwatch.StartNew();
        readonly Timer timer = new Timer { Interval = 10 };
        readonly PrivateFontCollection pfc = new PrivateFontCollection();
        Music music;
        Image guy;
        float scale = 1f;
        int sel = 0, hoverTile = -1, focusTile = -1;
        float t = 0f, tTarget = 0f;
        float[] tileHover, hoverVel, tileVis, px, py;
        bool[] match; string[] matchGame; bool[] nameMatch;
        List<int> visible = new List<int>();
        string query = ""; bool searchFocused; float searchFocusAnim;
        float backSel;
        float playHover, backHover, steamHover, musicHover, closeHover, minHover, searchHover;
        bool overPlay, overBack, overSteam, overMusic, overClose, overMin, overSearch;
        bool musicOn = true;
        bool closing; float closeFade = 1f, appear = 0f;
        double lastMs;
        RectangleF steamR;

        TF fIcon, fIconS, fIconXS, fOverline, fTitle, fCaption, fCaption2, fDetailTitle, fDesc, fLabel, fChip, fChipDesc, fPlay, fPlaySmall, fSmall, fBadge, fNum, fSearch, fTool;

        public Launcher()
        {
            Text = "Boxguy Launcher";
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = C.Bg;
            KeyPreview = true;
            AllowDrop = true; // drop a picture on a game, or the Megapicker's app.asar anywhere
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            if (dibOn) { SetStyle(ControlStyles.OptimizedDoubleBuffer, false); SetStyle(ControlStyles.Opaque, true); } // drawn into its own memory picture (see OnPaint)
            SetStyle(ControlStyles.StandardDoubleClick, false); // quick repeated clicks (like + + +) all count
            AutoScaleMode = AutoScaleMode.None;


            try { Opacity = 0; } catch { }
            scale = Native.DpiScale();
            baseScale = scale;
            Draw.Scale = scale;
            ClientSize = new Size((int)(W * scale), (int)(H * scale));
            if (SnapOn) Size = new Size((int)(W * scale), (int)(H * scale)); // with the snap styles Windows Forms adds an invisible frame to ClientSize; the whole window is the picture
            MinimumSize = new Size((int)(W * scale * 0.55f), (int)(640 * scale * 0.55f)); // small, but still usable

            var ctorSw = Stopwatch.StartNew();
            LoadSupria();
            Paths.Trace("  fonts read: " + ctorSw.ElapsedMilliseconds + " ms");
            famBlack = Fam("Supria Black"); famHeavy = Fam("Supria Heavy"); famBold = Fam("Supria Bold"); famMed = Fam("Supria Medium");
            MakeFonts(0);
            Paths.Trace("  fonts made: " + ctorSw.ElapsedMilliseconds + " ms");

            // the box guy is the splash picture made smaller (one picture in the exe instead of two)
            using (var big = Native.Splash())
            {
                var gb = new Bitmap(628, 502, PixelFormat.Format32bppPArgb);
                using (var gg = Gfx.Open(gb)) { gg.InterpolationMode = InterpolationMode.HighQualityBicubic; gg.PixelOffsetMode = PixelOffsetMode.HighQuality; gg.DrawImage(big, new Rectangle(0, 0, 628, 502)); }
                guy = gb;
            }
            Paths.Trace("  fonts and box guy: " + ctorSw.ElapsedMilliseconds + " ms");
            custom = Catalog.Load(baseDir);
            // a pack players added themselves that is now built in (like Party Pack 12): fold it into the built-in one
            try
            {
                bool moved = false;
                foreach (var b in Data.All())
                {
                    if (custom.Any(c => c.Replaces == b.BuiltinKey)) continue;
                    var mine = custom.FirstOrDefault(c => c.Replaces == null && (Search.Norm(c.Name ?? "") == Search.Norm(b.Name) || Search.Norm(Catalog.ShortName(c.Name ?? "")) == Search.Norm(b.Short)));
                    if (mine == null) continue;
                    mine.Replaces = b.BuiltinKey; moved = true;
                    mine.Games = null; mine.Desc = null; mine.Cover = null; mine.Name = b.Name; // the checked built-in data and cover take over; their game path stays
                    Paths.Trace("catalog: " + mine.Name + " is now built in, merged");
                }
                if (moved) Catalog.Save(baseDir, custom);
            }
            catch (Exception ex) { Paths.Log(ex, "merge built-in packs"); }

            prefs = Prefs.Load(); PutIntrosBack();
            if (prefs.ThemeName == "XP") prefs.ThemeName = "WIN XP"; // the XP theme was renamed WIN XP: keep it picked
            if (prefs.ThemeName != null) { int ti = Array.FindIndex(C.Themes, x => x.Name == prefs.ThemeName); prefs.Theme = ti >= 0 ? ti : 0; } // a theme that was taken out: back to Party
            C.Apply(prefs.Theme); PollServer.Retheme(); Sfx.Style = C.Cur.Sound; // before anything is drawn ahead of time
            HeadFonts();
            if (!prefs.CardDefault11) { prefs.CardDefault11 = true; prefs.NoCard = false; prefs.Save(); } // a logo video left aside by a crash goes back
            // packs added before the shared starter was understood: give them their launch setting
            try
            {
                bool fixedAny = false;
                foreach (var c in custom)
                    if (c.Replaces == null && string.IsNullOrEmpty(c.Args) && IsSharedStarter(c.Exe))
                    {
                        string a = ArgsFor(c.Exe, KnownByName(c.Name), SteamInfo.AppId(c.Steam));
                        if (a != null) { c.Args = a; fixedAny = true; Paths.Trace("launch setting added for " + c.Name + ": " + a); }
                    }
                if (fixedAny) Catalog.Save(baseDir, custom);
            }
            catch (Exception ex) { Paths.Log(ex, "launch settings"); }
            // the first version of the scanner also added launcher copies and apps that are not packs: take those back out
            try
            {
                if (prefs.AutoSeen != null && prefs.AutoSeen.Count > 0 && !prefs.ScanCleanupDone) // once only
                {
                    int before = custom.Count;
                    custom.RemoveAll(c =>
                    {
                        if (c.Replaces != null || string.IsNullOrEmpty(c.Exe)) return false;
                        string ek = "exe:" + Path.GetFileName(c.Exe).ToLowerInvariant(), id = SteamInfo.AppId(c.Steam);
                        string k = prefs.AutoSeen.Contains(ek) ? ek : id != null && prefs.AutoSeen.Contains("steam:" + id) ? "steam:" + id : null;
                        if (k == null) return false;
                        if (IsLauncherExe(Path.GetFileName(c.Exe))) return true;             // never a game
                        if (KnownByName(c.Name) != null || (id != null && KnownById(id) != null)) return false; // a known Jackbox title: it stays
                        if (!IsPackName(c.Name)) { prefs.AutoSeen.Remove(k); return true; }  // asked about again, in Settings
                        return false;
                    });
                    if (custom.Count != before) { Catalog.Save(baseDir, custom); Paths.Trace("scanner cleanup: " + (before - custom.Count) + " taken out"); }
                    prefs.ScanCleanupDone = true; prefs.Save();
                }
            }
            catch (Exception ex) { Paths.Log(ex, "scanner cleanup"); }
            Sfx.On = !prefs.SoundsOff;
            musicOn = !prefs.MusicOff; // music and sound effects stay the way players left them
            Paths.Trace("  catalog and settings: " + ctorSw.ElapsedMilliseconds + " ms");
            MpCatalog.Load(); // before the packs are built, so unknown games get Jackbox's own info
            Paths.Trace("  game catalog: " + ctorSw.ElapsedMilliseconds + " ms");
            gamesView = prefs.LaunchView == 0 ? prefs.GamesView : prefs.LaunchView == 2;
            players = prefs.StartPlayers == 0 ? prefs.Players : prefs.StartPlayers < 0 ? 0 : prefs.StartPlayers;
            filter = prefs.LaunchFilter == 0 ? prefs.Filter : prefs.LaunchFilter - 1;
            Sfx.Volume = 1 - prefs.SfxCut / 100f; Music.Level = 1 - prefs.MusicCut / 100f;
            music = MakeMusic();
            Paths.Trace("  music opened: " + ctorSw.ElapsedMilliseconds + " ms");
            LayoutHeaderButtons();
            sortMode = prefs.Sort; sortAnim = sortMode; catSel.AddRange(prefs.Categories); catAll = prefs.CatAll;
            GameInfo.LoadTags();
            viewAnim = gamesView ? 1 : 0; filterAnim = filter;
            Paths.Trace("  music and tags: " + ctorSw.ElapsedMilliseconds + " ms");
            RebuildPacks(false);
            Paths.Trace("  packs and covers: " + ctorSw.ElapsedMilliseconds + " ms");
            BuildSettingsControls();

            timer.Tick += Tick;
        }

        bool loopDead;
        volatile bool framePending, pacerStop;
        double frameMsAvg, frameMsPeak; // how long a frame takes to make, on average (for the even pacing)
        System.Threading.Thread pacer;

        // A background helper waits for each screen refresh (via the desktop compositor) and asks
        // the window to draw one frame. If that is not possible, the plain timer is used instead.
        void StartPacing()
        {
            if (!Native.VsyncAvailable()) { Paths.Trace("frame pacing: timer (no compositor)"); timer.Interval = 10; timer.Start(); return; }
            Action frame = () =>
            {
                try
                {
                    if (loopDead || IsDisposed) return;
                    long f0 = Stopwatch.GetTimestamp();
                    Tick(null, EventArgs.Empty);
                    long f1 = Stopwatch.GetTimestamp();
                    if (!loopDead && !IsDisposed && WindowState != FormWindowState.Minimized) Update();
                    long f2 = Stopwatch.GetTimestamp();
                    double fm = (f2 - f0) * 1000.0 / Stopwatch.Frequency;
                    if (profOn) { profTick += (f1 - f0) * 1000.0 / Stopwatch.Frequency; profUpdate += (f2 - f1) * 1000.0 / Stopwatch.Frequency; profFrames++; }
                    frameMsAvg = frameMsAvg <= 0 ? fm : frameMsAvg * 0.9 + fm * 0.1;
                    // the slow frames decide the pace, not the average: frames that are usually quick but now and then
                    // a little too slow missed a refresh here and there, which looks like jitter
                    if (fm < 120 && SinceShown > 900) frameMsPeak = Math.Max(fm, frameMsPeak * 0.96); // one-off slow frames while it opens do not set the pace for the next seconds
                    WatchWholeFrame(fm);
                }
                catch (Exception ex) { Paths.Log(ex, "frame"); }
                finally
                {
                    // only now may the next frame be requested: Windows handles frame requests before
                    // mouse and keyboard input, so asking early would keep pushing input back
                    framePending = false;
                }
            };
            Action fallback = () => { if (!loopDead && !IsDisposed) { Paths.Trace("frame pacing: switched to timer"); timer.Interval = 10; timer.Start(); } };
            pacer = new System.Threading.Thread(() =>
            {
                int tooFast = 0;
                // Even frame gaps: when a frame takes longer than one refresh, draw on every 2nd (or 3rd) refresh
                // on purpose. Skipping refreshes only when late gives gaps of 1, 2, 1, 1, 2... which looks like stutter.
                double period = 0; int every = 1, want = 1, wantFor = 0; long n = 0, lastSwitch = -100000;
                var sw = Stopwatch.StartNew();
                while (!pacerStop)
                {
                    if (hiddenForGame) { System.Threading.Thread.Sleep(50); continue; } // a game is running: stay idle
                    if (isMinimized) { System.Threading.Thread.Sleep(250); continue; } // minimized: nothing to draw
                    if (idleCalm) System.Threading.Thread.Sleep(30); // background or Fewer-animations idle: skip excess 144Hz wakeups while keeping VSync timing accurate
                    double before = sw.Elapsed.TotalMilliseconds;
                    // while it can be seen it always runs at the monitor's rate, in front or not (slowing it down looked like lag)
                    bool ok = Native.WaitForVsync();
                    double took = sw.Elapsed.TotalMilliseconds - before;
                    // DwmFlush failing, or returning instantly over and over, means no real refresh sync here
                    if (!ok || (took < 1.0 && ++tooFast > 30)) { try { BeginInvoke(fallback); } catch { } return; }
                    if (took >= 1.0) { tooFast = 0; if (took < 60) period = period <= 0 ? took : period * 0.95 + took * 0.05; }
                    if (period > 0 && frameMsAvg > 0)
                    {
                        // on Direct2D (GPU), stay locked to native monitor Hz unless sustained average frame time genuinely exceeds the refresh period
                        double need = (card != null ? frameMsAvg * 1.05 : Math.Max(frameMsAvg * 1.08, frameMsPeak)) + 0.4;
                        int w = Math.Max(1, Math.Min(3, (int)Math.Ceiling(need / period)));
                        // a lower step needs the frames to fit easily (no flip-flopping between two rates)
                        if (w < every && need * 1.15 > period * w) w = every;
                        if (w == want) wantFor++; else { want = w; wantFor = 0; }
                        // a steady rate matters more than the top one: switching between 45 and 30 frames a second every
                        // couple of seconds looked like stutter, so a change needs to hold for a while, and after one
                        // the rate stays put for at least 4 seconds
                        if (want != every && n - lastSwitch > 180 && wantFor > (want > every ? 30 : 120)) { every = want; lastSwitch = n; Paths.Trace("frame pacing: every " + every + " refresh(es), frame " + frameMsAvg.ToString("0.0") + " ms, refresh " + period.ToString("0.0") + " ms"); }
                    }
                    if (++n % every != 0) continue;
                    if (framePending) continue; // still drawing the last frame: skip this refresh, input gets its turn
                    framePending = true;
                    try { BeginInvoke(frame); } catch { return; } // window closed
                }
            });
            pacer.IsBackground = true;
            pacer.Name = "frame pacer";
            pacer.Start();
            Paths.Trace("frame pacing: monitor refresh rate");
        }

        void StopLoop() { pacerStop = true; }
        volatile bool isMinimized, idleCalm;
        double lastBusyAt;
        // ---- any screen shape: the 1040-wide layout is scaled to fit; extra width widens the grid (ultrawide),
        // extra height makes the canvas taller (portrait), so the grid gets the room instead of empty space
        bool sizingSelf; System.Windows.Forms.Timer resizeTimer;
        float rf = 1f;                  // window pixels per drawn pixel (above 1 only in full screen with the graphics card)
        const float RenderCap = 1.6f;   // full screen is drawn at most 1.6 times the base size, then stretched by the card
        void FitView(int cw, int ch) { FitView(cw, ch, false); }
        // Text size zooms the whole launcher, like zooming a web page: everything grows together and fewer tiles fit
        // in a row. Screens with a fixed shape (cards, Settings) grow only as far as they still fit (see UseLayer).
        float ZoomK { get { int t = prefs != null ? prefs.TextSize : 0; return t == 3 ? 0.9f : t == 1 ? 1.1f : t == 2 ? 1.2f : 1f; } }
        // In a window, a bigger text size makes the window itself bigger by as much (see FitWindowToTextSize): then the
        // launcher inside is laid out exactly as at Normal, just larger, with nothing squeezed. Only what the window
        // could not grow by (a small screen) is left to zoom inside it. Full screen and a maximized window cannot grow,
        // so there the whole text size zooms inside
        float winGrow = 1f; int winGrowFor = -1;
        // Full screen (and a maximized window) already fill the screen, so the launcher is drawn big there to begin with;
        // the whole text size on top squeezed the layout narrower than it is made for (a 16:9 screen at Chonky was
        // 946 wide instead of 1040, with a header taking half the height). There only half of it applies: Chonky
        // zooms 10%, Big 5%, Tiny 5% smaller, which keeps the layout at about its own width
        float ZoomEff
        {
            get
            {
                float z = fullscreen || WindowState == FormWindowState.Maximized ? 1 + (ZoomK - 1) * 0.5f : ZoomK / winGrow;
                return tvOn && (fullscreen || WindowState == FormWindowState.Maximized) ? Math.Max(z, 1.06f) : z; // TV layout: a touch bigger at full screen only (a window keeps its layout: any zoom there squeezes the toolbar)
            }
        }
        // ---- TV layout (v1.3): made for the couch. Automatic: on as soon as a controller is used, off again after a
        // click or a key press (only real presses: a bumped mouse does not flip the whole layout). Always / Never in Settings.
        bool tvAuto;
        bool tvOn { get { return prefs != null && (prefs.TvMode == 1 || (prefs.TvMode == 0 && tvAuto)); } }
        void SetTvAuto(bool on)
        {
            if (tvAuto == on) return;
            bool was = tvOn; tvAuto = on;
            if (tvOn != was) { Paths.Trace("TV layout " + (tvOn ? "on" : "off")); ApplyTvMode(); }
        }
        void ApplySteamPlaytime(Dictionary<string, SteamPlaytime.Entry> st)
        {
            if (prefs.PlaySeconds == null) prefs.PlaySeconds = new Dictionary<string, int>();
            if (prefs.LastPlayed == null) prefs.LastPlayed = new Dictionary<string, long>();
            int changed = 0;
            foreach (var p in packs)
            {
                string id = SteamInfo.AppId(p.Steam); SteamPlaytime.Entry e;
                if (id == null || !st.TryGetValue(id, out e)) continue;
                string k = FavKey(p, null); int had; prefs.PlaySeconds.TryGetValue(k, out had);
                if (e.Minutes * 60 > had) { prefs.PlaySeconds[k] = e.Minutes * 60; changed++; }
                if (e.LastUnix > 0 && !prefs.LastPlayed.ContainsKey(k)) prefs.LastPlayed[k] = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddSeconds(e.LastUnix).Ticks;
            }
            if (changed > 0) { prefs.Save(); Paths.Trace("steam play time: " + changed + " packs filled in"); settingsDirty = true; }
        }
        void ApplyTvMode()
        {
            // like ApplyZoom, without changing the window's size: the same window, laid out bigger
            if (layerSave != null) { BeginInvoke(new Action(ApplyTvMode)); return; }
            if (fullscreen) { var scr = Screen.FromControl(this).Bounds; FitView(scr.Width, scr.Height); }
            else FitView(ClientSize.Width, ClientSize.Height);
            if (bgSharp != null) { bgSharp.Dispose(); bgSharp = null; }
            iconRects = null; toolCacheKey = null; panelSnapStale = true;
            RescaleCaches(); RelayoutWidth(); fittedSize = ClientSize;
            if (!Detail) WarmTiles(150);
            LayoutTextBoxes(); RepaintAll();
            heavyAt = clock.Elapsed.TotalMilliseconds; FullFor(600); Invalidate();
        }
        int MinH { get { return (int)Math.Floor(640 / ZoomEff); } }
        // while an edge is dragged with the graphics card on: everything keeps the size its pictures were made at,
        // the card stretches the frame to the window (rf), and the layout fills the new shape at every step
        void FitViewKeep(int cw, int ch, float keep)
        {
            if (cw < 50 || ch < 50) return;
            rf = Math.Max(0.2f, Math.Min(cw / (float)W, ch / 640f) * ZoomEff / keep);
            scale = keep;
            float cwR = cw / rf, chR = ch / rf;
            H = Math.Max(MinH, (int)Math.Floor(chR / scale));
            offX = (float)Math.Floor((cwR - W * scale) / 2); offY = 0;
            EX = offX / scale;
            Draw.Scale = scale;
        }
        void FitView(int cw, int ch, bool live)
        {
            if (cw < 50 || ch < 50) return;
            scale = Math.Min(cw / (float)W, ch / 640f) * ZoomEff;
            // while dragging, the size moves in small steps, so most steps reuse the text and pictures already made
            // (remaking all of them at every step is what let the new edge show black)
            if (live) scale = Math.Max(0.3f, (float)Math.Floor(scale / 0.04f) * 0.04f);
            // full screen is drawn at full size (sharp). With JBPL_FASTFULL=1 it is drawn smaller and the card stretches it (smoother, softer)
            // (most of the time goes into drawing pixels, and this draws about half as many)
            rf = 1f;
            float cwR = cw / rf, chR = ch / rf;
            H = Math.Max(MinH, (int)Math.Floor(chR / scale));
            offX = (float)Math.Floor((cwR - W * scale) / 2); offY = 0;
            EX = offX / scale; // all of the extra width is used
            Draw.Scale = scale;
        }
        Size fittedSize; // the window size everything was last made for
        void ApplyResize()
        {
            if (fullscreen || WindowState == FormWindowState.Minimized || ClientSize.Width < 50) return;
            // back to a window after the text size was changed while maximized: the window grows (or shrinks) for it now
            if (WindowState == FormWindowState.Normal && winGrowFor != prefs.TextSize) { try { FitWindowToTextSize(); } catch (Exception ex) { Paths.Log(ex, "fit window"); } }
            if (ClientSize == fittedSize) return; // nothing really changed (Windows sends sizes while the window opens): no remaking, no hitch
            fittedSize = ClientSize;
            Paths.Trace("window resized to " + ClientSize.Width + "x" + ClientSize.Height);
            FitView(ClientSize.Width, ClientSize.Height);
            iconRects = null; toolCacheKey = null;
            RescaleCaches(); RelayoutWidth(); if (!Detail) WarmTiles(150); FullFor(500); Invalidate();
        }
        // while an edge is being dragged: everything follows the window at once; the tile pictures are stretched
        // until the edge stops, then remade sharp at the new size
        bool inSizeMove, sizeMoveLoop; Bitmap sizeSnap; float dragScale = 1f;
        // dragged by the header and let go at a screen edge: the top makes it full screen, the left or right side
        // gives it that half of the screen (like Windows snapping, done by the launcher itself)
        void EdgeSnap()
        {
            if (IsDisposed || fullscreen || SnapOn) return;
            try
            {
                var cur = Cursor.Position; var scr = Screen.FromPoint(cur); var b = scr.Bounds; var wa = scr.WorkingArea;
                Paths.Trace("drag ended at " + cur.X + "," + cur.Y + " on a " + b.Width + "x" + b.Height + " screen");
                if (cur.Y <= b.Top + 6) { SetFullscreen(true); return; }
                if (cur.X <= b.Left + 6 || cur.X >= b.Right - 7)
                {
                    bool left = cur.X <= b.Left + 6;
                    var half = new Rectangle(left ? wa.X : wa.X + wa.Width / 2, wa.Y, wa.Width / 2, wa.Height);
                    Bounds = half; // OnResize fits the layout to the new shape
                }
            }
            catch (Exception ex) { Paths.Log(ex, "edge snap"); }
        }
        void MakeSizeSnap()
        {
            try
            {
                if (sizeSnap != null) { sizeSnap.Dispose(); sizeSnap = null; }
                int w = Math.Max(1, ClientSize.Width), h = Math.Max(1, ClientSize.Height);
                var bm = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
                using (var g = Gfx.Open(bm))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = TextRenderingHint.AntiAlias;
                    g.InterpolationMode = InterpolationMode.Bilinear; g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    g.Clear(C.Bg); ApplyView(g); RenderScene(g);
                }
                sizeSnap = bm;
            }
            catch (Exception ex) { Paths.Log(ex, "size snapshot"); sizeSnap = null; }
        }
        double lastLiveResize;
        void LiveResize()
        {
            if (fullscreen || WindowState != FormWindowState.Normal || ClientSize.Width < 50) return;
            float old = scale;
            FitView(ClientSize.Width, ClientSize.Height, true);
            iconRects = null; toolCacheKey = null;
            if (Math.Abs(scale - old) > 0.001f) RescaleCaches(false);
            else
            {
                // same size of everything, only more or less room: just the width-wide pictures are remade
                if (toolCache != null) { toolCache.Dispose(); toolCache = null; }
                DropLayers(); LayoutTextBoxes();
            }
            RelayoutWidth();
            forceFull = true; FullFor(300); Invalidate(); Update();
        }
        // the window can be resized by dragging its edges (it has no Windows frame of its own)
        protected override void WndProc(ref Message m)
        {
            // newly uncovered window area is filled with the launcher color right away (Windows showed black there
            // until the next frame was drawn)
            // no visible frame or title bar: the whole window is the launcher's own picture
            if (SnapOn && m.Msg == 0x83 && m.WParam != IntPtr.Zero) { m.Result = IntPtr.Zero; return; }
            // the exact spots to redraw (a few confetti pieces, a bulb...), not just one box around all of them
            if (m.Msg == 0x0F && dibOn)
            {
                try
                {
                    IntPtr rg = Native.CreateRectRgn(0, 0, 0, 0);
                    if (Native.GetUpdateRgn(Handle, rg, false) > 1) { if (paintRgn != null) paintRgn.Dispose(); paintRgn = Region.FromHrgn(rg); }
                    Native.DeleteObject(rg);
                }
                catch { paintRgn = null; }
            }
            // WM_ENTERSIZEMOVE also comes when the window is only being moved: nothing changes until its size does
            if (m.Msg == 0x231 && !fullscreen) sizeMoveLoop = true;
            if (m.Msg == 0x232) sizeMoveLoop = false; // (edge snapping runs right after the header drag, see EdgeSnap)
            if (m.Msg == 0x232 && inSizeMove) // WM_EXITSIZEMOVE: the edge is let go, everything is made sharp at the final size
            {
                inSizeMove = false; if (sizeSnap != null) { sizeSnap.Dispose(); sizeSnap = null; }
                if (resizeTimer != null) resizeTimer.Stop();
                ApplyResize();
            }
            if (m.Msg == 0x14 && inSizeMove && card == null && !fullscreen && IsHandleCreated) // only mid-drag: at other times it flashed a bare purple screen before each frame
            {
                try { using (var g = Graphics.FromHdc(m.WParam)) g.Clear(C.Bg); m.Result = (IntPtr)1; return; } catch { }
            }
            base.WndProc(ref m);
            if (m.Msg == 0x84 && !fullscreen && WindowState == FormWindowState.Normal && (int)m.Result == 1) // WM_NCHITTEST on the client area
            {
                int lp = m.LParam.ToInt32(); var pt = PointToClient(new Point((short)(lp & 0xFFFF), (short)((lp >> 16) & 0xFFFF)));
                int b = Math.Max(5, (int)(6 * baseScale)); bool l = pt.X < b, r = pt.X >= ClientSize.Width - b, t = pt.Y < b, bo = pt.Y >= ClientSize.Height - b;
                int hit = t && l ? 13 : t && r ? 14 : bo && l ? 16 : bo && r ? 17 : l ? 10 : r ? 11 : t ? 12 : bo ? 15 : 0;
                if (hit != 0) m.Result = (IntPtr)hit;
            }
        }
        static readonly bool SnapOn = Type.GetType("Mono.Runtime") == null && Environment.GetEnvironmentVariable("JBPL_SNAP") == "1"; // Windows' own snapping (needs a hidden frame, which cut off the footer): off; the launcher snaps by itself instead (see EdgeSnap)
        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            // dragged to the top edge (or the title area double-clicked): Windows maximizes it, which here means full screen
            if (WindowState == FormWindowState.Maximized && !fullscreen && IsHandleCreated)
            {
                BeginInvoke((Action)(() => { if (IsDisposed || fullscreen) return; sizingSelf = true; WindowState = FormWindowState.Normal; sizingSelf = false; SetFullscreen(true); }));
                return;
            }
            if (sizeMoveLoop && !inSizeMove && !fullscreen && IsHandleCreated && !sizingSelf) { inSizeMove = true; dragScale = scale; if (card == null) MakeSizeSnap(); } // an edge really is being dragged
            if (inSizeMove && !fullscreen && IsHandleCreated && card != null)
            {
                // with the graphics card: the real launcher at every step of the drag, laid out for the new shape
                // and stretched by the card (no still picture). It is made sharp at the new size when the edge is let go.
                float oldEx = EX;
                FitViewKeep(ClientSize.Width, ClientSize.Height, dragScale);
                RelayoutWidth(); LayoutTextBoxes(); // the text boxes are real windows: they follow every step
                if (Math.Abs(EX - oldEx) > 0.5f) { if (headerBg != null) { headerBg.Dispose(); headerBg = null; } if (headerStripes != null) { headerStripes.Dispose(); headerStripes = null; } iconRects = null; toolCacheKey = null; if (toolCache != null) { toolCache.Dispose(); toolCache = null; } }
                forceFull = true; FullFor(300); Invalidate(); Update();
                return;
            }
            if (inSizeMove && !fullscreen && IsHandleCreated)
            {
                // Windows waits for each step of the drag to be drawn; anything slow leaves black there. So every step
                // shows the last picture at once (instant), and the real layout is redone a few times a second
                double nowS = clock.Elapsed.TotalMilliseconds;
                if (nowS - lastLiveResize > 140) { lastLiveResize = nowS; LiveResize(); MakeSizeSnap(); }
                Invalidate(); Update();
                return;
            }
            if (!sizingSelf && !fullscreen && IsHandleCreated && WindowState == FormWindowState.Normal)
            {
                double nowR = clock.Elapsed.TotalMilliseconds;
                lastLiveResize = nowR; LiveResize(); // drawn at every step of the drag, so the new edge never shows black
                if (resizeTimer == null) { resizeTimer = new System.Windows.Forms.Timer { Interval = 180 }; resizeTimer.Tick += delegate { resizeTimer.Stop(); ApplyResize(); }; }
                resizeTimer.Stop(); resizeTimer.Start(); // once the edge stops moving for a moment, sharp pictures
            }
            bool m = WindowState == FormWindowState.Minimized;
            if (m && !isMinimized) TrimMemory("minimized");
            isMinimized = m;
        }

        // Gives memory back while nobody is looking (minimized, or a game is running): the ready-made pictures
        // are dropped (they are remade as needed) and Windows is told it may take back the unused pages.
        [DllImport("kernel32.dll")] static extern bool SetProcessWorkingSetSize(IntPtr proc, IntPtr min, IntPtr max);
        void TrimMemory(string why)
        {
            try
            {
                foreach (var b in drawCache.Values) b.Dispose(); drawCache.Clear();
                foreach (var b in thumbs.Values) b.Dispose(); thumbs.Clear();
                foreach (var b in coverArt.Values) b.Dispose(); coverArt.Clear();
                foreach (var b in coverSmall.Values) if (b != null) b.Dispose(); coverSmall.Clear();
                ClearArtSources();
                ClearHeroWalls();
                if (backdropTex != null) { backdropTex.Dispose(); backdropTex = null; backdropKey = null; }
                if (decorStrip != null) { decorStrip.Dispose(); decorStrip = null; decorStripKey = null; }
                if (panelSnap != null) { panelSnap.Dispose(); panelSnap = null; panelSnapStale = true; }
                FreeThemePics();
                ClearBanks();
                if (card != null) card.PurgeCache();
                GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect();
                if (!IsMono) SetProcessWorkingSetSize(Process.GetCurrentProcess().Handle, (IntPtr)(-1), (IntPtr)(-1));
                Paths.Trace("memory trimmed (" + why + ")");
            }
            catch (Exception ex) { Paths.Log(ex, "trim memory"); }
        }

        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                cp.Style |= 0x00020000;        // WS_MINIMIZEBOX: taskbar click minimizes and restores
                // a sizing frame, caption and maximize box, all hidden (see WM_NCCALCSIZE): they are what lets Windows
                // snap the window when it is dragged to a screen edge (top: full screen here, sides: half the screen)
                if (SnapOn) cp.Style |= 0x00040000 | 0x00C00000 | 0x00010000;
                cp.ClassStyle |= 0x00020000;   // CS_DROPSHADOW
                return cp;
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            MainHwnd = Handle;
            // Hardware acceleration is on by default whenever there is a graphics card. Turned off in Settings, it stays
            // off until turned on again. A start that stops in its first seconds while drawing on the card (a crash, or
            // Windows ending the process) counts as a strike. One can be a fluke, so it is only turned off after four in a
            // row, and remembered then (Settings or Ctrl+Shift+G turn it back on). A start that runs fine clears them
            string cardMark = Path.Combine(Paths.Data, "drawing-on-card.check");
            cardMarkPath = cardMark;
            try
            {
                // the mark names the copy of the launcher that wrote it: a copy still running (opened twice by a double
                // click, or a second window) is not a crash and counts for nothing
                bool otherRunning = false;
                if (File.Exists(cardMark))
                {
                    try
                    {
                        var parts = File.ReadAllText(cardMark).Split('|');
                        int pid; if (parts.Length > 1 && int.TryParse(parts[0], out pid) && pid != Process.GetCurrentProcess().Id)
                            using (var other = Process.GetProcessById(pid)) otherRunning = !other.HasExited && other.ProcessName == Process.GetCurrentProcess().ProcessName;
                    }
                    catch { } // gone, or not readable: an old mark
                }
                if (File.Exists(cardMark) && otherRunning) Paths.Trace("another copy of the launcher is drawing on the graphics card: not counted as a crash");
                else if (File.Exists(cardMark))
                {
                    File.Delete(cardMark); prefs.CardStrikes++;
                    if (prefs.CardStrikes >= 4) { prefs.NoCard = true; prefs.CardStrikes = 0; cardAutoOff = true; Paths.Trace("four starts in a row stopped while drawing on the graphics card: hardware acceleration turned off"); }
                    else Paths.Trace("the last start stopped while drawing on the graphics card (" + prefs.CardStrikes + " of 4 before hardware acceleration is turned off)");
                    prefs.Save();
                }
            }
            catch { }
            if (prefs.NoCard) Paths.Trace("hardware acceleration is off (Settings): the processor draws");
            if (dibOn && !prefs.NoCard && Environment.GetEnvironmentVariable("JBPL_NOD2D") != "1" && Environment.GetEnvironmentVariable("JBPL_CPUDRAW") != "1")
            {
                try { File.WriteAllText(cardMark, Process.GetCurrentProcess().Id + "|drawing on the graphics card started " + DateTime.Now); } catch { }
                var markTimer = new Timer { Interval = 6000 };
                markTimer.Tick += delegate
                {
                    markTimer.Stop(); markTimer.Dispose(); try { File.Delete(cardMark); } catch { } // it worked for a few seconds: fine
                    if (prefs.CardStrikes != 0) { prefs.CardStrikes = 0; prefs.Save(); }
                };
                markTimer.Start();
                // everything is drawn by the graphics card (Direct2D); the processor only decides what goes where
                card = new D2DCore(Handle);
                if (card.Ok)
                {
                    var swp = Stopwatch.StartNew();
                    GpuWarm.Wait(1500); // the driver is already starting on its own thread
                    card.Prepare(ClientSize.Width, ClientSize.Height);
                    GpuWarm.Done();
                    Paths.Trace("drawing with Direct2D on the " + card.Kind + " (ready before showing, " + swp.ElapsedMilliseconds + " ms)");
                }
                if (!card.Ok) { Paths.Trace("no graphics card for drawing (" + card.Why + "): hardware acceleration off"); card.Dispose(); card = null; noGpu = true; }
            }
            try { int round = 2; Native.DwmSetWindowAttribute(Handle, 33, ref round, 4); } catch { } // Windows 11 rounded corners
        }

        // the tile pictures on screen are made right away (up to a time limit), so the next frames are quick ones
        FontFamily famBlack, famHeavy, famBold, famMed;
        // the fonts, with reading text (captions, descriptions, notes) made bigger for the Text size setting
        float textK = 1; // how much bigger reading text is (Text size setting)
        static readonly int[] TextSizeAt = { 3, 0, 1, 2 }; // the Text size buttons, left to right: Tiny, Normal, Big, Chonky
        void MakeFonts(int size)
        {
            FontFamily black = famBlack, heavy = famHeavy, bold = famBold, med = famMed;
            const string fb = "Segoe UI";
            // reading text grows the most; titles, buttons, filters, badges and the search box grow a bit less
            // (they sit in fixed shapes). The big JACKBOX title in the header is the logo and stays as it is.
            // 3 is Small (added after the others, so older settings files keep their meaning): everything a little smaller,
            // for a monitor at arm's length; not so small that the captions get hard to read
            float k = size == 2 ? 1.25f : size == 1 ? 1.12f : size == 3 ? 0.9f : 1f;
            float u = size == 2 ? 1.16f : size == 1 ? 1.08f : size == 3 ? 0.92f : 1f;
            textK = k;
            fTitle = new TF(black, fb, 30, FontStyle.Bold); // the big title (30: between the older smaller one and a 32 that felt too big)
            fCaption = Mk(heavy, 15, k, FontStyle.Bold);
            fCaption2 = Mk(med, 12, k, FontStyle.Regular);
            fDetailTitle = Mk(black, 30, u, FontStyle.Bold);
            fDesc = Mk(med, 16, k, FontStyle.Regular);
            fLabel = Mk(heavy, 13, u, FontStyle.Bold);
            fNum = Mk(black, 14, u, FontStyle.Bold);
            fChip = Mk(bold, 16, u, FontStyle.Bold);
            fChipDesc = Mk(med, 13, k, FontStyle.Regular);
            fPlay = Mk(black, 28, u, FontStyle.Bold);
            fPlaySmall = Mk(black, 21, u, FontStyle.Bold);
            fTool = Mk(heavy, 12.5f, u, FontStyle.Bold);
            fSmall = Mk(med, 14, k, FontStyle.Regular);
            fBadge = Mk(heavy, 11.5f, u, FontStyle.Bold);
            fIcon = Mk(heavy, 10.5f, u, FontStyle.Bold);
            fIconS = Mk(heavy, 9.5f, u, FontStyle.Bold); fIconXS = Mk(heavy, 9f, u, FontStyle.Bold); // the category names when their row is tight
            fOverline = new TF(heavy, fb, 11.5f, FontStyle.Bold);
            fSearch = Mk(bold, 15, k, FontStyle.Bold); // the search field, as in v1.0.0: bold Supria
            sTitle = fTitle; sDetailTitle = fDetailTitle; sLabel = fLabel; sOverline = fOverline; sPlay = fPlay; sPlaySmall = fPlaySmall; headU = u; headMade = null;
            HeadFonts();
        }
        // the theme's own lettering for the title and headings. Each font is sized so the title takes about the same width
        // as it does in Supria (pixel fonts are far wider, handwriting narrower), and keeps Supria's line height, so every
        // layout that was fitted to Supria still fits and stays vertically centered
        FontFamily headFam, titleFam; string headFor, headMade; float headU = 1f;
        TF sTitle, sDetailTitle, sLabel, sOverline, sPlay, sPlaySmall; // the Supria ones, put back for themes without their own font
        void HeadFonts()
        {
            if (sTitle == null) return;
            string want = C.Cur != null ? C.Cur.HeadFont + "/" + C.Cur.TitleFont : null;
            if (want == "/") want = null;
            if (want == headMade) return;
            if (headMade != null) foreach (var t in new[] { fTitle, fDetailTitle, fLabel, fOverline, fPlay, fPlaySmall }) { if (t == sTitle || t == sDetailTitle || t == sLabel || t == sOverline || t == sPlay || t == sPlaySmall) continue; if (t.Small != null) t.Small.Dispose(); t.Dispose(); } // the Supria ones are kept
            headMade = want;
            fTitle = sTitle; fDetailTitle = sDetailTitle; fLabel = sLabel; fOverline = sOverline; fPlay = sPlay; fPlaySmall = sPlaySmall;
            if (want != headFor)
            {
                headFor = want; headFam = null; titleFam = null;
                if (C.Cur.HeadFont != null) foreach (var n in C.Cur.HeadFont.Split('|')) { headFam = Fam(n); if (headFam != null) break; }
                if (C.Cur.TitleFont != null) foreach (var n in C.Cur.TitleFont.Split('|')) { titleFam = Fam(n); if (titleFam != null) break; }
            }
            if (headFam == null && titleFam == null) { headMade = null; return; }
            TF.PreferBold = C.Cur.HeadBold;
            try { MakeHeads(); } finally { TF.PreferBold = false; }
        }
        void MakeHeads()
        {
            if (headFam == null) { fTitle = Head(titleFam, 30, 1f, WidthK(titleFam)); return; } // only the title has its own lettering
            float u = headU, kw = WidthK(headFam);
            // a title font of its own is left at full size: the header shrinks the title to the room it has (TitleK)
            float ts = C.Cur.TitleScale;
            fTitle = C.Cur.TitleFont == "Supria" ? sTitle : titleFam != null ? Head(titleFam, 30 * ts, 1f, 1f) : Head(headFam, 30 * ts, 1f, TitleGrow(kw));
            fDetailTitle = Head(headFam, 30, u, kw);
            fLabel = Head(headFam, 13, u, Math.Max(kw, 0.7f)); // small text cannot shrink as far and stay readable
            float overMul = C.Cur.Aero ? (1f + (ts - 1f) * 0.4f) : 1f;
            fOverline = Head(headFam, 11.5f * overMul, 1f, Math.Max(kw, 0.7f));
            fPlay = Head(headFam, 28, u, kw);          // the word PLAY on the big button
            fPlaySmall = Head(headFam, 21, u, kw);
        }
        // the big title. A monospaced theme font (Blocks) gives a narrow letter like I as much room as a W, which leaves
        // uneven gaps, so there each letter is placed by its ink: the same gap after every letter, and a narrower space
        float TitleW(TF tf, string s)
        {
            if (!C.Cur.TitleByInk) return Draw.W(null, tf, s);
            float w = 0, gap = tf.P.Size * 0.12f;
            foreach (var ch in s) w += ch == ' ' ? tf.P.Size * 0.42f : Draw.InkSpan(tf, ch.ToString()).Y - Draw.InkSpan(tf, ch.ToString()).X + gap;
            return w - gap;
        }
        void TitleTxt(Gfx g, string s, Color c, float x, float y)
        {
            if (!C.Cur.TitleByInk) { Draw.Txt(g, fTitle, s, c, x, y); return; }
            float gap = fTitle.P.Size * 0.12f;
            foreach (var ch in s)
            {
                if (ch == ' ') { x += fTitle.P.Size * 0.42f; continue; }
                string cs = ch.ToString(); var sp = Draw.InkSpan(fTitle, cs);
                Draw.Txt(g, fTitle, cs, c, x - sp.X, y);
                x += sp.Y - sp.X + gap;
            }
        }
        // a wide font (a pixel font like Press Start 2P) matched to Supria's width comes out with short letters. The title
        // may grow past that width into the free room before the search field (up to 35% more), so its letters keep
        // some height. A font as narrow as Supria or narrower is left alone
        float TitleGrow(float kw)
        {
            if (kw >= 1f || sTitle == null) return kw;
            float supW = Draw.W(null, sTitle, "THE JACKBOX PARTY PACK");
            float room = SearchR0.X - 14 - (TitleX + EX) - 8;
            float grow = Math.Max(1f, Math.Min(1.35f, room / Math.Max(1f, supW)));
            return Math.Min(1f, kw * grow);
        }
        // how much a font is scaled so the title is as wide as it is in Supria (cached per family so ThemeFont never re-measures)
        readonly Dictionary<string, float> widthKCache = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);
        float WidthK(FontFamily fam)
        {
            if (fam == null) return 1f;
            float kw;
            if (widthKCache.TryGetValue(fam.Name, out kw)) return kw;
            const string sample = "THE JACKBOX PARTY PACK";
            using (var a = new TF(famBlack, "Segoe UI", 32, FontStyle.Bold))
            using (var b = new TF(fam, "Segoe UI", 32, FontStyle.Regular))
                kw = Draw.W(null, a, sample) / Math.Max(1f, Draw.W(null, b, sample));
            kw = Math.Max(0.5f, Math.Min(1.2f, kw));
            widthKCache[fam.Name] = kw;
            return kw;
        }
        static TF Head(FontFamily fam, float px, float k, float kw)
        {
            var t = new TF(fam, "Segoe UI", px * k * kw, FontStyle.Bold) { LineH = px * k * 1.25f };
            if (k > 1) t.Small = new TF(fam, "Segoe UI", px * kw, FontStyle.Bold) { LineH = px * 1.25f };
            return t;
        }
        static TF Mk(FontFamily fam, float px, float k, FontStyle st)
        {
            var t = new TF(fam, "Segoe UI", px * k, st);
            if (k > 1) t.Small = new TF(fam, "Segoe UI", px, st); // the fallback where bigger text does not fit (small text always fits)
            return t;
        }
        void WarmTiles(int maxMs)
        {
            if (layerSave != null) { InMain(() => WarmTiles(maxMs)); return; }
            try
            {
                var sw0 = Stopwatch.StartNew(); int made = 0;
                foreach (int i in visible.ToList())
                {
                    if (sw0.ElapsedMilliseconds > maxMs || made >= 30) break;
                    buildsThisFrame = 0;
                    if (items[i].G != null) GameTileImage(items[i]); else TileImage(items[i].P);
                    made++;
                }
                buildsThisFrame = 0;
                Paths.Trace("tiles ready: " + made + " in " + sw0.ElapsedMilliseconds + " ms");
            }
            catch (Exception ex) { Paths.Log(ex, "warm tiles"); }
        }
        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            Paths.Trace("launcher shown");
            if (!prefs.NoUpdateCheck)
                new System.Threading.Thread(() =>
                {
                    System.Threading.Thread.Sleep(4000); // after the start has settled
                    if (!GameList.Fetch()) return;
                    try { BeginInvoke(new Action(() => { int before = packs.Length; RebuildPacks(false); int added = packs.Length - before; ShowToast(added > 0 ? "Game list updated: " + added + (added == 1 ? " new pack" : " new packs") + " known" : "Game list updated to " + GameList.Version); })); } catch { }
                }) { IsBackground = true, Name = "game list" }.Start();
            // Steam's own play time fills in the packs' totals (only upward), read off the UI thread
            new System.Threading.Thread(() =>
            {
                System.Threading.Thread.Sleep(2500);
                Dictionary<string, SteamPlaytime.Entry> st; try { st = SteamPlaytime.Read(); } catch (Exception ex) { Paths.Log(ex, "steam play time"); return; }
                if (st.Count == 0) return;
                try { BeginInvoke(new Action(() => ApplySteamPlaytime(st))); } catch { }
            }) { IsBackground = true, Name = "steam play time" }.Start();
            if (prefs.Discord) { var td = new Timer { Interval = 3000 }; td.Tick += delegate { td.Stop(); td.Dispose(); LauncherPresence(); }; td.Start(); }
            if (prefs.PhoneRemote) try { ApplyPhoneRemote(); } catch (Exception ex) { Paths.Log(ex, "phone remote"); }
            if (HasArg("--updated")) // a few seconds of drawing frames is the proof the new version works
            {
                var tu = new Timer { Interval = 5000 };
                tu.Tick += delegate { tu.Stop(); tu.Dispose(); SayUpdateStarted(); Paths.Trace("update: this version started fine"); };
                tu.Start();
            }
            if (HasArg("--rolledback"))
            {
                string v = ""; try { v = File.ReadAllText(UpdateFailedFile).Trim(); } catch { }
                var tr = new Timer { Interval = 2500 };
                tr.Tick += delegate { tr.Stop(); tr.Dispose(); ShowToast("The update" + (v.Length > 0 ? " to " + v : "") + " did not start, so this version was put back"); };
                tr.Start();
            }
            if (cardAutoOff) // said once, so it never looks like it turned itself off for no reason
            {
                var tt = new Timer { Interval = 2500 };
                tt.Tick += delegate { tt.Stop(); tt.Dispose(); ShowToast("Hardware acceleration is off: the last 4 starts stopped early. Settings, General turns it back on"); };
                tt.Start();
            }
            // full screen first (still invisible), so everything below is made at the size players will see
            if (prefs.StartScreen == 1 || (prefs.StartScreen == 0 && prefs.Fullscreen)) { prefs.Fullscreen = false; SetFullscreen(true); }
            else if (ClientSize.Width > 50 && ClientSize.Height > 50 && ZoomK > 1f && WindowState == FormWindowState.Normal && FitWindowToTextSize())
            {
                // a bigger text size: the window opens bigger by as much (still invisible here), laid out as at Normal
                Paths.Trace("window grown to " + ClientSize.Width + "x" + ClientSize.Height + " for the text size");
                FitView(ClientSize.Width, ClientSize.Height);
                iconRects = null; toolCacheKey = null; RescaleCaches(); RelayoutWidth();
            }
            else if (ClientSize.Width > 50 && ClientSize.Height > 50 && (ZoomK != 1f || tvOn || Math.Abs(ClientSize.Width - W * scale) > 1 || Math.Abs(ClientSize.Height - H * scale) > 1))
            {
                // the window Windows actually made is not quite the size asked for (its hidden frame for snapping
                // can change it): fit the layout to the real window, so nothing (like the footer) ends up cut off
                Paths.Trace("window is " + ClientSize.Width + "x" + ClientSize.Height + ", expected " + (int)(W * scale) + "x" + (int)(H * scale) + ": fitting");
                FitView(ClientSize.Width, ClientSize.Height);
                iconRects = null; toolCacheKey = null; RescaleCaches(); RelayoutWidth();
            }
            // the first screen's tile pictures are made now, while the window is still see-through, so the opening
            // animation runs smoothly from its first frame instead of stalling while tiles are made one by one
            WarmTiles(700);
            fittedSize = ClientSize;
            // draw the whole launcher twice while still invisible: the header, toolbar and background pictures are
            // made now, so the first frames players see are quick ones (no frozen background while they are built)
            try
            {
                var sw1 = Stopwatch.StartNew();
                shownAt = clock.Elapsed.TotalMilliseconds - 2000; introBase = 0; // everything in its finished state for these
                for (int k = 0; k < 2; k++) { forceFull = true; Invalidate(); Update(); }
                Paths.Trace("first frames drawn unseen in " + sw1.ElapsedMilliseconds + " ms");
            }
            catch (Exception ex) { Paths.Log(ex, "warm frames"); }
            if (SplashGate != null && !SplashGate.WaitOne(0))
            {
                // ready, but the splash is still playing: stay invisible until it ends, then fade in at once
                waitingSplash = true; shownAt = -1; introBase = 1e12; appear = 0f;
                var wt = new Timer { Interval = 15 };
                wt.Tick += delegate
                {
                    if (!SplashGate.WaitOne(0) && !SplashLeaving.WaitOne(0))
                    {
                        PrewarmThemesStep(true); // build theme previews & swatches while the splash plays (0 ms added to startup)
                        return;
                    }
                    wt.Stop(); wt.Dispose();
                    waitingSplash = false;
                    BeginOpening();
                    try { Activate(); } catch { }
                };
                wt.Start();
                return;
            }
            BeginOpening();
        }

        void BeginOpening()
        {
            // the clock starts over here, and the opening counts from this same moment
            // (counted from the restart, not from the original start, or the wait would be repeated behind a bare background)
            clock.Restart(); lastMs = 0;
            shownAt = 0;
            introBase = 0;               // the tiles start dropping in as the window fades in
            appear = 0f;                 // the fade starts now too
            // the picture kept from the warm-up frames shows the finished launcher; draw the very first opening frame
            // into it now, while still see-through, so the fade-in does not flash the finished screen first
            try { forceFull = true; Invalidate(); Update(); } catch { }
            FullFor(1500);
            // safety net: whatever happens, the window is fully visible after 1.5 seconds
            var safety = new Timer { Interval = 1500 };
            safety.Tick += delegate
            {
                safety.Stop(); safety.Dispose();
                if (!closing && appear < 1f) { appear = 1f; EndSeeThrough(); Paths.Trace("fade-in safety net used"); }
            };
            safety.Start();
            StartArtImport(null, false);
            CheckNewPacks();
            { var mt = new Timer { Interval = 1700 }; mt.Tick += delegate { mt.Stop(); mt.Dispose(); try { music.Open(); if (!HasMusic) { LayoutHeaderButtons(); DropLayers(); toolCacheKey = null; FullFor(300); Invalidate(); Paths.Trace("music could not be opened"); } } catch { } }; mt.Start(); } // after the opening animation
            CreateGuyWindow();
            StartPacing();
            Activate();
            // backup: if another app still ended up in front, lift the launcher above it anyway
            if (!IsMono && !Native.OursInFront()) { try { TopMost = true; TopMost = false; BringToFront(); Activate(); Native.SetForegroundWindow(Handle); } catch { } }
        }

        // ---------- fonts ----------
        void LoadSupria()
        {
            try
            {
                string dir = Paths.Fonts;
                // the theme heading fonts are embedded as head_<file>.ttf; written out next to Supria the same way
                var names = new List<string>();
                foreach (var w in new[] { "Medium", "Bold", "Heavy", "Black" }) names.Add("supria_" + w + ".ttf");
                foreach (var r in Assembly.GetExecutingAssembly().GetManifestResourceNames()) if (r.StartsWith("head_")) names.Add(r);
                foreach (var res in names)
                {
                    using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream(res))
                    {
                        if (s == null) continue;
                        string f = Path.Combine(dir, res);
                        if (!File.Exists(f) || new FileInfo(f).Length != s.Length)
                        {
                            try { using (var o = File.Create(f)) s.CopyTo(o); } catch { }
                        }
                        try { pfc.AddFontFile(f); } catch { }
                        if (res.StartsWith("supria_")) RegisterForGdi(f);
                    }
                }
            }
            catch { }
        }

        [DllImport("gdi32.dll", CharSet = CharSet.Unicode)] static extern int AddFontResourceEx(string file, uint fl, IntPtr res);
        // the real Windows text boxes draw with GDI, which only sees fonts registered with it, so the Supria files are
        // registered for this process only (FR_PRIVATE): nothing is installed and nothing is left behind
        static void RegisterForGdi(string file) { try { AddFontResourceEx(file, 0x10, IntPtr.Zero); } catch { } }
        Font BoxFont(float pt)
        {
            try { if (famMed != null) return new Font(famMed, pt, FontStyle.Regular, GraphicsUnit.Point); } catch { }
            return new Font("Segoe UI", pt, FontStyle.Regular, GraphicsUnit.Point);
        }
        FontFamily Fam(string name)
        {
            if (Environment.GetEnvironmentVariable("JBPL_SYSTEM_FONTS") == "1")
            {
                try { var sys = new FontFamily(name); if (sys.Name.Equals(name, StringComparison.OrdinalIgnoreCase)) return sys; } catch { }
            }
            foreach (var f in pfc.Families) if (f.Name.Equals(name, StringComparison.OrdinalIgnoreCase)) return f;
            // a font that comes with Windows (the Windows theme letters in Segoe UI, like Windows itself)
            try { var sys = new FontFamily(name); if (sys.Name.Equals(name, StringComparison.OrdinalIgnoreCase)) return sys; } catch { }
            return null;
        }

        // the folder that holds the pack folders: next to the launcher, or the one picked in Settings (like .\games)
        string GamesDir { get { try { return string.IsNullOrEmpty(prefs.GamesFolder) ? baseDir : Path.GetFullPath(Path.Combine(baseDir, prefs.GamesFolder)); } catch { return baseDir; } } }
        string ExePath(Pack p)
        {
            string main = Path.Combine(Path.Combine(GamesDir, p.Folder ?? ""), p.Exe ?? "");
            if (File.Exists(main)) return main;
            // not where it was expected: wherever the finder saw the game's exe (any folder name, Steam libraries too)
            string found;
            if (p.Exe != null && foundExes.TryGetValue(Path.GetFileName(p.Exe).ToLowerInvariant(), out found) && File.Exists(found)) return found;
            return main;
        }
    }
}
