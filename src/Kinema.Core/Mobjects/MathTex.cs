using System.Text;

namespace Kinema;

/// <summary>Mathematical notation from a LaTeX-like string, laid out by Kinema itself (no LaTeX install needed).
/// Supports ^ and _, \frac{a}{b}, \sqrt{x}, \text{...}, Greek letters and common symbols. Example: <c>new MathTex(@"e^{i\pi} + 1 = 0")</c>.</summary>
public class MathTex : Mobject
{
    /// <summary>The source string.</summary>
    public string Source { get; }
    public MathTex(string tex, double fontSize = 48, Color? color = null)
    {
        Source = tex;
        var c = color ?? Palette.White;
        FillColor = c; StrokeColor = c; StrokeWidth = 0; FillOpacity = 1;
        var em = fontSize * Glyphs.EmPerFontSize;
        var box = new TexLayout(tex).Layout();
        var cy = (box.Ascent - box.Descent) / 2; var cx = box.Width / 2;
        foreach (var piece in box.Pieces)
            children.Add(new Mobject { Path = piece.Map(p => new Vec2((p.X - cx) * em, (p.Y - cy) * em)), FillColor = c, FillOpacity = 1, StrokeColor = c, StrokeWidth = 0 });
    }
}

/// <summary>Alias for <see cref="MathTex"/>.</summary>
public class Tex : MathTex { public Tex(string tex, double fontSize = 48, Color? color = null) : base(tex, fontSize, color) { } }

internal sealed class TexBox
{
    public List<VPath> Pieces = new();
    public double Width, Ascent, Descent;
    /// <summary>Big operator whose scripts go above/below (∑, ∏).</summary>
    public bool Limits;
    /// <summary>Horizontal adjustment for a subscript (∫ leans right, so its lower limit moves left).</summary>
    public double SubKern;
    public TexBox Shifted(double dx, double dy, double scale = 1)
    {
        var b = new TexBox { Width = Width * scale, Ascent = Ascent * scale + dy, Descent = Descent * scale - dy };
        foreach (var p in Pieces) b.Pieces.Add(p.Map(q => new Vec2(q.X * scale + dx, q.Y * scale + dy)));
        return b;
    }
}

internal sealed class TexLayout
{
    const string MathFont = "Cambria Math";
    const string TextFont = "Cambria";
    readonly string s; int i;
    public TexLayout(string src) { s = src; }

