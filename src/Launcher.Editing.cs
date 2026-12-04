// Game pictures, editing in place, the game editor, and new packs from the Megapicker.

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;

namespace JackboxPartyLauncher
{
    partial class Launcher
    {
        // ---- game pictures: imported from the Megapicker, or dropped onto a game
        bool importing;
        void StartArtImport(string asar, bool userAsked)
        {
            if (importing) return;
            var names = new List<string>();
            foreach (var p in packs) foreach (var gm in p.Games) names.Add(gm.Name);
            string baseDir = AppDomain.CurrentDomain.BaseDirectory;
            importing = true;
            var th = new System.Threading.Thread(() =>
            {
                string msg = null;
                try
                {
                    string path = asar ?? MegapickerArt.FindAsar(baseDir);
                    if (path == null) { if (userAsked) msg = "No game artwork source found"; }
                    else if (userAsked || MegapickerArt.NeedsImport(path))
                    {
                        int n = MegapickerArt.Import(path, names);
                        Paths.Trace("game art import: " + n + " games");
                        if (asar != null) try { File.WriteAllText(Path.Combine(Paths.Data, "megapicker.txt"), path); } catch { }
                        msg = n > 0 ? "Added artwork for " + n + " games" : "No game pictures found in that file";
                    }
                }
                catch (Exception ex) { Paths.Log(ex, "art import"); msg = "Could not read game artwork"; }
                try
                {
                    BeginInvoke((Action)(() =>
                    {
                        importing = false;
                        if (msg != null && msg.StartsWith("Added"))
                        {
                            ClearArtSources(); LoadGameArtList(); DropTileImages();
                            MpCatalog.Load();
                            foreach (var pk in packs) foreach (var gm in pk.Games) { GameInfo.Apply(gm); gm.ApplyTags(); }
                            UpdateFilter();
                        }
                        if (msg != null) ShowToast(msg);
                        if (!CheckNewPacks()) { } // a new pack notice (if any) follows the import message
                    }));
                }
                catch { importing = false; }
            });
            th.IsBackground = true; th.Name = "art import";
            th.Start();
        }


        Game GameUnder(Point screen, out int tile)
        {
            tile = -1;
            var pt = Unscale(PointToClient(screen));
            if (settingsOpen) return null;
            if (Detail)
            {
                for (int i = 0; i < chipRects.Count && i < packs[sel].Games.Length; i++) if (chipRects[i].Contains(pt)) return packs[sel].Games[i];
                return null;
            }
            int ti = TileAt(pt);
            if (ti >= 0 && items[ti].G != null) { tile = ti; return items[ti].G; }
            return null;
        }

        // ---- edit in place: F2 (or Ctrl+E) on what the mouse points at, or hold START on what the controller highlights.
        // A pack opens in Catalog, ready to change; a game asks for its picture.
        void EditHere(bool fromPad)
        {
            if (settingsOpen || quitAsk || launching || closing) return;
            Game gm = null; Pack pk = null;
            if (Detail)
            {
                pk = packs[sel];
                int gi = fromPad ? selGame : overChip;
                if (gi >= 0 && gi < pk.Games.Length) gm = pk.Games[gi];
            }
            else
            {
                int ti = fromPad || padNav ? focusTile : hoverTile;
                if (ti < 0 || ti >= items.Length) { Sfx.Play("nope"); ShowToast("Point at a pack or a game first"); return; }
                pk = packs[items[ti].PI];
                if (items[ti].G != null) gm = items[ti].G;
            }
            if (gm != null) { OpenGameEditor(pk, gm); return; }
            if (pk == null) return;
            var e = Entries().FirstOrDefault(x => x.P == pk);
            if (e == null) return;
            OpenSettings();
            settingsTab = 0; controlsShown = false; // the boxes appear when the panel has finished opening
            BeginEdit(e.Key);
            setFocus = padNav ? "f:name" : null;
        }

        void ApplyGameEdits()
        {
            if (prefs.GameEdits == null) prefs.GameEdits = new Dictionary<string, GameEdit>();
            foreach (var p in packs)
                foreach (var g in p.Games) ApplyGameEdit(p, g);
        }
        void ApplyGameEdit(Pack p, Game g)
        {
            GameEdit e;
            bool has = prefs.GameEdits != null && prefs.GameEdits.TryGetValue(FavKey(p, g), out e) ? true : (e = null) != null;
            g.Name = has && !string.IsNullOrEmpty(e.Name) ? e.Name : g.OrigName;
            g.Desc = has && e.Desc != null ? e.Desc : g.OrigDesc;
            g.Tags = has && e.Tags != null && e.Tags.Length > 0 ? e.Tags : g.OrigTags;
            g.Genre = g.Tags.Length > 0 ? g.Tags[0] : g.Genre;
            g.PMin = has && e.PMin > 0 ? e.PMin : g.OrigPMin; g.PMax = has && e.PMax > 0 ? e.PMax : g.OrigPMax; g.Minutes = has && e.Minutes > 0 ? e.Minutes : g.OrigMinutes;
            g.Find = g.Name == g.OrigName ? g.Norm : g.Norm + "|" + Search.Norm(g.Name);
        }

