using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;
using Kinema.Visual;

namespace Kinema.Studio.Nodes;

using Vector = Avalonia.Vector;

using Node = Kinema.Visual.Node;
using Graph = Kinema.Visual.Graph;

/// <summary>The node graph: draws it and lets the user change it. Nodes are painted rather than built from controls, which keeps big graphs quick.</summary>
public sealed partial class GraphCanvas : Panel
{
    public sealed record Spot(Node Node, PinDef Pin, bool Input, Point At);
    public sealed record Field(Node Node, PinDef Pin, Rect Row, Rect Box, bool Wired);
    public sealed record Box(Node Node, Rect Rect, List<Spot> Spots, List<Field> Fields, Rect? More);

    Graph graph = new();
    List<Box> boxes = new();
    bool stale = true;
    Vector pan; double zoom = 1;
    bool fitWhenSized = true;
    readonly HashSet<string> selection = new();
    Link? selectedLink;
    HashSet<string> live = new(), playing = new();
    Dictionary<string, (string message, bool error)> issues = new();

    public Graph Graph => graph;
    public IReadOnlyCollection<string> Selection => selection;
    public Node? SelectedNode => selection.Count == 1 ? graph.Find(selection.First()) : null;
    public double ZoomLevel => zoom;

    /// <summary>Raised after every change to the graph.</summary>
    public event Action? Changed;
    public event Action? SelectionChanged;

