using System.Text.RegularExpressions;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.LogicalTree;
using Avalonia.Media;
using Avalonia.Threading;
using AvaloniaEdit;
using AvaloniaEdit.CodeCompletion;
using AvaloniaEdit.Document;
using AvaloniaEdit.Editing;
using AvaloniaEdit.Rendering;
using Kinema.Scripting;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Classification;

namespace Kinema.Studio.Editor;

/// <summary>Connects the code editor to Roslyn: completion list, parameter hints, hover info, semantic colours and automatic brackets.</summary>
public sealed class CodeIntel
{
    readonly TextEditor editor;
    readonly ScriptWorkspace ws = new();
    readonly DiagnosticRenderer diagnostics;
    readonly SemanticColorizer colorizer = new();
    readonly List<TextAnchor> autoClosers = new();
    CompletionWindow? completion;
    bool completingFonts;
    readonly Popup sigPopup, hoverPopup;
    readonly TextBlock sigText, hoverText;
    int completionRequest, hoverRequest;
    readonly DispatcherTimer semanticTimer, sigTimer;
    public bool Ready { get; private set; }
    public bool IsCompletionOpen => completion != null;

    public CodeIntel(TextEditor editor, DiagnosticRenderer diagnostics)
    {
        this.editor = editor; this.diagnostics = diagnostics;
        (sigPopup, sigText) = MakePopup(PlacementMode.TopEdgeAlignedLeft, 640);
        (hoverPopup, hoverText) = MakePopup(PlacementMode.BottomEdgeAlignedLeft, 560);
        semanticTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        semanticTimer.Tick += async (_, _) => { semanticTimer.Stop(); await RefreshSemanticAsync(); };
        sigTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(120) };
        sigTimer.Tick += async (_, _) => { sigTimer.Stop(); await ShowSignatureAsync(false); };

        editor.TextArea.TextView.LineTransformers.Add(colorizer);
        editor.TextArea.TextEntering += OnTextEntering;
        editor.TextArea.TextEntered += (_, e) => { if (e.Text is { Length: 1 } t) AfterTyped(t[0]); };
        editor.TextArea.AddHandler(InputElement.KeyDownEvent, OnKeyDown, RoutingStrategies.Tunnel);
        editor.PointerHover += OnHover;
        editor.PointerHoverStopped += (_, _) => CloseHover();
        editor.TextArea.TextView.ScrollOffsetChanged += (_, _) => { CloseHover(); sigPopup.IsOpen = false; };
        editor.Document.Changed += (_, e) => { colorizer.Shift(e); semanticTimer.Stop(); semanticTimer.Start(); CloseHover(); };
        editor.TextArea.Caret.PositionChanged += (_, _) => { if (sigPopup.IsOpen) { sigTimer.Stop(); sigTimer.Start(); } };
        editor.TextArea.LostFocus += (_, _) => sigPopup.IsOpen = false;

