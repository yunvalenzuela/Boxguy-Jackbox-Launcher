// Text and shape drawing helpers (TF, Draw).

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Linq;
using System.Text;

namespace JackboxPartyLauncher
{
    // Font pair: Supria for the characters it has, a system font for the rest
    class TF : IDisposable
    {
        static int nextId;
        public readonly int Id = ++nextId;
        public Font P, F; public float AscP, AscF, LineH; public bool PrimaryIsSupria;
        public TF Small; // the normal size of an enlarged font (Text size setting): used where the bigger text does not fit
        public void Dispose() { if (P != F) P.Dispose(); F.Dispose(); }
        public static bool Has(char c)
        {
            return (c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || " !,-.?".IndexOf(c) >= 0;
        }
        // looking a font up by its name searches every installed font (slow with many fonts): each family once only
        static readonly Dictionary<string, FontFamily> families = new Dictionary<string, FontFamily>();
        static readonly Dictionary<string, float> ascents = new Dictionary<string, float>();
        static FontFamily Family(string name)
        {
            FontFamily f;
            if (!families.TryGetValue(name, out f)) { try { f = new FontFamily(name); } catch { f = FontFamily.GenericSansSerif; } families[name] = f; }
            return f;
        }
        public static bool PreferBold; // set while a theme that wants the bold of a system font (Tahoma Bold) makes its fonts
        public TF(FontFamily fam, string fallback, float px, FontStyle fbStyle)
        {
            var fbFam = Family(fallback);
            F = new Font(fbFam, px, fbFam.IsStyleAvailable(fbStyle) ? fbStyle : FontStyle.Regular, GraphicsUnit.Pixel);
            var pst = FontStyle.Regular; // a font that only comes in bold or italic uses the style it has
            var order = PreferBold ? new[] { FontStyle.Bold, FontStyle.Regular, FontStyle.Italic, FontStyle.Bold | FontStyle.Italic } : new[] { FontStyle.Regular, FontStyle.Bold, FontStyle.Italic, FontStyle.Bold | FontStyle.Italic };
            if (fam != null) foreach (var st in order) if (fam.IsStyleAvailable(st)) { pst = st; break; }
            P = fam != null ? new Font(fam, px, pst, GraphicsUnit.Pixel) : F;
            PrimaryIsSupria = fam != null;
            AscP = fam != null ? px * Asc(fam, pst) : px * Asc(fbFam, F.Style);
            AscF = px * Asc(fbFam, F.Style);
            LineH = px * 1.25f;
        }
        // the font's ascent for 1 pixel of size (the same for every size, so worked out once per font)
        static float Asc(FontFamily ff, FontStyle st)
        {
            string key = ff.Name + "|" + (int)st;
            float a;
            if (ascents.TryGetValue(key, out a)) return a;
            try
            {
                if (!ff.IsStyleAvailable(st)) st = FontStyle.Regular;
                a = (float)ff.GetCellAscent(st) / ff.GetEmHeight(st);
            }
            catch { a = 0.95f; }
            ascents[key] = a; return a;
        }
        public bool AllPrimary(string s)
        {
            if (!PrimaryIsSupria) return true;
            foreach (var c in s) if (!Has(c)) return false;
            return true;
        }
    }

    static class Draw
    {
        static readonly StringFormat Typo = MakeTypo();
        static StringFormat MakeTypo()
        {
            var f = (StringFormat)StringFormat.GenericTypographic.Clone();
            f.FormatFlags |= StringFormatFlags.MeasureTrailingSpaces | StringFormatFlags.NoWrap;
            return f;
        }

        static IEnumerable<KeyValuePair<string, bool>> Runs(TF tf, string s)
        {
            if (!tf.PrimaryIsSupria) { yield return new KeyValuePair<string, bool>(s, true); yield break; }
            int i = 0;
            while (i < s.Length)
            {
                bool prim = TF.Has(s[i]);
                int j = i + 1;
                while (j < s.Length && TF.Has(s[j]) == prim) j++;
                yield return new KeyValuePair<string, bool>(s.Substring(i, j - i), prim);
                i = j;
            }
        }

