// UIElement/FrameworkElement for the browser (see Primitives.cs): a tree of elements whose properties the site turns
// into HTML (Web/Components/WpfView.razor). Every change asks the site for a new render (WpfTree.Changed); elements
// that draw themselves (OnRender overrides) become a <canvas>, redrawn after InvalidateVisual.
using System.Reflection;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace System.Windows
{
    /// <summary>The link between the element tree and the site that shows it.</summary>
    public static class WpfTree
    {
        /// <summary>Set by the site: schedules one re-render (several changes in a row cost one render).</summary>
        public static Action? RequestRender;
        static bool _pending;
        /// <summary>True while the site builds the HTML: changes made then (sizes it reports) need no new render.</summary>
        public static bool Rendering;
        public static void Changed()
        {
            if (_pending || Rendering) return;
            _pending = true;
            RequestRender?.Invoke();
        }
        /// <summary>Called by the site when it renders.</summary>
        public static void Rendered() => _pending = false;
    }

    public class UIElement : Visual, Input.IInputElement
    {
        static readonly Dictionary<Type, bool> DrawsCache = new();
        static int _nextId;
        /// <summary>Stable id for the DOM element (canvas lookups, sizes, events).</summary>
        public int Uid { get; } = ++_nextId;

        protected static void Set<T>(ref T field, T value)
        {
            if (EqualityComparer<T>.Default.Equals(field, value)) return;
            field = value;
            WpfTree.Changed();
        }

        Visibility _visibility;
        double _opacity = 1;
        bool _enabled = true, _hitTest = true, _clip;
        Transform? _renderTransform;
        Point _renderOrigin;
        public Visibility Visibility { get => _visibility; set => Set(ref _visibility, value); }
        public double Opacity { get => _opacity; set => Set(ref _opacity, value); }
        public bool IsEnabled { get => _enabled; set { if (_enabled == value) return; _enabled = value; WpfTree.Changed(); IsEnabledChanged?.Invoke(this, new DependencyPropertyChangedEventArgs(!value, value)); } }
        public bool IsHitTestVisible { get => _hitTest; set => Set(ref _hitTest, value); }
        public bool ClipToBounds { get => _clip; set => Set(ref _clip, value); }
        public bool Focusable { get; set; }
        public bool IsVisible => Visibility == Visibility.Visible && IsAttached;
        public Transform? RenderTransform { get => _renderTransform; set => Set(ref _renderTransform, value); }
        public Point RenderTransformOrigin { get => _renderOrigin; set => Set(ref _renderOrigin, value); }
        public object? Effect { get; set; }
        public Dispatcher Dispatcher => Dispatcher.Current;
        public event DependencyPropertyChangedEventHandler? IsEnabledChanged;

        /// <summary>True while the site shows this element.</summary>
        public bool IsAttached { get; set; }

        // ---- drawing
        /// <summary>True when the type overrides OnRender: the site gives it a canvas.</summary>
        public bool DrawsItself
        {
            get
            {
                var t = GetType();
                if (DrawsCache.TryGetValue(t, out bool d)) return d;
                var m = t.GetMethod(nameof(OnRender), BindingFlags.Instance | BindingFlags.NonPublic);
                return DrawsCache[t] = m != null && m.DeclaringType != typeof(UIElement);
            }
        }
        public bool NeedsDraw { get; set; } = true;
        public void InvalidateVisual() { NeedsDraw = true; WpfTree.Changed(); }
        public void InvalidateMeasure() => WpfTree.Changed();
        public void InvalidateArrange() => WpfTree.Changed();
        public void UpdateLayout() { }
        protected virtual void OnRender(DrawingContext dc) { }
        /// <summary>Called by the site to record the drawing.</summary>
        public void Render(DrawingContext dc) => OnRender(dc);

        // ---- input (raised by the site)
        bool _captured;
        public bool IsMouseCaptured => _captured;
        public bool IsMouseOver { get; set; }
        public bool IsKeyboardFocused { get; set; }
        public bool IsFocused => IsKeyboardFocused;
        public bool CaptureMouse() { _captured = true; return true; }
        public void ReleaseMouseCapture() => _captured = false;
        public bool Focus() { Keyboard.Focused = this; return true; }

        public event MouseButtonEventHandler? MouseLeftButtonDown, MouseLeftButtonUp, PreviewMouseLeftButtonDown, PreviewMouseLeftButtonUp, MouseDown, MouseUp;
        public event MouseEventHandler? MouseMove, MouseEnter, MouseLeave;
        public event MouseWheelEventHandler? MouseWheel;
        public event KeyEventHandler? KeyDown, KeyUp, PreviewKeyDown;
        public event KeyboardFocusChangedEventHandler? GotKeyboardFocus, LostKeyboardFocus;

        protected virtual void OnMouseLeftButtonDown(MouseButtonEventArgs e) { }
        protected virtual void OnMouseLeftButtonUp(MouseButtonEventArgs e) { }
        protected virtual void OnMouseMove(MouseEventArgs e) { }
        protected virtual void OnMouseEnter(MouseEventArgs e) { }
        protected virtual void OnMouseLeave(MouseEventArgs e) { }
        protected virtual void OnMouseWheel(MouseWheelEventArgs e) { }
        protected virtual void OnKeyDown(KeyEventArgs e) { }
        protected virtual void OnGotKeyboardFocus(KeyboardFocusChangedEventArgs e) { }
        protected virtual void OnLostKeyboardFocus(KeyboardFocusChangedEventArgs e) { }

        public void RaiseMouseDown(Point p, int button)
        {
            var e = new MouseButtonEventArgs(this, p) { ChangedButton = button == 2 ? MouseButton.Right : MouseButton.Left };
            MouseDown?.Invoke(this, e);
            if (button != 0) return;
            PreviewMouseLeftButtonDown?.Invoke(this, e);
            MouseLeftButtonDown?.Invoke(this, e);
            OnMouseLeftButtonDown(e);
        }

        public void RaiseMouseUp(Point p, int button)
        {
            var e = new MouseButtonEventArgs(this, p) { ChangedButton = button == 2 ? MouseButton.Right : MouseButton.Left };
            MouseUp?.Invoke(this, e);
            if (button == 0)
            {
                PreviewMouseLeftButtonUp?.Invoke(this, e);
                MouseLeftButtonUp?.Invoke(this, e);
                OnMouseLeftButtonUp(e);
            }
            _captured = false;
        }

        public void RaiseMouseMove(Point p)
        {
            var e = new MouseEventArgs(this, p);
            MouseMove?.Invoke(this, e);
            OnMouseMove(e);
        }

        public void RaiseMouseEnter(Point p)
        {
            IsMouseOver = true;
            var e = new MouseEventArgs(this, p);
            MouseEnter?.Invoke(this, e);
            OnMouseEnter(e);
        }

        public void RaiseMouseLeave(Point p)
        {
            IsMouseOver = false;
            var e = new MouseEventArgs(this, p);
            MouseLeave?.Invoke(this, e);
            OnMouseLeave(e);
        }

        public void RaiseWheel(Point p, int delta)
        {
            var e = new MouseWheelEventArgs(this, p, delta);
            MouseWheel?.Invoke(this, e);
            OnMouseWheel(e);
        }

        public bool RaiseKeyDown(Key key)
        {
            var e = new KeyEventArgs(key);
            PreviewKeyDown?.Invoke(this, e);
            if (!e.Handled) KeyDown?.Invoke(this, e);
            if (!e.Handled) OnKeyDown(e);
            return e.Handled;
        }

        public void RaiseKeyUp(Key key) => KeyUp?.Invoke(this, new KeyEventArgs(key));

        public void RaiseFocus(bool got)
        {
            IsKeyboardFocused = got;
            var e = new KeyboardFocusChangedEventArgs();
            if (got) { GotKeyboardFocus?.Invoke(this, e); OnGotKeyboardFocus(e); }
            else { LostKeyboardFocus?.Invoke(this, e); OnLostKeyboardFocus(e); }
        }
    }

    public class FrameworkElement : UIElement
    {
        double _w = double.NaN, _h = double.NaN, _minW, _minH, _maxW = double.PositiveInfinity, _maxH = double.PositiveInfinity;
        Thickness _margin;
        HorizontalAlignment _ha = HorizontalAlignment.Stretch;
        VerticalAlignment _va = VerticalAlignment.Stretch;
        Cursor? _cursor;
        object? _toolTip;
        public double Width { get => _w; set => Set(ref _w, value); }
        public double Height { get => _h; set => Set(ref _h, value); }
        public double MinWidth { get => _minW; set => Set(ref _minW, value); }
        public double MinHeight { get => _minH; set => Set(ref _minH, value); }
        public double MaxWidth { get => _maxW; set => Set(ref _maxW, value); }
        public double MaxHeight { get => _maxH; set => Set(ref _maxH, value); }
        public Thickness Margin { get => _margin; set => Set(ref _margin, value); }
        public HorizontalAlignment HorizontalAlignment { get => _ha; set => Set(ref _ha, value); }
        public VerticalAlignment VerticalAlignment { get => _va; set => Set(ref _va, value); }
        public Cursor? Cursor { get => _cursor; set => Set(ref _cursor, value); }
        public object? ToolTip { get => _toolTip; set => Set(ref _toolTip, value); }
        public object? Tag { get; set; }
        public string Name { get; set; } = "";
        public object? DataContext { get; set; }
        public object? FocusVisualStyle { get; set; }
        public FrameworkElement? Parent { get; internal set; }

        /// <summary>Laid-out size, reported by the site (explicit Width/Height until then).</summary>
        public double ActualWidth { get; private set; }
        public double ActualHeight { get; private set; }
        public Size RenderSize => new(ActualWidth, ActualHeight);
        public bool IsLoaded => IsAttached;

        public event SizeChangedEventHandler? SizeChanged;
        public event RoutedEventHandler? Loaded, Unloaded;

        public FrameworkElement()
        {
            ActualWidth = 0;
            ActualHeight = 0;
        }

        /// <summary>Called by the site after layout.</summary>
        public void SetActualSize(double w, double h)
        {
            if (Math.Abs(w - ActualWidth) < 0.5 && Math.Abs(h - ActualHeight) < 0.5) return;
            var old = new Size(ActualWidth, ActualHeight);
            ActualWidth = w;
            ActualHeight = h;
            NeedsDraw = true;
            SizeChanged?.Invoke(this, new SizeChangedEventArgs(old, new Size(w, h)));
            OnRenderSizeChanged(new SizeChangedInfo(old, new Size(w, h)));
            WpfTree.Changed();
        }

        protected virtual void OnRenderSizeChanged(SizeChangedInfo info) { }

        public void RaiseLoaded(bool loaded)
        {
            if (loaded) Loaded?.Invoke(this, new RoutedEventArgs());
            else Unloaded?.Invoke(this, new RoutedEventArgs());
        }

        /// <summary>Children for the site to render (panels, decorators and content controls override).</summary>
        public virtual IEnumerable<UIElement> LogicalChildren => Array.Empty<UIElement>();
    }

    public sealed class SizeChangedInfo
    {
        public SizeChangedInfo(Size previous, Size now) { PreviousSize = previous; NewSize = now; }
        public Size PreviousSize { get; }
        public Size NewSize { get; }
    }

    public class DependencyPropertyChangedEventArgs : EventArgs
    {
        public DependencyPropertyChangedEventArgs(object? oldValue, object? newValue) { OldValue = oldValue; NewValue = newValue; }
        public object? OldValue { get; }
        public object? NewValue { get; }
    }

    public delegate void DependencyPropertyChangedEventHandler(object sender, DependencyPropertyChangedEventArgs e);

    public enum MessageBoxButton { OK, OKCancel, YesNoCancel, YesNo }
    public enum MessageBoxResult { None, OK, Cancel, Yes, No }
}

