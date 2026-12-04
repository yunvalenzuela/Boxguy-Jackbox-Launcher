// Drawing to the screen: the Gfx wrapper over Direct2D (fast) and GDI+ (fallback).

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Runtime.InteropServices;

namespace JackboxPartyLauncher
{
    // ---- Gfx: the one drawing surface every screen draws on. It is either a normal GDI+ Graphics (pictures made
    // ahead of time, snapshots, computers without a graphics card) or Direct2D on the graphics card (the window).
    // Every screen calls the same methods; on the card each shape, picture and gradient is drawn by the GPU,
    // so the processor no longer fills every pixel of a full screen frame.
    // Value-type 2D affine matrix (GDI+ row-vector layout: [M11 M12; M21 M22; Dx Dy]) used on the Direct2D path
    // to avoid allocating and leaking native GDI+ Matrix handles on every frame and Save/Restore pair.
    struct Mat2D
    {
        public float M11, M12, M21, M22, Dx, Dy;
        public static readonly Mat2D Identity = new Mat2D { M11 = 1, M22 = 1 };
        public static Mat2D From(Matrix m) { var e = m.Elements; return new Mat2D { M11 = e[0], M12 = e[1], M21 = e[2], M22 = e[3], Dx = e[4], Dy = e[5] }; }
        public Matrix ToMatrix() { return new Matrix(M11, M12, M21, M22, Dx, Dy); }
        public void Translate(float x, float y) { Dx += x * M11 + y * M21; Dy += x * M12 + y * M22; }
        public void Scale(float x, float y) { M11 *= x; M12 *= x; M21 *= y; M22 *= y; }
        public void Rotate(float deg)
        {
            double rad = deg * (Math.PI / 180.0);
            float c = (float)Math.Cos(rad), s = (float)Math.Sin(rad);
            float n11 = c * M11 + s * M21, n12 = c * M12 + s * M22;
            float n21 = -s * M11 + c * M21, n22 = -s * M12 + c * M22;
            M11 = n11; M12 = n12; M21 = n21; M22 = n22;
        }
        public void Prepend(float a11, float a12, float a21, float a22, float adx, float ady)
        {
            float n11 = a11 * M11 + a12 * M21, n12 = a11 * M12 + a12 * M22;
            float n21 = a21 * M11 + a22 * M21, n22 = a21 * M12 + a22 * M22;
            float ndx = adx * M11 + ady * M21 + Dx, ndy = adx * M12 + ady * M22 + Dy;
            M11 = n11; M12 = n12; M21 = n21; M22 = n22; Dx = ndx; Dy = ndy;
        }
        public RectangleF TransformBounds(RectangleF r)
        {
            float x0 = r.Left, y0 = r.Top, x1 = r.Right, y1 = r.Bottom;
            float px0 = x0 * M11 + y0 * M21 + Dx, py0 = x0 * M12 + y0 * M22 + Dy;
            float px1 = x1 * M11 + y0 * M21 + Dx, py1 = x1 * M12 + y0 * M22 + Dy;
            float px2 = x0 * M11 + y1 * M21 + Dx, py2 = x0 * M12 + y1 * M22 + Dy;
            float px3 = x1 * M11 + y1 * M21 + Dx, py3 = x1 * M12 + y1 * M22 + Dy;
            float l = Math.Min(Math.Min(px0, px1), Math.Min(px2, px3));
            float t = Math.Min(Math.Min(py0, py1), Math.Min(py2, py3));
            float rr = Math.Max(Math.Max(px0, px1), Math.Max(px2, px3));
            float b = Math.Max(Math.Max(py0, py1), Math.Max(py2, py3));
            return RectangleF.FromLTRB(l, t, rr, b);
        }
    }
    struct GfxState { public Mat2D M; public int Depth; public SmoothingMode Sm; public InterpolationMode Im; public PixelOffsetMode Pm; public GraphicsState G; public bool Valid; }
    struct GfxClip { public Region R; public int Depth; }
    sealed class RRInfo { public RectangleF R; public float Rad; public bool Ellipse; }
    struct ShapeKey : IEquatable<ShapeKey>
    {
        public int C, X, Y, W, H, R;
        public ShapeKey(int c, RectangleF r, float rad) { C = c; X = (int)Math.Round(r.X * 4); Y = (int)Math.Round(r.Y * 4); W = (int)Math.Round(r.Width * 4); H = (int)Math.Round(r.Height * 4); R = (int)Math.Round(rad * 4); }
        public bool Equals(ShapeKey o) { return C == o.C && X == o.X && Y == o.Y && W == o.W && H == o.H && R == o.R; }
        public override bool Equals(object obj) { return obj is ShapeKey && Equals((ShapeKey)obj); }
        public override int GetHashCode() { unchecked { int h = C * 397 ^ X; h = h * 397 ^ Y; h = h * 397 ^ W; h = h * 397 ^ H; return h * 397 ^ R; } }
    }
    sealed class ShapeBox { public ShapeKey Key; public bool Static; }
    sealed class LinInfo { public PointF A, B; public Color C1, C2; }
    sealed class TexInfo { public Image Img; public float Alpha = 1; }
    sealed class AlphaBox { public float A = 1; }

    sealed class Gfx
    {
        // ---- what the card needs to know about GDI+ objects it cannot read back
        static readonly System.Runtime.CompilerServices.ConditionalWeakTable<GraphicsPath, RRInfo> rrTable = new System.Runtime.CompilerServices.ConditionalWeakTable<GraphicsPath, RRInfo>();
        static readonly System.Runtime.CompilerServices.ConditionalWeakTable<GraphicsPath, ShapeBox> shapeTable = new System.Runtime.CompilerServices.ConditionalWeakTable<GraphicsPath, ShapeBox>();
        static readonly System.Runtime.CompilerServices.ConditionalWeakTable<LinearGradientBrush, LinInfo> linTable = new System.Runtime.CompilerServices.ConditionalWeakTable<LinearGradientBrush, LinInfo>();
        static readonly System.Runtime.CompilerServices.ConditionalWeakTable<TextureBrush, TexInfo> texTable = new System.Runtime.CompilerServices.ConditionalWeakTable<TextureBrush, TexInfo>();
        static readonly System.Runtime.CompilerServices.ConditionalWeakTable<ImageAttributes, AlphaBox> alphaTable = new System.Runtime.CompilerServices.ConditionalWeakTable<ImageAttributes, AlphaBox>();
        static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Image, AlphaBox> verTable = new System.Runtime.CompilerServices.ConditionalWeakTable<Image, AlphaBox>();
        public static void MarkRR(GraphicsPath p, RectangleF r, float rad) { try { rrTable.Add(p, new RRInfo { R = r, Rad = rad }); } catch { } }
        public static void MarkEllipse(GraphicsPath p, RectangleF r) { try { rrTable.Add(p, new RRInfo { R = r, Ellipse = true }); } catch { } }
        public static void MarkShape(GraphicsPath p, int corner, RectangleF r, float rad) { try { shapeTable.Add(p, new ShapeBox { Key = new ShapeKey(corner, r, rad) }); } catch { } }
        public static void MarkStatic(GraphicsPath p) { try { shapeTable.Add(p, new ShapeBox { Static = true }); } catch { } }
        public static LinearGradientBrush Lin(RectangleF r, Color a, Color b, LinearGradientMode mode)
        {
            var br = new LinearGradientBrush(r, a, b, mode) { WrapMode = WrapMode.TileFlipXY };
            var li = mode == LinearGradientMode.Vertical ? new LinInfo { A = new PointF(r.X + r.Width / 2, r.Top), B = new PointF(r.X + r.Width / 2, r.Bottom), C1 = a, C2 = b }
                                                         : new LinInfo { A = new PointF(r.Left, r.Y + r.Height / 2), B = new PointF(r.Right, r.Y + r.Height / 2), C1 = a, C2 = b };
            try { linTable.Add(br, li); } catch { }
            return br;
        }
        public static TextureBrush Tex(Image img, WrapMode wm) { var t = new TextureBrush(img, wm); try { texTable.Add(t, new TexInfo { Img = img }); } catch { } return t; }
        public static TextureBrush Tex(Image img, ImageAttributes ia, float alpha)
        {
            var t = new TextureBrush(img, new RectangleF(0, 0, img.Width, img.Height), ia);
            try { texTable.Add(t, new TexInfo { Img = img, Alpha = alpha }); } catch { }
            return t;
        }
        static readonly ColorMatrix alphaCm = new ColorMatrix();
        static readonly PointF[] quadPts = new PointF[3];
        public static void SetAlpha(ImageAttributes ia, float a)
        {
            alphaCm.Matrix33 = a;
            ia.SetColorMatrix(alphaCm);
            AlphaBox b; if (alphaTable.TryGetValue(ia, out b)) b.A = a; else try { alphaTable.Add(ia, new AlphaBox { A = a }); } catch { }
        }
        public static LinInfo LinOf(LinearGradientBrush b) { LinInfo li; return linTable.TryGetValue(b, out li) ? li : null; }
        public static TexInfo TexOf(TextureBrush b) { TexInfo ti; return texTable.TryGetValue(b, out ti) ? ti : null; }
        static float AlphaOf(ImageAttributes ia) { if (ia == null) return 1; AlphaBox b; return alphaTable.TryGetValue(ia, out b) ? b.A : 1; }
        // a picture that was drawn into again: the card's copy is made new
        public static void Touch(Image img) { if (img == null) return; AlphaBox b; if (verTable.TryGetValue(img, out b)) b.A += 1; else try { verTable.Add(img, new AlphaBox { A = 1 }); } catch { } }
        public static Graphics Open(Image img) { Touch(img); return Graphics.FromImage(img); }
        static float VerOf(Image img) { AlphaBox b; return verTable.TryGetValue(img, out b) ? b.A : 0; }

