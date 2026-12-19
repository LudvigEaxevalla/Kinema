using System.Text;
using System.Text.RegularExpressions;

namespace Kinema.Visual;

/// <summary>A message about a node. Errors mean the node was left out of the code.</summary>
public sealed record GraphIssue(string NodeId, string Message, bool IsError);

/// <summary>The C# made from a graph. <see cref="LineNodes"/> tells which nodes each line came from (index 0 = line 1).</summary>
public sealed record GeneratedCode(string Code, IReadOnlyList<string[]> LineNodes, IReadOnlyList<GraphIssue> Issues)
{
    public IReadOnlyList<string> NodesAt(int line) => line >= 1 && line <= LineNodes.Count ? LineNodes[line - 1] : Array.Empty<string>();
    public int LineOf(string nodeId) { for (int i = 0; i < LineNodes.Count; i++) if (LineNodes[i].Contains(nodeId)) return i + 1; return 0; }
}

/// <summary>A block of generated code: the whole script, a loop body or an if branch.</summary>
internal sealed class Scope(Scope? parent, bool loop)
{
    public Scope? Parent => parent;
    public int Depth { get; } = parent == null ? 0 : parent.Depth + 1;
    public readonly List<(string text, string[] nodes)> Lines = new();
    /// <summary>The block that plain objects belong to: the innermost loop body, or the whole script.</summary>
    public Scope Home => loop || parent == null ? this : parent.Home;
    public Scope Root => parent == null ? this : parent.Root;
    public bool Sees(Scope other) { for (Scope? s = this; s != null; s = s.Parent) if (s == other) return true; return false; }
    /// <summary>Whether the last line was a step, so that a blank line goes before what follows.</summary>
    public bool AfterStep;
}

/// <summary>Turns a <see cref="Graph"/> into a Kinema script.</summary>
public sealed class Generator
{
    internal Graph Graph { get; }
    readonly List<GraphIssue> issues = new();
    readonly HashSet<string> names = new(Reserved);
    readonly Dictionary<(string node, string pin), (string code, Scope scope)> vars = new();
    readonly HashSet<string> making = new(), visited = new();
    /// <summary>The deepest block whose variables the expression being built depends on.</summary>
    Scope deepest = null!;
    bool usesRandom;

    static readonly HashSet<string> Reserved = new((
        "abstract as base bool break byte case catch char checked class const continue decimal default delegate do double else enum event explicit extern false finally fixed float for foreach goto if implicit in int interface internal is lock long "
        + "namespace new null object operator out override params private protected public readonly ref return sbyte sealed short sizeof stackalloc static string struct switch this throw true try typeof uint ulong unchecked unsafe ushort using var virtual void volatile while "
        + "m x b t args value get set record field").Split(' '));

    Generator(Graph g) { Graph = g; }

    public static GeneratedCode Generate(Graph graph)
    {
        var g = new Generator(graph);
        return g.Run();
    }

    GeneratedCode Run()
    {
        var root = new Scope(null, false);
        if (Graph.Start is { } start)
        {
            var c = new Ctx(this, start, root);
            if (!c.Empty("background")) root.Lines.Add(($"Background({c.Arg("background")});", new[] { start.Id }));
            if (!c.Empty("font")) root.Lines.Add(($"DefaultFont({c.Arg("font")});", new[] { start.Id }));
            root.AfterStep = root.Lines.Count > 0;
            Chain(start, "then", root);
        }
        else issues.Add(new GraphIssue("", "The graph has no Start node.", true));

        var sb = new StringBuilder(); var lineNodes = new List<string[]>();
        foreach (var (text, nodes) in root.Lines)
        {
            sb.Append(text).Append('\n');
            for (int i = 0; i <= text.Count(ch => ch == '\n'); i++) lineNodes.Add(nodes);
        }
        return new GeneratedCode(sb.ToString(), lineNodes, issues);
    }

    // ---------------- steps ----------------

