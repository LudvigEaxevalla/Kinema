using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Kinema.Scripting;

/// <summary>Finds and changes fonts in a script, for the font selector.</summary>
public static class FontEdits
{
    public sealed record Edit(int Start, int Length, string Text);

    // constructors that take a font, and where in the argument list it goes
    static readonly Dictionary<string, int> FontPosition = new() { ["Text"] = 3, ["DecimalNumber"] = 7 };

    static CompilationUnitSyntax Parse(string code) => CSharpSyntaxTree.ParseText(code, ScriptCompiler.ParseOptions).GetCompilationUnitRoot();

    /// <summary>The Text (or number) whose code the caret is in, or that is on the caret's line.</summary>
    static ObjectCreationExpressionSyntax? TextAt(string code, int caret)
    {
        var all = Parse(code).DescendantNodes().OfType<ObjectCreationExpressionSyntax>().Where(o => FontPosition.ContainsKey(o.Type.ToString())).ToList();
        caret = Math.Clamp(caret, 0, code.Length);
        int from = caret == 0 ? 0 : code.LastIndexOf('\n', caret - 1) + 1, to = code.IndexOf('\n', caret);
        if (to < 0) to = code.Length;
        return all.Where(o => o.Span.Start <= caret && o.Span.End >= caret).OrderBy(o => o.Span.Length).FirstOrDefault()
            ?? all.Where(o => o.SpanStart < to && o.Span.End > from).OrderBy(o => Math.Abs(o.SpanStart - caret)).FirstOrDefault();
    }

    static ArgumentSyntax? FontArgument(ObjectCreationExpressionSyntax o)
    {
        if (o.ArgumentList is not { Arguments: var args }) return null;
        var named = args.FirstOrDefault(a => a.NameColon?.Name.Identifier.ValueText == "font");
        if (named != null) return named;
        int at = FontPosition[o.Type.ToString()];
        return args.Count > at && args.Take(at + 1).All(a => a.NameColon == null) ? args[at] : null;
    }

    static InvocationExpressionSyntax? SceneFont(CompilationUnitSyntax root) => root.DescendantNodes().OfType<InvocationExpressionSyntax>().FirstOrDefault(i => i.Expression.ToString() == "DefaultFont");
    static string? Literal(ExpressionSyntax? e) => (e as LiteralExpressionSyntax)?.Token.Value as string;
    static string Quote(string s) => SymbolDisplay.FormatLiteral(s, true);

    /// <summary>The words of the text at the caret, to show what will change, or null if there is none.</summary>
    public static string? TextNear(string code, int caret) => TextAt(code, caret) is { } o ? Literal(o.ArgumentList?.Arguments.FirstOrDefault()?.Expression) ?? o.Type.ToString() : null;
    public static string? FontOfText(string code, int caret) => TextAt(code, caret) is { } o ? Literal(FontArgument(o)?.Expression) : null;
    public static string? FontOfScene(string code) => Literal(SceneFont(Parse(code))?.ArgumentList.Arguments.FirstOrDefault()?.Expression);

    /// <summary>Sets the font of the text at the caret. Null removes it, so the scene's font is used.</summary>
    public static Edit? ForText(string code, int caret, string? font)
    {
        if (TextAt(code, caret) is not { ArgumentList: { } list } o) return null;
        var arg = FontArgument(o);
        if (font == null)
        {
            if (arg == null) return null;
            if (arg.NameColon == null) return new Edit(arg.SpanStart, arg.Span.Length, "null");
            int i = list.Arguments.IndexOf(arg);
            int from = i > 0 ? list.Arguments[i - 1].Span.End : arg.SpanStart, to = i > 0 || list.Arguments.Count == 1 ? arg.Span.End : list.Arguments[i + 1].SpanStart;
            return new Edit(from, to - from, "");
        }
        if (arg != null) return new Edit(arg.Expression.SpanStart, arg.Expression.Span.Length, Quote(font));
        int end = list.Arguments.Count > 0 ? list.Arguments[^1].Span.End : list.OpenParenToken.Span.End;
        return new Edit(end, 0, (list.Arguments.Count > 0 ? ", " : "") + "font: " + Quote(font));
    }

    /// <summary>Sets the font for the whole scene by changing, adding or removing a DefaultFont line.</summary>
    public static Edit? ForScene(string code, string? font)
    {
        var root = Parse(code);
        if (SceneFont(root) is { } call)
        {
            if (font != null) return new Edit(call.ArgumentList.SpanStart, call.ArgumentList.Span.Length, "(" + Quote(font) + ")");
            if (call.FirstAncestorOrSelf<StatementSyntax>() is not { } line) return null;
            int end = line.Span.End;
            if (end < code.Length && code[end] == '\r') end++;
            if (end < code.Length && code[end] == '\n') end++;
            return new Edit(line.SpanStart, end - line.SpanStart, "");
        }
        if (font == null) return null;
        int at = root.Members.OfType<GlobalStatementSyntax>().FirstOrDefault()?.SpanStart ?? code.Length;
        return new Edit(at, 0, (at == code.Length && at > 0 && code[^1] != '\n' ? "\n" : "") + $"DefaultFont({Quote(font)});\n");
    }

    public static string Apply(string code, Edit e) => code[..e.Start] + e.Text + code[(e.Start + e.Length)..];
}
