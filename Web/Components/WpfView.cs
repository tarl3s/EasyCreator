using System.Globalization;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;
using MouseEventArgs = Microsoft.AspNetCore.Components.Web.MouseEventArgs;
using KeyboardEventArgs = Microsoft.AspNetCore.Components.Web.KeyboardEventArgs;

namespace EasyCreator.Web.Components;

/// <summary>Shows a tree of the browser's WPF stand-in elements (Web/Core/Wpf) as HTML: panels become flex/grid boxes,
/// controls become inputs, and elements that draw themselves (OnRender) become a canvas that wwwroot/js/wpf.js paints
/// from the recorded DrawList. User input goes back through the elements' Raise*/property setters, which fire the
/// same events as on the desktop, so the lab code runs unchanged.</summary>
public sealed class WpfView : ComponentBase, IDisposable
{
    [Parameter, EditorRequired] public UIElement Root { get; set; } = null!;
    [Inject] IJSRuntime JS { get; set; } = null!;

    static readonly List<WpfView> Live = new();
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    readonly Dictionary<int, UIElement> _byUid = new();
    HashSet<UIElement> _attached = new();
    readonly HashSet<int> _imagesSent = new();
    /// <summary>CSS size of each canvas box as the browser laid it out.</summary>
    readonly Dictionary<int, (double W, double H)> _css = new();
    /// <summary>Logical size of canvases inside a Viewbox (drawn at their own Width×Height, scaled by CSS).</summary>
    readonly Dictionary<int, (double W, double H)> _fixed = new();
    DotNetObjectReference<WpfView>? _self;
    bool _disposed;

    protected override void OnInitialized()
    {
        Live.Add(this);
        WpfTree.RequestRender = RenderAll;
        System.Windows.Threading.UiLoop.Start = () => _ = FrameLoop();
        FormattedText.Measurer ??= (text, font) => ((IJSInProcessRuntime)JS).Invoke<double>("ecWpf.measure", text, font);
    }

    static void RenderAll()
    {
        foreach (var v in Live.ToArray()) _ = v.InvokeAsync(v.StateHasChanged);
    }

    static async Task FrameLoop()
    {
        while (System.Windows.Threading.UiLoop.Frame()) await Task.Delay(16);
    }

    // ------------------------------------------------------------------ rendering

    protected override void BuildRenderTree(RenderTreeBuilder b)
    {
        WpfTree.Rendered();
        WpfTree.Rendering = true;
        try { Build(b); }
        finally { WpfTree.Rendering = false; }
    }

    void Build(RenderTreeBuilder b)
    {
        _byUid.Clear();
        _fixed.Clear();
        var now = new HashSet<UIElement>();
        b.OpenElement(0, "div");
        b.AddAttribute(1, "class", "wpf-root");
        Element(b, Root, Kind.Block, now);
        b.CloseElement();
        foreach (var e in now.Where(e => !_attached.Contains(e)))
        {
            e.IsAttached = true;
            e.NeedsDraw = true;
            if (e is FrameworkElement f) f.RaiseLoaded(true);
        }
        foreach (var e in _attached.Where(e => !now.Contains(e)))
        {
            e.IsAttached = false;
            if (e is FrameworkElement f) f.RaiseLoaded(false);
        }
        _attached = now;
    }

    enum Kind { Block, Column, Row, Wrap, Grid, UniformGrid, Canvas, DockH, DockV }

