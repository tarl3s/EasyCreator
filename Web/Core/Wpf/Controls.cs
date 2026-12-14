// Panels, controls and shapes for the browser (see Primitives.cs). They only hold state; Web/Components/WpfView.razor
// turns them into HTML (flex, grid, <input type=range>, <select>…) and feeds user input back through the Raise*/Set*
// methods here, which fire the same events as WPF.
using System.Collections;
using System.Collections.ObjectModel;
using System.Windows.Media;

namespace System.Windows.Controls
{
    public sealed class UIElementCollection : IEnumerable<UIElement>
    {
        readonly List<UIElement> _items = new();
        readonly FrameworkElement _owner;
        internal UIElementCollection(FrameworkElement owner) { _owner = owner; }
        public int Count => _items.Count;
        public UIElement this[int i] => _items[i];
        public int Add(UIElement e) { Adopt(e); _items.Add(e); WpfTree.Changed(); return _items.Count - 1; }
        public void Insert(int i, UIElement e) { Adopt(e); _items.Insert(i, e); WpfTree.Changed(); }
        public void Remove(UIElement e) { if (_items.Remove(e)) WpfTree.Changed(); }
        public void RemoveAt(int i) { _items.RemoveAt(i); WpfTree.Changed(); }
        public void RemoveRange(int i, int n) { _items.RemoveRange(i, n); WpfTree.Changed(); }
        public void Clear() { if (_items.Count == 0) return; _items.Clear(); WpfTree.Changed(); }
        public bool Contains(UIElement e) => _items.Contains(e);
        public int IndexOf(UIElement e) => _items.IndexOf(e);
        void Adopt(UIElement e) { if (e is FrameworkElement f) f.Parent = _owner; }
        public IEnumerator<UIElement> GetEnumerator() => _items.GetEnumerator();
        IEnumerator IEnumerable.GetEnumerator() => _items.GetEnumerator();
    }

    public abstract class Panel : FrameworkElement
    {
        Brush? _bg;
        protected Panel() { Children = new UIElementCollection(this); }
        public UIElementCollection Children { get; }
        public Brush? Background { get => _bg; set => Set(ref _bg, value); }
        public override IEnumerable<UIElement> LogicalChildren => Children;
    }

    public enum Orientation { Horizontal, Vertical }

    public class StackPanel : Panel
    {
        Orientation _o = Orientation.Vertical;
        public Orientation Orientation { get => _o; set => Set(ref _o, value); }
    }

    public class WrapPanel : Panel
    {
        Orientation _o = Orientation.Horizontal;
        public Orientation Orientation { get => _o; set => Set(ref _o, value); }
        public double ItemWidth { get; set; } = double.NaN;
        public double ItemHeight { get; set; } = double.NaN;
    }

    public enum Dock { Left, Top, Right, Bottom }

    public class DockPanel : Panel
    {
        static readonly System.Runtime.CompilerServices.ConditionalWeakTable<UIElement, object> Docks = new();
        public bool LastChildFill { get; set; } = true;
        public static void SetDock(UIElement e, Dock d) { Docks.AddOrUpdate(e, d); WpfTree.Changed(); }
        public static Dock GetDock(UIElement e) => Docks.TryGetValue(e, out var d) ? (Dock)d : Dock.Left;
    }

    public sealed class ColumnDefinition
    {
        public GridLength Width { get; set; } = new(1, GridUnitType.Star);
        public double MinWidth { get; set; }
        public double MaxWidth { get; set; } = double.PositiveInfinity;
    }

    public sealed class RowDefinition
    {
        public GridLength Height { get; set; } = new(1, GridUnitType.Star);
        public double MinHeight { get; set; }
        public double MaxHeight { get; set; } = double.PositiveInfinity;
    }

    public class Grid : Panel
    {
        sealed class Cell { public int Row, Column, RowSpan = 1, ColumnSpan = 1; }
        static readonly System.Runtime.CompilerServices.ConditionalWeakTable<UIElement, Cell> Cells = new();
        static Cell Of(UIElement e) => Cells.GetValue(e, _ => new Cell());

