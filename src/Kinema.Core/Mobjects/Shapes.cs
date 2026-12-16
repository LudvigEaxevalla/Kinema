namespace Kinema;

/// <summary>A container that groups objects so they can be moved, styled and animated together.</summary>
public class Group : Mobject
{
    public Group(params Mobject[] items) { children.AddRange(items); }
    public Group(IEnumerable<Mobject> items) { children.AddRange(items); }
}

/// <summary>Same as <see cref="Group"/> (name kept for people coming from manim).</summary>
public class VGroup : Group
{
    public VGroup(params Mobject[] items) : base(items) { }
    public VGroup(IEnumerable<Mobject> items) : base(items) { }
}

/// <summary>Common base for simple outlined shapes.</summary>
public abstract class Shape : Mobject
{
    protected void Init(VPath path, Color? color, Color? fill, Color defaultColor)
    {
        Path = path;
        StrokeColor = color ?? defaultColor;
        FillColor = fill ?? StrokeColor;
        FillOpacity = fill.HasValue ? 1 : 0;
    }
}

/// <summary>A circle centred at the origin. <c>new Circle(1.5, Blue)</c></summary>
public class Circle : Shape
{
    public Circle(double radius = 1, Color? color = null, Color? fill = null) =>
        Init(new PathBuilder().ArcTo(Vec2.Zero, radius, 0, 2 * Math.PI).Close().Build(), color, fill, Palette.Red);
    /// <summary>The point on the circle at an angle (radians, 0 = right).</summary>
    public Vec2 PointAtAngle(double angle) => Center + Vec2.Polar(Width / 2, angle);
    public double Radius => Width / 2;
}

/// <summary>An ellipse centred at the origin.</summary>
public class Ellipse : Shape
{
    public Ellipse(double width = 2, double height = 1, Color? color = null, Color? fill = null)
    {
        Init(new PathBuilder().ArcTo(Vec2.Zero, 1, 0, 2 * Math.PI).Close().Build().Map(p => new Vec2(p.X * width / 2, p.Y * height / 2)), color, fill, Palette.White);
    }
}

/// <summary>A small filled circle, usually marking a point.</summary>
public class Dot : Shape
{
    public Dot(Vec2? point = null, double radius = 0.08, Color? color = null)
    {
        var c = color ?? Palette.White;
        Init(new PathBuilder().ArcTo(point ?? Vec2.Zero, radius, 0, 2 * Math.PI).Close().Build(), c, c, c);
        StrokeWidth = 0;
    }
}

/// <summary>An open circular arc. Angles in radians, counter-clockwise from +X.</summary>
public class Arc : Shape
{
    public Arc(double radius = 1, double startAngle = 0, double angle = Math.PI / 2, Color? color = null, Vec2? center = null) =>
        Init(new PathBuilder().ArcTo(center ?? Vec2.Zero, radius, startAngle, angle).Build(), color, null, Palette.White);
}

/// <summary>A pie slice (wedge), filled by default.</summary>
public class Sector : Shape
{
    public Sector(double radius = 1, double startAngle = 0, double angle = Math.PI / 2, Color? color = null, double innerRadius = 0)
    {
        var b = new PathBuilder();
        if (innerRadius <= 0) { b.MoveTo(Vec2.Zero); b.ArcTo(Vec2.Zero, radius, startAngle, angle); }
        else { b.ArcTo(Vec2.Zero, radius, startAngle, angle); b.ArcTo(Vec2.Zero, innerRadius, startAngle + angle, -angle); }
        var c = color ?? Palette.Blue;
        Init(b.Close().Build(), c, c, c);
        FillOpacity = 0.8;
    }
}

/// <summary>A ring between two radii.</summary>
public class Annulus : Shape
{
    public Annulus(double innerRadius = 0.5, double outerRadius = 1, Color? color = null)
    {
        var outer = new PathBuilder().ArcTo(Vec2.Zero, outerRadius, 0, 2 * Math.PI).Close().Build();
        var inner = new PathBuilder().ArcTo(Vec2.Zero, innerRadius, 0, -2 * Math.PI).Close().Build();
        var c = color ?? Palette.Blue;
        Init(VPath.Concat(new[] { outer, inner }), c, c, c);
        FillOpacity = 0.8;
    }
}

