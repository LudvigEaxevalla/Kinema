using static Kinema.Visual.PinType;

namespace Kinema.Visual;

/// <summary>Every node type, in the order the Add menu shows them.</summary>
public static class Catalog
{
    public static readonly string[] Categories = { "Shapes", "Text", "Groups", "Appear", "Change", "Emphasis", "Disappear", "Instant", "Flow", "Graphs", "Live", "Camera", "Values" };

    public static readonly string[] Directions = { "Up", "Down", "Left", "Right", "UL", "UR", "DL", "DR" };
    public static readonly string[] Colors = { "White", "LightGray", "Gray", "DarkGray", "Black", "Blue", "DarkBlue", "Teal", "Green", "Yellow", "Gold", "Orange", "Red", "Maroon", "Pink", "Purple", "Brown" };
    static readonly string[] DirectionChoices = { "Up|Above", "Down|Below", "Left|Left", "Right|Right", "UL|Above left", "UR|Above right", "DL|Below left", "DR|Below right" };
    static readonly string[] EdgeChoices = { "Up|Top", "Down|Bottom", "Left|Left", "Right|Right", "UL|Top left", "UR|Top right", "DL|Bottom left", "DR|Bottom right" };
    static readonly string[] Easings = { "Smooth|Smooth", "Linear|Constant speed", "In|Slow start", "Out|Slow end", "InOut|Slow start and end", "Back|Overshoot", "Elastic|Springy", "Bounce|Bounce", "ThereAndBack|There and back", "RushInto|Rush in", "RushFrom|Rush out" };

    static readonly List<NodeDef> all = new();
    static readonly Dictionary<string, NodeDef> byId;
    public static IReadOnlyList<NodeDef> All => all;
    public static NodeDef? Find(string id) => byId.GetValueOrDefault(id);

    // ---------------- pin shorthand ----------------

    static PinDef Num(string id, string label, string def, bool adv = false, string? hint = null) => new(id, label, Number, FieldKind.Number, def, Advanced: adv, Placeholder: hint);
    static PinDef Deg(string id, string label, string def, bool adv = false, string? hint = null) => new(id, label, Number, FieldKind.Number, def, Advanced: adv, Degrees: true, Placeholder: hint);
    static PinDef Pt(string id, string label, string def, bool adv = false, string? hint = null) => new(id, label, PinType.Point, FieldKind.Point, def, Advanced: adv, Placeholder: hint);
    static PinDef Col(string id, string label, string def = "", bool adv = false, string hint = "default") => new(id, label, PinType.Color, FieldKind.Color, def, Advanced: adv, Placeholder: hint);
    static PinDef Words(string id, string label, string def, FieldKind kind = FieldKind.Text, bool adv = false) => new(id, label, PinType.Text, kind, def, Advanced: adv);
    static PinDef Flag(string id, string label, bool adv = false) => new(id, label, Bool, FieldKind.Check, "", Advanced: adv, Socket: false);
    static PinDef Pick(string id, string label, string def, string[] choices, bool adv = false) => new(id, label, PinType.Text, FieldKind.Choice, def, choices, Advanced: adv, Socket: false);
    static PinDef Dir(string id, string label, string def, string[]? choices = null) => new(id, label, PinType.Point, FieldKind.Choice, def, choices ?? DirectionChoices);
    static PinDef Font() => new("font", "Font", PinType.Text, FieldKind.Font, Socket: false, Placeholder: "scene font");
    static PinDef Need(string id = "obj", string label = "Object", PinType type = PinType.Object) => new(id, label, type, Required: true);
    static PinDef Out(PinType type, string label, string id = "out") => new(id, label, type);
    static PinDef Source(string def) => new("code", "Code", PinType.Text, FieldKind.Code, def, Socket: false);
    static PinDef Maths(string label, string def) => new("f", label, PinType.Text, FieldKind.Formula, def, Socket: false);
    static PinDef Layer() => Num("layer", "Layer", "0", true);

    static readonly PinDef In = new("in", "", Flow), Then = new("then", "", Flow), After = new("then", "After", Flow);

    // ---------------- node shorthand ----------------

    static void Obj(string id, string title, string cat, string variable, string summary, Func<Ctx, string> code, PinDef[] pins, PinType type = PinType.Object, string keys = "") =>
        all.Add(new NodeDef { Id = id, Title = title, Category = cat, Summary = summary, Kind = NodeKind.Object, Variable = variable, Code = code, Inputs = pins, Outputs = new[] { Out(type, "") }, Keywords = keys });

    static void Anim(string id, string title, string cat, string summary, Func<Ctx, string> code, PinDef[] pins, double seconds = 1, string ease = "Smooth", string keys = "") =>
        all.Add(new NodeDef
        {
            Id = id, Title = title, Category = cat, Summary = summary, Kind = NodeKind.Animation, Keywords = keys, Outputs = new[] { Then },
            Inputs = pins.Prepend(In).Append(Num("time", "Seconds", seconds.ToString("0"))).Append(Pick("ease", "Movement", ease, Easings, true)).ToArray(),
            Code = c =>
            {
                var e = code(c);
                if (!c.Untouched("time")) e += $".Duration({c.Arg("time")})";
                if (!c.Untouched("ease")) e += $".Easing(Ease.{c.Raw("ease")})";
                return e;
            },
        });

    static void Act(string id, string title, string cat, string summary, Func<Ctx, string> code, PinDef[] pins, PinDef? result = null, string variable = "item", string keys = "") =>
        all.Add(new NodeDef { Id = id, Title = title, Category = cat, Summary = summary, Kind = NodeKind.Action, Code = code, Inputs = pins.Prepend(In).ToArray(), Outputs = result == null ? new[] { Then } : new[] { Then, result }, Variable = variable, Keywords = keys });

