namespace Kinema;

/// <summary>Runs every frame. Receives the object and the current scene time in seconds.</summary>
public delegate void Updater(Mobject mobject, double time);

/// <summary>Base class for everything you can draw and animate ("mathematical object").
/// A Mobject has a vector <see cref="Path"/>, fill and stroke styles, and optional child objects.</summary>
public class Mobject
{
    /// <summary>The geometry of this object, in scene coordinates.</summary>
    public VPath Path { get; set; } = VPath.Empty;
    public Color FillColor { get; set; } = new(1, 1, 1);
    /// <summary>0 = no fill, 1 = solid fill.</summary>
    public double FillOpacity { get; set; }
    public Color StrokeColor { get; set; } = new(1, 1, 1);
    public double StrokeOpacity { get; set; } = 1;
    /// <summary>Outline thickness (about one pixel per unit at 1080p). 0 = no outline.</summary>
    public double StrokeWidth { get; set; } = 4;
    /// <summary>Overall opacity multiplier for this object (0–1).</summary>
    public double Opacity { get; set; } = 1;
    /// <summary>Dash length in scene units. 0 = solid line.</summary>
    public double DashLength { get; set; }
    /// <summary>Only the part of the path between DrawFrom and DrawTo (0–1) is drawn. Create animates this.</summary>
    public double DrawFrom { get; set; }
    /// <inheritdoc cref="DrawFrom"/>
    public double DrawTo { get; set; } = 1;
    /// <summary>Higher values are drawn on top.</summary>
    public int ZIndex { get; set; }
    /// <summary>Optional name, useful for debugging.</summary>
    public string? Name { get; set; }

    internal List<Mobject> children = new();
    internal Updater[] updaters = Array.Empty<Updater>();
    internal double scalar;
    /// <summary>Set while the object waits for its turn inside a <see cref="Succession"/>.</summary>
    internal bool hidden;
    /// <summary>Extra points that move with the object (for example an axis origin). Transformed with the geometry.</summary>
    protected internal Vec2[] Anchors { get; set; } = Array.Empty<Vec2>();

    public Mobject() { Scene.Current?.Register(this); }

    /// <summary>The direct child objects.</summary>
    public IReadOnlyList<Mobject> Children => children;
    /// <summary>Gets a child object by index.</summary>
    public Mobject this[int index] => children[index];
    /// <summary>Number of direct children.</summary>
    public int Count => children.Count;

    /// <summary>This object followed by all of its descendants.</summary>
    public IEnumerable<Mobject> Family()
    {
        yield return this;
        foreach (var c in children) foreach (var f in c.Family()) yield return f;
    }
    internal void CollectVisible(List<Mobject> into) { if (hidden) return; into.Add(this); foreach (var c in children) c.CollectVisible(into); }
    internal void CollectFamily(List<Mobject> into) { into.Add(this); foreach (var c in children) c.CollectFamily(into); }
    internal List<Mobject> FamilyList() { var l = new List<Mobject>(); CollectFamily(l); return l; }

    // ---------------- geometry queries ----------------

    /// <summary>Bounding box of the whole family.</summary>
    public (Vec2 Min, Vec2 Max) Bounds
    {
        get
        {
            double x0 = double.MaxValue, y0 = double.MaxValue, x1 = double.MinValue, y1 = double.MinValue; bool any = false;
            foreach (var m in Family())
            {
                var b = m.Path.Bounds();
                if (b == null) continue;
                any = true;
                x0 = Math.Min(x0, b.Value.Min.X); y0 = Math.Min(y0, b.Value.Min.Y); x1 = Math.Max(x1, b.Value.Max.X); y1 = Math.Max(y1, b.Value.Max.Y);
            }
            if (!any) { var a = Anchors.Length > 0 ? Anchors[0] : Vec2.Zero; return (a, a); }
            return (new Vec2(x0, y0), new Vec2(x1, y1));
        }
    }
    /// <summary>Centre of the bounding box.</summary>
    public Vec2 Center { get { var b = Bounds; return (b.Min + b.Max) / 2; } }
    public double Width { get { var b = Bounds; return b.Max.X - b.Min.X; } }
    public double Height { get { var b = Bounds; return b.Max.Y - b.Min.Y; } }
    /// <summary>Point on the bounding box in a direction, e.g. GetEdge(Up) is the top centre and GetEdge(UR) the top-right corner.</summary>
    public Vec2 GetEdge(Vec2 direction)
    {
        var b = Bounds; var c = (b.Min + b.Max) / 2;
        return new Vec2(c.X + Math.Sign(direction.X) * (b.Max.X - b.Min.X) / 2, c.Y + Math.Sign(direction.Y) * (b.Max.Y - b.Min.Y) / 2);
    }
    public Vec2 GetTop() => GetEdge(new Vec2(0, 1));
    public Vec2 GetBottom() => GetEdge(new Vec2(0, -1));
    public Vec2 GetLeft() => GetEdge(new Vec2(-1, 0));
    public Vec2 GetRight() => GetEdge(new Vec2(1, 0));

    /// <summary>All geometry of the family joined into one path.</summary>
    public VPath CombinedPath() => VPath.Concat(Family().Select(m => m.Path));
    /// <summary>First point of the geometry.</summary>
    public Vec2 Start { get { var p = CombinedPath(); return p.IsEmpty ? Center : p.SubPaths[0].Start; } }
    /// <summary>Last point of the geometry.</summary>
    public Vec2 End { get { var p = CombinedPath(); return p.IsEmpty ? Center : p.SubPaths[^1].End; } }
    /// <summary>The point a fraction t (0–1) along the outline, by length.</summary>
    public Vec2 PointAt(double t) => CombinedPath().PointAt(t);

