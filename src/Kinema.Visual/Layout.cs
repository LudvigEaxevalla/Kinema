namespace Kinema.Visual;

/// <summary>Node measurements shared by the editor and the tidy-up command, so both agree on where things are.</summary>
public static class Layout
{
    public const double Header = 30, Row = 28, Tall = 72, Foot = 8;

    public static double WidthOf(Node n) => n.Def!.Inputs.Any(p => p.Field is FieldKind.Code or FieldKind.Lines or FieldKind.Formula) || n.Type is "math" ? 250 : n.Def.Inputs.All(p => p.Type == PinType.Flow) ? 150 : 220;

    /// <summary>Inputs that get a row: everything except the step-in pin, and rarely used ones only when asked for or in use.</summary>
    public static List<PinDef> Rows(Graph g, Node n) => g.InputsOf(n).Where(p => p.Type != PinType.Flow && (!p.Advanced || n.Expanded || g.Into(n.Id, p.Id) != null || n.Values.TryGetValue(p.Id, out var v) && v != p.Default)).ToList();
    /// <summary>Outputs that get a row of their own. A lone step-out or result sits in the title bar.</summary>
    public static List<PinDef> OutRows(Graph g, Node n) { var o = g.OutputsOf(n); return o.Where(p => p != o[0] || p.Label.Length > 0).ToList(); }

    public static double RowHeight(PinDef p) => p.Field is FieldKind.Code or FieldKind.Lines ? Tall : Row;
    public static bool HasMore(Graph g, Node n) => n.Def!.Inputs.Any(p => p.Advanced);
    public static double HeightOf(Graph g, Node n) => Header + Rows(g, n).Sum(RowHeight) + OutRows(g, n).Count * Row + (HasMore(g, n) ? 22 : 0) + Foot;

    /// <summary>Places steps left to right in the order they run, with whatever feeds them underneath.</summary>
    public static void Arrange(Graph g)
    {
        const double gapX = 60, gapY = 26;
        var placed = new List<(double x, double y, double w, double h)>(); var done = new HashSet<string>();

        void Put(Node n, double x, double y)
        {
            double w = WidthOf(n), h = HeightOf(g, n);
            // slide down until there is room
            for (bool moved = true; moved;)
            {
                moved = false;
                foreach (var r in placed)
                    if (x < r.x + r.w + 20 && x + w + 20 > r.x && y < r.y + r.h + gapY && y + h + gapY > r.y) { y = r.y + r.h + gapY; moved = true; }
            }
            n.X = Math.Round(x); n.Y = Math.Round(y); placed.Add((n.X, n.Y, w, h)); done.Add(n.Id);
        }

        void Feeders(Node n, double below)
        {
            foreach (var pin in g.InputsOf(n))
                if (g.Into(n.Id, pin.Id) is { } l && g.Find(l.From) is { } s && !s.Def!.IsStep && !done.Contains(s.Id))
                {
                    Put(s, n.X - WidthOf(s) - gapX * 0.7, below);
                    Feeders(s, s.Y);
                }
        }

        double Chain(Node? n, double x, double y)
        {
            while (n != null && !done.Contains(n.Id))
            {
                var here = n;
                // leave room on the left for things that plug into this step
                if (g.Links.Any(l => l.To == here.Id && g.Find(l.From) is { } s && !s.Def!.IsStep && !done.Contains(s.Id))) x += 40;
                Put(n, x, y);
                Feeders(n, n.Y + HeightOf(g, n) + gapY);
                double right = n.X + WidthOf(n) + gapX;
                var bodies = g.OutputsOf(n).Where(p => p.Type == PinType.Flow && p.Id != "then").ToList();
                foreach (var b in bodies)
                    if (g.FlowFrom(n.Id, b.Id) is { } l)
                    {
                        double bottom = placed.Where(r => r.x + r.w > here.X && r.x < right + 900).Max(r => r.y + r.h);
                        right = Math.Max(right, Chain(g.Find(l.To), n.X + WidthOf(n) + gapX, b == bodies[0] ? n.Y + HeightOf(g, n) * 0.5 : bottom + gapY));
                    }
                x = right;
                n = g.FlowFrom(n.Id, "then") is { } next ? g.Find(next.To) : null;
            }
            return x;
        }

        if (g.Start is { } start) Chain(start, 0, 0);
        double free = placed.Count == 0 ? 0 : placed.Max(r => r.y + r.h) + 80;
        foreach (var n in g.Nodes.Where(n => n.Def!.IsStep && !done.Contains(n.Id) && g.Into(n.Id, "in") == null).ToList()) Chain(n, 0, free);
        double fx = 0;
        free = placed.Count == 0 ? 0 : placed.Max(r => r.y + r.h) + 60;
        foreach (var n in g.Nodes.Where(n => !done.Contains(n.Id)).ToList()) { Put(n, fx, free); fx += WidthOf(n) + gapX; }
    }
}