    static readonly Dictionary<string, string> Symbols = new()
    {
        ["alpha"] = "𝛼", ["beta"] = "𝛽", ["gamma"] = "𝛾", ["delta"] = "𝛿", ["epsilon"] = "𝜖", ["varepsilon"] = "𝜀", ["zeta"] = "𝜁", ["eta"] = "𝜂",
        ["theta"] = "𝜃", ["vartheta"] = "𝜗", ["iota"] = "𝜄", ["kappa"] = "𝜅", ["lambda"] = "𝜆", ["mu"] = "𝜇", ["nu"] = "𝜈", ["xi"] = "𝜉", ["pi"] = "𝜋",
        ["rho"] = "𝜌", ["sigma"] = "𝜎", ["tau"] = "𝜏", ["upsilon"] = "𝜐", ["phi"] = "𝜙", ["varphi"] = "𝜑", ["chi"] = "𝜒", ["psi"] = "𝜓", ["omega"] = "𝜔",
        ["Gamma"] = "Γ", ["Delta"] = "Δ", ["Theta"] = "Θ", ["Lambda"] = "Λ", ["Xi"] = "Ξ", ["Pi"] = "Π", ["Sigma"] = "Σ", ["Upsilon"] = "Υ", ["Phi"] = "Φ", ["Psi"] = "Ψ", ["Omega"] = "Ω",
        ["infty"] = "∞", ["partial"] = "∂", ["nabla"] = "∇", ["forall"] = "∀", ["exists"] = "∃", ["emptyset"] = "∅", ["hbar"] = "ℏ", ["ell"] = "ℓ",
        ["degree"] = "°", ["circ"] = "∘", ["prime"] = "′", ["ldots"] = "…", ["cdots"] = "⋯", ["dots"] = "…", ["angle"] = "∠", ["triangle"] = "△",
        ["{"] = "{", ["}"] = "}", ["|"] = "‖", ["langle"] = "⟨", ["rangle"] = "⟩", ["lfloor"] = "⌊", ["rfloor"] = "⌋", ["lceil"] = "⌈", ["rceil"] = "⌉",
        ["#"] = "#", ["%"] = "%", ["$"] = "$", ["&"] = "&", ["_"] = "_",
    };
    static readonly Dictionary<string, string> Relations = new()
    {
        ["cdot"] = "⋅", ["times"] = "×", ["div"] = "÷", ["pm"] = "±", ["mp"] = "∓", ["le"] = "≤", ["leq"] = "≤", ["ge"] = "≥", ["geq"] = "≥",
        ["ne"] = "≠", ["neq"] = "≠", ["approx"] = "≈", ["equiv"] = "≡", ["sim"] = "∼", ["propto"] = "∝", ["to"] = "→", ["rightarrow"] = "→",
        ["leftarrow"] = "←", ["Rightarrow"] = "⇒", ["Leftarrow"] = "⇐", ["iff"] = "⇔", ["Leftrightarrow"] = "⇔", ["mapsto"] = "↦", ["implies"] = "⟹",
        ["in"] = "∈", ["notin"] = "∉", ["subset"] = "⊂", ["subseteq"] = "⊆", ["supset"] = "⊃", ["cup"] = "∪", ["cap"] = "∩", ["setminus"] = "∖",
        ["land"] = "∧", ["wedge"] = "∧", ["lor"] = "∨", ["vee"] = "∨", ["neg"] = "¬", ["ll"] = "≪", ["gg"] = "≫", ["perp"] = "⊥", ["parallel"] = "∥", ["oplus"] = "⊕", ["otimes"] = "⊗",
    };
    static readonly Dictionary<string, string> BigOps = new() { ["sum"] = "∑", ["prod"] = "∏", ["int"] = "∫", ["iint"] = "∬", ["iiint"] = "∭", ["oint"] = "∮", ["bigcup"] = "⋃", ["bigcap"] = "⋂" };
    static readonly HashSet<string> Functions = new() { "sin", "cos", "tan", "cot", "sec", "csc", "arcsin", "arccos", "arctan", "sinh", "cosh", "tanh", "log", "ln", "exp", "lim", "max", "min", "sup", "inf", "det", "deg", "gcd", "mod", "arg", "dim", "ker" };
    const string RelationChars = "=<>+−*/≤≥≠≈→";

    public TexBox Layout() { i = 0; var b = Row(1, '\0'); return b; }

    TexBox Row(double scale, char until)
    {
        var items = new List<(TexBox box, bool rel)>();
        while (i < s.Length)
        {
            var ch = s[i];
            if (ch == until) { i++; break; }
            if (ch == '}' ) { i++; break; }
            var (atom, rel) = Atom(scale);
            if (atom == null) continue;
            // scripts
            while (i < s.Length && (s[i] == '^' || s[i] == '_'))
            {
                TexBox? sup = null, sub = null;
                for (int k = 0; k < 2 && i < s.Length && (s[i] == '^' || s[i] == '_'); k++)
                {
                    var which = s[i]; i++;
                    var arg = Argument(scale * 0.7);
                    if (which == '^') sup = arg; else sub = arg;
                }
                atom = Scripts(atom, sup, sub, scale);
            }
            items.Add((atom, rel));
        }
        // join horizontally; relations/operators get space around them unless they are unary (e.g. a leading minus)
        var row = new TexBox();
        double x = 0, gap = (scale < 0.75 ? 0.12 : 0.25) * scale;
        for (int k = 0; k < items.Count; k++)
        {
            var (b, rel) = items[k];
            bool binary = rel && k > 0 && !items[k - 1].rel && k < items.Count - 1;
            if (binary) x += gap;
            var placed = b.Shifted(x, 0);
            row.Pieces.AddRange(placed.Pieces);
            row.Ascent = Math.Max(row.Ascent, b.Ascent); row.Descent = Math.Max(row.Descent, b.Descent);
            x += b.Width + (binary ? gap : 0);
        }
        row.Width = x;
        if (items.Count == 0) { row.Ascent = 0.6 * scale; row.Descent = 0; }
        return row;
    }

