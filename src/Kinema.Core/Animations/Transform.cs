namespace Kinema;

/// <summary>How a <see cref="Transform"/> finishes.</summary>
public enum TransformMode
{
    /// <summary>The source object takes on the target's look (the target itself is never added).</summary>
    Become,
    /// <summary>The source is replaced by the target object.</summary>
    Replace,
    /// <summary>A copy of the source morphs into the target; the source stays put.</summary>
    FromCopy,
}

/// <summary>Morphs one object into the shape and style of another.</summary>
public sealed class Transform : Animation
{
    readonly Mobject source, target; readonly TransformMode mode; readonly double pathArc;
    readonly List<(Mobject piece, MobjectState a, MobjectState b, VPath pa, VPath pb)> pieces = new();
    Group? proxy;
    int sceneIndex;

    /// <param name="pathArc">Moves the points along an arc of this angle (radians) instead of straight lines.</param>
    public Transform(Mobject source, Mobject target, TransformMode mode = TransformMode.Become, double pathArc = 0)
    { this.source = source; this.target = target; this.mode = mode; this.pathArc = pathArc; }
    public override string Label => mode switch { TransformMode.Replace => "ReplacementTransform", TransformMode.FromCopy => "TransformFromCopy", _ => "Transform" };

    protected internal override void Begin(Scene scene)
    {
        var la = source.Family().Where(m => !m.Path.IsEmpty).ToList();
        var lb = target.Family().Where(m => !m.Path.IsEmpty).ToList();
        int n = Math.Max(Math.Max(la.Count, lb.Count), 1);
        proxy = new Group();
        for (int i = 0; i < n; i++)
        {
            MobjectState sa, sb;
            if (la.Count == 0) { sb = lb[i * lb.Count / n].Capture(); sa = Collapsed(sb, source.Center); }
            else if (lb.Count == 0) { sa = la[i * la.Count / n].Capture(); sb = Collapsed(sa, target.Center); }
            else { sa = la[i * la.Count / n].Capture(); sb = lb[i * lb.Count / n].Capture(); }
            // extra pieces created by splitting a source leaf fade in from nothing
            if (la.Count > 0 && la.Count < n && i > 0 && i * la.Count / n == (i - 1) * la.Count / n) sa = Faded(sa);
            if (lb.Count > 0 && lb.Count < n && i > 0 && i * lb.Count / n == (i - 1) * lb.Count / n) sb = Faded(sb);
            var (pa, pb) = VPath.Align(sa.Path, sb.Path);
            var piece = new Mobject();
            piece.Restore(new MobjectState
            {
                Path = pa, Fill = sa.Fill, Stroke = sa.Stroke, FillOpacity = sa.FillOpacity, StrokeOpacity = sa.StrokeOpacity,
                StrokeWidth = sa.StrokeWidth, Opacity = sa.Opacity, Dash = sa.Dash, DrawFrom = 0, DrawTo = 1, Z = sa.Z,
            });
            proxy.Add(piece);
            pieces.Add((piece, sa, sb, pa, pb));
        }
        sceneIndex = scene.IndexOf(source);
        if (mode != TransformMode.FromCopy) scene.Remove(source);
        scene.Remove(target);
        scene.Insert(mode == TransformMode.FromCopy ? -1 : sceneIndex, proxy);
    }

    static MobjectState Collapsed(MobjectState s, Vec2 c) => new()
    {
        Path = s.Path.Map(_ => c), Fill = s.Fill, Stroke = s.Stroke, FillOpacity = 0, StrokeOpacity = 0, StrokeWidth = s.StrokeWidth, Opacity = s.Opacity, DrawTo = 1, Z = s.Z,
    };
    static MobjectState Faded(MobjectState s) => new()
    {
        Path = s.Path, Fill = s.Fill, Stroke = s.Stroke, FillOpacity = 0, StrokeOpacity = 0, StrokeWidth = s.StrokeWidth, Opacity = s.Opacity, DrawTo = 1, Z = s.Z,
    };