    void Element(RenderTreeBuilder b, UIElement el, Kind parent, HashSet<UIElement> seen, string extraStyle = "")
    {
        if (el.Visibility == Visibility.Collapsed) return;
        seen.Add(el);
        _byUid[el.Uid] = el;
        var fe = el as FrameworkElement;
        var style = new StringBuilder(extraStyle);
        Common(style, el, parent);

        b.OpenRegion(el.Uid);
        if (el.DrawsItself) { CanvasBox(b, el, style, parent); b.CloseRegion(); return; }

        switch (el)
        {
            case Button or ToggleButton when el is not CheckBox and not RadioButton:
                ButtonEl(b, (ButtonBase)el, style, seen);
                break;
            case CheckBox or RadioButton:
                CheckEl(b, (ToggleButton)el, style, seen);
                break;
            case Slider s:
                SliderEl(b, s, style);
                break;
            case ComboBox c:
                ComboEl(b, c, style);
                break;
            case TextBox t:
                TextBoxEl(b, t, style);
                break;
            case TextBlock t:
                TextEl(b, t, style);
                break;
            case Panel p:
                PanelEl(b, p, style, seen);
                break;
            case Viewbox v:
                ViewboxEl(b, v, style, seen);
                break;
            case Border bd:
                if (bd.Background != null) style.Append("background:").Append(Css(bd.Background)).Append(';');
                if (bd.BorderBrush != null && !bd.BorderThickness.IsZero)
                    style.Append("border-style:solid;border-color:").Append(Css(bd.BorderBrush)).Append(";border-width:").Append(Th(bd.BorderThickness)).Append(';');
                style.Append("border-radius:").Append(Px(bd.CornerRadius.TopLeft)).Append(' ').Append(Px(bd.CornerRadius.TopRight)).Append(' ')
                    .Append(Px(bd.CornerRadius.BottomRight)).Append(' ').Append(Px(bd.CornerRadius.BottomLeft)).Append(';');
                if (!bd.Padding.IsZero) style.Append("padding:").Append(Th(bd.Padding)).Append(';');
                Box(b, "div", "wpf-col", style, bd.Child, seen);
                break;
            case ScrollViewer sv:
                style.Append(sv.HorizontalScrollBarVisibility == ScrollBarVisibility.Disabled ? "overflow-x:hidden;" : "overflow-x:auto;");
                style.Append(sv.VerticalScrollBarVisibility == ScrollBarVisibility.Disabled ? "overflow-y:hidden;" : "overflow-y:auto;");
                Box(b, "div", "wpf-col", style, sv.Content as UIElement, seen);
                break;
            case ContentControl cc:
                ControlText(style, cc);
                if (cc.Content is UIElement inner) Box(b, "div", "wpf-col", style, inner, seen);
                else { b.OpenElement(0, "div"); b.AddAttribute(1, "style", style.ToString()); b.AddContent(2, cc.Content?.ToString()); b.CloseElement(); }
                break;
            case Decorator d:
                Box(b, "div", "wpf-col", style, d.Child, seen);
                break;
            default:
                b.OpenElement(0, "div");
                b.AddAttribute(1, "style", style.ToString());
                b.CloseElement();
                break;
        }
        b.CloseRegion();
    }

    void Box(RenderTreeBuilder b, string tag, string cls, StringBuilder style, UIElement? child, HashSet<UIElement> seen)
    {
        b.OpenElement(0, tag);
        b.AddAttribute(1, "class", cls);
        b.AddAttribute(2, "style", style.ToString());
        if (child != null) Element(b, child, Kind.Column, seen);
        b.CloseElement();
    }