    TexBox Argument(double scale)
    {
        SkipSpaces();
        if (i < s.Length && s[i] == '{') { i++; return Row(scale, '}'); }
        var (a, _) = Atom(scale);
        return a ?? new TexBox();
    }

    void SkipSpaces() { while (i < s.Length && s[i] == ' ') i++; }

    (TexBox?, bool) Atom(double scale)
    {
        var ch = s[i];
        if (ch == ' ') { i++; return (null, false); }
        if (ch == '{') { i++; return (Row(scale, '}'), false); }
        if (ch == '\\')
        {
            i++;
            int st = i;
            if (i < s.Length && !char.IsLetter(s[i])) i++;
            else while (i < s.Length && char.IsLetter(s[i])) i++;
            var cmd = s[st..i];
            switch (cmd)
            {
                case "frac": case "dfrac": case "tfrac": return (Frac(scale), false);
                case "sqrt": return (Sqrt(scale), false);
                case "text": case "mathrm": case "textrm": case "operatorname": return (TextArg(scale, TextFont), false);
                case "mathbf": case "textbf": return (TextArg(scale, TextFont, bold: true), false);
                case ",": return (Space(0.17 * scale), false);
                case ";": case ":": return (Space(0.28 * scale), false);
                case "!": return (Space(-0.17 * scale), false);
                case "quad": return (Space(1 * scale), false);
                case "qquad": return (Space(2 * scale), false);
                case " ": return (Space(0.3 * scale), false);
                case "left": case "right": case "big": case "Big": case "displaystyle":
                    SkipSpaces(); if (i < s.Length && s[i] == '.') { i++; return (null, false); } return (null, false);
                case "overline": case "bar": return (Overline(scale), false);
                case "vec": return (Accent(scale, "→"), false);
                case "hat": return (Accent(scale, "^"), false);
                case "dot": return (Accent(scale, "˙"), false);
            }
            if (Symbols.TryGetValue(cmd, out var sym)) return (Glyph(sym, scale, MathFont), false);
            if (Relations.TryGetValue(cmd, out var r)) return (Glyph(r, scale, MathFont), true);
            if (BigOps.TryGetValue(cmd, out var op)) return (BigOp(op, scale), false);
            if (Functions.Contains(cmd)) { var b = Glyph(cmd, scale, TextFont); b.Width += 0.12 * scale; return (b, false); }
            return (Glyph("\\" + cmd, scale, TextFont), false); // unknown: show literally
        }
        i++;
        if (char.IsLetter(ch) && ch < 128) return (Glyph(Italic(ch), scale, MathFont), false);
        if (ch == '-') return (Glyph("−", scale, MathFont), true);
        if (ch == '*') return (Glyph("∗", scale, MathFont), true);
        if ("=<>+".Contains(ch)) return (Glyph(ch.ToString(), scale, MathFont), true);
        if (ch == ',') { var b = Glyph(",", scale, MathFont); b.Width += 0.15 * scale; return (b, false); }
        if (ch == '\'') return (Glyph("′", scale, MathFont), false);
        return (Glyph(ch.ToString(), scale, MathFont), false);
    }

    static string Italic(char c)
    {
        if (c == 'h') return "ℎ";
        int cp = c >= 'a' ? 0x1D44E + (c - 'a') : 0x1D434 + (c - 'A');
        return char.ConvertFromUtf32(cp);
    }