    Node? Next(Node n, string pin) => Graph.FlowFrom(n.Id, pin) is { } l ? Graph.Find(l.To) : null;

    /// <summary>Writes the steps hanging off an output, one after another.</summary>
    void Chain(Node from, string pin, Scope scope)
    {
        for (var n = Next(from, pin); n != null; n = Next(n, "then"))
        {
            if (!visited.Add(n.Id)) { issues.Add(new GraphIssue(n.Id, "Two paths lead into this step. Use the “After” output instead.", true)); return; }
            try { Step(n, scope); }
            catch (GraphProblem p) { Skip(p, n, scope); }
        }
    }

    void Skip(GraphProblem p, Node step, Scope scope)
    {
        issues.Add(new GraphIssue(p.Node.Id, p.Message, true));
        Emit(scope, $"// {step.Def!.Title}: {p.Message}", step);
    }

    void Step(Node n, Scope scope)
    {
        var d = n.Def!; var c = new Ctx(this, n, scope);
        switch (d.Kind)
        {
            case NodeKind.Animation: Emit(scope, $"Play({d.Code!(c)});", n); break;
            case NodeKind.Action when d.Outputs.Count > 1: // makes something, e.g. Duplicate
                var name = Name(n); var code = d.Code!(c);
                Emit(scope, $"var {name} = {code};", n);
                vars[(n.Id, d.Outputs[1].Id)] = (name, scope);
                break;
            case NodeKind.Action: Emit(scope, d.Code!(c), n); break;
            case NodeKind.Flow:
                switch (n.Type)
                {
                    case "together": Together(n, c, scope); break;
                    case "repeat":
                    {
                        var times = c.Arg("times"); var i = LoopName();
                        var body = new Scope(scope, true); vars[(n.Id, "index")] = (i, body);
                        Chain(n, "body", body);
                        Block(scope, $"for (int {i} = 0; {i} < {times}; {i}++)", body, n);
                        break;
                    }
                    case "loopclick":
                    {
                        var body = new Scope(scope, false);
                        Chain(n, "body", body);
                        if (body.Lines.Count > 0) Block(scope, "LoopUntilClick(() =>", body, n, "});");
                        break;
                    }
                    case "foreach":
                    {
                        var group = c.Atom("obj"); var body = new Scope(scope, true);
                        bool index = Graph.IsConnected(n.Id, "index", false);
                        var item = Unique(n.Name != null ? Clean(n.Name) : "item");
                        var i = index ? LoopName() : "";
                        vars[(n.Id, "item")] = (item, body); vars[(n.Id, "index")] = (i, body);
                        if (index) body.Lines.Add(($"var {item} = {group}[{i}];", new[] { n.Id }));
                        Chain(n, "body", body);
                        Block(scope, index ? $"for (int {i} = 0; {i} < {group}.Count; {i}++)" : $"foreach (var {item} in {group}.Children)", body, n);
                        break;
                    }
                    case "if":
                    {
                        var test = c.Arg("test");
                        var yes = new Scope(scope, false); var no = new Scope(scope, false);
                        Chain(n, "yes", yes); Chain(n, "no", no);
                        Block(scope, $"if ({test})", yes, n);
                        if (no.Lines.Count > 0) { scope.AfterStep = false; Block(scope, "else", no, n); }
                        break;
                    }
                }
                break;
        }
    }

    void Block(Scope scope, string head, Scope body, Node n, string end = "}")
    {
        if (scope.AfterStep && scope.Lines.Count > 0) scope.Lines.Add(("", Array.Empty<string>()));
        scope.Lines.Add((head, new[] { n.Id }));
        scope.Lines.Add(("{", new[] { n.Id }));
        foreach (var (t, ids) in body.Lines) scope.Lines.Add((t.Length == 0 ? "" : "    " + t.Replace("\n", "\n    "), ids));
        scope.Lines.Add((end, Array.Empty<string>()));
        scope.AfterStep = true;
    }