    /// <summary>Size, margin, alignment in the parent, opacity, cursor.</summary>
    static void Common(StringBuilder s, UIElement el, Kind parent)
    {
        if (el.Opacity < 1) s.Append("opacity:").Append(N(el.Opacity)).Append(';');
        if (el.Visibility == Visibility.Hidden) s.Append("visibility:hidden;");
        if (!el.IsHitTestVisible) s.Append("pointer-events:none;");
        if (el.ClipToBounds) s.Append("overflow:hidden;");
        if (el.RenderTransform is { } rt && !rt.Value.IsIdentity)
        {
            var m = rt.Value;
            s.Append("transform:matrix(").Append(N(m.M11)).Append(',').Append(N(m.M12)).Append(',').Append(N(m.M21)).Append(',')
                .Append(N(m.M22)).Append(',').Append(N(m.OffsetX)).Append(',').Append(N(m.OffsetY)).Append(");transform-origin:")
                .Append(N(el.RenderTransformOrigin.X * 100)).Append("% ").Append(N(el.RenderTransformOrigin.Y * 100)).Append("%;");
        }
        if (el is not FrameworkElement f) return;
        if (!double.IsNaN(f.Width)) s.Append("width:").Append(Px(f.Width)).Append(";flex-shrink:0;");
        if (!double.IsNaN(f.Height)) s.Append("height:").Append(Px(f.Height)).Append(';');
        if (f.MinWidth > 0) s.Append("min-width:").Append(Px(f.MinWidth)).Append(';');
        if (f.MinHeight > 0) s.Append("min-height:").Append(Px(f.MinHeight)).Append(';');
        if (double.IsFinite(f.MaxWidth)) s.Append("max-width:").Append(Px(f.MaxWidth)).Append(';');
        if (double.IsFinite(f.MaxHeight)) s.Append("max-height:").Append(Px(f.MaxHeight)).Append(';');
        if (!f.Margin.IsZero) s.Append("margin:").Append(Th(f.Margin)).Append(';');
        if (f.Cursor != null) s.Append("cursor:").Append(f.Cursor.Css).Append(';');
        if (f.ToolTip is string) { } // tooltips: title attribute is set by the caller where it matters
        switch (parent)
        {
            case Kind.Column or Kind.Block:
                s.Append(f.HorizontalAlignment switch
                {
                    HorizontalAlignment.Left => "align-self:flex-start;",
                    HorizontalAlignment.Center => "align-self:center;",
                    HorizontalAlignment.Right => "align-self:flex-end;",
                    _ => double.IsNaN(f.Width) ? "align-self:stretch;" : "align-self:center;",
                });
                break;
            case Kind.Row or Kind.Wrap or Kind.DockH:
                s.Append(f.VerticalAlignment switch
                {
                    VerticalAlignment.Top => "align-self:flex-start;",
                    VerticalAlignment.Center => "align-self:center;",
                    VerticalAlignment.Bottom => "align-self:flex-end;",
                    _ => double.IsNaN(f.Height) ? "align-self:stretch;" : "align-self:center;",
                });
                break;
            case Kind.Grid or Kind.UniformGrid:
                if (parent == Kind.Grid)
                    s.Append("grid-row:").Append(Grid.GetRow(el) + 1).Append(" / span ").Append(Math.Max(1, Grid.GetRowSpan(el)))
                    .Append(";grid-column:").Append(Grid.GetColumn(el) + 1).Append(" / span ").Append(Math.Max(1, Grid.GetColumnSpan(el))).Append(';');
                s.Append("justify-self:").Append(f.HorizontalAlignment switch
                {
                    HorizontalAlignment.Left => "start", HorizontalAlignment.Center => "center", HorizontalAlignment.Right => "end",
                    _ => double.IsNaN(f.Width) ? "stretch" : "center",
                }).Append(';');
                s.Append("align-self:").Append(f.VerticalAlignment switch
                {
                    VerticalAlignment.Top => "start", VerticalAlignment.Center => "center", VerticalAlignment.Bottom => "end",
                    _ => double.IsNaN(f.Height) ? "stretch" : "center",
                }).Append(';');
                break;
            case Kind.Canvas:
                double l = Canvas.GetLeft(el), t = Canvas.GetTop(el), r = Canvas.GetRight(el), bt = Canvas.GetBottom(el);
                s.Append("position:absolute;");
                if (!double.IsNaN(l)) s.Append("left:").Append(Px(l)).Append(';'); else if (!double.IsNaN(r)) s.Append("right:").Append(Px(r)).Append(';'); else s.Append("left:0;");
                if (!double.IsNaN(t)) s.Append("top:").Append(Px(t)).Append(';'); else if (!double.IsNaN(bt)) s.Append("bottom:").Append(Px(bt)).Append(';'); else s.Append("top:0;");
                if (el is Shape && double.IsNaN(f.Width)) s.Append("width:100%;height:100%;");
                break;
        }
    }

