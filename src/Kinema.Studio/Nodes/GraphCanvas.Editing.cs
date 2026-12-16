using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Kinema.Visual;

namespace Kinema.Studio.Nodes;

using Vector = Avalonia.Vector;

using Node = Kinema.Visual.Node;

public sealed partial class GraphCanvas
{
    sealed record Editing(Node Node, PinDef Pin, string Before, string Key);

    /// <summary>One text box does for every field: it is moved to whichever one is being edited.</summary>
    readonly TextBox editorBox = new() { IsVisible = false, MinHeight = 0, MinWidth = 0, BorderThickness = new Thickness(1), BorderBrush = Look.Accent, Background = Look.Brush("#101116"), VerticalContentAlignment = VerticalAlignment.Center };
    readonly Popup popup = new() { IsLightDismissEnabled = true };
    Rect editorAt; Editing? editing; Node? renaming; bool opening; int editCount;

    /// <summary>Fonts picked lately, shown first in the font list.</summary>
    public List<string> RecentFonts { get; set; } = new();
    public event Action<string>? FontPicked;
    /// <summary>Asks for the manual page about the graph editor.</summary>
    public event Action? HelpWanted;

    void SetUpEditing()
    {
        Children.Add(editorBox); Children.Add(popup);
        popup.PlacementTarget = this;
        editorBox.TextChanged += (_, _) =>
        {
            if (opening) return;
            if (editing is { } e) SetValue(e.Node, e.Pin, editorBox.Text ?? "", e.Key);
            else if (renaming is { } n) { n.Name = string.IsNullOrWhiteSpace(editorBox.Text) ? null : editorBox.Text.Trim(); Commit("rename" + editCount); }
        };
        editorBox.LostFocus += (_, _) => { if (!opening) CloseText(); };
        editorBox.AddHandler(KeyDownEvent, OnEditorKey, Avalonia.Interactivity.RoutingStrategies.Tunnel);
        popup.Closed += (_, _) => { popup.Child = null; InvalidateVisual(); };
    }

    protected override Size MeasureOverride(Size available) { surface.Measure(available); editorBox.Measure(editorAt.Size); popup.Measure(default); return default; }
    protected override Size ArrangeOverride(Size size) { surface.Arrange(new Rect(size)); editorBox.Arrange(editorAt); popup.Arrange(new Rect(size)); return size; }

    public void CloseEditors() { CloseText(); popup.IsOpen = false; }

    void CloseText()
    {
        if (!editorBox.IsVisible) return;
        bool pad = editing?.Pin.Field == FieldKind.Point;
        editing = null; renaming = null; editorBox.IsVisible = false; mergeKey = null;
        if (pad) popup.IsOpen = false;
        InvalidateVisual();
    }

    void OpenText(Rect at, string text, bool many, bool code)
    {
        opening = true;
        double size = Math.Max(11, (code ? 11.5 : 12) * zoom);
        var r = ToScreen(at);
        if (many) r = new Rect(r.X, r.Y, Math.Max(r.Width, 300), Math.Max(r.Height, 110)); else r = new Rect(r.X, r.Center.Y - Math.Max(r.Height, size * 1.8) / 2, Math.Max(r.Width, 70), Math.Max(r.Height, size * 1.8));
        editorAt = r;
        editorBox.AcceptsReturn = many; editorBox.TextWrapping = many ? TextWrapping.Wrap : TextWrapping.NoWrap;
        editorBox.FontSize = size; editorBox.FontFamily = code ? Look.Code : Look.Ui; editorBox.Padding = new Thickness(5 * zoom, many ? 4 : 0, 4, many ? 4 : 0);
        editorBox.VerticalContentAlignment = many ? VerticalAlignment.Top : VerticalAlignment.Center;
        editorBox.Text = text; editorBox.IsVisible = true;
        InvalidateMeasure(); InvalidateArrange(); UpdateLayout();
        editorBox.Focus(); if (!many) editorBox.SelectAll(); else editorBox.CaretIndex = text.Length;
        // the TextChanged of the assignment above arrives later
        Dispatcher.UIThread.Post(() => opening = false, DispatcherPriority.Input);
        InvalidateVisual();
    }

