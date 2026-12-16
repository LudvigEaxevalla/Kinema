namespace Kinema;

/// <summary>Draws the outline of an object progressively.</summary>
public sealed class Create : MobjectAnimation
{
    readonly bool reverse, removeAtEnd;
    public Create(Mobject target) : base(target) { }
    internal Create(Mobject target, bool reverse) : base(target) { this.reverse = reverse; removeAtEnd = reverse; }
    public override string Label => reverse ? "Uncreate" : "Create";
    List<Mobject> leaves = new();
    protected internal override void Begin(Scene scene) { scene.AddIfMissing(Target); base.Begin(scene); leaves = Leaves(); }
    protected internal override void Interpolate(double alpha)
    {
        ResetToStart();
        for (int i = 0; i < leaves.Count; i++)
        {
            var a = Rate(PartAlpha(alpha, i, leaves.Count));
            leaves[i].DrawTo = reverse ? 1 - a : a;
        }
    }
    protected internal override void Finish(Scene scene)
    {
        ResetToStart();
        if (removeAtEnd) scene.Remove(Target);
    }
}

/// <summary>Handwriting effect: draws each part's outline, then fills it in. Best for text.</summary>
public sealed class Write : MobjectAnimation
{
    readonly bool reverse;
    List<(Mobject M, MobjectState S)> leaves = new();
    public Write(Mobject target) : this(target, false) { }
    internal Write(Mobject target, bool reverse) : base(target)
    {
        this.reverse = reverse;
        int n = target.Family().Count(m => !m.Path.IsEmpty);
        LagRatio = Math.Min(4.0 / Math.Max(1, n), 0.2);
        RunTime = n < 15 ? 1 : 2;
        if (reverse) RateFunc = Ease.Linear;
    }
    public override string Label => reverse ? "Unwrite" : "Write";
    protected internal override void Begin(Scene scene)
    {
        scene.AddIfMissing(Target); base.Begin(scene);
        leaves = start!.Items.Where(x => !x.M.Path.IsEmpty).ToList();
    }
    protected internal override void Interpolate(double alpha)
    {
        ResetToStart();
        for (int i = 0; i < leaves.Count; i++)
        {
            var (m, s) = leaves[i];
            int idx = reverse ? leaves.Count - 1 - i : i;
            var a = Rate(PartAlpha(alpha, idx, leaves.Count));
            if (reverse) a = 1 - a;
            // first half: trace an outline; second half: fade the fill in and the outline back to normal
            var outlineWidth = s.StrokeWidth > 0 ? s.StrokeWidth : 2;
            var outlineColor = s.StrokeWidth > 0 && s.StrokeOpacity > 0 ? s.Stroke : s.Fill;
            if (a < 0.5)
            {
                m.DrawTo = a * 2; m.FillOpacity = 0; m.StrokeWidth = outlineWidth; m.StrokeColor = outlineColor; m.StrokeOpacity = 1;
            }
            else
            {
                var b = a * 2 - 1;
                m.DrawTo = 1; m.FillOpacity = s.FillOpacity * b;
                m.StrokeWidth = outlineWidth + (s.StrokeWidth - outlineWidth) * b;
                m.StrokeColor = Color.Lerp(outlineColor, s.Stroke, b);
                m.StrokeOpacity = 1 + (s.StrokeOpacity - 1) * b;
            }
        }
    }
    protected internal override void Finish(Scene scene)
    {
        ResetToStart();
        if (reverse) scene.Remove(Target);
    }
}

/// <summary>Fades an object in, optionally sliding (<c>shift</c>) or scaling into place.</summary>
public sealed class FadeIn : MobjectAnimation
{
    readonly Vec2 shift; readonly double scale; readonly bool outwards;
    Vec2 center;
    public FadeIn(Mobject target, Vec2? shift = null, double scale = 1) : base(target) { this.shift = shift ?? Vec2.Zero; this.scale = scale; }
    internal FadeIn(Mobject target, Vec2 shift, double scale, bool outwards) : base(target) { this.shift = shift; this.scale = scale; this.outwards = outwards; }
    public override string Label => outwards ? "FadeOut" : "FadeIn";
    protected internal override void Begin(Scene scene) { scene.AddIfMissing(Target); base.Begin(scene); center = Target.Center; }
    protected internal override void Interpolate(double alpha)
    {
        ResetToStart();
        var a = Rate(alpha);
        var hidden = outwards ? a : 1 - a; // 0 = fully visible
        foreach (var (m, s) in start!.Items) m.Opacity = s.Opacity * (1 - hidden);
        if (scale != 1) { var f = 1 + (scale - 1) * hidden; var c = center; Target.ApplyPointFunction(p => c + (p - c) * f); }
        var offset = outwards ? shift * hidden : -shift * hidden;
        if (offset != Vec2.Zero) Target.ApplyPointFunction(p => p + offset);
    }
    protected internal override void Finish(Scene scene)
    {
        ResetToStart();
        if (outwards) scene.Remove(Target);
    }
}