    void PanelEl(RenderTreeBuilder b, Panel p, StringBuilder s, HashSet<UIElement> seen)
    {
        if (p.Background != null) s.Append("background:").Append(Css(p.Background)).Append(';');
        Kind kind;
        string cls;
        var children = p.Children.ToList();
        switch (p)
        {
            case StackPanel sp when sp.Orientation == Orientation.Horizontal: kind = Kind.Row; cls = "wpf-row"; break;
            case StackPanel: kind = Kind.Column; cls = "wpf-col"; break;
            case WrapPanel: kind = Kind.Wrap; cls = "wpf-wrap"; break;
            case UniformGrid ug:
                // children fill the cells in order (CSS auto-placement)
                kind = Kind.UniformGrid; cls = "wpf-grid";
                int cols = ug.Columns > 0 ? ug.Columns : Math.Max(1, (int)Math.Ceiling(Math.Sqrt(children.Count)));
                s.Append("grid-template-columns:repeat(").Append(cols).Append(",minmax(0,1fr));");
                break;
            case Grid g:
                kind = Kind.Grid; cls = "wpf-grid";
                s.Append("grid-template-columns:").Append(g.ColumnDefinitions.Count == 0 ? "minmax(0,1fr)" : string.Join(" ", g.ColumnDefinitions.Select(c => Track(c.Width, c.MinWidth)))).Append(';');
                s.Append("grid-template-rows:").Append(g.RowDefinitions.Count == 0 ? "auto" : string.Join(" ", g.RowDefinitions.Select(r => Track(r.Height, r.MinHeight, true)))).Append(';');
                break;
            case Canvas: kind = Kind.Canvas; cls = "wpf-canvas-panel"; break;
            case DockPanel:
                bool vertical = children.Any(c => DockPanel.GetDock(c) is Dock.Top or Dock.Bottom);
                kind = vertical ? Kind.DockV : Kind.DockH; cls = vertical ? "wpf-col" : "wpf-row";
                break;
            default: kind = Kind.Column; cls = "wpf-col"; break;
        }
        b.OpenElement(0, "div");
        b.AddAttribute(1, "class", cls);
        b.AddAttribute(2, "style", s.ToString());
        for (int i = 0; i < children.Count; i++)
        {
            var c = children[i];
            string extra = "";
            if (p is DockPanel dp)
            {
                bool last = i == children.Count - 1 && dp.LastChildFill;
                var dock = DockPanel.GetDock(c);
                if (last) extra = "flex:1 1 0;min-width:0;order:1;";
                else if (dock is Dock.Right or Dock.Bottom) extra = $"order:{2 + children.Count - i};";
                else extra = "order:0;";
            }
            Element(b, c, kind is Kind.DockV ? Kind.Column : kind is Kind.DockH ? Kind.Row : kind, seen, extra);
        }
        b.CloseElement();
    }

    static string Track(GridLength g, double min, bool row = false) => g.GridUnitType switch
    {
        GridUnitType.Auto => min > 0 ? $"minmax({Px(min)},auto)" : "auto",
        GridUnitType.Pixel => Px(g.Value),
        _ => row ? "auto" : $"minmax({(min > 0 ? Px(min) : "0")},{N(g.Value)}fr)",
    };

    void ViewboxEl(RenderTreeBuilder b, Viewbox v, StringBuilder s, HashSet<UIElement> seen)
    {
        if (v.Child is FrameworkElement c && !double.IsNaN(c.Width) && !double.IsNaN(c.Height))
        {
            // scale a fixed-size child to the available width, keeping its proportions
            _fixed[c.Uid] = (c.Width, c.Height);
            s.Append("position:relative;width:100%;aspect-ratio:").Append(N(c.Width)).Append('/').Append(N(c.Height)).Append(';');
            if (double.IsFinite(v.MaxHeight)) s.Append("max-width:").Append(Px(v.MaxHeight * c.Width / c.Height)).Append(";max-height:none;margin-inline:auto;");
            b.OpenElement(0, "div");
            b.AddAttribute(1, "style", s.ToString());
            Element(b, c, Kind.Block, seen, "position:absolute;inset:0;width:100%;height:100%;");
            b.CloseElement();
            return;
        }
        Box(b, "div", "wpf-col", s, v.Child, seen);
    }