        public ObservableCollection<ColumnDefinition> ColumnDefinitions { get; } = new();
        public ObservableCollection<RowDefinition> RowDefinitions { get; } = new();
        public bool ShowGridLines { get; set; }

        public Grid()
        {
            ColumnDefinitions.CollectionChanged += (_, _) => WpfTree.Changed();
            RowDefinitions.CollectionChanged += (_, _) => WpfTree.Changed();
        }

        public static void SetRow(UIElement e, int v) { Of(e).Row = v; WpfTree.Changed(); }
        public static void SetColumn(UIElement e, int v) { Of(e).Column = v; WpfTree.Changed(); }
        public static void SetRowSpan(UIElement e, int v) { Of(e).RowSpan = v; WpfTree.Changed(); }
        public static void SetColumnSpan(UIElement e, int v) { Of(e).ColumnSpan = v; WpfTree.Changed(); }
        public static int GetRow(UIElement e) => Of(e).Row;
        public static int GetColumn(UIElement e) => Of(e).Column;
        public static int GetRowSpan(UIElement e) => Of(e).RowSpan;
        public static int GetColumnSpan(UIElement e) => Of(e).ColumnSpan;
    }

    public class Canvas : Panel
    {
        sealed class Pos { public double Left = double.NaN, Top = double.NaN, Right = double.NaN, Bottom = double.NaN; }
        static readonly System.Runtime.CompilerServices.ConditionalWeakTable<UIElement, Pos> Positions = new();
        static Pos Of(UIElement e) => Positions.GetValue(e, _ => new Pos());
        public static void SetLeft(UIElement e, double v) { Of(e).Left = v; WpfTree.Changed(); }
        public static void SetTop(UIElement e, double v) { Of(e).Top = v; WpfTree.Changed(); }
        public static void SetRight(UIElement e, double v) { Of(e).Right = v; WpfTree.Changed(); }
        public static void SetBottom(UIElement e, double v) { Of(e).Bottom = v; WpfTree.Changed(); }
        public static double GetLeft(UIElement e) => Of(e).Left;
        public static double GetTop(UIElement e) => Of(e).Top;
        public static double GetRight(UIElement e) => Of(e).Right;
        public static double GetBottom(UIElement e) => Of(e).Bottom;
        public static void SetZIndex(UIElement e, int z) { }
    }

    public class Decorator : FrameworkElement
    {
        UIElement? _child;
        public UIElement? Child { get => _child; set { if (value is FrameworkElement f) f.Parent = this; Set(ref _child, value); } }
        public override IEnumerable<UIElement> LogicalChildren => _child == null ? Array.Empty<UIElement>() : new[] { _child };
    }

    public class Border : Decorator
    {
        Brush? _bg, _bb;
        Thickness _bt, _pad;
        CornerRadius _cr;
        public Brush? Background { get => _bg; set => Set(ref _bg, value); }
        public Brush? BorderBrush { get => _bb; set => Set(ref _bb, value); }
        public Thickness BorderThickness { get => _bt; set => Set(ref _bt, value); }
        public Thickness Padding { get => _pad; set => Set(ref _pad, value); }
        public CornerRadius CornerRadius { get => _cr; set => Set(ref _cr, value); }
    }

    public enum StretchDirection { UpOnly, DownOnly, Both }

    public class Viewbox : Decorator
    {
        Stretch _s = Stretch.Uniform;
        public Stretch Stretch { get => _s; set => Set(ref _s, value); }
        public StretchDirection StretchDirection { get; set; } = StretchDirection.Both;
    }

    public enum ScrollBarVisibility { Disabled, Auto, Hidden, Visible }