        // ---- the game editor (Ctrl+E / F2 on a game, or hold START): name, picture, categories and description
        static int MinStep(int m) { return m < 60 ? 5 : m < 180 ? 15 : m < 600 ? 30 : 60; }
        Game editGame; Pack editGamePack; List<string> editTags = new List<string>(); int editPMin, editPMax, editMins;
        string editLaunch; bool editLaunchSet; // a game file chosen by hand in this edit (editLaunchSet with null: back to the scan)
        string editReturn; // opened from a pack in the Library: Save and Cancel go back there
        TextBox tbGName, tbGDesc;
        static readonly string[] EditTagList = { "Drawing", "Trivia", "Deception", "Writing", "Sound", "Puzzle", "Speaking", "Action", "Role Play", "Strategy", "Solo Play", "Team Play" };
        static RectangleF GEPicCard { get { return new RectangleF(ModalR.X + 24, ModalR.Y + 92, 330, 400); } }
        static RectangleF GEInfoCard { get { return new RectangleF(ModalR.X + 366, ModalR.Y + 92, 490, 400); } }
        static RectangleF GEPic { get { var c = GEPicCard; return new RectangleF(c.X + 16, c.Y + 36, 298, 139); } }
        static RectangleF FGName { get { var c = GEInfoCard; return new RectangleF(c.X + 16, c.Y + 34, c.Width - 32, 32); } }
        static RectangleF FGDesc { get { var c = GEInfoCard; return new RectangleF(c.X + 16, c.Y + 102, c.Width - 32, 70); } }
        static RectangleF TagR(int i)
        {
            var c = GEInfoCard; float w = (c.Width - 32 - 3 * 8) / 4;
            return new RectangleF(c.X + 16 + (i % 4) * (w + 8), c.Y + 210 + (i / 4) * 40, w, 32);
        }
        List<KeyValuePair<string, RectangleF>> GameEditButtons()
        {
            var l = new List<KeyValuePair<string, RectangleF>>();
            Action<string, RectangleF> add = (id, r) => l.Add(new KeyValuePair<string, RectangleF>(id, r));
            add("tab:1", TabR(0)); add("tab:4", TabR(1)); add("tab:0", TabR(2)); add("tab:3", TabR(3));
            add("f:gname", FGName); add("f:gdesc", FGDesc);
            for (int i = 0; i < EditTagList.Length; i++) add("ge:tag:" + i, TagR(i));
            var pc = GEPicCard;
            add("ge:pic", new RectangleF(pc.X + 16, GEPic.Bottom + 12, 145, 32));
            add("ge:nopic", new RectangleF(pc.X + 169, GEPic.Bottom + 12, 145, 32));
            // players (fewest, most) and length: small minus / plus buttons
            float sy = GEPic.Bottom + 104;
            add("ge:pmin-", new RectangleF(pc.X + 110, sy, 24, 24)); add("ge:pmin+", new RectangleF(pc.X + 166, sy, 24, 24));
            add("ge:pmax-", new RectangleF(pc.X + 222, sy, 24, 24)); add("ge:pmax+", new RectangleF(pc.X + 278, sy, 24, 24));
            add("ge:min-", new RectangleF(pc.X + 110, sy + 32, 24, 24)); add("ge:min+", new RectangleF(pc.X + 166, sy + 32, 24, 24));
            add("ge:cancel", new RectangleF(ModalR.X + 24, ModalR.Y + 508, 110, 34));
            add("ge:orig", new RectangleF(ModalR.X + 142, ModalR.Y + 508, 190, 34));
            add("ge:hide", new RectangleF(ModalR.X + 340, ModalR.Y + 508, 190, 34));
            add("ge:save", new RectangleF(ModalR.X + 856 - 200, ModalR.Y + 508, 200, 34));
            var ic = GEInfoCard;
            add("ge:folder", new RectangleF(ic.Right - 16 - 210, ic.Y + 352, 100, 30));
            add("ge:folderauto", new RectangleF(ic.Right - 16 - 100, ic.Y + 352, 100, 30));
            add("ge:srcinfo", new RectangleF(ic.X + 16 + 66, ic.Y + 333, 15, 15));
            add("ge:srcpath", new RectangleF(ic.X + 16, ic.Y + 352, ic.Width - 32 - 222, 17)); // resting on it shows the whole path
            return l;
        }

        // focus a box with the cursor at the end, no text selected (Windows selects all on first focus)
        static void FocusQuiet(TextBox tb)
        {
            tb.Focus();
            tb.SelectionStart = tb.TextLength; tb.SelectionLength = 0;
            tb.BeginInvoke((Action)(() => { if (tb.SelectionLength == tb.TextLength && tb.TextLength > 0) { tb.SelectionStart = tb.TextLength; tb.SelectionLength = 0; } }));
        }

