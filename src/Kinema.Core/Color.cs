using System.Globalization;

namespace Kinema;

/// <summary>An RGBA colour with components from 0 to 1.</summary>
/// <remarks>Strings convert automatically, so <c>"#ff8800"</c> or <c>"#f80"</c> works anywhere a Color is expected.</remarks>
public readonly record struct Color(double R, double G, double B, double A = 1)
{
    /// <summary>Parses "#rgb", "#rrggbb" or "#rrggbbaa".</summary>
    public static Color Hex(string hex)
    {
        var h = hex.Trim().TrimStart('#');
        if (h.Length is 3 or 4) h = string.Concat(h.Select(c => $"{c}{c}"));
        if (h.Length is not (6 or 8)) throw new ArgumentException($"'{hex}' is not a valid hex colour. Use #rgb, #rrggbb or #rrggbbaa.");
        int P(int i) => int.Parse(h.AsSpan(i, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        return new Color(P(0) / 255.0, P(2) / 255.0, P(4) / 255.0, h.Length == 8 ? P(6) / 255.0 : 1);
    }

    /// <summary>A colour from 0–255 RGB components.</summary>
    public static Color Rgb(int r, int g, int b, double alpha = 1) => new(r / 255.0, g / 255.0, b / 255.0, alpha);

    /// <summary>A colour from hue (0–360°), saturation and value (0–1).</summary>
    public static Color Hsv(double hue, double saturation = 1, double value = 1)
    {
        hue = ((hue % 360) + 360) % 360 / 60;
        var c = value * saturation; var x = c * (1 - Math.Abs(hue % 2 - 1)); var m = value - c;
        var (r, g, b) = (int)hue switch { 0 => (c, x, 0.0), 1 => (x, c, 0.0), 2 => (0.0, c, x), 3 => (0.0, x, c), 4 => (x, 0.0, c), _ => (c, 0.0, x) };
        return new Color(r + m, g + m, b + m);
    }

    public static implicit operator Color(string hex) => Hex(hex);

    /// <summary>Blends towards <paramref name="other"/>; t = 0 gives this colour, t = 1 gives other.</summary>
    public Color Mix(Color other, double t) => Lerp(this, other, t);
    public static Color Lerp(Color a, Color b, double t) =>
        new(a.R + (b.R - a.R) * t, a.G + (b.G - a.G) * t, a.B + (b.B - a.B) * t, a.A + (b.A - a.A) * t);
    /// <summary>Mixes with white by <paramref name="amount"/> (0–1).</summary>
    public Color Lighter(double amount = 0.3) => Lerp(this, new Color(1, 1, 1, A), amount);
    /// <summary>Mixes with black by <paramref name="amount"/> (0–1).</summary>
    public Color Darker(double amount = 0.3) => Lerp(this, new Color(0, 0, 0, A), amount);
    public Color WithAlpha(double alpha) => this with { A = alpha };

    /// <summary>A gradient sampled at <paramref name="count"/> evenly spaced points through the given colours.</summary>
    public static Color[] Gradient(int count, params Color[] stops)
    {
        if (stops.Length == 0) throw new ArgumentException("Gradient needs at least one colour.");
        var result = new Color[count];
        for (int i = 0; i < count; i++)
        {
            if (stops.Length == 1) { result[i] = stops[0]; continue; }
            var t = count == 1 ? 0 : (double)i / (count - 1) * (stops.Length - 1);
            var k = Math.Min((int)t, stops.Length - 2);
            result[i] = Lerp(stops[k], stops[k + 1], t - k);
        }
        return result;
    }

    internal static double C(double v) => Math.Clamp(v, 0, 1);
    public override string ToString() => $"#{(int)(C(R) * 255):x2}{(int)(C(G) * 255):x2}{(int)(C(B) * 255):x2}" + (A < 1 ? $"{(int)(C(A) * 255):x2}" : "");
}
