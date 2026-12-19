using System.Runtime.CompilerServices;

namespace Kinema;

/// <summary>Everything available directly in a Kinema script: Play, Wait, Add, animation shortcuts, directions, colours and constants.</summary>
public static class Api
{
    static Scene S => Scene.Current ?? throw new InvalidOperationException("No scene is being built. Scene functions only work inside a Kinema script.");

    // ---------------- scene control ----------------

    /// <summary>Plays one or more animations at the same time: <c>Play(Create(circle), Write(title))</c>.</summary>
    public static void Play(params Animation[] animations) => S.Play(animations, CallerLine());
    /// <summary>Plays animations stretched/squeezed to last <paramref name="seconds"/>.</summary>
    public static void Play(double seconds, params Animation[] animations)
    {
        foreach (var a in animations) a.RunTime = seconds;
        S.Play(animations, CallerLine());
    }
    /// <summary>Pauses for some seconds (updaters keep running).</summary>
    public static void Wait(double seconds = 1, [CallerLineNumber] int line = 0) => S.Wait(seconds, line);
    /// <summary>In a presentation, stops here until you press a key or click. Takes no time in the preview or in a video. Start a presentation with F11.</summary>
    public static void WaitForClick([CallerLineNumber] int line = 0) => S.WaitForClick(line);
    /// <summary>In a presentation, repeats what is played inside until you press a key or click: <c>LoopUntilClick(() => { Play(Rotate(wheel, TAU)); });</c>. The preview and videos play it once.</summary>
    public static void LoopUntilClick(Action play, [CallerLineNumber] int line = 0) => S.LoopUntilClick(play, line);
    /// <summary>Speaker notes for the current step of a presentation. Only the presenter view shows them.</summary>
    public static void Notes(string text) => S.AddNotes(text);
    /// <summary>Puts objects on screen instantly.</summary>
    public static void Add(params Mobject[] mobjects) => S.Add(mobjects);
    /// <summary>Takes objects off screen instantly.</summary>
    public static void Remove(params Mobject[] mobjects) => S.Remove(mobjects);
    /// <summary>Removes everything from the screen instantly.</summary>
    public static void ClearScreen() => S.Clear();
    /// <summary>Sets the background colour.</summary>
    public static void Background(Color color) => S.Background = color;
    /// <summary>Sets the font for all Text created after this line, e.g. <c>DefaultFont("Georgia")</c>. Use the Font button to browse installed fonts.</summary>
    public static void DefaultFont(string family) { S.DefaultFont = family; S.CheckFont(family); }
    /// <summary>Sets the frames per second used when exporting.</summary>
    public static void FrameRate(int fps) => S.FrameRate = Math.Clamp(fps, 1, 240);
    /// <summary>The camera. Animate it to pan and zoom: <c>Play(Camera.Animate.Scale(0.5).MoveTo(dot))</c>.</summary>
    public static CameraFrame Camera => S.Camera;
    /// <summary>Current time on the timeline (seconds) while the script runs.</summary>
    public static double Time => S.Time;
    /// <summary>Objects currently on screen.</summary>
    public static IReadOnlyList<Mobject> OnScreen => S.Mobjects;
    /// <summary>Fades everything on screen out.</summary>
    public static void FadeOutAll(double seconds = 1, [CallerLineNumber] int line = 0)
    {
        var all = S.Mobjects.ToArray();
        if (all.Length == 0) return;
        S.Play(all.Select(m => (Animation)new FadeIn(m, Vec2.Zero, 1, true) { RunTime = seconds }).ToArray(), line);
    }

    internal static int CallerLine()
    {
        // Line numbers come from the script's stack frame (scripts are compiled with debug info).
        var st = new System.Diagnostics.StackTrace(2, true);
        foreach (var f in st.GetFrames())
        {
            var file = f.GetFileName();
            if (file != null && file.EndsWith(ScriptFileName, StringComparison.OrdinalIgnoreCase)) return f.GetFileLineNumber();
        }
        return 0;
    }
    /// <summary>File name scripts are compiled under (used to find line numbers).</summary>
    public const string ScriptFileName = "scene.cs";

    // ---------------- animations ----------------

