// Colors, brushes, pens, geometry and DrawingContext for the browser (see Primitives.cs). DrawingContext records its
// calls into a DrawList that the site replays on a <canvas> (wwwroot/js/wpf.js); geometry becomes SVG path data, which
// the canvas reads with Path2D.
using System.Globalization;
using System.Text;

namespace System.Windows.Media
{
    public struct Color
    {
        public byte A { get; set; }
        public byte R { get; set; }
        public byte G { get; set; }
        public byte B { get; set; }
        public static Color FromRgb(byte r, byte g, byte b) => new() { A = 255, R = r, G = g, B = b };
        public static Color FromArgb(byte a, byte r, byte g, byte b) => new() { A = a, R = r, G = g, B = b };
        public static bool operator ==(Color x, Color y) => x.A == y.A && x.R == y.R && x.G == y.G && x.B == y.B;
        public static bool operator !=(Color x, Color y) => !(x == y);
        public override bool Equals(object? o) => o is Color c && c == this;
        public override int GetHashCode() => HashCode.Combine(A, R, G, B);
        public override string ToString() => $"#{A:X2}{R:X2}{G:X2}{B:X2}";
        public string ToCss(double opacity = 1) => Css(opacity);
        internal string Css(double opacity = 1) =>
            string.Create(CultureInfo.InvariantCulture, $"rgba({R},{G},{B},{Math.Round(A / 255.0 * Math.Clamp(opacity, 0, 1), 4)})");
    }

    public static class Colors
    {
        public static Color Transparent => Color.FromArgb(0, 255, 255, 255);
        public static Color White => Color.FromRgb(255, 255, 255);
        public static Color Black => Color.FromRgb(0, 0, 0);
        public static Color Red => Color.FromRgb(255, 0, 0);
        public static Color Green => Color.FromRgb(0, 128, 0);
        public static Color Blue => Color.FromRgb(0, 0, 255);
        public static Color Yellow => Color.FromRgb(255, 255, 0);
        public static Color Orange => Color.FromRgb(255, 165, 0);
        public static Color Gray => Color.FromRgb(128, 128, 128);
        public static Color LightGray => Color.FromRgb(211, 211, 211);
        public static Color DarkGray => Color.FromRgb(169, 169, 169);
        public static Color Silver => Color.FromRgb(192, 192, 192);
        public static Color Gold => Color.FromRgb(255, 215, 0);
        public static Color SkyBlue => Color.FromRgb(135, 206, 235);
    }

    public static class ColorConverter
    {
        /// <summary>#RGB, #RRGGBB or #AARRGGBB.</summary>
        public static object ConvertFromString(string s)
        {
            s = s.Trim().TrimStart('#');
            if (s.Length == 3) s = string.Concat(s.Select(c => new string(c, 2)));
            uint v = uint.Parse(s, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            return s.Length == 8
                ? Color.FromArgb((byte)(v >> 24), (byte)(v >> 16), (byte)(v >> 8), (byte)v)
                : Color.FromRgb((byte)(v >> 16), (byte)(v >> 8), (byte)v);
        }
    }

    public abstract class Brush : DependencyObject
    {
        public double Opacity { get; set; } = 1;
        /// <summary>Canvas paint spec; gradients relative to the shape's bounding box are mapped by the canvas side.</summary>
        internal abstract string Css();
        public Brush Clone() => (Brush)MemberwiseClone();
    }

    public sealed class SolidColorBrush : Brush
    {
        public SolidColorBrush() { }
        public SolidColorBrush(Color c) { Color = c; }
        public Color Color { get; set; }
        internal override string Css() => Color.Css(Opacity);
    }

    public enum BrushMappingMode { Absolute, RelativeToBoundingBox }
    public enum GradientSpreadMethod { Pad, Reflect, Repeat }

    public sealed class GradientStop
    {
        public GradientStop() { }
        public GradientStop(Color c, double offset) { Color = c; Offset = offset; }
        public Color Color { get; set; }
        public double Offset { get; set; }
    }

    public sealed class GradientStopCollection : List<GradientStop>
    {
        public GradientStopCollection() { }
        public GradientStopCollection(IEnumerable<GradientStop> stops) : base(stops) { }
    }

    public abstract class GradientBrush : Brush
    {
        public GradientStopCollection GradientStops { get; set; } = new();
        public BrushMappingMode MappingMode { get; set; } = BrushMappingMode.RelativeToBoundingBox;
        public GradientSpreadMethod SpreadMethod { get; set; }
        protected string Stops() => string.Join("|", GradientStops.Select(s => N(s.Offset) + ":" + s.Color.Css(Opacity)));
        protected static string N(double v) => v.ToString("0.####", CultureInfo.InvariantCulture);
        protected string Mode => MappingMode == BrushMappingMode.Absolute ? "a" : "r";
    }

    public sealed class LinearGradientBrush : GradientBrush
    {
        public LinearGradientBrush() { EndPoint = new Point(1, 1); }
        public LinearGradientBrush(Color a, Color b, double angle)
        {
            GradientStops.Add(new GradientStop(a, 0));
            GradientStops.Add(new GradientStop(b, 1));
            double r = angle * Math.PI / 180;
            EndPoint = new Point(Math.Cos(r), Math.Sin(r));
            if (EndPoint.X < 0 || EndPoint.Y < 0) { StartPoint = new Point(Math.Max(0, -EndPoint.X), Math.Max(0, -EndPoint.Y)); EndPoint = new Point(StartPoint.X + Math.Cos(r), StartPoint.Y + Math.Sin(r)); }
        }
        public LinearGradientBrush(Color a, Color b, Point start, Point end)
        {
            GradientStops.Add(new GradientStop(a, 0));
            GradientStops.Add(new GradientStop(b, 1));
            StartPoint = start; EndPoint = end;
        }
        public LinearGradientBrush(GradientStopCollection stops, double angle) : this()
        {
            GradientStops = stops;
            double r = angle * Math.PI / 180;
            EndPoint = new Point(Math.Cos(r), Math.Sin(r));
        }
        public Point StartPoint { get; set; }
        public Point EndPoint { get; set; }
        internal override string Css() => $"L;{Mode};{N(StartPoint.X)};{N(StartPoint.Y)};{N(EndPoint.X)};{N(EndPoint.Y)};{Stops()}";
    }

