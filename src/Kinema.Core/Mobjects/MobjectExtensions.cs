namespace Kinema;

/// <summary>Chainable methods for positioning and styling objects. Each returns the same object, so you can write
/// <c>new Square().SetFill(Blue, 0.5).Shift(Left * 2).Rotate(PI / 4)</c>.</summary>
public static class MobjectExtensions
{
    // ---------------- position ----------------

    /// <summary>Moves by a vector, e.g. <c>.Shift(Right * 2)</c>.</summary>
    public static T Shift<T>(this T m, Vec2 by) where T : Mobject { m.ApplyPointFunction(p => p + by); return m; }
    /// <summary>Moves by (x, y).</summary>
    public static T Shift<T>(this T m, double x, double y) where T : Mobject => m.Shift(new Vec2(x, y));

    /// <summary>Moves so the centre (or the given edge, e.g. Left) lands on <paramref name="point"/>.</summary>
    public static T MoveTo<T>(this T m, Vec2 point, Vec2? alignedEdge = null) where T : Mobject
    {
        var from = alignedEdge is { } e ? m.GetEdge(e) : m.Center;
        return m.Shift(point - from);
    }
    /// <summary>Moves so the centre lands on another object's centre.</summary>
    public static T MoveTo<T>(this T m, Mobject target, Vec2? alignedEdge = null) where T : Mobject
        => m.MoveTo(alignedEdge is { } e ? target.GetEdge(e) : target.Center, alignedEdge);
    /// <summary>Moves the object so its centre is at the origin.</summary>
    public static T MoveToOrigin<T>(this T m) where T : Mobject => m.MoveTo(Vec2.Zero);

    /// <summary>Places this object next to <paramref name="target"/> in a direction, with a gap of <paramref name="buff"/>.</summary>
    public static T NextTo<T>(this T m, Mobject target, Vec2 direction, double buff = 0.25, Vec2? alignedEdge = null) where T : Mobject
    {
        var anchor = target.GetEdge(direction + (alignedEdge ?? Vec2.Zero));
        return m.NextTo(anchor, direction, buff, alignedEdge);
    }
    /// <summary>Places this object next to a point in a direction, with a gap of <paramref name="buff"/>.</summary>
    public static T NextTo<T>(this T m, Vec2 point, Vec2 direction, double buff = 0.25, Vec2? alignedEdge = null) where T : Mobject
    {
        var mine = m.GetEdge(-direction + (alignedEdge ?? Vec2.Zero));
        var d = direction;
        var n = Math.Abs(d.X) > 0.5 && Math.Abs(d.Y) > 0.5 ? d / Math.Sqrt(2) : new Vec2(Math.Sign(d.X), Math.Sign(d.Y));
        return m.Shift(point - mine + n * buff);
    }

    /// <summary>Moves against an edge of the screen, e.g. <c>.ToEdge(Up)</c>.</summary>
    public static T ToEdge<T>(this T m, Vec2 edge, double buff = 0.5) where T : Mobject
    {
        var fw = Scene.DefaultFrameWidth / 2 - buff; var fh = Scene.DefaultFrameHeight / 2 - buff;
        var target = m.GetEdge(edge); var shift = Vec2.Zero;
        if (edge.X != 0) shift += new Vec2(Math.Sign(edge.X) * fw - target.X, 0);
        if (edge.Y != 0) shift += new Vec2(0, Math.Sign(edge.Y) * fh - target.Y);
        return m.Shift(shift);
    }
    /// <summary>Moves into a corner of the screen, e.g. <c>.ToCorner(UL)</c>.</summary>
    public static T ToCorner<T>(this T m, Vec2 corner, double buff = 0.5) where T : Mobject => m.ToEdge(corner, buff);

    /// <summary>Lines up an edge with another object's same edge, e.g. <c>.AlignTo(title, Left)</c>.</summary>
    public static T AlignTo<T>(this T m, Mobject other, Vec2 direction) where T : Mobject
    {
        var a = m.GetEdge(direction); var b = other.GetEdge(direction);
        var shift = new Vec2(direction.X != 0 ? b.X - a.X : 0, direction.Y != 0 ? b.Y - a.Y : 0);
        return m.Shift(shift);
    }

