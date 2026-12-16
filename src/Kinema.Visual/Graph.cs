using System.Text.Json;
using System.Text.Json.Serialization;

namespace Kinema.Visual;

/// <summary>A node placed in a graph. Values typed into its fields are stored as text, by pin id.</summary>
public sealed class Node
{
    public string Id { get; set; } = "";
    public string Type { get; set; } = "";
    public double X { get; set; }
    public double Y { get; set; }
    /// <summary>Name given by the user; also used as the variable name in the generated code.</summary>
    public string? Name { get; set; }
    /// <summary>Show the rarely used fields too.</summary>
    public bool Expanded { get; set; }
    public Dictionary<string, string> Values { get; set; } = new();

    [JsonIgnore] public NodeDef? Def => Catalog.Find(Type);
}

/// <summary>A wire from an output pin to an input pin.</summary>
public sealed record Link(string From, string FromPin, string To, string ToPin);

/// <summary>A visual script: nodes and the wires between them.</summary>
public sealed class Graph
{
    public int Version { get; set; } = 1;
    public List<Node> Nodes { get; set; } = new();
    public List<Link> Links { get; set; } = new();

    static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingDefault };

    public string ToJson() => JsonSerializer.Serialize(this, Json);
    public static Graph FromJson(string json)
    {
        var g = JsonSerializer.Deserialize<Graph>(json, Json) ?? new Graph();
        g.Nodes.RemoveAll(n => n.Def == null); // written by a newer version
        g.Links.RemoveAll(l => g.Find(l.From) == null || g.Find(l.To) == null);
        return g;
    }

    public Node? Find(string id) => Nodes.FirstOrDefault(n => n.Id == id);
    public Node? Start => Nodes.FirstOrDefault(n => n.Type == "start");
    public Link? Into(string node, string pin) => Links.FirstOrDefault(l => l.To == node && l.ToPin == pin);
    public Link? FlowFrom(string node, string pin) => Links.FirstOrDefault(l => l.From == node && l.FromPin == pin);
    public bool IsConnected(string node, string pin, bool input) => Links.Any(l => input ? l.To == node && l.ToPin == pin : l.From == node && l.FromPin == pin);

    public Node Add(string type, double x = 0, double y = 0, params (string pin, string value)[] values)
    {
        if (Catalog.Find(type) == null) throw new ArgumentException($"There is no node type “{type}”.");
        int k = 1; while (Find("n" + k) != null) k++;
        var n = new Node { Id = "n" + k, Type = type, X = x, Y = y };
        foreach (var (p, v) in values) n.Values[p] = v;
        Nodes.Add(n);
        return n;
    }

    public void Remove(Node n)
    {
        Nodes.Remove(n);
        Links.RemoveAll(l => l.From == n.Id || l.To == n.Id);
    }

    /// <summary>The input pins a node shows right now. Repeating pins grow so there is always a free one.</summary>
    public List<PinDef> InputsOf(Node n) => Expand(n, n.Def!.Inputs, true);
    public List<PinDef> OutputsOf(Node n) => Expand(n, n.Def!.Outputs, false);

    List<PinDef> Expand(Node n, IReadOnlyList<PinDef> pins, bool input)
    {
        var list = new List<PinDef>();
        foreach (var p in pins)
        {
            if (!p.Repeats) { list.Add(p); continue; }
            int last = 0;
            foreach (var l in Links)
            {
                var (node, pin) = input ? (l.To, l.ToPin) : (l.From, l.FromPin);
                if (node == n.Id && pin.StartsWith(p.Id) && int.TryParse(pin.AsSpan(p.Id.Length), out var k)) last = Math.Max(last, k);
            }
            for (int k = 1; k <= Math.Max(2, last + 1); k++) list.Add(p with { Id = p.Id + k, Label = $"{p.Label} {k}" });
        }
        return list;
    }

    public PinDef? Input(Node n, string pin) => InputsOf(n).FirstOrDefault(p => p.Id == pin);
    public PinDef? Output(Node n, string pin) => OutputsOf(n).FirstOrDefault(p => p.Id == pin);

    /// <summary>Why two pins can't be joined, or null if they can.</summary>
    public string? WhyNot(string from, string fromPin, string to, string toPin)
    {
        if (Find(from) is not { } a || Find(to) is not { } b) return "Missing node.";
        if (Output(a, fromPin) is not { } o || Input(b, toPin) is not { } i) return "Missing pin.";
        if (from == to) return "A node can't be connected to itself.";
        if (!PinTypes.Fits(o.Type, i.Type)) return $"{PinTypes.Name(o.Type)} can't go into {PinTypes.Name(i.Type)}.";
        if (Reaches(to, from)) return "That would make a loop. Use a Repeat node instead.";
        return null;
    }

    /// <summary>Joins two pins, replacing wires that can't coexist: an input takes one wire, and so does a step's output.</summary>
    public bool Connect(string from, string fromPin, string to, string toPin)
    {
        if (WhyNot(from, fromPin, to, toPin) != null) return false;
        bool flow = Output(Find(from)!, fromPin)!.Type == PinType.Flow;
        Links.RemoveAll(l => l.To == to && l.ToPin == toPin || flow && l.From == from && l.FromPin == fromPin);
        Links.Add(new Link(from, fromPin, to, toPin));
        return true;
    }

    bool Reaches(string from, string target)
    {
        var seen = new HashSet<string>(); var todo = new Stack<string>(); todo.Push(from);
        while (todo.TryPop(out var n))
        {
            if (n == target) return true;
            if (seen.Add(n)) foreach (var l in Links) if (l.From == n) todo.Push(l.To);
        }
        return false;
    }

    /// <summary>Nodes that take part in the animation: reachable from Start, plus everything that feeds them.</summary>
    public HashSet<string> Live()
    {
        var live = new HashSet<string>(); var todo = new Stack<string>();
        if (Start is { } s) todo.Push(s.Id);
        while (todo.TryPop(out var n))
        {
            if (!live.Add(n)) continue;
            foreach (var l in Links)
            {
                if (l.To == n && Find(l.From) is { } src && src.Def!.Outputs.Any(p => p.Type != PinType.Flow && l.FromPin == p.Id) && !src.Def.IsStep) todo.Push(l.From);
                if (l.From == n && Find(n)!.Def!.Outputs.Any(p => p.Type == PinType.Flow && (p.Id == l.FromPin || p.Repeats && l.FromPin.StartsWith(p.Id)))) todo.Push(l.To);
            }
        }
        return live;
    }

    public Graph Clone() => FromJson(ToJson());

    /// <summary>A small graph to begin with.</summary>
    public static Graph Starter()
    {
        var g = new Graph();
        var s = g.Add("start"); var c = g.Add("circle", values: new[] { ("color", "Blue"), ("fill", "0.3") });
        var a = g.Add("create"); var w = g.Add("wait");
        g.Connect(s.Id, "then", a.Id, "in"); g.Connect(c.Id, "out", a.Id, "obj"); g.Connect(a.Id, "then", w.Id, "in");
        Layout.Arrange(g);
        return g;
    }
}