    static void Val(string id, string title, string cat, string summary, PinType type, Func<Ctx, string> code, PinDef[] pins, bool random = false, string keys = "", string variable = "value") =>
        all.Add(new NodeDef { Id = id, Title = title, Category = cat, Summary = summary, Kind = NodeKind.Value, Code = code, Inputs = pins, Outputs = new[] { Out(type, "") }, Random = random, Keywords = keys, Variable = variable });

    static void Ctl(string id, string title, string summary, PinDef[] pins, PinDef[] outs, string keys) =>
        all.Add(new NodeDef { Id = id, Title = title, Category = "Flow", Summary = summary, Kind = NodeKind.Flow, Inputs = pins.Prepend(In).ToArray(), Outputs = outs, Keywords = keys });

    // ---------------- looks shared by many objects ----------------

    /// <summary>A shape's own pins followed by colour, fill, position and the rarely used rest.</summary>
    static PinDef[] Shape(params PinDef[] own) => own.Concat(new[]
    {
        Col("color", "Colour"), Num("fill", "Fill (0–1)", "0"), Pt("at", "Position", "0, 0"),
        Deg("angle", "Turned (°)", "0", true), Num("line", "Line width", "", true, "4"), Num("opacity", "Opacity", "1", true), Layer(),
    }).ToArray();
    /// <summary>The same for writing, which has no outline or fill setting.</summary>
    static PinDef[] Writing(params PinDef[] own) => own.Concat(new[] { Pt("at", "Position", "0, 0"), Deg("angle", "Turned (°)", "0", true), Num("opacity", "Opacity", "1", true), Layer() }).ToArray();

    /// <summary>Adds the calls for whichever shared look pins the node has.</summary>
    static string Looks(Ctx c, string e)
    {
        bool Has(string pin) => c.Node.Def!.Inputs.Any(p => p.Id == pin) && !c.Untouched(pin);
        if (Has("fill")) e += $".SetFill(opacity: {c.Arg("fill")})";
        if (Has("line")) e += $".SetStroke(width: {c.Arg("line")})";
        if (Has("opacity")) e += $".SetOpacity({c.Arg("opacity")})";
        if (Has("angle")) e += $".Rotate({c.Arg("angle")})";
        if (Has("at")) e += $".MoveTo({c.Arg("at")})";
        if (Has("layer")) e += $".SetZ({Int(c, "layer")})";
        return e;
    }
    /// <summary>For objects whose constructor already handles position or opacity.</summary>
    static string Finish(Ctx c, string e, bool move)
    {
        if (c.Node.Def!.Inputs.Any(p => p.Id == "line") && !c.Untouched("line")) e += $".SetStroke(width: {c.Arg("line")})";
        if (move && !c.Untouched("at")) e += $".MoveTo({c.Arg("at")})";
        return c.Untouched("layer") ? e : e + $".SetZ({Int(c, "layer")})";
    }

    static string Int(Ctx c, string pin)
    {
        var a = c.Arg(pin);
        return int.TryParse(a, out _) || c.Wired(pin) && a.Length == 1 ? a : $"(int){Generator.Atomic(a)}"; // a lone letter is a loop counter
    }
    static string Verbatim(Ctx c, string pin)
    {
        if (c.Wired(pin)) return c.Arg(pin);
        var s = c.Raw(pin).Replace("\r", "").Replace("\n", " ");
        return s.Contains('\\') ? "@\"" + s.Replace("\"", "\"\"") + "\"" : Formula.Quote(s);
    }
    /// <summary>Named arguments for inputs that were changed, each with a leading comma.</summary>
    static string Extra(Ctx c, params (string parameter, string pin)[] items) => string.Concat(items.Where(i => !c.Untouched(i.pin)).Select(i => $", {i.parameter}: {c.Arg(i.pin)}"));
    static string Slide(Ctx c, string pin) => c.Raw(pin) == "" ? "" : ", shift: " + c.Raw(pin);

    static string Fill(Ctx c, params string[] names)
    {
        var code = c.Raw("code").Replace("\r", "");
        foreach (var n in names)
            if (code.Contains("{" + n + "}"))
            {
                if (!c.Wired(n)) throw c.Problem($"The code uses {{{n}}}, but nothing is connected to {n}.");
                code = code.Replace("{" + n + "}", c.Atom(n));
            }
        return code.Trim();
    }
    static readonly PinDef[] CodeInputs = { new("A", "A", Any), new("B", "B", Any), new("C", "C", Any) };

