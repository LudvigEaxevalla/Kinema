using System.Globalization;
using System.Text;

namespace Kinema.Visual;

/// <summary>Turns everyday maths such as <c>2x^2 + sin(x)</c> into C#. Anything it doesn't understand is passed through as C# code.</summary>
public static class Formula
{
    static readonly Dictionary<string, string> Functions = new(StringComparer.OrdinalIgnoreCase)
    {
        ["sin"] = "Math.Sin", ["cos"] = "Math.Cos", ["tan"] = "Math.Tan", ["asin"] = "Math.Asin", ["acos"] = "Math.Acos", ["atan"] = "Math.Atan",
        ["sinh"] = "Math.Sinh", ["cosh"] = "Math.Cosh", ["tanh"] = "Math.Tanh", ["sqrt"] = "Math.Sqrt", ["abs"] = "Math.Abs", ["exp"] = "Math.Exp",
        ["ln"] = "Math.Log", ["log"] = "Math.Log10", ["floor"] = "Math.Floor", ["ceil"] = "Math.Ceiling", ["round"] = "Math.Round", ["sign"] = "Math.Sign",
        ["min"] = "Math.Min", ["max"] = "Math.Max", ["pow"] = "Math.Pow",
    };
    static readonly Dictionary<string, string> Constants = new() { ["pi"] = "PI", ["π"] = "PI", ["tau"] = "TAU", ["e"] = "Math.E" };

    /// <summary>C# for a formula. Names in <paramref name="variables"/> are allowed to touch a number or each other: 2x, xy.</summary>
    public static string ToCSharp(string text, params string[] variables)
    {
        text = text.Trim();
        if (text.Length == 0) return "0";
        try { var p = new Parser(text, variables); var e = p.Sum(); p.End(); return e.Code; }
        catch (FormatException) { return text; }
    }

    /// <summary>A plain number as C# (also accepts a decimal comma), or null.</summary>
    public static string? Literal(string text)
    {
        text = text.Trim().Replace('−', '-');
        if (text.Count(c => c == ',') == 1 && !text.Contains('.') && !text.Contains(' ')) text = text.Replace(',', '.');
        return double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) && double.IsFinite(v) ? v.ToString("0.##########", CultureInfo.InvariantCulture) : null;
    }

    readonly record struct Expr(string Code, int Level, bool IsInt = false); // level: 0 sum, 1 product, 2 unary, 3 atom

    sealed class Parser(string s, string[] variables)
    {
        int i;
        char Peek { get { while (i < s.Length && char.IsWhiteSpace(s[i])) i++; return i < s.Length ? s[i] : '\0'; } }
        bool Eat(char c) { if (Peek != c) return false; i++; return true; }
        public void End() { if (Peek != '\0') throw new FormatException(); }
        static string At(Expr e, int level) => e.Level >= level ? e.Code : "(" + e.Code + ")";

        public Expr Sum()
        {
            var a = Product();
            while (Peek is '+' or '-' or '−')
            {
                var op = s[i++] == '+' ? '+' : '-'; var b = Product();
                a = new(At(a, 0) + " " + op + " " + At(b, 1), 0);
            }
            return a;
        }

        Expr Product()
        {
            var a = Unary();
            while (true)
            {
                var c = Peek;
                if (c is '*' or '·' or '×' or '/' or '%' or '÷')
                {
                    i++; var b = Unary();
                    if (c is '/' or '÷')
                    {
                        // 1/2 must not become whole-number division
                        a = new((a.IsInt ? a.Code + ".0" : At(a, 1)) + " / " + At(b, 2), 1);
                    }
                    else a = new(At(a, 1) + (c == '%' ? " % " : " * ") + At(b, 2), 1);
                }
                else if (char.IsLetter(c) || c == '(' || char.IsDigit(c)) { var b = Power(); a = new(At(a, 1) + " * " + At(b, 2), 1); } // 2x, 3(x+1)
                else return a;
            }
        }

        Expr Unary()
        {
            if (Peek is '-' or '−') { i++; var e = Unary(); return new("-" + At(e, 2), 2, e.IsInt); }
            if (Eat('+')) return Unary();
            return Power();
        }

        Expr Power()
        {
            var a = Atom();
            if (Eat('^')) { var b = Unary(); return new($"Math.Pow({a.Code}, {b.Code})", 3); }
            if (Peek == '²') { i++; return new($"Math.Pow({a.Code}, 2)", 3); }
            if (Peek == '³') { i++; return new($"Math.Pow({a.Code}, 3)", 3); }
            return a;
        }

        Expr Atom()
        {
            var c = Peek;
            if (Eat('(')) { var e = Sum(); if (!Eat(')')) throw new FormatException(); return e.Level == 3 ? e : new("(" + e.Code + ")", 3); }
            if (char.IsDigit(c) || c == '.')
            {
                int a = i; while (i < s.Length && (char.IsDigit(s[i]) || s[i] == '.')) i++;
                var t = s[a..i];
                if (!double.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out _)) throw new FormatException();
                if (t.StartsWith('.')) t = "0" + t;
                return new(t.TrimEnd('.'), 3, !t.Contains('.'));
            }
            if (char.IsLetter(c) || c == '_')
            {
                int a = i; while (i < s.Length && (char.IsLetterOrDigit(s[i]) || s[i] is '_' or '.')) i++;
                var name = s[a..i];
                if (Peek == '(' && !variables.Contains(name))
                {
                    i++;
                    var args = new List<string>();
                    if (!Eat(')')) { do args.Add(Sum().Code); while (Eat(',')); if (!Eat(')')) throw new FormatException(); }
                    return new(Functions.GetValueOrDefault(name, name) + "(" + string.Join(", ", args) + ")", 3);
                }
                if (variables.Contains(name)) return new(name, 3);
                if (Constants.TryGetValue(name, out var k)) return new(k, 3);
                // xy → x * y
                if (name.Length > 1 && name.All(ch => variables.Contains(ch.ToString()))) return new(string.Join(" * ", name.AsEnumerable()), 1);
                return new(name, 3);
            }
            throw new FormatException();
        }
    }

    /// <summary>A C# string literal.</summary>
    public static string Quote(string s)
    {
        var sb = new StringBuilder("\"");
        foreach (var c in s.Replace("\r", "")) sb.Append(c switch { '"' => "\\\"", '\\' => "\\\\", '\n' => "\\n", '\t' => "\\t", _ => c.ToString() });
        return sb.Append('"').ToString();
    }
}
