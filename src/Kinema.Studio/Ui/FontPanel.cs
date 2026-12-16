using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;

namespace Kinema.Studio;

/// <summary>What the Font button opens: fonts for the animation on one tab, for the code editor on the other.</summary>
public sealed class FontPanel : UserControl
{
    /// <summary>What the animation tab can change right now.</summary>
    /// <param name="Text">The words of the text in question, or null if none is selected.</param>
    /// <param name="Hint">How to select one.</param>
    public sealed record Target(string? Text, string? TextFont, string? SceneFont, string Hint);

    readonly TabStrip tabs = new();
    readonly RadioButton one = new() { GroupName = "fonts", FontSize = 12.5 }, scene = new() { GroupName = "fonts", FontSize = 12.5, Content = "All text in the scene" };
    readonly TextBlock hint = new() { FontSize = 11.5, Foreground = Look.Dim, TextWrapping = TextWrapping.Wrap };
    readonly StackPanel targets = new() { Spacing = 2, Margin = new Thickness(0, 4, 0, 8) };
    readonly StackPanel sizeRow = new() { Orientation = Orientation.Horizontal, Spacing = 8, Margin = new Thickness(0, 6, 0, 8) };
    readonly FontList animation = new("Kinema's standard font"), code = new("Cascadia Mono, included with Kinema", monospace: true);
    readonly TextBlock sizeText = new() { VerticalAlignment = VerticalAlignment.Center, MinWidth = 44, TextAlignment = TextAlignment.Center };
    Target target = new(null, null, null, ""); List<string> recent = new(); string? codeFont; double size;

    /// <summary>A font for the selected text (true) or the whole scene (false).</summary>
    public event Action<string?, bool>? AnimationFont;
    public event Action<string?>? CodeFont;
    public event Action<double>? CodeSize;
    public event Action? Done;

    public FontPanel()
    {
        Width = 360; Height = 520;
        foreach (var t in new[] { "Animation text", "Code editor" }) tabs.Items.Add(new TabStripItem { Content = t, FontSize = 14, MinHeight = 34 });
        targets.Children.Add(one); targets.Children.Add(scene); targets.Children.Add(hint);
        Button Step(string t, double by)
        {
            var b = new Button { Content = t, MinWidth = 30, HorizontalContentAlignment = HorizontalAlignment.Center };
            b.Click += (_, _) => { size = Math.Clamp(size + by, 9, 32); sizeText.Text = $"{size:0}"; CodeSize?.Invoke(size); };
            return b;
        }
        sizeRow.Children.Add(new TextBlock { Text = "Size", VerticalAlignment = VerticalAlignment.Center });
        sizeRow.Children.Add(Step("−", -1)); sizeRow.Children.Add(sizeText); sizeRow.Children.Add(Step("+", 1));
        var root = new DockPanel();
        foreach (var c in new Control[] { tabs, targets, sizeRow }) { DockPanel.SetDock(c, Dock.Top); root.Children.Add(c); }
        root.Children.Add(new Panel { Children = { animation, code } });
        Content = root;

        tabs.SelectionChanged += (_, _) => ShowTab();
        one.Click += (_, _) => animation.Open(target.TextFont, recent);
        scene.Click += (_, _) => animation.Open(target.SceneFont, recent);
        animation.Picked += f =>
        {
            bool single = one.IsChecked == true;
            target = single ? target with { TextFont = f } : target with { SceneFont = f };
            AnimationFont?.Invoke(f, single);
        };
        animation.Done += () => Done?.Invoke();
        code.Picked += f => { codeFont = f; CodeFont?.Invoke(f); };
        code.Done += () => Done?.Invoke();
    }

    internal FontList AnimationList => animation;
    internal FontList CodeList => code;
    internal RadioButton OneChoice => one;
    internal RadioButton SceneChoice => scene;
    internal TabStrip Tabs => tabs;

    public void Open(Target t, List<string> recentFonts, string? editorFont, double editorSize)
    {
        target = t; recent = recentFonts; codeFont = string.IsNullOrEmpty(editorFont) ? null : editorFont; size = editorSize; sizeText.Text = $"{size:0}";
        one.IsEnabled = t.Text != null;
        one.Content = new TextBlock { Text = t.Text != null ? $"Only “{Short(t.Text)}”" : "Only one text", TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 300 };
        one.IsChecked = t.Text != null; scene.IsChecked = t.Text == null;
        hint.Text = t.Hint; hint.IsVisible = t.Text == null;
        tabs.SelectedIndex = 0; ShowTab();
    }
    static string Short(string s) { s = s.Replace("\n", " "); return s.Length > 34 ? s[..33] + "…" : s; }

    void ShowTab()
    {
        bool text = tabs.SelectedIndex != 1;
        animation.IsVisible = targets.IsVisible = text; code.IsVisible = sizeRow.IsVisible = !text;
        if (text) animation.Open(one.IsChecked == true ? target.TextFont : target.SceneFont, recent); else code.Open(codeFont, new());
    }
}
