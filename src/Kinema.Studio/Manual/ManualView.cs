using System.Reflection;
using System.Text.RegularExpressions;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using AvaloniaEdit;
using AvaloniaEdit.Highlighting;
using Kinema.Scripting;

namespace Kinema.Studio.Manual;

using Vector = Avalonia.Vector;

/// <summary>A paragraph that can contain links. Clicking a link raises the action it was added with.</summary>
public sealed class RichText : TextBlock
{
    readonly List<(int start, int end, Run run, Action click)> links = new();
    int length; Run? hot;

    public RichText() { TextWrapping = TextWrapping.Wrap; LineHeight = 20; }

    public RichText Put(string text, IBrush? brush = null, double? size = null, bool bold = false, bool italic = false, bool code = false, IBrush? background = null)
    {
        Add(text, brush, size, bold, italic, code, background); return this;
    }
    Run Add(string text, IBrush? brush, double? size, bool bold, bool italic, bool code, IBrush? background)
    {
        var r = new Run(text);
        if (brush != null) r.Foreground = brush;
        if (size != null) r.FontSize = size.Value;
        if (bold) r.FontWeight = FontWeight.SemiBold;
        if (italic) r.FontStyle = FontStyle.Italic;
        if (code) r.FontFamily = Look.Code;
        if (background != null) r.Background = background;
        Inlines!.Add(r); length += text.Length;
        return r;
    }
    public RichText Link(string text, Action click, double? size = null)
    {
        int at = length; var r = Add(text, Look.Accent, size, false, false, false, null);
        links.Add((at, length, r, click));
        return this;
    }
    public RichText NewLine() { Inlines!.Add(new LineBreak()); length += Environment.NewLine.Length; return this; }

    Action? Hit(Point p, out Run? run)
    {
        run = null;
        if (links.Count == 0) return null;
        var hit = TextLayout.HitTestPoint(p - new Point(Padding.Left, Padding.Top));
        if (!hit.IsInside) return null;
        foreach (var l in links) if (hit.TextPosition >= l.start && hit.TextPosition < l.end) { run = l.run; return l.click; }
        return null;
    }
    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        Hit(e.GetPosition(this), out var r);
        if (r == hot) return;
        if (hot != null) hot.TextDecorations = null;
        if (r != null) r.TextDecorations = Avalonia.Media.TextDecorations.Underline;
        hot = r; Cursor = r != null ? new Cursor(StandardCursorType.Hand) : null;
    }
    protected override void OnPointerExited(PointerEventArgs e) { base.OnPointerExited(e); if (hot != null) { hot.TextDecorations = null; hot = null; } }
    protected override void OnPointerPressed(PointerPressedEventArgs e) { base.OnPointerPressed(e); if (Hit(e.GetPosition(this), out _) is { } click) { e.Handled = true; click(); } }
}