    static Catalog()
    {
        all.Add(new NodeDef
        {
            Id = "start", Title = "Start", Category = "", Kind = NodeKind.Start, Summary = "The animation begins here. Follow the white wire from step to step.",
            Inputs = new[] { Col("background", "Background") with { Socket = false }, Font() with { Placeholder = "standard" } }, Outputs = new[] { Then },
        });

        // ================= Shapes =================
        Obj("circle", "Circle", "Shapes", "circle", "A circle.",
            c => Looks(c, $"new Circle({c.Args(("!radius", "size"), ("color", "color"))})"), Shape(Num("size", "Radius", "1")), keys: "round ball");
        Obj("square", "Square", "Shapes", "square", "A square.",
            c => Looks(c, $"new Square({c.Args(("!side", "size"), ("color", "color"))})"), Shape(Num("size", "Side", "2")), keys: "box");
        Obj("rectangle", "Rectangle", "Shapes", "box", "A rectangle, with rounded corners if you like.",
            c => Looks(c, c.Untouched("corner")
                ? $"new Rectangle({c.Args(("!width", "w"), ("!height", "h"), ("color", "color"))})"
                : $"new RoundedRectangle({c.Args(("!width", "w"), ("!height", "h"), ("!cornerRadius", "corner"), ("color", "color"))})"),
            Shape(Num("w", "Width", "4"), Num("h", "Height", "2"), Num("corner", "Corner radius", "0", true)), keys: "box rounded");
        Obj("triangle", "Triangle", "Shapes", "triangle", "A triangle pointing up.",
            c => Looks(c, $"new Triangle({c.Args(("!radius", "size"), ("color", "color"))})"), Shape(Num("size", "Size", "1")));
        Obj("polygon", "Polygon", "Shapes", "polygon", "A regular polygon: 5 sides makes a pentagon, 6 a hexagon.",
            c => Looks(c, $"new RegularPolygon({Int(c, "sides")}, {c.Args(("!radius", "size"), ("color", "color"))})"), Shape(Num("sides", "Sides", "6"), Num("size", "Size", "1")), keys: "pentagon hexagon octagon");
        Obj("star", "Star", "Shapes", "star", "A star.",
            c => Looks(c, $"new Star({Int(c, "points")}, {c.Args(("!outerRadius", "size"), ("!innerRadius", "inner"), ("color", "color"))})"), Shape(Num("points", "Points", "5"), Num("size", "Size", "1"), Num("inner", "Inner size", "0.4", true)));
        Obj("ellipse", "Ellipse", "Shapes", "ellipse", "An oval.",
            c => Looks(c, $"new Ellipse({c.Args(("!width", "w"), ("!height", "h"), ("color", "color"))})"), Shape(Num("w", "Width", "2"), Num("h", "Height", "1")), keys: "oval");
        Obj("dot", "Dot", "Shapes", "dot", "A small filled circle that marks a point.",
            c => Finish(c, $"new Dot({c.Args(("!point", "at"), ("radius", "size"), ("color", "color"))})", false),
            new[] { Pt("at", "Position", "0, 0"), Num("size", "Radius", "0.08"), Col("color", "Colour"), Layer() }, keys: "point");
        Obj("line", "Line", "Shapes", "line", "A straight line between two points. Plug objects into From and To to join their centres.",
            c => Finish(c, $"new {(c.Checked("dashed") ? "DashedLine" : "Line")}({c.Args(("!start", "from"), ("!end", "to"), ("color", "color"))})", false),
            new[] { Pt("from", "From", "-2, 0"), Pt("to", "To", "2, 0"), Col("color", "Colour"), Flag("dashed", "Dashed"), Num("line", "Line width", "", true, "4"), Layer() }, keys: "dashed segment");
        Obj("arrow", "Arrow", "Shapes", "arrow", "An arrow between two points.",
            c => Finish(c, $"new Arrow({c.Args(("!start", "from"), ("!end", "to"), ("color", "color"), ("tipSize", "tip"), ("buff", "gap"))}{(c.Checked("both") ? ", doubleEnded: true" : "")})", false),
            new[] { Pt("from", "From", "-2, 0"), Pt("to", "To", "2, 0"), Col("color", "Colour"), Flag("both", "Both ends"), Num("gap", "Gap at ends", "0", true), Num("tip", "Tip size", "0.25", true), Num("line", "Line width", "", true, "4"), Layer() }, keys: "vector pointer");
        Obj("arc", "Arc", "Shapes", "arc", "Part of a circle's outline.",
            c => Looks(c, $"new Arc({c.Args(("!radius", "size"), ("!startAngle", "start"), ("!angle", "sweep"), ("color", "color"))})"), Shape(Num("size", "Radius", "1"), Deg("start", "Starts at (°)", "0"), Deg("sweep", "Length (°)", "90")), keys: "curve");
        Obj("sector", "Pie slice", "Shapes", "slice", "A filled slice of a circle.",
            c => Finish(c, $"new Sector({c.Args(("!radius", "size"), ("!startAngle", "start"), ("!angle", "sweep"), ("color", "color"), ("innerRadius", "inner"))})", true),
            new[] { Num("size", "Radius", "1"), Deg("start", "Starts at (°)", "0"), Deg("sweep", "Length (°)", "90"), Col("color", "Colour"), Pt("at", "Position", "0, 0"), Num("inner", "Hole size", "0", true), Layer() }, keys: "sector wedge chart");
        Obj("ring", "Ring", "Shapes", "ring", "A filled ring.",
            c => Finish(c, $"new Annulus({c.Args(("!innerRadius", "inner"), ("!outerRadius", "size"), ("color", "color"))})", true),
            new[] { Num("inner", "Inner radius", "0.5"), Num("size", "Outer radius", "1"), Col("color", "Colour"), Pt("at", "Position", "0, 0"), Layer() }, keys: "annulus donut");
        Obj("frame", "Box around", "Shapes", "frame", "A box that fits around another object.",
            c => $"new SurroundingRectangle({c.Args(("!target", "obj"), ("color", "color"), ("buff", "gap"))})", new[] { Need(), Col("color", "Colour"), Num("gap", "Gap", "0.2") }, keys: "surrounding rectangle highlight border");
        Obj("brace", "Brace", "Shapes", "brace", "A curly brace along one side of an object, with an optional label.",
            c => $"new Brace({c.Args(("!target", "obj"), ("!direction", "side"), ("buff", "gap"), ("color", "color"))})" + (c.Empty("label") ? "" : $".Set(b => b.Add(b.Label({c.Arg("label")})))"),
            new[] { Need(), Dir("side", "Side", "Down"), Words("label", "Label", ""), Col("color", "Colour", adv: true), Num("gap", "Gap", "0.15", true) }, keys: "curly bracket label");

        // ================= Text =================
        Obj("text", "Text", "Text", "text", "Words on screen, in any installed font.",
            c => Looks(c, $"new Text({c.Args(("!text", "text"), ("fontSize", "size"), ("color", "color"), ("font", "font"), ("bold", "bold"), ("italic", "italic"))})"),
            Writing(Words("text", "Text", "Hello!", FieldKind.Lines), Num("size", "Size", "48"), Col("color", "Colour"), Font(), Flag("bold", "Bold"), Flag("italic", "Italic")), TextObject, "title label words font write");
        Obj("math", "Equation", "Text", "equation", "Maths notation, typed like LaTeX: x^2, \\frac{a}{b}, \\sqrt{x}, \\pi.",
            c => Looks(c, $"new MathTex({Verbatim(c, "tex")}{Extra(c, ("fontSize", "size"), ("color", "color"))})"),
            Writing(Words("tex", "Formula", "e^{i\\pi} + 1 = 0"), Num("size", "Size", "48"), Col("color", "Colour")), keys: "formula latex tex maths");
        Obj("decimal", "Number on screen", "Text", "number", "Shows a number. Count it up with Change number.",
            c => Looks(c, $"new DecimalNumber({c.Args(("!value", "value"), ("!decimals", "decimals"), ("fontSize", "size"), ("color", "color"), ("prefix", "prefix"), ("suffix", "suffix"))})"),
            Writing(Num("value", "Value", "0"), Num("decimals", "Decimals", "0") with { Socket = false }, Num("size", "Size", "48"), Col("color", "Colour"), Words("prefix", "Before", "", adv: true), Words("suffix", "After", "", adv: true)), Counter, "counter decimal value");
        Obj("part", "Part of text", "Text", "part", "Some of the letters in a text, so you can animate or colour them on their own.",
            c => $"{c.Atom("obj")}.Part({c.Arg("text")})", new[] { Need("obj", "Text", TextObject), Words("text", "Letters", "Hello") }, keys: "letters substring word");

        // ================= Groups =================
        Obj("group", "Group", "Groups", "group", "Several objects that move and animate as one. Can line them up in a row, column or grid.", c =>
        {
            var items = c.Many("item");
            if (items.Count == 0) throw c.Problem("Connect at least one object.");
            var e = $"new Group({string.Join(", ", items)})" + c.Raw("layout") switch
            {
                "row" => $".Arrange(Right, {c.Arg("gap")})", "column" => $".Arrange(Down, {c.Arg("gap")})",
                "grid" => $".ArrangeInGrid(cols: {Int(c, "columns")}, buff: {c.Arg("gap")})", _ => "",
            };
            return c.Empty("at") ? e : e + $".MoveTo({c.Arg("at")})";
        }, new[] { Pick("layout", "Layout", "", new[] { "|As placed", "row|Row", "column|Column", "grid|Grid" }), new PinDef("item", "Object", PinType.Object, Repeats: true), Num("gap", "Spacing", "0.25"), Num("columns", "Grid columns", "3", true), Pt("at", "Position", "", hint: "unchanged") }, keys: "arrange row column grid together list");
        Obj("child", "Item from group", "Groups", "child", "One object out of a group. 0 is the first.",
            c => $"{c.Atom("obj")}[{Int(c, "index")}]", new[] { Need("obj", "Group"), Num("index", "Number", "0") }, keys: "index child element");

        // ================= Appear =================
        Anim("create", "Draw", "Appear", "Draws the outline bit by bit, then fills it.", c => $"Create({c.Arg("obj")})", new[] { Need() }, keys: "create outline");
        Anim("write", "Write", "Appear", "Writes text or an equation as if by hand.", c => $"Write({c.Arg("obj")})", new[] { Need() }, keys: "handwriting text");
        Anim("fadein", "Fade in", "Appear", "Fades in, optionally sliding in from a side or growing.", c => $"FadeIn({c.Arg("obj")}{Slide(c, "from")}{Extra(c, ("scale", "scale"))})",
            new[] { Need(), Pick("from", "Slide in from", "", new[] { "|Nowhere", "Up|Below", "Down|Above", "Right|The left", "Left|The right" }), Num("scale", "Starting size", "1", true) }, keys: "appear slide");
        Anim("grow", "Grow", "Appear", "Grows from nothing, optionally spinning.", c => c.Raw("from") switch
        {
            "" => c.Untouched("spin") ? $"GrowFromCenter({c.Arg("obj")})" : $"SpinInFromNothing({c.Arg("obj")}, {c.Arg("spin")})",
            "arrow" => $"GrowArrow({c.Arg("obj")})",
            var d => $"GrowFromEdge({c.Arg("obj")}, {d})",
        }, new[] { Need(), Pick("from", "From", "", new[] { "|Its centre", "Down|Bottom edge", "Up|Top edge", "Left|Left edge", "Right|Right edge", "arrow|Start of arrow" }), Deg("spin", "Spin (°)", "0", true) }, keys: "scale pop spin arrow");

        // ================= Change =================
        Anim("moveto", "Move to", "Change", "Slides an object to a place, or to another object.", c => $"{c.Atom("obj")}.Animate.MoveTo({c.Arg("at")})", new[] { Need(), Pt("at", "Position", "2, 0") }, keys: "slide position");
        Anim("moveby", "Move by", "Change", "Slides an object some distance from where it is.", c => $"{c.Atom("obj")}.Animate.Shift({c.Arg("by")})", new[] { Need(), Pt("by", "Distance", "2, 0") }, keys: "shift slide");
        Anim("movenext", "Move next to", "Change", "Slides an object to the side of another one.", c => $"{c.Atom("obj")}.Animate.NextTo({c.Args(("!other", "other"), ("!direction", "side"), ("buff", "gap"))})", new[] { Need(), Need("other", "Next to"), Dir("side", "Side", "Right"), Num("gap", "Gap", "0.25") });
        Anim("rotate", "Rotate", "Change", "Turns an object around its centre or another point. Positive is anticlockwise.", c => $"Rotate({c.Arg("obj")}, {c.Arg("angle")}{(c.Empty("about") ? "" : ", " + c.Arg("about"))})", new[] { Need(), Deg("angle", "Angle (°)", "90"), Pt("about", "Around", "", hint: "its centre") }, keys: "turn spin orbit");
        Anim("scale", "Resize", "Change", "Makes an object bigger or smaller. 2 is double size.", c => $"{c.Atom("obj")}.Animate.Scale({c.Arg("by")})", new[] { Need(), Num("by", "Times", "2") }, keys: "scale grow shrink size");
        Anim("recolor", "Change colour", "Change", "Fades to another colour.", c => $"{c.Atom("obj")}.Animate.SetColor({c.Arg("color")})", new[] { Need(), Col("color", "Colour", "Yellow") }, keys: "recolour paint");
        Anim("change", "Change several things", "Change", "Moves, turns, resizes and recolours in one go. Fields you leave empty stay as they are.", c =>
        {
            var e = "";
            if (!c.Empty("color")) e += $".SetColor({c.Arg("color")})";
            if (!c.Empty("fill")) e += $".SetFill(opacity: {c.Arg("fill")})";
            if (!c.Empty("opacity")) e += $".SetOpacity({c.Arg("opacity")})";
            if (!c.Empty("line")) e += $".SetStroke(width: {c.Arg("line")})";
            if (!c.Empty("scale")) e += $".Scale({c.Arg("scale")})";
            if (!c.Empty("angle")) e += $".Rotate({c.Arg("angle")})";
            if (!c.Empty("at")) e += $".MoveTo({c.Arg("at")})";
            if (e == "") throw c.Problem("Fill in at least one thing to change.");
            return c.Atom("obj") + ".Animate" + e;
        }, new[] { Need(), Pt("at", "Move to", "", hint: "unchanged"), Num("scale", "Resize (times)", "", hint: "unchanged"), Deg("angle", "Rotate (°)", "", hint: "unchanged"), Col("color", "Colour", hint: "unchanged"), Num("fill", "Fill (0–1)", "", hint: "unchanged"), Num("opacity", "Opacity", "", true, "unchanged"), Num("line", "Line width", "", true, "unchanged") }, keys: "animate combine style fill opacity");
        Anim("transform", "Morph", "Change", "Turns one object into another. Afterwards, use the second object in later steps.", c =>
        {
            var fn = c.Raw("mode") switch { "copy" => "TransformFromCopy", "become" => "Transform", _ => "ReplacementTransform" };
            return $"{fn}({c.Arg("obj")}, {c.Arg("to")}{Extra(c, ("pathArc", "arc"))})";
        }, new[] { Need("obj", "From"), Need("to", "Into"), Pick("mode", "Afterwards", "", new[] { "|Second is on screen", "copy|Both are on screen", "become|First looks like second" }), Deg("arc", "Curved path (°)", "0", true) }, keys: "transform become replace");
        Anim("alongpath", "Move along path", "Change", "Moves an object along the outline of another one.", c => $"MoveAlongPath({c.Arg("obj")}, {c.Arg("path")}{(c.Checked("turn") ? ", rotate: true" : "")})", new[] { Need(), Need("path", "Path"), Flag("turn", "Turn with path") }, 1, "Linear", "follow orbit curve");
        Anim("count", "Change number", "Change", "Counts a number on screen, or a tracker, to a new value.", c => $"{c.Atom("obj")}.Animate.SetValue({c.Arg("value")})", new[] { Need("obj", "Number", Tracker), Num("value", "New value", "10") }, keys: "count animate tracker value setvalue");

        // ================= Emphasis =================
        Anim("indicate", "Highlight", "Emphasis", "Briefly grows and changes colour.", c => $"Indicate({c.Arg("obj")}{Extra(c, ("scale", "scale"), ("color", "color"))})", new[] { Need(), Col("color", "Colour"), Num("scale", "Size", "1.2", true) }, 1, "ThereAndBack", "indicate pulse");
        Anim("circumscribe", "Draw around", "Emphasis", "Draws a temporary box or circle around an object.", c => $"Circumscribe({c.Arg("obj")}{Extra(c, ("color", "color"))}{(c.Checked("circle") ? ", circle: true" : "")})", new[] { Need(), Col("color", "Colour"), Flag("circle", "Circle") }, keys: "circumscribe box highlight");
        Anim("flash", "Flash", "Emphasis", "A burst of lines at a point.", c => $"Flash({c.Arg("at")}{Extra(c, ("color", "color"), ("radius", "size"))})", new[] { Pt("at", "Position", "0, 0"), Col("color", "Colour"), Num("size", "Size", "0.8", true) }, keys: "burst spark");
        Anim("wiggle", "Wiggle", "Emphasis", "Shakes an object.", c => $"Wiggle({c.Arg("obj")})", new[] { Need() }, 2, "Linear", "shake");

        // ================= Disappear =================
        Anim("fadeout", "Fade out", "Disappear", "Fades out, optionally sliding away.", c => $"FadeOut({c.Arg("obj")}{Slide(c, "to")}{Extra(c, ("scale", "scale"))})",
            new[] { Need(), Pick("to", "Slide out", "", new[] { "|Nowhere", "Up|Upwards", "Down|Downwards", "Left|To the left", "Right|To the right" }), Num("scale", "Ending size", "1", true) }, keys: "vanish hide");
        Anim("uncreate", "Erase", "Disappear", "Undraws the outline, then removes the object.", c => $"Uncreate({c.Arg("obj")})", new[] { Need() }, keys: "uncreate undraw");
        Anim("unwrite", "Unwrite", "Disappear", "Writing in reverse.", c => $"Unwrite({c.Arg("obj")})", new[] { Need() });
        Anim("shrink", "Shrink away", "Disappear", "Shrinks to nothing.", c => $"ShrinkToCenter({c.Arg("obj")})", new[] { Need() }, keys: "vanish");
        Act("fadeall", "Fade everything out", "Disappear", "Clears the screen with a fade.", c => $"FadeOutAll({c.Args(("seconds", "time"))});", new[] { Num("time", "Seconds", "1") }, keys: "clear end");

        // ================= Instant =================
        Act("show", "Show", "Instant", "Puts an object on screen at once, without animation.", c => $"Add({c.Arg("obj")});", new[] { Need() }, keys: "add appear");
        Act("hide", "Hide", "Instant", "Takes an object off screen at once.", c => $"Remove({c.Arg("obj")});", new[] { Need() }, keys: "remove");
        Act("clear", "Clear screen", "Instant", "Removes everything at once.", _ => "ClearScreen();", Array.Empty<PinDef>());
        Act("place", "Place at", "Instant", "Moves an object at once. Use it before showing the object.", c => $"{c.Atom("obj")}.MoveTo({c.Arg("at")});", new[] { Need(), Pt("at", "Position", "0, 0") }, keys: "position set");
        Act("placenext", "Place next to", "Instant", "Puts an object beside another one at once.", c => $"{c.Atom("obj")}.NextTo({c.Args(("!target", "other"), ("!direction", "side"), ("buff", "gap"))});", new[] { Need(), Need("other", "Next to"), Dir("side", "Side", "Down"), Num("gap", "Gap", "0.25") }, keys: "position beside");
        Act("placeedge", "Place at edge", "Instant", "Puts an object at an edge or corner of the screen.", c => $"{c.Atom("obj")}.ToEdge({c.Args(("!edge", "side"), ("buff", "gap"))});", new[] { Need(), Dir("side", "Edge", "Up", EdgeChoices), Num("gap", "Margin", "0.5") }, keys: "corner top bottom title");
        Act("paint", "Set colour", "Instant", "Recolours an object at once.", c => $"{c.Atom("obj")}.SetColor({c.Arg("color")});", new[] { Need(), Col("color", "Colour", "Yellow") });
        Act("duplicate", "Duplicate", "Instant", "Makes an independent copy as it is now.", c => $"{c.Atom("obj")}.Copy()", new[] { Need() }, Out(PinType.Object, "Copy", "copy"), "copy", "clone");

        // ================= Flow =================
        Act("wait", "Wait", "Flow", "Holds the picture for a while.", c => $"Wait({c.Args(("seconds", "time"))});", new[] { Num("time", "Seconds", "1") }, keys: "pause delay");
        Act("click", "Wait for click", "Flow", "In a presentation, stops here until you press a key or click.", _ => "WaitForClick();", Array.Empty<PinDef>(), keys: "presentation present slide next key press mouse stop pause");
        Ctl("loopclick", "Repeat until click", "In a presentation, plays the steps on “Repeats” over and over until you press a key or click.", Array.Empty<PinDef>(),
            new[] { new PinDef("body", "Repeats", Flow), After }, "presentation present slide loop key press");
        Act("notes", "Speaker notes", "Flow", "Notes that only you see while presenting. They belong to the step you are on.", c => $"Notes({c.Arg("text")});", new[] { Words("text", "Notes", "What to say", FieldKind.Lines) }, keys: "presentation present presenter comment remember");
        Ctl("together", "At the same time", "Runs every branch at the same time, then carries on. A branch can have several steps. Stagger starts each branch a little later than the one before.",
            new[] { Num("lag", "Stagger (0–1)", "0") }, new[] { new PinDef("branch", "Branch", Flow, Repeats: true), After }, "parallel simultaneous lagged stagger");
        Ctl("repeat", "Repeat", "Does the steps on “Each time” again and again. Index counts 0, 1, 2…", new[] { Num("times", "Times", "3") },
            new[] { new PinDef("body", "Each time", Flow), Out(Number, "Index", "index"), After }, "loop for");
        Ctl("foreach", "For each in group", "Does the steps on “Each time” once for every object in a group.", new[] { Need("obj", "Group") },
            new[] { new PinDef("body", "Each time", Flow), Out(PinType.Object, "Object", "item"), Out(Number, "Index", "index"), After }, "loop all items");
        Ctl("if", "If", "Picks between two paths.", new[] { Need("test", "Condition", Bool) },
            new[] { new PinDef("yes", "Yes", Flow), new PinDef("no", "No", Flow), After }, "branch condition");
        Act("code", "C# code", "Flow", "Your own C# in the middle of the graph. Write {A}, {B} or {C} to use what's connected to those inputs.", c => Fill(c, "A", "B", "C"),
            CodeInputs.Prepend(Source("Play(Flash(Origin));")).ToArray(), keys: "script custom");

        // ================= Graphs =================
        Obj("axes", "Axes", "Graphs", "axes", "A pair of axes to plot on.",
            c => Finish(c, $"new Axes(({c.Arg("x0")}, {c.Arg("x1")}, {c.Arg("xs")}), ({c.Arg("y0")}, {c.Arg("y1")}, {c.Arg("ys")}){Extra(c, ("width", "w"), ("height", "h"), ("color", "color"), ("numbers", "numbers"))})", true),
            new[] { Num("x0", "X from", "-5"), Num("x1", "X to", "5"), Num("y0", "Y from", "-3"), Num("y1", "Y to", "3"), Flag("numbers", "Numbers"), Num("xs", "X step", "1", true), Num("ys", "Y step", "1", true), Num("w", "Width", "10", true), Num("h", "Height", "6", true), Col("color", "Colour", adv: true), Pt("at", "Position", "0, 0", true), Layer() }, Axes, "coordinate system plot chart");
        Obj("plane", "Grid", "Graphs", "plane", "Axes with a background grid.", c => $"new NumberPlane({(c.Untouched("color") ? "" : "gridColor: " + c.Arg("color"))})", new[] { Col("color", "Grid colour") }, Axes, "number plane coordinate");
        Obj("numberline", "Number line", "Graphs", "numberLine", "A line with ticks and numbers.",
            c => Finish(c, $"new NumberLine({c.Arg("from")}, {c.Arg("to")}, {c.Arg("step")}, {c.Arg("length")}{Extra(c, ("color", "color"))}, numbers: true)", true),
            new[] { Num("from", "From", "-5"), Num("to", "To", "5"), Num("step", "Step", "1"), Num("length", "Length", "10"), Col("color", "Colour"), Pt("at", "Position", "0, 0"), Layer() });
        Obj("plot", "Plot formula", "Graphs", "graph", "Draws y = f(x) on axes. Write maths the normal way: 2x^2, sin(x), sqrt(x).",
            c => $"{c.Atom("axes")}.Plot(x => {Formula.ToCSharp(c.Raw("f"), "x")}{Extra(c, ("xFrom", "from"), ("xTo", "to"), ("color", "color"))})",
            new[] { Need("axes", "Axes", Axes), Maths("y =", "sin(x)"), Col("color", "Colour"), Num("from", "X from", "", true, "whole axis"), Num("to", "X to", "", true, "whole axis") }, PinType.Graph, "function curve graph");
        Obj("area", "Area under graph", "Graphs", "area", "Shades the region between a graph and the x axis.",
            c => $"{c.Atom("axes")}.Area({c.Args(("!graph", "graph"), ("!from", "from"), ("!to", "to"), ("color", "color"), ("opacity", "opacity"))})",
            new[] { Need("axes", "Axes", Axes), Need("graph", "Graph", PinType.Graph), Num("from", "X from", "0"), Num("to", "X to", "2"), Col("color", "Colour"), Num("opacity", "Opacity", "0.4", true) }, keys: "integral fill shade");
        Obj("riemann", "Area as bars", "Graphs", "bars", "Rectangles that approximate the area under a graph.",
            c => $"{c.Atom("axes")}.RiemannRectangles({c.Atom("graph")}.Function, {c.Args(("!from", "from"), ("!to", "to"), ("!dx", "width"), ("color", "color"))})",
            new[] { Need("axes", "Axes", Axes), Need("graph", "Graph", PinType.Graph), Num("from", "X from", "0"), Num("to", "X to", "2"), Num("width", "Bar width", "0.25"), Col("color", "Colour") }, keys: "riemann rectangles integral");
        Obj("tangent", "Tangent line", "Graphs", "tangent", "A line that touches a graph at one x value.",
            c => $"{c.Atom("axes")}.TangentLine({c.Atom("graph")}.Function, {c.Args(("!x", "x"), ("length", "length"), ("color", "color"))})",
            new[] { Need("axes", "Axes", Axes), Need("graph", "Graph", PinType.Graph), Num("x", "At x", "1"), Num("length", "Length", "4"), Col("color", "Colour") }, keys: "slope derivative");
        Obj("axislabels", "Axis labels", "Graphs", "labels", "Names for the two axes.", c => $"{c.Atom("axes")}.AxisLabels({c.Arg("x")}, {c.Arg("y")})", new[] { Need("axes", "Axes", Axes), Words("x", "X label", "x"), Words("y", "Y label", "y") });
        Val("graphpoint", "Point on graph", "Graphs", "Where a graph is at some x. Plug it into a position.", PinType.Point, c => $"{c.Atom("axes")}.C2P({c.Arg("x")}, {c.Atom("graph")}.Function({c.Arg("x")}))", new[] { Need("axes", "Axes", Axes), Need("graph", "Graph", PinType.Graph), Num("x", "X", "1") });
        Val("axespoint", "Point on axes", "Graphs", "Where the coordinates (x, y) are on screen.", PinType.Point, c => $"{c.Atom("axes")}.C2P({c.Arg("x")}, {c.Arg("y")})", new[] { Need("axes", "Axes", Axes), Num("x", "X", "1"), Num("y", "Y", "1") }, keys: "coordinates c2p");

        // ================= Live =================
        Obj("tracker", "Tracker", "Live", "tracker", "An invisible number that you can animate with Change number. Use it with Keep updated to drive other objects.", c => $"new ValueTracker({c.Arg("value")})", new[] { Num("value", "Start value", "0") }, Tracker, "value variable slider");
        Obj("always", "Keep updated", "Live", "live", "Rebuilds an object on every frame, so it follows trackers and moving objects.", c => $"Always(() => {c.Inline("obj")})", new[] { Need() }, keys: "always redraw updater follow live");
        Obj("linklive", "Connecting line", "Live", "link", "A line between two objects that follows them both.", c => $"Always(() => new Line({c.Args(("!start", "a"), ("!end", "b"), ("color", "color"))}))", new[] { Need("a", "From", PinType.Point), Need("b", "To", PinType.Point), Col("color", "Colour") }, keys: "link join follow");
        Act("follow", "Stay next to", "Live", "From now on, keeps an object beside another one, wherever it goes.", c => $"{c.Atom("obj")}.AddUpdater(m => m.NextTo({c.Args(("!target", "other"), ("!direction", "side"), ("buff", "gap"))}));", new[] { Need(), Need("other", "Next to"), Dir("side", "Side", "Up"), Num("gap", "Gap", "0.25") }, keys: "attach updater follow label");
        Act("stick", "Stay on top of", "Live", "From now on, keeps an object centred on a point or another object.", c => $"{c.Atom("obj")}.AddUpdater(m => m.MoveTo({c.Arg("at")}));", new[] { Need(), Pt("at", "Position", "0, 0") }, keys: "attach updater follow");
        Act("unfollow", "Stop following", "Live", "Ends Stay next to and Stay on top of.", c => $"{c.Atom("obj")}.ClearUpdaters();", new[] { Need() }, keys: "clear updaters detach");

        // ================= Camera =================
        Anim("zoom", "Move camera", "Camera", "Zooms and pans. Zoom 2 is twice as close.", c => $"Camera.Animate.SetWidth(FrameWidth / {c.Atom("zoom")}).MoveTo({c.Arg("at")})", new[] { Pt("at", "Look at", "0, 0"), Num("zoom", "Zoom", "2") }, keys: "zoom pan look");
        Anim("zoomout", "Reset camera", "Camera", "Goes back to the normal view.", _ => "Camera.Animate.SetWidth(FrameWidth).MoveTo(Origin)", Array.Empty<PinDef>(), keys: "zoom out restore");

        // ================= Values =================
        Val("number", "Number", "Values", "A number to use in several places.", Number, c => c.Arg("value"), new[] { Num("value", "Value", "1") with { Socket = false } }, keys: "constant", variable: "number");
        Val("formula", "Calculate", "Values", "Works out a formula. Use the inputs as a, b and c.", Number, c =>
        {
            var code = Formula.ToCSharp(c.Raw("f"), "a", "b", "c");
            return System.Text.RegularExpressions.Regex.Replace(code, @"(?<![\w.])[abc](?![\w(])", m => c.Atom(m.Value));
        }, new[] { Maths("=", "a * 2 + b"), Num("a", "a", "1"), Num("b", "b", "0"), Num("c", "c", "0", true) }, keys: "math add subtract multiply divide sin cos expression plus minus times");
        Val("random", "Random number", "Values", "A random number. The same ones come up every time you play, so the result doesn't jump around.", Number, c => $"RandomRange({c.Arg("min")}, {c.Arg("max")})", new[] { Num("min", "From", "-3"), Num("max", "To", "3") }, true, "dice chance", "random");
        Val("point", "Point", "Values", "A position made from x and y. (0, 0) is the centre; the screen is about 14 wide and 8 high.", PinType.Point, c => $"V({c.Arg("x")}, {c.Arg("y")})", new[] { Num("x", "X", "0"), Num("y", "Y", "0") }, keys: "vector position xy", variable: "point");
        Val("polar", "Point on a circle", "Values", "A position at an angle and distance from a centre. Handy with Repeat.", PinType.Point, c => (c.Untouched("center") ? "" : c.Atom("center") + " + ") + $"Vec2.Polar({c.Arg("r")}, {c.Arg("angle")})", new[] { Num("r", "Distance", "2"), Deg("angle", "Angle (°)", "0"), Pt("center", "Around", "0, 0") }, keys: "polar angle radius");
        Val("addpoints", "Add points", "Values", "Moves a position by a distance.", PinType.Point, c => $"{c.Atom("a")} + {c.Atom("b")}", new[] { Pt("a", "Point", "0, 0"), Pt("b", "Moved by", "1, 0") }, keys: "offset shift vector sum");
        Val("positionof", "Position of", "Values", "Where an object is right now: its centre or one of its edges.", PinType.Point, c => c.Atom("obj") + (c.Raw("where") == "" ? ".Center" : $".GetEdge({c.Raw("where")})"), new[] { Need(), Pick("where", "Spot", "", EdgeChoices.Prepend("|Centre").ToArray()) }, keys: "center edge corner");
        Val("sizeof", "Measure", "Values", "A measurement of an object right now.", Number, c => $"{c.Atom("obj")}.{c.Raw("what")}", new[] { Need(), Pick("what", "What", "Width", new[] { "Width|Width", "Height|Height", "Center.X|X position", "Center.Y|Y position" }) }, keys: "width height size x y");
        Val("color", "Colour", "Values", "A colour to use in several places.", PinType.Color, c => c.Arg("color"), new[] { Col("color", "Colour", "Blue") with { Socket = false } }, variable: "color");
        Val("hue", "Rainbow colour", "Values", "A colour from its hue: 0 red, 120 green, 240 blue. Try Index × 30 in a Repeat.", PinType.Color, c => $"Hsv({c.Args(("!hue", "hue"), ("saturation", "s"), ("value", "v"))})", new[] { Num("hue", "Hue (0–360)", "200"), Num("s", "Saturation", "1", true), Num("v", "Brightness", "1", true) }, keys: "hsv gradient");
        Val("mix", "Mix colours", "Values", "Blends two colours. 0 is the first, 1 is the second.", PinType.Color, c => $"Color.Lerp({c.Arg("a")}, {c.Arg("b")}, {c.Arg("t")})", new[] { Col("a", "First", "Blue"), Col("b", "Second", "Yellow"), Num("t", "Amount", "0.5") }, keys: "blend gradient lerp");
        Val("join", "Join words", "Values", "Puts words and numbers together.", PinType.Text, c => c.Many("text") is { Count: > 0 } l ? string.Join(" + ", l.Select(Generator.Atomic)) : "\"\"", new[] { new PinDef("text", "Part", PinType.Text, FieldKind.Text, Repeats: true) }, keys: "concatenate string");
        Val("compare", "Compare", "Values", "Compares two numbers, for use with If.", Bool, c => $"{c.Atom("a")} {c.Raw("op")} {c.Atom("b")}", new[] { Num("a", "A", "0"), Pick("op", "Is", "<", new[] { "<|less than", "<=|at most", ">|more than", ">=|at least", "==|equal to", "!=|different from" }), Num("b", "B", "5") }, keys: "less greater equal condition");
        Val("every", "Every so often", "Values", "Yes on every 2nd (or 3rd, 4th…) time round a Repeat.", Bool, c => $"{c.Atom("n")} % {c.Atom("every")} == 0", new[] { Num("n", "Index", "0"), Num("every", "Every", "2") }, keys: "modulo even odd alternate");
        Obj("codeobject", "Object from C#", "Values", "custom", "Any object written as C#, such as new Star(7, 2, 1, Gold). Use {A}, {B} and {C} for the inputs.", c => Fill(c, "A", "B", "C").TrimEnd(';'), CodeInputs.Prepend(Source("new Star(7, 2, 1, Gold)")).ToArray(), keys: "custom expression script");

        byId = all.ToDictionary(d => d.Id);
    }

    /// <summary>Node types matching a search, best first.</summary>
    public static IEnumerable<NodeDef> Search(string query)
    {
        var words = query.Trim().ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        int Score(NodeDef d)
        {
            int total = 0; var title = d.Title.ToLowerInvariant();
            foreach (var w in words)
            {
                int s = title == w ? 100 : title.StartsWith(w) ? 60 : title.Contains(" " + w) ? 45 : d.Keywords.Split(' ').Any(k => k.StartsWith(w)) ? 30 : title.Contains(w) ? 20
                    : d.Category.ToLowerInvariant().StartsWith(w) ? 12 : d.Summary.ToLowerInvariant().Contains(w) ? 5 : 0;
                if (s == 0) return 0;
                total += s;
            }
            return total;
        }
        var list = all.Where(d => d.Kind != NodeKind.Start);
        return words.Length == 0 ? list : list.Select(d => (d, s: Score(d))).Where(x => x.s > 0).OrderByDescending(x => x.s).Select(x => x.d);
    }
}