        _ = Task.Run(async () =>
        {
            try { await ws.WarmUpAsync(); } catch (Exception ex) { App.Log(ex); }
            Dispatcher.UIThread.Post(() => { Ready = true; semanticTimer.Start(); });
        });
    }

    (Popup, TextBlock) MakePopup(PlacementMode placement, double width)
    {
        var text = new TextBlock { TextWrapping = TextWrapping.Wrap, MaxWidth = width, FontSize = 12.5, Foreground = Look.Text };
        var popup = new Popup { PlacementTarget = editor.TextArea.TextView, Placement = placement, Child = Look.PopupFrame(text), IsLightDismissEnabled = false, Focusable = false };
        ((ISetLogicalParent)popup).SetParent(editor); // picks up the app's styles
        return (popup, text);
    }

    // ---------------- semantic colours ----------------

    async Task RefreshSemanticAsync()
    {
        var text = editor.Text; var version = editor.Document.Version;
        try
        {
            var spans = await Task.Run(async () =>
            {
                var doc = ws.Update(text);
                var cs = await Classifier.GetClassifiedSpansAsync(doc, new Microsoft.CodeAnalysis.Text.TextSpan(0, text.Length));
                return cs.Select(c => (c.TextSpan.Start, c.TextSpan.End, c.ClassificationType)).ToList();
            });
            if (editor.Document.Version.Equals(version))
            {
                colorizer.SetSpans(spans);
                editor.TextArea.TextView.Redraw();
            }
        }
        catch { }
    }

    // ---------------- typing ----------------

    void OnTextEntering(object? sender, TextInputEventArgs e)
    {
        if (e.Text is not { Length: 1 } text) return;
        var ch = text[0];
        // typing punctuation commits the selected item (like Visual Studio)
        if (completion != null && !completingFonts && "(.;,)[ ".Contains(ch))
        {
            // …but ( only makes sense after something that can be called: f( must not become false(
            if (ch == '(' && completion.CompletionList.SelectedItem is Item { Entry.Kind: not ("Method" or "Class" or "Record" or "Structure" or "RecordStruct" or "Delegate" or "Local" or "Parameter") }) completion.Hide();
            else completion.CompletionList.RequestInsertion(e);
        }
        if (editor.IsReadOnly) return;

        var sel = editor.TextArea.Selection;
        if (sel is RectangleSelection) return;
        int start = sel.IsEmpty ? editor.CaretOffset : sel.SurroundingSegment.Offset, length = sel.IsEmpty ? 0 : sel.SurroundingSegment.Length;
        if (BracketPairs.Type(editor.Text, start, length, ch, at => autoClosers.Any(a => !a.IsDeleted && a.Offset == at)) is not { } edit) return;
        e.Handled = true;
        Apply(edit);
        if (edit.Insert.Length == 0) autoClosers.RemoveAll(a => a.IsDeleted || a.Offset == start); // stepped over it
        AfterTyped(ch);
    }

    void Apply(PairEdit edit)
    {
        using (editor.Document.RunUpdate()) // one step for undo
        {
            if (edit.Remove > 0 || edit.Insert.Length > 0) editor.Document.Replace(edit.Start, edit.Remove, edit.Insert);
            editor.CaretOffset = edit.Caret;
        }
        if (edit.SelectLength > 0) editor.Select(edit.Caret, edit.SelectLength); else editor.TextArea.ClearSelection();
        if (edit.AutoCloserAt >= 0)
        {
            var anchor = editor.Document.CreateAnchor(edit.AutoCloserAt);
            anchor.MovementType = AnchorMovementType.AfterInsertion;
            autoClosers.Add(anchor);
            if (autoClosers.Count > 50) autoClosers.RemoveAt(0);
        }
        editor.TextArea.Caret.BringCaretToView();
    }

    void AfterTyped(char ch)
    {
        if (ch is '(' or ',') _ = ShowSignatureAsync(true);
        if (ch == ')' && sigPopup.IsOpen) { sigTimer.Stop(); sigTimer.Start(); }
        if (completion != null) return;
        var caret = editor.CaretOffset;
        if (ch == '"' && FontNameStart(caret) >= 0) { ShowFonts(); return; }
        bool wordStart = IsIdentChar(ch) && (caret < 2 || !IsIdentChar(editor.Document.GetCharAt(caret - 2)));
        if (ch == '.' || wordStart || ch == ' ' && EndsWithNew(caret)) _ = ShowCompletionAsync(ch);
    }

    bool EndsWithNew(int caret) => caret >= 4 && editor.Document.GetText(caret - 4, 4) == "new " && (caret == 4 || !IsIdentChar(editor.Document.GetCharAt(caret - 5)));
    static bool IsIdentChar(char c) => char.IsLetterOrDigit(c) || c == '_';

    void OnKeyDown(object? sender, KeyEventArgs e)
    {
        // these move the caret, as always, rather than jump around in the list
        if (e.Key is Key.End or Key.Home) completion?.Hide();
        if (e.Key == Key.Space && e.KeyModifiers == KeyModifiers.Control) { e.Handled = true; if (FontNameStart(editor.CaretOffset) >= 0) ShowFonts(); else _ = ShowCompletionAsync(null); }
        else if (e.Key == Key.Space && e.KeyModifiers == (KeyModifiers.Control | KeyModifiers.Shift)) { e.Handled = true; _ = ShowSignatureAsync(true); }
        else if (e.Key == Key.Escape && (sigPopup.IsOpen || hoverPopup.IsOpen)) { sigPopup.IsOpen = false; CloseHover(); }
        else if (e.Key is Key.Back or Key.Enter && completion == null && !editor.IsReadOnly && editor.TextArea.Selection.IsEmpty && e.KeyModifiers == KeyModifiers.None)
        {
            var edit = e.Key == Key.Back ? BracketPairs.Backspace(editor.Text, editor.CaretOffset) : BracketPairs.Enter(editor.Text, editor.CaretOffset, editor.Options.IndentationString);
            if (edit == null) return;
            e.Handled = true; Apply(edit);
        }
    }

    // ---------------- completion ----------------

    public async Task ShowCompletionAsync(char? typed)
    {
        var req = ++completionRequest;
        var text = editor.Text; var caret = editor.CaretOffset; var version = editor.Document.Version;
        IReadOnlyList<CompletionEntry> items;
        try
        {
            items = await Task.Run(async () =>
            {
                var doc = ws.Update(text);
                if (typed is { } c && c != ' ' && !ScriptWorkspace.ShouldTrigger(doc, caret, c)) return Array.Empty<CompletionEntry>();
                return await ws.GetCompletionsAsync(doc, caret, typed == ' ' ? null : typed); // after "new " ask explicitly
            });
        }
        catch { return; }
        if (req != completionRequest || items.Count == 0 || completion != null || editor.IsReadOnly) return;
        if (!editor.Document.Version.Equals(version) && editor.CaretOffset < caret) return;

        var data = items.OrderBy(i => i.SortText, StringComparer.OrdinalIgnoreCase).Select(i => new Item(i, ws)).ToList();
        var w = Open(Math.Min(items[0].SpanStart, editor.CaretOffset), data, typed != '.');
        var prefix = editor.Document.GetText(w.StartOffset, editor.CaretOffset - w.StartOffset);
        if (prefix.Length > 0) w.CompletionList.SelectItem(prefix);
        else w.CompletionList.SelectedItem = data.FirstOrDefault(d => d.Entry.Preselect) ?? data[0];
    }

    /// <summary>Where a font name starts if the caret is inside one, as in font: "…" or DefaultFont("…"), or -1.</summary>
    int FontNameStart(int caret)
    {
        var line = editor.Document.GetLineByOffset(caret);
        var m = Regex.Match(editor.Document.GetText(line.Offset, caret - line.Offset), "(?:font:|DefaultFont\\()\\s*\"([^\"]*)$");
        return m.Success ? line.Offset + m.Groups[1].Index : -1;
    }

    void ShowFonts()
    {
        if (completion != null || editor.IsReadOnly) return;
        int start = FontNameStart(editor.CaretOffset);
        var w = Open(start, Fonts.Families.Select(f => new FontItem(f)).ToList<ICompletionData>(), false);
        completingFonts = true;
        var prefix = editor.Document.GetText(start, editor.CaretOffset - start);
        if (prefix.Length > 0) w.CompletionList.SelectItem(prefix); else w.CompletionList.SelectedItem = w.CompletionList.CompletionData.FirstOrDefault();
    }

    CompletionWindow Open(int start, IEnumerable<ICompletionData> items, bool closeAtStart)
    {
        var w = new CompletionWindow(editor.TextArea) { StartOffset = start, EndOffset = editor.CaretOffset, Width = 420, MaxHeight = 340, CloseWhenCaretAtBeginning = closeAtStart, CloseAutomatically = true };
        w.CompletionList.IsFiltering = true;
        foreach (var i in items) w.CompletionList.CompletionData.Add(i);
        w.Closed += (_, _) => { if (completion == w) { completion = null; completingFonts = false; } };
        completion = w;
        w.Show();
        return w;
    }

    sealed class FontItem(string name) : ICompletionData
    {
        public IImage? Image => null;
        public string Text => name;
        public double Priority => 0;
        public object Content => new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12, Children = { new FontSample(name, "Aa", 18) { Width = 34, Height = 24 }, new TextBlock { Text = name, VerticalAlignment = VerticalAlignment.Center } } };
        public object Description => new FontSample(name, "The quick brown fox 123", 22) { Width = 300, Height = 34 };
        public void Complete(TextArea area, ISegment segment, EventArgs e) => area.Document.Replace(segment, name);
    }

    sealed class Item(CompletionEntry entry, ScriptWorkspace ws) : ICompletionData
    {
        public CompletionEntry Entry => entry;
        object? description;
        public IImage? Image => null;
        public string Text => entry.FilterText;
        public double Priority => entry.Preselect ? 1 : 0;
        static readonly IBrush Orange = Look.Brush("#e8a85a"), Cyan = Look.Brush("#6fc3df"), Purple = Look.Brush("#b180d7"), Blue = Look.Brush("#9cdcfe"), Grey = Look.Brush("#8a8f99");
        public object Content
        {
            get
            {
                var (icon, brush) = entry.Kind switch
                {
                    "Class" or "Record" => (Icons.ShapeOutline, Orange), "Structure" or "RecordStruct" => (Icons.CubeOutline, Cyan), "Enum" => (Icons.TagOutline, Orange),
                    "Method" => (Icons.CubeOutline, Purple), "Property" => (Icons.WrenchOutline, Blue), "Field" or "Constant" or "EnumMember" => (Icons.TagOutline, Cyan),
                    "Local" => (Icons.Variable, Blue), "Keyword" => (Icons.KeyVariant, Grey), "Namespace" => (Icons.CodeBraces, Grey), _ => (Icons.CodeTags, Grey),
                };
                return new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { Icons.Make(icon, 13, brush), new TextBlock { Text = entry.DisplayText.Replace("<>", ""), FontFamily = Look.Code, FontSize = 13 } } };
            }
        }
        public object Description
        {
            get
            {
                if (description != null) return description;
                string text;
                try { var t = Task.Run(() => ws.GetDescriptionAsync(entry)); text = t.Wait(800) ? t.Result : ""; } catch { text = ""; }
                return description = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, MaxWidth = 460, FontSize = 12.5 };
            }
        }
        public void Complete(TextArea textArea, ISegment completionSegment, EventArgs insertionRequestEventArgs)
        {
            string newText = entry.DisplayText;
            try
            {
                var t = Task.Run(() => ws.GetChangeAsync(entry));
                if (t.Wait(1000)) newText = t.Result.newText;
            }
            catch { }
            // don't duplicate generic markers like "Shift<>"
            if (newText.EndsWith("<>")) newText = newText[..^2];
            textArea.Document.Replace(completionSegment.Offset, completionSegment.Length, newText);
        }
    }

    // ---------------- signature help ----------------

    async Task ShowSignatureAsync(bool open)
    {
        if (editor.IsReadOnly || !open && !sigPopup.IsOpen) return;
        var text = editor.Text; var caret = editor.CaretOffset;
        SignatureHelp? help;
        try { help = await Task.Run(async () => await ws.GetSignatureHelpAsync(ws.Update(text), caret)); }
        catch { help = null; }
        if (help == null || help.Signatures.Count == 0) { sigPopup.IsOpen = false; return; }
        var s = help.Signatures[Math.Clamp(help.ActiveSignature, 0, help.Signatures.Count - 1)];
        var lines = sigText.Inlines!;
        lines.Clear();
        void Put(string t, IBrush? brush = null, bool code = true, bool bold = false, bool italic = false)
        {
            var r = new Run(t) { FontWeight = bold ? FontWeight.Bold : FontWeight.Normal, FontStyle = italic ? FontStyle.Italic : FontStyle.Normal };
            if (code) r.FontFamily = Look.Code;
            if (brush != null) r.Foreground = brush;
            lines.Add(r);
        }
        if (help.Signatures.Count > 1) Put($"{help.ActiveSignature + 1} of {help.Signatures.Count}   ", Look.Dim);
        Put(s.Prefix);
        for (int i = 0; i < s.Parameters.Count; i++)
        {
            if (i > 0) Put(", ");
            if (i == s.ActiveParameter) Put(s.Parameters[i], Look.Playing, bold: true); else Put(s.Parameters[i]);
        }
        Put(s.Suffix);
        if (!string.IsNullOrEmpty(s.Documentation)) { lines.Add(new LineBreak()); Put(s.Documentation, Look.Brush("#a8adb8"), false); }
        if (!string.IsNullOrEmpty(s.ParameterDoc)) { lines.Add(new LineBreak()); Put(s.ParameterDoc, Look.Brush("#c8cdd8"), false, italic: true); }
        ShowAt(sigPopup, help.ArgumentListStart);
    }

    void ShowAt(Popup popup, int offset)
    {
        var view = editor.TextArea.TextView;
        view.EnsureVisualLines();
        var where = new TextViewPosition(editor.Document.GetLocation(Math.Clamp(offset, 0, editor.Document.TextLength)));
        var top = view.GetVisualPosition(where, VisualYPosition.LineTop) - view.ScrollOffset;
        var bottom = view.GetVisualPosition(where, VisualYPosition.LineBottom) - view.ScrollOffset;
        popup.PlacementRect = new Rect(Math.Max(0, top.X), top.Y - 2, 1, Math.Max(1, bottom.Y - top.Y + 4));
        popup.IsOpen = false; popup.IsOpen = true;
    }

    public void CloseSignature() => sigPopup.IsOpen = false;

    // ---------------- hover ----------------

    void CloseHover() { hoverRequest++; hoverPopup.IsOpen = false; }

    async void OnHover(object? sender, PointerEventArgs e)
    {
        var pos = editor.GetPositionFromPoint(e.GetPosition(editor));
        if (pos == null || completion != null) return;
        var req = ++hoverRequest;
        var offset = editor.Document.GetOffset(pos.Value.Location);
        var parts = new List<(string text, IBrush? brush)>();
        foreach (var d in diagnostics.At(offset)) parts.Add((d.Message, d.IsError ? Look.Error : Look.Warn));
        var text = editor.Text;
        string? info = null;
        try { info = await Task.Run(async () => await ws.GetQuickInfoAsync(ws.Update(text), offset)); } catch { }
        if (info != null) parts.Add((info, null));
        if (parts.Count == 0 || req != hoverRequest) return;
        var lines = hoverText.Inlines!;
        lines.Clear();
        foreach (var (t, brush) in parts)
        {
            if (lines.Count > 0) lines.Add(new LineBreak());
            var rows = t.Split('\n');
            for (int k = 0; k < rows.Length; k++)
            {
                if (k > 0) lines.Add(new LineBreak());
                var run = new Run(rows[k]);
                if (brush != null) run.Foreground = brush;
                else if (k == 0) run.FontFamily = Look.Code;
                lines.Add(run);
            }
        }
        ShowAt(hoverPopup, offset);
    }

    /// <summary>The symbol under the caret, for F1 help.</summary>
    public async Task<ISymbol?> SymbolAtCaretAsync()
    {
        var text = editor.Text; var caret = editor.CaretOffset;
        try { return await Task.Run(async () => await ws.GetSymbolAsync(ws.Update(text), caret)); } catch { return null; }
    }
}
