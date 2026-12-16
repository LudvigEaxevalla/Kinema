// Checks for automatic brackets and for the font selector's code edits.
using Kinema.Scripting;

static class EditingTests
{
    /// <summary>Types keys into text with a | caret (two for a selection), the way the editor does. ⌫ is Backspace and ⏎ is Enter.</summary>
    static string Press(string text, string keys)
    {
        int c = text.IndexOf('|'); text = text.Remove(c, 1); int sel = 0;
        if (text.IndexOf('|') is >= 0 and var e) { sel = e - c; text = text.Remove(e, 1); }
        var auto = new HashSet<int>();
        foreach (var k in keys)
        {
            var edit = k == '⌫' ? BracketPairs.Backspace(text, c) ?? new PairEdit(c - 1, 1, "", c - 1)
                : k == '⏎' ? BracketPairs.Enter(text, c) ?? new PairEdit(c, 0, "\n", c + 1)
                : BracketPairs.Type(text, c, sel, k, auto.Contains) ?? new PairEdit(c, sel, k.ToString(), c + 1);
            int shift = edit.Insert.Length - edit.Remove;
            if (edit.Insert.Length == 0 && edit.Remove == 0) auto.Remove(c);
            auto = auto.Where(a => a < edit.Start || a >= edit.Start + edit.Remove).Select(a => a >= edit.Start ? a + shift : a).ToHashSet();
            if (edit.AutoCloserAt >= 0) auto.Add(edit.AutoCloserAt);
            text = text.Remove(edit.Start, edit.Remove).Insert(edit.Start, edit.Insert); c = edit.Caret; sel = edit.SelectLength;
        }
        return sel > 0 ? text.Insert(c + sel, "|").Insert(c, "|") : text.Insert(c, "|");
    }

    public static void Run(Action<string, bool, string> check)
    {
        (string name, string from, string keys, string want)[] cases =
        {
            ("( adds )", "Play|", "(", "Play(|)"),
            ("[ adds ]", "a|", "[", "a[|]"),
            ("{ adds }", "x => |", "{", "x => {|}"),
            ("\" adds \"", "new Text(|)", "\"", "new Text(\"|\")"),
            ("' adds '", "var c = |;", "'", "var c = '|';"),
            ("typing the closer steps over it", "|", "Play(Create(c));", "Play(Create(c));|"),
            ("a string typed in full", "|", "Text(\"hi\");", "Text(\"hi\");|"),
            ("a closer that was already there is not swallowed", "f(|)", ")", "f()|)"),
            ("Backspace removes the empty pair", "f(|)", "⌫", "f|"),
            ("Backspace in a filled pair removes one", "f(|a)", "⌫", "f|a)"),
            ("Backspace removes empty quotes", "f(\"|\")", "⌫", "f(|)"),
            ("Backspace between two strings is left alone", "(\"a\"|\"b\")", "⌫", "(\"a|\"b\")"),
            ("no ) in front of a word", "Play|Create", "(", "Play(|Create"),
            ("selection is wrapped", "Play(|circle|)", "(", "Play((|circle|))"),
            ("selection is quoted", "Text(|hello|)", "\"", "Text(\"|hello|\")"),
            ("nothing added in a comment", "// see |", "(", "// see (|"),
            ("apostrophe in a comment", "// don|", "'t", "// don't|"),
            ("nothing added in a string", "\"a |\"", "(", "\"a (|\""),
            ("apostrophe in a string", "\"don|\"", "'", "\"don'|\""),
            ("{ in an interpolated string", "$\"a |\"", "{", "$\"a {|}\""),
            ("brackets inside an interpolation", "$\"{x.Foo|}\"", "(", "$\"{x.Foo(|)}\""),
            ("an interpolated string typed in full", "|", "$\"t = {t.Get(1)} s\";", "$\"t = {t.Get(1)} s\";|"),
            ("code after a string", "f(\"a\", g|)", "(", "f(\"a\", g(|))"),
            ("code after an escaped quote", "f(\"a\\\"b\", |)", "[", "f(\"a\\\"b\", [|])"),
            ("code after a verbatim string", "f(@\"a\\\", |)", "(", "f(@\"a\\\", (|))"),
            ("Enter opens up braces", "    if (x) {|}", "⏎", "    if (x) {\n        |\n    }"),
            ("a loop typed in full", "for |", "(int i = 0;) {⏎", "for (int i = 0;) {\n    |\n}"),
            ("quote after a letter", "a|", "\"", "a\"|"),
            ("triple quotes are possible", "|", "\"\"\"", "\"\"\"|"),
        };
        foreach (var (name, from, keys, want) in cases) { var got = Press(from, keys); check("brackets: " + name, got == want, got); }

        void Same(string name, string got, string want) => check("font: " + name, got == want, got);
        string Set(string code, string? font) { int c = code.IndexOf('|'); code = code.Remove(c, 1); return FontEdits.ForText(code, c, font) is { } e ? FontEdits.Apply(code, e) : "none"; }
        Same("added to a text", Set("var t = new Text(\"Hi|\", 60);", "Georgia"), "var t = new Text(\"Hi\", 60, font: \"Georgia\");");
        Same("replaced from anywhere on the line", Set("Add(new Text(\"Hi\", font: \"Arial\", bold: true));|", "Georgia"), "Add(new Text(\"Hi\", font: \"Georgia\", bold: true));");
        Same("replaced by position", Set("new Text(\"Hi\", 48, Red, \"Arial\")|;", "Georgia"), "new Text(\"Hi\", 48, Red, \"Georgia\");");
        Same("removed", Set("new Text(\"Hi|\", font: \"Arial\");", null), "new Text(\"Hi\");");
        Same("no text at the caret", Set("var c = new Circle(|);\nnew Text(\"Hi\");", "Georgia"), "none");
        string Scene(string code, string? font) => FontEdits.ForScene(code, font) is { } e ? FontEdits.Apply(code, e) : "none";
        Same("scene font added after the opening comment", Scene("// My scene\n\nAdd(x);\n", "Georgia"), "// My scene\n\nDefaultFont(\"Georgia\");\nAdd(x);\n");
        Same("scene font replaced", Scene("DefaultFont(\"A\");\nAdd(x);", "B"), "DefaultFont(\"B\");\nAdd(x);");
        Same("scene font removed", Scene("DefaultFont(\"A\");\nAdd(x);", null), "Add(x);");
    }
}