    /// <summary>Draws the object's outline progressively.</summary>
    public static Animation Create(Mobject m) => new Create(m);
    /// <summary>Erases the outline progressively, then removes the object.</summary>
    public static Animation Uncreate(Mobject m) => new Create(m, true);
    /// <summary>Handwriting effect: outline then fill, part by part. Ideal for Text and MathTex.</summary>
    public static Animation Write(Mobject m) => new Write(m);
    /// <summary>Reverse of Write; removes the object at the end.</summary>
    public static Animation Unwrite(Mobject m) => new Write(m, true);
    /// <summary>Fades in, optionally sliding in from <c>-shift</c> or scaling from <paramref name="scale"/>.</summary>
    public static Animation FadeIn(Mobject m, Vec2? shift = null, double scale = 1) => new FadeIn(m, shift, scale);
    /// <summary>Fades out (optionally sliding by <paramref name="shift"/>), then removes the object.</summary>
    public static Animation FadeOut(Mobject m, Vec2? shift = null, double scale = 1) => new FadeIn(m, shift ?? Vec2.Zero, scale, true);
    /// <summary>Grows from its centre.</summary>
    public static Animation GrowFromCenter(Mobject m) => new GrowFromPoint(m);
    /// <summary>Grows from a point.</summary>
    public static Animation GrowFromPoint(Mobject m, Vec2 point) => new GrowFromPoint(m, point);
    /// <summary>Grows from one edge, e.g. <c>GrowFromEdge(bar, Down)</c>.</summary>
    public static Animation GrowFromEdge(Mobject m, Vec2 edge) => new GrowFromPoint(m, m.GetEdge(edge));
    /// <summary>Grows an arrow from its start point.</summary>
    public static Animation GrowArrow(Mobject arrow) => new GrowFromPoint(arrow, arrow.Start);
    /// <summary>Grows while spinning.</summary>
    public static Animation SpinInFromNothing(Mobject m, double angle = Math.PI) => new GrowFromPoint(m, null, angle);
    /// <summary>Shrinks to its centre, then removes the object.</summary>
    public static Animation ShrinkToCenter(Mobject m) => new GrowFromPoint(m, null, 0, true);
    /// <summary>Morphs <paramref name="source"/> into the look of <paramref name="target"/>. The source stays on screen (looking like the target).</summary>
    public static Animation Transform(Mobject source, Mobject target, double pathArc = 0) => new Transform(source, target, TransformMode.Become, pathArc);
    /// <summary>Morphs <paramref name="source"/> into <paramref name="target"/>, then replaces it: afterwards use <paramref name="target"/>.</summary>
    public static Animation ReplacementTransform(Mobject source, Mobject target, double pathArc = 0) => new Transform(source, target, TransformMode.Replace, pathArc);
    /// <summary>A copy of <paramref name="source"/> morphs into <paramref name="target"/>; the source stays.</summary>
    public static Animation TransformFromCopy(Mobject source, Mobject target, double pathArc = 0) => new Transform(source, target, TransformMode.FromCopy, pathArc);
    /// <summary>Rotates around the centre (or <paramref name="about"/>) along a true circular path. Angle in radians.</summary>
    public static Animation Rotate(Mobject m, double angle, Vec2? about = null) => new Rotation(m, angle, about);
    /// <summary>Moves the object along another object's outline.</summary>
    public static Animation MoveAlongPath(Mobject m, Mobject path, bool rotate = false) => new MoveAlongPath(m, path, rotate);
    /// <summary>Briefly scales up and highlights.</summary>
    public static Animation Indicate(Mobject m, double scale = 1.2, Color? color = null) => new Indicate(m, scale, color);
    /// <summary>Draws a temporary box (or circle) around the object.</summary>
    public static Animation Circumscribe(Mobject m, Color? color = null, bool circle = false) => new Circumscribe(m, color, circle: circle);
    /// <summary>A burst of lines at a point.</summary>
    public static Animation Flash(Vec2 point, Color? color = null, double radius = 0.8) => new Flash(point, color, radius);
    /// <summary>Shakes the object.</summary>
    public static Animation Wiggle(Mobject m) => new Wiggle(m);
    /// <summary>Animates with custom code: <paramref name="step"/> receives the object and eased progress 0→1, starting from the original state each frame.</summary>
    public static Animation Animate(Mobject m, Action<Mobject, double> step) => new Custom(m, step);
    /// <summary>Plays animations together, each starting <paramref name="lag"/> × (previous duration) after the previous one.</summary>
    public static Animation LaggedStart(double lag, params Animation[] animations) => new AnimationGroup(animations, lag);
    /// <summary>Plays animations together, staggered by 0.05.</summary>
    public static Animation LaggedStart(params Animation[] animations) => new AnimationGroup(animations, 0.05);
    /// <summary>Plays animations together as one unit.</summary>
    public static Animation Together(params Animation[] animations) => new AnimationGroup(animations, 0);
    /// <summary>Plays animations one after another.</summary>
    public static Animation Succession(params Animation[] animations) => new Succession(animations);
    /// <summary>An empty animation that just takes time (inside groups).</summary>
    public static Animation Pause(double seconds = 1) => new Pause(seconds);