/// <summary>An axis-aligned rectangle centred at the origin.</summary>
public class Rectangle : Shape
{
    public Rectangle(double width = 4, double height = 2, Color? color = null, Color? fill = null)
    {
        double w = width / 2, h = height / 2;
        Init(PathBuilder.Polyline(new Vec2[] { new(-w, h), new(w, h), new(w, -h), new(-w, -h) }, true), color, fill, Palette.White);
    }
}

/// <summary>A square centred at the origin.</summary>
public class Square : Rectangle
{
    public Square(double side = 2, Color? color = null, Color? fill = null) : base(side, side, color, fill) { }
}

/// <summary>A rectangle with rounded corners.</summary>
public class RoundedRectangle : Shape
{
    public RoundedRectangle(double width = 4, double height = 2, double cornerRadius = 0.3, Color? color = null, Color? fill = null)
    {
        double w = width / 2, h = height / 2, r = Math.Min(cornerRadius, Math.Min(w, h));
        var b = new PathBuilder();
        b.ArcTo(new Vec2(w - r, h - r), r, 0, Math.PI / 2);
        b.ArcTo(new Vec2(-w + r, h - r), r, Math.PI / 2, Math.PI / 2);
        b.ArcTo(new Vec2(-w + r, -h + r), r, Math.PI, Math.PI / 2);
        b.ArcTo(new Vec2(w - r, -h + r), r, 1.5 * Math.PI, Math.PI / 2);
        Init(b.Close().Build(), color, fill, Palette.White);
    }
}

/// <summary>A closed shape through the given corner points.</summary>
public class Polygon : Shape
{
    public Polygon(params Vec2[] points) => Init(PathBuilder.Polyline(points, true), null, null, Palette.Blue);
    public Polygon(IEnumerable<Vec2> points, Color? color = null, Color? fill = null) => Init(PathBuilder.Polyline(points.ToList(), true), color, fill, Palette.Blue);
    /// <summary>Corners of a regular n-gon.</summary>
    internal static Vec2[] Regular(int n, double radius, double startAngle) =>
        Enumerable.Range(0, n).Select(i => Vec2.Polar(radius, startAngle + 2 * Math.PI * i / n)).ToArray();
}

/// <summary>A polygon with equal sides. The first corner points up.</summary>
public class RegularPolygon : Polygon
{
    public RegularPolygon(int sides = 6, double radius = 1, Color? color = null, Color? fill = null)
        : base(Regular(Math.Max(3, sides), radius, Math.PI / 2), color, fill) { }
}

/// <summary>An equilateral triangle pointing up.</summary>
public class Triangle : RegularPolygon
{
    public Triangle(double radius = 1, Color? color = null, Color? fill = null) : base(3, radius, color, fill) { }
}

/// <summary>A star with <paramref name="points"/> points.</summary>
public class Star : Polygon
{
    public Star(int points = 5, double outerRadius = 1, double innerRadius = 0.4, Color? color = null, Color? fill = null)
        : base(Enumerable.Range(0, points * 2).Select(i => Vec2.Polar(i % 2 == 0 ? outerRadius : innerRadius, Math.PI / 2 + Math.PI * i / points)), color ?? Palette.Yellow, fill) { }
}

/// <summary>A straight line segment.</summary>
public class Line : Shape
{
    public Line(Vec2 start, Vec2 end, Color? color = null) => Init(PathBuilder.Polyline(new[] { start, end }, false), color, null, Palette.White);
    /// <summary>Length of the line.</summary>
    public double Length => (End - Start).Length;
    /// <summary>Unit direction from start to end.</summary>
    public Vec2 Direction => (End - Start).Normalized();
    /// <summary>Angle of the line in radians.</summary>
    public double Angle => (End - Start).Angle;
}

/// <summary>A dashed straight line.</summary>
public class DashedLine : Line
{
    public DashedLine(Vec2 start, Vec2 end, Color? color = null, double dashLength = 0.15) : base(start, end, color) { DashLength = dashLength; }
}