        // ---- caches: text is measured and rendered once, then reused every frame
        // pixels per layout unit. Screens that cannot grow as far as the chosen Text size are drawn a little less zoomed
        // (see UseView), so one frame can hold two sizes: each size keeps its own text pictures, and switching is a lookup
        static float scaleNow = 1f;
        public static float Scale { get { return scaleNow; } set { if (value != scaleNow) { scaleNow = value; PickScaleSet(); } } }
        class ScaleSet { public int Key; public Dictionary<long, Dictionary<string, TextImg>> Texts = new Dictionary<long, Dictionary<string, TextImg>>(); public int Count; public Dictionary<string, KeyValuePair<Bitmap, float>> Blocks = new Dictionary<string, KeyValuePair<Bitmap, float>>(); public long Used; }
        static readonly List<ScaleSet> scaleSets = new List<ScaleSet>();
        static ScaleSet curSet = FirstSet();
        static ScaleSet FirstSet() { var f = new ScaleSet { Key = 1000 }; scaleSets.Add(f); return f; }
        static void PickScaleSet()
        {
            int key = (int)Math.Round(scaleNow * 1000);
            if (curSet != null && curSet.Key == key) return;
            if (curSet != null) curSet.Count = textCount;
            ScaleSet hit = null;
            foreach (var ss in scaleSets) if (ss.Key == key) { hit = ss; break; }
            if (hit == null)
            {
                if (scaleSets.Count >= 3)
                {
                    // the size not used for the longest time goes (a window resized many times leaves old sizes behind)
                    var old = scaleSets.OrderBy(x => x.Used).First();
                    foreach (var d in old.Texts.Values) foreach (var t in d.Values) t.Bmp.Dispose();
                    foreach (var b in old.Blocks.Values) b.Key.Dispose();
                    scaleSets.Remove(old);
                }
                hit = new ScaleSet { Key = key }; scaleSets.Add(hit);
                blocksVer++; // a size was dropped or made: the remembered last description may be gone
            }
            hit.Used = ++useClock;
            curSet = hit; texts = hit.Texts; blocks = hit.Blocks; textCount = hit.Count; // switching alone keeps it (the size is part of its key)
        }
        static readonly Bitmap measureBmp = new Bitmap(1, 1);
        static readonly Graphics mg = MakeMeasure();
        static Graphics MakeMeasure() { var g = Gfx.Open(measureBmp); g.TextRenderingHint = TextRenderingHint.AntiAlias; return g; }
        static readonly Dictionary<string, float> widths = new Dictionary<string, float>();
        static readonly Dictionary<int, Dictionary<string, float>> textW = new Dictionary<int, Dictionary<string, float>>(); // text widths by font
        class TextImg { public Bitmap Bmp; public float PadL, PadT; public long LastUse; }
        static long useClock;
        static int Q(int v) { v = v & 0xF8; return v | (v >> 5); }

        // drops the least recently used half instead of everything, so what is on screen stays ready
        static void TrimTextCache()
        {
            var all = texts.SelectMany(d => d.Value.Select(kv => new { K = d.Key, S = kv.Key, T = kv.Value })).OrderBy(x => x.T.LastUse).Take(textCount / 2).ToList();
            foreach (var x in all) { x.T.Bmp.Dispose(); texts[x.K].Remove(x.S); textCount--; }
        }
        // looked up by font and color first, then by the text itself: no new key string for every text on every frame
        static Dictionary<long, Dictionary<string, TextImg>> texts = curSet.Texts;
        static int textCount;
        static Dictionary<string, KeyValuePair<Bitmap, float>> blocks = curSet.Blocks;
        static readonly ImageAttributes fadeAttr = new ImageAttributes();

        public static void ClearTextCache()
        {
            foreach (var d in texts.Values) foreach (var t in d.Values) t.Bmp.Dispose();
            texts.Clear(); textCount = 0;
            foreach (var b in blocks.Values) b.Key.Dispose();
            blocks.Clear(); blocksVer++;
            // the other sizes too (fonts or the window changed)
            foreach (var ss in scaleSets)
            {
                if (ss == curSet) continue;
                foreach (var d in ss.Texts.Values) foreach (var t in d.Values) t.Bmp.Dispose();
                foreach (var b in ss.Blocks.Values) b.Key.Dispose();
            }
            scaleSets.Clear(); curSet = null; PickScaleSet();
        }
        // Descriptions are asked for every frame with the same string: the last answer is kept, so the long key
        // (it holds the whole text) is not built and hashed again each frame. blocksVer: bumped when blocks are cleared.
        static int blocksVer; static string lastMbS; static long lastMbK; static int lastMbV = -1; static KeyValuePair<Bitmap, float> lastMb;
        static string lastMhS; static long lastMhK; static float lastMh;

        public static float W(Gfx g, TF tf, string s)
        {
            if (string.IsNullOrEmpty(s)) return 0;
            Dictionary<string, float> byFont;
            if (!textW.TryGetValue(tf.Id, out byFont)) textW[tf.Id] = byFont = new Dictionary<string, float>();
            float w;
            if (byFont.TryGetValue(s, out w)) return w;
            w = 0;
            foreach (var r in Runs(tf, s)) w += mg.MeasureString(r.Key, r.Value ? tf.P : tf.F, PointF.Empty, Typo).Width;
            if (byFont.Count > 3000) byFont.Clear();
            byFont[s] = w;
            return w;
        }

