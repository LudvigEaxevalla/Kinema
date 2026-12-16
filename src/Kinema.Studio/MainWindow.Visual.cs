using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Kinema.Scripting;
using Kinema.Visual;

namespace Kinema.Studio;

using Graph = Kinema.Visual.Graph;

/// <summary>Visual mode: the graph on top, the C# it makes underneath. Also the Font button, which works in both modes.</summary>
public partial class MainWindow
{
    /// <summary>The scene's graph, if it has one. In code mode it stays attached, so the scene can go back to it.</summary>
    Graph? graph;
    GeneratedCode generated = new("", Array.Empty<string[]>(), Array.Empty<GraphIssue>());
    bool visual, manualBeforeVisual;

    internal static readonly string NewGraph = MakeText(Graph.Starter());
    static string MakeText(Graph g) { var c = Generator.Generate(g).Code; return SceneFile.Write(c, g, c); }

    internal bool IsVisual => visual;
    /// <summary>The code no longer matches what the graph makes.</summary>
    bool EditedByHand => graph != null && Editor.Text.Trim() != generated.Code.Trim();

    void SetUpVisual()
    {
        var canvas = NodeView.Canvas;
        canvas.Changed += OnGraphChanged;
        canvas.RecentFonts = settings.RecentFonts;
        canvas.FontPicked += RememberFont;
        canvas.HelpWanted += () => { ShowManual(true); manual.Navigate("visual"); };
        // choosing a node shows the line it became
        canvas.SelectionChanged += () =>
        {
            if (!visual || Editor.TextArea.IsFocused || canvas.SelectedNode is not { } n) return;
            int line = generated.LineOf(n.Id);
            if (line <= 0 || line > Editor.Document.LineCount) return;
            Editor.CaretOffset = Editor.Document.GetLineByNumber(line).Offset; Editor.ScrollToLine(line);
        };
        CodeMode.IsChecked = true;
    }

    void OnCaretMoved()
    {
        CaretText.Text = visual ? "" : $"Ln {Editor.TextArea.Caret.Line}, Col {Editor.TextArea.Caret.Column}";
        // and clicking a line shows the nodes it came from
        if (visual && !loading && Editor.TextArea.IsFocused && generated.NodesAt(Editor.TextArea.Caret.Line) is { Count: > 0 } ids) NodeView.Canvas.Select(ids.ToArray());
    }

    /// <summary>Shows a file's text in whichever mode it belongs.</summary>
    void OpenDocument(string text)
    {
        var (code, g, edited) = SceneFile.Read(text);
        graph = g;
        if (g != null) { generated = Generator.Generate(g); NodeView.Load(g); }
        Editor.Document.Text = g == null || edited ? code : generated.Code;
        SetMode(g != null && !edited);
        ShowProblems(new());
    }

    void OnGraphChanged()
    {
        graph = NodeView.Canvas.Graph; // undo makes a new one
        if (!visual) return;
        generated = Generator.Generate(graph);
        bool changed = ShowGenerated();
        MarkChanged();
        ShowProblems(changed ? new() : built);
        // not restarted by every change, so the preview keeps up while a number is dragged
        if (changed && LiveToggle.IsChecked == true && !buildTimer.IsEnabled) { buildTimer.Interval = TimeSpan.FromMilliseconds(120); buildTimer.Start(); }
        UpdateTransport();
    }

    /// <summary>Puts the graph's code in the editor, touching only what differs so the view stays put.</summary>
    bool ShowGenerated()
    {
        string old = Editor.Text, now = generated.Code;
        if (old == now) return false;
        int a = 0, z = 0;
        while (a < old.Length && a < now.Length && old[a] == now[a]) a++;
        while (z < old.Length - a && z < now.Length - a && old[^(z + 1)] == now[^(z + 1)]) z++;
        bool before = loading; loading = true;
        Editor.Document.Replace(a, old.Length - a - z, now[a..(now.Length - z)]);
        loading = before;
        return true;
    }