    protected internal override void Interpolate(double alpha)
    {
        var t = Rate(alpha);
        foreach (var (piece, a, b, pa, pb) in pieces)
        {
            piece.ApplyBlend(a, b, pa, pb, t);
            if (pathArc != 0 && t > 0 && t < 1)
            {
                // move each point along a circular arc instead of a straight line
                var arc = pathArc;
                var src = pa.SubPaths; var dst = pb.SubPaths;
                piece.Path = new VPath(src.Select((s, i) => new SubPath(s.Points.Select((p, j) => ArcLerp(p, dst[i].Points[j], t, arc)).ToArray(), t < 0.5 ? s.Closed : dst[i].Closed)));
            }
        }
    }

    static Vec2 ArcLerp(Vec2 a, Vec2 b, double t, double arc)
    {
        var mid = (a + b) / 2; var half = (b - a) / 2;
        if (half.Length < 1e-9) return a;
        var center = mid + half.Perpendicular() / Math.Tan(arc / 2);
        return a.RotateAbout(arc * t, center);
    }

    protected internal override void Finish(Scene scene)
    {
        int idx = scene.IndexOf(proxy!);
        scene.Remove(proxy!);
        switch (mode)
        {
            case TransformMode.Become:
                source.BecomeCopyOf(target);
                scene.Insert(idx, source);
                break;
            case TransformMode.Replace:
            case TransformMode.FromCopy:
                scene.Insert(idx, target);
                break;
        }
    }
}

/// <summary>Smoothly animates the changes you chain onto <c>obj.Animate</c>, e.g. <c>Play(square.Animate.Shift(Right).Rotate(PI/4))</c>.</summary>
public class AnimateBuilder : Animation
{
    readonly Mobject target;
    readonly List<Action<Mobject>> steps = new();
    readonly List<(Mobject m, MobjectState a, MobjectState b, VPath pa, VPath pb)> pairs = new();
    Mobject? endState;
    string label = "Animate";

    internal AnimateBuilder(Mobject target) { this.target = target; }
    public override string Label => label;
    /// <summary>The object being animated.</summary>
    public Mobject Target => target;

    /// <summary>Adds any change to animate, e.g. <c>.Do(m => m.SetColor(Red))</c>.</summary>
    public AnimateBuilder Do(Action<Mobject> change) { steps.Add(change); return this; }
    AnimateBuilder Step(string name, Action<Mobject> change) { if (steps.Count == 0) label = name; steps.Add(change); return this; }

    public AnimateBuilder Shift(Vec2 by) => Step("Shift", m => m.Shift(by));
    public AnimateBuilder MoveTo(Vec2 point) => Step("MoveTo", m => m.MoveTo(point));
    public AnimateBuilder MoveTo(Mobject other) { var p = other; return Step("MoveTo", m => m.MoveTo(p.Center)); }
    public AnimateBuilder Scale(double factor, Vec2? about = null) => Step("Scale", m => m.Scale(factor, about));
    public AnimateBuilder Stretch(double x, double y, Vec2? about = null) => Step("Stretch", m => m.Stretch(x, y, about));
    /// <summary>Rotation by straight-line interpolation of points. For a true circular rotation use <c>Rotate(obj, angle)</c>.</summary>
    public AnimateBuilder Rotate(double angle, Vec2? about = null) => Step("Rotate", m => m.Rotate(angle, about));
    public AnimateBuilder FlipHorizontal() => Step("Flip", m => m.FlipHorizontal());
    public AnimateBuilder FlipVertical() => Step("Flip", m => m.FlipVertical());
    public AnimateBuilder SetColor(Color color) => Step("SetColor", m => m.SetColor(color));
    public AnimateBuilder SetFill(Color? color = null, double? opacity = null) => Step("SetFill", m => m.SetFill(color, opacity));
    public AnimateBuilder SetStroke(Color? color = null, double? width = null, double? opacity = null) => Step("SetStroke", m => m.SetStroke(color, width, opacity));
    public AnimateBuilder SetOpacity(double opacity) => Step("SetOpacity", m => m.SetOpacity(opacity));
    public AnimateBuilder SetWidth(double width, bool stretch = false) => Step("SetWidth", m => m.SetWidth(width, stretch));
    public AnimateBuilder SetHeight(double height, bool stretch = false) => Step("SetHeight", m => m.SetHeight(height, stretch));
    public AnimateBuilder NextTo(Mobject other, Vec2 direction, double buff = 0.25) => Step("NextTo", m => m.NextTo(other, direction, buff));
    public AnimateBuilder ToEdge(Vec2 edge, double buff = 0.5) => Step("ToEdge", m => m.ToEdge(edge, buff));
    public AnimateBuilder ToCorner(Vec2 corner, double buff = 0.5) => Step("ToCorner", m => m.ToCorner(corner, buff));
    public AnimateBuilder Arrange(Vec2? direction = null, double buff = 0.25) => Step("Arrange", m => m.Arrange(direction, buff));
    /// <summary>Animates towards the look of another object (same structure works best; otherwise use Transform).</summary>
    public AnimateBuilder Become(Mobject other) => Step("Become", m => m.BecomeCopyOf(other));
    /// <summary>For ValueTracker / DecimalNumber: animates the number to a new value.</summary>
    public AnimateBuilder SetValue(double value) => Step("SetValue", m => { m.scalar = value; m.OnScalarChanged(); });
    /// <summary>For ValueTracker / DecimalNumber: animates the number by a change.</summary>
    public AnimateBuilder IncrementValue(double delta) => Step("IncrementValue", m => { m.scalar += delta; m.OnScalarChanged(); });