    /// <summary>“At the same time”: every branch becomes one animation inside a single Play.</summary>
    void Together(Node n, Ctx c, Scope scope)
    {
        var branches = new List<string>(); var ids = new List<string> { n.Id };
        foreach (var pin in Graph.OutputsOf(n).Where(p => p.Id.StartsWith("branch")))
        {
            var steps = new List<string>();
            for (var s = Next(n, pin.Id); s != null; s = Next(s, "then"))
            {
                if (!visited.Add(s.Id)) { issues.Add(new GraphIssue(s.Id, "Two paths lead into this step. Use the “After” output instead.", true)); break; }
                try
                {
                    if (Animation(s, scope, ids) is { } a) steps.Add(a);
                }
                catch (GraphProblem p) { issues.Add(new GraphIssue(p.Node.Id, p.Message, true)); }
            }
            if (steps.Count > 0) branches.Add(steps.Count == 1 ? steps[0] : $"Succession({string.Join(", ", steps)})");
        }
        if (branches.Count == 0) return;
        var lag = c.Untouched("lag") ? null : c.Arg("lag");
        Emit(scope, branches.Count == 1 ? $"Play({branches[0]});"
            : lag != null ? $"Play(LaggedStart({lag},\n    {string.Join(",\n    ", branches)}));"
            : $"Play(\n    {string.Join(",\n    ", branches)});", ids.ToArray());
    }

    /// <summary>A step as an animation, for use inside another animation. Instant steps are written before it.</summary>
    string? Animation(Node s, Scope scope, List<string> ids)
    {
        var d = s.Def!; var c = new Ctx(this, s, scope);
        if (d.Kind == NodeKind.Animation) { ids.Add(s.Id); return d.Code!(c); }
        if (s.Type == "wait") { ids.Add(s.Id); return c.Untouched("time") ? "Pause()" : $"Pause({c.Arg("time")})"; }
        if (s.Type == "together")
        {
            var inner = new List<string>(); ids.Add(s.Id);
            foreach (var pin in Graph.OutputsOf(s).Where(p => p.Id.StartsWith("branch")))
            {
                var steps = new List<string>();
                for (var x = Next(s, pin.Id); x != null && visited.Add(x.Id); x = Next(x, "then")) if (Animation(x, scope, ids) is { } a) steps.Add(a);
                if (steps.Count > 0) inner.Add(steps.Count == 1 ? steps[0] : $"Succession({string.Join(", ", steps)})");
            }
            if (inner.Count == 0) return null;
            return c.Untouched("lag") ? $"Together({string.Join(", ", inner)})" : $"LaggedStart({c.Arg("lag")}, {string.Join(", ", inner)})";
        }
        if (d.Kind == NodeKind.Action && s.Type is not ("fadeall" or "clear" or "code" or "click"))
        {
            issues.Add(new GraphIssue(s.Id, "This happens before the branches start, because it is instant.", false));
            Step(s, scope);
            return null;
        }
        throw new GraphProblem(s, $"“{d.Title}” can't go inside “At the same time”. Put it before or after.");
    }

    void Emit(Scope scope, string code, Node n) => Emit(scope, code, new[] { n.Id });
    void Emit(Scope scope, string code, string[] ids) { scope.Lines.Add((code, ids)); scope.AfterStep = true; }

    // ---------------- inputs ----------------

    /// <summary>C# for an input: what is wired to it, or what was typed in its field.</summary>
    internal string Input(Node n, PinDef pin, Scope scope)
    {
        if (Graph.Into(n.Id, pin.Id) is { } link && Graph.Find(link.From) is { } source)
        {
            var (code, type) = Output(source, link.FromPin, scope, n);
            return Convert(code, type, pin);
        }
        if (pin.Required) throw new GraphProblem(n, $"Connect {Article(pin)} to “{pin.Label}”.");
        return Typed(n, pin, n.Values.TryGetValue(pin.Id, out var v) && v.Trim().Length > 0 ? v : pin.Default);
    }

