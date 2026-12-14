// A small stand-in for the parts of WPF the labs use, so the desktop lab code (Labs/**) compiles unchanged for the
// browser. Values here (Point, Rect, Thickness…) behave like WPF's; elements (Elements.cs, Controls.cs) keep a tree that
// the site renders as HTML, and DrawingContext (Media.cs) records drawing commands that the site replays on a <canvas>.
// Only what the labs use is here.
using System.Globalization;

namespace System.Windows
{
    public struct Point
    {
        public double X { get; set; }
        public double Y { get; set; }
        public Point(double x, double y) { X = x; Y = y; }
        public void Offset(double dx, double dy) { X += dx; Y += dy; }
        public static Point operator +(Point p, Vector v) => new(p.X + v.X, p.Y + v.Y);
        public static Point operator -(Point p, Vector v) => new(p.X - v.X, p.Y - v.Y);
        public static Vector operator -(Point a, Point b) => new(a.X - b.X, a.Y - b.Y);
        public static Point operator *(Point p, Media.Matrix m) => m.Transform(p);
        public static bool operator ==(Point a, Point b) => a.X == b.X && a.Y == b.Y;
        public static bool operator !=(Point a, Point b) => !(a == b);
        public static explicit operator Vector(Point p) => new(p.X, p.Y);
        public override bool Equals(object? o) => o is Point p && p == this;
        public override int GetHashCode() => HashCode.Combine(X, Y);
        public override string ToString() => string.Create(CultureInfo.InvariantCulture, $"{X},{Y}");
    }

    public struct Vector
    {
        public double X { get; set; }
        public double Y { get; set; }
        public Vector(double x, double y) { X = x; Y = y; }
        public double Length => Math.Sqrt(X * X + Y * Y);
        public double LengthSquared => X * X + Y * Y;
        public void Normalize() { double l = Length; if (l > 0) { X /= l; Y /= l; } }
        public void Negate() { X = -X; Y = -Y; }
        public static Vector operator +(Vector a, Vector b) => new(a.X + b.X, a.Y + b.Y);
        public static Vector operator -(Vector a, Vector b) => new(a.X - b.X, a.Y - b.Y);
        public static Vector operator -(Vector a) => new(-a.X, -a.Y);
        public static Vector operator *(Vector a, double k) => new(a.X * k, a.Y * k);
        public static Vector operator *(double k, Vector a) => new(a.X * k, a.Y * k);
        public static double operator *(Vector a, Vector b) => a.X * b.X + a.Y * b.Y;
        public static Vector operator /(Vector a, double k) => new(a.X / k, a.Y / k);
        public static Point operator +(Vector v, Point p) => new(p.X + v.X, p.Y + v.Y);
        public static double CrossProduct(Vector a, Vector b) => a.X * b.Y - a.Y * b.X;
        public static double AngleBetween(Vector a, Vector b) => Math.Atan2(CrossProduct(a, b), a * b) * 180 / Math.PI;
        public static explicit operator Point(Vector v) => new(v.X, v.Y);
    }

    public struct Size
    {
        double _w, _h;
        public Size(double width, double height) { _w = width; _h = height; }
        public double Width { get => _w; set => _w = value; }
        public double Height { get => _h; set => _h = value; }
        public static Size Empty => new(double.NegativeInfinity, double.NegativeInfinity);
        public bool IsEmpty => _w < 0;
    }