        static readonly Bitmap measureBmp = new Bitmap(1, 1);
        static readonly Graphics mg = Gfx.Open(measureBmp);

        // ---------------------------------------------------------------- GDI+ side
        readonly Graphics G;
        readonly D2DCore D;
        public Gfx(Graphics g) { G = g; }
        public Gfx(D2DCore d) { D = d; m = Mat2D.Identity; }
        public static implicit operator Gfx(Graphics g) { return g == null ? null : new Gfx(g); }
        public bool OnCard { get { return D != null; } }
        public Graphics Gdi { get { return G; } }

        // ---------------------------------------------------------------- card state
        Mat2D m; bool mDirty = true, elDirty = true; readonly float[] el = new float[6];
        // the six numbers of the current transform, without making a new object each time on the card
        public float[] Elements
        {
            get
            {
                if (G != null) { using (var t = G.Transform) return t.Elements; }
                if (elDirty) { el[0] = m.M11; el[1] = m.M12; el[2] = m.M21; el[3] = m.M22; el[4] = m.Dx; el[5] = m.Dy; elDirty = false; }
                return el;
            }
        }
        // a ready-made picture copied 1:1 onto screen pixels at whole-pixel spot (dx, dy): text and tile pictures
        public void BlitPixels(Image img, int dx, int dy, float alpha, ImageAttributes gdiAttr)
        {
            if (G != null)
            {
                var saved = G.Transform; var imo = G.InterpolationMode;
                G.ResetTransform(); G.InterpolationMode = InterpolationMode.NearestNeighbor;
                var dest = new Rectangle(dx, dy, img.Width, img.Height);
                if (alpha >= 0.998f) G.DrawImage(img, dest);
                else { alphaCm.Matrix33 = alpha; gdiAttr.SetColorMatrix(alphaCm); G.DrawImage(img, dest, 0, 0, img.Width, img.Height, GraphicsUnit.Pixel, gdiAttr); }
                G.InterpolationMode = imo; G.Transform = saved; saved.Dispose();
                return;
            }
            if (alpha <= 0.002f) return;
            int bw, bh;
            IntPtr bmp = D.BitmapFor(img, VerOf(img), out bw, out bh); if (bmp == IntPtr.Zero) return;
            D.SetTransform(1, 0, 0, 1, 0, 0); mDirty = true; // straight in window pixels; the next shape puts the transform back
            D.DrawBitmap(bmp, new RectangleF(dx, dy, bw, bh), new RectangleF(0, 0, bw, bh), Math.Min(1f, alpha), 0);
        }
        SmoothingMode sm = SmoothingMode.None; InterpolationMode im = InterpolationMode.Bilinear; PixelOffsetMode pm = PixelOffsetMode.Default;
        CompositingMode cm = CompositingMode.SourceOver; CompositingQuality cq = CompositingQuality.Default; TextRenderingHint th = TextRenderingHint.AntiAlias;
        readonly List<int> clips = new List<int>(); // 0: an axis-aligned clip, 1: a layer
        readonly List<RectangleF> clipBounds = new List<RectangleF>(); // the clip in window pixels, after each push
        public int BaseDepth;

        public SmoothingMode SmoothingMode { get { return G != null ? G.SmoothingMode : sm; } set { if (G != null) G.SmoothingMode = value; else { if (sm != value) { sm = value; D.SetAA(value == SmoothingMode.AntiAlias || value == SmoothingMode.HighQuality); mDirty = elDirty = true; } } } }
        public InterpolationMode InterpolationMode { get { return G != null ? G.InterpolationMode : im; } set { if (G != null) G.InterpolationMode = value; else im = value; } }
        public PixelOffsetMode PixelOffsetMode { get { return G != null ? G.PixelOffsetMode : pm; } set { if (G != null) G.PixelOffsetMode = value; else if (pm != value) { pm = value; mDirty = elDirty = true; } } }
        public CompositingMode CompositingMode { get { return G != null ? G.CompositingMode : cm; } set { if (G != null) G.CompositingMode = value; else cm = value; } }
        public CompositingQuality CompositingQuality { get { return G != null ? G.CompositingQuality : cq; } set { if (G != null) G.CompositingQuality = value; else cq = value; } }
        public TextRenderingHint TextRenderingHint { get { return G != null ? G.TextRenderingHint : th; } set { if (G != null) G.TextRenderingHint = value; else th = value; } }
        public float DpiX { get { return G != null ? G.DpiX : 96f; } }

        // ---- transforms
        public Matrix Transform
        {
            get { return G != null ? G.Transform : m.ToMatrix(); }
            set { if (G != null) G.Transform = value; else { m = Mat2D.From(value); mDirty = elDirty = true; } }
        }
        public void ResetTransform() { if (G != null) G.ResetTransform(); else { m = Mat2D.Identity; mDirty = elDirty = true; } }
        public void TranslateTransform(float x, float y) { if (G != null) G.TranslateTransform(x, y); else { m.Translate(x, y); mDirty = elDirty = true; } }
        public void ScaleTransform(float x, float y) { if (G != null) G.ScaleTransform(x, y); else { m.Scale(x, y); mDirty = elDirty = true; } }
        public void RotateTransform(float a) { if (G != null) G.RotateTransform(a); else { m.Rotate(a); mDirty = elDirty = true; } }
        bool shapeOffset; // GDI+ puts pixel centers on whole numbers unless told otherwise; the card on halves
        void Sync(bool shape)
        {
            bool off = shape && pm != PixelOffsetMode.Half && pm != PixelOffsetMode.HighQuality;
            if (!mDirty && off == shapeOffset) return;
            D.SetTransform(m.M11, m.M12, m.M21, m.M22, m.Dx + (off ? 0.5f : 0), m.Dy + (off ? 0.5f : 0));
            shapeOffset = off; mDirty = false;
        }
        bool Rotated { get { return Math.Abs(m.M12) > 1e-5f || Math.Abs(m.M21) > 1e-5f; } }
        RectangleF ToDevice(RectangleF r) { return m.TransformBounds(r); }
        RectangleF CurClip { get { return clipBounds.Count > 0 ? clipBounds[clipBounds.Count - 1] : new RectangleF(-1e6f, -1e6f, 2e6f, 2e6f); } }

        // ---- save and restore
        public GfxState Save()
        {
            if (G != null) return new GfxState { G = G.Save(), Valid = true };
            return new GfxState { M = m, Depth = clips.Count, Sm = sm, Im = im, Pm = pm, Valid = true };
        }
        public void Restore(GfxState s)
        {
            if (!s.Valid) return;
            if (G != null) { G.Restore(s.G); return; }
            PopTo(s.Depth);
            m = s.M; mDirty = elDirty = true;
            SmoothingMode = s.Sm; im = s.Im; pm = s.Pm;
        }