/// <summary>The built-in manual: hand-written guide pages plus an API reference generated from the engine's documentation.</summary>
public sealed class ManualView : UserControl
{
    public sealed record Topic(string Id, string Title, string Markdown);
    readonly List<Topic> topics = new();
    IReadOnlyList<ApiType>? api;
    readonly ScrollViewer viewer = new() { HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
    readonly TextBox search = new() { PlaceholderText = "Search the manual…", Margin = new Thickness(4, 0, 0, 0), VerticalContentAlignment = VerticalAlignment.Center, MinHeight = 32 };
    readonly TextBlock title = new() { FontWeight = FontWeight.SemiBold, Margin = new Thickness(14, 2, 8, 4), Foreground = Look.Dim, TextTrimming = TextTrimming.CharacterEllipsis };
    readonly Stack<string> history = new();
    string current = "home";
    readonly IHighlightingDefinition highlighting;

    /// <summary>Raised when a code sample's "Open" button is pressed.</summary>
    public event Action<string>? OpenCode;
    /// <summary>Raised when a code sample's "Insert" button is pressed.</summary>
    public event Action<string>? InsertCode;

    static readonly IBrush InlineCodeBg = Look.Brush("#2a2c35"), InlineCode = Look.Brush("#e6c68a"), TipBg = Look.Brush("#1f2a2f"), HeadBg = Look.Brush("#24262e"), Found = Look.Brush("#30f7d96f");

    public ManualView(IHighlightingDefinition highlighting)
    {
        this.highlighting = highlighting;
        LoadTopics();
        search.TextChanged += (_, _) => { var q = search.Text?.Trim() ?? ""; if (q.Length >= 2) Show("search:" + q); else if (current.StartsWith("search:")) Show("home"); };
        search.KeyDown += (_, e) => { if (e.Key == Key.Escape) search.Text = ""; };

        var bar = new DockPanel { Margin = new Thickness(6, 6, 6, 4), LastChildFill = true };
        foreach (var b in new[] { Look.ToolButton(Icons.ArrowLeft, "Back", () => { if (history.Count > 0) Show(history.Pop()); }), Look.ToolButton(Icons.HomeOutline, "Contents", () => Navigate("home")), Look.ToolButton(Icons.FileTreeOutline, "API reference", () => Navigate("api")) })
        { DockPanel.SetDock(b, Dock.Left); bar.Children.Add(b); }
        bar.Children.Add(search);
        var root = new DockPanel();
        DockPanel.SetDock(bar, Dock.Top); DockPanel.SetDock(title, Dock.Top);
        root.Children.Add(bar); root.Children.Add(title); root.Children.Add(viewer);
        Content = root;
        Show("home");
    }

    void LoadTopics()
    {
        var asm = Assembly.GetExecutingAssembly();
        foreach (var name in asm.GetManifestResourceNames().Where(n => n.StartsWith("Manual.") && n.EndsWith(".md")).OrderBy(n => n, StringComparer.Ordinal))
        {
            using var s = asm.GetManifestResourceStream(name)!;
            var md = new StreamReader(s).ReadToEnd().Replace("\r", "");
            var id = Regex.Replace(name["Manual.".Length..^3], @"^\d+-", "");
            var t = md.Split('\n').FirstOrDefault(l => l.StartsWith("# "))?[2..].Trim() ?? id;
            topics.Add(new Topic(id, t, md));
        }
    }

    IReadOnlyList<ApiType> Api => api ??= ApiReference.Build();
    public IReadOnlyList<Topic> Topics => topics;

    public void Navigate(string target) { if (target != current) history.Push(current); Show(target); }

    /// <summary>Opens the reference entry for a type (and optionally a member) — used by F1.</summary>
    public bool ShowSymbol(string typeName, string? member)
    {
        if (Api.All(x => x.Name != typeName)) return false;
        Navigate("type:" + typeName + (member != null ? "#" + member : ""));
        return true;
    }

    /// <summary>Searches for a word (F1 fallback).</summary>
    public void SearchFor(string word) => search.Text = word;

    void Show(string target)
    {
        var page = new StackPanel { Margin = new Thickness(16, 4, 18, 24) };
        Control? scrollTo = null;
        current = target;
        try
        {
            if (target == "home") { title.Text = "Manual"; BuildHome(page); }
            else if (target == "api") { title.Text = "API reference"; BuildApiIndex(page); }
            else if (target.StartsWith("type:")) { var parts = target[5..].Split('#'); title.Text = "API reference › " + parts[0]; scrollTo = BuildType(page, parts[0], parts.Length > 1 ? parts[1] : null); }
            else if (target.StartsWith("search:")) { title.Text = "Search"; BuildSearch(page, target[7..]); }
            else if (topics.FirstOrDefault(t => t.Id == target) is { } topic) { title.Text = topic.Title; RenderMarkdown(page, topic.Markdown); AddNextLink(page, topic); }
            else { title.Text = "Not found"; page.Children.Add(P("That page does not exist.")); }
        }
        catch (Exception ex)
        {
            App.Log(ex);
            page.Children.Clear(); page.Children.Add(H("Could not show this page", 2)); page.Children.Add(P(ex.Message));
        }
        viewer.Content = page;
        viewer.Offset = default;
        if (scrollTo != null) Dispatcher.UIThread.Post(() => { if (scrollTo.TranslatePoint(default, page) is { } p) viewer.Offset = new Vector(0, Math.Max(0, p.Y - 40)); }, DispatcherPriority.Background);
    }

    // ---------------- pages ----------------

    void BuildHome(StackPanel page)
    {
        page.Children.Add(H("Kinema manual", 1));
        page.Children.Add(P("Describe a scene in C# or with the visual editor; the preview updates as you work. Start with Getting started, or open something from the Examples menu."));
        foreach (var t in topics)
        {
            var r = new RichText { Margin = new Thickness(0, 4) }.Link(t.Title, () => Navigate(t.Id), 14.5);
            if (FirstProse(t.Markdown) is { } prose) r.NewLine().Put(Shorten(StripInline(prose), 110), Look.Dim, 12.5);
            page.Children.Add(r);
        }
        page.Children.Add(H("Reference", 2));
        page.Children.Add(new RichText().Link("API reference", () => Navigate("api"), 14.5).Put(" — every object, animation and function, generated from the engine itself.", Look.Dim));
        page.Children.Add(Tip("Tip: put the caret on any name in your code and press F1 to jump to its documentation."));
    }

    void BuildApiIndex(StackPanel page)
    {
        page.Children.Add(H("API reference", 1));
        page.Children.Add(P("Everything a script can use. Click a name for details."));
        foreach (var cat in ApiReference.Categories)
        {
            var types = Api.Where(t => t.Category == cat).ToList();
            if (types.Count == 0) continue;
            page.Children.Add(H(cat, 2));
            var para = new RichText { LineHeight = 24 };
            foreach (var t in types) para.Link(t.Name, () => Navigate("type:" + t.Name)).Put("   ");
            page.Children.Add(para);
            if (cat == "Script functions") page.Children.Add(P("Play, Wait, Add, Create, Write, FadeIn, Transform… plus directions (Up, Left…), colours and constants."));
        }
    }

    Control? BuildType(StackPanel page, string name, string? member)
    {
        var t = Api.FirstOrDefault(x => x.Name == name);
        if (t == null) { page.Children.Add(P("Unknown type " + name)); return null; }
        page.Children.Add(H(t.Name, 1));
        var meta = new RichText { Foreground = Look.Dim, Margin = new Thickness(0, 0, 0, 6) }.Put(t.Kind);
        if (t.BaseType is { } b) { meta.Put(" · extends "); if (Api.Any(x => x.Name == b)) meta.Link(b, () => Navigate("type:" + b)); else meta.Put(b); }
        page.Children.Add(meta.Put(" · " + t.Category));
        if (t.Summary != null) page.Children.Add(Inline(t.Summary));
        Control? target = null; string? lastKind = null;
        foreach (var m in t.Members)
        {
            if (m.Kind != lastKind) { page.Children.Add(H(m.Kind switch { "Constructor" => "Create one", "Method" => "Methods", "Property" => "Properties", "Field" or "Constant" => "Values", _ => "Other" }, 3)); lastKind = m.Kind; }
            var sig = new SelectableTextBlock { Text = m.Signature, FontFamily = Look.Code, FontSize = 12.5, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 0), Foreground = m.Kind switch { "Constructor" => Look.Brush("#4ec9b0"), "Method" => Look.Brush("#dcdcaa"), _ => Look.Brush("#9cdcfe") } };
            page.Children.Add(sig);
            if (member != null && m.Name == member && target == null) { target = sig; sig.Background = Found; }
            if (m.Summary != null) { var s = Inline(m.Summary); s.Margin = new Thickness(14, 2, 0, 0); page.Children.Add(s); }
        }
        if (t.Category == "Objects") page.Children.Add(Tip("Every object also has the chainable methods listed under MobjectExtensions (Shift, MoveTo, SetColor, NextTo…) and the .Animate property."));
        return target;
    }