        // copies a cached image so that it lands exactly on screen pixels (sharp and fast), with optional fade
        static void Blit(Gfx g, Bitmap bmp, float lx, float ly, float alpha) { Blit(g, g.Elements, bmp, lx, ly, alpha); }
        static void Blit(Gfx g, float[] el, Bitmap bmp, float lx, float ly, float alpha)
        {
            bool axisAligned = Math.Abs(el[1]) < 1e-4f && Math.Abs(el[2]) < 1e-4f;
            if (axisAligned && Math.Abs(el[0] - Scale) < 1e-3f && Math.Abs(el[3] - Scale) < 1e-3f)
            {
                g.BlitPixels(bmp, (int)Math.Round(el[0] * lx + el[4]), (int)Math.Round(el[3] * ly + el[5]), alpha, fadeAttr);
                return;
            }
            var dest = new RectangleF(lx, ly, bmp.Width / Scale, bmp.Height / Scale);
            if (alpha >= 0.998f) g.DrawImage(bmp, dest);
            else g.DrawImageAlpha(bmp, dest, alpha, fadeAttr);
        }

        public static void Txt(Gfx g, TF tf, string s, Color c, float x, float y)
        {
            if (string.IsNullOrEmpty(s) || c.A == 0) return;
            var el = g.Elements;
            if (Math.Abs(el[1]) > 1e-4f || Math.Abs(el[2]) > 1e-4f) { TxtVector(g, tf, s, c, x, y); return; }
            // colors rounded to 32 levels per channel: invisible to the eye, keeps the cache small during fades
            c = Color.FromArgb(c.A, Q(c.R), Q(c.G), Q(c.B));
            long fk = ((long)tf.Id << 32) | (uint)((c.R << 16) | (c.G << 8) | c.B);
            Dictionary<string, TextImg> bucket;
            if (!texts.TryGetValue(fk, out bucket)) texts[fk] = bucket = new Dictionary<string, TextImg>();
            TextImg ti;
            if (!bucket.TryGetValue(s, out ti))
            {
                float w = W(g, tf, s);
                float padL = 3, padT = tf.LineH * 0.6f; // room for tall capitals and accents in any font
                int bw = Math.Max(1, (int)Math.Ceiling((w * 1.03f + padL * 2 + tf.P.Size * 0.15f) * Scale)); // 3% spare: at some scales GDI+ renders slightly wider than it measures, which would clip the last glyph
                int bh = Math.Max(1, (int)Math.Ceiling((tf.LineH + padT * 2) * Scale));
                var bmp = new Bitmap(bw, bh, PixelFormat.Format32bppPArgb);
                using (var bg = Gfx.Open(bmp))
                {
                    bg.TextRenderingHint = TextRenderingHint.AntiAlias;
                    bg.ScaleTransform(Scale, Scale);
                    TxtVector(bg, tf, s, Color.FromArgb(255, c), padL, padT);
                }
                if (textCount > 900) TrimTextCache();
                bucket[s] = ti = new TextImg { Bmp = bmp, PadL = padL, PadT = padT }; textCount++;
            }
            ti.LastUse = ++useClock;
            Blit(g, el, ti.Bmp, x - ti.PadL, y - ti.PadT, c.A / 255f);
        }

        // wrapped paragraph, cached the same way; returns its height
        public static float Block(Gfx g, Font f, string s, Color c, float x, float y, float width, float maxH)
        {
            if (string.IsNullOrEmpty(s)) return 0;
            string key = f.GetHashCode() + "|" + f.Name + f.Size + "|" + width + "|" + c.R + "," + c.G + "," + c.B + "|" + s;
            KeyValuePair<Bitmap, float> b;
            if (!blocks.TryGetValue(key, out b))
            {
                float h = Math.Min(maxH, mg.MeasureString(s, f, (int)width).Height);
                var bmp = new Bitmap(Math.Max(1, (int)Math.Ceiling((width + 4) * Scale)), Math.Max(1, (int)Math.Ceiling((h + 6) * Scale)), PixelFormat.Format32bppPArgb);
                using (var bg = Gfx.Open(bmp))
                {
                    bg.TextRenderingHint = TextRenderingHint.AntiAlias;
                    bg.ScaleTransform(Scale, Scale);
                    using (var br = new SolidBrush(Color.FromArgb(255, Tint != null ? Tint(c) : c))) bg.DrawString(s, f, br, new RectangleF(0, 0, width, h + 4));
                }
                if (blocks.Count > 60) { foreach (var v in blocks.Values) v.Key.Dispose(); blocks.Clear(); blocksVer++; }
                blocks[key] = b = new KeyValuePair<Bitmap, float>(bmp, h);
            }
            if (c.A > 0) Blit(g, b.Key, x, y, c.A / 255f);
            return b.Value;
        }

