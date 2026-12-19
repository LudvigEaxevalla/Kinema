using System.Reflection;

namespace Kinema.Studio;

public static class Examples
{
    public sealed record Example(string Title, string Description, string Resource, bool Visual = false);

    public static readonly Example[] All =
    {
        new("Welcome tour", "A quick tour of what Kinema can do", "01_welcome.cs"),
        new("Shapes and transforms", "Shapes, colours, positioning and morphing", "02_shapes.cs"),
        new("Text and equations", "Writing text and stepping through an equation", "03_text_math.cs"),
        new("Graphing a function", "Axes, plots, areas and a moving tangent line", "04_graphs.cs"),
        new("Unit circle and sine wave", "A point on a circle tracing out a sine curve", "05_unit_circle.cs"),
        new("Updaters and trackers", "Objects that follow other objects automatically", "06_updaters.cs"),
        new("Camera moves", "Zooming and panning the camera", "07_camera.cs"),
        new("Riemann sums", "Approximating an area with rectangles", "08_riemann.cs"),
        new("Epicycles", "Rotating circles drawing a curve", "09_epicycles.cs"),
        new("Presentation", "Stops, a part that repeats, and speaker notes. Press F11 to present it", "10_presentation.cs"),
        new("Shapes, step by step", "Nodes joined in the order they play, some at the same time", "v1_shapes.cs", true),
        new("Flower from a loop", "A Repeat node draws twelve petals in rainbow colours", "v2_flower.cs", true),
        new("Slope of a wave", "A tracker moves a point and a tangent line along a graph", "v3_slope.cs", true),
    };

    public static string Get(string resource)
    {
        using var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("Examples." + resource);
        return s == null ? "// example not found" : new StreamReader(s).ReadToEnd().Replace("\r", "");
    }
}