        // ---- clipping
        public GfxClip Clip
        {
            get { return G != null ? new GfxClip { R = G.Clip } : new GfxClip { Depth = clips.Count }; }
            set { if (G != null) { G.Clip = value.R; if (value.R != null) value.R.Dispose(); } else PopTo(value.Depth); }
        }
        public void PopTo(int depth)
        {
            depth = Math.Max(0, depth);
            while (clips.Count > depth)
            {
                int k = clips[clips.Count - 1]; clips.RemoveAt(clips.Count - 1); clipBounds.RemoveAt(clipBounds.Count - 1);
                if (k == 0) D.PopAxis(); else D.PopLayer();
            }
        }
        public void ResetClip() { if (G != null) G.ResetClip(); else PopTo(BaseDepth); }
        public void SetClip(RectangleF r) { SetClip(r, CombineMode.Replace); }
        public void SetClip(Rectangle r) { SetClip((RectangleF)r, CombineMode.Replace); }
        public void SetClip(RectangleF r, CombineMode mode)
        {
            if (G != null) { G.SetClip(r, mode); return; }
            if (mode == CombineMode.Replace) PopTo(BaseDepth);
            var dev = RectangleF.Intersect(CurClip, ToDevice(r));
            if (Rotated)
            {
                using (var gp = new GraphicsPath()) { gp.AddRectangle(r); PushLayer(gp, dev); }
                return;
            }
            Sync(false);
            D.PushAxis(r);
            clips.Add(0); clipBounds.Add(dev);
        }
        public void SetClip(GraphicsPath p, CombineMode mode)
        {
            if (G != null) { G.SetClip(p, mode); return; }
            if (mode == CombineMode.Replace) PopTo(BaseDepth);
            var dev = RectangleF.Intersect(CurClip, ToDevice(p.GetBounds()));
            PushLayer(p, dev);
        }
        void PushLayer(GraphicsPath p, RectangleF dev)
        {
            Sync(false);
            bool owned;
            IntPtr geo = GeoFor(p, true, out owned);
            var pb = p.GetBounds();
            if (geo == IntPtr.Zero) { D.PushAxis(pb); clips.Add(0); clipBounds.Add(dev); return; }
            D.PushLayer(geo, RectangleF.Inflate(pb, 2, 2), sm == SmoothingMode.AntiAlias || sm == SmoothingMode.HighQuality);
            if (owned) D2DCore.Release(geo);
            clips.Add(1); clipBounds.Add(dev);
        }
        IntPtr GeoFor(GraphicsPath p, bool filled, out bool owned)
        {
            ShapeBox sb;
            if (shapeTable.TryGetValue(p, out sb))
            {
                owned = false;
                return sb.Static ? D.CachedStaticGeo(p, filled) : D.CachedShapeGeo(sb.Key, p, filled);
            }
            owned = true;
            return D.Geometry(p, filled);
        }
        public bool IsVisible(RectangleF r)
        {
            if (G != null) return G.IsVisible(r);
            return CurClip.IntersectsWith(ToDevice(r));
        }

        // ---- filling and outlining
        public void Clear(Color c) { if (G != null) G.Clear(c); else D.Clear(c); }

        public void FillPath(Brush b, GraphicsPath p)
        {
            if (G != null) { G.FillPath(b, p); return; }
            Sync(true);
            RRInfo rr;
            if (rrTable.TryGetValue(p, out rr))
            {
                using (var br = D.BrushFor(b, this))
                    if (br.Ok)
                    {
                        if (rr.Ellipse) D.FillEllipse(rr.R, br.P);
                        else if (rr.Rad <= 0.25f) D.FillRect(rr.R, br.P);
                        else D.FillRR(rr.R, rr.Rad, br.P);
                    }
                return;
            }
            bool owned;
            IntPtr geo = GeoFor(p, true, out owned); if (geo == IntPtr.Zero) return;
            using (var br = D.BrushFor(b, this)) if (br.Ok) D.FillGeo(geo, br.P);
            if (owned) D2DCore.Release(geo);
        }
        public void DrawPath(Pen pen, GraphicsPath p)
        {
            if (G != null) { G.DrawPath(pen, p); return; }
            Sync(true);
            RRInfo rr;
            if (rrTable.TryGetValue(p, out rr))
            {
                using (var br = D.PenBrush(pen))
                    if (br.Ok)
                    {
                        if (rr.Ellipse) D.DrawEllipse(rr.R, br.P, pen.Width, D.Stroke(pen));
                        else if (rr.Rad <= 0.25f) D.DrawRect(rr.R, br.P, pen.Width, D.Stroke(pen));
                        else D.DrawRR(rr.R, rr.Rad, br.P, pen.Width, D.Stroke(pen));
                    }
                return;
            }
            bool owned;
            IntPtr geo = GeoFor(p, false, out owned); if (geo == IntPtr.Zero) return;
            using (var br = D.PenBrush(pen)) if (br.Ok) D.DrawGeo(geo, br.P, pen.Width, D.Stroke(pen));
            if (owned) D2DCore.Release(geo);
        }
        public void FillRectangle(Brush b, RectangleF r)
        {
            if (G != null) { G.FillRectangle(b, r); return; }
            Sync(true);
            using (var br = D.BrushFor(b, this)) if (br.Ok) D.FillRect(r, br.P);
        }
        public void FillRectangle(Brush b, Rectangle r) { FillRectangle(b, (RectangleF)r); }
        public void FillRectangle(Brush b, float x, float y, float w, float h) { FillRectangle(b, new RectangleF(x, y, w, h)); }
        public void FillRectangle(Brush b, int x, int y, int w, int h) { FillRectangle(b, new RectangleF(x, y, w, h)); }
        public void DrawRectangle(Pen pen, float x, float y, float w, float h)
        {
            if (G != null) { G.DrawRectangle(pen, x, y, w, h); return; }
            Sync(true);
            using (var br = D.PenBrush(pen)) if (br.Ok) D.DrawRect(new RectangleF(x, y, w, h), br.P, pen.Width, D.Stroke(pen));
        }
        public void DrawRectangle(Pen pen, Rectangle r) { DrawRectangle(pen, r.X, r.Y, r.Width, r.Height); }
        public void FillEllipse(Brush b, RectangleF r)
        {
            if (G != null) { G.FillEllipse(b, r); return; }
            Sync(true);
            using (var br = D.BrushFor(b, this)) if (br.Ok) D.FillEllipse(r, br.P);
        }
        public void FillEllipse(Brush b, float x, float y, float w, float h) { FillEllipse(b, new RectangleF(x, y, w, h)); }
        // fast radial glow: on Direct2D uses cached gradient stops + native FillEllipse (zero GraphicsPath, zero PathGradientBrush, zero thrown exceptions)
        public void FillRadialGlow(float cx, float cy, float r, Color center, Color edge)
        {
            if (center.A == 0 && edge.A == 0) return;
            if (G != null)
            {
                using (var path = new GraphicsPath())
                {
                    path.AddEllipse(cx - r, cy - r, r * 2, r * 2);
                    using (var b = new PathGradientBrush(path) { CenterColor = center, SurroundColors = new[] { edge } })
                        G.FillPath(b, path);
                }
                return;
            }
            Sync(true);
            D.FillRadialGlow(cx, cy, r, center, edge);
        }
        public void DrawEllipse(Pen pen, RectangleF r)
        {
            if (G != null) { G.DrawEllipse(pen, r); return; }
            Sync(true);
            using (var br = D.PenBrush(pen)) if (br.Ok) D.DrawEllipse(r, br.P, pen.Width, D.Stroke(pen));
        }
        public void DrawEllipse(Pen pen, float x, float y, float w, float h) { DrawEllipse(pen, new RectangleF(x, y, w, h)); }
        public void DrawLine(Pen pen, float x1, float y1, float x2, float y2)
        {
            if (G != null) { G.DrawLine(pen, x1, y1, x2, y2); return; }
            Sync(true);
            using (var br = D.PenBrush(pen)) if (br.Ok) D.DrawLine(x1, y1, x2, y2, br.P, pen.Width, D.Stroke(pen));
        }
        public void DrawLine(Pen pen, PointF a, PointF b) { DrawLine(pen, a.X, a.Y, b.X, b.Y); }
        void ViaPath(Action<GraphicsPath> build, Pen pen, Brush fill)
        {
            using (var gp = new GraphicsPath()) { build(gp); if (fill != null) FillPath(fill, gp); else DrawPath(pen, gp); }
        }
        public void DrawLines(Pen pen, PointF[] pts)
        {
            if (G != null) { G.DrawLines(pen, pts); return; }
            if (pts == null || pts.Length < 2) return;
            Sync(true);
            IntPtr geo = D.PolyGeo(pts, false, false); if (geo == IntPtr.Zero) return;
            using (var br = D.PenBrush(pen)) if (br.Ok) D.DrawGeo(geo, br.P, pen.Width, D.Stroke(pen));
            D2DCore.Release(geo);
        }
        public void DrawPolygon(Pen pen, PointF[] pts)
        {
            if (G != null) { G.DrawPolygon(pen, pts); return; }
            if (pts == null || pts.Length < 2) return;
            Sync(true);
            IntPtr geo = D.PolyGeo(pts, true, false); if (geo == IntPtr.Zero) return;
            using (var br = D.PenBrush(pen)) if (br.Ok) D.DrawGeo(geo, br.P, pen.Width, D.Stroke(pen));
            D2DCore.Release(geo);
        }
        public void FillPolygon(Brush b, PointF[] pts)
        {
            if (G != null) { G.FillPolygon(b, pts); return; }
            if (pts == null || pts.Length < 3) return;
            Sync(true);
            IntPtr geo = D.PolyGeo(pts, true, true); if (geo == IntPtr.Zero) return;
            using (var br = D.BrushFor(b, this)) if (br.Ok) D.FillGeo(geo, br.P);
            D2DCore.Release(geo);
        }
        public void DrawArc(Pen pen, float x, float y, float w, float h, float start, float sweep) { if (G != null) { G.DrawArc(pen, x, y, w, h, start, sweep); return; } ViaPath(gp => gp.AddArc(x, y, w, h, start, sweep), pen, null); }

