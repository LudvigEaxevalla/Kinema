using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace Kinema.Studio;

/// <summary>Colours, fonts and small element helpers used by views that are built in code.</summary>
public static class Look
{
    public static IBrush Brush(string hex) => new SolidColorBrush(Avalonia.Media.Color.Parse(hex)).ToImmutable();

    public static readonly IBrush Text = Brush("#d4d6dd"), Bright = Brush("#f0f1f4"), Dim = Brush("#8b8f9a"), Accent = Brush("#58c4dd"), Line = Brush("#2b2d35"),
        Panel = Brush("#1b1c22"), Popup = Brush("#22242c"), PopupLine = Brush("#3a3d48"), Field = Brush("#14151a"), Error = Brush("#f2645a"), Warn = Brush("#e0b94f"), Ok = Brush("#83c167"), Playing = Brush("#f7d96f");

    /// <summary>The fixed-width font that ships with Kinema.</summary>
    public static readonly FontFamily Code = new("avares://Kinema/Fonts#Cascadia Mono");
    public static readonly FontFamily Ui = new("fonts:Inter#Inter, $Default");

    public static Button ToolButton(string icon, string tip, Action click, double size = 16)
    {
        var b = new Button { Content = Icons.Make(icon, size), Padding = new Thickness(8, 5) };
        b.Classes.Add("tool");
        ToolTip.SetTip(b, tip);
        b.Click += (_, _) => click();
        return b;
    }

    /// <summary>The panel look used by menus and pop-ups.</summary>
    public static Border PopupFrame(Control content, double padding = 8) => new()
    {
        Background = Popup, BorderBrush = PopupLine, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(7), Padding = new Thickness(padding), Child = content,
        BoxShadow = BoxShadows.Parse("0 6 20 0 #80000000"),
    };
}