        // A paragraph in the brand font, where only the characters it does not have (like ' : ( ) &) use the
        // backup font, on the same baseline. (Switching the whole paragraph for one apostrophe looked inconsistent.)
        static List<List<KeyValuePair<string, bool>>> MixedLines(TF tf, string s, float width, out float lineH)
        {
            lineH = tf.LineH;
            Func<string, bool, float> mw = (r, prim) => r.Length == 0 ? 0 : mg.MeasureString(r, prim ? tf.P : tf.F, new PointF(0, 0), Typo).Width;
            Func<string, List<KeyValuePair<string, bool>>> runs = w =>
            {
                var l = new List<KeyValuePair<string, bool>>(); var sb = new StringBuilder(); bool cur = true;
                foreach (var ch in w)
                {
                    bool pr = !tf.PrimaryIsSupria || TF.Has(ch);
                    if (sb.Length > 0 && pr != cur) { l.Add(new KeyValuePair<string, bool>(sb.ToString(), cur)); sb.Clear(); }
                    cur = pr; sb.Append(ch);
                }
                if (sb.Length > 0) l.Add(new KeyValuePair<string, bool>(sb.ToString(), cur));
                return l;
            };
            float space = mw(" ", true);
            var lines = new List<List<KeyValuePair<string, bool>>>(); var line = new List<KeyValuePair<string, bool>>(); float lw = 0;
            foreach (var word in s.Replace("\r", "").Split(' '))
            {
                if (word.Length == 0) continue;
                var wr = runs(word); float ww = wr.Sum(r => mw(r.Key, r.Value));
                if (line.Count > 0 && lw + space + ww > width) { lines.Add(line); line = new List<KeyValuePair<string, bool>>(); lw = 0; }
                if (line.Count > 0) { line.Add(new KeyValuePair<string, bool>(" ", true)); lw += space; }
                line.AddRange(wr); lw += ww;
            }
            if (line.Count > 0) lines.Add(line);
            return lines;
        }
        public static float MixedHeight(TF tf, string s, float width, float maxH)
        {
            if (string.IsNullOrEmpty(s)) return 0;
            long hk = ((long)tf.Id * 1000003 + (long)(width * 16)) * 1000003 + (long)(maxH * 16);
            if (ReferenceEquals(s, lastMhS) && hk == lastMhK) return lastMh;
            lastMhS = s; lastMhK = hk; lastMh = MixedHeightSlow(tf, s, width, maxH); return lastMh;
        }
        static float MixedHeightSlow(TF tf, string s, float width, float maxH)
        {
            string key = "mh|" + tf.Id + "|" + width + "|" + maxH + "|" + s; // maxH changes the answer, so it is part of the key
            float h;
            if (widths.TryGetValue(key, out h)) return h;
            float lh; var lines = MixedLines(tf, s, width, out lh);
            int maxLines = Math.Max(1, (int)Math.Floor(maxH / lh + 0.01f));
            h = Math.Min(lines.Count, maxLines) * lh;
            widths[key] = h;
            return h;
        }
        public static float MixedBlock(Gfx g, TF tf, string s, Color c, float x, float y, float width, float maxH)
        {
            if (string.IsNullOrEmpty(s)) return 0;
            long fk = ((((long)tf.Id * 1000003 + (long)(width * 16)) * 1000003 + (long)(maxH * 16)) * 16777259 + (c.ToArgb() & 0xFFFFFF)) * 31 + curSet.Key;
            if (ReferenceEquals(s, lastMbS) && fk == lastMbK && lastMbV == blocksVer) { if (c.A > 0) Blit(g, lastMb.Key, x, y, c.A / 255f); return lastMb.Value; }
            string key = "mb|" + tf.Id + "|" + width + "|" + maxH + "|" + c.R + "," + c.G + "," + c.B + "|" + s;
            KeyValuePair<Bitmap, float> b;
            if (!blocks.TryGetValue(key, out b))
            {
                float lh; var lines = MixedLines(tf, s, width, out lh);
                int maxLines = Math.Max(1, (int)Math.Floor(maxH / lh + 0.01f));
                if (lines.Count > maxLines) lines = MixedLines(tf, s, width - W(null, tf, "...") - 2, out lh); // cut short: leave room for the "..."
                int n = Math.Min(lines.Count, maxLines);
                float h = n * lh;
                var bmp = new Bitmap(Math.Max(1, (int)Math.Ceiling((width * 1.04f + 8) * Scale)), Math.Max(1, (int)Math.Ceiling((h + 8) * Scale)), PixelFormat.Format32bppPArgb);
                using (var bg = Gfx.Open(bmp))
                using (var br = new SolidBrush(Color.FromArgb(255, Tint != null ? Tint(c) : c)))
                {
                    bg.TextRenderingHint = TextRenderingHint.AntiAlias;
                    bg.ScaleTransform(Scale, Scale);
                    for (int i = 0; i < n; i++)
                    {
                        float cx = 0;
                        bool last = i == n - 1 && lines.Count > n;
                        var ln = lines[i];
                        if (last) ln = new List<KeyValuePair<string, bool>>(ln) { new KeyValuePair<string, bool>("...", true) }; // more text than fits
                        foreach (var r in ln)
                        {
                            var f = r.Value ? tf.P : tf.F;
                            float dy = r.Value ? 0 : tf.AscP - tf.AscF; // same baseline for both fonts
                            bg.DrawString(r.Key, f, br, cx, i * lh + dy, Typo);
                            cx += mg.MeasureString(r.Key, f, new PointF(0, 0), Typo).Width;
                        }
                    }
                }
                if (blocks.Count > 60) { foreach (var v in blocks.Values) v.Key.Dispose(); blocks.Clear(); blocksVer++; }
                blocks[key] = b = new KeyValuePair<Bitmap, float>(bmp, h);
            }
            lastMbS = s; lastMbK = fk; lastMbV = blocksVer; lastMb = b;
            if (c.A > 0) Blit(g, b.Key, x, y, c.A / 255f);
            return b.Value;
        }