    public GraphCanvas()
    {
        ClipToBounds = true; Focusable = true; Background = Look.Brush("#16171c");
        surface = new Surface(this) { IsHitTestVisible = false }; Children.Add(surface);
        tipTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(550) };
        tipTimer.Tick += (_, _) => { tipTimer.Stop(); tipShown = hoverTip != null; InvalidateVisual(); };
        SizeChanged += (_, _) => { if (fitWhenSized && Bounds.Width > 50) Fit(); };
        SetUpEditing();
    }

    // ---------------- document ----------------

    readonly Stack<string> undo = new(), redo = new();
    string saved = "";
    string? mergeKey;

    /// <summary>Shows a graph, forgetting the undo history.</summary>
    public void Load(Graph g)
    {
        CloseEditors();
        graph = g; saved = g.ToJson(); undo.Clear(); redo.Clear(); mergeKey = null;
        selection.Clear(); selectedLink = null; playing = new(); issues = new();
        Refresh(); fitWhenSized = true;
        if (Bounds.Width > 50) Fit();
        SelectionChanged?.Invoke();
    }

    /// <summary>Records a change. Changes with the same key are undone together.</summary>
    public void Commit(string? key = null)
    {
        Refresh();
        var now = graph.ToJson();
        if (now == saved) return;
        if (key == null || key != mergeKey || undo.Count == 0) undo.Push(saved);
        mergeKey = key; saved = now; redo.Clear();
        Changed?.Invoke();
    }

    public bool CanUndo => undo.Count > 0;
    public bool CanRedo => redo.Count > 0;
    public void Undo() => Travel(undo, redo);
    public void Redo() => Travel(redo, undo);
    void Travel(Stack<string> from, Stack<string> to)
    {
        CloseEditors();
        if (from.Count == 0) return;
        to.Push(saved); saved = from.Pop(); mergeKey = null;
        graph = Graph.FromJson(saved);
        selection.RemoveWhere(id => graph.Find(id) == null); selectedLink = null;
        Refresh(); Changed?.Invoke(); SelectionChanged?.Invoke();
    }

    void Refresh() { stale = true; live = graph.Live(); InvalidateVisual(); }

    public void SetIssues(IEnumerable<GraphIssue> list)
    {
        issues = list.GroupBy(i => i.NodeId).ToDictionary(g => g.Key, g => (string.Join("\n", g.Select(i => i.Message).Distinct()), g.Any(i => i.IsError)));
        InvalidateVisual();
    }
    public void SetPlaying(IEnumerable<string> ids)
    {
        var now = ids.ToHashSet();
        if (now.SetEquals(playing)) return;
        playing = now; InvalidateVisual();
    }

    public static string Shown(Node n, PinDef p) => n.Values.TryGetValue(p.Id, out var v) ? v : p.Default;

    public void SetValue(Node n, PinDef pin, string value, string? key = null)
    {
        if (value == pin.Default) n.Values.Remove(pin.Id); else n.Values[pin.Id] = value;
        Commit(key);
    }

    // ---------------- where things are ----------------

    public List<Box> Boxes()
    {
        if (!stale) return boxes;
        stale = false;
        return boxes = graph.Nodes.Select(Measure).ToList();
    }

    Box Measure(Node n)
    {
        double x = n.X, y = n.Y, w = Layout.WidthOf(n);
        var spots = new List<Spot>(); var fields = new List<Field>();
        foreach (var p in graph.InputsOf(n).Where(p => p.Type == PinType.Flow)) spots.Add(new Spot(n, p, true, new Point(x, y + Layout.Header / 2)));
        var outs = graph.OutputsOf(n); var rows = Layout.OutRows(graph, n);
        if (outs.Count > 0 && !rows.Contains(outs[0])) spots.Add(new Spot(n, outs[0], false, new Point(x + w, y + Layout.Header / 2)));
        double at = y + Layout.Header;
        foreach (var p in rows) { spots.Add(new Spot(n, p, false, new Point(x + w, at + Layout.Row / 2))); at += Layout.Row; }
        foreach (var p in Layout.Rows(graph, n))
        {
            double h = Layout.RowHeight(p); bool tall = h > Layout.Row;
            if (p.Socket) spots.Add(new Spot(n, p, true, new Point(x, at + Layout.Row / 2)));
            double label = p.Field == FieldKind.None ? w : p.Field == FieldKind.Formula ? 66 : w * 0.46;
            var box = tall ? new Rect(x + 12, at + 20, w - 24, h - 24) : new Rect(x + label, at + 3, w - label - 10, Layout.Row - 6);
            fields.Add(new Field(n, p, new Rect(x, at, w, h), box, graph.Into(n.Id, p.Id) != null));
            at += h;
        }
        Rect? more = Layout.HasMore(graph, n) ? new Rect(x + 8, at, w - 16, 20) : null;
        return new Box(n, new Rect(x, y, w, Layout.HeightOf(graph, n)), spots, fields, more);
    }

    Point ToScreen(Point p) => new(p.X * zoom + pan.X, p.Y * zoom + pan.Y);
    Rect ToScreen(Rect r) => new(ToScreen(r.TopLeft), r.Size * zoom);
    Point ToGraph(Point p) => new((p.X - pan.X) / zoom, (p.Y - pan.Y) / zoom);
    public Point Middle => ToGraph(new Point(Bounds.Width / 2, Bounds.Height / 2));

    /// <summary>Where a pin is on the control, for tests and pop-ups.</summary>
    internal Point ScreenOf(string node, string pin, bool input) => ToScreen(Boxes().First(b => b.Node.Id == node).Spots.First(s => s.Input == input && s.Pin.Id == pin).At);
    internal Rect ScreenOfField(string node, string pin) => ToScreen(Boxes().First(b => b.Node.Id == node).Fields.First(f => f.Pin.Id == pin).Box);
    internal Rect ScreenOfNode(string node) => ToScreen(Boxes().First(b => b.Node.Id == node).Rect);

    /// <summary>Zooms and pans so the whole graph (or the given nodes) can be seen.</summary>
    public void Fit(IEnumerable<string>? ids = null)
    {
        fitWhenSized = false;
        var set = ids?.ToHashSet();
        var rects = Boxes().Where(b => set == null || set.Contains(b.Node.Id)).Select(b => b.Rect).ToList();
        if (rects.Count == 0 || Bounds.Width < 50) return;
        var all = rects.Aggregate((a, b) => a.Union(b)).Inflate(40);
        zoom = Math.Clamp(Math.Min(Bounds.Width / all.Width, Bounds.Height / all.Height), 0.25, 1);
        // too big to read? then start at the beginning instead of shrinking everything
        if (set == null && zoom < 0.55) { zoom = 0.7; pan = new Vector(30 - all.X * zoom, Math.Max(20, (Bounds.Height - all.Height * zoom) / 2) - all.Y * zoom); }
        else pan = new Vector(Bounds.Width / 2 - all.Center.X * zoom, Bounds.Height / 2 - all.Center.Y * zoom);
        InvalidateVisual();
    }

    /// <summary>Zooms all the way out to show everything, however small.</summary>
    public void FitAll()
    {
        if (Boxes().Count == 0) return;
        var all = boxes.Select(b => b.Rect).Aggregate((a, b) => a.Union(b)).Inflate(40);
        zoom = Math.Clamp(Math.Min(Bounds.Width / all.Width, Bounds.Height / all.Height), 0.15, 1);
        pan = new Vector(Bounds.Width / 2 - all.Center.X * zoom, Bounds.Height / 2 - all.Center.Y * zoom);
        CloseEditors(); InvalidateVisual();
    }

    /// <summary>Selects a node and scrolls to it if it is out of view.</summary>
    public void Reveal(string id)
    {
        if (Boxes().FirstOrDefault(b => b.Node.Id == id) is not { } b) return;
        Select(id);
        var r = ToScreen(b.Rect);
        if (!new Rect(Bounds.Size).Contains(r)) { pan += new Vector(Bounds.Width / 2 - r.Center.X, Bounds.Height / 2 - r.Center.Y); InvalidateVisual(); }
    }

    public void Select(params string[] ids)
    {
        selection.Clear(); foreach (var i in ids) selection.Add(i);
        selectedLink = null; InvalidateVisual(); SelectionChanged?.Invoke();
    }

    // ---------------- colours ----------------

    static readonly Dictionary<string, IBrush> Heads = new()
    {
        [""] = Look.Brush("#4d7a3c"), ["Shapes"] = Look.Brush("#2b5f7d"), ["Text"] = Look.Brush("#63498a"), ["Groups"] = Look.Brush("#45558f"), ["Appear"] = Look.Brush("#2f6b45"), ["Change"] = Look.Brush("#28696a"),
        ["Emphasis"] = Look.Brush("#7d6224"), ["Disappear"] = Look.Brush("#7a3b40"), ["Instant"] = Look.Brush("#4b5263"), ["Flow"] = Look.Brush("#59506b"), ["Graphs"] = Look.Brush("#23636f"), ["Live"] = Look.Brush("#7d4f2a"),
        ["Camera"] = Look.Brush("#54468a"), ["Values"] = Look.Brush("#466143"),
    };
    public static IBrush HeadOf(NodeDef d) => Heads.GetValueOrDefault(d.Category) ?? Heads["Instant"];

    static readonly Dictionary<PinType, IBrush> PinColors = new()
    {
        [PinType.Flow] = Look.Brush("#f0f1f4"), [PinType.Object] = Look.Brush("#58c4dd"), [PinType.TextObject] = Look.Brush("#c9a0ff"), [PinType.Axes] = Look.Brush("#4fb3a8"), [PinType.Graph] = Look.Brush("#6fd3a0"),
        [PinType.Tracker] = Look.Brush("#f0a35e"), [PinType.Counter] = Look.Brush("#f0a35e"), [PinType.Number] = Look.Brush("#9fd37c"), [PinType.Point] = Look.Brush("#f7d96f"), [PinType.Color] = Look.Brush("#ff8cc0"),
        [PinType.Text] = Look.Brush("#d9b3ff"), [PinType.Bool] = Look.Brush("#ee7d73"), [PinType.Any] = Look.Brush("#a9aebb"),
    };
    static readonly IBrush Body = Look.Brush("#23252d"), FieldBg = Look.Brush("#16171c"), Dots = Look.Brush("#2a2c35"), Shade = Look.Brush("#30000000"), BoxFill = Look.Brush("#2258c4dd"), IssueBg = Look.Brush("#e63a2226"), WarnBg = Look.Brush("#e6393222"), TipBg = Look.Brush("#f2262932");
    static readonly IPen Edge = new Pen(Look.Brush("#3b3e4a"), 1).ToImmutable(), FieldEdge = new Pen(Look.Brush("#343743"), 1).ToImmutable(), FieldHot = new Pen(Look.Brush("#5b6072"), 1).ToImmutable(), SelectedEdge = new Pen(Look.Accent, 2).ToImmutable(),
        PlayEdge = new Pen(Look.Playing, 2.5).ToImmutable(), ErrorEdge = new Pen(Look.Error, 2).ToImmutable(), WarnEdge = new Pen(Look.Warn, 1.5).ToImmutable(), BoxEdge = new Pen(Look.Accent, 1).ToImmutable();
    static readonly Dictionary<PinType, IPen> WirePens = PinColors.ToDictionary(k => k.Key, k => (IPen)new Pen(k.Value, k.Key == PinType.Flow ? 3 : 2.2, lineCap: PenLineCap.Round).ToImmutable());

    /// <summary>A colour typed in a field, as a brush for the swatch.</summary>
    public static IBrush? Swatch(string value)
    {
        value = value.Trim();
        if (value.Length == 0) return null;
        if (typeof(Palette).GetField(value)?.GetValue(null) is Kinema.Color c) return Look.Brush($"#{(int)Math.Round(c.R * 255):x2}{(int)Math.Round(c.G * 255):x2}{(int)Math.Round(c.B * 255):x2}");
        return value.StartsWith('#') && Avalonia.Media.Color.TryParse(value.Length == 9 ? "#" + value[7..] + value[1..7] : value, out var a) ? new SolidColorBrush(a) : null;
    }

    // ---------------- text ----------------

    static readonly Typeface Plain = new(Look.Ui), Strong = new(Look.Ui, weight: FontWeight.SemiBold), Mono = new(Look.Code);
    readonly Dictionary<(string, double, IBrush, Typeface, int, int), FormattedText> texts = new();
    FormattedText Words(string s, double size, IBrush brush, double width = 4000, Typeface? face = null, int lines = 1)
    {
        var key = (s, size, brush, face ?? Plain, (int)width, lines);
        if (texts.TryGetValue(key, out var t)) return t;
        if (texts.Count > 3000) texts.Clear();
        t = new FormattedText(s, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, face ?? Plain, size, brush) { MaxTextWidth = Math.Max(1, width), MaxLineCount = lines, Trimming = TextTrimming.CharacterEllipsis };
        return texts[key] = t;
    }

    // ---------------- drawing ----------------

    /// <summary>Panels can't paint over their background, so a child filling the panel does it. Clicks go through to the panel.</summary>
    sealed class Surface(GraphCanvas owner) : Control { public override void Render(DrawingContext dc) => owner.Paint(dc); }
    readonly Surface surface;
    new void InvalidateVisual() => surface.InvalidateVisual();

    void Paint(DrawingContext dc)
    {
        if (zoom > 0.45)
        {
            double step = 24 * zoom;
            for (double gx = (pan.X % step + step) % step; gx < Bounds.Width; gx += step)
                for (double gy = (pan.Y % step + step) % step; gy < Bounds.Height; gy += step) dc.DrawRectangle(Dots, null, new Rect(gx - 0.75, gy - 0.75, 1.5, 1.5));
        }
        var view = new Rect(ToGraph(default), ToGraph(new Point(Bounds.Width, Bounds.Height)));
        using (dc.PushTransform(Matrix.CreateScale(zoom, zoom) * Matrix.CreateTranslation(pan.X, pan.Y)))
        {
            var spots = new Dictionary<(string, string, bool), Spot>();
            foreach (var b in Boxes()) foreach (var s in b.Spots) spots[(b.Node.Id, s.Pin.Id, s.Input)] = s;
            foreach (var l in graph.Links)
            {
                if (!spots.TryGetValue((l.From, l.FromPin, false), out var a) || !spots.TryGetValue((l.To, l.ToPin, true), out var z)) continue;
                using (dc.PushOpacity(live.Contains(l.From) && live.Contains(l.To) ? 1 : 0.4))
                {
                    if (l == selectedLink || l == hoverLink) dc.DrawGeometry(null, new Pen(l == selectedLink ? Look.Accent : Look.Dim, 7), Wire(a.At, z.At));
                    dc.DrawGeometry(null, WirePens[a.Pin.Type], Wire(a.At, z.At));
                }
            }
            foreach (var b in boxes) if (view.Inflate(60).Intersects(b.Rect)) DrawNode(dc, b);
            if (wireFrom is { } w)
            {
                var end = wireSnap?.At ?? wireEnd;
                dc.DrawGeometry(null, WirePens[w.Pin.Type], w.Input ? Wire(end, w.At) : Wire(w.At, end));
                if (wireSnap is { } snap) dc.DrawEllipse(null, new Pen(Look.Accent, 2), snap.At, 10, 10);
            }
            if (boxSelect is { } r) dc.DrawRectangle(BoxFill, BoxEdge, r);
        }
        if (graph.Nodes.Count <= 1) DrawHint(dc);
        if (wireFrom != null && wireWhy != null) DrawTip(dc, wireWhy, lastPointer);
        else if (tipShown && hoverTip != null && gesture == Gesture.None && editing == null) DrawTip(dc, hoverTip, lastPointer);
    }

    static StreamGeometry Wire(Point a, Point b)
    {
        double bend = Math.Clamp(Math.Abs(b.X - a.X) * 0.5 + Math.Abs(b.Y - a.Y) * 0.1, 30, 140);
        var g = new StreamGeometry();
        using var c = g.Open();
        c.BeginFigure(a, false); c.CubicBezierTo(new Point(a.X + bend, a.Y), new Point(b.X - bend, b.Y), b); c.EndFigure(false);
        return g;
    }
    static Point OnWire(Point a, Point b, double t)
    {
        double bend = Math.Clamp(Math.Abs(b.X - a.X) * 0.5 + Math.Abs(b.Y - a.Y) * 0.1, 30, 140), u = 1 - t;
        return a * (u * u * u) + new Point(a.X + bend, a.Y) * (3 * u * u * t) + new Point(b.X - bend, b.Y) * (3 * u * t * t) + b * (t * t * t);
    }

    void DrawHint(DrawingContext dc)
    {
        var t = Words("Right-click, or press Tab, to add a node", 14, Look.Dim);
        dc.DrawText(t, new Point((Bounds.Width - t.Width) / 2, Bounds.Height - 60));
    }

    void DrawTip(DrawingContext dc, string text, Point at)
    {
        var t = Words(text, 12.5, Look.Text, 300, lines: 8);
        var r = new Rect(Math.Min(at.X + 14, Math.Max(4, Bounds.Width - t.Width - 26)), Math.Min(at.Y + 20, Math.Max(4, Bounds.Height - t.Height - 18)), t.Width + 18, t.Height + 12);
        dc.DrawRectangle(TipBg, FieldHot, r, 5, 5);
        dc.DrawText(t, r.TopLeft + new Point(9, 6));
    }

    void DrawNode(DrawingContext dc, Box b)
    {
        var n = b.Node; var d = n.Def!; var r = b.Rect;
        bool hasIssue = issues.TryGetValue(n.Id, out var issue);
        using var fade = dc.PushOpacity(live.Contains(n.Id) || selection.Contains(n.Id) ? 1 : 0.5);
        dc.DrawRectangle(Shade, null, r.Translate(new Vector(0, 3)).Inflate(1), 8, 8);
        dc.DrawRectangle(Body, null, r, 7, 7);
        using (dc.PushClip(new RoundedRect(new Rect(r.X, r.Y, r.Width, Layout.Header), 7, 7, 0, 0))) dc.DrawRectangle(HeadOf(d), null, new Rect(r.X, r.Y, r.Width, Layout.Header));
        var edge = playing.Contains(n.Id) ? PlayEdge : selection.Contains(n.Id) ? SelectedEdge : hasIssue ? issue.error ? ErrorEdge : WarnEdge : Edge;
        dc.DrawRectangle(null, edge, r, 7, 7);

        double left = b.Spots.Any(s => s.Input && s.Pin.Type == PinType.Flow) ? 16 : 12;
        var title = Words(d.Title, 13, Look.Bright, r.Width - left - 18, Strong);
        dc.DrawText(title, new Point(r.X + left, r.Y + (Layout.Header - title.Height) / 2));
        if (!string.IsNullOrWhiteSpace(n.Name) && r.Width - left - title.Width > 50)
        {
            var name = Words(n.Name, 12, Look.Playing, r.Width - left - title.Width - 28);
            dc.DrawText(name, new Point(r.X + left + title.Width + 8, r.Y + (Layout.Header - name.Height) / 2));
        }

        foreach (var s in b.Spots.Where(s => !s.Input && s.Pin.Label.Length > 0))
        {
            var t = Words(s.Pin.Label, 12, Look.Text, r.Width - 30);
            dc.DrawText(t, new Point(r.Right - 14 - t.Width, s.At.Y - t.Height / 2));
        }
        foreach (var f in b.Fields) DrawField(dc, f);
        if (b.More is { } more)
        {
            var t = Words(n.Expanded ? "Fewer settings" : "More settings", 11, hoverMore == n ? Look.Text : Look.Dim);
            dc.DrawText(t, new Point(more.Center.X - t.Width / 2, more.Center.Y - t.Height / 2));
        }
        foreach (var s in b.Spots) DrawSpot(dc, s);

        if (!hasIssue) return;
        var m = Words(issue.message, 11.5, issue.error ? Look.Error : Look.Warn, r.Width - 14, lines: 6);
        var mr = new Rect(r.X, r.Bottom + 5, r.Width, m.Height + 8);
        dc.DrawRectangle(issue.error ? IssueBg : WarnBg, null, mr, 5, 5);
        dc.DrawText(m, mr.TopLeft + new Point(7, 4));
    }

    void DrawSpot(DrawingContext dc, Spot s)
    {
        var brush = PinColors[s.Pin.Type];
        bool used = graph.IsConnected(s.Node.Id, s.Pin.Id, s.Input);
        bool dim = wireFrom is { } w && !(w.Node == s.Node && w.Pin == s.Pin) && !CanJoin(w, s);
        using var _ = dc.PushOpacity(dim ? 0.2 : 1);
        double k = hoverSpot == s ? 1.25 : 1;
        if (s.Pin.Type == PinType.Flow)
        {
            var g = new StreamGeometry();
            using (var c = g.Open()) { c.BeginFigure(s.At + new Point(-5 * k, -6 * k), true); c.LineTo(s.At + new Point(1 * k, -6 * k)); c.LineTo(s.At + new Point(7 * k, 0)); c.LineTo(s.At + new Point(1 * k, 6 * k)); c.LineTo(s.At + new Point(-5 * k, 6 * k)); c.EndFigure(true); }
            dc.DrawGeometry(used ? brush : Body, new Pen(brush, 1.5), g);
        }
        else dc.DrawEllipse(used ? brush : Body, new Pen(brush, s.Pin.Required && !used ? 2.4 : 1.6), s.At, 5.5 * k, 5.5 * k);
    }

    void DrawField(DrawingContext dc, Field f)
    {
        var (n, p) = (f.Node, f.Pin);
        bool tall = f.Row.Height > Layout.Row;
        var label = Words(p.Label, 12, f.Wired || p.Field != FieldKind.None ? Look.Text : p.Required ? Look.Bright : Look.Dim, f.Wired || tall || p.Field == FieldKind.None ? f.Row.Width - 24 : f.Box.X - f.Row.X - 16);
        dc.DrawText(label, new Point(f.Row.X + 13, f.Row.Y + (Math.Min(f.Row.Height, tall ? 22 : Layout.Row) - label.Height) / 2));
        if (f.Wired || p.Field == FieldKind.None || editing is { } e && e.Node == n && e.Pin.Id == p.Id) return;

        var value = Shown(n, p); var r = f.Box;
        bool hot = hoverField is { } h && h.Node == n && h.Pin.Id == p.Id;
        if (p.Field == FieldKind.Check)
        {
            var c = new Rect(r.Right - 18, r.Center.Y - 8, 16, 16);
            dc.DrawRectangle(value == "true" ? Look.Accent : FieldBg, hot ? FieldHot : FieldEdge, c, 3, 3);
            if (value == "true") { var pen = new Pen(Look.Brush("#10141a"), 2); dc.DrawLine(pen, c.TopLeft + new Point(3.5, 8), c.TopLeft + new Point(7, 11.5)); dc.DrawLine(pen, c.TopLeft + new Point(7, 11.5), c.TopLeft + new Point(12.5, 4.5)); }
            return;
        }
        dc.DrawRectangle(FieldBg, hot ? FieldHot : FieldEdge, r, 4, 4);
        double x = r.X + 7, room = r.Width - 14;
        if (p.Field == FieldKind.Color)
        {
            var sw = new Rect(r.X + 5, r.Y + 4, 14, r.Height - 8);
            if (Swatch(value) is { } fill) dc.DrawRectangle(fill, FieldHot, sw, 3, 3); else { dc.DrawRectangle(null, FieldHot, sw, 3, 3); dc.DrawLine(FieldHot, sw.BottomLeft, sw.TopRight); }
            x += 18; room -= 18;
        }
        if (p.Field is FieldKind.Choice or FieldKind.Font)
        {
            var pen = new Pen(Look.Dim, 1.4); var m = new Point(r.Right - 11, r.Center.Y);
            dc.DrawLine(pen, m + new Point(-3.5, -2), m + new Point(0, 1.5)); dc.DrawLine(pen, m + new Point(0, 1.5), m + new Point(3.5, -2));
            room -= 12;
            if (p.Field == FieldKind.Choice) value = p.Choices!.Select(c => c.Split('|')).FirstOrDefault(c => c[0] == value)?[^1] ?? value;
        }
        bool empty = value.Trim().Length == 0;
        var t = Words(empty ? p.Placeholder ?? "" : value, p.Field is FieldKind.Code or FieldKind.Formula ? 11.5 : 12, empty ? Look.Dim : Look.Bright, room, p.Field is FieldKind.Code or FieldKind.Formula ? Mono : null, tall ? 3 : 1);
        dc.DrawText(t, new Point(x, tall ? r.Y + 4 : r.Center.Y - t.Height / 2));
    }
}
