namespace Kinema.Visual;

public enum PinType { Flow, Object, TextObject, Axes, Graph, Tracker, Counter, Number, Point, Color, Text, Bool, Any }

/// <summary>The kind of field shown next to an input that has no wire.</summary>
public enum FieldKind { None, Number, Text, Lines, Point, Color, Choice, Check, Font, Formula, Code }

/// <summary>An input or output on a node.</summary>
/// <param name="Id">Stable id used in saved files.</param>
/// <param name="Default">Text of the field until the user changes it; empty means “not set”.</param>
/// <param name="Choices">For <see cref="FieldKind.Choice"/>: value|label pairs.</param>
/// <param name="Required">The node does nothing until this is connected.</param>
/// <param name="Advanced">Hidden until the node is expanded (or the pin is used).</param>
/// <param name="Repeats">Another pin of this kind appears whenever all are connected.</param>
/// <param name="Degrees">The number is typed in degrees and converted in the code.</param>
/// <param name="Socket">False for settings that can't be wired.</param>
/// <param name="Placeholder">Shown in an empty field.</param>
public sealed record PinDef(string Id, string Label, PinType Type, FieldKind Field = FieldKind.None, string Default = "", string[]? Choices = null,
    bool Required = false, bool Advanced = false, bool Repeats = false, bool Degrees = false, bool Socket = true, string? Placeholder = null);

public static class PinTypes
{
    public static bool IsObject(PinType t) => t is PinType.Object or PinType.TextObject or PinType.Axes or PinType.Graph or PinType.Counter;
    /// <summary>Things with a current value that can be read as a number.</summary>
    public static bool HasValue(PinType t) => t is PinType.Tracker or PinType.Counter;

    /// <summary>Whether an output of one type can be plugged into an input of another. Sensible conversions are done in the generated code.</summary>
    public static bool Fits(PinType from, PinType to) =>
        from == to && from != PinType.Any
        || (from == PinType.Flow) == (to == PinType.Flow) && (
            to == PinType.Any || from == PinType.Any
            || to == PinType.Object && IsObject(from)
            || to == PinType.Point && IsObject(from)          // an object stands for its centre
            || to == PinType.Tracker && from == PinType.Counter
            || to == PinType.Number && HasValue(from) // a tracker stands for its current value
            || to == PinType.Text && (from == PinType.Number || HasValue(from)));

    public static string Name(PinType t) => t switch
    {
        PinType.Flow => "A step", PinType.Object => "An object", PinType.TextObject => "Text on screen", PinType.Axes => "Axes", PinType.Graph => "A graph", PinType.Tracker => "A tracker", PinType.Counter => "A number on screen",
        PinType.Number => "A number", PinType.Point => "A point", PinType.Color => "A colour", PinType.Text => "Words", PinType.Bool => "Yes/no", _ => "Anything",
    };
}
