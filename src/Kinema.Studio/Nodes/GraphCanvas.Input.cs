using System.Globalization;
using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Threading;
using Kinema.Visual;

namespace Kinema.Studio.Nodes;

using Vector = Avalonia.Vector;

using Node = Kinema.Visual.Node;

public sealed partial class GraphCanvas
{
    enum Gesture { None, Pan, Move, Box, Wire, Field }

    Gesture gesture;
    Point pressed, lastPointer; bool moved, rightButton;
    Dictionary<string, Point> moveFrom = new();
    Rect? boxSelect; HashSet<string> boxBase = new();
    Spot? wireFrom, wireSnap, hoverSpot; Point wireEnd; string? wireWhy;
    Field? hoverField, pressedField; double scrubFrom; int scrubId;
    Link? hoverLink; Node? hoverMore;
    string? hoverTip; bool tipShown; readonly DispatcherTimer tipTimer;

    // ---------------- finding things ----------------

    Spot? SpotAt(Point g, double reach)
    {
        Spot? best = null; double near = reach * reach;
        foreach (var b in Boxes()) foreach (var s in b.Spots) { var d = s.At - g; var q = d.X * d.X + d.Y * d.Y; if (q < near) { near = q; best = s; } }
        return best;
    }
    Box? BoxAt(Point g) => Boxes().LastOrDefault(b => b.Rect.Contains(g));
    Link? LinkAt(Point g)
    {
        double near = Math.Pow(7 / zoom, 2); Link? best = null;
        foreach (var l in graph.Links)
        {
            if (FindSpot(l.From, l.FromPin, false) is not { } a || FindSpot(l.To, l.ToPin, true) is not { } z) continue;
            for (int i = 1; i < 40; i++) { var d = OnWire(a.At, z.At, i / 40.0) - g; var q = d.X * d.X + d.Y * d.Y; if (q < near) { near = q; best = l; } }
        }
        return best;
    }
    Spot? FindSpot(string node, string pin, bool input) => Boxes().FirstOrDefault(b => b.Node.Id == node)?.Spots.FirstOrDefault(s => s.Input == input && s.Pin.Id == pin);

    string? Why(Spot a, Spot b)
    {
        if (a.Input == b.Input) return a.Node == b.Node ? "" : a.Input ? "Two inputs can't be joined. Drag to a dot on the right side of a node." : "Two outputs can't be joined. Drag to a dot on the left side of a node.";
        var (o, i) = a.Input ? (b, a) : (a, b);
        return graph.WhyNot(o.Node.Id, o.Pin.Id, i.Node.Id, i.Pin.Id);
    }
    bool CanJoin(Spot a, Spot b) => Why(a, b) == null;
    void Join(Spot a, Spot b) { var (o, i) = a.Input ? (b, a) : (a, b); graph.Connect(o.Node.Id, o.Pin.Id, i.Node.Id, i.Pin.Id); }

    // ---------------- pointer ----------------

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (gesture != Gesture.None) return;
        var at = e.GetPosition(this); var props = e.GetCurrentPoint(this).Properties;
        if (editorBox.IsVisible && editorBox.Bounds.Contains(at)) return;
        CloseEditors(); Focus(); HideTip();
        pressed = lastPointer = at; moved = false; mergeKey = null;
        e.Pointer.Capture(this); e.Handled = true;
        var g = ToGraph(at);
        if (props.IsRightButtonPressed || props.IsMiddleButtonPressed) { gesture = Gesture.Pan; rightButton = props.IsRightButtonPressed; return; }
        if (!props.IsLeftButtonPressed) return;
        bool add = (e.KeyModifiers & (KeyModifiers.Control | KeyModifiers.Shift)) != 0;

