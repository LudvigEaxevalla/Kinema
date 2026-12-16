using System.Collections.Concurrent;
using SkiaSharp;

namespace Kinema;

/// <summary>Finds fonts by name. Fonts that ship with Windows but not with Linux are replaced by bundled open fonts with the same or similar proportions.</summary>
public static class Fonts
{
    /// <summary>The font used when a script doesn't choose one.</summary>
    public const string Standard = "Segoe UI";

    /// <summary>Every font family installed on this computer, sorted by name.</summary>
    public static IReadOnlyList<string> Families => families.Value;
    static readonly Lazy<string[]> families = new(() => SKFontManager.Default.FontFamilies
        .Where(f => !string.IsNullOrWhiteSpace(f) && !f.StartsWith('@') && !f.StartsWith('.')).Append(Standard)
        .Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(f => f, StringComparer.OrdinalIgnoreCase).ToArray());

    /// <summary>True if the family can be drawn faithfully: it is installed, or Kinema bundles a match for it.</summary>
    public static bool IsAvailable(string family) => installed.Value.Contains(family) || Substitute(family) != null;

    /// <summary>The typeface Kinema uses for a family (for font pickers and previews).</summary>
    public static SKTypeface Typeface(string family, bool bold = false, bool italic = false) => Get(family, bold, italic).face;

    /// <summary>Set KINEMA_BUNDLED_FONTS=1 to always use the bundled fonts, e.g. to get identical output on every system.</summary>
    static readonly bool ForceBundled = Environment.GetEnvironmentVariable("KINEMA_BUNDLED_FONTS") == "1";

    static readonly Lazy<HashSet<string>> installed = new(() => new HashSet<string>(SKFontManager.Default.FontFamilies, StringComparer.OrdinalIgnoreCase));
    static readonly ConcurrentDictionary<string, SKTypeface?> bundled = new();

    // requested family → (regular, bold, italic) files; a missing italic is slanted instead
    static (string regular, string bold, string? italic)? Substitute(string family) => family.ToLowerInvariant() switch
    {
        "segoe ui" or "segoe ui variable" => ("Selawik", "Selawik-Bold", null),
        "segoe ui semibold" => ("Selawik-Semibold", "Selawik-Bold", null),
        "cambria math" => ("STIXTwoMath-Regular", "STIXTwoMath-Regular", "STIXTwoMath-Regular"),
        "cambria" => ("STIXTwoText-Regular", "STIXTwoText-Bold", "STIXTwoText-Italic"),
        "consolas" or "cascadia code" or "cascadia mono" => ("CascadiaMono-Regular", "CascadiaMono-Bold", null),
        _ => null,
    };

    // common Windows names → equivalents that Linux systems usually have
    static string[] Aliases(string family) => family.ToLowerInvariant() switch
    {
        "arial" or "helvetica" or "verdana" or "tahoma" or "calibri" => new[] { "Liberation Sans", "Arimo", "DejaVu Sans", "Noto Sans" },
        "times new roman" or "georgia" => new[] { "Liberation Serif", "Tinos", "DejaVu Serif", "Noto Serif" },
        "courier new" => new[] { "Liberation Mono", "Cousine", "DejaVu Sans Mono", "Noto Sans Mono" },
        _ => Array.Empty<string>(),
    };

    /// <summary>The typeface for a family and style, and whether it must be slanted by hand because it has no italic.</summary>
    internal static (SKTypeface face, bool slant) Get(string family, bool bold, bool italic)
    {
        var sub = Substitute(family);
        if (!(ForceBundled && sub != null))
        {
            foreach (var name in new[] { family }.Concat(Aliases(family)))
                if (installed.Value.Contains(name) && SKTypeface.FromFamilyName(name, bold ? SKFontStyleWeight.Bold : SKFontStyleWeight.Normal, SKFontStyleWidth.Normal, italic ? SKFontStyleSlant.Italic : SKFontStyleSlant.Upright) is { } f)
                    return (f, false);
        }
        var (r, b, i) = sub ?? ("Selawik", "Selawik-Bold", null);
        var file = italic && i != null ? i : bold ? b : r;
        return (Bundled(file) ?? SKTypeface.Default, italic && i == null);
    }

    /// <summary>A bundled font that covers symbols most text fonts lack.</summary>
    internal static SKTypeface? SymbolFallback => Bundled("STIXTwoMath-Regular");

    static SKTypeface? Bundled(string file) => bundled.GetOrAdd(file, f =>
    {
        using var s = typeof(Fonts).Assembly.GetManifestResourceStream("Fonts." + f + ".ttf");
        if (s == null) return null;
        using var data = SKData.Create(s);
        return SKTypeface.FromData(data);
    });
}