    static string Article(PinDef pin) => pin.Type switch
    {
        PinType.Axes => "some axes", PinType.Graph => "a plotted formula", PinType.TextObject => "a Text node", PinType.Tracker => "a number on screen or a tracker",
        PinType.Bool => "a condition", PinType.Point => "an object or point", _ => "an object",
    };

    /// <summary>C# for the text typed in a field.</summary>
    static string Typed(Node n, PinDef pin, string text)
    {
        text = text.Trim('\r');
        switch (pin.Type)
        {
            case PinType.Number:
                text = text.Trim();
                if (text.Length == 0) return "0";
                var number = Formula.Literal(text) ?? Formula.ToCSharp(text);
                return !pin.Degrees || number == "0" ? number : Atomic(number) + " * Degrees";
            case PinType.Point:
                text = text.Trim();
                if (text.Length == 0 || text == "0, 0") return "Origin";
                if (pin.Field == FieldKind.Choice) return text;
                var parts = SplitPoint(text);
                return parts is { } p ? Coordinate(p.x) == "0" && Coordinate(p.y) == "0" ? "Origin" : $"V({Coordinate(p.x)}, {Coordinate(p.y)})" : text;
            case PinType.Color:
                text = text.Trim();
                if (text.Length == 0) return "White";
                return text.StartsWith('#') ? $"Hex({Formula.Quote(text)})" : text;
            case PinType.Bool: return text == "true" ? "true" : "false";
            case PinType.Text: return Formula.Quote(text);
            default: throw new GraphProblem(n, $"Connect something to “{pin.Label}”.");
        }
    }

    static string Coordinate(string s) => Formula.Literal(s) ?? Formula.ToCSharp(s);
    /// <summary>The two halves of “x, y” typed in a point field.</summary>
    public static (string x, string y)? SplitPoint(string text)
    {
        int depth = 0;
        for (int i = 0; i < text.Length; i++)
        {
            if (text[i] == '(') depth++; else if (text[i] == ')') depth--;
            else if (text[i] == ',' && depth == 0) return (text[..i].Trim() is { Length: > 0 } x ? x : "0", text[(i + 1)..].Trim() is { Length: > 0 } y ? y : "0");
        }
        return null;
    }

    static string Convert(string code, PinType from, PinDef pin)
    {
        var to = pin.Type;
        if (to == PinType.Point && PinTypes.IsObject(from)) return Atomic(code) + ".Center";
        if (PinTypes.HasValue(from) && (to is PinType.Number or PinType.Text)) { code = Atomic(code) + ".Value"; from = PinType.Number; }
        if (to == PinType.Number && pin.Degrees) return Atomic(code) + " * Degrees";
        if (to == PinType.Text && from == PinType.Number) return $"{Atomic(code)}.ToString(\"0.##\")";
        return code;
    }

    // ---------------- outputs ----------------