    void CanvasBox(RenderTreeBuilder b, UIElement el, StringBuilder s, Kind parent)
    {
        bool mouse = HandlesMouse(el);
        var fe = el as FrameworkElement;
        if (_fixed.TryGetValue(el.Uid, out var fx)) fe?.SetActualSize(fx.W, fx.H);
        // a box with no size of its own fills what the parent gives it
        if (fe != null && double.IsNaN(fe.Height) && parent is not (Kind.Grid or Kind.UniformGrid) && !s.ToString().Contains("height:")) s.Append("height:100%;");
        s.Append("position:").Append(parent == Kind.Canvas || s.ToString().Contains("position:absolute") ? "absolute" : "relative").Append(';');
        if (mouse) s.Append("touch-action:none;");
        b.OpenElement(0, "div");
        b.SetKey(el.Uid);
        b.AddAttribute(1, "class", "wpf-canvas");
        b.AddAttribute(2, "style", s.ToString());
        b.AddAttribute(3, "data-uid", el.Uid.ToString(Inv));
        if (fe?.ToolTip is string tip) b.AddAttribute(4, "title", tip);
        if (mouse)
        {
            b.AddAttribute(5, "tabindex", el.Focusable ? "0" : null);
            b.AddAttribute(6, "onpointerdown", EventCallback.Factory.Create<PointerEventArgs>(this, e => { Keyboard.Focus(el); el.RaiseMouseDown(At(el, e), (int)e.Button); }));
            b.AddAttribute(7, "onpointerup", EventCallback.Factory.Create<PointerEventArgs>(this, e => el.RaiseMouseUp(At(el, e), (int)e.Button)));
            b.AddAttribute(8, "onpointermove", EventCallback.Factory.Create<PointerEventArgs>(this, e => el.RaiseMouseMove(At(el, e))));
            b.AddAttribute(9, "onpointerenter", EventCallback.Factory.Create<PointerEventArgs>(this, e => el.RaiseMouseEnter(At(el, e))));
            b.AddAttribute(10, "onpointerleave", EventCallback.Factory.Create<PointerEventArgs>(this, e => el.RaiseMouseLeave(At(el, e))));
            b.AddAttribute(11, "onwheel", EventCallback.Factory.Create<WheelEventArgs>(this, e => el.RaiseWheel(At(el, e), e.DeltaY < 0 ? 120 : -120)));
            b.AddAttribute(12, "onkeydown", EventCallback.Factory.Create<KeyboardEventArgs>(this, e => el.RaiseKeyDown(KeyOf(e.Key))));
            b.AddAttribute(13, "onfocus", EventCallback.Factory.Create<FocusEventArgs>(this, _ => el.RaiseFocus(true)));
            b.AddAttribute(14, "onblur", EventCallback.Factory.Create<FocusEventArgs>(this, _ => el.RaiseFocus(false)));
        }
        b.OpenElement(15, "canvas");
        b.CloseElement();
        b.CloseElement();
    }

    static readonly Dictionary<Type, bool> MouseCache = new();
    static bool HandlesMouse(UIElement el)
    {
        var t = el.GetType();
        if (MouseCache.TryGetValue(t, out bool m)) return m;
        var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        m = new[] { "OnMouseLeftButtonDown", "OnMouseMove", "OnMouseWheel", "OnKeyDown" }
            .Any(n => t.GetMethod(n, flags)?.DeclaringType is { } d && d != typeof(UIElement));
        return MouseCache[t] = m;
    }

    /// <summary>Pointer position in the element's own (logical) coordinates.</summary>
    Point At(UIElement el, MouseEventArgs e)
    {
        double kx = 1, ky = 1;
        if (_fixed.TryGetValue(el.Uid, out var fx) && _css.TryGetValue(el.Uid, out var css) && css.W > 0 && css.H > 0)
        {
            kx = fx.W / css.W; ky = fx.H / css.H;
        }
        return new Point(e.OffsetX * kx, e.OffsetY * ky);
    }

