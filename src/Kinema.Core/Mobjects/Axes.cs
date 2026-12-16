using System.Globalization;

namespace Kinema;

/// <summary>A number line with ticks and optional numbers.</summary>
public class NumberLine : Mobject
{
    readonly double min, max;
    public NumberLine(double min = -6, double max = 6, double step = 1, double length = 12, Color? color = null, bool numbers = false,
                      bool ticks = true, double fontSize = 24, bool tip = false, int decimals = 0, bool vertical = false, IEnumerable<double>? exclude = null)
    {
        this.min = min; this.max = max;
        var c = color ?? Palette.LightGray;
        StrokeColor = c; FillColor = c; StrokeWidth = 2;
        Vec2 dir = vertical ? new Vec2(0, 1) : new Vec2(1, 0), normal = dir.Perpendicular();
        var a = dir * (-length / 2); var b = dir * (length / 2);
        Vec2 At(double x) => Vec2.Lerp(a, b, (x - min) / (max - min));
        Path = PathBuilder.Polyline(new[] { a, tip ? b + dir * 0.25 : b }, false);
        Anchors = new[] { a, b };
        var skip = new HashSet<double>(exclude ?? Array.Empty<double>());
        if (step > 0)
        {
            for (double x = Math.Ceiling(min / step - 1e-9) * step; x <= max + 1e-9; x += step)
            {
                var xr = Math.Round(x, 10);
                var p = At(xr);
                if (ticks) children.Add(new Line(p - normal * 0.1, p + normal * 0.1, c) { StrokeWidth = 2 });
                if (numbers && !skip.Contains(xr))
                {
                    var s = xr.ToString("F" + decimals, CultureInfo.InvariantCulture);
                    var label = new MathTex(s, fontSize, c);
                    if (vertical) label.NextTo(p, new Vec2(-1, 0), 0.2); else label.NextTo(p, new Vec2(0, -1), 0.2);
                    if (!vertical && xr < 0) label.Shift(new Vec2(-label.Width * 0.12, 0)); // keep the digits under the tick, not the minus
                    children.Add(label);
                }
            }
        }
        if (tip)
        {
            var end = b + dir * 0.25; var back = end - dir * 0.25; var n = normal * 0.1;
            children.Add(new Mobject { Path = PathBuilder.Polyline(new[] { end, back + n, back - n }, true), FillColor = c, FillOpacity = 1, StrokeWidth = 0 });
        }
    }
    /// <summary>Scene point for a number on this line.</summary>
    public Vec2 NumberToPoint(double x) => Vec2.Lerp(Anchors[0], Anchors[1], (x - min) / (max - min));
    /// <summary>Nearest number on the line for a scene point.</summary>
    public double PointToNumber(Vec2 p)
    {
        var d = Anchors[1] - Anchors[0];
        return min + (max - min) * Vec2.Dot(p - Anchors[0], d) / Vec2.Dot(d, d);
    }
}

/// <summary>A function graph created by <see cref="Axes.Plot"/>. Remembers its function for areas and tangents.</summary>
public class PlotGraph : Shape
{
    public Func<double, double> Function { get; }
    internal PlotGraph(VPath path, Func<double, double> f, Color color) { Function = f; Init(path, color, null, color); }
}

/// <summary>A pair of coordinate axes. Map graph coordinates to scene points with <see cref="C2P(double, double)"/>, plot with <see cref="Plot"/>.</summary>
public class Axes : Mobject
{
    protected readonly double xMin, xMax, xStep, yMin, yMax, yStep;
    int xAxisIndex, yAxisIndex;