    void BuildSearch(StackPanel page, string q)
    {
        page.Children.Add(H($"Results for “{q}”", 2));
        int count = 0;
        foreach (var t in topics)
        {
            var plain = Regex.Replace(t.Markdown, "```.*", "");
            var idx = plain.IndexOf(q, StringComparison.OrdinalIgnoreCase);
            if (idx < 0 && !t.Title.Contains(q, StringComparison.OrdinalIgnoreCase)) continue;
            var p = new RichText { Margin = new Thickness(0, 4) }.Link(t.Title, () => Navigate(t.Id));
            if (idx >= 0)
            {
                var a = Math.Max(0, idx - 50); var snippet = plain.Substring(a, Math.Min(140, plain.Length - a)).Replace('\n', ' ');
                p.NewLine().Put((a > 0 ? "…" : "") + StripInline(snippet) + "…", Look.Dim, 12);
            }
            page.Children.Add(p); count++;
        }
        foreach (var t in Api)
        {
            var members = t.Members.Where(m => m.Name.Contains(q, StringComparison.OrdinalIgnoreCase)).Take(6).ToList();
            if (!t.Name.Contains(q, StringComparison.OrdinalIgnoreCase) && members.Count == 0) continue;
            var p = new RichText { Margin = new Thickness(0, 4) }.Link(t.Name, () => Navigate("type:" + t.Name)).Put("  " + t.Category, Look.Dim, 11.5);
            foreach (var m in members) p.NewLine().Put("   ").Link(Shorten(m.Signature, 70), () => Navigate($"type:{t.Name}#{m.Name}"), 12);
            page.Children.Add(p);
            if (++count > 60) break;
        }
        if (count == 0) page.Children.Add(P("Nothing found."));
    }

