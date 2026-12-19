using Kinema;
using Kinema.Scripting;

/// <summary>Where a presentation stops, what is on screen there, and what the keys do.</summary>
static class PresentationTests
{
    static Presentation Make(string code)
    {
        var (c, run) = ScriptCompiler.Build(code, TimeSpan.FromSeconds(10));
        if (!c.Success || run!.Error != null) throw new Exception(run?.Error ?? string.Join("; ", c.Diagnostics.Select(d => d.Message)));
        return new Presentation(run.Scene!);
    }
    static int Drawn(Presentation p) { p.Show(); return p.Scene.DrawList().Count(m => !m.Path.IsEmpty && m.Opacity > 0); }
    static void Run(Presentation p, double seconds) { for (double t = 0; t < seconds; t += 0.05) p.Advance(0.05); }

    public static void Run(Action<string, bool, string> check)
    {
        // ---------- marked stops ----------
        var p = Make("""
            var a = new Circle(); var b = new Square();
            Notes("one"); Notes("more");
            Play(Create(a)); Wait(1);
            WaitForClick();
            ClearScreen(); Add(b);
            Play(b.Animate.Shift(Right * 3));
            Play(b.Animate.Shift(Left * 3));
            WaitForClick();
            Notes("last");
            Play(FadeOut(b));
            """);
        check("steps end at the stops", p.Steps.Select(s => (s.Start, s.End)).SequenceEqual(new[] { (0.0, 2.0), (2, 4), (4, 5) }) && !p.Automatic, string.Join(";", p.Steps.Select(s => $"{s.Start}-{s.End}")));
        check("notes belong to their step", p.Steps[0].Notes == "one\nmore" && p.Steps[1].Notes == "" && p.Steps[2].Notes == "last", "");
        check("the first step plays by itself and then waits", p.IsPlaying && !Then(p, 5).IsPlaying && p.Index == 0 && p.Time == 2, $"{p.Index} {p.Time}");
        p.Show();
        check("what the script does after a stop isn't visible until then", p.Scene.DrawList().OfType<Circle>().Any() && !p.Scene.DrawList().OfType<Square>().Any(), string.Join(",", p.Scene.DrawList()));
        p.Next(); p.Show();
        check("a key press plays the next step", p.Index == 1 && p.IsPlaying && p.Scene.DrawList().OfType<Square>().Any() && !p.Scene.DrawList().OfType<Circle>().Any(), $"{p.Index}");
        Run(p, 0.5); p.Next();
        check("a key press while it moves completes the step", p.Index == 1 && !p.IsPlaying && p.Time == 4, $"{p.Index} {p.Time}");
        p.Back(); check("back goes to the previous stop", p.Index == 0 && !p.IsPlaying && p.Time == 2, $"{p.Index} {p.Time}");
        p.Next(); Run(p, 3); p.Next(); Run(p, 3); p.Next();
        check("after the last step it ends", p.Ended && p.Index == 2, "");
        p.Back(); check("and back returns from the end", !p.Ended && p.Index == 2 && p.Time == 5, "");
        p.Start(0); Run(p, 1.5); p.Next();
        check("during a Wait, a key press goes straight on", p.Index == 1, p.Index.ToString());
        check("the step at a moment is found", p.StepAt(1) == 0 && p.StepAt(2) == 1 && p.StepAt(99) == 2, "");

        // ---------- nothing marked ----------
        p = Make("Wait(0.5);\nvar a = new Circle(); var b = new Square();\nPlay(Create(a));\nWait(1);\nAdd(b);\nPlay(Succession(FadeOut(a), FadeOut(b)));\nAdd(new Dot());");
        check("without stops it waits after every Play", p.Automatic && p.Steps.Select(s => (s.Start, s.End)).SequenceEqual(new[] { (0.0, 2.5), (2.5, 4.5) }), string.Join(";", p.Steps.Select(s => $"{s.Start}-{s.End}")));
        Run(p, 4); check("and shows the end of that Play", Drawn(p) == 1, Drawn(p).ToString());
        p.Next(); Run(p, 4); check("the last step ends with the final picture", Drawn(p) == 1 && p.Scene.DrawList()[0] is Dot, Drawn(p).ToString());
        p = Make("Add(new Circle());"); check("a still picture is one step", p.Steps.Count == 1 && !p.IsPlaying && Drawn(p) == 1, "");
        p = Make("// nothing"); check("an empty scene doesn't crash", p.Steps.Count == 1 && Drawn(p) == 0, "");

        // ---------- stops without any animation ----------
        p = Make("Add(new Circle()); WaitForClick(); Add(new Square()); WaitForClick(); Add(new Dot());");
        var seen = new List<int> { Drawn(p) }; p.Next(); seen.Add(Drawn(p)); p.Next(); seen.Add(Drawn(p));
        check("stops work between instant changes", seen.SequenceEqual(new[] { 1, 2, 3 }) && p.Steps.Count == 3, string.Join(",", seen));
        check("a stop at the very end adds no empty step", Make("Play(Create(new Circle())); WaitForClick();").Steps.Count == 1, "");
        check("not even with things that update themselves", Make("var d = new Dot(); var l = Always(() => new Line(Origin, d.Center + Up)); Add(l); Play(d.Animate.Shift(Right)); WaitForClick();").Steps.Count == 1, "");
        check("but a change after it does", Make("var c = new Circle(); Play(Create(c)); WaitForClick(); c.SetColor(Green);").Steps.Count == 2, "");

        // ---------- repeating ----------
        p = Make("""
            var s = new Square();
            Play(Create(s));
            LoopUntilClick(() => { Play(Rotate(s, TAU).Duration(2)); });
            Play(FadeOut(s));
            """);
        check("a loop repeats only its own part", p.Steps.Count == 2 && p.Steps[0].LoopFrom == 1, p.Steps[0].LoopFrom?.ToString() ?? "none");
        Run(p, 10); check("and goes on until a key press", p.Index == 0 && p.IsPlaying && p.Time is >= 1 and < 3, $"{p.Index} {p.Time}");
        p.Next(); check("which moves on at once", p.Index == 1 && p.IsPlaying, $"{p.Index}");
        p.Back(); check("going back starts it again", p.Index == 0 && p.IsPlaying && p.Time == 1, $"{p.Time}");
        p.Start(0); Run(p, 0.4); p.Next(); check("a key press before the loop goes to the loop", p.Index == 0 && p.Time == 1, $"{p.Index} {p.Time}");
        check("an empty loop is a plain stop", Make("Add(new Dot()); LoopUntilClick(() => { }); Add(new Circle());").Steps is [{ LoopFrom: null }, _], "");
        check("a stop inside a loop doesn't break it", Make("var s = new Square(); LoopUntilClick(() => { Play(Create(s)); WaitForClick(); Play(Indicate(s)); });").Steps is [{ LoopFrom: null }, { LoopFrom: 1 }], "");

        // ---------- limits and the normal timeline ----------
        var (_, plain) = ScriptCompiler.Build("Play(Create(new Circle())); WaitForClick(); Play(Create(new Square()));", TimeSpan.FromSeconds(10));
        check("stops take no time in the preview", plain!.Scene!.Duration == 2 && plain.Scene.Stops.Single() is (1, false, 1), string.Join(";", plain.Scene.Stops));
        var (_, many) = ScriptCompiler.Build("while (true) WaitForClick();", TimeSpan.FromSeconds(20));
        check("endless stops are caught", many!.Error?.Contains("endless loop") == true && !many.TimedOut, many.Error ?? "");
    }

    static Presentation Then(Presentation p, double seconds) { Run(p, seconds); return p; }
}