    /// <param name="x">(min, max, step) for the x axis.</param>
    /// <param name="y">(min, max, step) for the y axis.</param>
    /// <param name="width">Width in scene units.</param>
    /// <param name="height">Height in scene units.</param>
    /// <param name="numbers">Show numbers along the axes.</param>
    public Axes((double min, double max, double step)? x = null, (double min, double max, double step)? y = null,
                double width = 10, double height = 6, Color? color = null, bool numbers = false, bool tips = true, double fontSize = 24)
    {
        (xMin, xMax, xStep) = x ?? (-5, 5, 1);
        (yMin, yMax, yStep) = y ?? (-3, 3, 1);
        if (xMax <= xMin || yMax <= yMin) throw new ArgumentException("Axis ranges need max > min.");
        var c = color ?? Palette.LightGray;
        StrokeColor = c; FillColor = c;
        double sx = width / (xMax - xMin), sy = height / (yMax - yMin);
        double mx = (xMin + xMax) / 2, my = (yMin + yMax) / 2;
        Vec2 P(double a, double b) => new((a - mx) * sx, (b - my) * sy);
        double x0 = Math.Clamp(0, xMin, xMax), y0 = Math.Clamp(0, yMin, yMax);
        var xAxis = new NumberLine(xMin, xMax, xStep, width, c, numbers, true, fontSize, tips, Decimals(xStep), false, new[] { x0 });
        xAxis.Shift(new Vec2(0, P(0, y0).Y));
        var yAxis = new NumberLine(yMin, yMax, yStep, height, c, numbers, true, fontSize, tips, Decimals(yStep), true, new[] { y0 });
        yAxis.Shift(new Vec2(P(x0, 0).X, 0));
        xAxisIndex = children.Count; children.Add(xAxis);
        yAxisIndex = children.Count; children.Add(yAxis);
        Anchors = new[] { P(0, 0), P(1, 0), P(0, 1) };
    }

    static int Decimals(double step) => step >= 1 || step <= 0 ? 0 : (int)Math.Ceiling(-Math.Log10(step) - 1e-9);

    internal void InsertBackground(IEnumerable<Mobject> items)
    {
        var list = items.ToList();
        children.InsertRange(0, list);
        xAxisIndex += list.Count; yAxisIndex += list.Count;
    }

    public NumberLine XAxis => (NumberLine)children[xAxisIndex];
    public NumberLine YAxis => (NumberLine)children[yAxisIndex];
    public (double Min, double Max) XRange => (xMin, xMax);
    public (double Min, double Max) YRange => (yMin, yMax);

    /// <summary>Coordinates → scene point. (Short for CoordsToPoint.)</summary>
    public Vec2 C2P(double x, double y) => Anchors[0] + (Anchors[1] - Anchors[0]) * x + (Anchors[2] - Anchors[0]) * y;
    /// <summary>Coordinates → scene point.</summary>
    public Vec2 C2P(Vec2 coords) => C2P(coords.X, coords.Y);
    /// <summary>Scene point → coordinates. (Short for PointToCoords.)</summary>
    public Vec2 P2C(Vec2 p)
    {
        Vec2 o = Anchors[0], u = Anchors[1] - o, v = Anchors[2] - o, d = p - o;
        var det = Vec2.Cross(u, v);
        return new Vec2(Vec2.Cross(d, v) / det, Vec2.Cross(u, d) / det);
    }

    /// <summary>Plots y = f(x) on these axes. Parts far outside the y range are skipped.</summary>
    public PlotGraph Plot(Func<double, double> f, double? xFrom = null, double? xTo = null, Color? color = null, int samples = 240)
    {
        double span = yMax - yMin;
        var raw = Curves.Sample(t => new Vec2(t, f(t)), xFrom ?? xMin, xTo ?? xMax, samples, p => p.Y >= yMin - span && p.Y <= yMax + span);
        return new PlotGraph(raw.Map(C2P), f, color ?? Palette.Yellow);
    }

    /// <summary>Plots a parametric curve given in graph coordinates.</summary>
    public Mobject PlotParametric(Func<double, Vec2> f, double tFrom = 0, double tTo = 2 * Math.PI, Color? color = null, int samples = 240)
    {
        var raw = Curves.Sample(f, tFrom, tTo, samples, null);
        var c = color ?? Palette.Yellow;
        return new Mobject { Path = raw.Map(C2P), StrokeColor = c, FillColor = c };
    }

    /// <summary>The filled region between f and the x axis (or g) from x = <paramref name="from"/> to <paramref name="to"/>.</summary>
    public Mobject Area(Func<double, double> f, double from, double to, Color? color = null, double opacity = 0.4, Func<double, double>? g = null, int samples = 120)
    {
        var pts = new List<Vec2>();
        for (int i = 0; i <= samples; i++) { var x = from + (to - from) * i / samples; pts.Add(C2P(x, f(x))); }
        for (int i = samples; i >= 0; i--) { var x = from + (to - from) * i / samples; pts.Add(C2P(x, g?.Invoke(x) ?? 0)); }
        var c = color ?? Palette.Blue;
        return new Mobject { Path = PathBuilder.Polyline(pts, true), FillColor = c, FillOpacity = opacity, StrokeWidth = 0, StrokeColor = c };
    }
    /// <inheritdoc cref="Area(Func{double, double}, double, double, Color?, double, Func{double, double}?, int)"/>
    public Mobject Area(PlotGraph graph, double from, double to, Color? color = null, double opacity = 0.4) => Area(graph.Function, from, to, color, opacity);