/// <summary>A line with an arrow head at the end.</summary>
public class Arrow : Mobject
{
    public Arrow(Vec2 start, Vec2 end, Color? color = null, double tipSize = 0.25, double buff = 0, bool doubleEnded = false)
    {
        var c = color ?? Palette.White;
        var dir = (end - start).Normalized();
        start += dir * buff; end -= dir * buff;
        var len = (end - start).Length;
        tipSize = Math.Min(tipSize, len * (doubleEnded ? 0.45 : 0.9));
        var shaftStart = doubleEnded ? start + dir * tipSize * 0.8 : start;
        Path = PathBuilder.Polyline(new[] { shaftStart, end - dir * tipSize * 0.8 }, false);
        StrokeColor = c; FillColor = c;
        children.Add(Tip(end, dir, tipSize, c));
        if (doubleEnded) children.Add(Tip(start, -dir, tipSize, c));
    }
    static Mobject Tip(Vec2 at, Vec2 dir, double size, Color c)
    {
        var n = dir.Perpendicular() * size * 0.5;
        var back = at - dir * size;
        return new Mobject { Path = PathBuilder.Polyline(new[] { at, back + n, back - n }, true), FillColor = c, FillOpacity = 1, StrokeColor = c, StrokeWidth = 0 };
    }
    /// <summary>The arrow head.</summary>
    public Mobject TipShape => children[0];
}

/// <summary>An arrow from the origin (or <paramref name="from"/>) pointing along a vector.</summary>
public class Vector : Arrow
{
    public Vector(Vec2 direction, Color? color = null, Vec2? from = null) : base(from ?? Vec2.Zero, (from ?? Vec2.Zero) + direction, color ?? Palette.Yellow) { }
}

/// <summary>A line with arrow heads at both ends.</summary>
public class DoubleArrow : Arrow
{
    public DoubleArrow(Vec2 start, Vec2 end, Color? color = null, double tipSize = 0.25) : base(start, end, color, tipSize, 0, true) { }
}

/// <summary>A rectangle drawn around another object.</summary>
public class SurroundingRectangle : RoundedRectangle
{
    public SurroundingRectangle(Mobject target, Color? color = null, double buff = 0.2, double cornerRadius = 0.05)
        : base(target.Width + 2 * buff, target.Height + 2 * buff, cornerRadius, color ?? Palette.Yellow)
    { this.MoveTo(target.Center); }
}

/// <summary>A curly brace next to an object (below by default). Use <see cref="Label"/> to put text beside it.</summary>
public class Brace : Mobject
{
    readonly Vec2 dir;
    public Brace(Mobject target, Vec2? direction = null, double buff = 0.15, Color? color = null)
    {
        dir = (direction ?? new Vec2(0, -1)).Normalized();
        var perp = dir.Perpendicular();
        double lo = double.MaxValue, hi = double.MinValue, far = double.MinValue;
        foreach (var leaf in target.Family()) foreach (var sp in leaf.Path.SubPaths) foreach (var p in sp.Points)
        {
            var u = Vec2.Dot(p, perp); lo = Math.Min(lo, u); hi = Math.Max(hi, u); far = Math.Max(far, Vec2.Dot(p, dir));
        }
        if (lo > hi) { lo = -1; hi = 1; far = 0; }
        double w = hi - lo, r = Math.Min(0.18, w / 6);
        // a brace lying along X, opening upward, tip pointing down, then rotated into place
        var b = new PathBuilder().MoveTo(new Vec2(-w / 2, 0))
            .CubicTo(new Vec2(-w / 2, -r * 0.6), new Vec2(-w / 2 + r * 0.4, -r), new Vec2(-w / 2 + r, -r))
            .LineTo(new Vec2(-r, -r))
            .CubicTo(new Vec2(-r * 0.4, -r), new Vec2(0, -r * 1.4), new Vec2(0, -r * 2))
            .CubicTo(new Vec2(0, -r * 1.4), new Vec2(r * 0.4, -r), new Vec2(r, -r))
            .LineTo(new Vec2(w / 2 - r, -r))
            .CubicTo(new Vec2(w / 2 - r * 0.4, -r), new Vec2(w / 2, -r * 0.6), new Vec2(w / 2, 0));
        var angle = dir.Angle + Math.PI / 2;
        var origin = perp * ((lo + hi) / 2) + dir * (far + buff);
        Path = b.Build().Map(p => p.Rotate(angle) + origin);
        StrokeColor = color ?? Palette.White; StrokeWidth = 3;
        Anchors = new[] { origin + dir * (2 * r) };
    }
    /// <summary>The tip point of the brace.</summary>
    public Vec2 Tip => Anchors[0];
    /// <summary>Creates a text label placed just beyond the brace tip.</summary>
    public Text Label(string text, double fontSize = 36, Color? color = null)
    {
        var t = new Text(text, fontSize, color);
        t.NextTo(Tip, dir, 0.15);
        return t;
    }
    /// <summary>Creates a MathTex label placed just beyond the brace tip.</summary>
    public MathTex MathLabel(string tex, double fontSize = 40, Color? color = null)
    {
        var t = new MathTex(tex, fontSize, color);
        t.NextTo(Tip, dir, 0.15);
        return t;
    }
}