        void OpenGameEditor(Pack p, Game g)
        {
            if (tbGName == null) return;
            // Settings opens first: opening it forgets an editor left open the last time it was closed, which would
            // otherwise forget this one too (the page then showed only its two text boxes)
            if (!settingsOpen) OpenSettings();
            editGame = g; editGamePack = p;
            editTags = new List<string>(g.Tags);
            editPMin = g.PMin > 0 ? g.PMin : 1; editPMax = g.PMax > 0 ? g.PMax : 8; editMins = g.Minutes > 0 ? g.Minutes : 15;
            tbGName.Text = g.Name; tbGDesc.Text = g.Desc ?? "";
            editLaunch = null; editLaunchSet = false;
            settingsTab = 2; settingsMsg = null; panelSnapStale = true;
            setFocus = padNav ? "f:gname" : null;
            controlsShown = false; // the text boxes appear once the panel has finished opening (no pop)
        }

        bool GameEditAction(string id)
        {
            if (settingsTab != 2 || editGame == null) return false;
            if (id == "f:gname") { OpenOsk(tbGName); return true; }
            if (id == "f:gdesc") { OpenOsk(tbGDesc); return true; }
            if (!id.StartsWith("ge:")) return false;
            var parts = id.Split(':');
            switch (parts[1])
            {
                case "tag":
                    {
                        string t = EditTagList[int.Parse(parts[2])];
                        if (editTags.Contains(t)) { if (editTags.Count > 1) editTags.Remove(t); else { Msg("A game needs at least one category.", false); return true; } }
                        else editTags.Add(t);
                        Sfx.Play("click"); return true;
                    }
                case "pic":
                    using (var d = new OpenFileDialog { Title = "Pick a picture for " + editGame.Name, Filter = "Pictures (*.png;*.jpg;*.jpeg;*.bmp)|*.png;*.jpg;*.jpeg;*.bmp" })
                        if (d.ShowDialog(this) == DialogResult.OK) { SetGameArt(editGame, d.FileName, -1); foreach (var b in coverArt.Values) b.Dispose(); coverArt.Clear();
                        foreach (var b in thumbs.Values) b.Dispose(); thumbs.Clear(); Msg("New picture saved.", true); }
                    return true;
                case "nopic":
                    {
                        int n = 0;
                        try { foreach (var f in Directory.GetFiles(Paths.GameArt)) if (Search.Norm(Path.GetFileNameWithoutExtension(f)) == editGame.Norm) { File.Delete(f); n++; } } catch (Exception ex) { Paths.Log(ex, "remove picture"); }
                        ClearArtSources(); LoadGameArtList(); DropTileImages(); foreach (var b in coverArt.Values) b.Dispose(); coverArt.Clear();
                        foreach (var b in thumbs.Values) b.Dispose(); thumbs.Clear();
                        Msg(n > 0 ? "Picture removed." : "This game has no picture to remove.", n > 0); return true;
                    }
                case "pmin-": editPMin = Math.Max(1, editPMin - 1); Sfx.Play("tick"); return true;
                case "pmin+": editPMin = Math.Min(editPMax, editPMin + 1); Sfx.Play("tick"); return true;
                case "pmax-": editPMax = Math.Max(editPMin, editPMax - 1); Sfx.Play("tick"); return true;
                case "pmax+": editPMax = Math.Min(100, editPMax + 1); Sfx.Play("tick"); return true;
                // steps grow with the length: 5 minutes up to an hour, then 15, 30, and whole hours past 10 hours
                // (3 hours is too short for added games that are not party games)
                case "min-": editMins = Math.Max(5, editMins - MinStep(editMins - 1)); Sfx.Play("tick"); return true;
                case "min+": editMins = Math.Min(100 * 60, editMins + MinStep(editMins)); Sfx.Play("tick"); return true;
                case "orig":
                    editPMin = editGame.OrigPMin > 0 ? editGame.OrigPMin : 1; editPMax = editGame.OrigPMax > 0 ? editGame.OrigPMax : 8; editMins = editGame.OrigMinutes > 0 ? editGame.OrigMinutes : 15;
                    tbGName.Text = editGame.OrigName; tbGDesc.Text = editGame.OrigDesc ?? ""; editTags = new List<string>(editGame.OrigTags);
                    Msg("Back to the original. Save to keep it.", true); return true;
                case "hide":
                    {
                        if (prefs.HiddenGames == null) prefs.HiddenGames = new List<string>();
                        string hk = FavKey(editGamePack, editGame);
                        bool now = !prefs.HiddenGames.Contains(hk);
                        if (now) prefs.HiddenGames.Add(hk); else prefs.HiddenGames.Remove(hk);
                        prefs.Save(); Sfx.Play("click");
                        if (gamesView) { RebuildItems(true); UpdateFilter(); }
                        Msg(now ? editGame.Name + " is hidden from Games. It stays on its pack's page." : editGame.Name + " shows in Games again.", true);
                        return true;
                    }
                case "cancel": editGame = null; LeaveGameEdit(); return true;
                case "folder": ChooseGameFolder(); return true;
                case "srcinfo": case "srcpath": return true; // only explain (on hover)
                case "folderauto": editLaunch = null; editLaunchSet = true; Msg("Back to automatic: the folder scan finds it.", true); return true;
                case "save": SaveGameEdit(); return true;
            }
            return true;
        }