        public static float BlockHeight(Font f, string s, float width, float maxH)
        {
            if (string.IsNullOrEmpty(s)) return 0;
            string key = "h|" + f.Name + f.Size + "|" + width + "|" + s;
            float h;
            if (widths.TryGetValue(key, out h)) return h;
            h = Math.Min(maxH, mg.MeasureString(s, f, (int)width).Height);
            widths[key] = h;
            return h;
        }

        public static void ImageAt(Gfx g, Bitmap bmp, float x, float y, float alpha) { Blit(g, bmp, x, y, alpha); }

        // for things that move slowly (box guy, stripes): smooth sub-pixel placement instead of snapping
        public static void ImageSmooth(Gfx g, Bitmap bmp, float x, float y)
        {
            var im = g.InterpolationMode;
            g.InterpolationMode = InterpolationMode.Bilinear;
            g.DrawImage(bmp, new RectangleF(x, y, bmp.Width / Scale, bmp.Height / Scale));
            g.InterpolationMode = im;
        }

        public static Func<Color, Color> Tint; // a one-color theme: every text color goes through it (null: as given)
        public static void TxtVector(Gfx g, TF tf, string s, Color c, float x, float y)
        {
            if (Tint != null) c = Tint(c);
            float baseline = y + (tf.LineH - tf.P.Size) / 2 + tf.AscP;
            using (var b = new SolidBrush(c))
                foreach (var r in Runs(tf, s))
                {
                    var f = r.Value ? tf.P : tf.F;
                    float asc = r.Value ? tf.AscP : tf.AscF;
                    g.DrawString(r.Key, f, b, x, baseline - asc, Typo);
                    x += g.MeasureString(r.Key, f, PointF.Empty, Typo).Width;
                }
        }

        // where a font's capitals actually start and end below the y given to Txt (top, bottom of an "H"), measured once
        // per font: fonts place their letters at very different heights in the line, so lines that sit close together
        // (the overline over the title) are lined up by their ink, not by their boxes
        static readonly Dictionary<int, PointF> capInk = new Dictionary<int, PointF>();
        // where a letter's ink starts and ends across, from the x given to Txt (a monospaced font pads narrow letters)
        static readonly Dictionary<string, PointF> spanInk = new Dictionary<string, PointF>();
        public static PointF InkSpan(TF tf, string ch)
        {
            PointF v; string key = tf.Id + "|" + ch;
            if (spanInk.TryGetValue(key, out v)) return v;
            float adv = W(null, tf, ch); v = new PointF(0, adv);
            try
            {
                int k = 4, w = (int)((adv + tf.P.Size) * k) + 8, h = (int)((tf.LineH + 20) * k);
                using (var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb))
                {
                    using (var g = Graphics.FromImage(bmp))
                    {
                        g.Clear(Color.Black); g.TextRenderingHint = TextRenderingHint.AntiAlias; g.ScaleTransform(k, k);
                        g.DrawString(ch, tf.P, Brushes.White, 10, 10, Typo);
                    }
                    int l = -1, r = -1;
                    for (int x = 0; x < w && l < 0; x++) for (int y = 0; y < h; y++) if (bmp.GetPixel(x, y).R > 100) { l = x; break; }
                    for (int x = w - 1; x >= 0 && r < 0; x--) for (int y = 0; y < h; y++) if (bmp.GetPixel(x, y).R > 100) { r = x; break; }
                    if (l >= 0 && r > l) v = new PointF(l / (float)k - 10, (r + 1) / (float)k - 10);
                }
            }
            catch { }
            spanInk[key] = v;
            return v;
        }