    public class Control : FrameworkElement
    {
        Brush? _bg, _fg, _bb;
        Thickness _bt, _pad;
        double _fs = double.NaN;
        FontWeight? _fw;
        FontFamily? _ff;
        HorizontalAlignment _hca = HorizontalAlignment.Center;
        public Brush? Background { get => _bg; set => Set(ref _bg, value); }
        public Brush? Foreground { get => _fg; set => Set(ref _fg, value); }
        public Brush? BorderBrush { get => _bb; set => Set(ref _bb, value); }
        public Thickness BorderThickness { get => _bt; set => Set(ref _bt, value); }
        public Thickness Padding { get => _pad; set => Set(ref _pad, value); }
        public double FontSize { get => _fs; set => Set(ref _fs, value); }
        public FontWeight FontWeight { get => _fw ?? FontWeights.Normal; set => Set(ref _fw, value); }
        public bool HasFontWeight => _fw.HasValue;
        public FontFamily? FontFamily { get => _ff; set => Set(ref _ff, value); }
        public HorizontalAlignment HorizontalContentAlignment { get => _hca; set => Set(ref _hca, value); }
        public VerticalAlignment VerticalContentAlignment { get; set; } = VerticalAlignment.Center;
        public ControlTemplate? Template { get; set; }
        public bool IsTabStop { get; set; } = true;
    }

    /// <summary>Templates are not used in the browser (controls are drawn by the site's CSS).</summary>
    public sealed class ControlTemplate { }

    public class ContentControl : Control
    {
        object? _content;
        public object? Content
        {
            get => _content;
            set { if (value is FrameworkElement f) f.Parent = this; Set(ref _content, value); }
        }
        public override IEnumerable<UIElement> LogicalChildren => _content is UIElement e ? new[] { e } : Array.Empty<UIElement>();
    }

    public class ScrollViewer : ContentControl
    {
        public ScrollBarVisibility VerticalScrollBarVisibility { get; set; } = ScrollBarVisibility.Visible;
        public ScrollBarVisibility HorizontalScrollBarVisibility { get; set; } = ScrollBarVisibility.Disabled;
        public bool ScrollRequestedToEnd { get; set; }
        public void ScrollToEnd() { ScrollRequestedToEnd = true; WpfTree.Changed(); }
        public void ScrollToTop() { }
        public void ScrollToHome() { }
    }

    public class ButtonBase : ContentControl
    {
        public event RoutedEventHandler? Click;
        public ButtonBase() { Focusable = true; }
        protected virtual void OnClick() => Click?.Invoke(this, new RoutedEventArgs { Source = this });
        /// <summary>Called by the site.</summary>
        public void RaiseClick() { if (IsEnabled) OnClick(); }
    }

    public class Button : ButtonBase
    {
        public bool IsDefault { get; set; }
        public bool IsCancel { get; set; }
    }

    public class ToggleButton : ButtonBase
    {
        bool? _checked = false;
        public bool? IsChecked
        {
            get => _checked;
            set
            {
                if (_checked == value) return;
                _checked = value;
                WpfTree.Changed();
                if (value == true) Checked?.Invoke(this, new RoutedEventArgs { Source = this });
                else Unchecked?.Invoke(this, new RoutedEventArgs { Source = this });
            }
        }
        public event RoutedEventHandler? Checked, Unchecked;
        protected override void OnClick()
        {
            Toggle();
            base.OnClick();
        }
        protected virtual void Toggle() => IsChecked = IsChecked != true;
    }

    public class CheckBox : ToggleButton { }

    public class RadioButton : ToggleButton
    {
        public string GroupName { get; set; } = "";
        protected override void Toggle()
        {
            if (IsChecked == true) return;
            if (Parent is Panel p)
                foreach (var r in p.Children.OfType<RadioButton>())
                    if (r != this && r.GroupName == GroupName) r.IsChecked = false;
            IsChecked = true;
        }
    }

    public abstract class RangeBase : Control
    {
        double _min, _max = 1, _value;
        public double Minimum { get => _min; set { Set(ref _min, value); Value = _value; } }
        public double Maximum { get => _max; set { Set(ref _max, value); Value = _value; } }
        public double SmallChange { get; set; } = 0.1;
        public double LargeChange { get; set; } = 1;
        public event RoutedPropertyChangedEventHandler<double>? ValueChanged;
        public double Value
        {
            get => _value;
            set
            {
                double v = Math.Clamp(value, _min, Math.Max(_min, _max));
                if (v == _value) return;
                double old = _value;
                _value = v;
                WpfTree.Changed();
                OnValueChanged(old, v);
            }
        }
        protected virtual void OnValueChanged(double oldValue, double newValue) =>
            ValueChanged?.Invoke(this, new RoutedPropertyChangedEventArgs<double>(oldValue, newValue) { Source = this });
    }