    static Key KeyOf(string k) => k switch
    {
        "ArrowLeft" => Key.Left, "ArrowRight" => Key.Right, "ArrowUp" => Key.Up, "ArrowDown" => Key.Down,
        "Home" => Key.Home, "End" => Key.End, "PageUp" => Key.PageUp, "PageDown" => Key.PageDown, "Enter" => Key.Enter,
        "Escape" => Key.Escape, " " => Key.Space, "Tab" => Key.Tab, "Backspace" => Key.Back, "Delete" => Key.Delete,
        "+" => Key.OemPlus, "-" => Key.OemMinus,
        _ => Key.None,
    };

    // ---- controls

    static void ControlText(StringBuilder s, Control c)
    {
        if (c.Foreground != null) s.Append("color:").Append(Css(c.Foreground)).Append(';');
        if (!double.IsNaN(c.FontSize)) s.Append("font-size:").Append(Px(c.FontSize)).Append(';');
        if (c.HasFontWeight) s.Append("font-weight:").Append(c.FontWeight.Weight).Append(';');
        if (c.FontFamily != null) s.Append("font-family:").Append(FamilyCss(c.FontFamily)).Append(';');
    }

    void ButtonEl(RenderTreeBuilder b, ButtonBase btn, StringBuilder s, HashSet<UIElement> seen)
    {
        if (btn.Background != null) s.Append("background:").Append(Css(btn.Background)).Append(';');
        if (!btn.Padding.IsZero) s.Append("padding:").Append(Th(btn.Padding)).Append(';');
        ControlText(s, btn);
        b.OpenElement(0, "button");
        b.AddAttribute(1, "class", "wpf-btn");
        b.AddAttribute(2, "style", s.ToString());
        b.AddAttribute(3, "disabled", !btn.IsEnabled);
        b.AddAttribute(4, "onclick", EventCallback.Factory.Create<MouseEventArgs>(this, () => btn.RaiseClick()));
        b.AddAttribute(5, "onpointerdown", EventCallback.Factory.Create<PointerEventArgs>(this, e => btn.RaiseMouseDown(new Point(e.OffsetX, e.OffsetY), (int)e.Button)));
        b.AddAttribute(6, "onpointerup", EventCallback.Factory.Create<PointerEventArgs>(this, e => btn.RaiseMouseUp(new Point(e.OffsetX, e.OffsetY), (int)e.Button)));
        if (btn.ToolTip is string tip) b.AddAttribute(7, "title", tip);
        if (btn.Content is UIElement inner) Element(b, inner, Kind.Row, seen);
        else b.AddContent(8, btn.Content?.ToString());
        b.CloseElement();
    }

    void CheckEl(RenderTreeBuilder b, ToggleButton t, StringBuilder s, HashSet<UIElement> seen)
    {
        ControlText(s, t);
        b.OpenElement(0, "label");
        b.AddAttribute(1, "class", "wpf-check");
        b.AddAttribute(2, "style", s.ToString());
        b.OpenElement(3, "input");
        b.AddAttribute(4, "type", t is RadioButton ? "radio" : "checkbox");
        if (t is RadioButton r) b.AddAttribute(5, "name", "g" + (r.Parent?.Uid ?? 0) + r.GroupName);
        b.AddAttribute(6, "checked", t.IsChecked == true);
        b.AddAttribute(7, "disabled", !t.IsEnabled);
        b.AddAttribute(8, "onchange", EventCallback.Factory.Create<ChangeEventArgs>(this, () => t.RaiseClick()));
        b.CloseElement();
        if (t.Content is UIElement inner) Element(b, inner, Kind.Row, seen);
        else b.AddContent(9, t.Content?.ToString());
        b.CloseElement();
    }

    void SliderEl(RenderTreeBuilder b, Slider sl, StringBuilder s)
    {
        b.OpenElement(0, "input");
        b.AddAttribute(1, "type", "range");
        b.AddAttribute(2, "class", "wpf-slider");
        b.AddAttribute(3, "style", s.ToString());
        b.AddAttribute(4, "min", N(sl.Minimum));
        b.AddAttribute(5, "max", N(sl.Maximum));
        b.AddAttribute(6, "step", N(Math.Max(sl.Step, 1e-9), "0.#########"));
        b.AddAttribute(7, "value", N(sl.Value, "0.#########"));
        b.AddAttribute(8, "disabled", !sl.IsEnabled);
        b.AddAttribute(9, "oninput", EventCallback.Factory.Create<ChangeEventArgs>(this, e =>
        {
            if (double.TryParse(e.Value?.ToString(), NumberStyles.Float, Inv, out var v)) sl.Value = v;
        }));
        b.CloseElement();
    }