        public static PointF CapInk(TF tf)
        {
            PointF v;
            if (capInk.TryGetValue(tf.Id, out v)) return v;
            v = new PointF(tf.LineH * 0.2f, tf.LineH * 0.8f);
            try
            {
                int k = 4, w = (int)(tf.P.Size * 2 * k) + 8, h = (int)((tf.LineH + 20) * k);
                using (var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb))
                {
                    using (var g = Graphics.FromImage(bmp))
                    {
                        g.Clear(Color.Black); g.TextRenderingHint = TextRenderingHint.AntiAlias; g.ScaleTransform(k, k);
                        float baseline = 10 + (tf.LineH - tf.P.Size) / 2 + tf.AscP;
                        g.DrawString("H", tf.P, Brushes.White, 2, baseline - tf.AscP, Typo);
                    }
                    int top = -1, bot = -1;
                    for (int y = 0; y < h && top < 0; y++) for (int x = 0; x < w; x++) if (bmp.GetPixel(x, y).R > 100) { top = y; break; }
                    for (int y = h - 1; y >= 0 && bot < 0; y--) for (int x = 0; x < w; x++) if (bmp.GetPixel(x, y).R > 100) { bot = y; break; }
                    if (top >= 0 && bot > top) v = new PointF(top / (float)k - 10, (bot + 1) / (float)k - 10);
                }
            }
            catch { }
            capInk[tf.Id] = v;
            return v;
        }