        // the pack's folder (where its exe is) and the game's file as the pack launches it
        string PackDir(Pack p) { try { string ex = ExePath(p); return File.Exists(ex) ? Path.GetDirectoryName(Path.GetFullPath(ex)) : null; } catch { return null; } }
        string ShownLaunch()
        {
            if (editLaunchSet) return editLaunch;
            GameEdit ge; if (prefs.GameEdits != null && prefs.GameEdits.TryGetValue(FavKey(editGamePack, editGame), out ge) && !string.IsNullOrEmpty(ge.Launch)) return ge.Launch;
            return editGame.LaunchPath;
        }
        void ChooseGameFolder()
        {
            string dir = PackDir(editGamePack);
            string start = dir != null && Directory.Exists(Path.Combine(dir, "games")) ? Path.Combine(dir, "games") : dir;
            using (var d = new OpenFileDialog { Title = "Pick the game file of " + editGame.Name + ": its .swf inside the pack's games folder, or its own .exe", Filter = "Game file (*.swf;*.exe)|*.swf;*.exe", CheckFileExists = true })
            {
                try { if (start != null) d.InitialDirectory = start; } catch { }
                if (d.ShowDialog(this) != DialogResult.OK) return;
                string full = Path.GetFullPath(d.FileName);
                bool isExe = full.EndsWith(".exe", StringComparison.OrdinalIgnoreCase);
                bool inside = dir != null && full.StartsWith(dir + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
                if (!isExe && !inside) { Msg("A .swf has to be inside this pack's own folder. For a game somewhere else, pick its .exe.", false); return; }
                string nm = Path.GetFileName(full);
                if (!isExe && (nm.Equals("PauseDialog.swf", StringComparison.OrdinalIgnoreCase) || nm.Equals("platform.swf", StringComparison.OrdinalIgnoreCase)))
                { Msg("That is a helper file. Pick the .swf named like the game's folder.", false); return; }
                editLaunch = inside ? full.Substring(dir.Length + 1) : full; editLaunchSet = true; // inside the pack: kept relative, so moving the pack keeps working
                Msg((isExe ? "Starts " : "Plays ") + editLaunch + " once saved.", true);
            }
        }
        // the SOURCE line in full, when it is too long to show (null when it fits)
        string SourceFullText()
        {
            if (editGame == null) return null;
            string lp = ShownLaunch(); if (lp == null) return null;
            string full = lp;
            if (!Path.IsPathRooted(lp)) { string d = PackDir(editGamePack); if (d != null) full = Path.Combine(d, lp); }
            var ic = GEInfoCard; string how = (lp.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? "Its own exe: " : "Straight into the game: ") + lp;
            if (Draw.W(null, fCaption2, how) <= ic.Width - 32 - 222 && full == lp) return null;
            // a path has no spaces for the tip to wrap at: a space goes only where a line is full (after a \), so each line
            // ends at a folder and nothing extra shows inside a line
            var sb = new StringBuilder(); string line = "";
            foreach (var part in System.Text.RegularExpressions.Regex.Split(full, @"(?<=\\)"))
            {
                if (part.Length == 0) continue;
                if (line.Length > 0 && Draw.W(null, fCaption2, line + part) > 252) { sb.Append(line).Append(' '); line = ""; }
                line += part;
            }
            return sb.Append(line).ToString();
        }
        void LeaveGameEdit()
        {
            string back = editReturn; editReturn = null;
            if (back != null && settingsOpen) { settingsTab = 0; controlsShown = false; panelSnapStale = true; BeginEdit(back); return; }
            settingsTab = 1; CloseSettings();
        }
        bool GameHidden() { return editGame != null && prefs.HiddenGames != null && prefs.HiddenGames.Contains(FavKey(editGamePack, editGame)); }
        void SaveGameEdit()
        {
            var g = editGame; var p = editGamePack;
            string name = tbGName.Text.Trim(), desc = tbGDesc.Text.Trim().Replace("\r\n", " ").Replace("\n", " ");
            if (name.Length == 0) { Msg("The game needs a name.", false); return; }
            var e = new GameEdit
            {
                Name = name == g.OrigName ? null : name,
                Desc = desc == (g.OrigDesc ?? "") ? null : desc,
                Tags = editTags.SequenceEqual(g.OrigTags) ? null : editTags.ToArray(),
                PMin = editPMin == g.OrigPMin ? 0 : editPMin, PMax = editPMax == g.OrigPMax ? 0 : editPMax, Minutes = editMins == g.OrigMinutes ? 0 : editMins
            };
            { GameEdit old; e.Launch = editLaunchSet ? editLaunch : prefs.GameEdits != null && prefs.GameEdits.TryGetValue(FavKey(p, g), out old) ? old.Launch : null; }
            if (prefs.GameEdits == null) prefs.GameEdits = new Dictionary<string, GameEdit>();
            string key = FavKey(p, g);
            if (e.Name == null && e.Desc == null && e.Tags == null && e.PMin == 0 && e.PMax == 0 && e.Minutes == 0 && e.Launch == null) prefs.GameEdits.Remove(key); else prefs.GameEdits[key] = e;
            prefs.Save();
            ApplyGameEdit(p, g);
            DropTileImages(); UpdateFilter();
            if (editLaunchSet) ScanGameFolders(); // the chosen file is used from now on
            string nm = g.Name;
            editGame = null; LeaveGameEdit();
            Sfx.Play("favon"); ShowToast("Saved changes to " + nm);
        }

        void DrawGameEdit(Gfx g, float a)
        {
            var eg = editGame; if (eg == null) return;
            var gb = GameEditButtons().ToDictionary(kv => kv.Key, kv => kv.Value);
            Action<RectangleF, string> card = (r, title) =>
            {
                using (var p = Draw.RR(r, 14))
                {
                    using (var b = CardFill(r, a)) g.FillPath(b, p);
                    using (var pen = new Pen(C.A(C.T(Color.FromArgb(58, 48, 98)), a), 1.2f)) g.DrawPath(pen, p);
                }
                Draw.Txt(g, fLabel, title, C.A(C.Yellow, a), r.X + 16, r.Y + 10);
            };
            // picture
            var pc = GEPicCard; card(pc, "PICTURE");
            var pr = GEPic;
            if (HasArt(eg)) DrawThumb(g, eg.Norm, pr, a);
            else
            {
                // no picture of its own: the pack cover stands in (as on its tile), and says so
                bool drew = false;
                try
                {
                    var cv = editGamePack != null ? CoverSmall(editGamePack) : null;
                    if (cv != null)
                    {
                        var st = g.Save();
                        using (var p = Draw.RR(pr, 8)) g.SetClip(p, CombineMode.Intersect);
                        float sa = (float)cv.Width / cv.Height, da = pr.Width / pr.Height;
                        var sr = sa > da ? new RectangleF((cv.Width - cv.Height * da) / 2, 0, cv.Height * da, cv.Height) : new RectangleF(0, (cv.Height - cv.Width / da) / 2, cv.Width, cv.Width / da);
                        using (var ia = new ImageAttributes()) { Gfx.SetAlpha(ia, a); g.DrawImage(cv, new[] { new PointF(pr.X, pr.Y), new PointF(pr.Right, pr.Y), new PointF(pr.X, pr.Bottom) }, sr, GraphicsUnit.Pixel, ia); }
                        var strip = new RectangleF(pr.X, pr.Bottom - 26, pr.Width, 26);
                        using (var b = new SolidBrush(C.A(C.T(Color.FromArgb(200, 12, 8, 24)), a))) g.FillRectangle(b, strip);
                        Draw.Center(g, fCaption2, "Using the pack cover", C.A(C.Soft, a), strip);
                        g.Restore(st);
                        drew = true;
                    }
                }
                catch { }
                if (!drew)
                {
                    using (var p = Draw.RR(pr, 8)) using (var b = new SolidBrush(C.A(C.Panel2, a))) g.FillPath(b, p);
                    Draw.Center(g, fSmall, "No picture yet", C.A(C.Muted, a), pr);
                }
            }
            Btn(g, "ge:pic", gb["ge:pic"], "CHOOSE", false, a);
            Btn(g, "ge:nopic", gb["ge:nopic"], "REMOVE", false, a);
            float iy = gb["ge:pic"].Bottom + 20;
            Draw.Txt(g, fCaption2, "IN", C.A(C.Muted, a), pc.X + 16, iy);
            Draw.Fit(g, fSmall, editGamePack.Name, C.A(Color.White, a), pc.X + 16, iy + 16, pc.Width - 32);
            Action<string, string> step = (id, sym) =>
            {
                var r = gb[id]; float hv; if (!btnHover.TryGetValue(id, out hv)) btnHover[id] = hv = 0;
                using (var b = new SolidBrush(C.A(C.Lerp(C.T(Color.FromArgb(62, 54, 92)), C.T(Color.FromArgb(92, 82, 135)), hv), a))) g.FillEllipse(b, r);
                Draw.Center(g, fBadge, sym, C.A(Color.White, a), new RectangleF(r.X, r.Y + 0.5f, r.Width, r.Height));
            };
            float sy0 = gb["ge:pmin-"].Y;
            Draw.Txt(g, fSmall, "Players", C.A(C.Soft, a), pc.X + 16, sy0 + 3);
            step("ge:pmin-", "-"); step("ge:pmin+", "+"); step("ge:pmax-", "-"); step("ge:pmax+", "+");
            Draw.Center(g, fChip, editPMin.ToString(), C.A(Color.White, a), new RectangleF(gb["ge:pmin-"].Right, sy0, 32, 24));
            Draw.Center(g, fCaption2, "to", C.A(C.Muted, a), new RectangleF(gb["ge:pmin+"].Right, sy0, 32, 24));
            Draw.Center(g, fChip, editPMax.ToString(), C.A(Color.White, a), new RectangleF(gb["ge:pmax-"].Right, sy0, 32, 24));
            Draw.Txt(g, fSmall, "Length", C.A(C.Soft, a), pc.X + 16, sy0 + 35);
            step("ge:min-", "-"); step("ge:min+", "+");
            bool inHours = editMins >= 60;
            string lenNum = inHours ? (editMins % 60 == 0 ? (editMins / 60).ToString() : (editMins / 60.0).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture)) : editMins.ToString();
            Draw.Center(g, fChip, lenNum, C.A(Color.White, a), new RectangleF(gb["ge:min-"].Right, sy0 + 32, 32, 24));
            Draw.Txt(g, fCaption2, inHours ? (editMins == 60 ? "hour, about" : "hours, about") : "minutes, about", C.A(C.Muted, a), gb["ge:min+"].Right + 8, sy0 + 37);

            // details
            var ic = GEInfoCard; card(ic, "NAME");
            Field(g, FGName, tbGName, a);
            Draw.Txt(g, fLabel, "DESCRIPTION", C.A(C.Yellow, a), ic.X + 16, ic.Y + 78);
            Field(g, FGDesc, tbGDesc, a);
            Draw.Txt(g, fLabel, "CATEGORIES", C.A(C.Yellow, a), ic.X + 16, ic.Y + 186);
            Draw.Txt(g, fCaption2, "pick one or more; the first one is its main category", C.A(C.Muted, a), ic.X + 16 + Draw.W(g, fLabel, "CATEGORIES") + 8, ic.Y + 188);
            for (int i = 0; i < EditTagList.Length; i++)
            {
                string t = EditTagList[i]; bool on = editTags.Contains(t);
                var r = TagR(i);
                float h; if (!btnHover.TryGetValue("ge:tag:" + i, out h)) btnHover["ge:tag:" + i] = h = 0;
                var col = GenreColor(t);
                using (var p = Draw.RR(r, r.Height / 2))
                {
                    using (var b = new SolidBrush(C.A(on ? col : C.Lerp(C.Panel2, C.T(Color.FromArgb(64, 52, 108)), h), a))) g.FillPath(b, p);
                    using (var pen = new Pen(C.A(on ? col : C.Lerp(C.T(Color.FromArgb(90, 80, 130)), col, h), a), 1.3f)) g.DrawPath(pen, p);
                }
                DrawTagIcon(g, t, r.X + 18, r.Y + r.Height / 2, 6.5f, C.A(on ? OnColor(col) : C.Soft, a));
                Draw.Center(g, fBadge, t.ToUpperInvariant(), C.A(on ? OnColor(col) : C.Soft, a), new RectangleF(r.X + 26, r.Y + 0.5f, r.Width - 30, r.Height));
                if (on && editTags[0] == t) using (var b = new SolidBrush(C.A(Color.White, a))) g.FillEllipse(b, r.Right - 12, r.Y + 4, 6, 6); // the main one
            }
            {
                // how it starts: its own file inside the pack (straight into the game) or the pack's menu
                string lp = ShownLaunch();
                Draw.Txt(g, fLabel, "SOURCE", C.A(C.Yellow, a), ic.X + 16, ic.Y + 334);
                {
                    // a small "i": resting the mouse on it explains the line (see SettingTip)
                    var ir = gb["ge:srcinfo"]; float h; btnHover.TryGetValue("ge:srcinfo", out h);
                    using (var pen = new Pen(C.A(C.Lerp(C.Muted, C.Yellow, h), a), 1.4f)) g.DrawEllipse(pen, ir);
                    Draw.Center(g, fBadge, "i", C.A(C.Lerp(C.Muted, C.Yellow, h), a), new RectangleF(ir.X, ir.Y + 0.5f, ir.Width, ir.Height));
                }
                string how = lp == null ? "Opens the pack menu (no game folder matched)" : lp.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? "Its own exe: " + lp : "Straight into the game: " + lp;
                Draw.Fit(g, fCaption2, how, C.A(lp != null ? C.Soft : C.Muted, a), ic.X + 16, ic.Y + 354, ic.Width - 32 - 222);
                Draw.Fit(g, fCaption2, editLaunchSet ? "Changed: saved with SAVE CHANGES" : "PICK its game file if it opens the wrong game", C.A(editLaunchSet ? C.Teal : C.Muted, a), ic.X + 16, ic.Y + 370, ic.Width - 32 - 222);
                Btn(g, "ge:folder", gb["ge:folder"], "PICK", false, a);
                Btn(g, "ge:folderauto", gb["ge:folderauto"], "AUTO", false, a);
            }
            Btn(g, "ge:cancel", gb["ge:cancel"], "CANCEL", false, a);
            Btn(g, "ge:orig", gb["ge:orig"], "BACK TO ORIGINAL", false, a);
            Btn(g, "ge:hide", gb["ge:hide"], GameHidden() ? "SHOW IN GAMES" : "HIDE FROM GAMES", false, a);
            Btn(g, "ge:save", gb["ge:save"], "SAVE CHANGES", true, a);
        }

