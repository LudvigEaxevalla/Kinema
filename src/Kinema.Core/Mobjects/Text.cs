using System.Collections.Concurrent;
using System.Text;
using SkiaSharp;

namespace Kinema;

public enum TextAlign { Left, Center, Right }

/// <summary>Turns font glyphs into vector paths (cached).</summary>
internal static class Glyphs
{
    public const double EmPerFontSize = 1.0 / 64; // fontSize 48 → 0.75 units per em
    const float RefSize = 100f;

    public sealed record Glyph(VPath Path, double Advance); // in em units, y up, origin on baseline
    static readonly ConcurrentDictionary<(string, bool, bool, int), Glyph> cache = new();
    static readonly ConcurrentDictionary<(string, bool, bool), (SKTypeface face, bool slant)> faces = new();

    static SKFont Font(string family, bool bold, bool italic)
    {
        var (face, slant) = faces.GetOrAdd((family, bold, italic), k => Fonts.Get(k.Item1, k.Item2, k.Item3));
        return new SKFont(face, RefSize) { SkewX = slant ? -0.2f : 0 };
    }

    public static Glyph Get(string family, bool bold, bool italic, int codepoint) => cache.GetOrAdd((family, bold, italic, codepoint), k =>
    {
        using var font = Font(k.Item1, k.Item2, k.Item3);
        var g = font.GetGlyph(k.Item4);
        if (g == 0)
        {
            var style = new SKFontStyle(k.Item2 ? SKFontStyleWeight.Bold : SKFontStyleWeight.Normal, SKFontStyleWidth.Normal, k.Item3 ? SKFontStyleSlant.Italic : SKFontStyleSlant.Upright);
            foreach (var fb in new[] { SKFontManager.Default.MatchCharacter(k.Item1, style, null, k.Item4), Fonts.SymbolFallback })
                if (fb != null) { using var f2 = new SKFont(fb, RefSize); var g2 = f2.GetGlyph(k.Item4); if (g2 != 0) return Build(f2, g2); }
        }
        return Build(font, g);
    });

    static Glyph Build(SKFont font, ushort g)
    {
        var adv = font.GetGlyphWidths(new[] { g }, null)[0] / RefSize;
        using var sk = font.GetGlyphPath(g);
        var path = sk == null ? VPath.Empty : FromSkia(sk).Map(p => new Vec2(p.X / RefSize, -p.Y / RefSize));
        return new Glyph(path, adv);
    }

    public static (double ascent, double descent, double lineHeight) Metrics(string family)
    {
        using var font = Font(family, false, false);
        font.GetFontMetrics(out var m);
        return (-m.Ascent / RefSize, m.Descent / RefSize, (m.Descent - m.Ascent + m.Leading) / RefSize);
    }

    public static VPath FromSkia(SKPath sk)
    {
        var b = new PathBuilder();
        using var it = sk.CreateIterator(false);
        var pts = new SKPoint[4];
        SKPathVerb verb;
        static Vec2 V(SKPoint p) => new(p.X, p.Y);
        while ((verb = it.Next(pts)) != SKPathVerb.Done)
        {
            switch (verb)
            {
                case SKPathVerb.Move: b.MoveTo(V(pts[0])); break;
                case SKPathVerb.Line: b.LineTo(V(pts[1])); break;
                case SKPathVerb.Quad: b.QuadTo(V(pts[1]), V(pts[2])); break;
                case SKPathVerb.Cubic: b.CubicTo(V(pts[1]), V(pts[2]), V(pts[3])); break;
                case SKPathVerb.Conic:
                    var quads = SKPath.ConvertConicToQuads(pts[0], pts[1], pts[2], it.ConicWeight(), 2);
                    for (int i = 1; i + 1 < quads.Length; i += 2) b.QuadTo(V(quads[i]), V(quads[i + 1]));
                    break;
                case SKPathVerb.Close: b.Close(); break;
            }
        }
        return b.Build();
    }
}

/// <summary>Text drawn with any installed font. Each visible character becomes a child object (spaces are skipped), so <c>text[0]</c> is the first letter.</summary>
public class Text : Mobject
{
    readonly int[] charToChild;
    /// <summary>The original string.</summary>
    public string Content { get; }