    public sealed class RadialGradientBrush : GradientBrush
    {
        public RadialGradientBrush() { }
        public RadialGradientBrush(Color a, Color b)
        {
            GradientStops.Add(new GradientStop(a, 0));
            GradientStops.Add(new GradientStop(b, 1));
        }
        public RadialGradientBrush(GradientStopCollection stops) { GradientStops = stops; }
        public Point Center { get; set; } = new(0.5, 0.5);
        public Point GradientOrigin { get; set; } = new(0.5, 0.5);
        public double RadiusX { get; set; } = 0.5;
        public double RadiusY { get; set; } = 0.5;
        internal override string Css() =>
            $"R;{Mode};{N(Center.X)};{N(Center.Y)};{N(RadiusX)};{N(RadiusY)};{N(GradientOrigin.X)};{N(GradientOrigin.Y)};{Stops()}";
    }

    public static class Brushes
    {
        public static SolidColorBrush Transparent { get; } = new(Colors.Transparent);
        public static SolidColorBrush White { get; } = new(Colors.White);
        public static SolidColorBrush Black { get; } = new(Colors.Black);
        public static SolidColorBrush Red { get; } = new(Colors.Red);
        public static SolidColorBrush Gray { get; } = new(Colors.Gray);
        public static SolidColorBrush Orange { get; } = new(Colors.Orange);
        public static SolidColorBrush Yellow { get; } = new(Colors.Yellow);
    }

    public enum PenLineCap { Flat, Square, Round, Triangle }
    public enum PenLineJoin { Miter, Bevel, Round }
    public enum FillRule { EvenOdd, Nonzero }
    public enum SweepDirection { Counterclockwise, Clockwise }
    public enum Stretch { None, Fill, Uniform, UniformToFill }

    public sealed class DoubleCollection : List<double>
    {
        public DoubleCollection() { }
        public DoubleCollection(IEnumerable<double> v) : base(v) { }
    }

    public sealed class PointCollection : List<Point>
    {
        public PointCollection() { }
        public PointCollection(IEnumerable<Point> v) : base(v) { }
    }

    public sealed class DashStyle : DependencyObject
    {
        public DashStyle() { }
        public DashStyle(IEnumerable<double> dashes, double offset) { Dashes = new DoubleCollection(dashes); Offset = offset; }
        public DoubleCollection Dashes { get; set; } = new();
        public double Offset { get; set; }
    }

    public static class DashStyles
    {
        public static DashStyle Solid => new();
        public static DashStyle Dash => new(new double[] { 2, 2 }, 1);
        public static DashStyle Dot => new(new double[] { 0, 2 }, 0);
        public static DashStyle DashDot => new(new double[] { 2, 2, 0, 2 }, 1);
    }

    public sealed class Pen : DependencyObject
    {
        public Pen() { }
        public Pen(Brush brush, double thickness) { Brush = brush; Thickness = thickness; }
        public Brush? Brush { get; set; }
        public double Thickness { get; set; } = 1;
        public PenLineCap StartLineCap { get; set; }
        public PenLineCap EndLineCap { get; set; }
        public PenLineCap DashCap { get; set; } = PenLineCap.Square;
        public PenLineJoin LineJoin { get; set; }
        public double MiterLimit { get; set; } = 10;
        public DashStyle? DashStyle { get; set; }
        public Pen Clone() => (Pen)MemberwiseClone();

        /// <summary>Width;cap;join;dashes (multiples of the width, as in WPF);offset;paint.</summary>
        internal string Css()
        {
            string cap = (StartLineCap == PenLineCap.Round || EndLineCap == PenLineCap.Round) ? "round"
                : (StartLineCap == PenLineCap.Square || EndLineCap == PenLineCap.Square) ? "square" : "butt";
            string join = LineJoin switch { PenLineJoin.Round => "round", PenLineJoin.Bevel => "bevel", _ => "miter" };
            string dash = DashStyle == null || DashStyle.Dashes.Count == 0 ? ""
                : string.Join(",", DashStyle.Dashes.Select(d => (Math.Max(d, 0.01) * Thickness).ToString("0.###", CultureInfo.InvariantCulture)));
            return string.Create(CultureInfo.InvariantCulture,
                $"{Thickness:0.###};{cap};{join};{dash};{(DashStyle?.Offset ?? 0) * Thickness:0.###};{Brush?.Css() ?? "rgba(0,0,0,0)"}");
        }
    }

    // ------------------------------------------------------------------ transforms