    // ---------------- helpers ----------------

    /// <summary>An object rebuilt every frame from a function, e.g. <c>Always(() => new Line(a.Center, b.Center))</c>.</summary>
    public static Redraw Always(Func<Mobject> factory) => new(factory);
    /// <summary>Shorthand for <c>new Vec2(x, y)</c>.</summary>
    public static Vec2 V(double x, double y) => new(x, y);
    /// <summary>Linear interpolation between numbers.</summary>
    public static double Lerp(double a, double b, double t) => a + (b - a) * t;
    /// <summary>Interpolation between points.</summary>
    public static Vec2 Lerp(Vec2 a, Vec2 b, double t) => Vec2.Lerp(a, b, t);
    /// <summary>A colour from a hex string, e.g. <c>Hex("#ff8800")</c>.</summary>
    public static Color Hex(string hex) => Color.Hex(hex);
    /// <summary>A colour from 0–255 components.</summary>
    public static Color Rgb(int r, int g, int b) => Color.Rgb(r, g, b);
    /// <summary>A colour from hue (0–360), saturation and value (0–1).</summary>
    public static Color Hsv(double hue, double saturation = 1, double value = 1) => Color.Hsv(hue, saturation, value);
    /// <summary>Evenly spaced numbers from <paramref name="start"/> up to (not including) <paramref name="stop"/>.</summary>
    public static IEnumerable<double> Range(double start, double stop, double step = 1)
    {
        if (step == 0) throw new ArgumentException("step cannot be 0");
        for (double x = start; step > 0 ? x < stop - 1e-9 : x > stop + 1e-9; x += step) yield return x;
    }
    /// <summary>Random number generator with a fixed seed, so the preview is stable between edits.</summary>
    public static Random Rng => rng ??= new Random(1234);
    [ThreadStatic] static Random? rng;
    /// <summary>A random number between <paramref name="min"/> and <paramref name="max"/> (seeded, repeatable).</summary>
    public static double RandomRange(double min, double max) => min + Rng.NextDouble() * (max - min);
    internal static void ResetRandom() => rng = null;

    // ---------------- constants ----------------

    public const double PI = Math.PI;
    /// <summary>2π, a full turn in radians.</summary>
    public const double TAU = 2 * Math.PI;
    /// <summary>Multiply degrees by this to get radians: <c>90 * Degrees</c>.</summary>
    public const double Degrees = Math.PI / 180;
    /// <summary>Width of the default visible frame in scene units (≈14.2).</summary>
    public const double FrameWidth = Scene.DefaultFrameWidth;
    /// <summary>Height of the default visible frame in scene units (8).</summary>
    public const double FrameHeight = Scene.DefaultFrameHeight;

    public static readonly Vec2 Origin = new(0, 0);
    public static readonly Vec2 Up = new(0, 1);
    public static readonly Vec2 Down = new(0, -1);
    public static readonly Vec2 Left = new(-1, 0);
    public static readonly Vec2 Right = new(1, 0);
    /// <summary>Up-left.</summary>
    public static readonly Vec2 UL = new(-1, 1);
    /// <summary>Up-right.</summary>
    public static readonly Vec2 UR = new(1, 1);
    /// <summary>Down-left.</summary>
    public static readonly Vec2 DL = new(-1, -1);
    /// <summary>Down-right.</summary>
    public static readonly Vec2 DR = new(1, -1);

    public static readonly Color White = Palette.White;
    public static readonly Color Black = Palette.Black;
    public static readonly Color Gray = Palette.Gray;
    public static readonly Color LightGray = Palette.LightGray;
    public static readonly Color DarkGray = Palette.DarkGray;
    public static readonly Color Blue = Palette.Blue;
    public static readonly Color DarkBlue = Palette.DarkBlue;
    public static readonly Color Teal = Palette.Teal;
    public static readonly Color Green = Palette.Green;
    public static readonly Color Yellow = Palette.Yellow;
    public static readonly Color Gold = Palette.Gold;
    public static readonly Color Orange = Palette.Orange;
    public static readonly Color Red = Palette.Red;
    public static readonly Color Maroon = Palette.Maroon;
    public static readonly Color Pink = Palette.Pink;
    public static readonly Color Purple = Palette.Purple;
    public static readonly Color Brown = Palette.Brown;
}