    // ---------------- mutation core ----------------

    /// <summary>Moves every point of this object and its children through a function.</summary>
    public virtual void ApplyPointFunction(Func<Vec2, Vec2> f)
    {
        foreach (var m in Family())
        {
            m.Path = m.Path.Map(f);
            if (m.Anchors.Length > 0) m.Anchors = m.Anchors.Select(f).ToArray();
        }
    }

    internal Mobject CloneDeep(bool register)
    {
        var c = (Mobject)MemberwiseClone();
        c.children = children.Select(ch => ch.CloneDeep(register)).ToList();
        if (register) Scene.Current?.Register(c);
        return c;
    }

    /// <summary>Turns this object into a copy of <paramref name="other"/> (geometry, style and children).</summary>
    public void BecomeCopyOf(Mobject other)
    {
        var o = other.CloneDeep(Scene.Current != null);
        Path = o.Path; FillColor = o.FillColor; FillOpacity = o.FillOpacity; StrokeColor = o.StrokeColor; StrokeOpacity = o.StrokeOpacity;
        StrokeWidth = o.StrokeWidth; Opacity = o.Opacity; DashLength = o.DashLength; DrawFrom = o.DrawFrom; DrawTo = o.DrawTo;
        children = o.children; Anchors = o.Anchors; scalar = o.scalar;
        OnScalarChanged();
    }

    /// <summary>Called when the numeric value (ValueTracker, DecimalNumber) changes.</summary>
    protected internal virtual void OnScalarChanged() { }

    internal void RunUpdaters(double time)
    {
        foreach (var c in children.ToArray()) c.RunUpdaters(time);
        foreach (var u in updaters) u(this, time);
    }

    // ---------------- state snapshots ----------------

    internal MobjectState Capture() => new()
    {
        Path = Path, Fill = FillColor, FillOpacity = FillOpacity, Stroke = StrokeColor, StrokeOpacity = StrokeOpacity,
        StrokeWidth = StrokeWidth, Opacity = Opacity, Dash = DashLength, DrawFrom = DrawFrom, DrawTo = DrawTo, Z = ZIndex,
        Children = children.ToArray(), Updaters = updaters, Anchors = Anchors, Scalar = scalar, Hidden = hidden,
    };

    internal void Restore(MobjectState s)
    {
        Path = s.Path; FillColor = s.Fill; FillOpacity = s.FillOpacity; StrokeColor = s.Stroke; StrokeOpacity = s.StrokeOpacity;
        StrokeWidth = s.StrokeWidth; Opacity = s.Opacity; DashLength = s.Dash; DrawFrom = s.DrawFrom; DrawTo = s.DrawTo; ZIndex = s.Z;
        children.Clear(); children.AddRange(s.Children); updaters = s.Updaters; Anchors = s.Anchors; scalar = s.Scalar; hidden = s.Hidden;
    }

    /// <summary>Sets the style/geometry to a blend of two captured states (paths must be aligned).</summary>
    internal void ApplyBlend(MobjectState a, MobjectState b, VPath pa, VPath pb, double t)
    {
        Path = VPath.Lerp(pa, pb, t);
        FillColor = Color.Lerp(a.Fill, b.Fill, t); StrokeColor = Color.Lerp(a.Stroke, b.Stroke, t);
        FillOpacity = L(a.FillOpacity, b.FillOpacity, t); StrokeOpacity = L(a.StrokeOpacity, b.StrokeOpacity, t);
        StrokeWidth = L(a.StrokeWidth, b.StrokeWidth, t); Opacity = L(a.Opacity, b.Opacity, t);
        DashLength = t < 0.5 ? a.Dash : b.Dash;
        if (a.Anchors.Length == b.Anchors.Length && a.Anchors.Length > 0)
            Anchors = a.Anchors.Zip(b.Anchors, (x, y) => Vec2.Lerp(x, y, t)).ToArray();
        if (a.Scalar != b.Scalar) { scalar = L(a.Scalar, b.Scalar, t); OnScalarChanged(); }
    }
    static double L(double a, double b, double t) => a + (b - a) * t;

    public override string ToString() => Name ?? GetType().Name;
}

internal sealed class MobjectState
{
    public VPath Path = VPath.Empty;
    public Color Fill, Stroke;
    public double FillOpacity, StrokeOpacity, StrokeWidth, Opacity, Dash, DrawFrom, DrawTo, Scalar;
    public int Z;
    public Mobject[] Children = Array.Empty<Mobject>();
    public Updater[] Updaters = Array.Empty<Updater>();
    public Vec2[] Anchors = Array.Empty<Vec2>();
    public bool Hidden;

    public void CopyTo(out MobjectState copy) => copy = (MobjectState)MemberwiseClone();

    public bool SameAs(MobjectState o) =>
        ReferenceEquals(Path, o.Path) && Fill == o.Fill && Stroke == o.Stroke && FillOpacity == o.FillOpacity && StrokeOpacity == o.StrokeOpacity
        && StrokeWidth == o.StrokeWidth && Opacity == o.Opacity && Dash == o.Dash && DrawFrom == o.DrawFrom && DrawTo == o.DrawTo && Scalar == o.Scalar
        && Z == o.Z && Hidden == o.Hidden && ReferenceEquals(Updaters, o.Updaters) && Children.SequenceEqual(o.Children) && Anchors.SequenceEqual(o.Anchors);
}