    public struct Matrix
    {
        public Matrix(double m11, double m12, double m21, double m22, double dx, double dy)
        {
            M11 = m11; M12 = m12; M21 = m21; M22 = m22; OffsetX = dx; OffsetY = dy;
        }
        public double M11 { get; set; }
        public double M12 { get; set; }
        public double M21 { get; set; }
        public double M22 { get; set; }
        public double OffsetX { get; set; }
        public double OffsetY { get; set; }
        public static Matrix Identity => new(1, 0, 0, 1, 0, 0);
        public bool IsIdentity => M11 == 1 && M12 == 0 && M21 == 0 && M22 == 1 && OffsetX == 0 && OffsetY == 0;
        public double Determinant => M11 * M22 - M12 * M21;
        public Point Transform(Point p) => new(p.X * M11 + p.Y * M21 + OffsetX, p.X * M12 + p.Y * M22 + OffsetY);
        public Vector Transform(Vector v) => new(v.X * M11 + v.Y * M21, v.X * M12 + v.Y * M22);
        public static Matrix Multiply(Matrix a, Matrix b) => new(
            a.M11 * b.M11 + a.M12 * b.M21, a.M11 * b.M12 + a.M12 * b.M22,
            a.M21 * b.M11 + a.M22 * b.M21, a.M21 * b.M12 + a.M22 * b.M22,
            a.OffsetX * b.M11 + a.OffsetY * b.M21 + b.OffsetX, a.OffsetX * b.M12 + a.OffsetY * b.M22 + b.OffsetY);
        public static Matrix operator *(Matrix a, Matrix b) => Multiply(a, b);
        public void Append(Matrix m) => this = Multiply(this, m);
        public void Prepend(Matrix m) => this = Multiply(m, this);
        public void Translate(double x, double y) { OffsetX += x; OffsetY += y; }
        public void Scale(double sx, double sy) => Append(new Matrix(sx, 0, 0, sy, 0, 0));
        public void ScaleAt(double sx, double sy, double cx, double cy) => Append(new Matrix(sx, 0, 0, sy, cx - sx * cx, cy - sy * cy));
        public void Rotate(double deg) => Append(Rot(deg, 0, 0));
        public void RotateAt(double deg, double cx, double cy) => Append(Rot(deg, cx, cy));
        public void Invert()
        {
            double d = Determinant;
            if (d == 0) throw new InvalidOperationException("Matrix is not invertible.");
            this = new Matrix(M22 / d, -M12 / d, -M21 / d, M11 / d,
                (M21 * OffsetY - M22 * OffsetX) / d, (M12 * OffsetX - M11 * OffsetY) / d);
        }
        public bool HasInverse => Determinant != 0;
        internal static Matrix Rot(double deg, double cx, double cy)
        {
            double r = deg * Math.PI / 180, c = Math.Cos(r), s = Math.Sin(r);
            return new Matrix(c, s, -s, c, cx - c * cx + s * cy, cy - s * cx - c * cy);
        }
    }

    public abstract class GeneralTransform : DependencyObject
    {
        public abstract Matrix Value { get; }
        public Point Transform(Point p) => Value.Transform(p);
        public GeneralTransform? Inverse { get { var m = Value; if (!m.HasInverse) return null; m.Invert(); return new MatrixTransform(m); } }
    }

    public abstract class Transform : GeneralTransform
    {
        public static Transform Identity => new MatrixTransform(Matrix.Identity);
    }

    public sealed class MatrixTransform : Transform
    {
        public MatrixTransform() { }
        public MatrixTransform(Matrix m) { Matrix = m; }
        public MatrixTransform(double m11, double m12, double m21, double m22, double dx, double dy) { Matrix = new Matrix(m11, m12, m21, m22, dx, dy); }
        public Matrix Matrix { get; set; } = Matrix.Identity;
        public override Matrix Value => Matrix;
    }

    public sealed class TranslateTransform : Transform
    {
        public TranslateTransform() { }
        public TranslateTransform(double x, double y) { X = x; Y = y; }
        public double X { get; set; }
        public double Y { get; set; }
        public override Matrix Value => new(1, 0, 0, 1, X, Y);
    }

    public sealed class RotateTransform : Transform
    {
        public RotateTransform() { }
        public RotateTransform(double angle) { Angle = angle; }
        public RotateTransform(double angle, double cx, double cy) { Angle = angle; CenterX = cx; CenterY = cy; }
        public double Angle { get; set; }
        public double CenterX { get; set; }
        public double CenterY { get; set; }
        public override Matrix Value => Matrix.Rot(Angle, CenterX, CenterY);
    }

    public sealed class ScaleTransform : Transform
    {
        public ScaleTransform() { }
        public ScaleTransform(double sx, double sy) { ScaleX = sx; ScaleY = sy; }
        public ScaleTransform(double sx, double sy, double cx, double cy) { ScaleX = sx; ScaleY = sy; CenterX = cx; CenterY = cy; }
        public double ScaleX { get; set; } = 1;
        public double ScaleY { get; set; } = 1;
        public double CenterX { get; set; }
        public double CenterY { get; set; }
        public override Matrix Value => new(ScaleX, 0, 0, ScaleY, CenterX - ScaleX * CenterX, CenterY - ScaleY * CenterY);
    }

    public sealed class SkewTransform : Transform
    {
        public SkewTransform() { }
        public SkewTransform(double ax, double ay) { AngleX = ax; AngleY = ay; }
        public double AngleX { get; set; }
        public double AngleY { get; set; }
        public override Matrix Value => new(1, Math.Tan(AngleY * Math.PI / 180), Math.Tan(AngleX * Math.PI / 180), 1, 0, 0);
    }

    public sealed class TransformGroup : Transform
    {
        public List<Transform> Children { get; set; } = new();
        public override Matrix Value
        {
            get
            {
                var m = Matrix.Identity;
                foreach (var t in Children) m.Append(t.Value);
                return m;
            }
        }
    }

    // ------------------------------------------------------------------ geometry

    /// <summary>Geometry as SVG path data (one string per part, each with its own transform).</summary>
    public abstract class Geometry : DependencyObject
    {
        public Transform? Transform { get; set; }
        public Geometry Clone() => (Geometry)MemberwiseClone();
        /// <summary>Path data in the geometry's own coordinates.</summary>
        internal abstract string PathData();
        internal abstract Rect LocalBounds();
        internal virtual FillRule Rule => FillRule.EvenOdd;

        /// <summary>"rule|d|a,b,c,d,e,f|d|…" — the parts the canvas joins with Path2D.addPath.</summary>
        internal virtual void Encode(StringBuilder sb, Matrix outer)
        {
            var m = Transform == null ? outer : Matrix.Multiply(Transform.Value, outer);
            sb.Append('|').Append(PathData()).Append('|').Append(M(m));
        }

