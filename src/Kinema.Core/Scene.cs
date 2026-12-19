namespace Kinema;

/// <summary>A recorded piece of the timeline: one Play or Wait call.</summary>
public sealed class TimelineSegment
{
    public double Start { get; internal set; }
    public double Duration { get; internal set; }
    public double End => Start + Duration;
    /// <summary>Short description, e.g. "Create, FadeIn" or "Wait".</summary>
    public string Label { get; internal set; } = "";
    /// <summary>Line in the script that produced this segment (1-based), or 0 if unknown.</summary>
    public int Line { get; internal set; }
    /// <summary>Part of the same Play call as the segment before it.</summary>
    internal bool Continues;
    internal bool IsWait => Animations.Length == 0;
    internal Animation[] Animations = Array.Empty<Animation>();
    internal Snapshot Snapshot = null!;
}

internal sealed class Snapshot
{
    public (Mobject M, MobjectState S)[] States = Array.Empty<(Mobject, MobjectState)>();
    public Mobject[] SceneList = Array.Empty<Mobject>();
}

/// <summary>Holds everything on screen and the recorded timeline. Your script builds one automatically; use the global functions (Play, Wait, Add…) to drive it.</summary>
public sealed class Scene
{
    [ThreadStatic] internal static Scene? current;
    /// <summary>The scene currently being built by a script (null while rendering).</summary>
    public static Scene? Current => current;

    public const double DefaultFrameWidth = 8.0 * 16 / 9;
    public const double DefaultFrameHeight = 8.0;
    /// <summary>Safety limits so a runaway loop can't hang the editor.</summary>
    public static int MaxSegments { get; set; } = 5000;
    public static double MaxDuration { get; set; } = 3600;

    internal readonly List<Mobject> registry = new();
    readonly HashSet<Mobject> registered = new(ReferenceEqualityComparer.Instance);
    internal readonly List<Mobject> mobjects = new();
    readonly List<TimelineSegment> segments = new();
    readonly List<SceneStop> stops = new();
    readonly List<(int Stop, int Segment, string Text)> notes = new();
    Snapshot? finalSnapshot;

    public Scene()
    {
        Camera = new CameraFrame();
        Register(Camera);
    }

    /// <summary>The camera. Animate it to pan and zoom: <c>Play(Camera.Animate.Scale(0.5).MoveTo(dot))</c>.</summary>
    public CameraFrame Camera { get; }
    public Color Background { get; set; } = Color.Hex("#0b0d12");
    /// <summary>Top-level objects currently on screen, in drawing order.</summary>
    public IReadOnlyList<Mobject> Mobjects => mobjects;
    public IReadOnlyList<TimelineSegment> Segments => segments;
    /// <summary>Total length of the timeline in seconds.</summary>
    public double Duration => segments.Count == 0 ? 0 : segments[^1].End;
    /// <summary>Time reached so far while building.</summary>
    public double Time { get; private set; }
    /// <summary>Suggested frames per second for export.</summary>
    public int FrameRate { get; set; } = 60;
    /// <summary>Font for Text objects that don't name one.</summary>
    public string DefaultFont { get; set; } = Fonts.Standard;
    /// <summary>Problems worth telling the user about that didn't stop the script (message, script line or 0).</summary>
    public IReadOnlyList<(string Message, int Line)> Warnings => warnings;
    readonly List<(string, int)> warnings = new();

    internal static string ResolveFont(string? font)
    {
        var s = current;
        var name = string.IsNullOrWhiteSpace(font) ? s?.DefaultFont ?? Fonts.Standard : font;
        if (s != null) s.CheckFont(name);
        return name;
    }
    internal void CheckFont(string name)
    {
        if (Fonts.IsAvailable(name) || warnings.Any(w => w.Item1.Contains("“" + name + "”"))) return;
        warnings.Add(($"The font “{name}” isn't installed on this computer, so a similar one is shown.", Api.CallerLine()));
    }
    public bool IsFinished => finalSnapshot != null;

    internal void Register(Mobject m)
    {
        if (finalSnapshot != null) return;
        if (registered.Add(m)) registry.Add(m);
    }

