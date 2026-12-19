namespace Kinema;

/// <summary>A place where a presentation waits, as recorded while the script runs.</summary>
internal sealed record SceneStop(double Time, int Segment, Snapshot Snapshot, double? LoopFrom, int Line);

/// <summary>One step of a presentation: what plays after a key press, up to where it waits for the next one.</summary>
public sealed class PresentationStep
{
    public double Start { get; internal init; }
    public double End { get; internal init; }
    /// <summary>When set, the step repeats from this time until the presenter moves on.</summary>
    public double? LoopFrom { get; internal init; }
    /// <summary>When the last animation is over. Only waiting time follows.</summary>
    public double Settled { get; internal init; }
    /// <summary>What was given to Notes() in this step.</summary>
    public string Notes { get; internal init; } = "";
    /// <summary>Line in the script where the step stops, or 0.</summary>
    public int Line { get; internal init; }
    /// <summary>The picture at the stop. Null means “the end of the segment before <see cref="Segment"/>”.</summary>
    internal Snapshot? Snapshot;
    internal int Segment;
}

/// <summary>Plays a finished scene step by step. It keeps no clock of its own: call <see cref="Advance"/> for every frame, then <see cref="Show()"/>.</summary>
public sealed class Presentation
{
    public Presentation(Scene scene)
    {
        Scene = scene;
        Steps = scene.PresentationSteps();
        Start(0);
    }

    public Scene Scene { get; }
    public IReadOnlyList<PresentationStep> Steps { get; }
    /// <summary>True when the script marks no stops, so every animation waits for a key.</summary>
    public bool Automatic => !Scene.HasStops;
    public int Index { get; private set; }
    public PresentationStep Step => Steps[Index];
    public double Time { get; private set; }
    public bool IsPlaying { get; private set; }
    /// <summary>True after moving on from the last step.</summary>
    public bool Ended { get; private set; }
    bool looped;

    /// <summary>Plays a step from its beginning.</summary>
    public void Start(int index)
    {
        Index = Math.Clamp(index, 0, Steps.Count - 1);
        Ended = looped = false;
        Time = Step.Start;
        IsPlaying = Step.End > Step.Start;
    }

    /// <summary>Goes to where a step waits, without playing it.</summary>
    public void Finish(int index)
    {
        Start(index);
        if (Step.LoopFrom is { } from) { Time = from; looped = true; return; }
        Time = Step.End; IsPlaying = false;
    }

    /// <summary>The key press: plays the next step. While something is still moving, it completes that first.</summary>
    public void Next()
    {
        if (Ended) return;
        if (IsPlaying && Step.LoopFrom is { } from && !looped && Time < from) { Time = from; return; }
        if (IsPlaying && Step.LoopFrom == null && Time < Step.Settled) { Time = Step.End; IsPlaying = false; return; }
        if (Index < Steps.Count - 1) { Start(Index + 1); return; }
        Ended = true; IsPlaying = false;
    }

    /// <summary>Back to where the previous step waited. On the first step it plays that step again.</summary>
    public void Back()
    {
        if (Ended) Finish(Index);
        else if (Index == 0) Start(0);
        else Finish(Index - 1);
    }

    /// <summary>Moves time on while a step is playing.</summary>
    public void Advance(double seconds)
    {
        if (!IsPlaying) return;
        Time += seconds;
        if (Time < Step.End) return;
        if (Step.LoopFrom is { } from) { Time = from + (Time - from) % (Step.End - from); looped = true; }
        else { Time = Step.End; IsPlaying = false; }
    }

    /// <summary>The step that is on at a moment of the timeline.</summary>
    public int StepAt(double time)
    {
        for (int i = 0; i < Steps.Count; i++) if (time < Steps[i].End) return i;
        return Steps.Count - 1;
    }

    /// <summary>Puts the scene's objects in the state to draw now.</summary>
    public void Show() { if (IsPlaying) Scene.Seek(Time); else Scene.SeekStop(Step); }
    /// <summary>Puts the scene's objects in the state where a step waits (used for “up next”).</summary>
    public void Show(PresentationStep step) => Scene.SeekStop(step);
}