    void AddNextLink(StackPanel page, Topic t)
    {
        var i = topics.IndexOf(t);
        if (i < 0 || i + 1 >= topics.Count) return;
        var next = topics[i + 1];
        page.Children.Add(new Border { BorderBrush = Look.Line, BorderThickness = new Thickness(0, 1, 0, 0), Padding = new Thickness(0, 10, 0, 0), Margin = new Thickness(0, 20, 0, 0), Child = new RichText().Put("Next: ", Look.Dim).Link(next.Title, () => Navigate(next.Id)) });
    }

    // ---------------- markdown ----------------

    void RenderMarkdown(StackPanel page, string md)
    {
        var lines = md.Split('\n');
        const string bullet = @"^\s*([-*]|\d+\.) ";
        for (int i = 0; i < lines.Length; i++)
        {
            var line = lines[i];
            if (line.StartsWith("```"))
            {
                var code = new List<string>();
                for (i++; i < lines.Length && !lines[i].StartsWith("```"); i++) code.Add(lines[i]);
                page.Children.Add(CodeBlock(string.Join("\n", code), line.Contains("norun")));
            }
            else if (line.StartsWith("#")) { int level = line.TakeWhile(c => c == '#').Count(); page.Children.Add(H(line[level..].Trim(), level)); }
            else if (line.StartsWith("> "))
            {
                var sb = new List<string>(); for (; i < lines.Length && lines[i].StartsWith('>'); i++) sb.Add(lines[i].TrimStart('>').Trim());
                i--; page.Children.Add(Tip(string.Join(" ", sb)));
            }
            else if (line.StartsWith("| "))
            {
                var rows = new List<string[]>();
                for (; i < lines.Length && lines[i].StartsWith('|'); i++)
                    if (!Regex.IsMatch(lines[i], @"^\|[\s\-:|]+\|$")) rows.Add(lines[i].Trim().Trim('|').Split('|').Select(c => c.Trim()).ToArray());
                i--; page.Children.Add(Table(rows));
            }
            else if (Regex.IsMatch(line, bullet))
            {
                for (; i < lines.Length && Regex.Match(lines[i], bullet) is { Success: true } m; i++)
                {
                    var text = Inline(lines[i][m.Length..]); text.Margin = default;
                    var mark = new TextBlock { Text = m.Groups[1].Value is "-" or "*" ? "•" : m.Groups[1].Value, Foreground = Look.Dim, Width = 20, LineHeight = 20 };
                    DockPanel.SetDock(mark, Dock.Left);
                    page.Children.Add(new DockPanel { Margin = new Thickness(4, 2, 0, 2), Children = { mark, text } });
                }
                i--;
            }
            else if (line.Trim().Length > 0)
            {
                var para = new List<string> { line };
                while (i + 1 < lines.Length && lines[i + 1].Trim().Length > 0 && !Regex.IsMatch(lines[i + 1], @"^(#|```|> |\| |\s*([-*]|\d+\.) )")) para.Add(lines[++i]);
                page.Children.Add(Inline(string.Join(" ", para)));
            }
        }
    }

    RichText Inline(string text)
    {
        var p = new RichText { Margin = new Thickness(0, 4, 0, 8) };
        foreach (Match m in Regex.Matches(text, @"`([^`]+)`|\*\*([^*]+)\*\*|\*([^*]+)\*|\[([^\]]+)\]\(([^)]+)\)|([^`*\[]+|[`*\[])"))
        {
            if (m.Groups[1].Success) p.Put(m.Groups[1].Value, InlineCode, 12.5, code: true, background: InlineCodeBg);
            else if (m.Groups[2].Success) p.Put(m.Groups[2].Value, bold: true);
            else if (m.Groups[3].Success) p.Put(m.Groups[3].Value, italic: true);
            else if (m.Groups[4].Success) { var target = m.Groups[5].Value; p.Link(m.Groups[4].Value, () => Navigate(target)); }
            else p.Put(m.Value);
        }
        return p;
    }

    /// <summary>The first plain paragraph line of a page (skipping headings, code, tables and tips).</summary>
    static string? FirstProse(string md)
    {
        bool inCode = false;
        foreach (var l in md.Split('\n'))
        {
            if (l.StartsWith("```")) { inCode = !inCode; continue; }
            if (inCode || l.Trim().Length == 0 || l[0] is '#' or '>' or '|' || l.StartsWith("- ")) continue;
            return l;
        }
        return null;
    }