        static bool IsPicture(string f)
        {
            string e = Path.GetExtension(f).ToLowerInvariant();
            return e == ".png" || e == ".jpg" || e == ".jpeg" || e == ".bmp" || e == ".gif" || e == ".webp";
        }

        protected override void OnDragEnter(DragEventArgs e) { base.OnDragEnter(e); OnDragOver(e); }

        protected override void OnDragOver(DragEventArgs e)
        {
            base.OnDragOver(e);
            e.Effect = DragDropEffects.None;
            var files = e.Data.GetDataPresent(DataFormats.FileDrop) ? e.Data.GetData(DataFormats.FileDrop) as string[] : null;
            if (files == null || files.Length == 0) return;
            if (files[0].EndsWith(".asar", StringComparison.OrdinalIgnoreCase)) { e.Effect = DragDropEffects.Copy; return; }
            int tile; var gm = GameUnder(new Point(e.X, e.Y), out tile);
            hoverTile = tile;
            if (gm != null && IsPicture(files[0])) e.Effect = DragDropEffects.Copy;
        }

        protected override void OnDragLeave(EventArgs e) { base.OnDragLeave(e); }

        protected override void OnDragDrop(DragEventArgs e)
        {
            base.OnDragDrop(e);
            var files = e.Data.GetData(DataFormats.FileDrop) as string[];
            if (files == null || files.Length == 0) return;
            if (files[0].EndsWith(".asar", StringComparison.OrdinalIgnoreCase)) { StartArtImport(files[0], true); return; }
            int tile; var gm = GameUnder(new Point(e.X, e.Y), out tile);
            if (gm == null || !IsPicture(files[0])) return;
            SetGameArt(gm, files[0], tile);
        }

