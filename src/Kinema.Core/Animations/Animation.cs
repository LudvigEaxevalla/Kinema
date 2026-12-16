namespace Kinema;

/// <summary>Base class for all animations. Pass animations to <c>Play(...)</c>. Chain <see cref="Duration"/>, <see cref="Easing"/>, <see cref="Lag"/> and <see cref="After"/> to customise them.</summary>
public abstract class Animation
{
    /// <summary>Length in seconds (default 1).</summary>
    public double RunTime { get; set; } = 1;
    /// <summary>Seconds to wait after Play starts before this animation begins.</summary>
    public double Delay { get; set; }
    /// <summary>Easing applied to progress (default <see cref="Ease.Smooth"/>).</summary>
    public Func<double, double> RateFunc { get; set; } = Ease.Smooth;
    /// <summary>For objects with several parts: 0 = all parts together, 1 = one after another.</summary>
    public double LagRatio { get; set; }
    /// <summary>Text shown on the timeline.</summary>
    public virtual string Label => GetType().Name;

    /// <summary>Sets the length in seconds.</summary>
    public Animation Duration(double seconds) { RunTime = seconds; return this; }
    /// <summary>Sets the easing function, e.g. <c>.Easing(Ease.Linear)</c>.</summary>
    public Animation Easing(Func<double, double> rate) { RateFunc = rate; return this; }
    /// <summary>Delays this animation inside its Play call.</summary>
    public Animation After(double seconds) { Delay = seconds; return this; }
    /// <summary>Sets the lag between parts (0 = together, 1 = one after another).</summary>
    public Animation Lag(double ratio) { LagRatio = ratio; return this; }

    /// <summary>Called once when the animation starts (while the script runs). Capture the starting state here.</summary>
    protected internal virtual void Begin(Scene scene) { }
    /// <summary>Sets the scene to progress <paramref name="alpha"/> (0–1, linear time). Must not depend on previous calls.</summary>
    protected internal abstract void Interpolate(double alpha);
    /// <summary>Called once after the animation ends (while the script runs).</summary>
    protected internal virtual void Finish(Scene scene) => Interpolate(1);

    /// <summary>Eased progress.</summary>
    protected double Rate(double alpha) => RateFunc(Math.Clamp(alpha, 0, 1));

    /// <summary>Progress of part <paramref name="index"/> of <paramref name="count"/> under the current lag ratio.</summary>
    protected double PartAlpha(double alpha, int index, int count)
    {
        if (count <= 1 || LagRatio <= 0) return alpha;
        double full = (count - 1) * LagRatio + 1;
        double start = index * LagRatio / full, end = (index * LagRatio + 1) / full;
        return Math.Clamp((alpha - start) / (end - start), 0, 1);
    }
}

/// <summary>Remembers the state of an object's family so animations can rebuild each frame from a fixed starting point.</summary>
internal sealed class FamilyState
{
    readonly List<(Mobject M, MobjectState S)> items = new();
    public FamilyState(Mobject root) { foreach (var m in root.Family()) items.Add((m, m.Capture())); }
    public void Restore() { foreach (var (m, s) in items) m.Restore(s); }
    public IReadOnlyList<(Mobject M, MobjectState S)> Items => items;
}

/// <summary>Base for animations that act on one object and rebuild it from its starting state each frame.</summary>
public abstract class MobjectAnimation : Animation
{
    /// <summary>The animated object.</summary>
    public Mobject Target { get; }
    internal FamilyState? start;
    protected MobjectAnimation(Mobject target) { Target = target; }
    protected internal override void Begin(Scene scene) { scene.AddIfMissing(Target); start = new FamilyState(Target); }
    /// <summary>Restores the object to how it was when the animation began.</summary>
    protected void ResetToStart() => start?.Restore();
    /// <summary>Leaf objects that have geometry.</summary>
    protected List<Mobject> Leaves() => Target.Family().Where(m => !m.Path.IsEmpty).ToList();
}