        // ---- pictures
        public void DrawImage(Image img, RectangleF dst)
        {
            if (G != null) { G.DrawImage(img, dst); return; }
            PicFull(img, dst, 1f);
        }
        public void DrawImage(Image img, Rectangle dst) { if (G != null) { G.DrawImage(img, dst); return; } PicFull(img, (RectangleF)dst, 1f); }
        public void DrawImage(Image img, float x, float y, float w, float h) { if (G != null) { G.DrawImage(img, x, y, w, h); return; } PicFull(img, new RectangleF(x, y, w, h), 1f); }
        public void DrawImage(Image img, Rectangle dst, float sx, float sy, float sw, float sh, GraphicsUnit u)
        {
            if (G != null) { G.DrawImage(img, dst, sx, sy, sw, sh, u); return; }
            Pic(img, dst, new RectangleF(sx, sy, sw, sh), 1f);
        }
        public void DrawImage(Image img, Rectangle dst, float sx, float sy, float sw, float sh, GraphicsUnit u, ImageAttributes ia)
        {
            if (G != null) { G.DrawImage(img, dst, sx, sy, sw, sh, u, ia); return; }
            Pic(img, dst, new RectangleF(sx, sy, sw, sh), AlphaOf(ia));
        }
        public void DrawImage(Image img, Rectangle dst, int sx, int sy, int sw, int sh, GraphicsUnit u, ImageAttributes ia)
        {
            if (G != null) { G.DrawImage(img, dst, sx, sy, sw, sh, u, ia); return; }
            Pic(img, dst, new RectangleF(sx, sy, sw, sh), AlphaOf(ia));
        }
        public void DrawImage(Image img, PointF[] pts, RectangleF src, GraphicsUnit u, ImageAttributes ia)
        {
            if (G != null) { G.DrawImage(img, pts, src, u, ia); return; }
            // a parallelogram: the picture is placed by a transform that maps its corners onto the three points
            float sw = Math.Max(1e-3f, src.Width), sh = Math.Max(1e-3f, src.Height);
            var keep = m;
            m.Prepend((pts[1].X - pts[0].X) / sw, (pts[1].Y - pts[0].Y) / sw, (pts[2].X - pts[0].X) / sh, (pts[2].Y - pts[0].Y) / sh, pts[0].X, pts[0].Y);
            mDirty = elDirty = true;
            Pic(img, new RectangleF(0, 0, sw, sh), src, AlphaOf(ia));
            m = keep; mDirty = elDirty = true;
        }
        public void DrawImageUnscaled(Image img, int x, int y)
        {
            if (G != null) { G.DrawImageUnscaled(img, x, y); return; }
            if (img == null) return;
            Sync(false);
            int bw, bh;
            IntPtr bmp = D.BitmapFor(img, VerOf(img), out bw, out bh); if (bmp == IntPtr.Zero) return;
            D.DrawBitmap(bmp, new RectangleF(x, y, bw, bh), new RectangleF(0, 0, bw, bh), 1f, im == InterpolationMode.NearestNeighbor ? 0 : 1);
        }
        // a picture with a see-through amount (used by the text and picture caches)
        public void DrawImageAlpha(Image img, RectangleF dst, float alpha, ImageAttributes gdiAttr)
        {
            if (G != null)
            {
                if (alpha >= 0.998f) { G.DrawImage(img, dst); return; }
                alphaCm.Matrix33 = alpha; gdiAttr.SetColorMatrix(alphaCm);
                quadPts[0] = dst.Location; quadPts[1] = new PointF(dst.Right, dst.Y); quadPts[2] = new PointF(dst.X, dst.Bottom);
                G.DrawImage(img, quadPts, new RectangleF(0, 0, img.Width, img.Height), GraphicsUnit.Pixel, gdiAttr);
                return;
            }
            PicFull(img, dst, alpha);
        }
        void PicFull(Image img, RectangleF dst, float alpha)
        {
            if (img == null || alpha <= 0.002f || dst.Width <= 0 || dst.Height <= 0) return;
            Sync(false);
            int bw, bh;
            IntPtr bmp = D.BitmapFor(img, VerOf(img), out bw, out bh);
            if (bmp == IntPtr.Zero) return;
            D.DrawBitmap(bmp, dst, new RectangleF(0, 0, bw, bh), Math.Min(1f, alpha), im == InterpolationMode.NearestNeighbor ? 0 : 1);
        }
        void Pic(Image img, RectangleF dst, RectangleF src, float alpha)
        {
            if (img == null || alpha <= 0.002f || dst.Width <= 0 || dst.Height <= 0) return;
            Sync(false);
            int bw, bh;
            IntPtr bmp = D.BitmapFor(img, VerOf(img), out bw, out bh);
            if (bmp == IntPtr.Zero) return;
            D.DrawBitmap(bmp, dst, src, Math.Min(1f, alpha), im == InterpolationMode.NearestNeighbor ? 0 : 1);
        }

        // ---- text (only the few places that do not use the text cache)
        public SizeF MeasureString(string s, Font f, PointF at, StringFormat sf) { return G != null ? G.MeasureString(s, f, at, sf) : mg.MeasureString(s, f, at, sf); }
        public void DrawString(string s, Font f, Brush b, float x, float y, StringFormat sf)
        {
            if (G != null) { G.DrawString(s, f, b, x, y, sf); return; }
            var sz = mg.MeasureString(s, f, PointF.Empty, sf);
            TextPic(s, f, b, new RectangleF(x, y, sz.Width + 4, sz.Height + 4), sf, false);
        }
        public void DrawString(string s, Font f, Brush b, RectangleF r, StringFormat sf)
        {
            if (G != null) { G.DrawString(s, f, b, r, sf); return; }
            TextPic(s, f, b, r, sf, true);
        }
        void TextPic(string s, Font f, Brush b, RectangleF r, StringFormat sf, bool boxed)
        {
            var sb = b as SolidBrush; if (sb == null || string.IsNullOrEmpty(s) || r.Width < 1 || r.Height < 1) return;
            float k = (float)Math.Sqrt(m.M11 * m.M11 + m.M12 * m.M12); if (k < 0.05f) return;
            string key = s + "|" + f.Name + f.Size + f.Style + "|" + sb.Color.ToArgb() + "|" + r.Width + "x" + r.Height + "|" + k + (sf != null ? "|" + (int)sf.Alignment + (int)sf.FormatFlags : "");
            var bmp = D.TextBitmap(key, () =>
            {
                var bm = new Bitmap(Math.Max(1, (int)Math.Ceiling(r.Width * k)), Math.Max(1, (int)Math.Ceiling(r.Height * k)), PixelFormat.Format32bppPArgb);
                using (var tg = Gfx.Open(bm))
                {
                    tg.TextRenderingHint = TextRenderingHint.AntiAlias; tg.ScaleTransform(k, k);
                    using (var tb = new SolidBrush(sb.Color))
                    {
                        if (boxed) tg.DrawString(s, f, tb, new RectangleF(0, 0, r.Width, r.Height), sf);
                        else tg.DrawString(s, f, tb, 0, 0, sf);
                    }
                }
                return bm;
            });
            if (bmp != null) Pic(bmp, r, new RectangleF(0, 0, bmp.Width, bmp.Height), 1f);
        }
    }

    // ---- the graphics card side of Gfx: Direct2D through its COM tables
    sealed class D2DCore : IDisposable
    {
        [StructLayout(LayoutKind.Sequential)] public struct PixFmt { public int Format, Alpha; }
        [StructLayout(LayoutKind.Sequential)] struct RTProps { public int Type; public PixFmt Px; public float DpiX, DpiY; public int Usage, MinLevel; }
        [StructLayout(LayoutKind.Sequential)] struct HwndProps { public IntPtr Hwnd; public uint W, H; public int Present; }
        [StructLayout(LayoutKind.Sequential)] struct BmpProps { public PixFmt Px; public float DpiX, DpiY; }
        [StructLayout(LayoutKind.Sequential)] struct SizeU { public uint W, H; }
        [StructLayout(LayoutKind.Sequential)] struct RectF { public float L, T, R, B; public RectF(RectangleF r) { L = r.Left; T = r.Top; R = r.Right; B = r.Bottom; } }
        [StructLayout(LayoutKind.Sequential)] struct Pt { public float X, Y; public Pt(float x, float y) { X = x; Y = y; } public Pt(PointF p) { X = p.X; Y = p.Y; } }
        [StructLayout(LayoutKind.Sequential)] struct ColorF { public float R, G, B, A; public ColorF(Color c) { R = c.R / 255f; G = c.G / 255f; B = c.B / 255f; A = c.A / 255f; } }
        [StructLayout(LayoutKind.Sequential)] struct Mat { public float M11, M12, M21, M22, Dx, Dy; }
        [StructLayout(LayoutKind.Sequential)] struct RRect { public RectF R; public float Rx, Ry; }
        [StructLayout(LayoutKind.Sequential)] struct Ell { public Pt C; public float Rx, Ry; }
        [StructLayout(LayoutKind.Sequential)] struct Bez { public Pt A, B, C; }
        [StructLayout(LayoutKind.Sequential)] struct StrokeProps { public int StartCap, EndCap, DashCap, LineJoin; public float MiterLimit; public int DashStyle; public float DashOffset; }
        [StructLayout(LayoutKind.Sequential)] struct BrushProps { public float Opacity; public Mat T; }
        [StructLayout(LayoutKind.Sequential)] struct BmpBrushProps { public int ExtX, ExtY, Interp; }
        [StructLayout(LayoutKind.Sequential)] struct Stop { public float Pos; public ColorF C; }
        [StructLayout(LayoutKind.Sequential)] struct LinProps { public Pt A, B; }
        [StructLayout(LayoutKind.Sequential)] struct RadProps { public Pt C, O; public float Rx, Ry; }
        [StructLayout(LayoutKind.Sequential)] struct LayerParams { public RectF Bounds; public IntPtr Mask; public int MaskAA; public Mat MaskT; public float Opacity; public IntPtr OpBrush; public int Options; }