        // a game's own picture (its "header"): saved into data\games, cut to the tile shape
        void SetGameArt(Game gm, string file, int tile)
        {
            try
            {
                // saved as the game's own picture, cut to the tile shape
                using (var src = Image.FromFile(file))
                using (var outB = new Bitmap(920, 430, PixelFormat.Format24bppRgb))
                {
                    using (var g = Gfx.Open(outB))
                    {
                        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                        float sa = (float)src.Width / src.Height, da = 920f / 430f;
                        var sr = sa > da ? new RectangleF((src.Width - src.Height * da) / 2, 0, src.Height * da, src.Height)
                                         : new RectangleF(0, (src.Height - src.Width / da) / 2, src.Width, src.Width / da);
                        g.DrawImage(src, new Rectangle(0, 0, 920, 430), sr.X, sr.Y, sr.Width, sr.Height, GraphicsUnit.Pixel);
                    }
                    string safe = string.Join("_", gm.Name.Split(Path.GetInvalidFileNameChars()));
                    foreach (var old in Directory.GetFiles(Paths.GameArt))
                        if (Search.Norm(Path.GetFileNameWithoutExtension(old)) == gm.Norm) try { File.Delete(old); } catch { }
                    outB.Save(Path.Combine(Paths.GameArt, safe + ".png"), ImageFormat.Png);
                }
                ClearArtSources(); LoadGameArtList(); DropTileImages();
                if (tile >= 0) favPop[tile] = 1f;
                Sfx.Play("favon");
                ShowToast("New picture for " + gm.Name);
            }
            catch (Exception ex) { Paths.Log(ex, "drop picture"); Sfx.Play("nope"); ShowToast("That picture could not be opened"); }
        }

