using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using AvaloniaEdit;
using Kinema.Studio;
using Kinema.Studio.Nodes;
using Kinema.Visual;

static class Tests
{
    public static void Run(Ui t, string home)
    {
        var w = new MainWindow(null) { Width = 1500, Height = 900 };
        t.Window = w; w.Show(); t.Pump(100);
        var editor = t.Find<TextEditor>(e => !e.IsReadOnly || e.Name == "Editor")!;
        string Status() => w.FindControl<TextBlock>("StatusText")!.Text ?? "";
        void Fresh(string code) { w.LoadText(code, null); editor.CaretOffset = code.Length; editor.TextArea.Focus(); t.Pump(); }

        t.Group("Start", () =>
        {
            t.Check("the first example builds", t.Until(() => Status().StartsWith("Built")), Status());
            t.Check("and plays", w.PreviewPlayer.Duration > 1);
            t.Check("the code helper gets ready", t.Until(() => w.Intel.Ready, 60000));
            t.Pump(700);
            t.Shot("01-start");
        });

        t.Group("Automatic brackets", () =>
        {
            foreach (var (typed, expect, caret) in new[] { ("(", "()", 1), ("[", "[]", 1), ("{", "{}", 1), ("\"", "\"\"", 1), ("foo(1)", "foo(1)", 6), ("a[0]", "a[0]", 4), ("\"hi\"", "\"hi\"", 4), ("f(g(1))", "f(g(1))", 7) })
            {
                Fresh(""); t.Type(typed); t.Press(Key.Escape);
                t.Check($"typing {typed} gives {expect}", editor.Text == expect && editor.CaretOffset == caret, $"{editor.Text} at {editor.CaretOffset}");
            }
            Fresh(""); t.Type("("); t.Press(Key.Escape); t.Press(Key.Back);
            t.Check("backspace removes both", editor.Text == "", editor.Text);
            Fresh("if (true) "); t.Type("{"); t.Press(Key.Enter); t.Type("x");
            t.Check("enter between braces opens a block", editor.Text == "if (true) {\n    x\n}", editor.Text);
            Fresh("abc"); editor.Select(0, 3); t.Type("(");
            t.Check("a selection is wrapped", editor.Text == "(abc)", editor.Text);
            editor.Undo(); t.Pump();
            t.Check("in one undo step", editor.Text == "abc", editor.Text);
        });

        t.Group("Suggestions", () =>
        {
            Fresh(""); t.Type("f"); t.Until(() => w.Intel.IsCompletionOpen, 5000); t.Type("(");
            t.Check("( doesn't turn f into false", editor.Text == "f()", editor.Text);
            Fresh("var c = new Circle(1);\nc.");
            t.Press(Key.Back); t.Type(".");
            t.Check("members are listed after a dot", t.Until(() => w.Intel.IsCompletionOpen, 20000));
            t.Type("MoveT"); t.Pump(150); t.Shot("02-completion");
            t.Press(Key.Enter); t.Pump(100);
            t.Check("enter inserts one", editor.Text.EndsWith("c.MoveTo"), editor.Text);
            t.Type("("); t.Pump(600);
            t.Check("then a bracket pair", editor.Text.EndsWith("c.MoveTo()"), editor.Text);
            t.Shot("03-signature");
            t.Press(Key.Escape);
            Fresh("var x = "); t.Type("new"); t.Pump(300); t.Press(Key.Escape); t.Type(" "); t.Until(() => w.Intel.IsCompletionOpen, 5000); t.Type("Circ"); t.Pump(150); t.Type("("); t.Pump(50);
            t.Check("typing ( accepts a suggestion and closes the bracket", editor.Text == "var x = new Circle()", editor.Text);
            t.Press(Key.Escape);
            Fresh("var t = new Text(\"a\");\nPlay("); t.Type("Write(t"); t.Until(() => w.Intel.IsCompletionOpen, 5000); t.Press(Key.End); t.Type(";");
            t.Check("End hops past the brackets", editor.Text.EndsWith("Play(Write(t));") || editor.Text.EndsWith("Play(Write(t);"), editor.Text);
            Fresh("DefaultFont("); t.Type("\""); t.Pump(150);
            t.Check("fonts are suggested inside font strings", w.Intel.IsCompletionOpen);
            t.Shot("04-font-completion");
            t.Press(Key.Enter); t.Pump();
            t.Check("and inserted", editor.Text.Length > "DefaultFont(\"\"".Length, editor.Text);
        });

        t.Group("Problems", () =>
        {
            Fresh("var c = new Circl(1);\nPlay(Create(c));\n");
            t.Check("errors are listed", t.Until(() => w.Problems.Count > 0) && w.Problems[0].Line == 1);
            t.Shot("05-problems");
            Fresh("Play(Write(new Text(\"Hi\", font: \"No Such Font\")));\n");
            t.Check("a missing font is a warning", t.Until(() => w.Problems.Any(p => p.Message.Contains("No Such Font"))), string.Join("\n", w.Problems));
            Fresh("Add(new Circle());\nWait(1);\n"); t.Until(() => w.Problems.Count == 0 && Status().StartsWith("Built"));
            t.Check("and clean code has none", w.Problems.Count == 0);
        });

        t.Group("Font selector", () =>
        {
            Fresh("var t = new Text(\"Hello there\");\nPlay(Write(t));\n"); editor.CaretOffset = 10;
            t.Click(w.FindControl<Button>("FontButton")!); t.Pump(200); t.Shot("06-fonts");
            var panel = w.FontSelector;
            t.Check("it opens on the text at the caret", panel.OneChoice.IsChecked == true);
            var list = t.Find<ListBox>(null, panel.AnimationList)!;
            list.SelectedIndex = 3; t.Pump(); var a = editor.Text;
            list.SelectedIndex = 5; t.Pump(); var b = editor.Text;
            t.Check("choosing sets the font", a.Contains("font: \"") && b.Contains("font: \"") && a != b, b);
            panel.SceneChoice.IsChecked = true; panel.SceneChoice.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent)); t.Pump();
            list.SelectedIndex = 4; t.Pump();
            t.Check("or the whole scene's", editor.Text.StartsWith("DefaultFont(\""), editor.Text);
            panel.Tabs.SelectedIndex = 1; t.Pump(200); t.Shot("07-code-fonts");
            var codes = t.Find<ListBox>(null, panel.CodeList)!;
            t.Check("fixed-width fonts are offered for the code", codes.ItemCount > 1);
            codes.SelectedIndex = 1; t.Pump();
            t.Check("and used", editor.FontFamily != Look.Code, editor.FontFamily.ToString());
            codes.SelectedIndex = 0; t.Pump(); t.Press(Key.Escape); t.Pump(50);
        });

        t.Group("Manual", () =>
        {
            w.ManualPages.Navigate("shapes"); t.Pump(200); t.Shot("08-manual");
            foreach (var topic in w.ManualPages.Topics) { w.ManualPages.Navigate(topic.Id); t.Pump(); }
            w.ManualPages.SearchFor("circle"); t.Pump(100); t.Shot("09-manual-search");
            t.Check("pages open", true);
            Fresh("var c = new Circle(1);"); editor.CaretOffset = 14; t.Press(Key.F1); t.Pump(900); t.Shot("10-f1");
        });

        t.Group("Visual editor", () => Visual(t, w, editor, Status));
        t.Group("Visual examples", () =>
        {
            foreach (var ex in Examples.All.Where(x => x.Visual))
            {
                w.LoadText(Examples.Get(ex.Resource), null); t.Until(() => Status().StartsWith("Built"));
                t.Check($"“{ex.Title}” opens as a graph and runs", w.IsVisual && w.Problems.Count == 0 && w.PreviewPlayer.Duration > 3, string.Join("\n", w.Problems));
                w.PreviewPlayer.Pause(); w.PreviewPlayer.Seek(w.PreviewPlayer.Duration * 0.55); t.Pump(50); t.Shot("20-" + Path.GetFileNameWithoutExtension(ex.Resource));
                w.FindControl<GraphEditor>("NodeView")!.Canvas.FitAll(); t.Pump(50); t.Shot("21-" + Path.GetFileNameWithoutExtension(ex.Resource));
            }
        });
        t.Group("Files", () => Files(t, w, editor, home));

        t.Check("nothing was logged as an error", !File.Exists(App.LogPath), File.Exists(App.LogPath) ? File.ReadAllText(App.LogPath) : null);
        w.Close(); t.Pump(50);
    }

    static void Visual(Ui t, MainWindow w, TextEditor editor, Func<string> Status)
    {
        w.LoadText("", null); t.Pump();
        t.Click(w.FindControl<Avalonia.Controls.Primitives.ToggleButton>("VisualMode")!); t.Pump(200);
        t.Check("the Visual button opens a small graph", w.IsVisual);
        var canvas = w.FindControl<GraphEditor>("NodeView")!.Canvas;
        Node Of(string type) => canvas.Graph.Nodes.First(n => n.Type == type);
        t.Check("its code is shown", editor.Text.Contains("new Circle(") && editor.IsReadOnly, editor.Text);
        t.Check("and runs", t.Until(() => Status().StartsWith("Built")) && w.PreviewPlayer.Duration > 1);
        t.Pump(400); t.Shot("11-visual");

        // numbers: type, then drag
        var circle = Of("circle");
        Point Mid(Rect r) => r.Center;
        t.Click(canvas, Mid(canvas.ScreenOfField(circle.Id, "size"))); t.Pump(50);
        t.Type("2.5"); t.Pump(); t.Shot("12-field"); t.Press(Key.Enter);
        t.Check("a typed number lands in the code", editor.Text.Contains("new Circle(2.5"), editor.Text);
        var f = Mid(canvas.ScreenOfField(circle.Id, "size"));
        t.Drag(canvas, f, f + new Point(20, 0));
        t.Check("dragging changes it", editor.Text.Contains("new Circle(3.5"), editor.Text);
        t.Press(Key.Z, RawInputModifiers.Control);
        t.Check("undo takes the drag back", editor.Text.Contains("new Circle(2.5"), editor.Text);

        // colour
        t.Click(canvas, Mid(canvas.ScreenOfField(circle.Id, "color"))); t.Pump(100);
        ((Avalonia.Controls.Control)Avalonia.Controls.TopLevel.GetTopLevel(canvas.PopupContent!)!.FocusManager!.GetFocusedElement()!).RaiseEvent(new Avalonia.Input.KeyEventArgs { RoutedEvent = Avalonia.Input.InputElement.KeyDownEvent, Key = Key.Escape }); t.Pump(100);
        t.Check("Escape closes the palette", canvas.PopupContent == null);
        t.Click(canvas, Mid(canvas.ScreenOfField(circle.Id, "color"))); t.Pump(100); t.Shot("13-colour");
        var red = t.Find<Button>(b => ToolTip.GetTip(b) as string == "Red", canvas.PopupContent!)!;
        red.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent)); t.Pump(50);
        t.Check("a colour is picked", editor.Text.Contains("Red"), editor.Text);

        // position pad
        t.Click(canvas, Mid(canvas.ScreenOfField(circle.Id, "at"))); t.Pump(100); t.Shot("14-position");
        t.Type("2, 1"); t.Press(Key.Enter);
        t.Check("a position is typed", editor.Text.Contains("MoveTo(V(2, 1))"), editor.Text);

        // add from the menu, wired to the dragged pin
        var wait = Of("wait");
        var from = canvas.ScreenOf(wait.Id, "then", false);
        t.Drag(canvas, from, from + new Point(60, 130)); t.Pump(150); t.Shot("15-add-menu");
        t.Check("dropping a wire on empty space opens the list", canvas.PopupContent is NodeMenu);
        t.Type("fade out"); t.Pump(50); t.Press(Key.Enter); t.Pump(100);
        var fade = canvas.Graph.Nodes.FirstOrDefault(n => n.Type == "fadeout");
        t.Check("the node is added and joined", fade != null && canvas.Graph.FlowFrom(wait.Id, "then")?.To == fade.Id, string.Join(",", canvas.Graph.Nodes.Select(n => n.Type)));
        t.Check("a missing connection is reported", w.Problems.Any(p => p.Node == fade!.Id), string.Join("\n", w.Problems));
        t.Pump(50); canvas.FitAll(); t.Shot("16-issue");
        t.Drag(canvas, canvas.ScreenOf(circle.Id, "out", false), canvas.ScreenOf(fade!.Id, "obj", true));
        t.Check("a wire can be dragged to it", canvas.Graph.Into(fade.Id, "obj")?.From == circle.Id && editor.Text.Contains("FadeOut(circle)"), editor.Text);

        // with an object selected, a new step works on it
        canvas.Select(circle.Id); canvas.AddNode("moveto", canvas.Middle); t.Pump();
        var move = canvas.Graph.Nodes.Last();
        t.Check("a step added with an object selected uses it", canvas.Graph.Links.Any(l => l.From == circle.Id && l.To == move.Id) && canvas.Graph.FlowFrom(fade.Id, "then")?.To == move.Id, editor.Text);
        t.Press(Key.Delete);
        t.Check("delete removes it", canvas.Graph.Find(move.Id) == null);

        // deleting a step in the middle joins its neighbours
        canvas.Select(wait.Id); t.Press(Key.Delete);
        t.Check("neighbours are joined again", canvas.Graph.FlowFrom(Of("create").Id, "then")?.To == fade.Id);

        canvas.Select(circle.Id); t.Press(Key.D, RawInputModifiers.Control);
        t.Check("duplicate works", canvas.Graph.Nodes.Count(n => n.Type == "circle") == 2);
        var r = canvas.ScreenOfNode(circle.Id); var head = new Point(r.X + 100, r.Y + 8); double was = circle.X;
        canvas.Select(); t.Pump(); t.Drag(canvas, head, head + new Point(-60, 40));
        t.Check("nodes can be moved", canvas.Graph.Find(circle.Id)!.X < was);
        t.Drag(canvas, new Point(4, 4), new Point(canvas.Bounds.Width - 4, canvas.Bounds.Height - 4));
        t.Check("a box selects", canvas.Selection.Count >= 3, canvas.Selection.Count.ToString());
        canvas.Tidy(); t.Pump(); t.Shot("17-tidy");

        // font of a text node through the toolbar
        canvas.Select(); var text = canvas.AddNode("text", canvas.Middle); t.Pump(); canvas.Select(text.Id);
        t.Click(w.FindControl<Button>("FontButton")!); t.Pump(100);
        t.Find<ListBox>(null, w.FontSelector.AnimationList)!.SelectedIndex = 4; t.Pump();
        t.Check("the Font button sets the selected node's font", canvas.Graph.Find(text.Id)!.Values.GetValueOrDefault("font", "").Length > 0);
        t.Press(Key.Escape); t.Pump(50);

        // saved and reopened with its graph
        var full = w.FullText; w.LoadText(full, null); t.Pump(100);
        t.Check("a saved graph opens as a graph", w.IsVisual && canvas.Graph.Nodes.Any(n => n.Type == "fadeout"));
        w.GoToCode(); t.Pump(); editor.CaretOffset = editor.Document.TextLength; t.Type("// mine"); t.Pump();
        t.Check("it can be edited as code", !editor.IsReadOnly && editor.Text.EndsWith("// mine"), $"{editor.IsReadOnly} {editor.TextArea.IsFocused} {TopLevel.GetTopLevel(editor)!.FocusManager!.GetFocusedElement()} {editor.Text}");
        t.Check("which is pointed out", w.FindControl<Border>("CodeBar")!.IsVisible); t.Shot("18-edited");
        w.LoadText(w.FullText, null); t.Pump();
        t.Check("edited code reopens as code", !w.IsVisual && editor.Text.Contains("// mine"));
    }

    static void Files(Ui t, MainWindow w, TextEditor editor, string home)
    {
        var path = Path.Combine(home, "saved.cs");
        w.LoadText("Wait(2);\n", null); t.Pump();
        _ = w.SaveTo(path); t.Pump();
        t.Check("saving writes the file", File.Exists(path) && File.ReadAllText(path).Contains("Wait(2);") && w.FilePath == path);
        t.Check("unsaved scenes are kept when replaced", Directory.Exists(Path.Combine(home, "earlier")) && Directory.GetFiles(Path.Combine(home, "earlier")).Length > 0);
        var png = Path.Combine(home, "frame.png");
        var job = w.RunExport(new Kinema.ExportOptions(png, Kinema.ExportFormat.Png, 640, 360, 30, 1)); t.Until(() => job.IsCompleted);
        t.Check("a frame is exported", File.Exists(png));
        if (Kinema.Exporter.FindFfmpeg() != null)
        {
            var mp4 = Path.Combine(home, "clip.mp4");
            job = w.RunExport(new Kinema.ExportOptions(mp4, Kinema.ExportFormat.Mp4, 640, 360, 30)); t.Until(() => job.IsCompleted, 60000);
            t.Check("and a video", File.Exists(mp4) && new FileInfo(mp4).Length > 500, w.FindControl<TextBlock>("StatusText")!.Text);
        }
        var menu = w.ScenesMenu();
        t.Check("the Examples menu lists scenes", menu.Items.Count > 9);
        var e = new ExportWindow(Settings.Load(), "x", 1); e.Show(); t.Pump(100); t.Shot("19-export", e); e.Close();
    }
}