    public enum TickPlacement { None, TopLeft, BottomRight, Both }

    public class Slider : RangeBase
    {
        public Slider() { Focusable = true; }
        public double TickFrequency { get; set; } = 1;
        public bool IsSnapToTickEnabled { get; set; }
        public TickPlacement TickPlacement { get; set; }
        public Orientation Orientation { get; set; } = Orientation.Horizontal;
        public bool IsMoveToPointEnabled { get; set; }
        /// <summary>Step the browser's range input uses.</summary>
        public double Step => IsSnapToTickEnabled && TickFrequency > 0 ? TickFrequency : SmallChange > 0 ? Math.Min(SmallChange, (Maximum - Minimum) / 100) : (Maximum - Minimum) / 1000;
    }

    public class SelectionChangedEventArgs : RoutedEventArgs
    {
        public SelectionChangedEventArgs(IList removed, IList added) { RemovedItems = removed; AddedItems = added; }
        public IList RemovedItems { get; }
        public IList AddedItems { get; }
    }

    public delegate void SelectionChangedEventHandler(object sender, SelectionChangedEventArgs e);

    public sealed class ItemCollection : Collection<object>
    {
        protected override void InsertItem(int index, object item) { base.InsertItem(index, item); WpfTree.Changed(); }
        protected override void RemoveItem(int index) { base.RemoveItem(index); WpfTree.Changed(); }
        protected override void ClearItems() { base.ClearItems(); WpfTree.Changed(); }
    }

    public class ComboBoxItem : ContentControl
    {
        public bool IsSelected { get; set; }
    }

    public class ComboBox : Control
    {
        int _index = -1;
        public ComboBox() { Focusable = true; }
        public ItemCollection Items { get; } = new();
        public bool IsEditable { get; set; }
        public double MaxDropDownHeight { get; set; }
        public event SelectionChangedEventHandler? SelectionChanged;
        public int SelectedIndex
        {
            get => _index;
            set
            {
                if (value < -1 || value >= Items.Count) value = -1;
                if (value == _index) return;
                var old = SelectedItem;
                _index = value;
                WpfTree.Changed();
                SelectionChanged?.Invoke(this, new SelectionChangedEventArgs(old == null ? Array.Empty<object>() : new[] { old },
                    SelectedItem == null ? Array.Empty<object>() : new[] { SelectedItem }) { Source = this });
            }
        }
        public object? SelectedItem
        {
            get => _index >= 0 && _index < Items.Count ? Items[_index] : null;
            set => SelectedIndex = value == null ? -1 : Items.IndexOf(value);
        }
        public object? SelectedValue => SelectedItem is ComboBoxItem c ? c.Tag ?? c.Content : SelectedItem;
        public string Text => SelectedItem is ComboBoxItem c ? c.Content?.ToString() ?? "" : SelectedItem?.ToString() ?? "";
        /// <summary>Text shown for an item.</summary>
        public static string ItemText(object? item) => item is ComboBoxItem c ? c.Content?.ToString() ?? "" : item?.ToString() ?? "";
    }

    public class TextBlock : FrameworkElement
    {
        string _text = "";
        Brush? _fg, _bg;
        double _fs = double.NaN;
        FontWeight? _fw;
        FontStyle? _fst;
        FontFamily? _ff;
        TextWrapping _wrap = TextWrapping.NoWrap;
        TextAlignment _align;
        Thickness _pad;
        public TextBlock() { Inlines = new InlineCollection(this); }
        public TextBlock(Documents.Inline inline) : this() { Inlines.Add(inline); }
        /// <summary>Setting Text replaces the inlines, as in WPF.</summary>
        public string Text
        {
            get => Inlines.Count > 0 ? string.Concat(Inlines.Select(i => i.PlainText)) : _text;
            set { Inlines.ClearSilently(); Set(ref _text, value ?? ""); WpfTree.Changed(); }
        }
        public InlineCollection Inlines { get; }
        public Brush? Foreground { get => _fg; set => Set(ref _fg, value); }
        public Brush? Background { get => _bg; set => Set(ref _bg, value); }
        public double FontSize { get => _fs; set => Set(ref _fs, value); }
        public FontWeight FontWeight { get => _fw ?? FontWeights.Normal; set => Set(ref _fw, value); }
        public bool HasFontWeight => _fw.HasValue;
        public FontStyle FontStyle { get => _fst ?? FontStyles.Normal; set => Set(ref _fst, value); }
        public FontFamily? FontFamily { get => _ff; set => Set(ref _ff, value); }
        public TextWrapping TextWrapping { get => _wrap; set => Set(ref _wrap, value); }
        public TextAlignment TextAlignment { get => _align; set => Set(ref _align, value); }
        public TextTrimming TextTrimming { get; set; }
        public Thickness Padding { get => _pad; set => Set(ref _pad, value); }
        public double LineHeight { get; set; } = double.NaN;
    }