/// <summary>The graph y = f(x) drawn directly in scene coordinates. For graphs on axes use <c>axes.Plot(...)</c>.</summary>
public class FunctionGraph : Shape
{
    public FunctionGraph(Func<double, double> f, double xMin = -7, double xMax = 7, Color? color = null, int samples = 240)
        => Init(Curves.Sample(t => new Vec2(t, f(t)), xMin, xMax, samples, null), color, null, Palette.Yellow);
}

/// <summary>A curve traced by a function of t, e.g. <c>new ParametricCurve(t => (Math.Cos(t), Math.Sin(2*t)), 0, TAU)</c>.</summary>
public class ParametricCurve : Shape
{
    public ParametricCurve(Func<double, Vec2> f, double tMin = 0, double tMax = 2 * Math.PI, Color? color = null, int samples = 240)
        => Init(Curves.Sample(f, tMin, tMax, samples, null), color, null, Palette.Yellow);
}

internal static class Curves
{
    /// <summary>Samples a curve, breaking it where values are not finite or leave the allowed box.</summary>
    public static VPath Sample(Func<double, Vec2> f, double t0, double t1, int samples, Func<Vec2, bool>? keep)
    {
        samples = Math.Max(2, samples);
        var parts = new List<VPath>(); var run = new List<Vec2>();
        void Flush() { if (run.Count >= 2) parts.Add(PathBuilder.Smooth(run)); run = new List<Vec2>(); }
        for (int i = 0; i <= samples; i++)
        {
            var t = t0 + (t1 - t0) * i / samples;
            Vec2 p;
            try { p = f(t); } catch { Flush(); continue; }
            bool ok = double.IsFinite(p.X) && double.IsFinite(p.Y) && Math.Abs(p.X) < 1e4 && Math.Abs(p.Y) < 1e4 && (keep?.Invoke(p) ?? true);
            if (ok) run.Add(p); else Flush();
        }
        Flush();
        return VPath.Concat(parts);
    }
}

/// <summary>The camera frame. Move or scale it (instantly or with <c>.Animate</c>) to pan and zoom.</summary>
public sealed class CameraFrame : Mobject
{
    internal CameraFrame()
    {
        double w = Scene.DefaultFrameWidth / 2, h = Scene.DefaultFrameHeight / 2;
        Path = PathBuilder.Polyline(new Vec2[] { new(-w, h), new(w, h), new(w, -h), new(-w, -h) }, true);
        StrokeOpacity = 0;
    }
    /// <summary>Visible width in scene units (smaller = zoomed in).</summary>
    public double FrameWidth => Width;
    public double FrameHeight => Height;
    /// <summary>Zoom factor relative to the default frame (2 = twice as close).</summary>
    public double Zoom => Scene.DefaultFrameWidth / Math.Max(1e-9, Width);
}

/// <summary>An object rebuilt every frame from a function, so it always reflects the current state of other objects.</summary>
public sealed class Redraw : Mobject
{
    public Redraw(Func<Mobject> factory)
    {
        BecomeCopyOf(factory());
        updaters = new Updater[] { (m, _) => m.BecomeCopyOf(factory()) };
    }
}

/// <summary>An invisible number you can animate; other objects read it in updaters. <c>var t = new ValueTracker(0); Play(t.Animate.SetValue(5));</c></summary>
public sealed class ValueTracker : Mobject
{
    public ValueTracker(double value = 0) { scalar = value; }
    /// <summary>The current value.</summary>
    public double Value { get => scalar; set => scalar = value; }
    public static implicit operator double(ValueTracker t) => t.scalar;
    public override string ToString() => $"ValueTracker({scalar})";
}
