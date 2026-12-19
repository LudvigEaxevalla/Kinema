// Checks for visual scripting: every node must turn into code that compiles and runs.
using Kinema.Scripting;
using Kinema.Visual;
using Graph = Kinema.Visual.Graph;

static class VisualTests
{
    static Node Feed(Graph g, PinType t) => t switch
    {
        PinType.TextObject => g.Add("text", values: ("text", "Hello there")),
        PinType.Axes => g.Add("axes"),
        PinType.Graph => Wire(g, g.Add("axes"), g.Add("plot"), "axes"),
        PinType.Tracker => g.Add("tracker"),
        PinType.Bool => g.Add("compare"),
        PinType.Number => g.Add("number"),
        _ => g.Add("circle"),
    };
    static Node Wire(Graph g, Node from, Node to, string pin) { if (!g.Connect(from.Id, "out", to.Id, pin)) throw new Exception($"{from.Type} → {to.Type}.{pin}: {g.WhyNot(from.Id, "out", to.Id, pin)}"); return to; }

    /// <summary>A graph that uses one node of a type, with everything it needs connected.</summary>
    static (Graph, Node) Around(NodeDef d)
    {
        var g = new Graph(); var start = g.Add("start");
        if (d.Id == "start") return (g, start);
        var n = g.Add(d.Id); if (d.Id == "change") n.Values["scale"] = "2";
        // axes and a graph that belong together
        Node? axes = null;
        foreach (var p in g.InputsOf(n).Where(p => p.Required || p.Repeats && p.Type == PinType.Object || d.Id == "foreach"))
        {
            if (p.Type == PinType.Flow) continue;
            if (p.Type == PinType.Axes) { axes = Feed(g, p.Type); Wire(g, axes, n, p.Id); }
            else if (p.Type == PinType.Graph && axes != null) Wire(g, Wire(g, axes, g.Add("plot"), "axes"), n, p.Id);
            else if (d.Id is "child" or "foreach" && p.Id == "obj") { var grp = g.Add("group"); Wire(g, g.Add("circle"), grp, "item1"); Wire(g, g.Add("square"), grp, "item2"); Wire(g, grp, n, p.Id); }
            else Wire(g, Feed(g, p.Type), n, p.Id);
        }
        Node step = n;
        if (!d.IsStep)
        {
            var type = d.Outputs[0].Type;
            (Node user, string pin) = type switch
            {
                PinType.Point => (g.Add("dot"), "at"), PinType.Number => (g.Add("circle"), "size"), PinType.Color => (g.Add("circle"), "color"),
                PinType.Text => (g.Add("text"), "text"), PinType.Bool => (g.Add("if"), "test"), PinType.Tracker => (g.Add("count"), "obj"), _ => (g.Add("show"), "obj"),
            };
            Wire(g, n, user, pin);
            step = user;
            if (type == PinType.Bool) { var x = g.Add("fadein"); Wire(g, g.Add("star"), x, "obj"); g.Connect(user.Id, "yes", x.Id, "in"); }
            else if (type is PinType.Point or PinType.Number or PinType.Color or PinType.Text) step = Wire(g, user, g.Add("show"), "obj");
        }
        else if (d.Kind == NodeKind.Flow)
            foreach (var o in d.Outputs.Where(o => o.Type == PinType.Flow && o.Id != "then"))
            {
                var x = g.Add("fadein"); Wire(g, g.Add("star"), x, "obj"); g.Connect(n.Id, o.Repeats ? o.Id + 1 : o.Id, x.Id, "in");
                if (o.Repeats) { var y = g.Add("create"); Wire(g, g.Add("square"), y, "obj"); g.Connect(n.Id, o.Id + 2, y.Id, "in"); }
            }
        if (!g.Connect(start.Id, "then", step.Id, "in")) throw new Exception("could not reach " + d.Id);
        var w = g.Add("wait"); g.Connect(step.Id, "then", w.Id, "in");
        return (g, n);
    }