    public sealed class InlineCollection : IEnumerable<Documents.Inline>
    {
        readonly List<Documents.Inline> _items = new();
        readonly TextBlock _owner;
        internal InlineCollection(TextBlock owner) { _owner = owner; }
        public int Count => _items.Count;
        public void Add(Documents.Inline i) { _items.Add(i); WpfTree.Changed(); }
        public void Add(string text) => Add(new Documents.Run(text));
        public void Clear() { _items.Clear(); WpfTree.Changed(); }
        internal void ClearSilently() => _items.Clear();
        public IEnumerator<Documents.Inline> GetEnumerator() => _items.GetEnumerator();
        IEnumerator IEnumerable.GetEnumerator() => _items.GetEnumerator();
    }

    public class TextChangedEventArgs : RoutedEventArgs { }
    public delegate void TextChangedEventHandler(object sender, TextChangedEventArgs e);

    public class TextBox : Control
    {
        string _text = "";
        public TextBox() { Focusable = true; }
        public string Text
        {
            get => _text;
            set
            {
                value ??= "";
                if (value == _text) return;
                _text = value;
                WpfTree.Changed();
                TextChanged?.Invoke(this, new TextChangedEventArgs { Source = this });
            }
        }
        public event TextChangedEventHandler? TextChanged;
        public bool AcceptsReturn { get; set; }
        public bool AcceptsTab { get; set; }
        public bool IsReadOnly { get; set; }
        public int MaxLength { get; set; }
        public TextWrapping TextWrapping { get; set; }
        public TextAlignment TextAlignment { get; set; }
        public Brush? CaretBrush { get; set; }
        public ScrollBarVisibility VerticalScrollBarVisibility { get; set; }
        public ScrollBarVisibility HorizontalScrollBarVisibility { get; set; }
        public void ScrollToEnd() { }
        public void SelectAll() { }
    }

    public class Label : ContentControl { }
}

namespace System.Windows.Controls.Primitives
{
    public class UniformGrid : Panel
    {
        int _cols, _rows;
        public int Columns { get => _cols; set => Set(ref _cols, value); }
        public int Rows { get => _rows; set => Set(ref _rows, value); }
    }
}

namespace System.Windows.Documents
{
    public abstract class Inline
    {
        public Brush? Foreground { get; set; }
        public Brush? Background { get; set; }
        public FontWeight? FontWeight { get; set; }
        public FontStyle? FontStyle { get; set; }
        public double FontSize { get; set; } = double.NaN;
        public FontFamily? FontFamily { get; set; }
        public abstract string PlainText { get; }
    }

    public class Run : Inline
    {
        public Run() { }
        public Run(string text) { Text = text; }
        public string Text { get; set; } = "";
        public override string PlainText => Text;
    }

    public class LineBreak : Inline
    {
        public override string PlainText => "\n";
    }

    public class Bold : Inline
    {
        public Bold(Inline inner) { Inner = inner; FontWeight = FontWeights.Bold; }
        public Inline Inner { get; }
        public override string PlainText => Inner.PlainText;
    }
}