        internal string Encode()
        {
            var sb = new StringBuilder(Rule == FillRule.Nonzero ? "nonzero" : "evenodd");
            Encode(sb, Matrix.Identity);
            return sb.ToString();
        }

        public Rect Bounds
        {
            get
            {
                var b = LocalBounds();
                if (Transform == null || b.IsEmpty) return b;
                var m = Transform.Value;
                var r = Rect.Empty;
                foreach (var p in new[] { b.TopLeft, b.TopRight, b.BottomLeft, b.BottomRight }) r.Union(m.Transform(p));
                return r;
            }
        }

        static string M(Matrix m) => string.Create(CultureInfo.InvariantCulture,
            $"{m.M11:0.######},{m.M12:0.######},{m.M21:0.######},{m.M22:0.######},{m.OffsetX:0.###},{m.OffsetY:0.###}");

        /// <summary>Polygons in the geometry's own coordinates (curves sampled).</summary>
        internal abstract List<List<Point>> FlattenLocal();

        /// <summary>Polygons with <see cref="Transform"/> applied.</summary>
        internal List<List<Point>> Flatten()
        {
            var polys = FlattenLocal();
            if (Transform == null) return polys;
            var m = Transform.Value;
            return polys.Select(p => p.Select(m.Transform).ToList()).ToList();
        }

        public static Geometry Empty => new PolyGeometry(new List<List<Point>>(), FillRule.Nonzero);

        public static Geometry Combine(Geometry a, Geometry b, GeometryCombineMode mode, Transform? transform) =>
            GeometryOps.Combine(a, b, mode, transform);

        public Geometry GetWidenedPathGeometry(Pen pen) => GeometryOps.Widen(this, pen.Thickness);

        public bool FillContains(Point p) => GeometryOps.Contains(Flatten(), Rule, p);

        internal static string N(double v) => double.IsFinite(v) ? v.ToString("0.###", CultureInfo.InvariantCulture) : "0";
        internal static string P(Point p) => N(p.X) + " " + N(p.Y);
    }

    public sealed class RectangleGeometry : Geometry
    {
        public RectangleGeometry() { }
        public RectangleGeometry(Rect r) { Rect = r; }
        public RectangleGeometry(Rect r, double rx, double ry) { Rect = r; RadiusX = rx; RadiusY = ry; }
        public Rect Rect { get; set; }
        public double RadiusX { get; set; }
        public double RadiusY { get; set; }
        internal override Rect LocalBounds() => Rect;
        internal override List<List<Point>> FlattenLocal()
        {
            var r = Rect;
            return new() { new() { r.TopLeft, r.TopRight, r.BottomRight, r.BottomLeft } };
        }
        internal override string PathData()
        {
            var r = Rect;
            double rx = Math.Min(Math.Abs(RadiusX), r.Width / 2), ry = Math.Min(Math.Abs(RadiusY), r.Height / 2);
            if (rx <= 0 || ry <= 0) return $"M{N(r.X)} {N(r.Y)}H{N(r.Right)}V{N(r.Bottom)}H{N(r.X)}Z";
            string a = $"A{N(rx)} {N(ry)} 0 0 1 ";
            return $"M{N(r.X + rx)} {N(r.Y)}H{N(r.Right - rx)}{a}{N(r.Right)} {N(r.Y + ry)}V{N(r.Bottom - ry)}{a}{N(r.Right - rx)} {N(r.Bottom)}" +
                   $"H{N(r.X + rx)}{a}{N(r.X)} {N(r.Bottom - ry)}V{N(r.Y + ry)}{a}{N(r.X + rx)} {N(r.Y)}Z";
        }
    }

    public sealed class EllipseGeometry : Geometry
    {
        public EllipseGeometry() { }
        public EllipseGeometry(Point center, double rx, double ry) { Center = center; RadiusX = rx; RadiusY = ry; }
        public EllipseGeometry(Rect r) { Center = new Point(r.X + r.Width / 2, r.Y + r.Height / 2); RadiusX = r.Width / 2; RadiusY = r.Height / 2; }
        public Point Center { get; set; }
        public double RadiusX { get; set; }
        public double RadiusY { get; set; }
        internal override Rect LocalBounds() => new(Center.X - RadiusX, Center.Y - RadiusY, 2 * RadiusX, 2 * RadiusY);
        internal override List<List<Point>> FlattenLocal() => new()
        {
            Enumerable.Range(0, 64).Select(i => new Point(Center.X + RadiusX * Math.Cos(i * Math.PI / 32), Center.Y + RadiusY * Math.Sin(i * Math.PI / 32))).ToList(),
        };
        internal override string PathData()
        {
            double rx = Math.Abs(RadiusX), ry = Math.Abs(RadiusY);
            string a = $"A{N(rx)} {N(ry)} 0 1 1 ";
            return $"M{N(Center.X - rx)} {N(Center.Y)}{a}{N(Center.X + rx)} {N(Center.Y)}{a}{N(Center.X - rx)} {N(Center.Y)}Z";
        }
    }

    public sealed class LineGeometry : Geometry
    {
        public LineGeometry() { }
        public LineGeometry(Point a, Point b) { StartPoint = a; EndPoint = b; }
        public Point StartPoint { get; set; }
        public Point EndPoint { get; set; }
        internal override Rect LocalBounds() => new(StartPoint, EndPoint);
        internal override List<List<Point>> FlattenLocal() => new() { new() { StartPoint, EndPoint } };
        internal override string PathData() => $"M{P(StartPoint)}L{P(EndPoint)}";
    }

    public enum GeometryCombineMode { Union, Intersect, Xor, Exclude }