        const CallingConvention SC = CallingConvention.StdCall;
        [DllImport("d2d1.dll")] static extern int D2D1CreateFactory(int type, ref Guid riid, IntPtr options, out IntPtr factory);
        [UnmanagedFunctionPointer(SC)] delegate uint ReleaseFn(IntPtr self);
        [UnmanagedFunctionPointer(SC)] delegate int CreateHwndRTFn(IntPtr self, ref RTProps rt, ref HwndProps hw, out IntPtr target);
        [UnmanagedFunctionPointer(SC)] delegate int CreatePathGeoFn(IntPtr self, out IntPtr geo);
        [UnmanagedFunctionPointer(SC)] delegate int CreateStrokeFn(IntPtr self, ref StrokeProps p, IntPtr dashes, uint n, out IntPtr st);
        [UnmanagedFunctionPointer(SC)] delegate int CreateBitmapFn(IntPtr self, SizeU size, IntPtr src, uint pitch, ref BmpProps props, out IntPtr bmp);
        [UnmanagedFunctionPointer(SC)] delegate int CreateBmpBrushFn(IntPtr self, IntPtr bmp, ref BmpBrushProps bp, ref BrushProps p, out IntPtr brush);
        [UnmanagedFunctionPointer(SC)] delegate int CreateSolidFn(IntPtr self, ref ColorF c, IntPtr props, out IntPtr brush);
        [UnmanagedFunctionPointer(SC)] delegate int CreateStopsFn(IntPtr self, [In] Stop[] stops, uint n, int gamma, int extend, out IntPtr coll);
        [UnmanagedFunctionPointer(SC)] delegate int CreateLinFn(IntPtr self, ref LinProps lp, IntPtr props, IntPtr stops, out IntPtr brush);
        [UnmanagedFunctionPointer(SC)] delegate int CreateRadFn(IntPtr self, ref RadProps rp, IntPtr props, IntPtr stops, out IntPtr brush);
        [UnmanagedFunctionPointer(SC)] delegate int CreateLayerFn(IntPtr self, IntPtr size, out IntPtr layer);
        [UnmanagedFunctionPointer(SC)] delegate void DrawLineFn(IntPtr self, Pt a, Pt b, IntPtr brush, float w, IntPtr st);
        [UnmanagedFunctionPointer(SC)] delegate void DrawRectFn(IntPtr self, ref RectF r, IntPtr brush, float w, IntPtr st);
        [UnmanagedFunctionPointer(SC)] delegate void FillRectFn(IntPtr self, ref RectF r, IntPtr brush);
        [UnmanagedFunctionPointer(SC)] delegate void DrawRRFn(IntPtr self, ref RRect r, IntPtr brush, float w, IntPtr st);
        [UnmanagedFunctionPointer(SC)] delegate void FillRRFn(IntPtr self, ref RRect r, IntPtr brush);
        [UnmanagedFunctionPointer(SC)] delegate void DrawEllFn(IntPtr self, ref Ell e, IntPtr brush, float w, IntPtr st);
        [UnmanagedFunctionPointer(SC)] delegate void FillEllFn(IntPtr self, ref Ell e, IntPtr brush);
        [UnmanagedFunctionPointer(SC)] delegate void DrawGeoFn(IntPtr self, IntPtr geo, IntPtr brush, float w, IntPtr st);
        [UnmanagedFunctionPointer(SC)] delegate void FillGeoFn(IntPtr self, IntPtr geo, IntPtr brush, IntPtr opBrush);
        [UnmanagedFunctionPointer(SC)] delegate void DrawBitmapFn(IntPtr self, IntPtr bmp, ref RectF dst, float opacity, int interp, ref RectF src);
        [UnmanagedFunctionPointer(SC)] delegate void SetTransformFn(IntPtr self, ref Mat m);
        [UnmanagedFunctionPointer(SC)] delegate void SetIntFn(IntPtr self, int v);
        [UnmanagedFunctionPointer(SC)] delegate void PushLayerFn(IntPtr self, ref LayerParams p, IntPtr layer);
        [UnmanagedFunctionPointer(SC)] delegate void VoidFn(IntPtr self);
        [UnmanagedFunctionPointer(SC)] delegate void PushAxisFn(IntPtr self, ref RectF r, int aa);
        [UnmanagedFunctionPointer(SC)] delegate void ClearFn(IntPtr self, ref ColorF c);
        [UnmanagedFunctionPointer(SC)] delegate int EndDrawFn(IntPtr self, IntPtr t1, IntPtr t2);
        [UnmanagedFunctionPointer(SC)] delegate int ResizeFn(IntPtr self, ref SizeU size);
        [UnmanagedFunctionPointer(SC)] delegate void SetColorFn(IntPtr self, ref ColorF c);
        [UnmanagedFunctionPointer(SC)] delegate void SetFloatFn(IntPtr self, float v);
        [UnmanagedFunctionPointer(SC)] delegate int OpenFn(IntPtr self, out IntPtr sink);
        [UnmanagedFunctionPointer(SC)] delegate void BeginFigFn(IntPtr self, Pt p, int begin);
        [UnmanagedFunctionPointer(SC)] delegate void AddLineFn(IntPtr self, Pt p);
        [UnmanagedFunctionPointer(SC)] delegate void AddBezFn(IntPtr self, ref Bez b);
        [UnmanagedFunctionPointer(SC)] delegate int CloseFn(IntPtr self);

        static IntPtr Fn(IntPtr obj, int index) { return Marshal.ReadIntPtr(Marshal.ReadIntPtr(obj), index * IntPtr.Size); }
        static T Slot<T>(IntPtr obj, int index) where T : class { return (T)(object)Marshal.GetDelegateForFunctionPointer(Fn(obj, index), typeof(T)); }
        static readonly Dictionary<IntPtr, ReleaseFn> releaseFns = new Dictionary<IntPtr, ReleaseFn>();
        public static void Release(IntPtr o)
        {
            if (o == IntPtr.Zero) return;
            try
            {
                IntPtr fp = Fn(o, 2);
                ReleaseFn fn;
                if (!releaseFns.TryGetValue(fp, out fn))
                {
                    fn = (ReleaseFn)Marshal.GetDelegateForFunctionPointer(fp, typeof(ReleaseFn));
                    releaseFns[fp] = fn;
                }
                fn(o);
            }
            catch { }
        }

        readonly IntPtr hwnd; IntPtr factory, target, solid, layer; uint tw, th;
        public bool Ok { get; private set; }
        public string Why = "", Kind = "";
        int resets;
        public bool InFrame;

        // the target's functions, looked up once (looking them up for every call would cost more than the drawing)
        DrawLineFn dLine; DrawRectFn dRect; FillRectFn fRect; DrawRRFn dRR; FillRRFn fRR; DrawEllFn dEll; FillEllFn fEll;
        DrawGeoFn dGeo; FillGeoFn fGeo; DrawBitmapFn dBmp; SetTransformFn setT; SetIntFn setAA; PushLayerFn pushL; VoidFn popL;
        PushAxisFn pushA; VoidFn popA; ClearFn clear; VoidFn begin; EndDrawFn end; SetColorFn solidColor; CreateBitmapFn mkBmp;
        CreatePathGeoFn mkGeo; CreateStrokeFn mkStroke; CreateSolidFn mkSolid; CreateStopsFn mkStops; CreateLinFn mkLin; CreateRadFn mkRad; CreateBmpBrushFn mkBmpBrush;
        OpenFn openGeo; BeginFigFn sinkBegin; AddLineFn sinkLine; AddBezFn sinkBez; SetIntFn sinkEnd; CloseFn sinkClose; SetIntFn sinkFill;

        public D2DCore(IntPtr hwnd)
        {
            this.hwnd = hwnd;
            try
            {
                var iid = new Guid("06152247-6f50-465a-9245-118bfd3b6007"); // ID2D1Factory
                int hr = D2D1CreateFactory(0, ref iid, IntPtr.Zero, out factory);
                if (hr < 0 || factory == IntPtr.Zero) { Why = "no factory, 0x" + hr.ToString("X8"); return; }
                mkGeo = Slot<CreatePathGeoFn>(factory, 10); mkStroke = Slot<CreateStrokeFn>(factory, 11);
                Ok = true;
            }
            catch (Exception ex) { Why = ex.GetType().Name; Ok = false; }
        }