/// <summary>Grows an object from a point (its centre by default).</summary>
public sealed class GrowFromPoint : MobjectAnimation
{
    readonly Vec2? point; readonly double spin; readonly bool shrink;
    Vec2 p;
    public GrowFromPoint(Mobject target, Vec2? point = null, double spin = 0) : base(target) { this.point = point; this.spin = spin; }
    internal GrowFromPoint(Mobject target, Vec2? point, double spin, bool shrink) : this(target, point, spin) { this.shrink = shrink; }
    public override string Label => shrink ? "ShrinkToCenter" : "Grow";
    protected internal override void Begin(Scene scene) { scene.AddIfMissing(Target); base.Begin(scene); p = point ?? Target.Center; }
    protected internal override void Interpolate(double alpha)
    {
        ResetToStart();
        var a = Rate(alpha); if (shrink) a = 1 - a;
        var c = p; var angle = spin * (a - 1);
        Target.ApplyPointFunction(q => c + ((q - c) * a).Rotate(angle));
    }
    protected internal override void Finish(Scene scene) { ResetToStart(); if (shrink) scene.Remove(Target); }
}

/// <summary>Rotates an object by an angle (radians) around a point, following a true circular path.</summary>
public sealed class Rotation : MobjectAnimation
{
    readonly double angle; readonly Vec2? about; Vec2 c;
    public Rotation(Mobject target, double angle, Vec2? about = null) : base(target) { this.angle = angle; this.about = about; }
    public override string Label => "Rotate";
    protected internal override void Begin(Scene scene) { base.Begin(scene); c = about ?? Target.Center; }
    protected internal override void Interpolate(double alpha)
    {
        ResetToStart();
        var a = angle * Rate(alpha); var cc = c;
        Target.ApplyPointFunction(p => p.RotateAbout(a, cc));
    }
    protected internal override void Finish(Scene scene) { Interpolate(1); }
}

/// <summary>Moves an object so its centre travels along another object's outline.</summary>
public sealed class MoveAlongPath : MobjectAnimation
{
    readonly Mobject path; VPath route = VPath.Empty; Vec2 c0;
    readonly bool rotate;
    public MoveAlongPath(Mobject target, Mobject path, bool rotateAlong = false) : base(target) { this.path = path; rotate = rotateAlong; RateFunc = Ease.Linear; }
    protected internal override void Begin(Scene scene) { base.Begin(scene); route = path.CombinedPath(); c0 = Target.Center; }
    protected internal override void Interpolate(double alpha)
    {
        ResetToStart();
        var a = Rate(alpha);
        var dest = route.PointAt(a); var c = c0;
        if (rotate) { var ang = route.TangentAt(a).Angle; Target.ApplyPointFunction(p => (p - c).Rotate(ang) + dest); }
        else Target.ApplyPointFunction(p => p - c + dest);
    }
    protected internal override void Finish(Scene scene) { Interpolate(1); }
}

/// <summary>Briefly enlarges and recolours an object to draw attention to it.</summary>
public sealed class Indicate : MobjectAnimation
{
    readonly double scale; readonly Color color; Vec2 c;
    public Indicate(Mobject target, double scale = 1.2, Color? color = null) : base(target) { this.scale = scale; this.color = color ?? Palette.Yellow; RateFunc = Ease.ThereAndBack; }
    protected internal override void Begin(Scene scene) { base.Begin(scene); c = Target.Center; }
    protected internal override void Interpolate(double alpha)
    {
        ResetToStart();
        var a = Rate(alpha); var f = 1 + (scale - 1) * a; var cc = c;
        Target.ApplyPointFunction(p => cc + (p - cc) * f);
        foreach (var (m, s) in start!.Items) { m.FillColor = Color.Lerp(s.Fill, color, a); m.StrokeColor = Color.Lerp(s.Stroke, color, a); }
    }
    protected internal override void Finish(Scene scene) => ResetToStart();
}