    /// <summary>Polygons (the result of Combine and widening).</summary>
    public sealed class PolyGeometry : Geometry
    {
        readonly List<List<Point>> _polys;
        readonly FillRule _rule;
        internal PolyGeometry(List<List<Point>> polys, FillRule rule) { _polys = polys; _rule = rule; }
        internal override FillRule Rule => _rule;
        internal override List<List<Point>> FlattenLocal() => _polys;
        internal override Rect LocalBounds()
        {
            var r = Rect.Empty;
            foreach (var p in _polys) foreach (var q in p) r.Union(q);
            return r;
        }
        internal override string PathData()
        {
            var sb = new StringBuilder();
            foreach (var p in _polys)
            {
                if (p.Count == 0) continue;
                sb.Append('M').Append(P(p[0]));
                foreach (var q in p.Skip(1)) sb.Append('L').Append(P(q));
                sb.Append('Z');
            }
            return sb.ToString();
        }
    }

    /// <summary>Boolean operations and widening on flattened polygons (Clipper2).</summary>
    static class GeometryOps
    {
        const int Precision = 4;
        static Clipper2Lib.PathsD ToPaths(List<List<Point>> polys)
        {
            var ps = new Clipper2Lib.PathsD();
            foreach (var p in polys)
            {
                var path = new Clipper2Lib.PathD(p.Count);
                foreach (var q in p) path.Add(new Clipper2Lib.PointD(q.X, q.Y));
                ps.Add(path);
            }
            return ps;
        }

        static List<List<Point>> FromPaths(Clipper2Lib.PathsD ps) => ps.Select(p => p.Select(q => new Point(q.x, q.y)).ToList()).ToList();

        static Clipper2Lib.FillRule Rule(FillRule r) => r == FillRule.Nonzero ? Clipper2Lib.FillRule.NonZero : Clipper2Lib.FillRule.EvenOdd;

        public static Geometry Combine(Geometry a, Geometry b, GeometryCombineMode mode, Transform? t)
        {
            // each side is first normalised with its own fill rule, then the two are combined
            var sa = Clipper2Lib.Clipper.Union(ToPaths(a.Flatten()), new Clipper2Lib.PathsD(), Rule(a.Rule), Precision);
            var sb = Clipper2Lib.Clipper.Union(ToPaths(b.Flatten()), new Clipper2Lib.PathsD(), Rule(b.Rule), Precision);
            var op = mode switch
            {
                GeometryCombineMode.Intersect => Clipper2Lib.ClipType.Intersection,
                GeometryCombineMode.Xor => Clipper2Lib.ClipType.Xor,
                GeometryCombineMode.Exclude => Clipper2Lib.ClipType.Difference,
                _ => Clipper2Lib.ClipType.Union,
            };
            var r = Clipper2Lib.Clipper.BooleanOp(op, sa, sb, Clipper2Lib.FillRule.NonZero, Precision);
            return new PolyGeometry(FromPaths(r), FillRule.Nonzero) { Transform = t };
        }

        public static Geometry Widen(Geometry g, double thickness)
        {
            var r = Clipper2Lib.Clipper.InflatePaths(ToPaths(g.Flatten()), thickness / 2, Clipper2Lib.JoinType.Round, Clipper2Lib.EndType.Joined, 2, Precision);
            return new PolyGeometry(FromPaths(r), FillRule.Nonzero);
        }

        public static bool Contains(List<List<Point>> polys, FillRule rule, Point p)
        {
            int winding = 0, crossings = 0;
            foreach (var poly in polys)
                for (int i = 0, n = poly.Count; i < n; i++)
                {
                    Point a = poly[i], b = poly[(i + 1) % n];
                    if (a.Y <= p.Y)
                    {
                        if (b.Y > p.Y && (b.X - a.X) * (p.Y - a.Y) - (p.X - a.X) * (b.Y - a.Y) > 0) { winding++; crossings++; }
                    }
                    else if (b.Y <= p.Y && (b.X - a.X) * (p.Y - a.Y) - (p.X - a.X) * (b.Y - a.Y) < 0) { winding--; crossings++; }
                }
            return rule == FillRule.Nonzero ? winding != 0 : crossings % 2 == 1;
        }
    }

    public sealed class GeometryCollection : List<Geometry> { }

    public sealed class GeometryGroup : Geometry
    {
        public GeometryCollection Children { get; set; } = new();
        public FillRule FillRule { get; set; } = FillRule.EvenOdd;
        internal override FillRule Rule => FillRule;
        internal override string PathData() => "";
        internal override List<List<Point>> FlattenLocal() => Children.SelectMany(c => c.Flatten()).ToList();
        internal override Rect LocalBounds()
        {
            var r = Rect.Empty;
            foreach (var g in Children) r.Union(g.Bounds);
            return r;
        }
        internal override void Encode(StringBuilder sb, Matrix outer)
        {
            var m = Transform == null ? outer : Matrix.Multiply(Transform.Value, outer);
            foreach (var g in Children) g.Encode(sb, m);
        }
    }

    /// <summary>Path built with <see cref="Open"/> (BeginFigure, LineTo, ArcTo, Bezier…). Keeps its figures so it can
    /// also be flattened into polygons (Geometry.Combine, FillContains).</summary>
    public class StreamGeometry : Geometry
    {
        internal readonly List<Figure> Figures = new();
        public FillRule FillRule { get; set; } = FillRule.EvenOdd;
        internal override FillRule Rule => FillRule;
        public StreamGeometryContext Open() { Figures.Clear(); return new StreamGeometryContext(this); }

