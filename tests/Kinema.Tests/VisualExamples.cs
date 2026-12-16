using Kinema.Visual;
using Graph = Kinema.Visual.Graph;
using Node = Kinema.Visual.Node;

/// <summary>The visual scenes in the Examples menu. Rewrite the files with: dotnet run --project tests/Kinema.Tests -- examples</summary>
static class VisualExamples
{
    /// <summary>Builds a graph by naming steps in order.</summary>
    sealed class Maker
    {
        public readonly Graph G = new();
        Node last; string pin = "then";
        public Maker() => last = G.Add("start");
        public Node Make(string type, params (string, string)[] values) => G.Add(type, values: values);
        public Node Named(string name, string type, params (string, string)[] values) { var n = Make(type, values); n.Name = name; return n; }
        public Node Wire(Node from, Node to, string into, string from2 = "out") { if (!G.Connect(from.Id, from2, to.Id, into)) throw new Exception($"{from.Type}.{from2} → {to.Type}.{into}: {G.WhyNot(from.Id, from2, to.Id, into)}"); return to; }
        public Node Step(string type, Node? obj = null, params (string, string)[] values)
        {
            var n = Make(type, values); Wire(last, n, "in", pin); last = n; pin = "then";
            if (obj != null) Wire(obj, n, "obj");
            return n;
        }
        public void From(Node n, string output) { last = n; pin = output; }
        public Graph Done() { Layout.Arrange(G); return G; }
    }

    static Graph Shapes()
    {
        var m = new Maker();
        var title = m.Named("title", "text", ("text", "Made with nodes"), ("size", "56"), ("color", "Yellow"), ("at", "0, 3"));
        var circle = m.Make("circle", ("size", "1.1"), ("color", "Blue"), ("fill", "0.3"), ("at", "-4, 0"));
        var square = m.Make("square", ("size", "2"), ("color", "Orange"), ("fill", "0.3"));
        var star = m.Make("star", ("size", "1.3"), ("color", "Pink"), ("fill", "0.5"), ("at", "4, 0"));
        m.Step("write", title);
        var all = m.Step("together", null, ("lag", "0.3"));
        m.From(all, "branch1"); m.Step("create", circle);
        m.From(all, "branch2"); m.Step("grow", square);
        m.From(all, "branch3"); m.Step("fadein", star);
        m.From(all, "then"); m.Step("wait", null, ("time", "0.5"));
        m.Step("moveto", circle, ("at", "-4, -1.5")); m.Step("rotate", square, ("angle", "45")); m.Step("indicate", star);
        m.Step("wait"); m.Step("fadeall");
        return m.Done();
    }

    static Graph Flower()
    {
        var m = new Maker();
        var loop = m.Step("repeat", null, ("times", "12"));
        var hue = m.Make("formula", ("f", "a * 30")); m.Wire(loop, hue, "a", "index");
        var colour = m.Make("hue"); m.Wire(hue, colour, "hue");
        var place = m.Make("polar", ("r", "2")); m.Wire(hue, place, "angle");
        var petal = m.Named("petal", "circle", ("size", "0.9"), ("fill", "0.25")); m.Wire(colour, petal, "color"); m.Wire(place, petal, "at");
        m.From(loop, "body"); m.Step("grow", petal, ("time", "0.3"));
        m.From(loop, "then");
        var words = m.Make("text", ("text", "12 petals, 1 loop"), ("size", "30"));
        m.Step("write", words); m.Step("wait"); m.Step("fadeall");
        return m.Done();
    }

    static Graph Slope()
    {
        var m = new Maker();
        var axes = m.Make("axes", ("y0", "-2"), ("y1", "2"));
        var curve = m.Named("wave", "plot", ("f", "1.5 sin(x)"), ("color", "Blue")); m.Wire(axes, curve, "axes");
        m.Step("create", axes); m.Step("create", curve);
        var x = m.Named("position", "tracker", ("value", "-4"));
        var spot = m.Make("graphpoint"); m.Wire(axes, spot, "axes"); m.Wire(curve, spot, "graph"); m.Wire(x, spot, "x");
        var dot = m.Make("dot", ("size", "0.12"), ("color", "Yellow")); m.Wire(spot, dot, "at");
        var line = m.Make("tangent", ("length", "3"), ("color", "Red")); m.Wire(axes, line, "axes"); m.Wire(curve, line, "graph"); m.Wire(x, line, "x");
        var movingDot = m.Make("always"); m.Wire(dot, movingDot, "obj"); var movingLine = m.Make("always"); m.Wire(line, movingLine, "obj");
        m.Step("fadein", movingLine, ("time", "0.5")); m.Step("fadein", movingDot, ("time", "0.5"));
        m.Step("count", x, ("value", "4"), ("time", "5")); m.Step("wait");
        return m.Done();
    }

    public static readonly (string File, Func<Graph> Make)[] All = { ("v1_shapes.cs", Shapes), ("v2_flower.cs", Flower), ("v3_slope.cs", Slope) };
    public static string Text(Graph g)
    {
        var made = Generator.Generate(g);
        if (made.Issues.Count > 0) throw new Exception(string.Join("\n", made.Issues));
        return SceneFile.Write(made.Code, g, made.Code);
    }
    public static string Folder
    {
        get
        {
            var d = new DirectoryInfo(AppContext.BaseDirectory);
            while (d != null && !File.Exists(Path.Combine(d.FullName, "Kinema.slnx"))) d = d.Parent;
            return Path.Combine(d!.FullName, "src", "Kinema.Studio", "Examples");
        }
    }
}
