namespace Kinema.Scripting;

/// <summary>An edit to make instead of typing a character: replace a range, put the caret somewhere, and perhaps select some text.</summary>
/// <param name="AutoCloserAt">Where a closing character was added automatically, or -1.</param>
public sealed record PairEdit(int Start, int Remove, string Insert, int Caret, int SelectLength = 0, int AutoCloserAt = -1);

/// <summary>The rules for closing brackets and quotes automatically. Works on plain text, so it can be tested without an editor.</summary>
public static class BracketPairs
{
    public enum Place { Code, Comment, Text, Char }

    static char CloserOf(char c) => c switch { '(' => ')', '[' => ']', '{' => '}', '"' => '"', '\'' => '\'', _ => '\0' };
    static bool IsWord(char c) => char.IsLetterOrDigit(c) || c == '_';
    static bool IsBlank(char c) => c is ' ' or '\t';

    /// <summary>What typing <paramref name="ch"/> should do, or null to just type it.</summary>
    /// <param name="isAuto">Whether the closing character at an offset was put there automatically, so typing it again should step over it.</param>
    public static PairEdit? Type(string text, int start, int length, char ch, Func<int, bool> isAuto)
    {
        var closer = CloserOf(ch);
        char prev = start > 0 ? text[start - 1] : '\0', next = start + length < text.Length ? text[start + length] : '\0';

        // wrap the selection: select a word, type ( and get (word)
        if (length > 0)
        {
            if (closer == '\0') return null;
            var sel = text.Substring(start, length);
            if (ch is '"' or '\'' && sel.Contains('\n')) return null;
            return new PairEdit(start, length, ch + sel + closer, start + 1, length);
        }

        // step over a closer that was added automatically
        if (ch is ')' or ']' or '}' or '"' or '\'' && next == ch && isAuto(start)) return new PairEdit(start, 0, "", start + 1);

        if (closer == '\0') return null;
        // in front of a word you are most likely wrapping what is there by hand
        bool roomy = next is '\0' or '\n' or '\r' or ' ' or '\t' or ')' or ']' or '}' or ',' or ';' or ':' or '.';
        var place = PlaceAt(text, start, out bool interpolated);
        if (ch is '"' or '\'')
        {
            if (!roomy || place != Place.Code || IsWord(prev) || prev == ch) return null;
        }
        else if (place == Place.Text && interpolated && ch == '{')
        {
            if (!roomy && next != '"') return null; // the hole in $"…{…}"
        }
        else if (place != Place.Code || !(roomy || ch != '"' && next == '"' && InHole(text, start))) return null;
        return new PairEdit(start, 0, ch.ToString() + closer, start + 1, 0, start + 1);
    }

    static bool InHole(string text, int at) { int b = text.LastIndexOf('{', Math.Max(0, at - 1)); return b >= 0 && PlaceAt(text, b, out var inter) == Place.Text && inter; }

    /// <summary>Backspace between an empty pair removes both halves.</summary>
    public static PairEdit? Backspace(string text, int caret)
    {
        if (caret <= 0 || caret >= text.Length) return null;
        char open = text[caret - 1], c = CloserOf(open);
        if (c == '\0' || text[caret] != c) return null;
        if (open is '"' or '\'' && PlaceAt(text, caret - 1, out _) != Place.Code) return null; // the end of one string and the start of another
        return new PairEdit(caret - 1, 2, "", caret - 1);
    }

    /// <summary>Enter between brackets opens them up over three lines, with the caret indented on the middle one.</summary>
    public static PairEdit? Enter(string text, int caret, string indent = "    ")
    {
        int a = caret; while (a > 0 && IsBlank(text[a - 1])) a--;
        int b = caret; while (b < text.Length && IsBlank(text[b])) b++;
        if (a == 0 || b >= text.Length || text[a - 1] is not ('{' or '(' or '[') || text[b] != CloserOf(text[a - 1]) || PlaceAt(text, caret, out _) != Place.Code) return null;
        int line = text.LastIndexOf('\n', a - 1) + 1, e = line;
        while (IsBlank(text[e])) e++;
        var own = text[line..e];
        return new PairEdit(a, b - a, "\n" + own + indent + "\n" + own, a + 1 + own.Length + indent.Length);
    }

    /// <summary>Whether an offset is inside a comment, a string or plain code.</summary>
    public static Place PlaceAt(string s, int offset, out bool interpolated)
    {
        interpolated = false;
        // holes in interpolated strings are code again, and can contain strings themselves
        var holes = new Stack<(int depth, bool verbatim)>(); int depth = 0, i = 0;
        while (i < offset)
        {
            char c = s[i], n = i + 1 < s.Length ? s[i + 1] : '\0';
            if (c == '/' && n == '/') { int e = s.IndexOf('\n', i); if (e < 0 || e >= offset) return Place.Comment; i = e; continue; }
            if (c == '/' && n == '*') { int e = s.IndexOf("*/", i + 2, StringComparison.Ordinal); if (e < 0 || e + 2 > offset) return Place.Comment; i = e + 2; continue; }
            if (c == '\'')
            {
                int e = i + 1; while (e < s.Length && s[e] != '\'' && s[e] != '\n') e += s[e] == '\\' ? 2 : 1;
                if (e >= offset) return Place.Char;
                i = e + 1; continue;
            }
            if (c == '"')
            {
                char p1 = i > 0 ? s[i - 1] : '\0', p2 = i > 1 ? s[i - 2] : '\0';
                bool dollar = p1 == '$' || p1 == '@' && p2 == '$', at = p1 == '@' || p1 == '$' && p2 == '@';
                if (string.CompareOrdinal(s, i, "\"\"\"", 0, 3) == 0)
                {
                    int q = 0; while (i + q < s.Length && s[i + q] == '"') q++;
                    int e = s.IndexOf(new string('"', q), i + q, StringComparison.Ordinal);
                    if (e < 0 || e + q > offset) return Place.Text;
                    i = e + q; continue;
                }
                i++;
                if (Skip(dollar, at) is not { } stop) { interpolated = dollar; return Place.Text; }
                if (stop == '{') { holes.Push((depth, at)); depth = 0; }
                continue;
            }
            if (holes.Count > 0)
            {
                if (c is '(' or '[' or '{') depth++;
                else if (c is ')' or ']') depth--;
                else if (c == '}' && depth > 0) depth--;
                else if (c == '}')
                {
                    var (d, at) = holes.Pop(); i++;
                    if (Skip(true, at) is not { } stop) { interpolated = true; return Place.Text; }
                    if (stop == '{') { holes.Push((d, at)); depth = 0; } else depth = d;
                    continue;
                }
            }
            i++;
        }
        return Place.Code;

        // reads on from inside a string up to the closing quote, the { of a hole or the end of the line; null if the offset comes first
        char? Skip(bool dollar, bool verbatim)
        {
            while (i < offset)
            {
                char c = s[i], n = i + 1 < s.Length ? s[i + 1] : '\0';
                if (!verbatim && c == '\\') { i += 2; continue; }
                if (c == '"' && verbatim && n == '"') { i += 2; continue; }
                if (dollar && c == '{' && n == '{') { i += 2; continue; }
                i++;
                if (c == '"' || c == '\n' && !verbatim || dollar && c == '{') return c;
            }
            return null;
        }
    }
}