    // ---------------- transform ----------------

    /// <summary>Scales around the centre (or <paramref name="about"/>).</summary>
    public static T Scale<T>(this T m, double factor, Vec2? about = null) where T : Mobject
    {
        var c = about ?? m.Center; m.ApplyPointFunction(p => c + (p - c) * factor);
        return m;
    }
    /// <summary>Scales horizontally and vertically by different factors.</summary>
    public static T Stretch<T>(this T m, double x, double y, Vec2? about = null) where T : Mobject
    {
        var c = about ?? m.Center; m.ApplyPointFunction(p => new Vec2(c.X + (p.X - c.X) * x, c.Y + (p.Y - c.Y) * y)); return m;
    }
    /// <summary>Rotates counter-clockwise by <paramref name="angle"/> radians (use <c>45 * Degrees</c> for degrees).</summary>
    public static T Rotate<T>(this T m, double angle, Vec2? about = null) where T : Mobject
    {
        var c = about ?? m.Center; m.ApplyPointFunction(p => p.RotateAbout(angle, c)); return m;
    }
    /// <summary>Mirrors left↔right.</summary>
    public static T FlipHorizontal<T>(this T m) where T : Mobject => m.Stretch(-1, 1);
    /// <summary>Mirrors top↔bottom.</summary>
    public static T FlipVertical<T>(this T m) where T : Mobject => m.Stretch(1, -1);
    /// <summary>Scales to a given width (keeping proportions unless <paramref name="stretch"/>).</summary>
    public static T SetWidth<T>(this T m, double width, bool stretch = false) where T : Mobject
    {
        var w = m.Width; if (w < 1e-9) return m;
        return stretch ? m.Stretch(width / w, 1) : m.Scale(width / w);
    }
    /// <summary>Scales to a given height (keeping proportions unless <paramref name="stretch"/>).</summary>
    public static T SetHeight<T>(this T m, double height, bool stretch = false) where T : Mobject
    {
        var h = m.Height; if (h < 1e-9) return m;
        return stretch ? m.Stretch(1, height / h) : m.Scale(height / h);
    }
    /// <summary>Moves every point through a function: <c>.ApplyFunction(p => (p.X, p.Y + Math.Sin(p.X)))</c>.</summary>
    public static T ApplyFunction<T>(this T m, Func<Vec2, Vec2> f) where T : Mobject { m.ApplyPointFunction(f); return m; }

    // ---------------- style ----------------

    /// <summary>Sets outline and fill colour of the object and all its parts.</summary>
    public static T SetColor<T>(this T m, Color color) where T : Mobject
    {
        foreach (var f in m.Family()) { f.StrokeColor = color; f.FillColor = color; }
        return m;
    }
    /// <summary>Sets fill colour and/or opacity (0 = none, 1 = solid).</summary>
    public static T SetFill<T>(this T m, Color? color = null, double? opacity = null) where T : Mobject
    {
        foreach (var f in m.Family())
        {
            if (color is { } c) f.FillColor = c;
            f.FillOpacity = opacity ?? (color.HasValue && f.FillOpacity == 0 ? 1 : f.FillOpacity);
        }
        return m;
    }
    /// <summary>Sets outline colour, width and/or opacity.</summary>
    public static T SetStroke<T>(this T m, Color? color = null, double? width = null, double? opacity = null) where T : Mobject
    {
        foreach (var f in m.Family())
        {
            if (color is { } c) f.StrokeColor = c;
            if (width is { } w) f.StrokeWidth = w;
            if (opacity is { } o) f.StrokeOpacity = o;
        }
        return m;
    }
    /// <summary>Sets overall opacity (0 = invisible, 1 = normal).</summary>
    public static T SetOpacity<T>(this T m, double opacity) where T : Mobject { foreach (var f in m.Family()) f.Opacity = opacity; return m; }
    /// <summary>Gives the parts a gradient of colours.</summary>
    public static T SetGradient<T>(this T m, params Color[] colors) where T : Mobject
    {
        var leaves = m.Family().Where(f => !f.Path.IsEmpty).ToList();
        var g = Color.Gradient(leaves.Count, colors);
        for (int i = 0; i < leaves.Count; i++) { leaves[i].StrokeColor = g[i]; leaves[i].FillColor = g[i]; }
        return m;
    }
    /// <summary>Makes the outline dashed (dash length in scene units; 0 = solid).</summary>
    public static T SetDash<T>(this T m, double dashLength = 0.15) where T : Mobject { foreach (var f in m.Family()) f.DashLength = dashLength; return m; }
    /// <summary>Drawing order: higher is on top.</summary>
    public static T SetZ<T>(this T m, int zIndex) where T : Mobject { foreach (var f in m.Family()) f.ZIndex = zIndex; return m; }
    /// <summary>Gives the object a name (shown in error messages).</summary>
    public static T Named<T>(this T m, string name) where T : Mobject { m.Name = name; return m; }
    /// <summary>Runs any code on the object and returns it, for use inside chains.</summary>
    public static T Set<T>(this T m, Action<T> change) where T : Mobject { change(m); return m; }