    void OnEditorKey(object? sender, KeyEventArgs e)
    {
        bool finish = e.Key == Key.Enter && (!editorBox.AcceptsReturn || e.KeyModifiers.HasFlag(KeyModifiers.Control));
        if (finish) { CloseText(); Focus(); e.Handled = true; }
        else if (e.Key == Key.Escape)
        {
            if (editing is { } ed) SetValue(ed.Node, ed.Pin, ed.Before, ed.Key);
            CloseText(); Focus(); e.Handled = true;
        }
        else if (e.Key == Key.Tab && editing is { } now)
        {
            e.Handled = true;
            var fields = Measure(now.Node).Fields.Where(f => !f.Wired && f.Pin.Field is FieldKind.Number or FieldKind.Text or FieldKind.Point or FieldKind.Formula or FieldKind.Lines or FieldKind.Code && !f.Wired).ToList();
            int i = fields.FindIndex(f => f.Pin.Id == now.Pin.Id) + (e.KeyModifiers.HasFlag(KeyModifiers.Shift) ? -1 : 1);
            CloseText(); EditField(fields[(i + fields.Count) % fields.Count]);
        }
    }

    /// <summary>Opens whatever fits the field: a text box, a palette, a list…</summary>
    internal void EditField(Field f)
    {
        var (n, p) = (f.Node, f.Pin); var value = Shown(n, p); var key = $"edit{++editCount}";
        void Set(string v) => SetValue(n, p, v, key);
        switch (p.Field)
        {
            case FieldKind.Check: SetValue(n, p, value == "true" ? "" : "true"); return;
            case FieldKind.Choice: Pop(f.Box, ChoiceList(p, value, v => { Set(v); popup.IsOpen = false; }), 4); return;
            case FieldKind.Color: Pop(f.Box, ColorPalette(p, value, Set, () => popup.IsOpen = false)); return;
            case FieldKind.Font:
                var fonts = new FontList("the scene's font") { Width = 330, Height = 420 };
                fonts.Picked += v => { Set(v ?? ""); if (v != null) FontPicked?.Invoke(v); };
                fonts.Done += () => popup.IsOpen = false;
                Pop(f.Box, fonts); fonts.Open(value.Length == 0 ? null : value, RecentFonts);
                return;
        }
        editing = new Editing(n, p, value, key); renaming = null;
        OpenText(f.Box, value, p.Field is FieldKind.Lines or FieldKind.Code, p.Field is FieldKind.Formula or FieldKind.Code);
        if (p.Field == FieldKind.Point)
        {
            var pad = new PointPad(value) { Width = 224, Height = 126 };
            pad.Picked += v => { opening = true; editorBox.Text = v; Set(v); Dispatcher.UIThread.Post(() => opening = false, DispatcherPriority.Input); };
            Pop(f.Box, new StackPanel { Spacing = 6, Children = { pad, new TextBlock { Text = "Click or drag on the stage, or type x, y", FontSize = 11, Foreground = Look.Dim } } }, light: false);
        }
    }

    void Rename(Node n)
    {
        var b = Boxes().First(x => x.Node == n); editCount++;
        renaming = n; editing = null;
        OpenText(new Rect(b.Rect.X + 8, b.Rect.Y + 4, b.Rect.Width - 16, Layout.Header - 8), n.Name ?? "", false, false);
        opening = true; editorBox.PlaceholderText = "Name, e.g. ball"; Dispatcher.UIThread.Post(() => { opening = false; }, DispatcherPriority.Input);
    }

    /// <summary>Shows something under a spot on the graph.</summary>
    void Pop(Rect at, Control content, double padding = 8, bool light = true)
    {
        var r = ToScreen(at);
        PopAt(new Rect(r.X, r.Y, Math.Max(1, r.Width), Math.Max(1, r.Height + 2)), content, padding, light);
    }
    void PopAt(Rect screen, Control content, double padding = 8, bool light = true)
    {
        popup.IsOpen = false;
        popup.IsLightDismissEnabled = light; popup.Focusable = light;
        popup.Placement = PlacementMode.BottomEdgeAlignedLeft; popup.PlacementRect = screen;
        popup.PlacementConstraintAdjustment = Avalonia.Controls.Primitives.PopupPositioning.PopupPositionerConstraintAdjustment.SlideX | Avalonia.Controls.Primitives.PopupPositioning.PopupPositionerConstraintAdjustment.SlideY;
        var frame = Look.PopupFrame(content, padding);
        popup.Child = frame;
        popup.IsOpen = true;
        if (!light) return; // the text box beside it keeps the keyboard
        frame.Focusable = true;
        frame.KeyDown += (_, e) => { if (e.Key == Key.Escape && !e.Handled) { popup.IsOpen = false; Focus(); e.Handled = true; } };
        Dispatcher.UIThread.Post(() => { if (popup.Child == frame && !frame.IsKeyboardFocusWithin) frame.Focus(); }, DispatcherPriority.Input);
    }
    internal Control? PopupContent => popup.IsOpen ? (popup.Child as Border)?.Child : null;