    /// <summary>Rectangles approximating the area under f (a Riemann sum).</summary>
    public Group RiemannRectangles(Func<double, double> f, double from, double to, double dx = 0.5, Color? color = null, double opacity = 0.6, string sample = "left")
    {
        var g = new Group(); var cols = Color.Gradient(Math.Max(1, (int)Math.Round((to - from) / dx)), color ?? Palette.Blue, Palette.Green);
        int i = 0;
        for (double x = from; x < to - 1e-9; x += dx, i++)
        {
            var sx = sample switch { "right" => x + dx, "mid" or "middle" => x + dx / 2, _ => x };
            var y = f(sx);
            var corners = new[] { C2P(x, 0), C2P(x + dx, 0), C2P(x + dx, y), C2P(x, y) };
            var c = cols[Math.Min(i, cols.Length - 1)];
            g.Add(new Polygon(corners, Palette.Black, c) { FillOpacity = opacity, StrokeWidth = 1 });
        }
        return g;
    }

    /// <summary>A dot at graph coordinates (x, y).</summary>
    public Dot DotAt(double x, double y, Color? color = null, double radius = 0.08) => new(C2P(x, y), radius, color);
    /// <summary>A dashed line from the x axis up (or down) to the point (x, y).</summary>
    public DashedLine VerticalLine(double x, double y, Color? color = null) => new(C2P(x, 0), C2P(x, y), color ?? Palette.LightGray);
    /// <summary>A dashed line from the y axis across to the point (x, y).</summary>
    public DashedLine HorizontalLine(double x, double y, Color? color = null) => new(C2P(0, y), C2P(x, y), color ?? Palette.LightGray);
    /// <summary>The tangent line to f at x, of a given length in scene units.</summary>
    public Line TangentLine(Func<double, double> f, double x, double length = 4, Color? color = null)
    {
        const double h = 1e-4;
        var p = C2P(x, f(x)); var q = C2P(x + h, f(x + h));
        var d = (q - p).Normalized() * (length / 2);
        return new Line(p - d, p + d, color ?? Palette.Pink);
    }
    /// <summary>Axis labels placed at the ends of the axes (MathTex).</summary>
    public Group AxisLabels(string x = "x", string y = "y", double fontSize = 36)
    {
        var lx = new MathTex(x, fontSize).NextTo(XAxis.NumberToPoint(xMax), new Vec2(1, -1), 0.15);
        var ly = new MathTex(y, fontSize).NextTo(YAxis.NumberToPoint(yMax), new Vec2(1, 1), 0.15);
        return new Group(lx, ly);
    }
}

/// <summary>Axes with a background grid covering the screen, one unit per scene unit by default.</summary>
public class NumberPlane : Axes
{
    public NumberPlane((double min, double max, double step)? x = null, (double min, double max, double step)? y = null,
                       double? width = null, double? height = null, Color? gridColor = null, bool numbers = false)
        : base(x ?? (-8, 8, 1), y ?? (-5, 5, 1), width ?? Span(x, 16), height ?? Span(y, 10), Palette.White, numbers, false)
    {
        var gc = gridColor ?? Palette.Blue;
        var grid = new List<Mobject>();
        for (double gx = Math.Ceiling(xMin / xStep) * xStep; gx <= xMax + 1e-9; gx += xStep)
            if (Math.Abs(gx) > 1e-9) grid.Add(new Line(C2P(gx, yMin), C2P(gx, yMax), gc) { StrokeWidth = 1.5, StrokeOpacity = 0.45 });
        for (double gy = Math.Ceiling(yMin / yStep) * yStep; gy <= yMax + 1e-9; gy += yStep)
            if (Math.Abs(gy) > 1e-9) grid.Add(new Line(C2P(xMin, gy), C2P(xMax, gy), gc) { StrokeWidth = 1.5, StrokeOpacity = 0.45 });
        InsertBackground(grid);
        foreach (var t in XAxis.Children.Concat(YAxis.Children)) if (t is Line) t.StrokeOpacity = 0; // planes have no tick marks
    }
    static double Span((double min, double max, double step)? r, double fallback) => r is { } v ? v.max - v.min : fallback;
}