        internal override string PathData()
        {
            var sb = new StringBuilder();
            foreach (var f in Figures)
            {
                sb.Append('M').Append(P(f.Start));
                foreach (var g in f.Segs)
                    switch (g.Kind)
                    {
                        case 'L': sb.Append('L').Append(P(g.End)); break;
                        case 'Q': sb.Append('Q').Append(P(g.C1)).Append(' ').Append(P(g.End)); break;
                        case 'C': sb.Append('C').Append(P(g.C1)).Append(' ').Append(P(g.C2)).Append(' ').Append(P(g.End)); break;
                        default:
                            sb.Append('A').Append(N(g.Radii.Width)).Append(' ').Append(N(g.Radii.Height)).Append(' ').Append(N(g.Rotation))
                              .Append(g.Large ? " 1 " : " 0 ").Append(g.Clockwise ? "1 " : "0 ").Append(P(g.End));
                            break;
                    }
                if (f.Closed) sb.Append('Z');
            }
            return sb.ToString();
        }

        internal override Rect LocalBounds()
        {
            var r = Rect.Empty;
            foreach (var poly in FlattenLocal()) foreach (var p in poly) r.Union(p);
            return r;
        }

        internal override List<List<Point>> FlattenLocal()
        {
            var all = new List<List<Point>>();
            foreach (var f in Figures)
            {
                var pts = new List<Point> { f.Start };
                var cur = f.Start;
                foreach (var g in f.Segs)
                {
                    switch (g.Kind)
                    {
                        case 'L': pts.Add(g.End); break;
                        case 'Q':
                            for (int i = 1; i <= 12; i++)
                            {
                                double t = i / 12.0, u = 1 - t;
                                pts.Add(new Point(u * u * cur.X + 2 * u * t * g.C1.X + t * t * g.End.X, u * u * cur.Y + 2 * u * t * g.C1.Y + t * t * g.End.Y));
                            }
                            break;
                        case 'C':
                            for (int i = 1; i <= 16; i++)
                            {
                                double t = i / 16.0, u = 1 - t;
                                pts.Add(new Point(u * u * u * cur.X + 3 * u * u * t * g.C1.X + 3 * u * t * t * g.C2.X + t * t * t * g.End.X,
                                    u * u * u * cur.Y + 3 * u * u * t * g.C1.Y + 3 * u * t * t * g.C2.Y + t * t * t * g.End.Y));
                            }
                            break;
                        default: pts.AddRange(Arc(cur, g)); break;
                    }
                    cur = g.End;
                }
                all.Add(pts);
            }
            return all;
        }

        /// <summary>SVG/WPF endpoint arc to points (SVG implementation notes F.6.5).</summary>
        static IEnumerable<Point> Arc(Point p0, Seg g)
        {
            double rx = Math.Abs(g.Radii.Width), ry = Math.Abs(g.Radii.Height);
            if (rx < 1e-12 || ry < 1e-12) { yield return g.End; yield break; }
            double phi = g.Rotation * Math.PI / 180, cos = Math.Cos(phi), sin = Math.Sin(phi);
            double dx = (p0.X - g.End.X) / 2, dy = (p0.Y - g.End.Y) / 2;
            double x1 = cos * dx + sin * dy, y1 = -sin * dx + cos * dy;
            double lambda = x1 * x1 / (rx * rx) + y1 * y1 / (ry * ry);
            if (lambda > 1) { double k = Math.Sqrt(lambda); rx *= k; ry *= k; }
            double num = rx * rx * ry * ry - rx * rx * y1 * y1 - ry * ry * x1 * x1, den = rx * rx * y1 * y1 + ry * ry * x1 * x1;
            double co = den == 0 ? 0 : Math.Sqrt(Math.Max(0, num / den)) * (g.Large == g.Clockwise ? -1 : 1);
            double cxp = co * rx * y1 / ry, cyp = -co * ry * x1 / rx;
            double cx = cos * cxp - sin * cyp + (p0.X + g.End.X) / 2, cy = sin * cxp + cos * cyp + (p0.Y + g.End.Y) / 2;
            double Ang(double ux, double uy, double vx, double vy) => Math.Atan2(ux * vy - uy * vx, ux * vx + uy * vy);
            double t1 = Ang(1, 0, (x1 - cxp) / rx, (y1 - cyp) / ry);
            double dt = Ang((x1 - cxp) / rx, (y1 - cyp) / ry, (-x1 - cxp) / rx, (-y1 - cyp) / ry);
            if (!g.Clockwise && dt > 0) dt -= 2 * Math.PI;
            else if (g.Clockwise && dt < 0) dt += 2 * Math.PI;
            int n = Math.Max(4, (int)Math.Ceiling(Math.Abs(dt) / (Math.PI / 24)));
            for (int i = 1; i <= n; i++)
            {
                double t = t1 + dt * i / n;
                double ex = rx * Math.Cos(t), ey = ry * Math.Sin(t);
                yield return i == n ? g.End : new Point(cos * ex - sin * ey + cx, sin * ex + cos * ey + cy);
            }
        }

        internal sealed class Figure
        {
            public Point Start;
            public bool Closed;
            public readonly List<Seg> Segs = new();
        }

        internal readonly record struct Seg(char Kind, Point End, Point C1, Point C2, Size Radii, double Rotation, bool Large, bool Clockwise);
    }

    public sealed class PathGeometry : StreamGeometry
    {
        public static PathGeometry CreateFromGeometry(Geometry g)
        {
            var p = new PathGeometry { FillRule = g.Rule };
            foreach (var poly in g.Flatten())
            {
                if (poly.Count == 0) continue;
                var f = new Figure { Start = poly[0], Closed = true };
                foreach (var pt in poly.Skip(1)) f.Segs.Add(new Seg('L', pt, default, default, default, 0, false, false));
                p.Figures.Add(f);
            }
            return p;
        }
    }

    public sealed class StreamGeometryContext : IDisposable
    {
        readonly StreamGeometry _g;
        StreamGeometry.Figure? _f;
        internal StreamGeometryContext(StreamGeometry g) { _g = g; }

