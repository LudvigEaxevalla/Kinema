using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using SkiaSharp;

namespace Kinema.Studio;

using Vector = Avalonia.Vector;

/// <summary>A few words drawn in a font by the animation engine itself, so the sample matches what ends up in the video.</summary>
public sealed class FontSample : Control
{
    static readonly ConditionalWeakTable<string, WriteableBitmap> cache = new();
    static readonly Dictionary<string, string> keys = new();
    readonly string family, words; readonly double size;

    public FontSample(string family, string words, double size) { this.family = family; this.words = words; this.size = size; ClipToBounds = true; }

    public override void Render(DrawingContext dc)
    {
        double scale = TopLevel.GetTopLevel(this)?.RenderScaling ?? 1;
        int w = (int)Math.Ceiling(Bounds.Width * scale), h = (int)Math.Ceiling(Bounds.Height * scale);
        if (w < 1 || h < 1) return;
        var key = $"{family}|{words}|{size}|{w}x{h}";
        if (!keys.TryGetValue(key, out var stored)) keys[key] = stored = key;
        var bmp = cache.GetValue(stored, _ => Draw(w, h, scale));
        dc.DrawImage(bmp, new Rect(Bounds.Size));
    }

    WriteableBitmap Draw(int w, int h, double scale)
    {
        var bmp = new WriteableBitmap(new PixelSize(w, h), new Vector(96, 96), PixelFormat.Bgra8888, AlphaFormat.Premul);
        using var fb = bmp.Lock();
        using var surface = SKSurface.Create(new SKImageInfo(w, h, SKColorType.Bgra8888, SKAlphaType.Premul), fb.Address, fb.RowBytes);
        surface.Canvas.Clear(SKColors.Transparent);
        using var font = new SKFont(Fonts.Typeface(family), (float)(size * scale)) { Edging = SKFontEdging.Antialias, Subpixel = true };
        // symbol fonts have no letters: fall back to the name in the interface font
        if (words.All(c => c == ' ' || font.GetGlyph(c) == 0)) font.Typeface = Fonts.Typeface(Fonts.Standard);
        font.GetFontMetrics(out var m);
        // some fonts have enormous line heights; shrink those to fit
        if (m.Descent - m.Ascent > h) { font.Size *= h / (m.Descent - m.Ascent); font.GetFontMetrics(out m); }
        using var paint = new SKPaint { Color = new SKColor(0xe4, 0xe6, 0xeb), IsAntialias = true };
        surface.Canvas.DrawText(words, 0, (h - m.Ascent - m.Descent) / 2, SKTextAlign.Left, font, paint);
        return bmp;
    }
}

/// <summary>A searchable list of installed fonts with samples. Choosing one takes effect straight away, so arrow keys flip through fonts live.</summary>
public sealed class FontList : UserControl
{
    sealed record Row(string Name, string? Family, string? Note);

    readonly TextBox search = new() { PlaceholderText = "Search fonts…", MinHeight = 32, VerticalContentAlignment = VerticalAlignment.Center };
    readonly CheckBox fixedOnly = new() { Content = "Fixed width only", FontSize = 12 };
    readonly ListBox list = new() { Background = Brushes.Transparent };
    readonly string defaultNote; readonly bool monospace;
    static HashSet<string>? fixedFonts;
    List<string> recent = new();
    bool filling;

    /// <summary>Raised with the family name, or null for the default entry.</summary>
    public event Action<string?>? Picked;
    /// <summary>Raised on Enter or double-click: the choice is final.</summary>
    public event Action? Done;

    public FontList(string defaultNote, bool monospace = false)
    {
        this.defaultNote = defaultNote; this.monospace = monospace;
        fixedOnly.IsVisible = monospace; fixedOnly.IsChecked = monospace;
        var root = new DockPanel();
        DockPanel.SetDock(search, Dock.Top); DockPanel.SetDock(fixedOnly, Dock.Top);
        root.Children.Add(search); root.Children.Add(fixedOnly); root.Children.Add(list);
        list.Margin = new Thickness(0, 6, 0, 0);
        Content = root;
        list.ItemTemplate = new FuncDataTemplate<Row>((r, _) => r == null ? null : Draw(r));
        list.SelectionChanged += (_, _) => { if (!filling && list.SelectedItem is Row r) Picked?.Invoke(r.Family); };
        list.DoubleTapped += (_, _) => Done?.Invoke();
        list.KeyDown += (_, e) => { if (e.Key == Key.Enter) { Done?.Invoke(); e.Handled = true; } };
        search.TextChanged += (_, _) => Fill((list.SelectedItem as Row)?.Family);
        fixedOnly.IsCheckedChanged += (_, _) => Fill((list.SelectedItem as Row)?.Family);
        search.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter) { if (list.SelectedItem == null && list.ItemCount > 0) list.SelectedIndex = 0; Done?.Invoke(); e.Handled = true; }
            else if (e.Key is Key.Down or Key.Up && list.ItemCount > 0)
            {
                list.SelectedIndex = Math.Clamp(list.SelectedIndex + (e.Key == Key.Down ? 1 : -1), 0, list.ItemCount - 1);
                list.ScrollIntoView(list.SelectedIndex); e.Handled = true;
            }
        };
    }

    Control Draw(Row r)
    {
        var name = new TextBlock { Text = r.Name, FontSize = 12, Foreground = Look.Text };
        var head = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { name } };
        if (r.Note != null) head.Children.Add(new TextBlock { Text = r.Note, FontSize = 11.5, Foreground = Look.Dim });
        return new StackPanel { Margin = new Thickness(2, 3), Children = { head, new FontSample(r.Family ?? (monospace ? "Cascadia Mono" : Fonts.Standard), monospace ? "var r = Circle(1.5); // 0Ol1" : "The quick brown fox 123", 19) { Height = 28, HorizontalAlignment = HorizontalAlignment.Stretch } } };
    }

    /// <summary>Shows the list with the current font selected.</summary>
    public void Open(string? current, List<string> recentFonts)
    {
        recent = recentFonts.Where(f => Fonts.Families.Contains(f)).Take(5).ToList();
        search.Text = "";
        Fill(current);
        Avalonia.Threading.Dispatcher.UIThread.Post(() => { search.Focus(); if (list.SelectedIndex > 0) list.ScrollIntoView(list.SelectedIndex); }, Avalonia.Threading.DispatcherPriority.Loaded);
    }

    void Fill(string? selected)
    {
        IEnumerable<string> names = Fonts.Families;
        var q = search.Text?.Trim() ?? "";
        if (monospace && fixedOnly.IsChecked == true)
            names = names.Where(f => (fixedFonts ??= Fonts.Families.Where(x => Fonts.Typeface(x).IsFixedPitch).ToHashSet()).Contains(f));
        var rows = new List<Row>();
        if (q.Length == 0)
        {
            rows.Add(new Row("Default", null, defaultNote));
            rows.AddRange(recent.Select(f => new Row(f, f, "used lately")));
            rows.AddRange(names.Where(f => !recent.Contains(f)).Select(f => new Row(f, f, null)));
        }
        else rows.AddRange(names.Where(f => f.Contains(q, StringComparison.OrdinalIgnoreCase)).OrderBy(f => f.StartsWith(q, StringComparison.OrdinalIgnoreCase) ? 0 : 1).Select(f => new Row(f, f, null)));
        filling = true;
        list.ItemsSource = rows;
        list.SelectedIndex = selected == null ? (q.Length == 0 ? 0 : -1) : rows.FindIndex(r => string.Equals(r.Family, selected, StringComparison.OrdinalIgnoreCase));
        filling = false;
    }
}