        // ---- new packs: Jackbox lists them in the Megapicker before players add them here
        List<MpCatalog.P> NewPacks()
        {
            var have = new HashSet<string>();
            var names = new HashSet<string>();
            foreach (var p in packs) { var id = SteamInfo.AppId(p.Steam ?? ""); if (id != null) have.Add(id); names.Add(Search.Norm(p.Name)); }
            foreach (var c in custom) { var id = SteamInfo.AppId(c.Steam ?? ""); if (id != null) have.Add(id); } // hidden ones count as known too
            // only packs newer than the newest one players already have (so older packs players do not own stay quiet)
            var known = MpCatalog.Packs.Where(x => have.Contains(x.SteamId)).Select(x => x.Release).ToList();
            DateTime newest = known.Count > 0 ? known.Max() : DateTime.MinValue;
            return MpCatalog.Packs.Where(x => x.Type == "pack" && x.Release <= DateTime.UtcNow && x.Release > newest && !have.Contains(x.SteamId)
                && !names.Contains(Search.Norm(x.Title)) && !names.Contains(Search.Norm("The " + x.Title)))
                .OrderByDescending(x => x.Release).ToList();
        }

        bool CheckNewPacks()
        {
            var fresh = NewPacks().Where(x => !prefs.NotifiedPacks.Contains(x.SteamId)).ToList();
            if (fresh.Count == 0) return false;
            foreach (var x in fresh) prefs.NotifiedPacks.Add(x.SteamId);
            prefs.Save();
            var t = new Timer { Interval = 2600 }; // after any other message
            t.Tick += delegate
            {
                t.Stop(); t.Dispose();
                ShowToast(fresh.Count == 1 ? fresh[0].Title + " is out: open Settings to add it" : fresh.Count + " new packs are out: open Settings to add them");
            };
            t.Start();
            return true;
        }