        void Add(StreamGeometry.Seg s)
        {
            if (_f == null) BeginFigure(new Point(), true, false);
            _f!.Segs.Add(s);
        }

        public void BeginFigure(Point start, bool isFilled, bool isClosed)
        {
            _f = new StreamGeometry.Figure { Start = start, Closed = isClosed };
            _g.Figures.Add(_f);
        }

        public void LineTo(Point p, bool isStroked, bool isSmoothJoin) => Add(new('L', p, default, default, default, 0, false, false));

        public void PolyLineTo(IList<Point> points, bool isStroked, bool isSmoothJoin)
        {
            foreach (var p in points) LineTo(p, isStroked, isSmoothJoin);
        }

        public void BezierTo(Point c1, Point c2, Point p, bool isStroked, bool isSmoothJoin) => Add(new('C', p, c1, c2, default, 0, false, false));

        public void PolyBezierTo(IList<Point> points, bool isStroked, bool isSmoothJoin)
        {
            for (int i = 0; i + 2 < points.Count; i += 3) BezierTo(points[i], points[i + 1], points[i + 2], isStroked, isSmoothJoin);
        }

        public void QuadraticBezierTo(Point c, Point p, bool isStroked, bool isSmoothJoin) => Add(new('Q', p, c, default, default, 0, false, false));

        public void ArcTo(Point p, Size size, double rotation, bool isLargeArc, SweepDirection sweep, bool isStroked, bool isSmoothJoin) =>
            Add(new('A', p, default, default, size, rotation, isLargeArc, sweep == SweepDirection.Clockwise));

        public void Close() { }
        public void Dispose() { }
    }

    // ------------------------------------------------------------------ text and images

    public sealed class FontFamily
    {
        public FontFamily(string source) { Source = source; }
        public string Source { get; }
        /// <summary>CSS font-family list.</summary>
        internal string Css => Source.Contains("Mono", StringComparison.OrdinalIgnoreCase) || Source.Contains("Consolas", StringComparison.OrdinalIgnoreCase)
            ? "'Cascadia Mono', Consolas, 'Courier New', monospace"
            : "'Segoe UI', system-ui, -apple-system, Roboto, sans-serif";
    }

    public sealed class Typeface
    {
        public Typeface(string family) : this(new FontFamily(family), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal) { }
        public Typeface(FontFamily family, FontStyle style, FontWeight weight, FontStretch stretch)
        {
            FontFamily = family; Style = style; Weight = weight;
        }
        public FontFamily FontFamily { get; }
        public FontStyle Style { get; }
        public FontWeight Weight { get; }
    }

    public sealed class FormattedText
    {
        /// <summary>Set by the site: width of a text in a CSS font (canvas measureText). Without it widths are estimated.</summary>
        public static Func<string, string, double>? Measurer;
        static readonly Dictionary<(string, string), double> Widths = new();

        public FormattedText(string text, CultureInfo culture, FlowDirection flow, Typeface typeface, double emSize, Brush foreground, double pixelsPerDip)
        {
            Text = text ?? ""; Typeface = typeface; Size = emSize; Foreground = foreground; _weight = typeface.Weight;
        }
        public FormattedText(string text, CultureInfo culture, FlowDirection flow, Typeface typeface, double emSize, Brush foreground)
            : this(text, culture, flow, typeface, emSize, foreground, 1) { }

        public string Text { get; }
        public Typeface Typeface { get; }
        public double Size { get; }
        public Brush Foreground { get; private set; }
        public TextAlignment TextAlignment { get; set; }
        public double MaxTextWidth { get; set; }
        public double LineHeight { get; set; }
        FontWeight _weight;
        public void SetFontWeight(FontWeight w) => _weight = w;
        public void SetFontWeight(FontWeight w, int start, int count) => _weight = w;
        public void SetForegroundBrush(Brush b) => Foreground = b;
        public void SetForegroundBrush(Brush b, int start, int count) { }

        internal string Font => string.Create(CultureInfo.InvariantCulture,
            $"{(Typeface.Style.Italic ? "italic " : "")}{_weight.Weight} {Size:0.##}px {Typeface.FontFamily.Css}");

        string[] Lines => Text.Split('\n');
        internal double LineStep => LineHeight > 0 ? LineHeight : Size * 1.33;

        double LineWidth(string line)
        {
            var key = (line, Font);
            if (Widths.TryGetValue(key, out var w)) return w;
            w = Measurer?.Invoke(line, Font) ?? line.Length * Size * 0.55;
            if (Widths.Count > 20000) Widths.Clear();
            return Widths[key] = w;
        }

        public double Width => Lines.Max(LineWidth);
        public double WidthIncludingTrailingWhitespace => Width;
        public double Height => Lines.Length * LineStep;
        public double Extent => Height;
        public double Baseline => Size * 0.95;

        internal IEnumerable<(string Text, double Dx, double Dy)> Layout()
        {
            var lines = Lines;
            double w = Width;
            if (MaxTextWidth > 0) w = Math.Max(w, MaxTextWidth);
            for (int i = 0; i < lines.Length; i++)
            {
                double lw = LineWidth(lines[i]);
                double dx = TextAlignment switch { TextAlignment.Center => (w - lw) / 2, TextAlignment.Right => w - lw, _ => 0 };
                if (MaxTextWidth > 0 && TextAlignment == TextAlignment.Center) dx = (MaxTextWidth - lw) / 2;
                if (MaxTextWidth > 0 && TextAlignment == TextAlignment.Right) dx = MaxTextWidth - lw;
                yield return (lines[i], dx, i * LineStep);
            }
        }
    }

    public abstract class ImageSource : DependencyObject
    {
        public abstract double Width { get; }
        public abstract double Height { get; }
    }

    public readonly struct PixelFormat { }

    public static class PixelFormats
    {
        public static PixelFormat Bgra32 => new();
        public static PixelFormat Pbgra32 => new();
    }

