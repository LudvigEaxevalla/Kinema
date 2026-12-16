namespace Kinema;

/// <summary>Easing (rate) functions: they map linear progress 0→1 to eased progress. Pass one to <see cref="Animation.Easing"/>.</summary>
public static class Ease
{
    /// <summary>Constant speed.</summary>
    public static readonly Func<double, double> Linear = t => t;
    /// <summary>Slow start, slow end (the default).</summary>
    public static readonly Func<double, double> Smooth = t =>
    {
        const double k = 10; double err = Sigmoid(-k / 2);
        return Math.Clamp((Sigmoid(k * (t - 0.5)) - err) / (1 - 2 * err), 0, 1);
    };
    /// <summary>Cubic slow start.</summary>
    public static readonly Func<double, double> In = t => t * t * t;
    /// <summary>Cubic slow end.</summary>
    public static readonly Func<double, double> Out = t => 1 - Math.Pow(1 - t, 3);
    /// <summary>Cubic slow start and end.</summary>
    public static readonly Func<double, double> InOut = t => t < 0.5 ? 4 * t * t * t : 1 - Math.Pow(-2 * t + 2, 3) / 2;
    /// <summary>Goes to the end and comes back (useful for Indicate-style effects).</summary>
    public static readonly Func<double, double> ThereAndBack = t => Smooth(t < 0.5 ? 2 * t : 2 - 2 * t);
    /// <summary>Starts fast, ends slow.</summary>
    public static readonly Func<double, double> RushFrom = t => 2 * Smooth(t / 2 + 0.5) - 1;
    /// <summary>Starts slow, ends fast.</summary>
    public static readonly Func<double, double> RushInto = t => 2 * Smooth(t / 2);
    /// <summary>Overshoots the target slightly, then settles.</summary>
    public static readonly Func<double, double> Back = t => { const double c1 = 1.70158, c3 = c1 + 1; return 1 + c3 * Math.Pow(t - 1, 3) + c1 * Math.Pow(t - 1, 2); };
    /// <summary>Springy overshoot that wobbles into place.</summary>
    public static readonly Func<double, double> Elastic = t => t is 0 or 1 ? t : Math.Pow(2, -10 * t) * Math.Sin((t * 10 - 0.75) * (2 * Math.PI / 3)) + 1;
    /// <summary>Bounces at the end like a dropped ball.</summary>
    public static readonly Func<double, double> Bounce = t =>
    {
        const double n1 = 7.5625, d1 = 2.75;
        if (t < 1 / d1) return n1 * t * t;
        if (t < 2 / d1) { t -= 1.5 / d1; return n1 * t * t + 0.75; }
        if (t < 2.5 / d1) { t -= 2.25 / d1; return n1 * t * t + 0.9375; }
        t -= 2.625 / d1; return n1 * t * t + 0.984375;
    };
    /// <summary>Wiggles back and forth and returns to the start.</summary>
    public static readonly Func<double, double> Wiggle = t => ThereAndBack(t) * Math.Sin(2 * Math.PI * 2 * t);
    /// <summary>Does nothing until the very end, then jumps.</summary>
    public static readonly Func<double, double> Instant = t => t >= 1 ? 1 : 0;

    /// <summary>Runs <paramref name="inner"/> but finishes early: the result reaches 1 at time <paramref name="end"/>.</summary>
    public static Func<double, double> Squish(Func<double, double> inner, double start, double end) =>
        t => t <= start ? inner(0) : t >= end ? inner(1) : inner((t - start) / (end - start));

    static double Sigmoid(double x) => 1 / (1 + Math.Exp(-x));
}