    void ComboEl(RenderTreeBuilder b, ComboBox c, StringBuilder s)
    {
        ControlText(s, c);
        b.OpenElement(0, "select");
        b.AddAttribute(1, "class", "wpf-select");
        b.AddAttribute(2, "style", s.ToString());
        b.AddAttribute(3, "disabled", !c.IsEnabled);
        b.AddAttribute(4, "onchange", EventCallback.Factory.Create<ChangeEventArgs>(this, e =>
        {
            if (int.TryParse(e.Value?.ToString(), out var i)) c.SelectedIndex = i;
        }));
        for (int i = 0; i < c.Items.Count; i++)
        {
            b.OpenElement(5, "option");
            b.AddAttribute(6, "value", i.ToString(Inv));
            b.AddAttribute(7, "selected", i == c.SelectedIndex);
            b.AddContent(8, ComboBox.ItemText(c.Items[i]));
            b.CloseElement();
        }
        b.CloseElement();
    }

    void TextBoxEl(RenderTreeBuilder b, TextBox t, StringBuilder s)
    {
        if (t.Background != null) s.Append("background:").Append(Css(t.Background)).Append(';');
        ControlText(s, t);
        b.OpenElement(0, t.AcceptsReturn ? "textarea" : "input");
        b.AddAttribute(1, "class", "wpf-input");
        b.AddAttribute(2, "style", s.ToString());
        b.AddAttribute(3, "value", t.Text);
        b.AddAttribute(4, "readonly", t.IsReadOnly);
        b.AddAttribute(5, "oninput", EventCallback.Factory.Create<ChangeEventArgs>(this, e => t.Text = e.Value?.ToString() ?? ""));
        b.CloseElement();
    }

    static void TextEl(RenderTreeBuilder b, TextBlock t, StringBuilder s)
    {
        if (t.Foreground != null) s.Append("color:").Append(Css(t.Foreground)).Append(';');
        if (t.Background != null) s.Append("background:").Append(Css(t.Background)).Append(';');
        if (!double.IsNaN(t.FontSize)) s.Append("font-size:").Append(Px(t.FontSize)).Append(';');
        if (t.HasFontWeight) s.Append("font-weight:").Append(t.FontWeight.Weight).Append(';');
        if (t.FontStyle.Italic) s.Append("font-style:italic;");
        if (t.FontFamily != null) s.Append("font-family:").Append(FamilyCss(t.FontFamily)).Append(';');
        if (!t.Padding.IsZero) s.Append("padding:").Append(Th(t.Padding)).Append(';');
        if (!double.IsNaN(t.LineHeight)) s.Append("line-height:").Append(Px(t.LineHeight)).Append(';');
        s.Append(t.TextWrapping == TextWrapping.NoWrap ? "white-space:pre;" : "white-space:pre-wrap;overflow-wrap:anywhere;");
        if (t.TextAlignment != TextAlignment.Left) s.Append("text-align:").Append(t.TextAlignment.ToString().ToLowerInvariant()).Append(';');
        b.OpenElement(0, "div");
        b.AddAttribute(1, "class", "wpf-text");
        b.AddAttribute(2, "style", s.ToString());
        if (t.Inlines.Count == 0) b.AddContent(3, t.Text);
        else
            foreach (var inline in t.Inlines)
            {
                var r = inline is Bold bo ? bo.Inner : inline;
                var st = new StringBuilder();
                if (inline.Foreground != null || r.Foreground != null) st.Append("color:").Append(Css((r.Foreground ?? inline.Foreground)!)).Append(';');
                if (inline.Background != null) st.Append("background:").Append(Css(inline.Background)).Append(';');
                var w = r.FontWeight ?? inline.FontWeight;
                if (w.HasValue) st.Append("font-weight:").Append(w.Value.Weight).Append(';');
                if (!double.IsNaN(r.FontSize)) st.Append("font-size:").Append(Px(r.FontSize)).Append(';');
                if (r.FontFamily != null) st.Append("font-family:").Append(FamilyCss(r.FontFamily)).Append(';');
                b.OpenElement(4, "span");
                b.AddAttribute(5, "style", st.ToString());
                b.AddContent(6, inline.PlainText);
                b.CloseElement();
            }
        b.CloseElement();
    }