    (string code, PinType type) Output(Node n, string pin, Scope scope, Node consumer)
    {
        var type = Graph.Output(n, pin)?.Type ?? throw new GraphProblem(consumer, "The wire leads nowhere.");
        if (vars.TryGetValue((n.Id, pin), out var v))
        {
            if (scope.Sees(v.scope)) { Deepen(v.scope); return (v.code, type); }
            if (n.Def!.IsStep) throw new GraphProblem(consumer, n.Def.Kind == NodeKind.Flow
                ? $"This uses something from inside “{Title(n)}”, which is gone once the loop ends. Put this step on “Each time”."
                : $"“{Title(n)}” happened inside a loop or branch, so it can't be used out here.");
        }
        else if (n.Def!.IsStep)
            throw new GraphProblem(consumer, $"“{Title(n)}” hasn't happened yet at this point. Connect it earlier in the chain of steps.");

        if (!making.Add(n.Id)) throw new GraphProblem(n, "This node depends on itself.");
        try
        {
            var outer = (deepest, usesRandom);
            deepest = scope.Root; usesRandom = n.Def.Random;
            var code = n.Def.Code!(new Ctx(this, n, scope));
            // values stay inline, unless they are random (every use must get the same number) or have been given a name
            bool variable = n.Def.Kind == NodeKind.Object || n.Def.Random || n.Name != null;
            if (variable)
            {
                // random things are made anew each time round a loop; everything else as far out as its inputs allow
                var home = usesRandom && scope.Home.Depth > deepest.Depth ? scope.Home : deepest;
                var name = Name(n);
                if (home.AfterStep && home.Lines.Count > 0) { home.Lines.Add(("", Array.Empty<string>())); home.AfterStep = false; }
                home.Lines.Add(($"var {name} = {code};", new[] { n.Id }));
                vars[(n.Id, pin)] = (name, home);
                code = name; deepest = home; usesRandom = false;
            }
            var mine = deepest; var random = usesRandom;
            (deepest, usesRandom) = outer;
            Deepen(mine); usesRandom |= random;
            return (code, type);
        }
        finally { making.Remove(n.Id); }
    }

    void Deepen(Scope s) { if (deepest == null || s.Depth > deepest.Depth) deepest = s; }

    /// <summary>The expression that creates the object wired to a pin, instead of a variable holding it.</summary>
    internal string InlineObject(Node n, PinDef pin, Scope scope)
    {
        if (Graph.Into(n.Id, pin.Id) is not { } link || Graph.Find(link.From) is not { } source) throw new GraphProblem(n, $"Connect an object to “{pin.Label}”.");
        if (source.Def!.Kind != NodeKind.Object) return Atomic(Output(source, link.FromPin, scope, n).code) + ".Copy()";
        if (!making.Add(source.Id)) throw new GraphProblem(source, "This node depends on itself.");
        try { return source.Def.Code!(new Ctx(this, source, scope)); }
        finally { making.Remove(source.Id); }
    }

    // ---------------- names ----------------

    static string Title(Node n) => n.Name ?? n.Def!.Title;
    string Name(Node n) => Unique(n.Name != null ? Clean(n.Name) : n.Def!.Variable);
    string LoopName() { foreach (var s in new[] { "i", "j", "k" }) if (names.Add(s)) return s; return Unique("index"); }
    string Unique(string name)
    {
        if (names.Add(name)) return name;
        for (int k = 2; ; k++) if (names.Add(name + k)) return name + k;
    }
    /// <summary>Turns a label such as “Big circle!” into a variable name: bigCircle.</summary>
    static string Clean(string name)
    {
        var words = Regex.Matches(name, @"[\p{L}\p{Nd}]+").Select(m => m.Value).ToList();
        if (words.Count == 0) return "item";
        var s = char.ToLowerInvariant(words[0][0]) + words[0][1..] + string.Concat(words.Skip(1).Select(w => char.ToUpperInvariant(w[0]) + w[1..]));
        return char.IsDigit(s[0]) ? "n" + s : s;
    }

    /// <summary>Adds parentheses unless the expression can already be followed by a dot or an operator.</summary>
    internal static string Atomic(string e)
    {
        int depth = 0; bool quoted = false;
        if (e.StartsWith("new ") || e.StartsWith("() =>")) return "(" + e + ")";
        for (int i = 0; i < e.Length; i++)
        {
            var ch = e[i];
            if (ch == '"' && (i == 0 || e[i - 1] != '\\')) quoted = !quoted;
            if (quoted) continue;
            if (ch is '(' or '[') depth++;
            else if (ch is ')' or ']') depth--;
            else if (depth == 0 && (ch == ' ' || ch is '+' or '*' or '/' or '%' or '<' or '>' or '?' || ch == '-')) return "(" + e + ")";
        }
        return e;
    }
}
