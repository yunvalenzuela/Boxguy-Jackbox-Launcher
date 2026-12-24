// Tile pictures, particles and the pack page cover.

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace JackboxPartyLauncher
{
    partial class Launcher
    {
        // ---- prepared tile images
        readonly Dictionary<Pack, Bitmap> tileImgs = new Dictionary<Pack, Bitmap>();
        // the "ADDED" badge only shows until the launcher is restarted
        readonly HashSet<string> addedThisSession = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        float tileImgW = -1;

        // Pictures for the last few tile sizes are kept: packs and games, All, Favorites and Recent can each have
        // their own size now, and remaking every picture on each switch is what made switching lag at full screen.
        readonly Dictionary<float, Dictionary<Pack, Bitmap>> tileBank = new Dictionary<float, Dictionary<Pack, Bitmap>>();
        readonly Dictionary<float, Dictionary<string, Bitmap>> gameBank = new Dictionary<float, Dictionary<string, Bitmap>>();
        readonly List<float> tileBankOrder = new List<float>(), gameBankOrder = new List<float>();
        Dictionary<Pack, Bitmap> tilePrev; Dictionary<string, Bitmap> gamePrev; // last size's pictures, stretched in while new ones are made
        static float WKey(float w) { return (float)Math.Round(w, 1); }

        void SwapBank<K>(Dictionary<K, Bitmap> cur, ref float curW, float newW, Dictionary<float, Dictionary<K, Bitmap>> bank, List<float> order, ref Dictionary<K, Bitmap> prev)
        {
            if (curW >= 0 && cur.Count > 0)
            {
                var keep = new Dictionary<K, Bitmap>(cur);
                bank[WKey(curW)] = keep; order.Remove(WKey(curW)); order.Add(WKey(curW));
                prev = keep;
            }
            cur.Clear();
            Dictionary<K, Bitmap> found;
            if (bank.TryGetValue(WKey(newW), out found))
            {
                foreach (var kv in found) cur[kv.Key] = kv.Value;
                bank.Remove(WKey(newW)); order.Remove(WKey(newW));
                if (prev == found) prev = null;
            }
            while (order.Count > 1)
            {
                var old = bank[order[0]];
                foreach (var b in old.Values) b.Dispose();
                if (prev == old) prev = null;
                bank.Remove(order[0]); order.RemoveAt(0);
            }
            curW = newW;
        }

        bool quickScale; // a tile growing in or shrinking away: resized the fastest way
        bool leavingNow; // set while a tile that is fading out is drawn
        bool tileMovingNow; // true while scrolling/sliding/fading so Direct2D uses sub-pixel bilinear placement instead of integer snapping
        static readonly ImageAttributes tileAlphaAttr = new ImageAttributes();
        static Bitmap AnyPicture<K>(Dictionary<float, Dictionary<K, Bitmap>> bank, Dictionary<K, Bitmap> prev, Dictionary<K, Bitmap> stale, K key)
        {
            Bitmap b;
            if (prev != null && prev.TryGetValue(key, out b)) return b;
            foreach (var d in bank.Values) if (d.TryGetValue(key, out b)) return b;
            return stale.TryGetValue(key, out b) ? b : null;
        }

        void ClearBanks()
        {
            foreach (var d in tileBank.Values) foreach (var b in d.Values) b.Dispose();
            foreach (var d in gameBank.Values) foreach (var b in d.Values) b.Dispose();
            tileBank.Clear(); gameBank.Clear(); tileBankOrder.Clear(); gameBankOrder.Clear();
            tilePrev = null; gamePrev = null;
        }

        void DropTileImages()
        {
            ClearBanks();
            // the old pictures are kept for a moment: while the new ones are made a few per frame, the
            // old ones are stretched into place, so switching to full screen never stalls on 60 pictures at once
            foreach (var b in staleTileImgs.Values) b.Dispose();
            staleTileImgs.Clear();
            foreach (var kv in tileImgs) staleTileImgs[kv.Key] = kv.Value;
            tileImgs.Clear();
            foreach (var b in staleGameImgs.Values) b.Dispose();
            staleGameImgs.Clear();
            foreach (var kv in gameImgs) staleGameImgs[kv.Key] = kv.Value;
            gameImgs.Clear();
            DropCoverArt();
        }
        readonly Dictionary<Pack, Bitmap> staleTileImgs = new Dictionary<Pack, Bitmap>();
        readonly Dictionary<string, Bitmap> staleGameImgs = new Dictionary<string, Bitmap>();
        int buildsThisFrame; bool buildsPending;
        const int BuildsPerFrame = 3;

        // pictures for tiles are made from a smaller copy of each piece of art, loaded once and kept
        // in a bounded LRU cache so scrolling through 100+ games never bloats RAM
        sealed class ArtEntry { public Bitmap Bmp; public long Used; }
        // how many pieces of art stay loaded: about eight rows of tiles at the current number of columns (v1.3; it was a
        // fixed 36, which made a wide Games view reload pictures from disk while scrolling), never under 30 or over 80
        static int MaxArtSrc = 36;
        static long artClock;
        static readonly Dictionary<string, ArtEntry> artSrc = new Dictionary<string, ArtEntry>(StringComparer.OrdinalIgnoreCase);
        internal static Bitmap LoadArtSource(string path)
        {
            ArtEntry e;
            if (artSrc.TryGetValue(path, out e)) { e.Used = ++artClock; return e.Bmp; }
            Bitmap b;
            try
            {
                using (var tmp = Image.FromFile(path))
                {
                    int w = Math.Min(tmp.Width, 760), h = Math.Max(1, (int)Math.Round((double)tmp.Height * w / tmp.Width));
                    b = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
                    using (var g = Gfx.Open(b))
                    {
                        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                        g.DrawImage(tmp, new Rectangle(0, 0, w, h));
                    }
                }
            }
            catch (Exception ex) { Paths.Log(ex, "game art " + path); return null; }
            if (artSrc.Count >= MaxArtSrc)
            {
                string oldestKey = null; long oldestUse = long.MaxValue;
                foreach (var kv in artSrc)
                    if (kv.Value.Used < oldestUse) { oldestUse = kv.Value.Used; oldestKey = kv.Key; }
                if (oldestKey != null) { artSrc[oldestKey].Bmp.Dispose(); artSrc.Remove(oldestKey); }
            }
            artSrc[path] = new ArtEntry { Bmp = b, Used = ++artClock };
            return b;
        }
        static void ClearArtSources()
        {
            foreach (var e in artSrc.Values) if (e.Bmp != null) e.Bmp.Dispose();
            artSrc.Clear();
        }
        static Bitmap SmallCopy(Image src)
        {
            int w = Math.Min(src.Width, 760), h = Math.Max(1, (int)Math.Round((double)src.Height * w / src.Width));
            var b = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
            using (var g = Gfx.Open(b)) { g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.HighQuality; g.DrawImage(src, new Rectangle(0, 0, w, h)); }
            return b;
        }
        readonly Dictionary<Pack, Bitmap> coverSmall = new Dictionary<Pack, Bitmap>();
        Bitmap CoverSmall(Pack p)
        {
            Bitmap b;
            if (!coverSmall.TryGetValue(p, out b) || b == null) { b = SmallCopy(p.Cover); coverSmall[p] = b; }
            return b;
        }
        bool OverBudget() { return buildsThisFrame >= BuildsPerFrame; }

        // ---- game tiles: the user's own picture from data\games, or one made from the pack cover
        readonly Dictionary<string, Bitmap> gameImgs = new Dictionary<string, Bitmap>();
        Dictionary<string, string> gameArt = new Dictionary<string, string>();
        float gameImgW = -1;

        void LoadGameArtList()
        {
            gameArt = new Dictionary<string, string>();
            try
            {
                var dirs = new List<string> { Paths.GameArt };
                if (Directory.Exists(MegapickerArt.ArtDir)) dirs.Add(MegapickerArt.ArtDir); // their own pictures win
                foreach (var dir in dirs)
                    foreach (var f in Directory.GetFiles(dir))
                    {
                        string ext = Path.GetExtension(f).ToLowerInvariant();
                        if (ext != ".png" && ext != ".jpg" && ext != ".jpeg" && ext != ".bmp") continue;
                        string key = Search.Norm(Path.GetFileNameWithoutExtension(f));
                        if (key.Length > 0 && !gameArt.ContainsKey(key)) gameArt[key] = f;
                    }
            }
            catch { }
        }

        bool HasArt(Game g) { return gameArt.ContainsKey(g.Norm); }

        // every built-in category has its own color; their own categories get one from the palette
        static readonly Dictionary<string, Color> tagColors = new Dictionary<string, Color>(StringComparer.OrdinalIgnoreCase)
        {
            {"Drawing", Color.FromArgb(255, 138, 61)}, {"Trivia", Color.FromArgb(255, 200, 40)}, {"Deception", Color.FromArgb(229, 72, 77)},
            {"Writing", Color.FromArgb(61, 145, 255)}, {"Sound", Color.FromArgb(199, 125, 255)}, {"Puzzle", Color.FromArgb(43, 200, 182)},
            {"Speaking", Color.FromArgb(74, 210, 120)}, {"Action", Color.FromArgb(244, 63, 94)}, {"Role Play", Color.FromArgb(155, 92, 255)},
            {"Strategy", Color.FromArgb(132, 204, 22)}, {"Solo Play", Color.FromArgb(56, 189, 248)}, {"Team Play", Color.FromArgb(255, 79, 163)},
        };
        static Color GenreColor(string genre)
        {
            Color c;
            if (genre != null && tagColors.TryGetValue(genre, out c)) return C.Cur.Mono ? C.T(c) : c; // the phosphor screen turns them green
            int h = 0; foreach (var ch in genre ?? "") h = h * 31 + ch;
            return C.Chips[(h & 0x7fffffff) % C.Chips.Length];
        }
        // dark text on light colors, white text on dark ones
        // (by contrast, with white as the theme shows it: on a one-color screen white is a bright green, not white)
        static Color OnColor(Color c) { return C.Contrast(C.T(Color.White), c) >= Math.Min(4.5f, C.Contrast(C.Ink, c)) ? Color.White : C.Ink; }

        Bitmap GameTileImage(Item it)
        {
            if (Math.Abs(gameImgW - tgtW) > 0.01f) SwapBank(gameImgs, ref gameImgW, tgtW, gameBank, gameBankOrder, ref gamePrev);
            Bitmap bmp;
            if (gameImgs.TryGetValue(it.Key, out bmp)) return bmp;
            if (leavingNow) return AnyPicture(gameBank, gamePrev, staleGameImgs, it.Key);
            if (OverBudget()) { buildsPending = true; if (gamePrev != null && gamePrev.TryGetValue(it.Key, out bmp)) return bmp; return staleGameImgs.TryGetValue(it.Key, out bmp) ? bmp : null; } // null: a plain card for a frame or two
            buildsThisFrame++;
            var p = it.P; var gm = it.G;
            float lw = tgtW, lh = tgtW * 215f / 460f;
            int w = Math.Max(1, (int)Math.Round(lw * scale)), h = Math.Max(1, (int)Math.Round(lh * scale));
            Image art = null;
            string artPath;
            if (gameArt.TryGetValue(gm.Norm, out artPath)) art = LoadArtSource(artPath); // kept in memory, not disposed here
            bmp = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
            try
            {
                using (var scaled = new Bitmap(w, h, PixelFormat.Format32bppPArgb))
                {
                    using (var sg = Gfx.Open(scaled))
                    {
                        sg.InterpolationMode = InterpolationMode.HighQualityBicubic;
                        sg.PixelOffsetMode = PixelOffsetMode.HighQuality;
                        var src = art ?? CoverSmall(p);
                        // fill the tile, cropping whatever does not fit the shape
                        float sa = (float)src.Width / src.Height, da = (float)w / h;
                        var sr = sa > da ? new RectangleF((src.Width - src.Height * da) / 2, 0, src.Height * da, src.Height)
                                         : new RectangleF(0, (src.Height - src.Width / da) / 2, src.Width, src.Width / da);
                        using (var ia = new ImageAttributes())
                        {
                            ia.SetWrapMode(WrapMode.TileFlipXY);
                            sg.DrawImage(src, new Rectangle(0, 0, w, h), sr.X, sr.Y, sr.Width, sr.Height, GraphicsUnit.Pixel, ia);
                        }
                    }
                    using (var g = Gfx.Open(bmp))
                    using (var tb = new TextureBrush(scaled, WrapMode.Clamp))
                    {
                        g.SmoothingMode = SmoothingMode.AntiAlias;
                        g.TextRenderingHint = TextRenderingHint.AntiAlias;
                        using (var path = Draw.RR(new RectangleF(0, 0, w, h), 12 * scale)) g.FillPath(tb, path);
                        g.ScaleTransform(scale, scale);
                        var r = new RectangleF(0, 0, lw, lh);
                        if (gm.Tags != null && gm.Tags.Length > 0)
                        {
                            // the main category as a labeled pill, the others as round icons in their colors (the same icons
                            // as the category row), as many as fit, then "+1"
                            float px = 10, maxX = lw - 42, ic = 20; // the heart sits in the top right corner
                            for (int ti = 0; ti < gm.Tags.Length; ti++)
                            {
                                var col = GenreColor(gm.Tags[ti]);
                                if (ti == 0)
                                {
                                    string gl = gm.Tags[0].ToUpperInvariant();
                                    var pr = new RectangleF(px, 10, Draw.W(g, fBadge, gl) + 18, 20);
                                    using (var sp = Draw.RR(new RectangleF(pr.X, pr.Y + 1.5f, pr.Width, pr.Height), 10)) using (var sb = new SolidBrush(C.T(Color.FromArgb(90, 0, 0, 0)))) g.FillPath(sb, sp);
                                    using (var pp = Draw.RR(pr, 10)) using (var pb = new SolidBrush(col)) g.FillPath(pb, pp);
                                    Draw.Center(g, fBadge, gl, OnColor(col), pr);
                                    px = pr.Right + 6;
                                    continue;
                                }
                                bool last = ti == gm.Tags.Length - 1;
                                if (px + ic + (last ? 0 : ic + 5) > maxX)
                                {
                                    string more = "+" + (gm.Tags.Length - ti);
                                    var mr = new RectangleF(px, 10, Math.Max(ic, Draw.W(g, fBadge, more) + 10), 20);
                                    using (var pp = Draw.RR(mr, 10)) using (var pb = new SolidBrush(C.T(Color.FromArgb(235, 40, 30, 70)))) g.FillPath(pb, pp);
                                    Draw.Center(g, fBadge, more, Color.White, mr);
                                    break;
                                }
                                using (var sb = new SolidBrush(C.T(Color.FromArgb(90, 0, 0, 0)))) g.FillEllipse(sb, px, 11.5f, ic, ic);
                                using (var pb = new SolidBrush(col)) g.FillEllipse(pb, px, 10, ic, ic);
                                DrawTagIcon(g, gm.Tags[ti], px + ic / 2, 10 + ic / 2, 5f, OnColor(col));
                                px += ic + 5;
                            }
                        }
                        if (!p.Installed)
                        {
                            using (var op = Draw.RR(r, 12)) using (var ob = new SolidBrush(C.T(Color.FromArgb(150, 16, 10, 30)))) g.FillPath(ob, op);
                            Badge(g, "NOT INSTALLED", r.Width / 2, r.Height / 2, 1);
                        }
                    }
                }
            }
            finally { }
            gameImgs[it.Key] = bmp;
            return bmp;
        }

        // splits text into at most two lines that fit, shortening the second one if needed
        static List<string> WrapTwo(Gfx g, TF tf, string s, float maxW)
        {
            var res = new List<string>();
            if (Draw.W(g, tf, s) <= maxW) { res.Add(s); return res; }
            var words = s.Split(' ');
            string line = "";
            int i = 0;
            for (; i < words.Length; i++)
            {
                string tryLine = line.Length == 0 ? words[i] : line + " " + words[i];
                if (Draw.W(g, tf, tryLine) > maxW && line.Length > 0) break;
                line = tryLine;
            }
            res.Add(Draw.FitText(g, tf, line, maxW));
            if (i < words.Length) res.Add(Draw.FitText(g, tf, string.Join(" ", words, i, words.Length - i), maxW));
            return res;
        }

        void DrawGameTile(Gfx g, Item it, RectangleF r, float a)
        {
            var img = GameTileImage(it);
            if (img == null && leavingNow) return;
            if (img == null)
            {
                var col = GenreColor(it.G.Genre);
                using (var path = Draw.RR(r, 12))
                using (var lg = Gfx.Lin(new RectangleF(r.X - 1, r.Y, r.Width + 2, r.Height), C.A(C.Lerp(col, C.Panel, 0.55f), a), C.A(C.Panel, a), LinearGradientMode.Horizontal)) g.FillPath(lg, path);
                return;
            }
            float baseW = tgtW, baseH = tgtW * 215f / 460f;
            if (!(g.OnCard && tileMovingNow) && Math.Abs(r.Width - baseW) < 0.05f && Math.Abs(r.Height - baseH) < 0.05f && img.Width == (int)Math.Round(baseW * scale)) { Draw.ImageAt(g, img, r.X, r.Y, a); return; }
            var im = g.InterpolationMode;
            g.InterpolationMode = quickScale ? InterpolationMode.NearestNeighbor : InterpolationMode.Bilinear;
            if (a >= 0.998f) g.DrawImage(img, r);
            else g.DrawImageAlpha(img, r, a, tileAlphaAttr);
            g.InterpolationMode = im;
        }

        Bitmap TileImage(Pack p)
        {
            if (Math.Abs(tileImgW - tgtW) > 0.01f) SwapBank(tileImgs, ref tileImgW, tgtW, tileBank, tileBankOrder, ref tilePrev);
            Bitmap bmp;
            if (tileImgs.TryGetValue(p, out bmp)) return bmp;
            if (leavingNow) return AnyPicture(tileBank, tilePrev, staleTileImgs, p);
            if (OverBudget() && tilePrev != null && tilePrev.TryGetValue(p, out bmp)) { buildsPending = true; return bmp; }
            if (OverBudget() && staleTileImgs.TryGetValue(p, out bmp)) { buildsPending = true; return bmp; }
            buildsThisFrame++;
            float lw = tgtW, lh = tgtW * 215f / 460f;
            int w = Math.Max(1, (int)Math.Round(lw * scale)), h = Math.Max(1, (int)Math.Round(lh * scale));
            bmp = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
            using (var scaled = new Bitmap(w, h, PixelFormat.Format32bppPArgb))
            {
                using (var sg = Gfx.Open(scaled))
                {
                    sg.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    sg.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    sg.DrawImage(CoverSmall(p), new Rectangle(0, 0, w, h));
                }
                using (var g = Gfx.Open(bmp))
                using (var tb = new TextureBrush(scaled, WrapMode.Clamp))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.TextRenderingHint = TextRenderingHint.AntiAlias;
                    using (var path = Draw.RR(new RectangleF(0, 0, w, h), 12 * scale)) g.FillPath(tb, path);
                    g.ScaleTransform(scale, scale);
                    var r = new RectangleF(0, 0, lw, lh);
                    if (!p.Installed)
                    {
                        using (var op = Draw.RR(r, 12)) using (var ob = new SolidBrush(C.T(Color.FromArgb(150, 16, 10, 30)))) g.FillPath(ob, op);
                        Badge(g, "NOT INSTALLED", r.Width / 2, r.Height / 2, 1);
                    }
                    else if (p.Custom && addedThisSession.Contains(p.Name)) Badge(g, "ADDED", r.Right - 34, 18, 1);
                }
            }
            tileImgs[p] = bmp;
            return bmp;
        }

        void DrawTile(Gfx g, Pack p, RectangleF r, float a)
        {
            var img = TileImage(p);
            if (img == null) return; // a leaving tile with no picture at hand: it is gone a moment early
            float baseW = tgtW, baseH = tgtW * 215f / 460f;
            if (!(g.OnCard && tileMovingNow) && Math.Abs(r.Width - baseW) < 0.05f && Math.Abs(r.Height - baseH) < 0.05f && img.Width == (int)Math.Round(baseW * scale)) { Draw.ImageAt(g, img, r.X, r.Y, a); return; } // exact size at rest: plain copy
            var im = g.InterpolationMode;
            g.InterpolationMode = quickScale ? InterpolationMode.NearestNeighbor : InterpolationMode.Bilinear;
            if (a >= 0.998f) g.DrawImage(img, r);
            else g.DrawImageAlpha(img, r, a, tileAlphaAttr);
            g.InterpolationMode = im;
        }

        // ---- particles: confetti for a surprise pick, little hearts for a new favorite
        class Particle { public float X, Y, VX, VY, Rot, VR, Life, Max, Size; public Color Col; public int Kind; }
        readonly List<Particle> parts = new List<Particle>();

        void Confetti(float x, float y, int n, float spread)
        {
            if (lite) n /= 3;
            var cols = new[] { C.Yellow, C.Pink, C.Purple, C.Teal, C.Orange, Color.White };
            for (int i = 0; i < n; i++)
            {
                double ang = -Math.PI / 2 + (rng.NextDouble() - 0.5) * spread;
                float sp = 260 + (float)rng.NextDouble() * 420;
                parts.Add(new Particle { X = x, Y = y, VX = (float)Math.Cos(ang) * sp, VY = (float)Math.Sin(ang) * sp, Rot = (float)rng.NextDouble() * 360,
                    VR = (float)(rng.NextDouble() - 0.5) * 900, Max = 1.4f + (float)rng.NextDouble() * 0.9f, Size = 5 + (float)rng.NextDouble() * 5, Col = cols[rng.Next(cols.Length)], Kind = 0 });
            }
        }

        void HeartBurst(float x, float y)
        {
            for (int i = 0; i < 9; i++)
            {
                double ang = -Math.PI / 2 + (rng.NextDouble() - 0.5) * 2.4;
                float sp = 90 + (float)rng.NextDouble() * 120;
                parts.Add(new Particle { X = x, Y = y, VX = (float)Math.Cos(ang) * sp, VY = (float)Math.Sin(ang) * sp, Rot = (float)(rng.NextDouble() - 0.5) * 40,
                    VR = 0, Max = 0.7f + (float)rng.NextDouble() * 0.3f, Size = 4 + (float)rng.NextDouble() * 3, Col = rng.Next(3) == 0 ? C.Yellow : C.Pink, Kind = 1 });
            }
        }

        bool UpdateParticles(float dt)
        {
            if (parts.Count == 0) return false;
            for (int i = parts.Count - 1; i >= 0; i--)
            {
                var p = parts[i];
                p.Life += dt;
                if (p.Life >= p.Max) { parts.RemoveAt(i); continue; }
                float drag = p.Kind == 0 ? 1.6f : 2.5f;
                p.VX -= p.VX * drag * dt; p.VY -= p.VY * drag * dt;
                p.VY += (p.Kind == 0 ? 620 : -60) * dt; // confetti falls, hearts float up
                p.X += p.VX * dt; p.Y += p.VY * dt; p.Rot += p.VR * dt;
            }
            return true;
        }

        void DrawParticles(Gfx g)
        {
            foreach (var p in parts)
            {
                float a = Draw.Clamp01((p.Max - p.Life) / 0.35f);
                if (p.Kind == 1) { DrawHeart(g, p.X, p.Y, p.Size, true, a); continue; }
                var st = g.Save();
                g.TranslateTransform(p.X, p.Y); g.RotateTransform(p.Rot);
                float flip = (float)Math.Abs(Math.Cos(p.Rot * 0.05)); // confetti flutters
                using (var b = new SolidBrush(C.A(p.Col, a))) g.FillRectangle(b, -p.Size / 2, -p.Size * 0.3f * flip, p.Size, p.Size * 0.6f * flip + 0.6f);
                g.Restore(st);
            }
        }

        // the pack page cover, made once at its exact size on screen with smooth scaling (stretching the
        // picture as a pattern looked blocky when blown up, like 2.25 times at 1440p full screen)
        readonly Dictionary<string, Bitmap> bigCovers = new Dictionary<string, Bitmap>();
        void DrawCover(Gfx g, Pack p, RectangleF r, float rad)
        {
            int w = (int)Math.Round(r.Width * scale), h = (int)Math.Round(r.Height * scale);
            if (Math.Abs(r.Width - CoverR.Width) < 0.5f && Math.Abs(r.Height - CoverR.Height) < 0.5f && p.Cover != null)
            {
                string key = CoverKey(p) + "|" + w + "|" + p.Cover.GetHashCode();
                Bitmap bmp;
                if (!bigCovers.TryGetValue(key, out bmp))
                {
                    if (bigCovers.Count > 6) { foreach (var x in bigCovers.Values) x.Dispose(); bigCovers.Clear(); }
                    bmp = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
                    using (var scaled = new Bitmap(w, h, PixelFormat.Format32bppPArgb))
                    {
                        using (var sg = Gfx.Open(scaled))
                        {
                            sg.InterpolationMode = InterpolationMode.HighQualityBicubic; sg.PixelOffsetMode = PixelOffsetMode.HighQuality;
                            using (var ia = new ImageAttributes()) { ia.SetWrapMode(WrapMode.TileFlipXY); sg.DrawImage(p.Cover, new Rectangle(0, 0, w, h), 0, 0, p.Cover.Width, p.Cover.Height, GraphicsUnit.Pixel, ia); }
                        }
                        using (var bg = Gfx.Open(bmp))
                        using (var tb = new TextureBrush(scaled, WrapMode.Clamp))
                        using (var path = Draw.RR(new RectangleF(0, 0, w, h), rad * scale))
                        { bg.SmoothingMode = SmoothingMode.AntiAlias; bg.FillPath(tb, path); }
                    }
                    bigCovers[key] = bmp;
                }
                Draw.ImageAt(g, bmp, r.X, r.Y, 1);
                return;
            }
            var b = p.Brush;
            b.ResetTransform();
            b.TranslateTransform(r.X, r.Y);
            b.ScaleTransform(r.Width / p.Cover.Width, r.Height / p.Cover.Height);
            using (var path = Draw.RR(r, rad)) g.FillPath(b, path);
        }

        void Badge(Gfx g, string text, float cx, float cy, float a)
        {
            float w = Draw.W(g, fBadge, text);
            var r = new RectangleF(cx - w / 2 - 11, cy - 12, w + 22, 24);
            using (var p = Draw.RR(r, r.Height / 2)) using (var b = new SolidBrush(C.A(C.Pink, a))) g.FillPath(b, p);
            Draw.Center(g, fBadge, text, C.A(C.OnPink, a), r);
        }

        void DrawDetail(Gfx g, float te)
        {
            var p = packs[sel];
            float ca = Draw.Clamp01((t - 0.42f) / 0.58f);
            float ce = Draw.EaseOut(ca);

            // back button
            {
                var r = BackR; r.X -= (1 - ce) * 20;
                using (var path = Draw.RR(r, r.Height / 2))
                {
                    using (var b = new SolidBrush(C.A(C.Lerp(backHover > 0.01f ? C.Panel2 : C.Panel, C.Yellow, backSel), ce))) g.FillPath(b, path);
                    using (var pen = new Pen(C.A(C.Lerp(C.Muted, C.Yellow, backHover), ce), 2)) g.DrawPath(pen, path);
                }
                Draw.CenterArrow(g, fLabel, gamesView ? "ALL GAMES" : "ALL PACKS", C.A(C.Lerp(C.Lerp(C.Soft, C.Yellow, backHover), C.Ink, backSel), ce), r, false);
            }

            // right column
            float ox = (1 - ce) * 34;
            float x = RightX + ox;
            {
                // a name too long for the line is drawn smaller (down to about three quarters of the size), and only past that
                // cut with "...". A title never slides: a moving, half-cut title was hard to read and looked broken
                float avail = RightW - 50; var tf = Draw.Pick(g, fDetailTitle, p.Name, avail); float tw = Draw.W(g, tf, p.Name);
                float ty0 = 104 + RDY + (fDetailTitle.LineH - tf.LineH) / 2;
                if (tw <= avail) Draw.Txt(g, tf, p.Name, C.A(C.Text, ce), x + 1, ty0); // +1: lines up with the description
                else
                {
                    float k = Math.Max(0.74f, avail / tw);
                    var st = g.Save();
                    g.TranslateTransform(x + 1, ty0 + tf.LineH * (1 - k) / 2); g.ScaleTransform(k, k);
                    float keepScale = Draw.Scale; Draw.Scale = scale * k; // its letters made at that size, so they stay sharp
                    Draw.Fit(g, tf, p.Name, C.A(C.Text, ce), 0, 0, avail / k);
                    Draw.Scale = keepScale;
                    g.Restore(st);
                }
            }
            {
                // favorite the whole pack
                bool fav = IsFav(FavKey(p, null));
                var fr = FavR; fr.X += ox;
                using (var b = new SolidBrush(C.A(C.Lerp(C.Panel, C.Panel2, favHover), ce))) g.FillEllipse(b, fr);
                if (favHover > 0.01f) using (var pen = new Pen(C.A(C.Pink, ce * favHover), 2)) g.DrawEllipse(pen, fr);
                DrawHeart(g, fr.X + fr.Width / 2, fr.Y + fr.Height / 2 + 0.5f, 8.5f * (1 + 0.45f * (float)Math.Sin(detailFavPop * Math.PI)), fav, ce);
            }
            float descMax = IsStandalone(p) ? 100f : fDesc.LineH * 2.5f; // a pack's description: two lines, so its games have the room
            float descH = Draw.MixedHeight(fDesc, p.Desc, RightW, descMax);
            Draw.MixedBlock(g, fDesc, p.Desc, C.A(C.Soft, ce), x, 150 + RDY, RightW, descMax);
            float listY = 150 + RDY + descH + 14;
            bool solo = IsStandalone(p);
            if (solo) DrawSoloInfo(g, p.Games[0], x, listY, ce);
            int nHid = solo ? 0 : HiddenCount(p);
            int nShown = showHiddenRows ? p.Games.Length : p.Games.Length - nHid;
            if (!solo) Draw.Txt(g, fLabel, nShown == 0 ? "GAMES IN THIS PACK" : nShown == 1 ? "1 GAME IN THIS PACK" : nShown + " GAMES IN THIS PACK", C.A(C.Yellow, ce), x, listY);
            float fitRight = x + RightW;
            hidToggleR = RectangleF.Empty;
            if (nHid > 0)
            {
                // the way back to hidden games: shows them on this page (faded, marked Hidden) or tucks them away again
                string ht = (showHiddenRows ? "HIDE " : "SHOW ") + nHid + " HIDDEN";
                float tw2 = Draw.W(g, fBadge, ht) + 18;
                var tr = new RectangleF(x + RightW - tw2, listY - 3, tw2, 20);
                hidToggleR = new RectangleF(RightX + RightW - tw2, tr.Y, tw2, tr.Height);
                bool on = overHidToggle || detailFocus == "hid";
                using (var tp = Draw.RR(tr, 10))
                {
                    using (var tb = new SolidBrush(C.A(on ? C.Yellow : C.T(Color.FromArgb(62, 54, 92)), ce))) g.FillPath(tb, tp);
                }
                Draw.Center(g, fBadge, ht, C.A(on ? C.Ink : C.Soft, ce), new RectangleF(tr.X, tr.Y + 0.5f, tr.Width, tr.Height));
                fitRight = tr.X - 12;
            }
            else if (detailFocus == "hid") detailFocus = null;
            if (players > 0 && p.Games.Length > 0 && !solo)
                Draw.Right(g, fCaption2, FitCount(p) + " of " + p.Games.Length + " fit " + players + (players == 1 ? " player" : " players"), C.A(C.Muted, ce), fitRight, listY + 1);

            string q = Search.Norm(query);
            // each row has three lines with room around them: name (and players / length), description, categories.
            // When the rows do not all fit (small window, bigger text) the list scrolls inside its own area.
            float chipH = (float)Math.Ceiling(6 + fChip.LineH + fChipDesc.LineH + 2 + 17 + 6), chipGap = 6;
            bool packHasArt = p.Games.Any(HasArt);
            chipRects.Clear(); chipHeartR.Clear(); chipQueueR.Clear();
            if (p.Games.Length == 0)
                Draw.Txt(g, fSmall, "No game list was added for this pack.", C.A(C.Muted, ce), x, listY + 28);
            int vrow = -1, fanRow = FanFavorite(p), mineRow = MostPlayedRow(p); // fan favorite: the players' ranking; most played: yours
            float listTop = listY + 24, listBot = H - 36; // down to just above the hints at the bottom (pack pages have their own since 1.2)
            int nRows = solo ? 0 : Enumerable.Range(0, p.Games.Length).Count(k => RowShown(p, k));
            float listH = nRows * (chipH + chipGap) - chipGap;
            if (listScrollFor != sel) { listScrollFor = sel; gameListScroll = gameListTarget = 0; }
            gameListMax = Math.Max(0, listH - (listBot - listTop));
            if (selGame != listSelSeen) { listSelSeen = selGame; listFollow = true; }
            if (selGame >= 0 && listFollow && gameListMax > 0)
            {
                // keep the highlighted game in view (keys and controller)
                int vr = Enumerable.Range(0, Math.Min(selGame, p.Games.Length)).Count(k => RowShown(p, k));
                float top = vr * (chipH + chipGap), bot = top + chipH;
                if (top - gameListTarget < 0) gameListTarget = top;
                if (bot - gameListTarget > listBot - listTop) gameListTarget = bot - (listBot - listTop);
                listFollow = false; // once: the wheel can move away from it afterwards
            }
            gameListTarget = Math.Max(0, Math.Min(gameListMax, gameListTarget));
            if (Math.Abs(gameListScroll - gameListTarget) > 0.3f) { gameListScroll += (gameListTarget - gameListScroll) * 0.25f; FullFor(80); } else gameListScroll = gameListTarget;
            gameListR = new RectangleF(RightX - 12, listTop - 6, RightW + 24, listBot - listTop + 12);
            var listState = g.Save();
            if (gameListMax > 0) g.SetClip(new RectangleF(x - 12, listTop - 6, RightW + 24, listBot - listTop + 12), CombineMode.Intersect);
            for (int i = 0; i < (solo ? 0 : p.Games.Length); i++)
            {
                if (!RowShown(p, i)) { chipRects.Add(RectangleF.Empty); chipHeartR.Add(RectangleF.Empty); chipQueueR.Add(RectangleF.Empty); continue; } // hidden: not on the page
                vrow++;
                float gp = Draw.EaseBack(Draw.Clamp01((t - 0.5f - vrow * 0.07f) / 0.36f));
                if (gp <= 0) { chipRects.Add(RectangleF.Empty); chipHeartR.Add(RectangleF.Empty); chipQueueR.Add(RectangleF.Empty); continue; }
                float ga = Draw.Clamp01(gp);
                var game = p.Games[i];
                var r = new RectangleF(x + (1 - gp) * 40, listTop + vrow * (chipH + chipGap) - gameListScroll, RightW, chipH);
                bool inView = r.Bottom > listTop - 6 && r.Y < listBot + 6;
                if (!inView) { chipRects.Add(RectangleF.Empty); chipHeartR.Add(RectangleF.Empty); chipQueueR.Add(RectangleF.Empty); continue; }
                var hitR = RectangleF.Intersect(new RectangleF(RightX, r.Y, RightW, chipH), new RectangleF(RightX, listTop - 6, RightW, listBot - listTop + 12)); // only the part players can see takes the mouse
                chipRects.Add(hitR);
                var hr0 = new RectangleF(RightX + RightW - 38, r.Y + (chipH - 30) / 2, 30, 30); chipHeartR.Add(hitR.Contains(Mid(hr0)) ? hr0 : RectangleF.Empty);
                var qr0 = new RectangleF(RightX + RightW - 70, r.Y + (chipH - 30) / 2, 30, 30); chipQueueR.Add(p.Installed && hitR.Contains(Mid(qr0)) ? qr0 : RectangleF.Empty);
                float ch = i < chipHover.Length ? chipHover[i] : 0;
                r.X -= ch * 4;
                var col = C.Chips[i % C.Chips.Length];
                bool picked = i == selGame;
                bool hit = picked || (q.Length > 0 && game.Find.Contains(q));
                if (!Fits(game) && !picked) ga *= 0.42f; // does not fit the chosen player count
                bool hiddenRow = RowHidden(p, game);
                if (hiddenRow && !picked && ch < 0.5f) ga *= 0.38f; // hidden from Games: faded here, still playable
                using (var path = Draw.RR(r, 12))
                {
                    using (var b = new SolidBrush(C.A(C.Lerp(hit ? C.Panel2 : C.Panel, C.T(Color.FromArgb(58, 46, 100)), ch), ga))) g.FillPath(b, path);
                    if (hit || ch > 0.01f) using (var pen = new Pen(C.A(C.Lerp(C.Yellow, col, hit ? 0 : 1), ga * Math.Max(hit ? 1 : 0, ch)), 2)) g.DrawPath(pen, path);
                }
                // a little picture of the game when the pack has any (with its number on it); otherwise the number square
                float txl = 54;
                if (packHasArt)
                {
                    var th = new RectangleF(r.X + 7, r.Y + 7, (chipH - 14) * 1.6f, chipH - 14);
                    if (HasArt(game)) DrawThumb(g, game.Norm, th, ga);
                    else using (var tp = Draw.RR(th, 8)) using (var tb = new SolidBrush(C.A(C.Lerp(col, C.Panel, 0.35f), ga))) g.FillPath(tb, tp);
                    var nb2 = new RectangleF(th.X + 3, th.Y + 3, 17, 17);
                    using (var np = Draw.RR(nb2, 5)) using (var nb = new SolidBrush(C.A(col, ga))) g.FillPath(nb, np);
                    Draw.Center(g, fBadge, (vrow + 1).ToString(), C.A(col == C.Yellow ? C.Ink : Color.White, ga), new RectangleF(nb2.X, nb2.Y + 0.5f, nb2.Width, nb2.Height));
                    txl = 7 + (chipH - 14) * 1.6f + 12;
                }
                else
                {
                    var num = new RectangleF(r.X + 10, r.Y + (chipH - 32) / 2, 32, 32);
                    using (var np = Draw.RR(num, 9)) using (var nb = new SolidBrush(C.A(col, ga))) g.FillPath(nb, np);
                    Draw.Center(g, fNum, (vrow + 1).ToString(), C.A(col == C.Yellow ? C.Ink : Color.White, ga), num);
                }
                // right side: game info, which turns into a PLAY button on hover
                // players and length on the top line; every category as a little colored pill on the second
                string meta = game.PlayersText()
                              + (game.Minutes > 0 ? (game.PMax > 0 ? "  \u2022  " : "") + Game.Duration(game.Minutes) : "");
                // on Recent: the players stay, and when it was last played takes the length's place
                long lastT = 0; string rowPlayed = filter == 2 && prefs.LastPlayed != null && prefs.LastPlayed.TryGetValue(FavKey(p, game), out lastT) ? AgoText(lastT) : null;
                if (rowPlayed != null) meta = (game.PMax > 0 ? game.PlayersText() + "  \u2022  " : "") + rowPlayed;
                float heartW = p.Installed ? 66 : 34; // the heart, and the queue button beside it
                // a long name (You Don't Know Jack 2015) or a narrow list: the name comes first. Players and length then
                // move down to the end of the category line, when the categories leave room for them; only failing that
                // the length goes, then the players too (both are on the game's hover card), so the name is not cut short
                bool metaLow = false;
                {
                    float nameW = Draw.W(g, fChip, game.Name), room = r.Right - 14 - heartW - 12 - (r.X + txl);
                    if (rowPlayed == null && meta.Length > 0 && nameW + Math.Max(Draw.W(g, fCaption2, meta), 96) > room)
                    {
                        var tg0 = hiddenRow ? new[] { "Hidden" } : (game.Tags ?? new string[0]);
                        float pillsW = tg0.Sum(tg => Draw.W(g, fBadge, tg.ToUpperInvariant()) + 14 + 5);
                        if (pillsW + Draw.W(g, fCaption2, meta) + 12 <= r.Right - 14 - heartW - (r.X + txl)) metaLow = true;
                    }
                    if (!metaLow && rowPlayed == null && meta.Length > 0 && nameW + Math.Max(Draw.W(g, fCaption2, meta), 96) > room)
                    {
                        string players = game.PlayersText();
                        meta = players.Length > 0 && nameW + Math.Max(Draw.W(g, fCaption2, players), 96) <= room ? players : "";
                    }
                }
                float metaW = meta.Length > 0 ? Draw.W(g, fCaption2, meta) : 0;
                float rightW = meta.Length > 0 && !metaLow ? Math.Max(metaW, 96) : 0;
                float nameY = r.Y + 6, descY = nameY + fChip.LineH, pillY = descY + fChipDesc.LineH + 2;
                // line 1: the name, players / length at the right
                Draw.Fit(g, fChip, game.Name, C.A(hit ? C.Yellow : C.Text, ga), r.X + txl, nameY, r.Right - 14 - heartW - rightW - 12 - (r.X + txl));
                // line 3: every category as a labeled pill, then the fan favorite; "+2" if they run out of room
                {
                    var tags = hiddenRow ? new[] { "Hidden" } : (game.Tags ?? new string[0]);
                    var labels = tags.Select(tg => tg.ToUpperInvariant()).ToList();
                    if (i == mineRow && !hiddenRow) labels.Add("MOST PLAYED"); // their own, from their play history
                    if (i == fanRow && !hiddenRow) labels.Add("\u2605 FAN FAVORITE"); // the players' ranking
                    float px = r.X + txl, pmax = r.Right - 14 - heartW - (metaLow ? metaW + 12 : 0);
                    for (int ti = 0; ti < labels.Count; ti++)
                    {
                        bool fan = labels[ti].StartsWith("\u2605"), mine = ti >= tags.Length && labels[ti] == "MOST PLAYED";
                        float pw = Draw.W(g, fBadge, labels[ti]) + 14;
                        string more = "+" + (labels.Count - ti);
                        if (px + pw > pmax && (fan || mine) && px + 17 <= pmax)
                        {
                            // no room for the words: most played and fan favorite become small round badges (a play mark, a star)
                            var cr = new RectangleF(px, pillY, 17, 17);
                            using (var pb = new SolidBrush(C.A(fan ? C.Yellow : C.Teal, ga * 0.95f))) g.FillEllipse(pb, cr);
                            if (fan) Draw.Center(g, fBadge, "\u2605", C.A(C.Ink, ga), new RectangleF(cr.X, cr.Y + 0.5f, cr.Width, cr.Height));
                            else using (var tp = new GraphicsPath()) { float tcx = cr.X + 9.2f, tcy = cr.Y + 8.5f; tp.AddPolygon(new[] { new PointF(tcx - 3, tcy - 4), new PointF(tcx + 4, tcy), new PointF(tcx - 3, tcy + 4) }); using (var tb = new SolidBrush(C.A(C.Ink, ga))) g.FillPath(tb, tp); } // a play mark: the one players play most
                            px = cr.Right + 4;
                            continue;
                        }
                        if (px + pw > pmax) // no room for this one: the rest are counted
                        {
                            var mr = new RectangleF(px, pillY, Draw.W(g, fBadge, more) + 14, 17);
                            using (var pp = Draw.RR(mr, 9)) using (var pb = new SolidBrush(C.A(C.T(Color.FromArgb(70, 62, 104)), ga))) g.FillPath(pb, pp);
                            Draw.Center(g, fBadge, more, C.A(C.Soft, ga), new RectangleF(mr.X, mr.Y + 0.5f, mr.Width, mr.Height));
                            break;
                        }
                        var pr = new RectangleF(px, pillY, pw, 17);
                        var pc = hiddenRow ? C.T(Color.FromArgb(90, 82, 120)) : fan ? C.Yellow : mine ? C.Teal : GenreColor(tags[ti]);
                        using (var pp = Draw.RR(pr, 8.5f)) using (var pb = new SolidBrush(C.A(pc, ga * 0.92f))) g.FillPath(pb, pp);
                        Draw.Center(g, fBadge, labels[ti], C.A(OnColor(pc), ga), new RectangleF(pr.X, pr.Y + 0.5f, pr.Width, pr.Height));
                        px = pr.Right + 5;
                    }
                }
                float pillsX = r.Right - 14 - heartW + 8; // line 2: the description runs to the queue button
                {
                    // a description too long for its row slides along (on the row players point at or picked), so all of it can be read
                    float dx0 = r.X + txl, avail = pillsX - 8 - dx0;
                    string desc = game.Desc ?? "";
                    float dw = desc.Length > 0 ? Draw.W(g, fChipDesc, desc) : 0;
                    bool active = (i == overChip || ch > 0.05f || i == selGame) && !prefs.LessMotion && ga > 0.99f; // starts the moment the mouse is on the row
                    if (dw > avail && active)
                    {
                        if (descRow != i) { descRow = i; descStart = clock.Elapsed.TotalMilliseconds; }
                        double ms = clock.Elapsed.TotalMilliseconds - descStart - 300; // a 0.3 second pause, then it runs
                        float off = PingPong(ms, dw - avail + 16, 62, 1200);
                        var clipR = new RectangleF(dx0, descY - 3, avail, fChipDesc.LineH + 6);
                        var st = g.Save();
                        g.SetClip(clipR, CombineMode.Intersect);
                        var dc = C.A(C.Soft, ga * 0.9f);
                        Draw.Txt(g, fChipDesc, desc, dc, dx0 - off, descY);
                        // soft edges: the text fades in and out instead of being cut
                        var bgc = C.Lerp(hit ? C.Panel2 : C.Panel, C.T(Color.FromArgb(58, 46, 100)), ch);
                        const float fe = 26; // wide enough to read as a fade, not as a cut
                        if (off > 0.5f)
                            using (var lb = Gfx.Lin(new RectangleF(dx0 - 1, clipR.Y, fe + 2, clipR.Height), bgc, Color.FromArgb(0, bgc), LinearGradientMode.Horizontal))
                                g.FillRectangle(lb, dx0, clipR.Y, fe, clipR.Height);
                        using (var rb = Gfx.Lin(new RectangleF(dx0 + avail - fe - 1, clipR.Y, fe + 2, clipR.Height), Color.FromArgb(0, bgc), bgc, LinearGradientMode.Horizontal))
                            g.FillRectangle(rb, dx0 + avail - fe, clipR.Y, fe, clipR.Height);
                        g.Restore(st);
                        descDirty = clipR; Dirty(clipR); // asks for the next frame right here (the title does the same)
                    }
                    else
                    {
                        if (descRow == i && !active) descRow = -1;
                        Draw.Fit(g, fChipDesc, desc, C.A(C.Soft, ga * 0.9f), dx0, descY, avail);
                    }
                }
                if (meta.Length > 0 && ch < 0.99f) Draw.Right(g, fCaption2, meta, C.A(rowPlayed != null ? C.Teal : C.Muted, ga * (1 - ch)), r.Right - 14 - heartW, metaLow ? pillY + (17 - fCaption2.LineH) / 2 : nameY + (fChip.LineH - fCaption2.LineH) / 2);
                {
                    bool gfav = IsFav(FavKey(p, game));
                    float hov = i == overChipHeart ? 1f : 0f;
                    float hx = r.Right - 23, hy = r.Y + chipH / 2;
                    if (hov > 0) using (var hb = new SolidBrush(C.A(C.T(Color.FromArgb(50, 255, 255, 255)), ga))) g.FillEllipse(hb, hx - 15, hy - 15, 30, 30);
                    DrawHeart(g, hx, hy + 0.5f, 7f, gfav, ga * (gfav || hov > 0 ? 1f : 0.55f));
                    if (p.Installed) DrawQueueMark(g, hx - 32, hy, QueuePos(FavKey(p, game)), i == overChipQueue, ga);
                }
                if (ch > 0.01f && p.Installed)
                {
                    string label = game.LaunchPath != null ? "PLAY" : "OPEN PACK";
                    float lw = Draw.W(g, fBadge, label) + (game.LaunchPath != null ? 34 : 22);
                    var pr = new RectangleF(r.Right - 12 - heartW - lw, nameY + (fChip.LineH - 22) / 2, lw, 22);
                    using (var pp = Draw.RR(pr, 11)) using (var pb = new SolidBrush(C.A(C.Yellow, ga * ch))) g.FillPath(pb, pp);
                    if (game.LaunchPath != null)
                    {
                        Draw.Txt(g, fBadge, label, C.A(C.Ink, ga * ch), pr.X + 11, pr.Y + (pr.Height - fBadge.LineH) / 2);
                        float tx0 = pr.Right - 17, cy = pr.Y + pr.Height / 2;
                        using (var tp = new GraphicsPath())
                        {
                            tp.AddPolygon(new[] { new PointF(tx0, cy - 5), new PointF(tx0 + 8, cy), new PointF(tx0, cy + 5) });
                            using (var tb = new SolidBrush(C.A(C.Ink, ga * ch))) g.FillPath(tb, tp);
                        }
                    }
                    else Draw.Center(g, fBadge, label, C.A(C.Ink, ga * ch), pr);
                }
            }
            g.Restore(listState);
            if (gameListMax > 0)
            {
                // a slim scrollbar beside the list, so it is clear there is more
                float trackH = listBot - listTop, thumbH2 = Math.Max(30, trackH * trackH / listH), ty0 = listTop + (trackH - thumbH2) * (gameListScroll / gameListMax);
                using (var b = new SolidBrush(C.A(C.T(Color.FromArgb(40, 255, 255, 255)), ce))) g.FillRectangle(b, x + RightW + 8, listTop, 4, trackH);
                using (var p2 = Draw.RR(new RectangleF(x + RightW + 7, ty0, 6, thumbH2), 3)) using (var b = new SolidBrush(C.A(C.Soft, ce * 0.8f))) g.FillPath(b, p2);
            }

            diceShown = p.Installed && PackSurprisePool(p).Count >= 2;
            // play button
            {
                float pa = Draw.EaseBack(Draw.Clamp01((t - 0.55f) / 0.45f));
                var r = PlayR; r.Y += (1 - pa) * 26;
                if (diceShown)
                {
                    // the dice: a pink square like SURPRISE ME, two dice that tumble on hover or while picking
                    var dr = DiceR; dr.Y += (1 - pa) * 26; float da = Draw.Clamp01(pa), hv = packSurpriseHover;
                    // a theme with its own PLAY button gives the dice box the same make, so the two read as a pair
                    int dps = C.Cur.Play;
                    Color dieCol = C.OnPink, pipCol = C.Pink;
                    if (dps == 0)
                    {
                        dr.Y -= 3 * hv;
                        using (var sp = Draw.RR(new RectangleF(dr.X, dr.Y + 6 + 3 * hv, dr.Width, dr.Height), 16)) using (var sb = new SolidBrush(C.A(C.T(Color.FromArgb(150, 120, 20, 70)), da))) g.FillPath(sb, sp);
                        using (var path = Draw.RR(dr, 16)) using (var b = new SolidBrush(C.A(C.Lerp(C.Pink, C.T(Color.FromArgb(255, 96, 166)), hv), da))) g.FillPath(b, path);
                    }
                    else if (dps == 16)
                    {
                        // beside the white PLAY: a see-through gray box, like the "more info" button of a streaming app
                        using (var path = Draw.RR(dr, 6)) using (var b = new SolidBrush(C.A(C.Lerp(Color.FromArgb(109, 109, 110), Color.FromArgb(140, 140, 141), hv), da * 0.75f))) g.FillPath(b, path);
                        dieCol = Color.White; pipCol = Color.FromArgb(70, 70, 72);
                    }
                    else
                    {
                        DrawPlayFace(g, ref dr, dps, hv, da);
                        dieCol = dps == 2 ? C.Yellow : dps == 4 || dps == 6 ? C.Ink : dps == 5 ? C.T(Color.FromArgb(70, 42, 20)) : Color.White;
                        pipCol = dps == 10 ? Color.FromArgb(48, 128, 38) : dps == 1 ? Color.FromArgb(78, 138, 24) : dps == 2 ? C.Panel : dps == 3 ? Color.FromArgb(63, 63, 63) : dps == 4 || dps == 6 ? C.Yellow : dps == 5 ? C.T(Color.FromArgb(226, 190, 128)) : C.Pink;
                    }
                    if (detailFocus == "dice" && padNav) using (var path = Draw.Hug(dr, 16, 2.5f)) using (var pen = new Pen(C.A(C.Yellow, da), 2.5f)) g.DrawPath(pen, path);
                    float ang = pspin != null ? (float)(clock.Elapsed.TotalSeconds * 540 % 360) : hv * 18f;
                    for (int dd = 0; dd < 2; dd++)
                    {
                        float dcx = dr.X + dr.Width / 2 + (dd == 0 ? -8 : 9), dcy = dr.Y + dr.Height / 2 + (dd == 0 ? -6 : 7);
                        var dst = g.Save(); g.TranslateTransform(dcx, dcy); g.RotateTransform(dd == 0 ? -14 + ang : 12 - ang);
                        using (var dp = Draw.RR(new RectangleF(-10, -10, 20, 20), 5)) using (var db = new SolidBrush(C.A(dieCol, da))) g.FillPath(db, dp);
                        using (var pb = new SolidBrush(C.A(pipCol, da)))
                            foreach (var pt in dd == 0 ? new[] { new PointF(-5, -5), new PointF(5, 5) } : new[] { new PointF(-5, -5), new PointF(0, 0), new PointF(5, 5) })
                                g.FillEllipse(pb, pt.X - 2.1f, pt.Y - 2.1f, 4.2f, 4.2f);
                        g.Restore(dst);
                    }
                    packSurpriseR = DiceR;
                }
                else packSurpriseR = RectangleF.Empty;
                float a = Draw.Clamp01(pa);
                float h = Math.Max(playHover, detailFocus == null && padNav ? 1f : 0f);
                float sec = (float)clock.Elapsed.TotalSeconds;
                const float rad = 16;
                if (p.Installed)
                {
                    int ps = C.Cur.Play;
                    Color textCol, triCol, discCol; bool disc;
                    var face = DrawPlayChrome(g, ref r, ps, h, a, sec, out textCol, out triCol, out discCol, out disc);
                    float d = 38, cx = face.X + 10 + d / 2, cy = face.Y + face.Height / 2;
                    DrawPlayIcon(g, ps, cx, cy, h, a, sec, triCol, discCol, disc);
                    var ink = C.A(textCol, a);
                    float tx = cx + d / 2 + 14, maxW = face.Right - 14 - tx;
                    if (selGame >= 0 && selGame < p.Games.Length)
                    {
                        string name = Draw.FitText(g, fLabel, p.Games[selGame].Name.ToUpperInvariant(), maxW);
                        float th = fPlaySmall.LineH * 0.82f + fLabel.LineH;
                        float ty = cy - th / 2;
                        if (ps == 3) { var shc = C.A(Color.FromArgb(63, 63, 63), a); Draw.Txt(g, fPlaySmall, "PLAY", shc, tx + 2, ty - fPlaySmall.LineH * 0.1f + 2); Draw.Txt(g, fLabel, name, shc, tx + 2, ty + fPlaySmall.LineH * 0.82f + 2); }
                        Draw.Txt(g, fPlaySmall, "PLAY", ink, tx, ty - fPlaySmall.LineH * 0.1f);
                        Draw.Txt(g, fLabel, name, ink, tx, ty + fPlaySmall.LineH * 0.82f);
                    }
                    else
                    {
                        // centered on its capitals, not its line box: theme fonts sit at different heights in their lines
                        var ci = Draw.CapInk(fPlay); float py = cy - (ci.X + ci.Y) / 2;
                        if (ps == 3) Draw.Txt(g, fPlay, "PLAY", C.A(Color.FromArgb(63, 63, 63), a), tx + 2, py + 2);
                        Draw.Txt(g, fPlay, "PLAY", ink, tx, py);
                    }
                }
                else
                {
                    using (var path = Draw.RR(r, rad)) using (var b = new SolidBrush(C.A(C.T(Color.FromArgb(62, 54, 92)), a))) g.FillPath(b, path);
                    Draw.Center(g, fPlay, "NOT INSTALLED", C.A(C.Muted, a), r);
                }
            }

            // under PLAY: "Open pack menu" and "View on Steam" on one line (or why it cannot play), their history on the right
            {
                packMenuR = RectangleF.Empty;
                float ly = 464 + DY - PkDrop, lx = PkL + 2;
                if (p.Installed && selGame >= 0 && selGame < p.Games.Length)
                {
                    string pm = "Open pack menu  \u203A";
                    packMenuR = new RectangleF(lx, ly, Draw.W(g, fSmall, pm), fSmall.LineH);
                    Draw.Txt(g, fSmall, pm, C.A(C.Lerp(C.Soft, C.Yellow, packMenuHover), ce), packMenuR.X, packMenuR.Y);
                    lx = packMenuR.Right + 22;
                }
                gsLinkR = RectangleF.Empty;
                if (GameSettingsLink && p.Installed && HasGameSettings(p))
                {
                    const string gl = "Game settings  \u203A";
                    gsLinkR = new RectangleF(lx, ly, Draw.W(g, fSmall, gl), fSmall.LineH);
                    Draw.Txt(g, fSmall, gl, C.A(gsLinkHover ? C.Yellow : C.Soft, ce), gsLinkR.X, gsLinkR.Y);
                    lx = gsLinkR.Right + 22;
                }
                else if (!p.Installed)
                {
                    string status = p.Custom ? "Could not find the game exe. Check it in Settings." : "Put the game in folder " + p.Folder + " to play it";
                    Draw.Fit(g, fSmall, status, C.A(C.Pink, ce), lx, ly, PkLeftW - 4);
                    ly += fSmall.LineH + 6;
                }
                string link = "View on Steam  \u2197";
                steamR = string.IsNullOrEmpty(p.Steam) ? RectangleF.Empty : new RectangleF(lx, ly, Draw.W(g, fSmall, link), fSmall.LineH);
                if (!steamR.IsEmpty)
                {
                    Draw.Txt(g, fSmall, link, C.A(C.Lerp(C.Pink, C.Yellow, steamHover), ce), steamR.X, steamR.Y);
                    if (steamHover > 0.05f)
                        using (var pen = new Pen(C.A(C.Yellow, ce * steamHover), 1.5f))
                            g.DrawLine(pen, steamR.X + 2, steamR.Bottom, steamR.X + 2 + (steamR.Width - 10) * steamHover, steamR.Bottom);
                }
                // their history with the pack, right-aligned under the dice: "55 plays  •  32h 23m" and "Last 10h ago"
                if (p.Installed)
                {
                    float rx = PkL + PkLeftW - 2, used = Math.Max(packMenuR.IsEmpty ? PkL + 2 : packMenuR.Right, steamR.IsEmpty ? PkL + 2 : steamR.Right) + 16;
                    var hl = PackHistoryLines(p); var hf = fCaption2;
                    float widest = hl.Length == 0 ? 0 : hl.Max(hs => Draw.W(g, hf, hs));
                    // room beside the links: right-aligned, centered on their line. No room: on lines of their own under
                    // the links, starting where they start (right-aligned there, they looked out of line with everything)
                    bool beside = rx - widest >= used;
                    float top = beside ? ly + (fSmall.LineH - hf.LineH) / 2 : Math.Max(steamR.IsEmpty ? ly + fSmall.LineH : steamR.Bottom, ly + fSmall.LineH) + 4;
                    for (int hi = 0; hi < hl.Length; hi++)
                    {
                        float hy = top + hi * (hf.LineH + 1);
                        if (hy + hf.LineH >= H - 78) break;
                        if (beside) Draw.Right(g, hf, hl[hi], C.A(C.Muted, ce), rx, hy);
                        else Draw.Txt(g, hf, hl[hi], C.A(C.Muted, ce), PkL + 2, hy);
                    }
                }
            }

            // hero cover flying from its tile
            {
                var from = heroItem >= 0 && heroItem < items.Length ? TileNow(heroItem) : CoverR;
                var r = Draw.Lerp(from, CoverR, te);
                float rad = 12 + 4 * te;
                for (int s = 6; s >= 1; s--)
                    using (var sp = Draw.RR(new RectangleF(r.X - s, r.Y + 4 + s * 2.2f, r.Width + s * 2, r.Height + s), rad + 2))
                    using (var sb = new SolidBrush(C.T(Color.FromArgb(22, 0, 0, 0)))) g.FillPath(sb, sp);
                if (te >= 0.999f) DrawCover(g, p, r, rad);
                else
                {
                    // during the flight the picture is cut to the same rounded corners as its shadow and outline at every size
                    // (scaling the prepared tile also scaled its corners, so the edges did not line up and then jumped at the end)
                    if (p.Cover != null)
                    {
                        RoundedImage(g, p.Cover, r, rad, 1);
                        if (!p.Installed) using (var op = Draw.RR(r, rad)) using (var ob = new SolidBrush(C.A(C.T(Color.FromArgb(16, 10, 30)), (150 - 40 * te) / 255f))) g.FillPath(ob, op);
                    }
                    else DrawTile(g, p, r, 1);
                    // from a game tile: the game picture fades into the pack cover on the way
                    // (unless that game's picture is staying on as the cover)
                    bool keeps = heroItem >= 0 && heroItem < items.Length && items[heroItem].G != null && artCurKey == items[heroItem].G.Norm;
                    if (heroItem >= 0 && heroItem < items.Length && items[heroItem].G != null && te < 0.98f && !keeps)
                    {
                        var flat = HasArt(items[heroItem].G) ? CoverArtFlat(items[heroItem].G.Norm) : null;
                        if (flat != null) RoundedImage(g, flat, r, rad, 1 - Draw.EaseOut(te));
                        else DrawGameTile(g, items[heroItem], r, 1 - Draw.EaseOut(te));
                    }
                }
                // the picked or pointed-at game's own picture over the pack cover
                if (artOldKey != null && artOldA > 0.01f) DrawCoverArt(g, artOldKey, r, rad, artOldA);
                if (artCurKey != null && artCurA > 0.01f) DrawCoverArt(g, artCurKey, r, rad, Draw.EaseOut(artCurA));
                if (!p.Installed && te >= 0.999f)
                    using (var op = Draw.RR(r, rad)) using (var ob = new SolidBrush(C.T(Color.FromArgb(110, 16, 10, 30)))) g.FillPath(ob, op);
                if (ca > 0)
                    using (var pen = new Pen(C.A(Color.White, 0.10f * ce), 2)) using (var bp = Draw.RR(r, rad)) g.DrawPath(pen, bp);
            }
        }

        // ---- game picture as the pack page cover (crossfades as players point at or pick games)
        string artCurKey, artOldKey; float artCurA, artOldA;
        readonly Dictionary<string, Bitmap> coverArt = new Dictionary<string, Bitmap>();
        readonly Dictionary<string, Bitmap> coverArtFlat = new Dictionary<string, Bitmap>(); // the same pictures without corners (for any size)
        Bitmap CoverArtFlat(string key)
        {
            int w = Math.Max(1, (int)Math.Round(CoverR.Width * scale));
            Bitmap b;
            if (!coverArtFlat.TryGetValue(key + "|" + w, out b)) { DrawCoverArt(null, key, CoverR, 16, 0); coverArtFlat.TryGetValue(key + "|" + w, out b); }
            return b;
        }
        // a picture filling a rounded rectangle exactly (smooth corners, any size, optional fade)
        readonly Dictionary<Image, TextureBrush> roundBrushes = new Dictionary<Image, TextureBrush>();
        void RoundedImage(Gfx g, Image img, RectangleF r, float rad, float a)
        {
            if (img == null || a <= 0.004f || r.Width < 1 || r.Height < 1) return;
            TextureBrush tb = null; bool temp = false;
            try
            {
                if (a >= 0.998f)
                {
                    if (!roundBrushes.TryGetValue(img, out tb))
                    {
                        if (roundBrushes.Count > 8) { foreach (var x in roundBrushes.Values) x.Dispose(); roundBrushes.Clear(); }
                        roundBrushes[img] = tb = Gfx.Tex(img, WrapMode.TileFlipXY);
                    }
                }
                else
                {
                    using (var ia = new ImageAttributes())
                    {
                        Gfx.SetAlpha(ia, a);
                        ia.SetWrapMode(WrapMode.TileFlipXY);
                        tb = Gfx.Tex(img, ia, a); temp = true;
                    }
                }
                tb.ResetTransform();
                tb.TranslateTransform(r.X, r.Y);
                tb.ScaleTransform(r.Width / img.Width, r.Height / img.Height);
                var im = g.InterpolationMode; var sm = g.SmoothingMode;
                g.InterpolationMode = InterpolationMode.Bilinear; g.SmoothingMode = SmoothingMode.AntiAlias;
                using (var path = Draw.RR(r, rad)) g.FillPath(tb, path);
                g.InterpolationMode = im; g.SmoothingMode = sm;
            }
            catch (Exception ex) { Paths.Log(ex, "rounded image"); }
            finally { if (temp && tb != null) tb.Dispose(); }
        }

        RectangleF prevPackR, nextPackR; bool overPrevPack, overNextPack; float prevPackHover, nextPackHover;
        // a standalone game's page: its categories, players and length, and what players and critics think of it
        void DrawSoloInfo(Gfx g, Game gm, float x, float y, float a)
        {
            float ga = Draw.Clamp01((t - 0.5f) / 0.4f) * a;
            if (ga < 0.01f) return;
            Draw.Txt(g, fLabel, "ABOUT THIS GAME", C.A(C.Yellow, ga), x, y);
            float cy = y + 26, cx = x;
            foreach (var tg in gm.Tags)
            {
                var col = GenreColor(tg);
                float w = Draw.W(g, fBadge, tg.ToUpperInvariant()) + 34;
                var r = new RectangleF(cx, cy, w, 26);
                using (var p = Draw.RR(r, 13)) using (var b = new SolidBrush(C.A(col, ga))) g.FillPath(b, p);
                DrawTagIcon(g, tg, r.X + 14, r.Y + 13, 6f, C.A(OnColor(col), ga));
                Draw.Txt(g, fBadge, tg.ToUpperInvariant(), C.A(OnColor(col), ga), r.X + 24, r.Y + (r.Height - fBadge.LineH) / 2);
                cx += w + 8;
            }
            cy += 38;
            string pl = gm.PMax <= 0 ? "Players not listed" : gm.PlayersText();
            Draw.Txt(g, fChip, pl + (gm.Minutes > 0 ? "   \u2022   about " + Game.Duration(gm.Minutes) : ""), C.A(C.Text, ga), x, cy);
            cy += fChip.LineH + 10;
            if (!string.IsNullOrEmpty(gm.Desc)) { Draw.MixedBlock(g, fDesc, gm.Desc, C.A(C.Soft, ga), x, cy, RightW, 60f); cy += Draw.MixedHeight(fDesc, gm.Desc, RightW, 60f) + 10; }
            int prk = GameInfo.PlayerRank(gm.Norm), lists = GameInfo.CriticLists(gm.Norm);
            if (prk > 0) { Draw.Txt(g, fCaption2, "\u2605  Players rank it #" + prk + " of " + GameInfo.PlayerVoteCount + " Jackbox games", C.A(C.Yellow, ga), x, cy); cy += fCaption2.LineH + 4; }
            if (lists > 0) Draw.Txt(g, fCaption2, "\u2605  On " + lists + " of " + GameInfo.CriticListCount + " critics\u2019 best-of lists", C.A(C.Yellow, ga), x, cy);
        }

        void DrawPackFlip(Gfx g, float te)
        {
            prevPackR = nextPackR = RectangleF.Empty;
            int pv = NeighborPack(-1), nx = NeighborPack(1);
            if (pv < 0 || nx < 0 || pv == sel) return;
            float a = Draw.EaseOut(Draw.Clamp01((t - 0.6f) / 0.4f));
            if (a < 0.02f) return;
            // packs wrap around (the first pack's previous is the last one); standalone games do not: the first has
            // only next, the last only previous (LB and RB still wrap for both)
            var order = PackOrder(); int at = order.IndexOf(sel);
            bool wrap = !IsStandalone(packs[sel]);
            bool hasPrev = wrap || at > 0, hasNext = wrap || (at >= 0 && at < order.Count - 1);
            string pl = packs[pv].Short.ToUpperInvariant(), nl = packs[nx].Short.ToUpperInvariant();
            float pw = Draw.W(g, fLabel, pl) + 47, nw = Draw.W(g, fLabel, nl) + 47; // room for the arrow
            const float h = 34;
            float listBottom = 0; foreach (var cr0 in chipRects) if (!cr0.IsEmpty) listBottom = Math.Max(listBottom, cr0.Bottom);
            // always under PLAY on the left, lined up with its left edge
            float y = H - 76; // leaves a line under View on Steam for their history with the pack
            prevPackR = hasPrev ? new RectangleF(PlayR.X + 2, y, pw, h) : RectangleF.Empty;
            nextPackR = hasNext ? new RectangleF(hasPrev ? prevPackR.Right + 10 : PlayR.X + 2, y, nw, h) : RectangleF.Empty;
            var lastR = hasNext ? nextPackR : prevPackR;
            Action<RectangleF, string, float> pill = (r, label, hv) =>
            {
                using (var path = Draw.RR(r, h / 2))
                {
                    using (var b = new SolidBrush(C.A(C.Lerp(C.Panel, C.Panel2, hv), a))) g.FillPath(b, path);
                    using (var pen = new Pen(C.A(C.Lerp(C.T(Color.FromArgb(90, 80, 130)), C.Yellow, hv), a), 1.6f)) g.DrawPath(pen, path);
                }
                Draw.CenterArrow(g, fLabel, label, C.A(C.Lerp(C.Soft, C.Yellow, hv), a), r, r == nextPackR);
            };
            if (hasPrev) pill(prevPackR, pl, prevPackHover);
            if (hasNext) pill(nextPackR, nl, nextPackHover);
            if (padNav)
            {
                // which shoulder buttons flip packs
                DrawPadMark(g, "LB", new RectangleF(lastR.Right + 12, y + 8, 24, 18), a);
                DrawPadMark(g, "RB", new RectangleF(lastR.Right + 40, y + 8, 24, 18), a);
            }
        }

        // small game pictures for the list, made once per size (rounded corners, cropped to fit)
        readonly Dictionary<string, Bitmap> thumbs = new Dictionary<string, Bitmap>();
        void DrawThumb(Gfx g, string key, RectangleF r, float a)
        {
            int w = Math.Max(1, (int)Math.Round(r.Width * scale)), h = Math.Max(1, (int)Math.Round(r.Height * scale));
            string ck = key + "|" + w + "x" + h;
            Bitmap bmp;
            if (!thumbs.TryGetValue(ck, out bmp))
            {
                string path; if (!gameArt.TryGetValue(key, out path)) return;
                var src = LoadArtSource(path); if (src == null) return;
                bmp = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
                using (var scaled = new Bitmap(w, h, PixelFormat.Format32bppPArgb))
                {
                    using (var sg = Gfx.Open(scaled))
                    {
                        sg.InterpolationMode = InterpolationMode.HighQualityBicubic; sg.PixelOffsetMode = PixelOffsetMode.HighQuality;
                        float sa = (float)src.Width / src.Height, da = (float)w / h;
                        var sr = sa > da ? new RectangleF((src.Width - src.Height * da) / 2, 0, src.Height * da, src.Height)
                                         : new RectangleF(0, (src.Height - src.Width / da) / 2, src.Width, src.Width / da);
                        using (var ia = new ImageAttributes()) { ia.SetWrapMode(WrapMode.TileFlipXY); sg.DrawImage(src, new Rectangle(0, 0, w, h), sr.X, sr.Y, sr.Width, sr.Height, GraphicsUnit.Pixel, ia); }
                    }
                    using (var bg = Gfx.Open(bmp))
                    using (var tb = new TextureBrush(scaled, WrapMode.Clamp))
                    { bg.SmoothingMode = SmoothingMode.AntiAlias; using (var pth = Draw.RR(new RectangleF(0, 0, w, h), 8 * scale)) bg.FillPath(tb, pth); }
                }
                if (thumbs.Count > 80) { foreach (var b in thumbs.Values) b.Dispose(); thumbs.Clear(); }
                thumbs[ck] = bmp;
            }
            Draw.ImageAt(g, bmp, r.X, r.Y, a);
        }

        string CoverArtTarget()
        {
            // flying back to a game tile: keep that game's picture all the way, so it lands as the tile players picked
            if (tTarget < 0.5f && t > 0f && heroItem >= 0 && heroItem < items.Length && items[heroItem].G != null && HasArt(items[heroItem].G))
                return items[heroItem].G.Norm;
            if (!Detail || sel >= packs.Length) return null;
            var p = packs[sel];
            int gi = overChip >= 0 ? overChip : selGame;
            if (gi < 0 || gi >= p.Games.Length || !HasArt(p.Games[gi])) return null;
            return p.Games[gi].Norm;
        }

        void UpdateCoverArt(float dt)
        {
            string target = CoverArtTarget();
            if (target != artCurKey)
            {
                // the old picture fades out while the new one fades in
                if (artCurKey != null && artCurA > 0.01f) { artOldKey = artCurKey; artOldA = artCurA; }
                artCurKey = target; artCurA = 0;
                if (tTarget < 0.5f && target != null) { artCurA = 1; artOldKey = null; } // flying back: no fade, no pack cover peeking
            }
            float k = Rate(dt, 12f);
            if (artCurKey != null) Ease(ref artCurA, 1f, k, 0.004f);
            if (artOldKey != null) { Ease(ref artOldA, 0f, k * 1.3f, 0.004f); if (artOldA <= 0.004f) artOldKey = null; }
        }

        void DrawCoverArt(Gfx g, string key, RectangleF r, float rad, float a)
        {
            Bitmap bmp;
            int w = Math.Max(1, (int)Math.Round(CoverR.Width * scale)), h = Math.Max(1, (int)Math.Round(CoverR.Height * scale));
            string ck = key + "|" + w;
            if (!coverArt.TryGetValue(ck, out bmp))
            {
                string path;
                if (!gameArt.TryGetValue(key, out path)) return;
                try
                {
                    using (var src = Image.FromFile(path))
                    {
                        var scaled = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
                        using (var sg = Gfx.Open(scaled))
                        {
                            sg.InterpolationMode = InterpolationMode.HighQualityBicubic;
                            sg.PixelOffsetMode = PixelOffsetMode.HighQuality;
                            float sa = (float)src.Width / src.Height, da = (float)w / h;
                            var sr = sa > da ? new RectangleF((src.Width - src.Height * da) / 2, 0, src.Height * da, src.Height)
                                             : new RectangleF(0, (src.Height - src.Width / da) / 2, src.Width, src.Width / da);
                            sg.DrawImage(src, new Rectangle(0, 0, w, h), sr.X, sr.Y, sr.Width, sr.Height, GraphicsUnit.Pixel);
                        }
                        bmp = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
                        using (var bg = Gfx.Open(bmp))
                        using (var tb = new TextureBrush(scaled, WrapMode.Clamp))
                        {
                            bg.SmoothingMode = SmoothingMode.AntiAlias;
                            using (var path2 = Draw.RR(new RectangleF(0, 0, w, h), 16 * scale)) bg.FillPath(tb, path2);
                        }
                        if (coverArtFlat.Count > 40) { foreach (var b in coverArtFlat.Values) b.Dispose(); coverArtFlat.Clear(); foreach (var x in roundBrushes.Values) x.Dispose(); roundBrushes.Clear(); }
                        coverArtFlat[ck] = scaled;
                    }
                    if (coverArt.Count > 40) { foreach (var b in coverArt.Values) b.Dispose(); coverArt.Clear(); }
                    coverArt[ck] = bmp;
                }
                catch (Exception ex) { Paths.Log(ex, "cover art"); gameArt.Remove(key); return; }
            }
            if (g == null) return; // only getting it ready
            if (Math.Abs(bmp.Width - r.Width * scale) < 1.5f && Math.Abs(bmp.Height - r.Height * scale) < 1.5f) { Draw.ImageAt(g, bmp, r.X, r.Y, a); return; }
            Bitmap flat2; if (coverArtFlat.TryGetValue(ck, out flat2)) { RoundedImage(g, flat2, r, rad, a); return; } // other sizes: corners that match
            var im = g.InterpolationMode;
            g.InterpolationMode = InterpolationMode.Bilinear;
            using (var ia = new ImageAttributes())
            {
                Gfx.SetAlpha(ia, a);
                g.DrawImage(bmp, new[] { new PointF(r.X, r.Y), new PointF(r.Right, r.Y), new PointF(r.X, r.Bottom) }, new RectangleF(0, 0, bmp.Width, bmp.Height), GraphicsUnit.Pixel, ia);
            }
            g.InterpolationMode = im;
        }

        void DropCoverArt()
        {
            foreach (var b in coverArt.Values) b.Dispose(); coverArt.Clear();
            foreach (var b in roundBrushes.Values) b.Dispose(); roundBrushes.Clear();
            foreach (var b in coverArtFlat.Values) b.Dispose(); coverArtFlat.Clear();
        }

        // ---------- input ----------
        PointF Unscale(Point p) { return new PointF((p.X / rf - offX) / scale, (p.Y / rf - offY) / scale); }

        void ApplyView(Gfx g) { g.ResetTransform(); if (g.OnCard && rf != 1f) g.ScaleTransform(rf, rf); g.TranslateTransform(offX, offY); g.ScaleTransform(scale, scale); }

        // after the usable width changes (full screen on or off): bigger or smaller tiles, laid out again
        // the packs should all fit without scrolling: at full screen the wider tiles may need one more column
        // how many tiles across, worked out from the space there is (responsive: window, full screen, any screen shape)
        // and from how many tiles are showing:
        //  - when they can all fit without scrolling, the biggest tiles that do (12 packs: 4 x 3; 4 favorites: 2 x 2)
        //  - when they cannot (all 60 games), tiles about 200 units wide, so a wider screen gets more across
        // Players can still pick a size themselves (Ctrl + mouse wheel, Ctrl + / -, left stick click); Ctrl + 0 goes back to automatic.
        void PickCols() { PickCols(gamesView ? items.Length : packs.Length, gamesView && sortMode != 2 && sortMode != 0); }
        void PickCols(int count, bool grouped)
        {
            float availW = 988f + 2 * EX;
            int manual = gamesView ? manualGameCols : manualPackCols;
            // a size picked by hand is for long lists; when everything showing fits in one row of that size
            // (like 3 favorites), the automatic size takes over again so the few tiles fill the screen
            if (manual > 0 && Math.Max(1, count) > manual)
            {
                Cols = manual; GapX = Cols <= 4 ? 26 : 22;
                tgtW = (availW - (Cols - 1) * GapX) / Cols;
                return;
            }
            // the usual size when they do not all fit
            int stdCols = gamesView ? Math.Max(4, Math.Min(8, (int)Math.Round((availW + 22) / (196f + 22)))) : 5;
            float stdW = (availW - (stdCols - 1) * 22) / stdCols;
            int n = Math.Max(1, count);
            float availH = GridBottom - GridY;
            float capH = PitchFor(0);
            float maxW = availW * 0.34f; // one or two tiles never get silly big
            int best = stdCols; float bestW = 0, bestGap = 22;
            if (!grouped)
                for (int c = 1; c <= 8; c++)
                {
                    // a few tiles (up to 4) always sit side by side in one row, packs and games alike
                    // (so 2 packs sit side by side the same way 2 games do)
                    if (n <= 4 && c != n) continue;
                    float gap = c <= 4 ? 26 : 22;
                    int rows = (n + c - 1) / c;
                    float byW = (availW - (c - 1) * gap) / c;
                    float byH = ((availH + 14) / rows - capH) * 460f / 215f;
                    float w = Math.Min(Math.Min(byW, byH), maxW);
                    // a nearly empty last row looks unfinished: a small penalty for it
                    int last = n - (rows - 1) * c;
                    float score = w * (rows > 1 && last * 2 < c ? 0.96f : 1f);
                    if (score > bestW + 0.5f) { bestW = score; best = c; bestGap = gap; }
                }
            if (bestW >= stdW * 0.97f) { Cols = best; GapX = bestGap; tgtW = RecalcW(best, bestGap, n, availW, availH, capH, maxW); }
            else { Cols = stdCols; GapX = 22; tgtW = stdW; }
            MaxArtSrc = Math.Max(30, Math.Min(80, Cols * 8));
        }
        float RecalcW(int c, float gap, int n, float availW, float availH, float capH, float maxW)
        {
            int rows = (n + c - 1) / c;
            float byW = (availW - (c - 1) * gap) / c;
            float byH = ((availH + 14) / rows - capH) * 460f / 215f;
            return Math.Max(120, Math.Min(Math.Min(byW, byH), maxW));
        }
        int manualPackCols, manualGameCols; // picked by hand this session (0 = automatic)
        const int MinCols = 2, MaxCols = 8;

        // dir +1: bigger tiles (fewer across), -1: smaller; 0: back to automatic
        void ResizeTiles(int dir)
        {
            int c;
            if (dir == 0) c = 0;
            else
            {
                c = Math.Max(MinCols, Math.Min(MaxCols, Cols - dir));
                if (c == Cols && (gamesView ? manualGameCols : manualPackCols) > 0) { Sfx.Play("tick"); return; }
            }
            if (gamesView) manualGameCols = c; else manualPackCols = c;
            UpdateFilter();
            FullFor(600);
            Sfx.Play("hover");
            ShowToast(c == 0 ? "Automatic tile size" : c + " tiles across   •   " + (padNav ? "LB + click RS" : "Ctrl+0") + " for automatic");
        }


        // a new theme: every color comes from C, so everything drawn ahead of time is simply drawn again
        void ApplyTheme()
        {
            if (layerSave != null) { BeginInvoke(new Action(ApplyTheme)); return; } // outside the Settings layer (see ApplyZoom)
            C.Apply(prefs.Theme); PollServer.Retheme(); Sfx.Style = C.Cur.Sound; // phones get the new colors when they next load the page
            BackColor = C.Bg;
            foreach (var tb in AllBoxes) { tb.BackColor = C.Panel2; tb.ForeColor = C.Cur.Mono ? C.T(Color.White) : Color.White; } // the real Windows text boxes
            HeadFonts(); // the theme may letter its headings in its own font
            Draw.ClearTextCache();
            foreach (var b in drawCache.Values) b.Dispose(); drawCache.Clear();
            foreach (var b in queueThumbs.Values) if (b != null) b.Dispose(); queueThumbs.Clear();
            if (bgLayer != null) { bgLayer.Dispose(); bgLayer = null; }
            if (bgSharp != null) { bgSharp.Dispose(); bgSharp = null; }
            iconRects = null; toolCacheKey = null; panelSnapStale = true;
            RescaleCaches(); RelayoutWidth();
            if (!Detail) WarmTiles(150);
            LayoutTextBoxes(); RepaintAll();
            heavyAt = clock.Elapsed.TotalMilliseconds; FullFor(600); Invalidate();
            BeginInvoke(new Action(ForceRefit));
        }
        // a new Text size: the view is fitted again at the new zoom, and everything drawn ahead of time is remade
        // the same full refit as a window resize, so nothing drawn for the old layout is left behind: in a window it
        // is a real one-pixel resize and back (everything Windows and the graphics card hold is redone too)
        void ForceRefit()
        {
            if (IsDisposed || WindowState == FormWindowState.Minimized) return;
            if (!fullscreen && WindowState == FormWindowState.Normal)
            {
                var b = Bounds;
                Bounds = new Rectangle(b.X, b.Y, b.Width + 1, b.Height); Bounds = b;
                fittedSize = Size.Empty; ApplyResize();
                return;
            }
            var scr = Screen.FromControl(this).Bounds; FitView(scr.Width, scr.Height);
            iconRects = null; toolCacheKey = null;
            RescaleCaches(); RelayoutWidth(); if (!Detail) WarmTiles(150); RepaintAll(); FullFor(500); Invalidate();
        }
        // ---- a window that fits the text size: a bigger text size needs a bigger window to show as much as Normal does.
        // In a window (not full screen, not maximized) it grows to the size that layout wants, as far as the screen
        // allows, around its own middle. It never shrinks a window players made bigger themselves; a window the launcher
        // grew goes back to where it was when the text size comes back down, unless players resized it since
        // the window grows with the text size in both directions, by as much as the text, from the size players gave it
        // (the window as it is, without what an earlier text size added). Big makes it 10% bigger, Chonky 20%, and the
        // launcher inside keeps the exact layout of Normal. Back to Normal, it goes back to their size. Tiny leaves the
        // window alone: smaller text is for seeing more. A screen too small for the whole growth gets as much as fits,
        // and the rest zooms inside the window as before. true: the window size changed
        bool FitWindowToTextSize()
        {
            if (fullscreen || WindowState != FormWindowState.Normal || prefs == null) return false;
            var cur = ClientSize;
            float z = Math.Max(1f, ZoomK);
            float bw = cur.Width / winGrow, bh = cur.Height / winGrow; // the size players gave it
            var wa = Screen.FromControl(this).WorkingArea;
            int fw = Math.Max(0, Size.Width - cur.Width), fh = Math.Max(0, Size.Height - cur.Height); // the frame around the picture, if any
            int tw = (int)Math.Round(Math.Min(bw * z, wa.Width - fw)), th = (int)Math.Round(Math.Min(bh * z, wa.Height - fh));
            // how much the launcher could really grow in the new window (its picture keeps its shape)
            float fit0 = Math.Min(bw / W, bh / 640f), fit1 = Math.Min(tw / (float)W, th / 640f);
            winGrow = Math.Max(1f, Math.Min(z, fit1 / Math.Max(0.01f, fit0)));
            winGrowFor = prefs.TextSize;
            if (tw == cur.Width && th == cur.Height) return false;
            var mid = new Point(Left + Size.Width / 2, Top + Size.Height / 2);
            ClientSize = new Size(tw, th);
            Left = Math.Max(wa.Left, Math.Min(wa.Right - Size.Width, mid.X - Size.Width / 2)); // grows around its middle, kept on the screen
            Top = Math.Max(wa.Top, Math.Min(wa.Bottom - Size.Height, mid.Y - Size.Height / 2));
            return true;
        }
        void ApplyZoom()
        {
            // asked from Settings, this runs inside the Settings layer: the view swapped in there would be put back
            // over the new fit when the click ends, so the refit waits until it has ended
            if (layerSave != null) { BeginInvoke(new Action(ApplyZoom)); return; }
            try { FitWindowToTextSize(); } catch (Exception ex) { Paths.Log(ex, "fit window"); }
            if (fullscreen) { var scr = Screen.FromControl(this).Bounds; FitView(scr.Width, scr.Height); }
            else FitView(ClientSize.Width, ClientSize.Height);
            if (bgSharp != null) { bgSharp.Dispose(); bgSharp = null; }
            iconRects = null; toolCacheKey = null; panelSnapStale = true;
            RescaleCaches(); RelayoutWidth(); fittedSize = ClientSize;
            if (!Detail) WarmTiles(150);
            LayoutTextBoxes(); RepaintAll(); // the Windows text boxes move with the new size
            heavyAt = clock.Elapsed.TotalMilliseconds; FullFor(600); Invalidate();
            BeginInvoke(new Action(ForceRefit));
        }
    }
}