    public struct Rect
    {
        public double X { get; set; }
        public double Y { get; set; }
        public double Width { get; set; }
        public double Height { get; set; }
        public Rect(double x, double y, double width, double height)
        {
            X = x; Y = y; Width = Math.Max(0, width); Height = Math.Max(0, height);
        }
        public Rect(Point a, Point b) : this(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y)) { }
        public Rect(Point p, Size s) : this(p.X, p.Y, s.Width, s.Height) { }
        public Rect(Size s) : this(0, 0, s.Width, s.Height) { }
        public static Rect Empty => new() { X = double.PositiveInfinity, Y = double.PositiveInfinity, Width = double.NegativeInfinity, Height = double.NegativeInfinity };
        public bool IsEmpty => Width < 0;
        public double Left => X;
        public double Top => Y;
        public double Right => X + Width;
        public double Bottom => Y + Height;
        public Point TopLeft => new(X, Y);
        public Point TopRight => new(Right, Y);
        public Point BottomLeft => new(X, Bottom);
        public Point BottomRight => new(Right, Bottom);
        public Point Location { get => new(X, Y); set { X = value.X; Y = value.Y; } }
        public Size Size => new(Width, Height);
        public bool Contains(Point p) => p.X >= X && p.X <= Right && p.Y >= Y && p.Y <= Bottom;
        public bool Contains(double x, double y) => Contains(new Point(x, y));
        public bool IntersectsWith(Rect r) => !IsEmpty && !r.IsEmpty && r.X <= Right && r.Right >= X && r.Y <= Bottom && r.Bottom >= Y;
        public void Inflate(double dx, double dy) { X -= dx; Y -= dy; Width = Math.Max(0, Width + 2 * dx); Height = Math.Max(0, Height + 2 * dy); }
        public static Rect Inflate(Rect r, double dx, double dy) { r.Inflate(dx, dy); return r; }
        public void Offset(double dx, double dy) { X += dx; Y += dy; }
        public void Union(Rect r)
        {
            if (IsEmpty) { this = r; return; }
            if (r.IsEmpty) return;
            double l = Math.Min(X, r.X), t = Math.Min(Y, r.Y);
            Width = Math.Max(Right, r.Right) - l; Height = Math.Max(Bottom, r.Bottom) - t; X = l; Y = t;
        }
        public void Union(Point p) => Union(new Rect(p, p));
    }

    public struct Thickness
    {
        public double Left { get; set; }
        public double Top { get; set; }
        public double Right { get; set; }
        public double Bottom { get; set; }
        public Thickness(double all) { Left = Top = Right = Bottom = all; }
        public Thickness(double l, double t, double r, double b) { Left = l; Top = t; Right = r; Bottom = b; }
        public bool IsZero => Left == 0 && Top == 0 && Right == 0 && Bottom == 0;
    }

    public struct CornerRadius
    {
        public double TopLeft { get; set; }
        public double TopRight { get; set; }
        public double BottomRight { get; set; }
        public double BottomLeft { get; set; }
        public CornerRadius(double r) { TopLeft = TopRight = BottomRight = BottomLeft = r; }
        public CornerRadius(double tl, double tr, double br, double bl) { TopLeft = tl; TopRight = tr; BottomRight = br; BottomLeft = bl; }
    }

    public enum GridUnitType { Auto, Pixel, Star }

    public struct GridLength
    {
        public GridLength(double value) : this(value, GridUnitType.Pixel) { }
        public GridLength(double value, GridUnitType type) { Value = value; GridUnitType = type; }
        public double Value { get; }
        public GridUnitType GridUnitType { get; }
        public bool IsAuto => GridUnitType == GridUnitType.Auto;
        public bool IsStar => GridUnitType == GridUnitType.Star;
        public static GridLength Auto => new(1, GridUnitType.Auto);
        public static implicit operator GridLength(double v) => new(v);
    }

    public enum HorizontalAlignment { Left, Center, Right, Stretch }
    public enum VerticalAlignment { Top, Center, Bottom, Stretch }
    public enum Visibility { Visible, Hidden, Collapsed }
    public enum TextWrapping { WrapWithOverflow, NoWrap, Wrap }
    public enum TextAlignment { Left, Right, Center, Justify }
    public enum TextTrimming { None, CharacterEllipsis, WordEllipsis }
    public enum FlowDirection { LeftToRight, RightToLeft }

    public readonly struct FontWeight
    {
        public FontWeight(int weight) { Weight = weight; }
        public int Weight { get; }
        public static bool operator ==(FontWeight a, FontWeight b) => a.Weight == b.Weight;
        public static bool operator !=(FontWeight a, FontWeight b) => a.Weight != b.Weight;
        public override bool Equals(object? o) => o is FontWeight w && w == this;
        public override int GetHashCode() => Weight;
    }

    public static class FontWeights
    {
        public static FontWeight Normal => new(400);
        public static FontWeight Medium => new(500);
        public static FontWeight SemiBold => new(600);
        public static FontWeight Bold => new(700);
        public static FontWeight Light => new(300);
    }

    public readonly struct FontStyle
    {
        public FontStyle(bool italic) { Italic = italic; }
        public bool Italic { get; }
    }

    public static class FontStyles
    {
        public static FontStyle Normal => new(false);
        public static FontStyle Italic => new(true);
    }

    public readonly struct FontStretch { }

    public static class FontStretches
    {
        public static FontStretch Normal => new();
    }

    /// <summary>WPF's base of objects with properties; here only Freeze (a no-op) is needed.</summary>
    public class DependencyObject
    {
        public void Freeze() { }
        public bool IsFrozen => false;
    }

    public class RoutedEventArgs : EventArgs
    {
        public bool Handled { get; set; }
        public object? Source { get; set; }
        public object? OriginalSource => Source;
    }

    public delegate void RoutedEventHandler(object sender, RoutedEventArgs e);

    public class RoutedPropertyChangedEventArgs<T> : RoutedEventArgs
    {
        public RoutedPropertyChangedEventArgs(T oldValue, T newValue) { OldValue = oldValue; NewValue = newValue; }
        public T OldValue { get; }
        public T NewValue { get; }
    }

    public delegate void RoutedPropertyChangedEventHandler<T>(object sender, RoutedPropertyChangedEventArgs<T> e);

    public class SizeChangedEventArgs : RoutedEventArgs
    {
        public SizeChangedEventArgs(Size previous, Size now) { PreviousSize = previous; NewSize = now; }
        public Size PreviousSize { get; }
        public Size NewSize { get; }
        public bool WidthChanged => PreviousSize.Width != NewSize.Width;
        public bool HeightChanged => PreviousSize.Height != NewSize.Height;
    }

    public delegate void SizeChangedEventHandler(object sender, SizeChangedEventArgs e);

    /// <summary>The labs ask it whether they are on screen (to animate or jump straight to the end).</summary>
    public sealed class PresentationSource
    {
        static readonly PresentationSource Shown = new();
        public static PresentationSource? FromVisual(Media.Visual v) => v is UIElement e && e.IsAttached ? Shown : null;
    }
}