    static string? Fault(Graph g, out GeneratedCode made)
    {
        made = Generator.Generate(g);
        if (made.Issues.Count > 0) return "issue: " + made.Issues[0].Message;
        var (c, run) = ScriptCompiler.Build(made.Code, TimeSpan.FromSeconds(10));
        if (!c.Success) return string.Join("; ", c.Diagnostics.Where(x => x.IsError).Select(x => x.Message)) + "\n" + made.Code;
        if (run!.Error != null) return run.Error + "\n" + made.Code;
        try { for (double t = 0; t <= run.Scene!.Duration; t += 0.31) run.Scene.Seek(t); } catch (Exception e) { return "seek: " + e.Message + "\n" + made.Code; }
        return null;
    }

    static string Changed(PinDef p) => p.Field switch
    {
        FieldKind.Number => p.Id is "decimals" or "sides" or "points" or "columns" or "every" ? "4" : p.Id is "index" ? "1" : p.Id is "x1" or "y1" or "to" ? "6" : p.Id is "from" or "x0" or "y0" ? "-1" : "1/2",
        FieldKind.Point => "1.5, -2 + 1", FieldKind.Color => "#ff8800", FieldKind.Check => "true", FieldKind.Font => "Cambria", FieldKind.Formula => "2^2 / 3", FieldKind.Text => "He said \"x\"", FieldKind.Lines => "Two\nlines", _ => p.Default,
    };

    static void Examples(Action<string, bool, string> check)
    {
        foreach (var (file, _) in VisualExamples.All)
        {
            var (code, graph, edited) = SceneFile.Read(File.ReadAllText(Path.Combine(VisualExamples.Folder, file)));
            var fault = graph == null ? "no graph inside" : edited ? "code and graph differ" : Generator.Generate(graph).Code.Trim() != code.Trim() ? "the generator now writes other code: run with “examples”" : Fault(graph, out var made) ?? made.Issues.FirstOrDefault()?.Message;
            check($"visual example {file}", fault == null, fault ?? "");
        }
    }