        // a small arrow drawn as two strokes, so it looks the same in every theme's font (a pixel font may not have one)
        public static void Chevron(Gfx g, Color c, float cx, float cy, float size, bool right)
        {
            float d = right ? 1 : -1, hw = size * 0.5f;
            using (var pen = new Pen(c, Math.Max(1.6f, size * 0.24f)) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                g.DrawLines(pen, new[] { new PointF(cx - d * hw * 0.5f, cy - hw), new PointF(cx + d * hw * 0.5f, cy), new PointF(cx - d * hw * 0.5f, cy + hw) });
        }
        // a label with an arrow before or after it, centered in a box as one piece
        public static void CenterArrow(Gfx g, TF tf, string s, Color c, RectangleF box, bool right)
        {
            float w = W(g, tf, s), gap = 10, aw = 7, total = w + gap + aw, x = box.X + (box.Width - total) / 2, cy = box.Y + box.Height / 2;
            if (right) { Txt(g, tf, s, c, x, cy - tf.LineH / 2); Chevron(g, c, x + w + gap + aw / 2, cy, 9, true); }
            else { Chevron(g, c, x + aw / 2, cy, 9, false); Txt(g, tf, s, c, x + aw + gap, cy - tf.LineH / 2); }
        }

        public static void Center(Gfx g, TF tf, string s, Color c, RectangleF box)
        {
            float w = W(g, tf, s);
            Txt(g, tf, s, c, box.X + (box.Width - w) / 2, box.Y + (box.Height - tf.LineH) / 2);
        }

        public static void Right(Gfx g, TF tf, string s, Color c, float right, float y)
        {
            Txt(g, tf, s, c, right - W(g, tf, s), y);
        }

        public static void Fit(Gfx g, TF tf, string s, Color c, float x, float y, float maxW)
        {
            Txt(g, tf, FitText(g, tf, s, maxW), c, x, y); // no switch to the normal size here: used in lists, which must stay even
        }

        // the font to use in maxW: the given one, or its normal size when the enlarged one does not fit
        public static TF Pick(Gfx g, TF tf, string s, float maxW) { return tf.Small != null && W(g, tf, s) > maxW && W(g, tf.Small, s) <= maxW ? tf.Small : tf; } // only when that makes it fit whole: a cut-short line keeps the bigger size, so lists stay even
        // a button label in capitals, centered on the letters themselves: centering the line box leaves the room for
        // letters like g and y below the capitals, so a capitals-only label looked a pixel or two low in its pill
        static readonly Dictionary<int, float> capHs = new Dictionary<int, float>();
        static float CapH(TF tf)
        {
            float h; if (capHs.TryGetValue(tf.Id, out h)) return h;
            try { using (var gp = new GraphicsPath()) { gp.AddString("H", tf.P.FontFamily, (int)tf.P.Style, tf.P.Size, PointF.Empty, Typo); h = gp.GetBounds().Height; } }
            catch { h = tf.P.Size * 0.7f; }
            if (h <= 0 || h > tf.P.Size) h = tf.P.Size * 0.7f;
            capHs[tf.Id] = h; return h;
        }
        public static void CenterLabel(Gfx g, TF tf, string s, float maxW, Color c, RectangleF box)
        {
            var f = Pick(g, tf, s, maxW); s = FitText(g, f, s, maxW);
            bool caps = true; foreach (var ch in s) if (char.IsLower(ch)) { caps = false; break; }
            if (!caps) { Center(g, f, s, c, box); return; }
            float w = W(g, f, s);
            float y = box.Y + box.Height / 2 + CapH(f) / 2 - (f.LineH - f.P.Size) / 2 - f.AscP; // the baseline sits half a capital below the middle
            Txt(g, f, s, c, box.X + (box.Width - w) / 2, (float)Math.Round(y * Scale) / Scale);
        }
        public static void CenterFit(Gfx g, TF tf, string s, float maxW, Color c, RectangleF box)
        {
            var f = Pick(g, tf, s, maxW);
            Center(g, f, FitText(g, f, s, maxW), c, box);
        }
        public static void TxtFit(Gfx g, TF tf, string s, float maxW, Color c, float x, float y)
        {
            var f = Pick(g, tf, s, maxW);
            Txt(g, f, FitText(g, f, s, maxW), c, x, y + (tf.LineH - f.LineH) / 2);
        }

        public static string FitText(Gfx g, TF tf, string s, float maxW)
        {
            if (W(g, tf, s) <= maxW) return s;
            while (s.Length > 1 && W(g, tf, s + "...") > maxW) s = s.Substring(0, s.Length - 1);
            return s.TrimEnd() + "...";
        }

        public static float RoundK = 1; // the theme's corner roundness
        public static int Corner; // the theme's corner shape (Theme.Corner)
        public static GraphicsPath RR(RectangleF r, float rad)
        {
            if (Corner != 0 && rad > 0.5f && r.Width > 6 && r.Height > 6)
            {
                // hand-drawn corners suit buttons and bars only: a picture is clipped by one shape and framed by another,
                // so those would not line up, and other boxes stay round
                bool bar = r.Height >= 18 && r.Height <= 48 && r.Width >= r.Height * 1.5f;
                if (Corner != 3 || bar) return Shaped(r, rad);
            }
            rad *= RoundK;
            var p = new GraphicsPath();
            float d = Math.Min(rad * 2, Math.Min(r.Width, r.Height));
            if (d <= 0.5f) { p.AddRectangle(r); Gfx.MarkRR(p, r, 0); return p; }
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            Gfx.MarkRR(p, r, d / 2);
            return p;
        }

        // the theme's own corners. These are not marked as rounded boxes, so the fast path draws them as plain shapes
        static GraphicsPath Shaped(RectangleF r, float rad)
        {
            var p = new GraphicsPath();
            float m = Math.Min(r.Width, r.Height);
            if (Corner == 1)
            {
                float c = Math.Min(Math.Max(3f, rad * 0.55f), Math.Min(9f, m / 3));
                p.AddPolygon(new[] { new PointF(r.X + c, r.Y), new PointF(r.Right - c, r.Y), new PointF(r.Right, r.Y + c), new PointF(r.Right, r.Bottom - c),
                                     new PointF(r.Right - c, r.Bottom), new PointF(r.X + c, r.Bottom), new PointF(r.X, r.Bottom - c), new PointF(r.X, r.Y + c) });
            }
            else if (Corner == 2)
            {
                // two steps per corner, each a "pixel" of the same size
                float k = Math.Max(1.5f, Math.Min(4f, m / 8));
                float x0 = r.X, y0 = r.Y, x1 = r.Right, y1 = r.Bottom;
                p.AddPolygon(new[] {
                    new PointF(x0 + 2 * k, y0), new PointF(x1 - 2 * k, y0), new PointF(x1 - 2 * k, y0 + k), new PointF(x1 - k, y0 + k), new PointF(x1 - k, y0 + 2 * k), new PointF(x1, y0 + 2 * k),
                    new PointF(x1, y1 - 2 * k), new PointF(x1 - k, y1 - 2 * k), new PointF(x1 - k, y1 - k), new PointF(x1 - 2 * k, y1 - k), new PointF(x1 - 2 * k, y1),
                    new PointF(x0 + 2 * k, y1), new PointF(x0 + 2 * k, y1 - k), new PointF(x0 + k, y1 - k), new PointF(x0 + k, y1 - 2 * k), new PointF(x0, y1 - 2 * k),
                    new PointF(x0, y0 + 2 * k), new PointF(x0 + k, y0 + 2 * k), new PointF(x0 + k, y0 + k), new PointF(x0 + 2 * k, y0 + k) });
            }
            else
            {
                // hand drawn: each corner its own size and each side bowed a little, the same every frame for the same box
                int seed = (int)(r.X * 7 + r.Y * 13 + r.Width * 3 + r.Height * 5) + boil;
                Func<int, float> j = i => { int h = (seed + i * 7919) * 1103515245 + 12345; return ((h >> 8) & 1023) / 1023f - 0.5f; };
                float rr = Math.Min(rad * RoundK, m / 2);
                float b = Math.Min(1.6f, m / 20); // how far the sides bow
                float[] c = new float[4];
                for (int i = 0; i < 4; i++) c[i] = Math.Max(2f, Math.Min(m / 2, rr * (1 + 0.45f * j(i))));
                float x0 = r.X, y0 = r.Y, x1 = r.Right, y1 = r.Bottom;
                p.AddBezier(x0, y0 + c[0], x0, y0 + c[0] * 0.3f, x0 + c[0] * 0.3f, y0, x0 + c[0], y0);
                p.AddBezier(x0 + c[0], y0, x0 + (x1 - x0) * 0.35f, y0 + b * j(4) * 2, x0 + (x1 - x0) * 0.65f, y0 + b * j(5) * 2, x1 - c[1], y0);
                p.AddBezier(x1 - c[1], y0, x1 - c[1] * 0.3f, y0, x1, y0 + c[1] * 0.3f, x1, y0 + c[1]);
                p.AddBezier(x1, y0 + c[1], x1 + b * j(6) * 2, y0 + (y1 - y0) * 0.35f, x1 + b * j(7) * 2, y0 + (y1 - y0) * 0.65f, x1, y1 - c[2]);
                p.AddBezier(x1, y1 - c[2], x1, y1 - c[2] * 0.3f, x1 - c[2] * 0.3f, y1, x1 - c[2], y1);
                p.AddBezier(x1 - c[2], y1, x0 + (x1 - x0) * 0.65f, y1 + b * j(8) * 2, x0 + (x1 - x0) * 0.35f, y1 + b * j(9) * 2, x0 + c[3], y1);
                p.AddBezier(x0 + c[3], y1, x0 + c[3] * 0.3f, y1, x0, y1 - c[3] * 0.3f, x0, y1 - c[3]);
                p.AddBezier(x0, y1 - c[3], x0 + b * j(10) * 2, y0 + (y1 - y0) * 0.65f, x0 + b * j(11) * 2, y0 + (y1 - y0) * 0.35f, x0, y0 + c[0]);
            }
            p.CloseFigure();
            if (Corner == 1 || Corner == 2) Gfx.MarkShape(p, Corner, r, rad);
            return p;
        }

        // the round header buttons: a circle, or in a theme with its own corners a square of that shape
        public static GraphicsPath Disc(RectangleF r)
        {
            if (Corner == 0 || Corner == 3) { var p = new GraphicsPath(); p.AddEllipse(r); Gfx.MarkEllipse(p, r); return p; } // a hand-drawn square button looks off: those stay round
            float k = RoundK; RoundK = Math.Max(RoundK, 0.6f); var q = RR(r, r.Height / 2); RoundK = k; return q;
        }

        // a highlight ring that sits right on the edge of a rounded shape (radius rad): the stroke's inner side touches
        // the shape all the way round, so there is no gap and no uneven sides (growing by a percentage made the long
        // sides stand further off than the short ones, and a bigger corner left wedges at the corners)
        public static GraphicsPath Hug(RectangleF r, float rad, float penW)
        {
            float o = penW / 2 - 0.35f; r.Inflate(o, o);
            if (Corner == 3)
            {
                // hand drawn: a quick scribble around it, drawn twice and a little off, that redraws itself about eight
                // times a second like a cartoon line
                int frame = Environment.TickCount / 125;
                boil = frame * 7919;
                var p = Shaped(r, Math.Min(r.Height / 2, rad + o));
                boil += 104729; var r2 = r; r2.Inflate(1.5f, 1f); r2.Offset(0.8f, -0.6f);
                using (var p2 = Shaped(r2, Math.Min(r2.Height / 2, rad + o + 1))) p.AddPath(p2, false);
                boil = 0;
                return p;
            }
            return RR(r, Math.Min(r.Height / 2, rad + o));
        }
        static int boil; // added to the hand-drawn shape's seed: a new wobble each time it changes

        public static RectangleF Grow(RectangleF r, float s)
        {
            float w = r.Width * s, h = r.Height * s;
            return new RectangleF(r.X + (r.Width - w) / 2, r.Y + (r.Height - h) / 2, w, h);
        }

        public static RectangleF Lerp(RectangleF a, RectangleF b, float k)
        {
            return new RectangleF(a.X + (b.X - a.X) * k, a.Y + (b.Y - a.Y) * k, a.Width + (b.Width - a.Width) * k, a.Height + (b.Height - a.Height) * k);
        }

        public static float Clamp01(float v) { return v < 0 ? 0 : v > 1 ? 1 : v; }
        public static float EaseOut(float x) { x = Clamp01(x); return 1 - (1 - x) * (1 - x) * (1 - x); }
        public static float EaseInOut(float x) { x = Clamp01(x); return x < 0.5f ? 4 * x * x * x : 1 - (float)Math.Pow(-2 * x + 2, 3) / 2; }
        public static float EaseBack(float x)
        {
            x = Clamp01(x); const float c1 = 1.70158f, c3 = c1 + 1;
            return 1 + c3 * (float)Math.Pow(x - 1, 3) + c1 * (float)Math.Pow(x - 1, 2);
        }
    }
}