    public sealed class BitmapPalette { }

    // ------------------------------------------------------------------ drawing

    /// <summary>Recorded drawing calls: numbers and strings the canvas side reads in order (see wpf.js draw()).</summary>
    public sealed class DrawList
    {
        public readonly List<double> Nums = new();
        public readonly List<string> Strs = new();
        public readonly List<Imaging.BitmapSource> Images = new();
        readonly Dictionary<string, int> _strIndex = new();

        internal int S(string s)
        {
            if (_strIndex.TryGetValue(s, out int i)) return i;
            Strs.Add(s);
            return _strIndex[s] = Strs.Count - 1;
        }

        public void Clear() { Nums.Clear(); Strs.Clear(); Images.Clear(); _strIndex.Clear(); }
    }

    public class DrawingContext : IDisposable
    {
        // op codes (wpf.js uses the same numbers)
        const int OpRect = 1, OpEllipse = 2, OpLine = 3, OpPath = 4, OpText = 5, OpImage = 6, OpTransform = 7, OpClip = 8, OpOpacity = 9, OpPop = 10;
        readonly DrawList _list;
        public DrawingContext(DrawList list) { _list = list; }

        void Op(int op, params double[] v) { _list.Nums.Add(op); _list.Nums.AddRange(v); }
        double Fill(Brush? b) => b == null ? -1 : _list.S(b.Css());
        double Stroke(Pen? p) => p == null || p.Brush == null ? -1 : _list.S(p.Css());

        public void DrawRectangle(Brush? brush, Pen? pen, Rect r) => DrawRoundedRectangle(brush, pen, r, 0, 0);

        public void DrawRoundedRectangle(Brush? brush, Pen? pen, Rect r, double rx, double ry)
        {
            if (r.IsEmpty || (brush == null && pen == null)) return;
            Op(OpRect, r.X, r.Y, r.Width, r.Height, rx, ry, Fill(brush), Stroke(pen));
        }

        public void DrawEllipse(Brush? brush, Pen? pen, Point c, double rx, double ry)
        {
            if (brush == null && pen == null) return;
            Op(OpEllipse, c.X, c.Y, Math.Abs(rx), Math.Abs(ry), Fill(brush), Stroke(pen));
        }

        public void DrawLine(Pen pen, Point a, Point b)
        {
            if (pen?.Brush == null) return;
            Op(OpLine, a.X, a.Y, b.X, b.Y, Stroke(pen));
        }

        public void DrawGeometry(Brush? brush, Pen? pen, Geometry g)
        {
            if (g == null || (brush == null && pen == null)) return;
            var b = g.Bounds;
            if (b.IsEmpty) b = new Rect(0, 0, 0, 0);
            Op(OpPath, _list.S(g.Encode()), b.X, b.Y, b.Width, b.Height, Fill(brush), Stroke(pen));
        }

        public void DrawText(FormattedText t, Point at)
        {
            foreach (var (line, dx, dy) in t.Layout())
                Op(OpText, at.X + dx, at.Y + dy, t.Size, _list.S(line), _list.S(t.Font), Fill(t.Foreground));
        }

        public void DrawImage(ImageSource img, Rect r)
        {
            if (img is not Imaging.BitmapSource bmp) return;
            if (!_list.Images.Contains(bmp)) _list.Images.Add(bmp);
            Op(OpImage, bmp.Id, r.X, r.Y, r.Width, r.Height);
        }

        public void PushTransform(Transform t)
        {
            var m = t.Value;
            Op(OpTransform, m.M11, m.M12, m.M21, m.M22, m.OffsetX, m.OffsetY);
        }

        public void PushClip(Geometry g) => Op(OpClip, _list.S(g.Encode()));
        public void PushOpacity(double o) => Op(OpOpacity, o);
        public void Pop() => Op(OpPop);
        public void Close() { }
        public void Dispose() { }
    }

    public class Visual : DependencyObject { }

    public readonly struct DpiScale
    {
        public double PixelsPerDip => 1;
        public double DpiScaleX => 1;
        public double DpiScaleY => 1;
    }

    public static class VisualTreeHelper
    {
        public static DpiScale GetDpi(Visual v) => new();
    }

    /// <summary>Fires once per frame (about 60 times a second) while anything listens; driven by the site.</summary>
    public static class CompositionTarget
    {
        static readonly List<EventHandler> Handlers = new();
        public static event EventHandler Rendering
        {
            add { Handlers.Add(value); Threading.UiLoop.Wake(); }
            remove { Handlers.Remove(value); }
        }
        internal static bool Active => Handlers.Count > 0;
        internal static void Fire()
        {
            foreach (var h in Handlers.ToArray()) h(null, EventArgs.Empty);
        }
    }
}

namespace System.Windows.Media.Imaging
{
    public class BitmapSource : ImageSource
    {
        static int _next;
        internal int Id { get; } = ++_next;
        public int PixelWidth { get; protected init; }
        public int PixelHeight { get; protected init; }
        /// <summary>RGBA bytes, row by row.</summary>
        public byte[] Rgba { get; protected init; } = Array.Empty<byte>();
        public override double Width => PixelWidth;
        public override double Height => PixelHeight;

        public static BitmapSource Create(int w, int h, double dpiX, double dpiY, PixelFormat format, BitmapPalette? palette, Array pixels, int stride)
        {
            var src = (byte[])pixels;
            var rgba = new byte[w * h * 4];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int s = y * stride + x * 4, d = (y * w + x) * 4;
                rgba[d] = src[s + 2]; rgba[d + 1] = src[s + 1]; rgba[d + 2] = src[s]; rgba[d + 3] = src[s + 3];
            }
            return new BitmapSource { PixelWidth = w, PixelHeight = h, Rgba = rgba };
        }
    }
}