    public static void Run(Action<string, bool, string> check)
    {
        Examples(check);

        // ---------- every node, plain and with everything changed ----------
        int variants = 0; var faults = new List<string>();
        void Try(string name, Graph g) { variants++; if (Fault(g, out _) is { } f) faults.Add(name + ": " + f); }
        foreach (var d in Catalog.All)
        {
            Try(d.Id, Around(d).Item1);
            var (g, n) = Around(d);
            foreach (var p in g.InputsOf(n)) if (p.Field != FieldKind.None && g.Into(n.Id, p.Id) == null && !(d.Id == "part" && p.Id == "text")) n.Values[p.Id] = Changed(p);
            Try(d.Id + " (all changed)", g);
            foreach (var p in d.Inputs.Where(p => p.Choices != null))
                foreach (var ch in p.Choices!) { var (g2, n2) = Around(d); n2.Values[p.Id] = ch.Split('|')[0]; Try($"{d.Id}.{p.Id}={ch}", g2); }
            // numbers and points accept wires too
            var (g3, n3) = Around(d);
            foreach (var p in g3.InputsOf(n3).Where(p => p.Socket && !p.Required && p.Type is PinType.Number or PinType.Point && p.Socket && !p.Required))
            {
                if (p.Id is "x0" or "y0" or "x1" or "y1" or "xs" or "ys" or "from" or "to" or "step" or "sides" or "points" or "columns" or "index") continue;
                Wire(g3, g3.Add(p.Type == PinType.Number ? "tracker" : "square", values: p.Type == PinType.Number ? new[] { ("value", "1") } : Array.Empty<(string, string)>()), n3, p.Id);
            }
            Try(d.Id + " (wired)", g3);
        }
        check($"all {Catalog.All.Count} node types make working code ({variants} variants)", faults.Count == 0, faults.Count + " faults:\n" + string.Join("\n---\n", faults.Take(8)));

        // ---------- loops, branches, scopes ----------
        var flow = new Graph();
        var s = flow.Add("start"); var rep = flow.Add("repeat", values: ("times", "4")); flow.Connect(s.Id, "then", rep.Id, "in");
        var dot = flow.Add("dot"); var polar = flow.Add("polar", values: ("r", "3")); var ang = flow.Add("formula", values: ("f", "a * 90")); var rnd = flow.Add("random"); var rndDot = flow.Add("circle", values: ("size", "0.2"));
        flow.Connect(rep.Id, "index", ang.Id, "a"); flow.Connect(ang.Id, "out", polar.Id, "angle"); flow.Connect(polar.Id, "out", dot.Id, "at");
        var pt = flow.Add("point"); flow.Connect(rnd.Id, "out", pt.Id, "x"); flow.Connect(pt.Id, "out", rndDot.Id, "at");
        var plain = flow.Add("square");
        var a1 = flow.Add("grow"); var a2 = flow.Add("fadein"); var a3 = flow.Add("indicate"); var a4 = flow.Add("fadeout");
        flow.Connect(dot.Id, "out", a1.Id, "obj"); flow.Connect(rndDot.Id, "out", a2.Id, "obj"); flow.Connect(plain.Id, "out", a3.Id, "obj"); flow.Connect(plain.Id, "out", a4.Id, "obj");
        flow.Connect(rep.Id, "body", a1.Id, "in"); flow.Connect(a1.Id, "then", a2.Id, "in"); flow.Connect(a2.Id, "then", a3.Id, "in"); flow.Connect(rep.Id, "then", a4.Id, "in");
        var fault = Fault(flow, out var made);
        var lines = made.Code.Split('\n');
        check("loop: things that depend on the index or on chance are made inside, the rest outside", fault == null
            && lines.Any(l => l.StartsWith("var square")) && lines.Any(l => l.StartsWith("    var dot")) && lines.Any(l => l.StartsWith("    var circle")), fault ?? made.Code);
        check("loop: code lines know their nodes", made.NodesAt(made.LineOf(a4.Id)).Contains(a4.Id) && lines[made.LineOf(a4.Id) - 1].Contains("FadeOut"), made.Code);

        var late = flow.Add("recolor"); flow.Connect(dot.Id, "out", late.Id, "obj"); flow.Connect(a4.Id, "then", late.Id, "in");
        var lateCode = Generator.Generate(flow);
        check("using a loop's object after the loop is explained", lateCode.Issues.Any(i => i.Message.Contains("once the loop ends")), string.Join(";", lateCode.Issues) + lateCode.Code);

        var tog = new Graph(); s = tog.Add("start"); var t = tog.Add("together"); tog.Connect(s.Id, "then", t.Id, "in");
        var ball = tog.Add("circle"); var m1 = tog.Add("moveto"); var m2 = tog.Add("moveby"); var other = tog.Add("create"); var sq = tog.Add("square");
        tog.Connect(ball.Id, "out", m1.Id, "obj"); tog.Connect(ball.Id, "out", m2.Id, "obj"); tog.Connect(sq.Id, "out", other.Id, "obj");
        tog.Connect(t.Id, "branch1", m1.Id, "in"); tog.Connect(m1.Id, "then", m2.Id, "in"); tog.Connect(t.Id, "branch2", other.Id, "in");
        check("a third branch appears once two are used", tog.OutputsOf(t).Count(p => p.Id.StartsWith("branch")) == 3, "");
        fault = Fault(tog, out made);
        var (_, run) = ScriptCompiler.Build(made.Code, TimeSpan.FromSeconds(10)); run!.Scene!.Seek(9);
        check("branches play together and their steps in order", fault == null && run.Scene.Segments.Count == 1 && run.Scene.Duration == 2 && run.Scene.DrawList().Any(m => (m.Center - new Kinema.Vec2(4, 0)).Length < 0.01), fault ?? made.Code);

        // ---------- presenting ----------
        var talk = new Graph(); s = talk.Add("start"); var say = talk.Add("notes", values: ("text", "Hello\nthere")); var stop = talk.Add("click"); var again = talk.Add("loopclick");
        var shape = talk.Add("square"); var draw = talk.Add("create"); var turn = talk.Add("rotate"); var bye = talk.Add("fadeout");
        foreach (var x in new[] { draw, turn, bye }) talk.Connect(shape.Id, "out", x.Id, "obj");
        talk.Connect(s.Id, "then", say.Id, "in"); talk.Connect(say.Id, "then", draw.Id, "in"); talk.Connect(draw.Id, "then", stop.Id, "in"); talk.Connect(stop.Id, "then", again.Id, "in"); talk.Connect(again.Id, "body", turn.Id, "in"); talk.Connect(again.Id, "then", bye.Id, "in");
        fault = Fault(talk, out made);
        var steps = fault != null ? null : new Kinema.Presentation(ScriptCompiler.Build(made.Code, TimeSpan.FromSeconds(10)).run!.Scene!).Steps;
        check("click, repeat and notes nodes make a presentation", steps is [{ Notes: "Hello\nthere" }, { LoopFrom: 1 }, _], fault ?? made.Code);

        // ---------- unfinished graphs keep working ----------
        var half = Graph.Starter(); var lone = half.Add("rotate"); half.Connect(half.Nodes.First(n => n.Type == "wait").Id, "then", lone.Id, "in");
        var hc = Generator.Generate(half);
        check("a step with nothing connected is skipped with a message, the rest still runs", hc.Issues is [{ IsError: true }] && ScriptCompiler.Build(hc.Code, TimeSpan.FromSeconds(10)).run?.Error == null, hc.Code);
        check("wires of the wrong kind and loops are refused", !half.Connect("n1", "then", "n2", "size") && half.WhyNot("n2", "out", "n3", "time") != null && !half.Connect("n4", "then", "n3", "in"), "");

        // ---------- formulas ----------
        (string, string)[] maths = { ("2x^2 + 1", "2 * Math.Pow(x, 2) + 1"), ("1/2 x", "1.0 / 2 * x"), ("sin(2x)/x", "Math.Sin(2 * x) / x"), ("-x^2", "-Math.Pow(x, 2)"), ("(x+1)(x-1)", "(x + 1) * (x - 1)"), ("e^-x", "Math.Pow(Math.E, -x)"), ("Math.Floor(x)", "Math.Floor(x)"), ("x > 1 ? x : 0", "x > 1 ? x : 0"), ("2pi", "2 * PI"), ("x - (1 - x)", "x - (1 - x)") };
        foreach (var (inp, want) in maths) check($"formula {inp}", Formula.ToCSharp(inp, "x") == want, Formula.ToCSharp(inp, "x"));
        check("decimal comma", Formula.Literal("1,5") == "1.5" && Formula.Literal("PI") == null, "");

        // ---------- saving ----------
        var gen = Generator.Generate(flow).Code; var file = SceneFile.Write(gen, flow, gen);
        var back = SceneFile.Read(file.Replace("\n", "\r\n"));
        check("a saved file gives back the same code and graph", back.Code.Trim() == gen.Trim() && back.Graph!.ToJson() == flow.ToJson() && !back.Edited, back.Code);
        check("hand edits are noticed", SceneFile.Read(SceneFile.Write(gen + "// hi\n", flow, gen)).Edited, "");
        check("a saved file compiles as it is", ScriptCompiler.Compile(file).Success || lateCode.Issues.Count == 0, "");
        var plainFile = SceneFile.Read("var x = 1;\n"); check("plain scripts are untouched", plainFile is { Code: "var x = 1;\n", Graph: null, Edited: false }, "");
        foreach (var n in flow.Nodes) (n.X, n.Y) = (0, 0);
        Layout.Arrange(flow);
        bool Overlap(Node a, Node b) => a.X < b.X + Layout.WidthOf(b) && b.X < a.X + Layout.WidthOf(a) && a.Y < b.Y + Layout.HeightOf(flow, b) && b.Y < a.Y + Layout.HeightOf(flow, a);
        check("tidy-up leaves no nodes on top of each other", !flow.Nodes.Any(a => flow.Nodes.Any(b => a != b && Overlap(a, b))), "");
        if (Environment.GetEnvironmentVariable("SHOW") == "1") Console.WriteLine(gen + "\n=====\n" + made.Code + "\n=====\n" + hc.Code);
    }
}