    static string StripInline(string s) => Regex.Replace(s, @"[`*]|\[([^\]]+)\]\([^)]+\)", "$1");
    static string Shorten(string s, int n) => s.Length <= n ? s : s[..n].TrimEnd() + "…";

    static TextBlock H(string text, int level) => new()
    {
        Text = text, TextWrapping = TextWrapping.Wrap, FontSize = level switch { 1 => 23, 2 => 17.5, _ => 14.5 }, FontWeight = level == 1 ? FontWeight.Bold : FontWeight.SemiBold,
        Margin = level switch { 1 => new Thickness(0, 6, 0, 8), 2 => new Thickness(0, 18, 0, 4), _ => new Thickness(0, 12, 0, 2) },
        Foreground = level == 3 ? Look.Brush("#b8bdc8") : Look.Bright,
    };
    static RichText P(string text) => new RichText { Margin = new Thickness(0, 4, 0, 8) }.Put(text);

    Control Tip(string text)
    {
        var p = Inline(text); p.Margin = default;
        return new Border { Background = TipBg, BorderBrush = Look.Accent, BorderThickness = new Thickness(3, 0, 0, 0), Padding = new Thickness(10, 6, 8, 6), Margin = new Thickness(0, 6, 0, 10), Child = p };
    }

    Control Table(List<string[]> rows)
    {
        int cols = rows.Max(r => r.Length);
        var g = new Grid();
        // a long first column would squeeze the rest, so it takes at most 45 %
        bool wide = rows.Max(r => StripInline(r[0]).Length) > 26;
        for (int c = 0; c < cols; c++) g.ColumnDefinitions.Add(new ColumnDefinition(c == 0 && !wide ? GridLength.Auto : new GridLength(c == 0 ? 0.8 : 1, GridUnitType.Star)));
        for (int r = 0; r < rows.Count; r++)
        {
            g.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            for (int c = 0; c < cols; c++)
            {
                var p = Inline(c < rows[r].Length ? rows[r][c] : ""); p.Margin = default;
                if (r == 0) p.FontWeight = FontWeight.SemiBold;
                var cell = new Border { Child = p, Padding = new Thickness(8, 4), BorderBrush = Look.Line, BorderThickness = new Thickness(0, 0, 0, r == rows.Count - 1 ? 0 : 1), Background = r == 0 ? HeadBg : null };
                Grid.SetRow(cell, r); Grid.SetColumn(cell, c); g.Children.Add(cell);
            }
        }
        return new Border { Child = g, BorderBrush = Look.Line, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(4), ClipToBounds = true, Margin = new Thickness(0, 4, 0, 10) };
    }

    Control CodeBlock(string code, bool noRun)
    {
        var ed = new TextEditor
        {
            Text = code, IsReadOnly = true, SyntaxHighlighting = highlighting, FontFamily = Look.Code, FontSize = 12.5, Background = Look.Field, Foreground = Look.Text, Padding = new Thickness(10, 8),
            VerticalScrollBarVisibility = ScrollBarVisibility.Disabled, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, WordWrap = false,
        };
        ed.TextArea.Caret.CaretBrush = Brushes.Transparent;
        // the wheel scrolls the page, not the sample
        ed.AddHandler(PointerWheelChangedEvent, (_, e) => { viewer.Offset = new Vector(0, Math.Clamp(viewer.Offset.Y - e.Delta.Y * 50, 0, Math.Max(0, viewer.Extent.Height - viewer.Viewport.Height))); e.Handled = true; }, RoutingStrategies.Tunnel);
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Spacing = 4, Margin = new Thickness(0, 4, 0, 0) };
        void Small(string text, string tip, Action a)
        {
            var b = new Button { Content = text, Padding = new Thickness(8, 2), FontSize = 12, MinHeight = 24 };
            ToolTip.SetTip(b, tip); b.Click += (_, _) => a(); buttons.Children.Add(b);
        }
        if (!noRun) Small("Open", "Open this example in the editor", () => OpenCode?.Invoke(code));
        Small("Insert", "Insert at the caret", () => InsertCode?.Invoke(code));
        Small("Copy", "Copy to clipboard", () => _ = TopLevel.GetTopLevel(this)?.Clipboard?.SetTextAsync(code));
        return new StackPanel { Margin = new Thickness(0, 4, 0, 12), Children = { new Border { Child = ed, CornerRadius = new CornerRadius(5), BorderBrush = Look.Line, BorderThickness = new Thickness(1), ClipToBounds = true }, buttons } };
    }
}