        if (SpotAt(g, 11) is { } spot)
        {
            // pulling on an input that is in use picks up the end of its wire
            if (spot.Input && graph.Into(spot.Node.Id, spot.Pin.Id) is { } l && FindSpot(l.From, l.FromPin, false) is { } source) { graph.Links.Remove(l); Refresh(); wireFrom = source; }
            else wireFrom = spot;
            gesture = Gesture.Wire; wireEnd = g; wireSnap = null; wireWhy = null; InvalidateVisual();
            return;
        }
        if (BoxAt(g) is { } b)
        {
            if (b.More is { } more && more.Contains(g)) { b.Node.Expanded = !b.Node.Expanded; Commit(); return; }
            if (!add && b.Fields.FirstOrDefault(f => !f.Wired && f.Pin.Field != FieldKind.None && f.Box.Contains(g)) is { } field)
            {
                if (!selection.Contains(b.Node.Id) || selection.Count > 1) Select(b.Node.Id);
                pressedField = field; gesture = Gesture.Field;
                double.TryParse(Shown(field.Node, field.Pin).Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out scrubFrom); scrubId++;
                return;
            }
            if (e.ClickCount == 2 && g.Y < b.Rect.Y + Layout.Header && b.Node.Type != "start") { gesture = Gesture.None; e.Pointer.Capture(null); Rename(b.Node); return; }
            if (add) { if (!selection.Remove(b.Node.Id)) selection.Add(b.Node.Id); selectedLink = null; SelectionChanged?.Invoke(); }
            else if (!selection.Contains(b.Node.Id)) Select(b.Node.Id);
            // what is touched comes to the front
            graph.Nodes.Remove(b.Node); graph.Nodes.Add(b.Node); stale = true;
            gesture = Gesture.Move; moveFrom = graph.Nodes.Where(n => selection.Contains(n.Id)).ToDictionary(n => n.Id, n => new Point(n.X, n.Y));
            InvalidateVisual();
            return;
        }
        if (LinkAt(g) is { } link) { Select(); selectedLink = link; InvalidateVisual(); return; }
        if (e.ClickCount == 2) { e.Pointer.Capture(null); ShowAddMenu(at); return; }
        boxBase = add ? selection.ToHashSet() : new(); if (!add) Select();
        gesture = Gesture.Box;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        var at = e.GetPosition(this); var g = ToGraph(at);
        var step = at - lastPointer; lastPointer = at;
        if (gesture == Gesture.None) { Hover(g); return; }
        if (!moved && Math.Abs(at.X - pressed.X) + Math.Abs(at.Y - pressed.Y) < 4) return;
        moved = true;
        switch (gesture)
        {
            case Gesture.Pan: pan += step; Cursor = new Cursor(StandardCursorType.SizeAll); break;
            case Gesture.Move:
                var by = (at - pressed) / zoom;
                foreach (var (id, from) in moveFrom) if (graph.Find(id) is { } n) { n.X = Math.Round(from.X + by.X); n.Y = Math.Round(from.Y + by.Y); }
                stale = true; break;
            case Gesture.Box:
                var a = ToGraph(pressed); var r = new Rect(new Point(Math.Min(a.X, g.X), Math.Min(a.Y, g.Y)), new Point(Math.Max(a.X, g.X), Math.Max(a.Y, g.Y)));
                boxSelect = r; selection.Clear(); selection.UnionWith(boxBase); selection.UnionWith(Boxes().Where(b => b.Rect.Intersects(r)).Select(b => b.Node.Id));
                break;
            case Gesture.Wire: wireEnd = g; (wireSnap, wireWhy) = Aim(g); break;
            case Gesture.Field when pressedField is { Pin.Field: FieldKind.Number } f:
                Cursor = new Cursor(StandardCursorType.SizeWestEast);
                SetValue(f.Node, f.Pin, Scrubbed(f.Pin, scrubFrom, at.X - pressed.X, e.KeyModifiers), "scrub" + scrubId);
                break;
        }
        InvalidateVisual();
    }

    /// <summary>The pin a wire would land on, or why it can't.</summary>
    (Spot?, string?) Aim(Point g)
    {
        if (wireFrom is not { } from) return (null, null);
        if (SpotAt(g, 18) is { } s && !(s.Node == from.Node && s.Pin.Id == from.Pin.Id && s.Input == from.Input)) return CanJoin(from, s) ? (s, null) : (null, Why(from, s) is { Length: > 0 } w ? w : null);
        // anywhere on a node counts as its first pin that fits, preferring free ones
        if (BoxAt(g) is { } b && b.Node != from.Node)
        {
            var fits = b.Spots.Where(x => x.Input != from.Input && CanJoin(from, x)).ToList();
            return fits.Count == 0 ? (null, "Nothing on this node fits.") : (fits.OrderBy(x => x.Input && graph.Into(b.Node.Id, x.Pin.Id) != null ? 1 : 0).ThenBy(x => Closeness(from.Pin, x.Pin)).First(), null);
        }
        return (null, null);
    }
    static int Closeness(PinDef a, PinDef b) => a.Type == b.Type ? 0 : b.Required || a.Required ? 1 : PinTypes.IsObject(a.Type) && b.Type == PinType.Object ? 2 : 3;

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        var done = gesture; gesture = Gesture.None; e.Pointer.Capture(null); Cursor = null;
        var g = ToGraph(e.GetPosition(this));
        switch (done)
        {
            case Gesture.Pan when !moved && rightButton: ContextMenuAt(e.GetPosition(this)); break;
            case Gesture.Move when moved: Commit(); break;
            case Gesture.Box: boxSelect = null; SelectionChanged?.Invoke(); break;
            case Gesture.Wire when wireFrom is { } from:
                var (target, _) = moved ? Aim(g) : (null, null);
                wireFrom = null; wireWhy = null; wireSnap = null;
                if (target != null) { Join(from, target); Commit(); }
                else if (moved && BoxAt(g) == null) { Commit(); ShowAddMenu(e.GetPosition(this), from); }
                else if (moved) Commit();
                else if (saved != graph.ToJson()) { graph = Kinema.Visual.Graph.FromJson(saved); Refresh(); } // only clicked: put the wire back
                break;
            case Gesture.Field when pressedField is { } f: if (!moved || f.Pin.Field != FieldKind.Number) EditField(f); break;
        }
        pressedField = null; InvalidateVisual();
    }

    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        base.OnPointerCaptureLost(e);
        if (gesture == Gesture.None) return;
        bool wire = gesture == Gesture.Wire;
        gesture = Gesture.None; wireFrom = null; wireSnap = null; wireWhy = null; boxSelect = null; pressedField = null; Cursor = null;
        if (wire) { graph = Kinema.Visual.Graph.FromJson(saved); Refresh(); } else Commit();
    }

    protected override void OnPointerExited(PointerEventArgs e) { base.OnPointerExited(e); HideTip(); hoverSpot = null; hoverField = null; hoverLink = null; hoverMore = null; InvalidateVisual(); }

    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        base.OnPointerWheelChanged(e);
        CloseEditors(); HideTip();
        if (e.KeyModifiers.HasFlag(KeyModifiers.Shift)) pan += new Vector((e.Delta.Y + e.Delta.X) * 60, 0);
        else ZoomAt(e.GetPosition(this), Math.Pow(1.15, e.Delta.Y));
        e.Handled = true; InvalidateVisual();
    }

    public void ZoomAt(Point at, double factor)
    {
        var g = ToGraph(at);
        zoom = Math.Clamp(zoom * factor, 0.15, 2.5);
        pan = new Vector(at.X - g.X * zoom, at.Y - g.Y * zoom);
        fitWhenSized = false; CloseEditors(); InvalidateVisual();
    }

    void Hover(Point g)
    {
        var spot = SpotAt(g, 11); var box = spot == null ? BoxAt(g) : null;
        var field = box?.Fields.FirstOrDefault(f => !f.Wired && f.Pin.Field != FieldKind.None && f.Box.Contains(g));
        var more = box?.More is { } m && m.Contains(g) ? box.Node : null;
        var link = spot == null && box == null ? LinkAt(g) : null;
        string? tip = spot != null ? $"{(spot.Pin.Label.Length > 0 ? spot.Pin.Label : spot.Pin.Type == PinType.Flow ? spot.Input ? "Runs after" : "Then" : "Result")} — {PinTypes.Name(spot.Pin.Type).ToLowerInvariant()}. {(spot.Input ? "Drag from here to find something to connect." : "Drag from here to connect.")}"
            : box != null && g.Y < box.Rect.Y + Layout.Header ? box.Node.Def!.Summary + (box.Node.Type == "start" ? "" : " Double-click to name it.") + (live.Contains(box.Node.Id) ? "" : "\nNot used yet: connect it to the steps after Start.")
            : field?.Pin.Field == FieldKind.Number ? "Click to type, or drag sideways to change." : null;
        Cursor = spot != null ? new Cursor(StandardCursorType.Cross) : more != null || field?.Pin.Field is FieldKind.Check or FieldKind.Choice or FieldKind.Color or FieldKind.Font ? new Cursor(StandardCursorType.Hand) : field?.Pin.Field == FieldKind.Number ? new Cursor(StandardCursorType.SizeWestEast) : field != null ? new Cursor(StandardCursorType.Ibeam) : null;
        if (tip != hoverTip) { HideTip(); hoverTip = tip; if (tip != null) tipTimer.Start(); }
        if (spot == hoverSpot && field?.Pin.Id == hoverField?.Pin.Id && field?.Node == hoverField?.Node && more == hoverMore && link == hoverLink) return;
        hoverSpot = spot; hoverField = field; hoverMore = more; hoverLink = link; InvalidateVisual();
    }
    void HideTip() { tipTimer.Stop(); if (tipShown) InvalidateVisual(); tipShown = false; hoverTip = null; }

    // ---------------- dragging numbers ----------------

    static readonly HashSet<string> Whole = new() { "layer", "sides", "points", "decimals", "columns", "every", "times", "index" };
    static string Scrubbed(PinDef p, double from, double pixels, KeyModifiers keys)
    {
        bool whole = Whole.Contains(p.Id);
        double per = whole ? 0.1 : p.Degrees || p.Id == "hue" || Math.Abs(from) >= 20 ? 1 : p.Label.Contains("0–1") || p.Id is "opacity" or "t" or "lag" ? 0.01 : 0.05;
        if (keys.HasFlag(KeyModifiers.Shift)) per /= 5;
        if (keys.HasFlag(KeyModifiers.Control)) per *= 10;
        double v = from + Math.Round(pixels) * per;
        if (p.Label.Contains("0–1") || p.Id is "opacity" or "lag") v = Math.Clamp(v, 0, 1);
        if (p.Id is "time" or "times" or "decimals" or "size" or "width" or "line") v = Math.Max(p.Id == "time" ? 0.05 : 0, v);
        if (p.Id is "sides" or "points") v = Math.Max(3, v);
        if (p.Id is "every" or "columns") v = Math.Max(1, v);
        return (whole ? Math.Round(v) : Math.Round(v, 2)).ToString("0.##", CultureInfo.InvariantCulture);
    }

    // ---------------- keyboard ----------------

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Handled || e.Source != this) return;
        bool ctrl = e.KeyModifiers == KeyModifiers.Control, none = e.KeyModifiers == KeyModifiers.None;
        e.Handled = true;
        if (e.Key is Key.Delete or Key.Back && none) DeleteSelected();
        else if (ctrl && e.Key == Key.Z) Undo();
        else if (ctrl && e.Key == Key.Y || e.Key == Key.Z && e.KeyModifiers == (KeyModifiers.Control | KeyModifiers.Shift)) Redo();
        else if (ctrl && e.Key == Key.A) Select(graph.Nodes.Select(n => n.Id).ToArray());
        else if (ctrl && e.Key == Key.C) _ = CopyAsync();
        else if (ctrl && e.Key == Key.X) _ = CutAsync();
        else if (ctrl && e.Key == Key.V) _ = PasteAsync();
        else if (ctrl && e.Key == Key.D) Duplicate();
        else if (none && e.Key == Key.Tab) ShowAddMenu(new Rect(Bounds.Size).Contains(lastPointer) && IsPointerOver ? lastPointer : new Point(Bounds.Width / 2 - 130, Bounds.Height / 4));
        else if (none && e.Key == Key.F) Fit(selection.Count > 0 ? selection : null);
        else if (none && e.Key == Key.Home) FitAll();
        else if (none && e.Key == Key.F2 && SelectedNode is { Type: not "start" } r) Rename(r);
        else if (none && e.Key == Key.Escape) Select();
        else if (selection.Count > 0 && none && e.Key is Key.Left or Key.Right or Key.Up or Key.Down && selection.Count > 0)
        {
            var (dx, dy) = e.Key switch { Key.Left => (-8, 0), Key.Right => (8, 0), Key.Up => (0, -8), _ => (0, 8) };
            foreach (var n in graph.Nodes.Where(n => selection.Contains(n.Id))) { n.X += dx; n.Y += dy; }
            Commit("nudge");
        }
        else e.Handled = false;
    }

    // ---------------- commands ----------------

    /// <summary>Deletes the selected nodes or wire. When a step goes, the steps around it are joined up again.</summary>
    public void DeleteSelected()
    {
        if (selectedLink is { } l) { graph.Links.Remove(l); selectedLink = null; Commit(); return; }
        foreach (var n in graph.Nodes.Where(n => selection.Contains(n.Id) && n.Type != "start").ToList())
        {
            var before = graph.Into(n.Id, "in"); var after = graph.FlowFrom(n.Id, "then");
            graph.Remove(n);
            if (before != null && after != null) graph.Connect(before.From, before.FromPin, after.To, after.ToPin);
        }
        selection.RemoveWhere(id => graph.Find(id) == null);
        Commit(); SelectionChanged?.Invoke();
    }

    sealed record Copied(List<Node> Nodes, List<Link> Links);
    const string ClipMark = "kinema-nodes:";

    string? CopyText()
    {
        var nodes = graph.Nodes.Where(n => selection.Contains(n.Id) && n.Type != "start").ToList();
        if (nodes.Count == 0) return null;
        var ids = nodes.Select(n => n.Id).ToHashSet();
        return ClipMark + JsonSerializer.Serialize(new Copied(nodes, graph.Links.Where(l => ids.Contains(l.From) && ids.Contains(l.To)).ToList()));
    }

    void PasteText(string text, Vector by)
    {
        if (!text.StartsWith(ClipMark)) return;
        Copied? clip; try { clip = JsonSerializer.Deserialize<Copied>(text[ClipMark.Length..]); } catch (JsonException) { return; }
        if (clip == null) return;
        var ids = new Dictionary<string, string>();
        foreach (var n in clip.Nodes.Where(n => n.Def != null && n.Type != "start"))
        {
            var c = graph.Add(n.Type, n.X + by.X, n.Y + by.Y, n.Values.Select(v => (v.Key, v.Value)).ToArray());
            c.Expanded = n.Expanded; c.Name = n.Name; ids[n.Id] = c.Id;
        }
        foreach (var l in clip.Links) if (ids.TryGetValue(l.From, out var f) && ids.TryGetValue(l.To, out var t)) graph.Links.Add(new Link(f, l.FromPin, t, l.ToPin));
        Select(ids.Values.ToArray()); Commit();
    }

    public async Task CopyAsync() { if (CopyText() is { } t && TopLevel.GetTopLevel(this)?.Clipboard is { } c) await c.SetTextAsync(t); }
    public async Task CutAsync() { await CopyAsync(); if (selection.Count > 0) DeleteSelected(); }
    public async Task PasteAsync() { if (TopLevel.GetTopLevel(this)?.Clipboard is { } c && await c.TryGetTextAsync() is { } t) PasteText(t, new Vector(30, 30)); }
    public void Duplicate() { if (CopyText() is { } t) PasteText(t, new Vector(30, 30)); }
    public void Tidy() { Layout.Arrange(graph); Commit(); fitWhenSized = false; Fit(); }

    /// <summary>
    /// Adds a node, joined up where that is obvious: to the wire being dragged; or after the selected step;
    /// or, with an object selected, as the last step working on that object.
    /// </summary>
    public Node AddNode(string type, Point at, (string node, string pin, bool input)? wire = null)
    {
        var chosen = SelectedNode;
        var n = graph.Add(type, Math.Round(at.X), Math.Round(at.Y));
        var def = n.Def!;
        if (wire is { } w && FindPin(w) is { } from)
        {
            var pins = (w.input ? graph.OutputsOf(n) : graph.InputsOf(n)).OrderBy(p => Closeness(from, p));
            foreach (var p in pins) if (w.input ? graph.Connect(n.Id, p.Id, w.node, w.pin) : graph.Connect(w.node, w.pin, n.Id, p.Id)) break;
            // dropped from a step's right side: line the new node up with the wire
            if (w.input) n.X -= Layout.WidthOf(n); n.Y -= Layout.Header / 2;
        }
        else if (def.IsStep && chosen is { Def: { } c })
        {
            var step = c.IsStep ? chosen : LastStep();
            if (!c.IsStep)
                foreach (var p in graph.InputsOf(n).Where(p => p.Type != PinType.Flow).OrderBy(p => p.Required ? 0 : 1))
                    if (c.Outputs.Count > 0 && PinTypes.IsObject(c.Outputs[0].Type) && PinTypes.IsObject(p.Type) && graph.Connect(chosen.Id, c.Outputs[0].Id, n.Id, p.Id)) break;
            if (step != null && graph.Output(step, "then") != null)
            {
                var next = graph.FlowFrom(step.Id, "then");
                graph.Connect(step.Id, "then", n.Id, "in");
                if (next != null && graph.Output(n, "then") != null) graph.Connect(n.Id, "then", next.To, next.ToPin);
                if (next == null) { n.X = step.X + Layout.WidthOf(step) + 60; n.Y = step.Y; MakeRoom(n); }
            }
        }
        Commit(); Select(n.Id);
        return n;
    }

    PinDef? FindPin((string node, string pin, bool input) w) => graph.Find(w.node) is { } n ? w.input ? graph.Input(n, w.pin) : graph.Output(n, w.pin) : null;

    /// <summary>The end of the main chain of steps.</summary>
    Node? LastStep()
    {
        var n = graph.Start; var seen = new HashSet<string>();
        while (n != null && seen.Add(n.Id) && graph.FlowFrom(n.Id, "then") is { } l) n = graph.Find(l.To);
        return n;
    }

    void MakeRoom(Node n)
    {
        for (bool hit = true; hit;)
        {
            hit = false; var r = new Rect(n.X, n.Y, Layout.WidthOf(n), Layout.HeightOf(graph, n)).Inflate(10);
            foreach (var o in graph.Nodes) if (o != n && r.Intersects(new Rect(o.X, o.Y, Layout.WidthOf(o), Layout.HeightOf(graph, o)))) { n.Y = o.Y + Layout.HeightOf(graph, o) + 24; hit = true; break; }
        }
    }
}