    void SetMode(bool toVisual)
    {
        bool changed = visual != toVisual;
        if (changed && !toVisual) RememberRows();
        visual = toVisual;
        CodeMode.IsChecked = !visual; VisualMode.IsChecked = visual;
        NodeView.IsVisible = NodesSplitter.IsVisible = visual;
        Editor.IsReadOnly = visual;
        var rows = WorkGrid.RowDefinitions;
        if (changed || !visual)
        {
            double share = Math.Clamp(settings.GraphShare, 0.2, 0.9);
            rows[0].Height = visual ? new GridLength(share, GridUnitType.Star) : new GridLength(0); rows[0].MinHeight = visual ? 160 : 0;
            rows[1].Height = new GridLength(visual ? 5 : 0);
            rows[2].Height = new GridLength(visual ? 1 - share : 1, GridUnitType.Star); rows[2].MinHeight = 60;
        }
        UpdateCodeBar(); OnCaretMoved();
        if (!changed) return;
        // the graph needs the room; the manual comes back with the code
        if (visual) { manualBeforeVisual = ManualHost.IsVisible; ShowManual(false); } else { NodeView.Canvas.CloseEditors(); if (manualBeforeVisual) ShowManual(true); }
    }

    void RememberRows()
    {
        var rows = WorkGrid.RowDefinitions; double a = rows[0].ActualHeight, b = rows[2].ActualHeight;
        if (visual && a > 0 && b > 0) settings.GraphShare = Math.Round(a / (a + b), 3);
    }
    void RememberColumns()
    {
        RememberRows();
        var cols = MainGrid.ColumnDefinitions;
        if (cols[0].ActualWidth > 0) { settings.EditorColumn = cols[0].ActualWidth; settings.PreviewColumn = cols[2].ActualWidth; }
        if (ManualHost.IsVisible && cols[4].ActualWidth > 0) settings.ManualWidth = cols[4].ActualWidth;
    }

    void UpdateCodeBar()
    {
        bool edited = !visual && EditedByHand;
        CodeBar.IsVisible = visual || edited;
        CodeBarText.Text = visual ? "C# written by your graph" : "You have changed this code since the graph made it.";
        CodeBarButton.Content = visual ? "Edit as code" : "Back to the graph's version";
    }

    async void CodeBar_Click(object? sender, RoutedEventArgs e) { if (visual) GoToCode(); else await GoToVisual(); }
    void CodeMode_Click(object? sender, RoutedEventArgs e) { CodeMode.IsChecked = true; if (visual) GoToCode(); }
    async void VisualMode_Click(object? sender, RoutedEventArgs e) { VisualMode.IsChecked = visual; if (!visual) await GoToVisual(); }

    internal void GoToCode()
    {
        SetMode(false);
        Editor.Document.UndoStack.ClearAll(); // the graph's changes aren't the typist's to undo
        ShowProblems(built);
        Editor.TextArea.Focus();
    }

    internal async Task GoToVisual()
    {
        if (graph == null)
        {
            var kept = filePath != null ? $"{Path.GetFileName(filePath)} stays as it is." : "Your code is kept under Examples › Earlier unsaved scenes.";
            bool worthAsking = Editor.Text.Trim().Length > 0 && Editor.Text != NewCode && Examples.All.All(e => Examples.Get(e.Resource) != Editor.Text);
            if (worthAsking && await Dialogs.Ask(this, "Start a new visual scene?", "A graph turns into code, but hand-written code can't be turned into a graph. " + kept, "New visual scene", "Cancel") != 0) return;
            if (await ConfirmReplace()) LoadText(NewGraph, null);
            return;
        }
        bool replaced = EditedByHand;
        if (replaced)
        {
            if (await Dialogs.Ask(this, "Go back to the graph?", "What the graph makes will replace the changes you typed. A copy of your version goes under Examples › Earlier unsaved scenes.", "Use the graph", "Keep my code") != 0) return;
            Settings.KeepOld(Editor.Text);
        }
        SetMode(true);
        ShowGenerated();
        UpdateCodeBar();
        if (replaced) MarkChanged();
        RequestBuild();
        NodeView.Canvas.Focus();
    }