        bool MakeTarget(uint w, uint h)
        {
            DropDevice();
            var hp = new HwndProps { Hwnd = hwnd, W = w, H = h, Present = 3 }; // keep what is on screen between frames (only the changed part is drawn), do not wait
            foreach (int type in new[] { 2 })   // the graphics card only: without one, the processor draws the old way (Hardware acceleration off)
            {
                var rp = new RTProps { Type = type, Px = new PixFmt { Format = 87, Alpha = 3 }, DpiX = 96, DpiY = 96 };
                int hr = Slot<CreateHwndRTFn>(factory, 14)(factory, ref rp, ref hp, out target);
                if (hr >= 0 && target != IntPtr.Zero)
                {
                    Kind = type == 2 ? "graphics card" : "software"; tw = w; th = h;
                    mkBmp = Slot<CreateBitmapFn>(target, 4); mkBmpBrush = Slot<CreateBmpBrushFn>(target, 7); mkSolid = Slot<CreateSolidFn>(target, 8);
                    mkStops = Slot<CreateStopsFn>(target, 9); mkLin = Slot<CreateLinFn>(target, 10); mkRad = Slot<CreateRadFn>(target, 11);
                    dLine = Slot<DrawLineFn>(target, 15); dRect = Slot<DrawRectFn>(target, 16); fRect = Slot<FillRectFn>(target, 17);
                    dRR = Slot<DrawRRFn>(target, 18); fRR = Slot<FillRRFn>(target, 19); dEll = Slot<DrawEllFn>(target, 20); fEll = Slot<FillEllFn>(target, 21);
                    dGeo = Slot<DrawGeoFn>(target, 22); fGeo = Slot<FillGeoFn>(target, 23); dBmp = Slot<DrawBitmapFn>(target, 26);
                    setT = Slot<SetTransformFn>(target, 30); setAA = Slot<SetIntFn>(target, 32);
                    pushL = Slot<PushLayerFn>(target, 40); popL = Slot<VoidFn>(target, 41); pushA = Slot<PushAxisFn>(target, 45); popA = Slot<VoidFn>(target, 46);
                    clear = Slot<ClearFn>(target, 47); begin = Slot<VoidFn>(target, 48); end = Slot<EndDrawFn>(target, 49);
                    var c = new ColorF(Color.White);
                    if (mkSolid(target, ref c, IntPtr.Zero, out solid) < 0) { Why = "no brush"; return false; }
                    solidColor = Slot<SetColorFn>(solid, 8);
                    if (Slot<CreateLayerFn>(target, 13)(target, IntPtr.Zero, out layer) < 0) layer = IntPtr.Zero;
                    Paths.Trace("Direct2D drawing ready: " + Kind + ", " + w + "x" + h);
                    return true;
                }
                Why = "no target, 0x" + hr.ToString("X8");
            }
            return false;
        }

        // everything that belongs to the card (pictures, brushes): dropped when the card resets or the target is made again
        void DropDevice()
        {
            foreach (var b in bitmaps.Values) Release(b.P); bitmaps.Clear();
            foreach (var s in strokes.Values) Release(s); strokes.Clear();
            foreach (var sc in stopCache.Values) Release(sc); stopCache.Clear();
            foreach (var g in shapeGeos.Values) Release(g); shapeGeos.Clear();
            foreach (var g in staticGeos.Values) Release(g); staticGeos.Clear();
            foreach (var t in texts.Values) t.Dispose(); texts.Clear();
            Release(solid); solid = IntPtr.Zero; Release(layer); layer = IntPtr.Zero;
            Release(target); target = IntPtr.Zero;
        }

        public void Prepare(int w, int h) { try { if (Ok && target == IntPtr.Zero && w > 0 && h > 0 && !MakeTarget((uint)w, (uint)h)) Ok = false; } catch (Exception ex) { Why = ex.GetType().Name; Ok = false; } }
        // ---- a frame
        public bool Begin(int winW, int winH, out bool fresh)
        {
            fresh = false;
            if (!Ok || winW <= 0 || winH <= 0) return false;
            uint ww = (uint)winW, wh = (uint)winH;
            if (target == IntPtr.Zero) { if (!MakeTarget(ww, wh)) { Ok = false; return false; } fresh = true; }
            else if (tw != ww || th != wh)
            {
                var sz = new SizeU { W = ww, H = wh };
                if (Slot<ResizeFn>(target, 58)(target, ref sz) < 0) { if (!MakeTarget(ww, wh)) { Ok = false; return false; } }
                tw = ww; th = wh; fresh = true;
            }
            begin(target); InFrame = true; frame++;
            var id = new Mat { M11 = 1, M22 = 1 }; setT(target, ref id);
            setAA(target, 0);
            return true;
        }
        // false: drawing on the card failed for good (the caller goes back to the processor)
        public bool End(out bool lost)
        {
            lost = false; InFrame = false;
            int hr = end(target, IntPtr.Zero, IntPtr.Zero);
            if (frame % 60 == 0) Sweep();
            if ((uint)hr == 0x8899000C) // the card was reset (driver update, sleep...): made again on the next frame
            {
                DropDevice(); lost = true;
                if (++resets > 5) { Why = "the graphics card keeps resetting"; Ok = false; return false; }
                return true;
            }
            if (hr < 0)
            {
                // any other failure: make the device again once and carry on; only a second failure in a row gives up
                Why = "draw failed, 0x" + hr.ToString("X8");
                Paths.Trace("Direct2D frame failed (0x" + hr.ToString("X8") + "), making the device again");
                DropDevice(); lost = true;
                if (++resets > 2) { Ok = false; return false; }
                return true;
            }
            resets = 0;
            return true;
        }

        // ---- state
        public void SetTransform(float a, float b, float c, float d, float e, float f) { var mt = new Mat { M11 = a, M12 = b, M21 = c, M22 = d, Dx = e, Dy = f }; setT(target, ref mt); }
        public void SetAA(bool on) { setAA(target, on ? 0 : 1); }
        public void PushAxis(RectangleF r) { var rf = new RectF(r); pushA(target, ref rf, 1); } // aliased: clips land on whole pixels like GDI+
        public void PopAxis() { popA(target); }
        public void PushLayer(IntPtr geo, RectangleF bounds, bool aa)
        {
            var lp = new LayerParams { Bounds = new RectF(bounds), Mask = geo, MaskAA = aa ? 0 : 1, MaskT = new Mat { M11 = 1, M22 = 1 }, Opacity = 1, OpBrush = IntPtr.Zero, Options = 0 };
            pushL(target, ref lp, layer);
        }
        public void PopLayer() { popL(target); }
        public void Clear(Color c) { var cf = new ColorF(c); clear(target, ref cf); }

        // ---- shapes
        public void FillRect(RectangleF r, IntPtr b) { var rf = new RectF(r); fRect(target, ref rf, b); }
        public void DrawRect(RectangleF r, IntPtr b, float w, IntPtr st) { var rf = new RectF(r); dRect(target, ref rf, b, w, st); }
        public void FillRR(RectangleF r, float rad, IntPtr b) { rad = Math.Min(rad, Math.Min(r.Width, r.Height) / 2); var rr = new RRect { R = new RectF(r), Rx = rad, Ry = rad }; fRR(target, ref rr, b); }
        public void DrawRR(RectangleF r, float rad, IntPtr b, float w, IntPtr st) { rad = Math.Min(rad, Math.Min(r.Width, r.Height) / 2); var rr = new RRect { R = new RectF(r), Rx = rad, Ry = rad }; dRR(target, ref rr, b, w, st); }
        public void FillEllipse(RectangleF r, IntPtr b) { var e = new Ell { C = new Pt(r.X + r.Width / 2, r.Y + r.Height / 2), Rx = r.Width / 2, Ry = r.Height / 2 }; fEll(target, ref e, b); }
        public void DrawEllipse(RectangleF r, IntPtr b, float w, IntPtr st) { var e = new Ell { C = new Pt(r.X + r.Width / 2, r.Y + r.Height / 2), Rx = r.Width / 2, Ry = r.Height / 2 }; dEll(target, ref e, b, w, st); }
        public void DrawLine(float x1, float y1, float x2, float y2, IntPtr b, float w, IntPtr st) { dLine(target, new Pt(x1, y1), new Pt(x2, y2), b, w, st); }
        public void FillGeo(IntPtr geo, IntPtr b) { fGeo(target, geo, b, IntPtr.Zero); }
        public void DrawGeo(IntPtr geo, IntPtr b, float w, IntPtr st) { dGeo(target, geo, b, w, st); }