    static Control ChoiceList(PinDef p, string value, Action<string> pick)
    {
        var stack = new StackPanel { MinWidth = 130 };
        foreach (var c in p.Choices!)
        {
            var parts = c.Split('|'); bool now = parts[0] == value;
            var b = MenuRow(parts[^1], now ? Look.Accent : Look.Text); b.Click += (_, _) => pick(parts[0]);
            stack.Children.Add(b);
        }
        return new ScrollViewer { Content = stack, MaxHeight = 360 };
    }

    internal static Button MenuRow(string text, IBrush? brush = null, string? icon = null)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        if (icon != null) row.Children.Add(Icons.Make(icon, 14, Look.Dim));
        row.Children.Add(new TextBlock { Text = text, Foreground = brush ?? Look.Text });
        return new Button { Content = row, HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Left, Background = Brushes.Transparent, BorderThickness = new Thickness(0), Padding = new Thickness(9, 5), MinHeight = 28 };
    }

    static Control ColorPalette(PinDef p, string value, Action<string> pick, Action close)
    {
        var grid = new UniformGrid { Columns = 6 };
        var hex = new TextBox { Text = value, PlaceholderText = "#ff8800 or a name", MinHeight = 28, VerticalContentAlignment = VerticalAlignment.Center };
        bool busy = false;
        void Use(string v) { busy = true; hex.Text = v; busy = false; pick(v); }
        foreach (var name in Catalog.Colors)
        {
            var b = new Button { Width = 34, Height = 28, Margin = new Thickness(2), Padding = default, Background = Swatch(name), BorderThickness = new Thickness(name == value ? 2 : 1), BorderBrush = name == value ? Look.Bright : Look.PopupLine, CornerRadius = new CornerRadius(4) };
            ToolTip.SetTip(b, name); b.Click += (_, _) => { Use(name); close(); };
            grid.Children.Add(b);
        }
        var none = new Button { Content = "Default", FontSize = 11, HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Center };
        none.Click += (_, _) => { Use(p.Default); close(); };
        hex.TextChanged += (_, _) => { var t = hex.Text?.Trim() ?? ""; if (!busy && (t.Length == 0 || Swatch(t) != null && (t[0] != '#' || t.Length is 7 or 9))) pick(t); };
        hex.KeyDown += (_, e) => { if (e.Key == Key.Enter) { close(); e.Handled = true; } };
        return new StackPanel { Spacing = 6, Width = 228, Children = { grid, hex, none } };
    }

    // ---------------- menus ----------------

    /// <summary>The searchable list of node types. With a wire being dragged, only nodes that can take it are listed.</summary>
    public void ShowAddMenu(Point at, Spot? from = null)
    {
        CloseEditors();
        at = new Point(Math.Clamp(at.X, 0, Bounds.Width), Math.Clamp(at.Y, 0, Bounds.Height));
        var place = ToGraph(at);
        bool Fits(NodeDef d) => from == null || (from.Input ? d.Outputs.Any(o => PinTypes.Fits(o.Type, from.Pin.Type)) : d.Inputs.Any(i => i.Socket && PinTypes.Fits(from.Pin.Type, i.Type)));
        var menu = new NodeMenu(Fits) { Width = 300, Height = 400 };
        menu.Picked += d => { popup.IsOpen = false; var n = AddNode(d.Id, place, from is { } w ? (w.Node.Id, w.Pin.Id, w.Input) : null); Reveal(n.Id); Focus(); };
        menu.Cancelled += () => { popup.IsOpen = false; Focus(); };
        PopAt(new Rect(at, new Size(1, 1)), menu);
        menu.Start();
    }

    void ContextMenuAt(Point at)
    {
        var g = ToGraph(at);
        if (BoxAt(g) is { } b)
        {
            if (!selection.Contains(b.Node.Id)) Select(b.Node.Id);
            var rows = new StackPanel { MinWidth = 180 };
            void Row(string text, string icon, Action act) { var r = MenuRow(text, icon: icon); r.Click += (_, _) => { popup.IsOpen = false; Focus(); act(); }; rows.Children.Add(r); }
            if (b.Node.Type != "start")
            {
                Row("Name…", Icons.PencilOutline, () => Rename(b.Node)); Row("Duplicate", Icons.Plus, Duplicate); Row("Copy", Icons.ContentCopy, () => _ = CopyAsync());
                Row("Disconnect", Icons.LinkVariant, () => { graph.Links.RemoveAll(l => selection.Contains(l.From) || selection.Contains(l.To)); Commit(); });
                Row("Delete", Icons.TrashCanOutline, DeleteSelected);
            }
            Row("About this node", Icons.HelpCircleOutline, () => HelpWanted?.Invoke());
            PopAt(new Rect(at, new Size(1, 1)), rows, 4);
        }
        else if (LinkAt(g) is { } l) { Select(); selectedLink = l; DeleteSelected(); }
        else ShowAddMenu(at);
    }
}