    // ================= fonts =================

    readonly FontPanel fontPanel = new();
    readonly Flyout fontFlyout = new() { Placement = PlacementMode.BottomEdgeAlignedLeft };
    int fontChanges;
    internal FontPanel FontSelector => fontPanel;

    void SetUpFonts()
    {
        fontFlyout.Content = fontPanel;
        fontPanel.AnimationFont += SetAnimationFont;
        fontPanel.CodeFont += f => { settings.EditorFont = f ?? ""; ApplyEditorFont(); };
        fontPanel.CodeSize += s => Editor.FontSize = settings.FontSize = s;
        fontPanel.Done += () => fontFlyout.Hide();
        fontFlyout.Closed += (_, _) => { settings.Save(); if (visual) NodeView.Canvas.Focus(); else Editor.TextArea.Focus(); };
    }

    internal void Font_Click(object? sender, RoutedEventArgs e)
    {
        fontChanges = 0;
        NodeView.Canvas.CloseEditors();
        fontFlyout.ShowAt(FontButton);
        fontPanel.Open(FontTarget(), settings.RecentFonts, settings.EditorFont, Editor.FontSize);
    }

    PinDef? FontPin(Kinema.Visual.Node? n) => n == null ? null : NodeView.Canvas.Graph.Input(n, "font");

    FontPanel.Target FontTarget()
    {
        if (!visual)
        {
            var code = Editor.Text; int at = Editor.CaretOffset;
            return new(FontEdits.TextNear(code, at), FontEdits.FontOfText(code, at), FontEdits.FontOfScene(code), "To change one text only, put the caret on its line first.");
        }
        string? Chosen(Kinema.Visual.Node? x) => x?.Values.GetValueOrDefault("font") is { Length: > 0 } f ? f : null;
        var n = NodeView.Canvas.SelectedNode is { Type: not "start" } s && FontPin(s) != null ? s : null;
        return new(n == null ? null : n.Name ?? n.Values.GetValueOrDefault("text") ?? n.Def!.Title, Chosen(n), Chosen(NodeView.Canvas.Graph.Start), "To change one text only, select its node first.");
    }

    void SetAnimationFont(string? font, bool onlyText)
    {
        if (font != null) RememberFont(font);
        if (visual)
        {
            var n = onlyText ? NodeView.Canvas.SelectedNode : NodeView.Canvas.Graph.Start;
            if (n != null && FontPin(n) is { } pin) NodeView.Canvas.SetValue(n, pin, font ?? "", "fonts");
            return;
        }
        var code = Editor.Text;
        if ((onlyText ? FontEdits.ForText(code, Editor.CaretOffset, font) : FontEdits.ForScene(code, font)) is not { } edit) return;
        var undo = Editor.Document.UndoStack;
        // trying ten fonts is one step to undo
        if (fontChanges++ == 0) undo.StartUndoGroup(); else undo.StartContinuedUndoGroup();
        try { Editor.Document.Replace(edit.Start, edit.Length, edit.Text); } finally { undo.EndUndoGroup(); }
    }

    void RememberFont(string f)
    {
        settings.RecentFonts.Remove(f); settings.RecentFonts.Insert(0, f);
        if (settings.RecentFonts.Count > 8) settings.RecentFonts.RemoveRange(8, settings.RecentFonts.Count - 8);
    }

    void ApplyEditorFont() => Editor.FontFamily = string.IsNullOrEmpty(settings.EditorFont) ? Look.Code : new Avalonia.Media.FontFamily(settings.EditorFont);
}