    /// <param name="text">What to write. Use \n for several lines.</param>
    /// <param name="fontSize">Size; 48 is the default, 24 is small print.</param>
    /// <param name="color">White if left out.</param>
    /// <param name="font">Name of an installed font, e.g. "Georgia". Left out: the scene's <c>DefaultFont</c>.</param>
    /// <param name="bold">Use the bold style.</param>
    /// <param name="italic">Use the italic style.</param>
    /// <param name="align">How several lines line up.</param>
    /// <param name="lineSpacing">Distance between lines (1 = tight).</param>
    public Text(string text, double fontSize = 48, Color? color = null, string? font = null, bool bold = false, bool italic = false,
                TextAlign align = TextAlign.Center, double lineSpacing = 1.25)
    {
        Content = text;
        font = Scene.ResolveFont(font);
        var c = color ?? Palette.White;
        FillColor = c; StrokeColor = c; StrokeWidth = 0; FillOpacity = 1;
        var em = fontSize * Glyphs.EmPerFontSize;
        var lines = text.Replace("\r", "").Split('\n');
        var (asc, desc, lh) = Glyphs.Metrics(font);
        charToChild = new int[text.Length];
        Array.Fill(charToChild, -1);
        var lineGroups = new List<(List<Mobject> items, double width)>();
        int charIndex = 0;
        for (int li = 0; li < lines.Length; li++)
        {
            double x = 0; var items = new List<Mobject>();
            double y = -li * lh * lineSpacing * em;
            var line = lines[li];
            for (int i = 0; i < line.Length;)
            {
                var rune = Rune.GetRuneAt(line, i);
                var g = Glyphs.Get(font, bold, italic, rune.Value);
                if (!g.Path.IsEmpty)
                {
                    double ox = x, oy = y;
                    var m = new Mobject { Path = g.Path.Map(p => new Vec2(ox + p.X * em, oy + p.Y * em)), FillColor = c, FillOpacity = 1, StrokeColor = c, StrokeWidth = 0 };
                    charToChild[charIndex + i] = -2 - items.Count; // fixed below once line offsets known
                    items.Add(m);
                }
                x += g.Advance * em;
                i += rune.Utf16SequenceLength;
            }
            lineGroups.Add((items, x));
            charIndex += line.Length + 1;
        }
        // horizontal alignment, then centre the whole block on the origin
        double maxW = lineGroups.Count == 0 ? 0 : lineGroups.Max(l => l.width);
        int childBase = 0; int ci = 0;
        for (int li = 0; li < lineGroups.Count; li++)
        {
            var (items, w) = lineGroups[li];
            double dx = align switch { TextAlign.Left => -maxW / 2, TextAlign.Right => maxW / 2 - w, _ => -w / 2 };
            foreach (var m in items) { var d = dx; m.Path = m.Path.Map(p => new Vec2(p.X + d, p.Y)); children.Add(m); }
            for (int k = 0; k < lines[li].Length; k++, ci++)
                if (charToChild[ci] <= -2) charToChild[ci] = childBase + (-2 - charToChild[ci]);
            ci++; // the newline
            childBase += items.Count;
        }
        // vertical: put the block's visual centre on the origin, using font metrics so baselines stay stable
        double top = asc * em, bottom = -(lines.Length - 1) * lh * lineSpacing * em - desc * em;
        var cy = (top + bottom) / 2;
        foreach (var m in children) m.Path = m.Path.Map(p => new Vec2(p.X, p.Y - cy));
    }

    /// <summary>The letters of the first occurrence of <paramref name="substring"/> as a group (spaces excluded). Empty group if not found.</summary>
    public Group Part(string substring, int occurrence = 0)
    {
        int idx = -1;
        for (int k = 0; k <= occurrence; k++) { idx = Content.IndexOf(substring, idx + 1, StringComparison.Ordinal); if (idx < 0) break; }
        return idx < 0 ? new Group() : Part(idx, substring.Length);
    }
    /// <summary>The letters for characters [start, start+length) of the string, as a group.</summary>
    public Group Part(int start, int length)
    {
        var g = new Group();
        for (int i = start; i < Math.Min(Content.Length, start + length); i++)
            if (charToChild[i] >= 0 && charToChild[i] < children.Count) g.children.Add(children[charToChild[i]]);
        return g;
    }
    /// <summary>Recolours every occurrence of <paramref name="substring"/>.</summary>
    public Text Highlight(string substring, Color color)
    {
        int idx = 0;
        while ((idx = Content.IndexOf(substring, idx, StringComparison.Ordinal)) >= 0) { Part(idx, substring.Length).SetColor(color); idx += Math.Max(1, substring.Length); }
        return this;
    }
}

/// <summary>A number displayed as text that can change over time. Set <see cref="Value"/> in an updater, or animate with <c>.Animate.SetValue(x)</c>.</summary>
public class DecimalNumber : Mobject
{
    readonly int decimals; readonly double fontSize; readonly string prefix, suffix, font;
    readonly bool showSign;
    public DecimalNumber(double value = 0, int decimals = 2, double fontSize = 48, Color? color = null, string prefix = "", string suffix = "", bool showSign = false, string? font = null)
    {
        this.decimals = decimals; this.fontSize = fontSize; this.prefix = prefix; this.suffix = suffix; this.showSign = showSign; this.font = Scene.ResolveFont(font);
        FillColor = color ?? Palette.White; StrokeColor = FillColor; FillOpacity = 1; StrokeWidth = 0;
        scalar = value;
        Anchors = new[] { Vec2.Zero }; // the centre point the number stays around
        Rebuild();
    }
    /// <summary>The displayed number.</summary>
    public double Value { get => scalar; set { scalar = value; Rebuild(); } }
    protected internal override void OnScalarChanged() => Rebuild();

    void Rebuild()
    {
        var s = scalar.ToString("F" + decimals, System.Globalization.CultureInfo.InvariantCulture);
        if (showSign && scalar >= 0) s = "+" + s;
        if (s.StartsWith('-')) s = "−" + s[1..];
        var t = new Text(prefix + s + suffix, fontSize, FillColor, font) { };
        var c = Anchors.Length > 0 ? Anchors[0] : Vec2.Zero;
        children.Clear();
        foreach (var ch in t.children) { ch.FillColor = FillColor; ch.FillOpacity = FillOpacity; ch.Opacity = Opacity; children.Add(ch); }
        // keep the number centred where it was placed
        var off = c - (t.Bounds.Min + t.Bounds.Max) / 2;
        foreach (var ch in children) ch.Path = ch.Path.Map(p => p + off);
    }
}