namespace System.Windows.Shapes
{
    /// <summary>Shapes draw themselves on a canvas the size of their box (as WPF does).</summary>
    public abstract class Shape : FrameworkElement
    {
        Brush? _fill, _stroke;
        double _st = 1;
        public Brush? Fill { get => _fill; set { Set(ref _fill, value); InvalidateVisual(); } }
        public Brush? Stroke { get => _stroke; set { Set(ref _stroke, value); InvalidateVisual(); } }
        public double StrokeThickness { get => _st; set { Set(ref _st, value); InvalidateVisual(); } }
        public DoubleCollection? StrokeDashArray { get; set; }
        public PenLineCap StrokeStartLineCap { get; set; }
        public PenLineCap StrokeEndLineCap { get; set; }
        public PenLineJoin StrokeLineJoin { get; set; }
        public Stretch Stretch { get; set; }
        protected Pen? MakePen() => Stroke == null || StrokeThickness <= 0 ? null : new Pen(Stroke, StrokeThickness)
        {
            StartLineCap = StrokeStartLineCap, EndLineCap = StrokeEndLineCap, LineJoin = StrokeLineJoin,
            DashStyle = StrokeDashArray == null ? null : new DashStyle(StrokeDashArray, 0),
        };
        protected double BoxW => double.IsNaN(Width) ? ActualWidth : Width;
        protected double BoxH => double.IsNaN(Height) ? ActualHeight : Height;
    }

    public sealed class Ellipse : Shape
    {
        protected override void OnRender(DrawingContext dc)
        {
            double t = Stroke == null ? 0 : StrokeThickness / 2;
            dc.DrawEllipse(Fill, MakePen(), new Point(BoxW / 2, BoxH / 2), Math.Max(0, BoxW / 2 - t), Math.Max(0, BoxH / 2 - t));
        }
    }

    public sealed class Rectangle : Shape
    {
        public double RadiusX { get; set; }
        public double RadiusY { get; set; }
        protected override void OnRender(DrawingContext dc)
        {
            double t = Stroke == null ? 0 : StrokeThickness / 2;
            dc.DrawRoundedRectangle(Fill, MakePen(), new Rect(t, t, Math.Max(0, BoxW - 2 * t), Math.Max(0, BoxH - 2 * t)), RadiusX, RadiusY);
        }
    }

    public sealed class Line : Shape
    {
        double _x1, _y1, _x2, _y2;
        public double X1 { get => _x1; set { Set(ref _x1, value); InvalidateVisual(); } }
        public double Y1 { get => _y1; set { Set(ref _y1, value); InvalidateVisual(); } }
        public double X2 { get => _x2; set { Set(ref _x2, value); InvalidateVisual(); } }
        public double Y2 { get => _y2; set { Set(ref _y2, value); InvalidateVisual(); } }
        protected override void OnRender(DrawingContext dc)
        {
            var p = MakePen();
            if (p != null) dc.DrawLine(p, new Point(X1, Y1), new Point(X2, Y2));
        }
    }

    public sealed class Polyline : Shape
    {
        PointCollection _points = new();
        public PointCollection Points { get => _points; set { Set(ref _points, value); InvalidateVisual(); } }
        protected override void OnRender(DrawingContext dc)
        {
            var p = MakePen();
            if (p == null || Points.Count < 2) return;
            var g = new StreamGeometry();
            using (var c = g.Open())
            {
                c.BeginFigure(Points[0], false, false);
                for (int i = 1; i < Points.Count; i++) c.LineTo(Points[i], true, false);
            }
            dc.DrawGeometry(null, p, g);
        }
    }

    public sealed class Polygon : Shape
    {
        public PointCollection Points { get; set; } = new();
        protected override void OnRender(DrawingContext dc)
        {
            if (Points.Count < 2) return;
            var g = new StreamGeometry();
            using (var c = g.Open())
            {
                c.BeginFigure(Points[0], true, true);
                for (int i = 1; i < Points.Count; i++) c.LineTo(Points[i], true, false);
            }
            dc.DrawGeometry(Fill, MakePen(), g);
        }
    }

    public sealed class Path : Shape
    {
        public Geometry? Data { get; set; }
        protected override void OnRender(DrawingContext dc)
        {
            if (Data != null) dc.DrawGeometry(Fill, MakePen(), Data);
        }
    }
}