    /// <summary>Makes this scene the target for global functions on the current thread.</summary>
    public IDisposable Activate()
    {
        var prev = current; current = this;
        return new Restorer(() => current = prev);
    }
    sealed class Restorer(Action a) : IDisposable { public void Dispose() => a(); }

    // ---------------- building ----------------

    bool InScene(Mobject m)
    {
        foreach (var top in mobjects) foreach (var f in top.Family()) if (ReferenceEquals(f, m)) return true;
        return false;
    }

    /// <summary>Adds objects to the screen (no animation). Objects already on screen are moved to the front.</summary>
    public void Add(params Mobject[] items)
    {
        foreach (var m in items)
        {
            mobjects.Remove(m);
            mobjects.Add(m);
        }
    }
    internal void AddIfMissing(Mobject m)
    {
        if (m is CameraFrame or ValueTracker || InScene(m)) return;
        // a Group that only references parts already on screen (e.g. text.Part("x")) must not be drawn twice
        var leaves = m.Family().Where(f => !f.Path.IsEmpty).ToList();
        if (leaves.Count > 0 && leaves.All(InScene)) return;
        mobjects.Add(m);
    }
    /// <summary>Removes objects from the screen (no animation).</summary>
    public void Remove(params Mobject[] items)
    {
        foreach (var m in items)
        {
            if (!mobjects.Remove(m))
                foreach (var top in mobjects.ToArray()) RemoveFromFamily(top, m);
        }
    }
    static void RemoveFromFamily(Mobject parent, Mobject m)
    {
        if (parent.children.Remove(m)) return;
        foreach (var c in parent.children) RemoveFromFamily(c, m);
    }
    internal void ReplaceTop(Mobject oldM, Mobject newM)
    {
        var i = mobjects.IndexOf(oldM);
        if (i >= 0) mobjects[i] = newM; else mobjects.Add(newM);
    }
    internal int IndexOf(Mobject m) => mobjects.IndexOf(m);
    internal void Insert(int index, Mobject m) { if (index < 0 || index > mobjects.Count) mobjects.Add(m); else mobjects.Insert(index, m); }
    /// <summary>Removes everything from the screen.</summary>
    public void Clear() => mobjects.Clear();

    internal Dictionary<Mobject, MobjectState> CaptureAll()
    {
        var d = new Dictionary<Mobject, MobjectState>(registry.Count, ReferenceEqualityComparer.Instance);
        foreach (var m in registry) d[m] = m.Capture();
        return d;
    }

    Snapshot TakeSnapshot()
    {
        var s = new (Mobject, MobjectState)[registry.Count];
        for (int i = 0; i < s.Length; i++) s[i] = (registry[i], registry[i].Capture());
        return new Snapshot { States = s, SceneList = mobjects.ToArray() };
    }

    void RestoreSnapshot(Snapshot s)
    {
        foreach (var (m, st) in s.States) m.Restore(st);
        mobjects.Clear(); mobjects.AddRange(s.SceneList);
    }

    void CheckLimits(double duration)
    {
        if (finalSnapshot != null) throw new InvalidOperationException("This scene has already finished building.");
        if (segments.Count >= MaxSegments) throw new InvalidOperationException($"More than {MaxSegments} Play/Wait calls — is there an endless loop?");
        if (Time + duration > MaxDuration) throw new InvalidOperationException($"The animation is longer than {MaxDuration} seconds — is there an endless loop?");
        if (double.IsNaN(duration) || duration < 0) throw new ArgumentException("Durations must be zero or positive.");
    }

    /// <summary>Plays animations at the same time. The call lasts as long as the longest one.</summary>
    public void Play(Animation[] animations, int line = 0)
    {
        if (animations.Length == 0) return;
        // A lone Succession becomes several consecutive segments so each step starts from the right state.
        if (animations.Length == 1 && animations[0] is Succession seq)
        {
            int first = segments.Count;
            foreach (var a in seq.Items) Play(new[] { a }, line);
            for (int i = first + 1; i < segments.Count; i++) segments[i].Continues = true;
            return;
        }
        double duration = animations.Max(a => a.Delay + a.RunTime);
        CheckLimits(duration);
        foreach (var a in animations) a.Begin(this);
        var seg = new TimelineSegment
        {
            Start = Time, Duration = duration, Line = line, Animations = animations,
            Label = string.Join(", ", animations.Select(a => a.Label)), Snapshot = TakeSnapshot(),
        };
        segments.Add(seg);
        foreach (var a in animations) a.Finish(this);
        Time += duration;
        RunUpdaters(Time);
    }