        // a GDI+ path as a card shape (released by the caller)
        public IntPtr Geometry(GraphicsPath p, bool filled)
        {
            IntPtr geo, sink;
            if (mkGeo(factory, out geo) < 0 || geo == IntPtr.Zero) return IntPtr.Zero;
            if (openGeo == null) openGeo = Slot<OpenFn>(geo, 17);
            if (openGeo(geo, out sink) < 0 || sink == IntPtr.Zero) { Release(geo); return IntPtr.Zero; }
            if (sinkBegin == null)
            {
                sinkFill = Slot<SetIntFn>(sink, 3); sinkBegin = Slot<BeginFigFn>(sink, 5); sinkEnd = Slot<SetIntFn>(sink, 8);
                sinkClose = Slot<CloseFn>(sink, 9); sinkLine = Slot<AddLineFn>(sink, 10); sinkBez = Slot<AddBezFn>(sink, 11);
            }
            try
            {
                if (p.PointCount == 0) { sinkClose(sink); Release(sink); return geo; }
                sinkFill(sink, p.FillMode == FillMode.Winding ? 1 : 0);
                var pts = p.PathPoints; var types = p.PathTypes;
                bool open = false; int fb = filled ? 0 : 1;
                for (int i = 0; i < pts.Length; )
                {
                    int t = types[i] & 0x07;
                    if (t == 0) { if (open) sinkEnd(sink, 0); sinkBegin(sink, new Pt(pts[i]), fb); open = true; if ((types[i] & 0x80) != 0) { sinkEnd(sink, 1); open = false; } i++; continue; }
                    if (!open) { sinkBegin(sink, new Pt(pts[i]), fb); open = true; }
                    if (t == 3 && i + 2 < pts.Length)
                    {
                        var bz = new Bez { A = new Pt(pts[i]), B = new Pt(pts[i + 1]), C = new Pt(pts[i + 2]) };
                        sinkBez(sink, ref bz);
                        bool close = (types[i + 2] & 0x80) != 0; i += 3;
                        if (close) { sinkEnd(sink, 1); open = false; }
                        continue;
                    }
                    sinkLine(sink, new Pt(pts[i]));
                    bool cl = (types[i] & 0x80) != 0; i++;
                    if (cl) { sinkEnd(sink, 1); open = false; }
                }
                if (open) sinkEnd(sink, 0);
                sinkClose(sink);
            }
            catch { Release(sink); Release(geo); return IntPtr.Zero; }
            Release(sink);
            return geo;
        }
        // builds a polygon or polyline geometry straight from PointF[] without going through GDI+ GraphicsPath
        public IntPtr PolyGeo(PointF[] pts, bool closed, bool filled)
        {
            IntPtr geo, sink;
            if (mkGeo(factory, out geo) < 0 || geo == IntPtr.Zero) return IntPtr.Zero;
            if (openGeo == null) openGeo = Slot<OpenFn>(geo, 17);
            if (openGeo(geo, out sink) < 0 || sink == IntPtr.Zero) { Release(geo); return IntPtr.Zero; }
            if (sinkBegin == null)
            {
                sinkFill = Slot<SetIntFn>(sink, 3); sinkBegin = Slot<BeginFigFn>(sink, 5); sinkEnd = Slot<SetIntFn>(sink, 8);
                sinkClose = Slot<CloseFn>(sink, 9); sinkLine = Slot<AddLineFn>(sink, 10); sinkBez = Slot<AddBezFn>(sink, 11);
            }
            try
            {
                sinkBegin(sink, new Pt(pts[0]), filled ? 0 : 1);
                for (int i = 1; i < pts.Length; i++) sinkLine(sink, new Pt(pts[i]));
                sinkEnd(sink, closed ? 1 : 0);
                sinkClose(sink);
            }
            catch { Release(sink); Release(geo); return IntPtr.Zero; }
            Release(sink);
            return geo;
        }

        // cached GPU geometries for repeated theme shapes (cut/stepped corners) and static paths (gear icon)
        readonly Dictionary<ShapeKey, IntPtr> shapeGeos = new Dictionary<ShapeKey, IntPtr>();
        readonly Dictionary<GraphicsPath, IntPtr> staticGeos = new Dictionary<GraphicsPath, IntPtr>();
        public IntPtr CachedShapeGeo(ShapeKey key, GraphicsPath p, bool filled)
        {
            if (!filled) key.C = -key.C;
            IntPtr geo;
            if (shapeGeos.TryGetValue(key, out geo)) return geo;
            if (shapeGeos.Count >= 512) { foreach (var g in shapeGeos.Values) Release(g); shapeGeos.Clear(); }
            geo = Geometry(p, filled);
            if (geo != IntPtr.Zero) shapeGeos[key] = geo;
            return geo;
        }
        public IntPtr CachedStaticGeo(GraphicsPath p, bool filled)
        {
            IntPtr geo;
            if (staticGeos.TryGetValue(p, out geo)) return geo;
            geo = Geometry(p, filled);
            if (geo != IntPtr.Zero) staticGeos[p] = geo;
            return geo;
        }

        // ---- line styles (round ends and corners), kept
        readonly Dictionary<int, IntPtr> strokes = new Dictionary<int, IntPtr>();
        public IntPtr Stroke(Pen pen)
        {
            int sc = Cap(pen.StartCap), ec = Cap(pen.EndCap), lj = pen.LineJoin == LineJoin.Round ? 2 : pen.LineJoin == LineJoin.Bevel ? 1 : 3;
            if (sc == 0 && ec == 0 && lj == 3) return IntPtr.Zero; // the default
            int key = sc | (ec << 4) | (lj << 8);
            IntPtr st;
            if (strokes.TryGetValue(key, out st)) return st;
            var sp = new StrokeProps { StartCap = sc, EndCap = ec, DashCap = 0, LineJoin = lj, MiterLimit = 10, DashStyle = 0 };
            if (mkStroke(factory, ref sp, IntPtr.Zero, 0, out st) < 0) st = IntPtr.Zero;
            strokes[key] = st; return st;
        }
        static int Cap(LineCap c) { return c == LineCap.Round ? 2 : c == LineCap.Square ? 1 : c == LineCap.Triangle ? 3 : 0; }