namespace System.Windows.Input
{
    public sealed class Cursor
    {
        internal Cursor(string css) { Css = css; }
        public string Css { get; }
    }

    public static class Cursors
    {
        public static Cursor Arrow { get; } = new("default");
        public static Cursor Hand { get; } = new("pointer");
        public static Cursor SizeWE { get; } = new("ew-resize");
        public static Cursor SizeNS { get; } = new("ns-resize");
        public static Cursor SizeAll { get; } = new("move");
        public static Cursor Cross { get; } = new("crosshair");
        public static Cursor IBeam { get; } = new("text");
        public static Cursor None { get; } = new("none");
    }

    public enum MouseButton { Left, Middle, Right }
    public enum MouseButtonState { Released, Pressed }
    public enum ModifierKeys { None = 0, Alt = 1, Control = 2, Shift = 4 }

    public class InputEventArgs : RoutedEventArgs { }

    public class MouseEventArgs : InputEventArgs
    {
        readonly UIElement? _target;
        readonly Point _p;
        public MouseEventArgs(UIElement? target, Point p) { _target = target; _p = p; Source = target; }
        /// <summary>Position relative to <paramref name="relativeTo"/> (only the element that raised it is supported).</summary>
        public Point GetPosition(IInputElement? relativeTo) => _p;
        public MouseButtonState LeftButton { get; set; }
    }