    /// <summary>Holds the current picture for some seconds (updaters keep running).</summary>
    public void Wait(double seconds = 1, int line = 0)
    {
        if (seconds <= 0) return;
        CheckLimits(seconds);
        segments.Add(new TimelineSegment { Start = Time, Duration = seconds, Line = line, Label = "Wait", Snapshot = TakeSnapshot() });
        Time += seconds;
        RunUpdaters(Time);
    }

    /// <summary>Marks a place where a presentation waits for a key or click. Takes no time in the preview or in a video.</summary>
    public void WaitForClick(int line = 0) => AddStop(null, line);

    /// <summary>Runs <paramref name="body"/>, and repeats what it played in a presentation until the presenter moves on.</summary>
    public void LoopUntilClick(Action body, int line = 0)
    {
        double from = Time;
        body();
        AddStop(Time > from ? from : null, line);
    }

    void AddStop(double? loopFrom, int line)
    {
        CheckLimits(0);
        if (stops.Count >= MaxSegments) throw new InvalidOperationException($"More than {MaxSegments} stops — is there an endless loop?");
        // a stop inside the part that repeats cuts it short
        if (loopFrom is { } f && stops.Count > 0 && stops[^1].Time > f) loopFrom = stops[^1].Time < Time ? stops[^1].Time : null;
        stops.Add(new SceneStop(Time, segments.Count, TakeSnapshot(), loopFrom, line));
    }

    /// <summary>Adds speaker notes to the step being built.</summary>
    public void AddNotes(string text) { if (finalSnapshot == null && !string.IsNullOrWhiteSpace(text)) notes.Add((stops.Count, segments.Count, text.Trim())); }

    void RunUpdaters(double time)
    {
        foreach (var m in mobjects.ToArray()) m.RunUpdaters(time);
        Camera.RunUpdaters(time);
    }

    /// <summary>Called when the script ends. After this the scene can be seeked and rendered.</summary>
    public void Finish()
    {
        if (finalSnapshot != null) return;
        RunUpdaters(Time);
        finalSnapshot = TakeSnapshot();
    }

    // ---------------- playback ----------------

    /// <summary>Puts every object into its state at <paramref name="time"/> seconds.</summary>
    public void Seek(double time)
    {
        Invariant(() => SeekCore(time));
    }

    /// <summary>Updaters may format numbers; this keeps the output identical on every machine.</summary>
    static void Invariant(Action act)
    {
        var culture = System.Globalization.CultureInfo.CurrentCulture;
        System.Globalization.CultureInfo.CurrentCulture = System.Globalization.CultureInfo.InvariantCulture;
        try { act(); }
        finally { System.Globalization.CultureInfo.CurrentCulture = culture; }
    }

    void SeekCore(double time)
    {
        if (finalSnapshot == null) Finish();
        if (segments.Count == 0 || time >= Duration)
        {
            RestoreSnapshot(finalSnapshot!);
            RunUpdaters(Math.Max(time, Duration));
            return;
        }
        time = Math.Max(0, time);
        int lo = 0, hi = segments.Count - 1;
        while (lo < hi) { int mid = (lo + hi + 1) / 2; if (segments[mid].Start <= time) lo = mid; else hi = mid - 1; }
        var seg = segments[lo];
        RestoreSnapshot(seg.Snapshot);
        var local = time - seg.Start;
        foreach (var a in seg.Animations)
        {
            var alpha = a.RunTime <= 0 ? 1 : Math.Clamp((local - a.Delay) / a.RunTime, 0, 1);
            a.Interpolate(alpha);
        }
        RunUpdaters(time);
    }

    // ---------------- presenting ----------------

    /// <summary>Whether the script says where a presentation waits. If not, it waits after every Play.</summary>
    public bool HasStops => stops.Count > 0;
    /// <summary>Times at which the script asks to wait for a key.</summary>
    public IEnumerable<(double Time, bool Loops, int Line)> Stops => stops.Select(s => (s.Time, s.LoopFrom != null, s.Line));