    static TexBox Space(double w) => new() { Width = w };

    static TexBox Glyph(string text, double scale, string font, bool bold = false)
    {
        var box = new TexBox(); double x = 0;
        double asc = 0, desc = 0;
        for (int k = 0; k < text.Length;)
        {
            var rune = Rune.GetRuneAt(text, k);
            var g = Glyphs.Get(font, bold, false, rune.Value);
            if (!g.Path.IsEmpty)
            {
                var ox = x;
                box.Pieces.Add(g.Path.Map(p => new Vec2(ox + p.X * scale, p.Y * scale)));
                var bb = g.Path.Bounds()!.Value;
                asc = Math.Max(asc, bb.Max.Y * scale); desc = Math.Max(desc, -bb.Min.Y * scale);
            }
            x += g.Advance * scale;
            k += rune.Utf16SequenceLength;
        }
        box.Width = x; box.Ascent = Math.Max(asc, 0.45 * scale); box.Descent = desc;
        return box;
    }

    TexBox TextArg(double scale, string font, bool bold = false)
    {
        SkipSpaces();
        if (i >= s.Length || s[i] != '{') return new TexBox();
        int depth = 0, st = i + 1;
        for (; i < s.Length; i++) { if (s[i] == '{') depth++; else if (s[i] == '}' && --depth == 0) break; }
        var txt = s[st..Math.Min(i, s.Length)]; i++;
        return Glyph(txt, scale, font, bold);
    }

    static TexBox Rule(double x0, double x1, double y, double thickness)
    {
        var b = new TexBox { Width = x1 - x0, Ascent = y + thickness / 2, Descent = -(y - thickness / 2) };
        b.Pieces.Add(PathBuilder.Polyline(new Vec2[] { new(x0, y + thickness / 2), new(x1, y + thickness / 2), new(x1, y - thickness / 2), new(x0, y - thickness / 2) }, true));
        return b;
    }

    TexBox Frac(double scale)
    {
        var inner = scale < 1 ? scale * 0.8 : scale * 0.9;
        var num = Argument(inner); var den = Argument(inner);
        double pad = 0.12 * scale, w = Math.Max(num.Width, den.Width) + 2 * pad, axis = 0.25 * scale, gap = 0.12 * scale, th = 0.045 * scale;
        var box = new TexBox { Width = w + 0.1 * scale };
        var n = num.Shifted(0.05 * scale + (w - num.Width) / 2, axis + th / 2 + gap + num.Descent);
        var d = den.Shifted(0.05 * scale + (w - den.Width) / 2, axis - th / 2 - gap - den.Ascent);
        box.Pieces.AddRange(n.Pieces); box.Pieces.AddRange(d.Pieces);
        box.Pieces.AddRange(Rule(0.05 * scale, 0.05 * scale + w, axis, th).Pieces);
        box.Ascent = n.Ascent; box.Descent = d.Descent;
        return box;
    }

    TexBox Sqrt(double scale)
    {
        TexBox? index = null;
        SkipSpaces();
        if (i < s.Length && s[i] == '[') { i++; index = Row(scale * 0.55, ']'); }
        var body = Argument(scale);
        double h = body.Ascent + body.Descent + 0.2 * scale, th = 0.045 * scale;
        var rad = Glyph("√", 1, MathFont);
        double radH = rad.Ascent + rad.Descent, sy = h / Math.Max(radH, 1e-6), sx = scale * Math.Min(1.0, 0.8 + 0.2 * sy / scale);
        var box = new TexBox();
        double bottom = -body.Descent - 0.1 * scale;
        foreach (var p in rad.Pieces) box.Pieces.Add(p.Map(q => new Vec2(q.X * sx, bottom + (q.Y + rad.Descent) * sy)));
        double rw = rad.Width * sx, top = bottom + h;
        var b = body.Shifted(rw + 0.05 * scale, 0);
        box.Pieces.AddRange(b.Pieces);
        box.Pieces.AddRange(Rule(rw - 0.02 * scale, rw + body.Width + 0.12 * scale, top - th / 2, th).Pieces);
        box.Width = rw + body.Width + 0.15 * scale; box.Ascent = top; box.Descent = -bottom;
        if (index != null)
        {
            var ib = index.Shifted(0.05 * scale, bottom + h * 0.55);
            box.Pieces.AddRange(ib.Pieces);
        }
        return box;
    }