        // ---- brushes: the solid one is reused (its color is changed); gradients and pictures are made for the call
        public struct BrushUse : IDisposable
        {
            public IntPtr P; public bool Ok; public bool Own;
            public void Dispose() { if (Own) Release(P); }
        }
        public BrushUse PenBrush(Pen pen)
        {
            if (pen.PenType == PenType.SolidColor) { var col = pen.Color; var c = new ColorF(col); solidColor(solid, ref c); return new BrushUse { P = solid, Ok = col.A > 0 }; }
            var b = pen.Brush; var u = BrushFor(b, null);
            if (!(b is SolidBrush) || u.P != solid) { } // a gradient pen: its own brush, released by the caller
            b.Dispose(); return u;
        }
        public BrushUse BrushFor(Brush b, Gfx gfx)
        {
            var sb = b as SolidBrush;
            if (sb != null) { var col = sb.Color; var c = new ColorF(col); solidColor(solid, ref c); return new BrushUse { P = solid, Ok = col.A > 0 }; }
            try
            {
                var lb = b as LinearGradientBrush;
                if (lb != null) return Linear(lb);
                var pb = b as PathGradientBrush;
                if (pb != null) return Radial(pb);
                var tb = b as TextureBrush;
                if (tb != null) return Texture(tb);
            }
            catch (Exception ex) { if (!brushLogged) { brushLogged = true; Paths.Log(ex, "card brush"); } }
            return new BrushUse();
        }
        bool brushLogged;
        readonly Stop[] linStops = new Stop[2];
        readonly Dictionary<long, IntPtr> stopCache = new Dictionary<long, IntPtr>();
        IntPtr GetStops2(Color c1, Color c2)
        {
            long key = ((long)(uint)c1.ToArgb() << 32) | (uint)c2.ToArgb();
            IntPtr coll;
            if (stopCache.TryGetValue(key, out coll)) return coll;
            if (stopCache.Count >= 256) { foreach (var sc in stopCache.Values) Release(sc); stopCache.Clear(); }
            linStops[0] = new Stop { Pos = 0, C = new ColorF(c1) };
            linStops[1] = new Stop { Pos = 1, C = new ColorF(c2) };
            if (mkStops(target, linStops, 2, 0, 0, out coll) < 0) return IntPtr.Zero;
            stopCache[key] = coll;
            return coll;
        }
        BrushUse Linear(LinearGradientBrush lb)
        {
            LinInfo li = Gfx.LinOf(lb);
            Color c1, c2;
            if (li != null) { c1 = li.C1; c2 = li.C2; }
            else
            {
                var cols = lb.LinearColors; var r = lb.Rectangle;
                li = new LinInfo { A = new PointF(r.Left, r.Y + r.Height / 2), B = new PointF(r.Right, r.Y + r.Height / 2) };
                c1 = cols[0]; c2 = cols[1];
            }
            IntPtr coll = GetStops2(c1, c2); if (coll == IntPtr.Zero) return new BrushUse();
            var lp = new LinProps { A = new Pt(li.A), B = new Pt(li.B) };
            IntPtr br; int hr = mkLin(target, ref lp, IntPtr.Zero, coll, out br);
            return hr < 0 ? new BrushUse() : new BrushUse { P = br, Ok = true, Own = true };
        }
        public void FillRadialGlow(float cx, float cy, float r, Color center, Color edge)
        {
            IntPtr coll = GetStops2(center, edge); if (coll == IntPtr.Zero) return;
            var rp = new RadProps { C = new Pt(cx, cy), O = new Pt(0, 0), Rx = r, Ry = r };
            IntPtr br; if (mkRad(target, ref rp, IntPtr.Zero, coll, out br) < 0 || br == IntPtr.Zero) return;
            FillEllipse(new RectangleF(cx - r, cy - r, r * 2, r * 2), br);
            Release(br);
        }
        BrushUse Radial(PathGradientBrush pb)
        {
            var r = pb.Rectangle; var cp = pb.CenterPoint;
            var list = new List<Stop>();
            ColorBlend cb = null; try { cb = pb.InterpolationColors; if (cb != null && (cb.Colors == null || cb.Colors.Length < 2)) cb = null; } catch { cb = null; }
            if (cb != null)
                for (int i = cb.Colors.Length - 1; i >= 0; i--) list.Add(new Stop { Pos = 1 - cb.Positions[i], C = new ColorF(cb.Colors[i]) }); // GDI+ counts from the edge in
            else
            {
                var sc = pb.SurroundColors;
                list.Add(new Stop { Pos = 0, C = new ColorF(pb.CenterColor) });
                list.Add(new Stop { Pos = 1, C = new ColorF(sc != null && sc.Length > 0 ? sc[0] : Color.Transparent) });
            }
            var arr = list.ToArray();
            IntPtr coll; if (mkStops(target, arr, (uint)arr.Length, 0, 0, out coll) < 0) return new BrushUse();
            float cx = r.X + r.Width / 2, cy = r.Y + r.Height / 2;
            var rp = new RadProps { C = new Pt(cx, cy), O = new Pt(cp.X - cx, cp.Y - cy), Rx = r.Width / 2, Ry = r.Height / 2 };
            IntPtr br; int hr = mkRad(target, ref rp, IntPtr.Zero, coll, out br); Release(coll);
            return hr < 0 ? new BrushUse() : new BrushUse { P = br, Ok = true, Own = true };
        }
        BrushUse Texture(TextureBrush tb)
        {
            var ti = Gfx.TexOf(tb);
            if (ti == null || ti.Img == null) return new BrushUse();
            IntPtr bmp = BitmapFor(ti.Img, 0); if (bmp == IntPtr.Zero) return new BrushUse();
            float[] e; using (var tm = tb.Transform) e = tm.Elements;
            int ext = tb.WrapMode == WrapMode.Clamp ? 0 : tb.WrapMode == WrapMode.Tile ? 1 : 2;
            var bbp = new BmpBrushProps { ExtX = ext, ExtY = ext, Interp = 1 };
            var bp = new BrushProps { Opacity = ti.Alpha, T = new Mat { M11 = e[0], M12 = e[1], M21 = e[2], M22 = e[3], Dx = e[4], Dy = e[5] } };
            IntPtr br; if (mkBmpBrush(target, bmp, ref bbp, ref bp, out br) < 0) return new BrushUse();
            return new BrushUse { P = br, Ok = true, Own = true };
        }

        // ---- pictures: each GDI+ picture is copied to the card once (again only when it is drawn into)
        sealed class CardBmp { public IntPtr P; public float Ver; public long Used; public int W, H; }
        readonly Dictionary<Image, CardBmp> bitmaps = new Dictionary<Image, CardBmp>();
        long frame; long uploadBytes;
        public IntPtr BitmapFor(Image img, float ver) { int w, h; return BitmapFor(img, ver, out w, out h); }
        public IntPtr BitmapFor(Image img, float ver, out int outW, out int outH)
        {
            CardBmp cb;
            if (bitmaps.TryGetValue(img, out cb))
            {
                if (cb.Ver == ver) { cb.Used = frame; outW = cb.W; outH = cb.H; return cb.P; }
                Release(cb.P); bitmaps.Remove(img);
            }
            outW = outH = 0;
            var bm = img as Bitmap; if (bm == null) return IntPtr.Zero;
            int w = bm.Width, h = bm.Height; if (w <= 0 || h <= 0) return IntPtr.Zero;
            BitmapData d = null; IntPtr p = IntPtr.Zero;
            try
            {
                d = bm.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
                var props = new BmpProps { Px = new PixFmt { Format = 87, Alpha = 1 }, DpiX = 96, DpiY = 96 }; // premultiplied, like GDI+ PArgb
                if (mkBmp(target, new SizeU { W = (uint)w, H = (uint)h }, d.Scan0, (uint)d.Stride, ref props, out p) < 0) p = IntPtr.Zero;
            }
            catch { p = IntPtr.Zero; }
            finally { if (d != null) try { bm.UnlockBits(d); } catch { } }
            if (p == IntPtr.Zero) return IntPtr.Zero;
            bitmaps[img] = new CardBmp { P = p, Ver = ver, Used = frame, W = w, H = h };
            uploadBytes += (long)w * h * 4;
            outW = w; outH = h;
            return p;
        }
        public void DrawBitmap(IntPtr bmp, RectangleF dst, RectangleF src, float alpha, int interp)
        {
            var d = new RectF(dst); var s = new RectF(src);
            dBmp(target, bmp, ref d, alpha, interp, ref s);
        }
        // pictures not drawn for a while leave the card (most are text the launcher no longer shows)
        void Sweep()
        {
            List<Image> old = null;
            foreach (var kv in bitmaps)
                if (frame - kv.Value.Used > 180) (old ?? (old = new List<Image>())).Add(kv.Key);
            if (old != null) foreach (var k in old) { Release(bitmaps[k].P); bitmaps.Remove(k); }
            if (texts.Count > 120) { foreach (var t in texts.Values) t.Dispose(); texts.Clear(); }
        }
        // releases all cached GPU textures and text bitmaps (e.g. while minimized or a game is running)
        public void PurgeCache()
        {
            if (InFrame) return;
            foreach (var b in bitmaps.Values) Release(b.P);
            bitmaps.Clear();
            foreach (var sc in stopCache.Values) Release(sc);
            stopCache.Clear();
            foreach (var g in shapeGeos.Values) Release(g);
            shapeGeos.Clear();
            foreach (var t in texts.Values) t.Dispose();
            texts.Clear();
        }
        readonly Dictionary<string, Bitmap> texts = new Dictionary<string, Bitmap>();
        public Bitmap TextBitmap(string key, Func<Bitmap> make)
        {
            Bitmap b; if (texts.TryGetValue(key, out b)) return b;
            try { b = make(); } catch { return null; }
            texts[key] = b; return b;
        }

        public void Dispose() { DropDevice(); Release(factory); factory = IntPtr.Zero; Ok = false; }
    }

    // ---- the graphics card's driver takes a few hundred ms to start the first time. It is started on its own
    // thread while the launcher gets ready, so the first Direct2D frame does not freeze the opening animation.
    static class GpuWarm
    {
        [DllImport("d3d11.dll")] static extern int D3D11CreateDevice(IntPtr adapter, int driverType, IntPtr software, uint flags, IntPtr levels, uint n, uint sdk, out IntPtr dev, out int level, out IntPtr ctx);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate uint ReleaseFn(IntPtr self);
        static IntPtr dev, ctx; static System.Threading.Thread th;
        public static void Start()
        {
            if (Type.GetType("Mono.Runtime") != null || Environment.GetEnvironmentVariable("JBPL_NOD2D") == "1") return;
            try
            {
                th = new System.Threading.Thread(() =>
                {
                    var sw = Stopwatch.StartNew();
                    try { int lvl; int hr = D3D11CreateDevice(IntPtr.Zero, 1, IntPtr.Zero, 0x20, IntPtr.Zero, 0, 7, out dev, out lvl, out ctx); Paths.Trace("graphics card started early in " + sw.ElapsedMilliseconds + " ms" + (hr < 0 ? " (failed 0x" + hr.ToString("X8") + ")" : "")); }
                    catch (Exception ex) { Paths.Trace("graphics card early start: " + ex.GetType().Name); }
                }) { IsBackground = true, Name = "gpu warm" };
                th.Start();
            }
            catch { }
        }
        public static void Wait(int ms) { try { if (th != null) th.Join(ms); } catch { } }
        static void Rel(IntPtr o) { if (o == IntPtr.Zero) return; try { var f = (ReleaseFn)Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(Marshal.ReadIntPtr(o), 2 * IntPtr.Size), typeof(ReleaseFn)); f(o); } catch { } }
        public static void Done() { Wait(0); if (th != null && th.IsAlive) return; Rel(ctx); Rel(dev); ctx = dev = IntPtr.Zero; }
    }
}