    internal List<PresentationStep> PresentationSteps()
    {
        if (finalSnapshot == null) Finish();
        var steps = new List<PresentationStep>();
        int from = 0; // first segment of the step being made
        void Step(int to, double? loop, Snapshot? picture, int line, Func<(int Stop, int Segment, string Text), bool> mine)
        {
            double start = from < segments.Count ? segments[from].Start : Duration, end = to > 0 ? segments[to - 1].End : 0, settled = start;
            for (int i = from; i < to; i++) if (!segments[i].IsWait) settled = segments[i].End;
            steps.Add(new PresentationStep { Start = Math.Min(start, end), End = end, Settled = settled, LoopFrom = loop, Line = line, Snapshot = picture, Segment = to, Notes = string.Join("\n", notes.Where(mine).Select(n => n.Text)) });
            from = to;
        }
        if (HasStops)
        {
            for (int k = 0; k < stops.Count; k++) { int at = k; Step(stops[k].Segment, stops[k].LoopFrom, stops[k].Snapshot, stops[k].Line, n => n.Stop == at); }
            // whatever comes after the last stop is a step too, unless nothing does
            if (from < segments.Count || !SamePicture(stops[^1].Snapshot, finalSnapshot!)) Step(segments.Count, null, finalSnapshot, 0, n => n.Stop == stops.Count);
            return steps;
        }
        // one step for each Play, with the waits that follow it
        for (int i = 0; i < segments.Count; i++)
        {
            bool played = !segments[i].IsWait || Enumerable.Range(from, i - from).Any(k => !segments[k].IsWait);
            bool last = i == segments.Count - 1;
            if (!last && (!played || segments[i + 1].IsWait || segments[i + 1].Continues)) continue;
            int first = from, to = i + 1;
            Step(to, null, last ? finalSnapshot : null, segments[i].Line, n => n.Segment >= first && (last || n.Segment < to));
        }
        if (steps.Count == 0) Step(0, null, finalSnapshot, 0, _ => true);
        return steps;
    }

    static bool SamePicture(Snapshot a, Snapshot b)
    {
        if (!a.SceneList.SequenceEqual(b.SceneList)) return false;
        var was = new Dictionary<Mobject, MobjectState>(ReferenceEqualityComparer.Instance);
        var now = new Dictionary<Mobject, MobjectState>(ReferenceEqualityComparer.Instance);
        foreach (var (m, s) in a.States) was[m] = s;
        foreach (var (m, s) in b.States) now[m] = s;
        // things that update themselves are redrawn all the time, which isn't a change
        var alive = new HashSet<Mobject>(ReferenceEqualityComparer.Instance);
        void Mark(Mobject m) { if (alive.Add(m) && now.TryGetValue(m, out var s)) foreach (var c in s.Children) Mark(c); }
        foreach (var (m, s) in b.States) if (s.Updaters.Length > 0) Mark(m);
        // objects made later only count if something on screen shows them, which changes the list or a parent's children
        return b.States.All(x => alive.Contains(x.M) || !was.TryGetValue(x.M, out var s) || s.SameAs(x.S));
    }

    /// <summary>Puts every object into its state where a presentation step waits. That can differ from <see cref="Seek"/> at the same time, which shows the start of what comes next.</summary>
    internal void SeekStop(PresentationStep step) => Invariant(() =>
    {
        if (step.Snapshot is { } picture) RestoreSnapshot(picture);
        else
        {
            var seg = segments[step.Segment - 1];
            RestoreSnapshot(seg.Snapshot);
            foreach (var a in seg.Animations) a.Interpolate(1);
        }
        RunUpdaters(step.End);
    });

    /// <summary>The segment playing at a given time (or null).</summary>
    public TimelineSegment? SegmentAt(double time)
    {
        foreach (var s in segments) if (time >= s.Start && time < s.End) return s;
        return segments.Count > 0 && time >= Duration ? segments[^1] : null;
    }

    /// <summary>Leaf objects that should be drawn right now, sorted by ZIndex (stable).</summary>
    public List<Mobject> DrawList()
    {
        var list = new List<Mobject>();
        foreach (var m in mobjects) m.CollectVisible(list);
        return list.Select((m, i) => (m, i)).OrderBy(x => x.m.ZIndex).ThenBy(x => x.i).Select(x => x.m).ToList();
    }
}
