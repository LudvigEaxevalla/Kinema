namespace Kinema.Visual;

public enum NodeKind
{
    /// <summary>The fixed starting point.</summary>
    Start,
    /// <summary>Makes an object on first use (becomes a variable).</summary>
    Object,
    /// <summary>Computes a value where it is used.</summary>
    Value,
    /// <summary>A step that plays an animation.</summary>
    Animation,
    /// <summary>A step that happens instantly (or handles its own timing).</summary>
    Action,
    /// <summary>Repeat, If and friends.</summary>
    Flow,
}

/// <summary>A type of node: its pins and how it becomes code.</summary>
public sealed class NodeDef
{
    public required string Id { get; init; }
    public required string Title { get; init; }
    public required string Category { get; init; }
    public required string Summary { get; init; }
    public required NodeKind Kind { get; init; }
    public string Keywords { get; init; } = "";
    public IReadOnlyList<PinDef> Inputs { get; init; } = Array.Empty<PinDef>();
    public IReadOnlyList<PinDef> Outputs { get; init; } = Array.Empty<PinDef>();
    /// <summary>Variable name for objects.</summary>
    public string Variable { get; init; } = "item";
    /// <summary>Gives a different answer each time, so it is worked out once per use in a loop.</summary>
    public bool Random { get; init; }
    /// <summary>The C# expression (objects, values, animations) or statement (actions).</summary>
    public Func<Ctx, string>? Code { get; init; }

    public bool IsStep => Kind is NodeKind.Animation or NodeKind.Action or NodeKind.Flow or NodeKind.Start;
}

/// <summary>Gives a node's code template access to its inputs.</summary>
public sealed class Ctx
{
    readonly Generator gen; readonly Scope scope;
    internal Ctx(Generator gen, Node node, Scope scope) { this.gen = gen; Node = node; this.scope = scope; }
    public Node Node { get; }

    PinDef Pin(string id) => gen.Graph.Input(Node, id) ?? throw new InvalidOperationException($"{Node.Type} has no pin “{id}”.");
    /// <summary>The text of the field, or its default.</summary>
    public string Raw(string id) => Node.Values.TryGetValue(id, out var v) ? v : Pin(id).Default;
    public bool Wired(string id) => gen.Graph.Into(Node.Id, id) != null;
    /// <summary>True when the input still has its default value.</summary>
    public bool Untouched(string id) => !Wired(id) && (Raw(id).Trim() == Pin(id).Default || Raw(id).Trim().Length == 0);
    /// <summary>True when an optional input has no value.</summary>
    public bool Empty(string id) => !Wired(id) && Raw(id).Trim().Length == 0;
    public bool Checked(string id) => Raw(id) == "true";

    /// <summary>The input as a complete expression, for use as an argument.</summary>
    public string Arg(string id) => gen.Input(Node, Pin(id), scope);
    /// <summary>The input as an expression that can be followed by a dot or an operator.</summary>
    public string Atom(string id) => Generator.Atomic(Arg(id));
    /// <summary>The used inputs of a repeating pin.</summary>
    public List<string> Many(string prefix) => gen.Graph.InputsOf(Node).Where(p => p.Id.StartsWith(prefix) && int.TryParse(p.Id.AsSpan(prefix.Length), out _) && !Empty(p.Id)).Select(p => Arg(p.Id)).ToList();
    /// <summary>The code that makes the wired object, for placing inside a function.</summary>
    public string Inline(string id) => gen.InlineObject(Node, Pin(id), scope);
    /// <summary>Stops this node from being generated and tells the user why.</summary>
    public Exception Problem(string message) => new GraphProblem(Node, message);

    /// <summary>Builds an argument list. Unchanged inputs are left out, and whatever follows them is passed by name. A leading ! keeps an input even if unchanged.</summary>
    public string Args(params (string parameter, string pin)[] items)
    {
        var list = new List<string>(); bool named = false;
        foreach (var (parameter, pin) in items)
        {
            bool always = parameter.StartsWith('!'); var name = parameter.TrimStart('!');
            if (!always && Untouched(pin)) { named = true; continue; }
            list.Add((named ? name + ": " : "") + Arg(pin));
        }
        return string.Join(", ", list);
    }
}

/// <summary>Something in the graph that can't become code yet.</summary>
public sealed class GraphProblem(Node node, string message) : Exception(message) { public Node Node => node; }
