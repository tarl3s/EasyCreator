using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace EasyCreator;

/// <summary>The browser's copy of the desktop UI/Ui.cs: same palette and helpers, minus the WPF button template
/// (buttons get their look from the site's CSS).</summary>
public static class Ui
{
    public static readonly Brush Bg0 = Make("#141418"), Bg1 = Make("#1C1C22"), Bg2 = Make("#24242B"), Bg3 = Make("#2E2E37"),
        Border = Make("#35353F"), Text = Make("#E6E6EA"), TextDim = Make("#A0A0AA"),
        Accent = Make("#18B98A"), AccentHover = Make("#1ED29B"),
        Prog = Accent, Robo = Accent, Good = Accent, Bad = Make("#FF5C6C"),
        Code = Make("#0F0F13"), OnAccent = Make("#062018");

    public static readonly FontFamily Mono = new("Cascadia Mono, Consolas");

    public static SolidColorBrush Make(string hex) => new((Color)ColorConverter.ConvertFromString(hex));

    public static Brush AreaBrush(string area) => area == "robotics" ? Robo : Prog;

    public static TextBlock Label(string text, double size = 14, Brush? fg = null, bool bold = false) => new()
    {
        Text = text, FontSize = size, Foreground = fg ?? Text, TextWrapping = TextWrapping.Wrap,
        FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal,
    };

    public static Button Button(string text, Brush? bg = null, Brush? fg = null) => new()
    {
        Content = text, Padding = new Thickness(14, 7, 14, 7), Margin = new Thickness(0, 0, 8, 0),
        Background = bg ?? Bg3, Foreground = fg ?? (bg == null ? Text : OnAccent), BorderThickness = new Thickness(0),
        FontSize = 14, Cursor = System.Windows.Input.Cursors.Hand,
    };

    public static Border Card(UIElement child, Brush? bg = null, double pad = 16) => new()
    {
        Child = child, Background = bg ?? Bg1, CornerRadius = new CornerRadius(10), Padding = new Thickness(pad),
        BorderBrush = Border, BorderThickness = new Thickness(1),
    };

    public static TextBox CodeBox(bool readOnly = false) => new()
    {
        FontFamily = Mono, FontSize = 14, Background = Code, Foreground = Text, BorderBrush = Border, AcceptsReturn = true,
        IsReadOnly = readOnly, TextWrapping = readOnly ? TextWrapping.Wrap : TextWrapping.NoWrap, Padding = new Thickness(8),
    };
}