    protected internal override void Begin(Scene scene)
    {
        scene.AddIfMissing(target); // animating something puts it on screen, like manim
        var copy = target.CloneDeep(register: false);
        foreach (var s in steps) s(copy);
        endState = copy;
        var fa = target.FamilyList(); var fb = copy.FamilyList();
        for (int i = 0; i < Math.Min(fa.Count, fb.Count); i++)
        {
            var a = fa[i].Capture(); var b = fb[i].Capture();
            var (pa, pb) = VPath.Align(a.Path, b.Path);
            pairs.Add((fa[i], a, b, pa, pb));
        }
    }

    protected internal override void Interpolate(double alpha)
    {
        var t = Rate(alpha);
        foreach (var (m, a, b, pa, pb) in pairs)
        {
            m.Restore(a);
            if (t > 0) m.ApplyBlend(a, b, pa, pb, t);
        }
    }

    protected internal override void Finish(Scene scene)
    {
        // land exactly on the target state (unaligned geometry keeps paths simple)
        var fa = target.FamilyList(); var fb = endState!.FamilyList();
        if (fa.Count == fb.Count)
            for (int i = 0; i < fa.Count; i++) { var keepChildren = fa[i].children.ToList(); fa[i].Restore(fb[i].Capture()); fa[i].children.Clear(); fa[i].children.AddRange(keepChildren); }
        else target.BecomeCopyOf(endState);
        foreach (var m in target.Family()) m.OnScalarChanged();
    }
}

/// <summary>Plays several animations together, optionally staggered by a lag ratio.</summary>
public class AnimationGroup : Animation
{
    internal readonly Animation[] Items;
    readonly double[] starts;
    public AnimationGroup(Animation[] animations, double lagRatio = 0)
    {
        Items = animations; LagRatio = lagRatio; RateFunc = Ease.Linear;
        starts = new double[animations.Length];
        double t = 0, end = 0;
        for (int i = 0; i < animations.Length; i++)
        {
            starts[i] = t + animations[i].Delay;
            end = Math.Max(end, starts[i] + animations[i].RunTime);
            t += animations[i].RunTime * lagRatio;
        }
        RunTime = total = Math.Max(end, 1e-6);
    }
    public override string Label => string.Join(", ", Items.Select(a => a.Label).Distinct());
    // the group's own length; if RunTime is changed (Play(5, ...)) the contents are stretched to fit
    readonly double total;
    protected internal override void Begin(Scene scene) { foreach (var a in Items) a.Begin(scene); }
    protected internal override void Interpolate(double alpha)
    {
        var time = Rate(alpha) * total;
        for (int i = 0; i < Items.Length; i++)
        {
            var a = Items[i];
            a.Interpolate(a.RunTime <= 0 ? 1 : Math.Clamp((time - starts[i]) / a.RunTime, 0, 1));
        }
    }
    protected internal override void Finish(Scene scene) { foreach (var a in Items) a.Finish(scene); }
}