    // ------------------------------------------------------------------ canvases

    protected override async Task OnAfterRenderAsync(bool first)
    {
        if (_disposed) return;
        var js = (IJSInProcessRuntime)JS;
        if (first)
        {
            _self = DotNetObjectReference.Create(this);
        }
        js.InvokeVoid("ecWpf.observe", _self);
        foreach (var el in _attached)
        {
            if (!el.DrawsItself || !el.NeedsDraw) continue;
            el.NeedsDraw = false;
            double w, h;
            if (_fixed.TryGetValue(el.Uid, out var fx)) (w, h) = fx;
            else if (el is FrameworkElement fe) (w, h) = (fe.ActualWidth, fe.ActualHeight);
            else continue;
            if (w <= 0 || h <= 0) continue;
            var list = new DrawList();
            try { el.Render(new DrawingContext(list)); }
            catch (Exception ex) { Console.Error.WriteLine("draw: " + ex); }
            foreach (var img in list.Images)
                if (_imagesSent.Add(img.Id)) js.InvokeVoid("ecWpf.image", img.Id, img.PixelWidth, img.PixelHeight, Convert.ToBase64String(img.Rgba));
            js.InvokeVoid("ecWpf.draw", el.Uid, w, h, list.Nums, list.Strs);
        }
        await Task.CompletedTask;
    }

    /// <summary>Called by wpf.js when a canvas box changes size on screen.</summary>
    [JSInvokable]
    public void Resized(int uid, double w, double h)
    {
        if (!_byUid.TryGetValue(uid, out var el)) return;
        _css[uid] = (w, h);
        el.NeedsDraw = true;
        if (!_fixed.ContainsKey(uid) && el is FrameworkElement fe) fe.SetActualSize(w, h);
        StateHasChanged();
    }

    public void Dispose()
    {
        _disposed = true;
        Live.Remove(this);
        foreach (var e in _attached)
        {
            e.IsAttached = false;
            if (e is FrameworkElement f) f.RaiseLoaded(false);
        }
        _self?.Dispose();
    }

    // ------------------------------------------------------------------ CSS helpers

    static string N(double v, string fmt = "0.###") => double.IsFinite(v) ? v.ToString(fmt, Inv) : "0";
    static string Px(double v) => N(v) + "px";
    static string Th(Thickness t) => $"{Px(t.Top)} {Px(t.Right)} {Px(t.Bottom)} {Px(t.Left)}";
    static string FamilyCss(FontFamily f) => f.Source.Contains("Mono", StringComparison.OrdinalIgnoreCase) || f.Source.Contains("Consolas", StringComparison.OrdinalIgnoreCase)
        ? "var(--mono)" : "inherit";

    /// <summary>CSS background/color for a brush (gradients approximated with CSS gradients).</summary>
    static string Css(Brush b)
    {
        switch (b)
        {
            case SolidColorBrush s: return s.Color.ToCss(s.Opacity);
            case LinearGradientBrush l:
                double ang = Math.Atan2(l.EndPoint.Y - l.StartPoint.Y, l.EndPoint.X - l.StartPoint.X) * 180 / Math.PI + 90;
                return $"linear-gradient({N(ang)}deg,{string.Join(",", l.GradientStops.Select(g => g.Color.ToCss(l.Opacity) + " " + N(g.Offset * 100) + "%"))})";
            case RadialGradientBrush r:
                return $"radial-gradient({string.Join(",", r.GradientStops.Select(g => g.Color.ToCss(r.Opacity) + " " + N(g.Offset * 100) + "%"))})";
            default: return "transparent";
        }
    }
}