/// <summary>A small picture of the stage for choosing a position.</summary>
public sealed class PointPad : Control
{
    Point? value; bool dragging;
    public event Action<string>? Picked;

    public PointPad(string text)
    {
        ClipToBounds = true; Cursor = new Cursor(StandardCursorType.Cross);
        if (Generator.SplitPoint(text) is { } p && double.TryParse(p.x, NumberStyles.Float, CultureInfo.InvariantCulture, out var x) && double.TryParse(p.y, NumberStyles.Float, CultureInfo.InvariantCulture, out var y)) value = new Point(x, y);
    }

    // the stage is 8 units tall and 16:9
    double Unit => Bounds.Height / 8;
    Point At(Point v) => new(Bounds.Width / 2 + v.X * Unit, Bounds.Height / 2 - v.Y * Unit);

    public override void Render(DrawingContext dc)
    {
        dc.DrawRectangle(Look.Brush("#0b0d12"), new Pen(Look.PopupLine), new Rect(Bounds.Size), 4, 4);
        var thin = new Pen(Look.Brush("#22252e")); var axis = new Pen(Look.Brush("#3b404d"));
        for (int x = -7; x <= 7; x++) dc.DrawLine(x == 0 ? axis : thin, At(new Point(x, -4)), At(new Point(x, 4)));
        for (int y = -3; y <= 3; y++) dc.DrawLine(y == 0 ? axis : thin, At(new Point(-7.2, y)), At(new Point(7.2, y)));
        if (value is { } v) dc.DrawEllipse(Look.Accent, new Pen(Look.Bright, 1.5), At(v), 5, 5);
    }

    void Pick(Point p, bool fine)
    {
        double snap = fine ? 0.05 : 0.25;
        double S(double v, double max) => Math.Clamp(Math.Round(v / snap) * snap, -max, max);
        value = new Point(S((p.X - Bounds.Width / 2) / Unit, 7), S((Bounds.Height / 2 - p.Y) / Unit, 4));
        InvalidateVisual();
        static string F(double d) => Math.Round(d, 2).ToString("0.##", CultureInfo.InvariantCulture);
        Picked?.Invoke($"{F(value.Value.X)}, {F(value.Value.Y)}");
    }
    protected override void OnPointerPressed(PointerPressedEventArgs e) { base.OnPointerPressed(e); dragging = true; e.Pointer.Capture(this); Pick(e.GetPosition(this), e.KeyModifiers.HasFlag(KeyModifiers.Shift)); e.Handled = true; }
    protected override void OnPointerMoved(PointerEventArgs e) { base.OnPointerMoved(e); if (dragging) Pick(e.GetPosition(this), e.KeyModifiers.HasFlag(KeyModifiers.Shift)); }
    protected override void OnPointerReleased(PointerReleasedEventArgs e) { base.OnPointerReleased(e); dragging = false; e.Pointer.Capture(null); }
}