/// <summary>Shakes an object briefly.</summary>
public sealed class Wiggle : MobjectAnimation
{
    readonly double scale, angle; Vec2 c;
    public Wiggle(Mobject target, double scale = 1.1, double angle = 0.06 * Math.PI) : base(target) { this.scale = scale; this.angle = angle; RateFunc = Ease.Linear; RunTime = 2; }
    protected internal override void Begin(Scene scene) { base.Begin(scene); c = Target.Center; }
    protected internal override void Interpolate(double alpha)
    {
        ResetToStart();
        var a = Rate(alpha); var f = 1 + (scale - 1) * Ease.ThereAndBack(a); var r = angle * Ease.Wiggle(a); var cc = c;
        Target.ApplyPointFunction(p => cc + ((p - cc) * f).Rotate(r));
    }
    protected internal override void Finish(Scene scene) => ResetToStart();
}

/// <summary>Draws a temporary outline around an object, then removes it.</summary>
public sealed class Circumscribe : Animation
{
    readonly Mobject target; readonly Color color; readonly double buff; readonly bool circle;
    Mobject? frame;
    public Circumscribe(Mobject target, Color? color = null, double buff = 0.15, bool circle = false)
    { this.target = target; this.color = color ?? Palette.Yellow; this.buff = buff; this.circle = circle; RateFunc = Ease.Linear; RunTime = 1.4; }
    protected internal override void Begin(Scene scene)
    {
        if (circle)
        {
            var r = Math.Max(target.Width, target.Height) / 2 + buff;
            frame = new Circle(r, color).MoveTo(target.Center);
        }
        else frame = new SurroundingRectangle(target, color, buff);
        frame.ZIndex = 1000;
        scene.Add(frame);
    }
    protected internal override void Interpolate(double alpha)
    {
        var a = Ease.Smooth(Math.Clamp(alpha, 0, 1));
        frame!.DrawFrom = a < 0.5 ? 0 : a * 2 - 1;
        frame.DrawTo = Math.Min(1, a * 2);
    }
    protected internal override void Finish(Scene scene) => scene.Remove(frame!);
}

/// <summary>A burst of short lines radiating from a point.</summary>
public sealed class Flash : Animation
{
    readonly Vec2 point; readonly Color color; readonly double radius; readonly int lines;
    Group? burst;
    public Flash(Vec2 point, Color? color = null, double radius = 0.8, int lines = 12)
    { this.point = point; this.color = color ?? Palette.Yellow; this.radius = radius; this.lines = lines; RateFunc = Ease.Linear; }
    protected internal override void Begin(Scene scene)
    {
        burst = new Group();
        for (int i = 0; i < lines; i++)
        {
            var dir = Vec2.Polar(1, 2 * Math.PI * i / lines);
            burst.Add(new Line(point + dir * radius * 0.4, point + dir * radius, color) { StrokeWidth = 3 });
        }
        burst.ZIndex = 1000;
        scene.Add(burst);
    }
    protected internal override void Interpolate(double alpha)
    {
        var a = Ease.Smooth(Math.Clamp(alpha, 0, 1));
        foreach (var l in burst!.Children) { l.DrawFrom = a; l.DrawTo = Math.Min(1, a * 2); }
    }
    protected internal override void Finish(Scene scene) => scene.Remove(burst!);
}

/// <summary>Does nothing for its duration. Useful inside groups and successions.</summary>
public sealed class Pause : Animation
{
    public Pause(double seconds = 1) { RunTime = seconds; }
    protected internal override void Interpolate(double alpha) { }
}

/// <summary>Runs arbitrary code each frame with eased progress 0→1. The callback must set state absolutely (not incrementally).</summary>
public sealed class Custom : Animation
{
    readonly Mobject target; readonly Action<Mobject, double> step; FamilyState? s;
    public Custom(Mobject target, Action<Mobject, double> step) { this.target = target; this.step = step; }
    protected internal override void Begin(Scene scene) { scene.AddIfMissing(target); s = new FamilyState(target); }
    protected internal override void Interpolate(double alpha) { s!.Restore(); step(target, Rate(alpha)); }
}