/// <summary>Plays animations one after another; each step starts from the state the previous one left, also inside groups.</summary>
public sealed class Succession : AnimationGroup
{
    readonly double[] starts; readonly double total;
    // what the scene looks like at the start of each step, for the objects this succession changes
    readonly List<Dictionary<Mobject, MobjectState>> stepStates = new();
    Dictionary<Mobject, MobjectState> endStates = new();
    readonly List<Mobject> endAdded = new(), endRemoved = new();

    public Succession(Animation[] animations) : base(animations, 1)
    {
        starts = new double[animations.Length];
        double t = 0;
        for (int i = 0; i < animations.Length; i++) { starts[i] = t + animations[i].Delay; t = starts[i] + animations[i].RunTime; }
        RunTime = total = Math.Max(t, 1e-6);
    }

    protected internal override void Begin(Scene scene)
    {
        // rehearse the steps in order, remembering the state before each one, then rewind
        var before = scene.CaptureAll(); var listBefore = scene.mobjects.ToArray();
        var checkpoints = new List<Dictionary<Mobject, MobjectState>>(); var lists = new List<Mobject[]>();
        foreach (var a in Items)
        {
            a.Begin(scene);
            checkpoints.Add(scene.CaptureAll()); lists.Add(scene.mobjects.ToArray());
            a.Finish(scene);
        }
        var after = scene.CaptureAll(); var listAfter = scene.mobjects.ToArray();

        // every object that is on screen at some point stays in the list, hidden while it isn't due
        var all = listBefore.ToList();
        foreach (var l in lists.Append(listAfter))
            for (int i = 0; i < l.Length; i++)
                if (!all.Contains(l[i])) all.Insert(i == 0 ? 0 : all.IndexOf(l[i - 1]) + 1, l[i]);
        var varying = all.Where(m => !listBefore.Contains(m) || !listAfter.Contains(m) || lists.Any(l => !l.Contains(m))).ToHashSet();

        var first = new Dictionary<Mobject, MobjectState>(before, ReferenceEqualityComparer.Instance);
        foreach (var d in checkpoints.Append(after)) foreach (var (m, s) in d) first.TryAdd(m, s);
        var touched = first.Where(kv => varying.Contains(kv.Key) || checkpoints.Append(after).Any(d => d.TryGetValue(kv.Key, out var s) && !s.SameAs(kv.Value))).Select(kv => kv.Key).ToList();

        for (int i = 0; i < checkpoints.Count; i++)
        {
            var d = new Dictionary<Mobject, MobjectState>(ReferenceEqualityComparer.Instance);
            foreach (var m in touched)
            {
                (checkpoints[i].TryGetValue(m, out var s) ? s : first[m]).CopyTo(out var copy);
                copy.Hidden = varying.Contains(m) && !lists[i].Contains(m);
                d[m] = copy;
            }
            stepStates.Add(d);
        }
        endStates = touched.ToDictionary(m => m, m => after.TryGetValue(m, out var s) ? s : first[m]);
        endAdded.AddRange(listAfter.Where(m => !listBefore.Contains(m))); endRemoved.AddRange(all.Where(m => !listAfter.Contains(m)));

        foreach (var (m, s) in before) m.Restore(s);
        scene.mobjects.Clear(); scene.mobjects.AddRange(all);
        Interpolate(0);
    }

    protected internal override void Interpolate(double alpha)
    {
        if (Items.Length == 0) return;
        var time = Rate(alpha) * total;
        int i = Array.FindLastIndex(starts, s => s <= time + 1e-9);
        if (i < 0) i = 0;
        foreach (var (m, s) in stepStates[i]) m.Restore(s);
        Items[i].Interpolate(Items[i].RunTime <= 0 ? 1 : Math.Clamp((time - starts[i]) / Items[i].RunTime, 0, 1));
    }

    protected internal override void Finish(Scene scene)
    {
        foreach (var (m, s) in endStates) m.Restore(s);
        foreach (var m in endRemoved) scene.mobjects.Remove(m);
        foreach (var m in endAdded) if (!scene.mobjects.Contains(m)) scene.mobjects.Add(m);
    }
}