        // Settings opens with the next new pack already filled in: games from the Megapicker,
        // description and header from Steam, and its folder if it sits next to the launcher.
        void PrefillNewPack()
        {
            if (editKey != null || editingPack != null) return;
            if (tbName.Text.Trim().Length > 0 || tbSteam.Text.Trim().Length > 0 || tbGames.Text.Trim().Length > 0) return;
            var np = NewPacks().FirstOrDefault();
            if (np == null) return;
            tbSteam.Text = "https://store.steampowered.com/app/" + np.SteamId;
            tbName.Text = np.Title.StartsWith("Jackbox", StringComparison.OrdinalIgnoreCase) ? "The " + np.Title : np.Title; // Steam's style of the name
            var games = MpCatalog.GamesOf(np.Id);
            if (games.Count > 0) tbGames.Text = string.Join("\r\n", games.Select(x => x.Title + (string.IsNullOrEmpty(x.Desc) ? "" : " - " + SteamInfo.OneLiner(x.Desc))).ToArray());
            try
            {
                // look for its folder next to the launcher: a folder holding "<pack name>.exe"
                string want1 = Search.Norm(np.Title), want2 = Search.Norm("The " + np.Title);
                foreach (var dir in Directory.GetDirectories(baseDir))
                {
                    var exe = Catalog.FindExeSure(dir);
                    if (exe == null) continue;
                    string en = Search.Norm(Path.GetFileNameWithoutExtension(exe));
                    if (en == want1 || en == want2) { tbFolder.Text = Path.GetDirectoryName(exe); tbExe.Text = exe; break; }
                }
            }
            catch { }
            newPackPrefill = np.Title;
            FetchSteam();
        }
        string newPackPrefill;

        void ShowToast(string text) { ShowToast(text, 2200); }
        void ShowToast(string text, double ms) { FullFor(); toast = text; toastLen = ms; toastUntil = clock.Elapsed.TotalMilliseconds + ms; }

        void DrawToast(Gfx g)
        {
            if (toast == null) return;
            double now = clock.Elapsed.TotalMilliseconds;
            float aIn = Draw.EaseOut(Draw.Clamp01((float)(now - (toastUntil - toastLen)) / 180f));
            float aOut = Draw.EaseOut(Draw.Clamp01((float)(toastUntil + 400 - now) / 380f));
            float a = aIn * aOut;
            float w = Draw.W(g, fSmall, toast) + 40;
            var r = new RectangleF((W - w) / 2, H - 92 + (1 - a) * 10, w, 36);
            using (var path = Draw.RR(r, 18))
            {
                using (var b = new SolidBrush(C.A(C.Panel2, a * 0.97f))) g.FillPath(b, path);
                using (var pen = new Pen(C.A(C.Yellow, a), 2)) g.DrawPath(pen, path);
            }
            Draw.Center(g, fSmall, toast, C.A(C.Text, a), r);
        }

        Bitmap shadowSprite;
        const float ShPad = 14;
        float shadowW = -1;
        static readonly bool IsMono = Type.GetType("Mono.Runtime") != null;
        void DrawShadow(Gfx g, RectangleF r, float a, float lift)
        {
            if (lite) return;
            if (shadowSprite != null && Math.Abs(shadowW - tgtW) > 0.01f) { shadowSprite.Dispose(); shadowSprite = null; }
            if (shadowSprite == null)
            {
                float bw = tgtW, bh = tgtW * 215f / 460f;
                shadowW = tgtW;
                shadowSprite = new Bitmap((int)((bw + ShPad * 2) * scale), (int)((bh + ShPad * 2) * scale), PixelFormat.Format32bppPArgb);
                using (var sg = Gfx.Open(shadowSprite))
                {
                    sg.SmoothingMode = SmoothingMode.AntiAlias;
                    sg.ScaleTransform(scale, scale);
                    for (int s = 6; s >= 1; s--)
                        using (var sp = Draw.RR(new RectangleF(ShPad - s, ShPad + 2 + s * 1.2f, bw + s * 2, bh + s), 14 + s))
                        using (var sb = new SolidBrush(C.T(Color.FromArgb(20, 0, 0, 0)))) sg.FillPath(sb, sp);
                }
            }
            float sx = r.Width / shadowW, sy = r.Height / (shadowW * 215f / 460f);
            if (!(g.OnCard && tileMovingNow) && Math.Abs(sx - 1) < 0.002f && Math.Abs(sy - 1) < 0.002f && lift < 0.001f)
            {
                Draw.ImageAt(g, shadowSprite, r.X - ShPad, r.Y - ShPad, a); // tile at rest: plain copy, no resampling
                return;
            }
            var dest = new RectangleF(r.X - ShPad * sx, r.Y - ShPad * sy + lift * 3, r.Width + ShPad * 2 * sx, r.Height + ShPad * 2 * sy);
            if (a >= 0.99f) { g.DrawImage(shadowSprite, dest); return; }
            g.DrawImageAlpha(shadowSprite, dest, a, tileAlphaAttr);
        }
    }
}