    // ---------------- structure ----------------

    /// <summary>Adds child objects (they move and animate with this one).</summary>
    public static T Add<T>(this T m, params Mobject[] items) where T : Mobject { m.children.AddRange(items); return m; }
    /// <summary>Removes child objects.</summary>
    public static T RemoveChildren<T>(this T m, params Mobject[] items) where T : Mobject { foreach (var i in items) m.children.Remove(i); return m; }
    /// <summary>A deep copy (independent of the original).</summary>
    public static T Copy<T>(this T m) where T : Mobject => (T)m.CloneDeep(true);
    /// <summary>Instantly takes on the look of another object.</summary>
    public static T Become<T>(this T m, Mobject other) where T : Mobject { m.BecomeCopyOf(other); return m; }

    /// <summary>Lines up the children in a row or column, e.g. <c>group.Arrange(Down, 0.5)</c>.</summary>
    public static T Arrange<T>(this T m, Vec2? direction = null, double buff = 0.25, bool center = true) where T : Mobject
    {
        var dir = direction ?? new Vec2(1, 0);
        var c0 = m.Center;
        for (int i = 1; i < m.children.Count; i++) m.children[i].NextTo(m.children[i - 1], dir, buff);
        if (center) m.MoveTo(c0);
        return m;
    }
    /// <summary>Arranges the children in a grid.</summary>
    public static T ArrangeInGrid<T>(this T m, int? rows = null, int? cols = null, double buff = 0.25) where T : Mobject
    {
        int n = m.children.Count; if (n == 0) return m;
        int c = cols ?? (rows is { } r ? (int)Math.Ceiling(n / (double)r) : (int)Math.Ceiling(Math.Sqrt(n)));
        double cw = m.children.Max(x => x.Width) + buff, rh = m.children.Max(x => x.Height) + buff;
        var c0 = m.Center;
        for (int i = 0; i < n; i++) m.children[i].MoveTo(new Vec2((i % c) * cw, -(i / c) * rh));
        return m.MoveTo(c0);
    }

    // ---------------- updaters ----------------

    /// <summary>Runs <paramref name="update"/> every frame (after animations). Set state absolutely, e.g. <c>label.AddUpdater(l => l.NextTo(dot, Up))</c>.</summary>
    public static T AddUpdater<T>(this T m, Action<T> update) where T : Mobject
    {
        m.updaters = m.updaters.Append((x, _) => update((T)x)).ToArray(); return m;
    }
    /// <summary>Runs <paramref name="update"/> every frame with the scene time in seconds.</summary>
    public static T AddUpdater<T>(this T m, Action<T, double> update) where T : Mobject
    {
        m.updaters = m.updaters.Append((x, t) => update((T)x, t)).ToArray(); return m;
    }
    /// <summary>Removes all updaters.</summary>
    public static T ClearUpdaters<T>(this T m) where T : Mobject { m.updaters = Array.Empty<Updater>(); return m; }

    /// <summary>Starts an animation of the changes you chain next: <c>Play(circle.Animate.Shift(Up).SetColor(Red))</c>.</summary>
    extension(Mobject m)
    {
        /// <summary>Starts an animation of the changes you chain next: <c>Play(circle.Animate.Shift(Up).SetColor(Red))</c>.</summary>
        public AnimateBuilder Animate => new(m);
    }
}