    public interface IInputElement { }

    public sealed class MouseButtonEventArgs : MouseEventArgs
    {
        public MouseButtonEventArgs(UIElement? target, Point p) : base(target, p) { }
        public MouseButton ChangedButton { get; set; }
        public int ClickCount { get; set; } = 1;
    }

    public sealed class MouseWheelEventArgs : MouseEventArgs
    {
        public MouseWheelEventArgs(UIElement? target, Point p, int delta) : base(target, p) { Delta = delta; }
        public int Delta { get; }
    }

    public sealed class KeyEventArgs : InputEventArgs
    {
        public KeyEventArgs(Key key) { Key = key; }
        public Key Key { get; }
    }

    public sealed class KeyboardFocusChangedEventArgs : InputEventArgs { }

    public delegate void MouseEventHandler(object sender, MouseEventArgs e);
    public delegate void MouseButtonEventHandler(object sender, MouseButtonEventArgs e);
    public delegate void MouseWheelEventHandler(object sender, MouseWheelEventArgs e);
    public delegate void KeyEventHandler(object sender, KeyEventArgs e);
    public delegate void KeyboardFocusChangedEventHandler(object sender, KeyboardFocusChangedEventArgs e);

    public enum Key
    {
        None, Left, Right, Up, Down, Home, End, PageUp, PageDown, Enter, Return = Enter, Escape, Space, Tab, Back, Delete,
        Add, Subtract, OemPlus, OemMinus,
        A, B, C, D, E, F, G, H, I, J, K, L, M, N, O, P, Q, R, S, T, U, V, W, X, Y, Z,
        D0, D1, D2, D3, D4, D5, D6, D7, D8, D9,
    }