    TexBox Overline(double scale)
    {
        var body = Argument(scale); double th = 0.04 * scale, y = body.Ascent + 0.1 * scale;
        var box = body.Shifted(0, 0);
        box.Pieces.AddRange(Rule(0, body.Width, y, th).Pieces);
        box.Ascent = y + th;
        return box;
    }

    TexBox Accent(double scale, string mark)
    {
        var body = Argument(scale);
        var acc = Glyph(mark, scale * 0.7, MathFont);
        var box = body.Shifted(0, 0);
        var a = acc.Shifted((body.Width - acc.Width) / 2 + 0.05 * scale, body.Ascent - 0.25 * scale);
        box.Pieces.AddRange(a.Pieces);
        box.Ascent = Math.Max(box.Ascent, a.Ascent);
        return box;
    }

    TexBox BigOp(string op, double scale)
    {
        var g = Glyph(op, scale * 1.5, MathFont);
        // centre vertically on the maths axis
        var mid = (g.Ascent - g.Descent) / 2; var shift = 0.25 * scale - mid;
        var b = g.Shifted(0, shift); b.Width += 0.1 * scale;
        b.Limits = op is "∑" or "∏" or "⋃" or "⋂";
        if (!b.Limits) b.SubKern = -0.3 * scale;
        return b;
    }

    static TexBox Scripts(TexBox nucleus, TexBox? sup, TexBox? sub, double scale)
    {
        if (nucleus.Limits) return Limits(nucleus, sup, sub, scale);
        var box = nucleus.Shifted(0, 0);
        double x = nucleus.Width + 0.03 * scale, w = 0;
        if (sup != null)
        {
            var up = Math.Max(0.38 * scale, nucleus.Ascent - 0.25 * scale) ;
            up = Math.Max(up, sup.Descent + 0.2 * scale);
            var b = sup.Shifted(x, up); box.Pieces.AddRange(b.Pieces); box.Ascent = Math.Max(box.Ascent, b.Ascent); w = Math.Max(w, sup.Width);
        }
        if (sub != null)
        {
            var down = Math.Max(0.2 * scale, nucleus.Descent + 0.05 * scale);
            down = Math.Max(down, sub.Ascent - 0.3 * scale);
            if (sup != null) down = Math.Max(down, 0.3 * scale);
            var b = sub.Shifted(x + nucleus.SubKern, -down); box.Pieces.AddRange(b.Pieces); box.Descent = Math.Max(box.Descent, b.Descent); w = Math.Max(w, sub.Width);
        }
        box.Width = x + w + 0.02 * scale;
        return box;
    }

    static TexBox Limits(TexBox op, TexBox? sup, TexBox? sub, double scale)
    {
        double w = Math.Max(op.Width, Math.Max(sup?.Width ?? 0, sub?.Width ?? 0));
        var box = op.Shifted((w - op.Width) / 2, 0);
        double gap = 0.1 * scale;
        if (sup != null) { var b = sup.Shifted((w - sup.Width) / 2, op.Ascent + gap + sup.Descent); box.Pieces.AddRange(b.Pieces); box.Ascent = b.Ascent; }
        if (sub != null) { var b = sub.Shifted((w - sub.Width) / 2, -op.Descent - gap - sub.Ascent); box.Pieces.AddRange(b.Pieces); box.Descent = b.Descent; }
        box.Width = w + 0.08 * scale;
        return box;
    }
}