    public static class Keyboard
    {
        public static UIElement? Focused { get; set; }
        public static ModifierKeys Modifiers { get; set; }
        public static UIElement? FocusedElement => Focused;
        public static UIElement? Focus(UIElement? e) { Focused = e; return e; }
    }

    public static class Mouse
    {
        public static MouseButtonState LeftButton { get; set; }
    }
}

namespace System.Windows.Threading
{
    public enum DispatcherPriority { Normal, Render, Background, Loaded, Input, ApplicationIdle, ContextIdle, Send }

    /// <summary>The one UI thread: BeginInvoke queues work for the next turn of the event loop.</summary>
    public sealed class Dispatcher
    {
        public static Dispatcher Current { get; } = new();
        public static Dispatcher CurrentDispatcher => Current;
        public DispatcherOperation BeginInvoke(Action a) => BeginInvoke(a, DispatcherPriority.Normal);
        public DispatcherOperation BeginInvoke(Action a, DispatcherPriority p)
        {
            _ = Task.Run(async () => { await Task.Yield(); a(); WpfTree.Changed(); });
            return new DispatcherOperation();
        }
        public DispatcherOperation BeginInvoke(DispatcherPriority p, Action a) => BeginInvoke(a, p);
        public void Invoke(Action a) => a();
        public T Invoke<T>(Func<T> f) => f();
        public bool CheckAccess() => true;
        public void VerifyAccess() { }
    }

    public sealed class DispatcherOperation { }

    public sealed class DispatcherTimer
    {
        Timer? _timer;
        public DispatcherTimer() { }
        public DispatcherTimer(DispatcherPriority priority) { }
        public TimeSpan Interval { get; set; } = TimeSpan.FromMilliseconds(100);
        public bool IsEnabled { get => _timer != null; set { if (value) Start(); else Stop(); } }
        public object? Tag { get; set; }
        public event EventHandler? Tick;

        public void Start()
        {
            if (_timer != null) return;
            var ms = Math.Max(1, (int)Interval.TotalMilliseconds);
            _timer = new Timer(_ =>
            {
                if (_timer == null) return;
                Tick?.Invoke(this, EventArgs.Empty);
                WpfTree.Changed();
            }, null, ms, ms);
        }

        public void Stop()
        {
            _timer?.Dispose();
            _timer = null;
        }
    }

    /// <summary>Drives <see cref="Media.CompositionTarget.Rendering"/> while anything listens.</summary>
    public static class UiLoop
    {
        static bool _running;
        /// <summary>Set by the site to a real animation-frame loop; the fallback is a 16 ms timer.</summary>
        public static Action? Start;

        internal static void Wake()
        {
            if (_running) return;
            _running = true;
            if (Start != null) { Start(); return; }
            _ = Fallback();
        }

        static async Task Fallback()
        {
            while (Frame()) await Task.Delay(16);
        }

        /// <summary>One frame: fires Rendering; false (and stops) when nobody listens.</summary>
        public static bool Frame()
        {
            if (!Media.CompositionTarget.Active) { _running = false; return false; }
            Media.CompositionTarget.Fire();
            WpfTree.Changed();
            return true;
        }
    }
}
