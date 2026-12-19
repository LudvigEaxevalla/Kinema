using System.Diagnostics;
using System.Reflection;
using System.Xml;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using AvaloniaEdit.Highlighting;
using AvaloniaEdit.Highlighting.Xshd;
using AvaloniaEdit.Indentation.CSharp;
using AvaloniaEdit.Rendering;
using AvaloniaEdit.Search;
using Kinema.Scripting;
using Kinema.Studio.Editor;
using Kinema.Studio.Manual;
using Kinema.Studio.Presenting;

namespace Kinema.Studio;

public partial class MainWindow : Window
{
    readonly Settings settings = Settings.Load();
    readonly BuildService builder = new();
    readonly PreviewHost preview;
    readonly DiagnosticRenderer diagRenderer;
    readonly PlayingLineRenderer lineRenderer;
    readonly CodeIntel intel;
    readonly ManualView manual;
    readonly DispatcherTimer buildTimer, scratchTimer;
    string? filePath;
    bool dirty, loading, firstBuild = true, hasGoodScene, closing, asking;
    int shownVersion;
    CancellationTokenSource? exportCts;
    static IHighlightingDefinition? highlighting;

    internal PreviewHost PreviewPlayer => preview;
    internal CodeIntel Intel => intel;
    internal ManualView ManualPages => manual;
    internal string? FilePath => filePath;

    public MainWindow() : this(null) { }

    public MainWindow(string? openPath)
    {
        InitializeComponent();
        RestoreWindow();

        // ----- editor -----
        Editor.SyntaxHighlighting = Highlighting;
        Editor.Options.ConvertTabsToSpaces = true;
        Editor.Options.IndentationSize = 4;
        Editor.Options.HighlightCurrentLine = true;
        Editor.Options.EnableHyperlinks = false;
        Editor.Options.EnableEmailHyperlinks = false;
        Editor.Options.AllowScrollBelowDocument = true;
        Editor.TextArea.TextView.CurrentLineBackground = Look.Brush("#202229");
        Editor.TextArea.TextView.Margin = new Thickness(8, 0, 0, 0);
        Editor.TextArea.TextView.CurrentLineBorder = new Pen(Brushes.Transparent, 0);
        Editor.TextArea.SelectionBrush = Look.Brush("#90264f78");
        Editor.TextArea.SelectionForeground = null;
        Editor.TextArea.SelectionBorder = null;
        Editor.TextArea.Caret.CaretBrush = Look.Brush("#aeafad");
        Editor.TextArea.IndentationStrategy = new CSharpIndentationStrategy(Editor.Options);
        Editor.FontSize = settings.FontSize;
        ApplyEditorFont();
        SearchPanel.Install(Editor);
        diagRenderer = new DiagnosticRenderer(Editor);
        lineRenderer = new PlayingLineRenderer(Editor);
        Editor.TextArea.TextView.BackgroundRenderers.Add(diagRenderer);
        Editor.TextArea.TextView.BackgroundRenderers.Add(lineRenderer);
        Editor.TextChanged += (_, _) => OnCodeChanged();
        Editor.TextArea.Caret.PositionChanged += (_, _) => OnCaretMoved();
        Editor.AddHandler(KeyDownEvent, Editor_KeyDown, RoutingStrategies.Tunnel);
        intel = new CodeIntel(Editor, diagRenderer);

        // ----- preview -----
        preview = new PreviewHost(PreviewImage, PreviewArea);
        preview.TimeChanged += UpdateTransport;
        preview.PlayingChanged += p => { PlayIcon.Data = Icons.Get(p ? Icons.Pause : Icons.Play); UpdateTransport(); };
        preview.RenderError += ShowRenderError;
        PreviewArea.PointerPressed += (_, e) => { if (e.ClickCount == 1 && e.GetCurrentPoint(PreviewArea).Properties.IsLeftButtonPressed) preview.Toggle(); };
        Timeline.Attach(preview);
        Timeline.SegmentActivated += s => { if (s.Line > 0) GoTo(s.Line, 1); };
        LoopToggle.IsChecked = settings.Loop; preview.Loop = settings.Loop;
        ProblemsList.ItemTemplate = new FuncDataTemplate<ProblemItem>((p, _) => p == null ? null : DrawProblem(p));
        ProblemsList.DoubleTapped += (_, _) => OpenProblem();
        ProblemsList.Tapped += (_, _) => { if (visual) OpenProblem(); };
        ProblemsList.KeyDown += (_, e) => { if (e.Key == Key.Enter) { OpenProblem(); e.Handled = true; } };

        // ----- manual -----
        manual = new ManualView(Highlighting);
        manual.OpenCode += async code => { if (await ConfirmReplace()) LoadText(code, null); };
        manual.InsertCode += code =>
        {
            if (visual) { SetStatus(Icons.InformationOutline, Look.Dim, "The code is written by your graph. Press “Edit as code” first to change it by hand."); return; }
            Editor.Document.Insert(Editor.CaretOffset, code + "\n"); Editor.TextArea.Focus();
        };
        ManualHost.Child = manual;
        ShowManual(settings.ShowManual);

        SetUpVisual();
        SetUpFonts();

        // ----- build -----
        builder.Completed += o => Dispatcher.UIThread.Post(() => OnBuilt(o));
        buildTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(350) };
        buildTimer.Tick += (_, _) => { buildTimer.Stop(); RequestBuild(); };
        scratchTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.5) };
        scratchTimer.Tick += (_, _) => { scratchTimer.Stop(); SaveScratch(); };
        LiveToggle.IsChecked = settings.LiveMode;

        AddHandler(KeyDownEvent, Window_KeyDown, RoutingStrategies.Tunnel);
        Opened += (_, _) => LoadInitial(openPath);
        SizeChanged += (_, e) => Toolbar.Classes.Set("narrow", e.NewSize.Width < 1180);
        Closing += OnClosing;
        Closed += (_, _) => { gone = true; presenting?.Close(); };
    }

    // ================= document =================

    static IHighlightingDefinition Highlighting
    {
        get
        {
            if (highlighting != null) return highlighting;
            using var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("KinemaCSharp.xshd")!;
            using var r = XmlReader.Create(s);
            return highlighting = HighlightingLoader.Load(r, HighlightingManager.Instance);
        }
    }

    const string NewCode = "// A new scene. Press F1 on any name for help, Ctrl+Space for suggestions.\n\nvar circle = new Circle(1.5, Blue).SetFill(Blue, 0.3);\nPlay(Create(circle));\nWait();\n";

    void LoadInitial(string? openPath)
    {
        try
        {
            if (openPath != null && File.Exists(openPath)) { LoadFile(Path.GetFullPath(openPath)); return; }
            if (settings.LastFile is { } last && File.Exists(last)) { LoadFile(last); return; }
            if (File.Exists(Settings.ScratchPath)) { LoadText(File.ReadAllText(Settings.ScratchPath), null); return; }
        }
        catch (Exception ex) { App.Log(ex); }
        LoadText(Examples.Get(Examples.All[0].Resource), null);
    }

    internal bool LoadFile(string path)
    {
        string text;
        try { text = File.ReadAllText(path); }
        catch (Exception ex) { SetStatus(Icons.AlertCircle, Look.Error, "Could not open the file: " + ex.Message); return false; }
        LoadText(text, path);
        settings.Touch(path); settings.LastFile = path;
        return true;
    }

    internal void LoadText(string text, string? path)
    {
        buildTimer.Stop(); scratchTimer.Stop();
        text = text.Replace("\r\n", "\n");
        if (path == null) KeepScratch(text); else if (filePath == null && shownText) SaveScratch();
        loading = true;
        filePath = path; dirty = false; firstBuild = true;
        OpenDocument(text);
        Editor.Document.UndoStack.ClearAll();
        loading = false; shownText = true;
        UpdateTitle();
        Editor.TextArea.ClearSelection(); Editor.ScrollToHome(); Editor.CaretOffset = 0;
        RequestBuild();
        if (path == null) { SaveScratch(); settings.LastFile = null; }
        if (!visual) Editor.TextArea.Focus();
    }
    bool shownText;

    /// <summary>The text as it would be saved, graph included.</summary>
    internal string FullText => graph == null ? Editor.Text : Kinema.Visual.SceneFile.Write(Editor.Text, graph, generated.Code);

    void OnCodeChanged()
    {
        if (loading) return;
        MarkChanged();
        UpdateCodeBar();
        if (LiveToggle.IsChecked == true) { buildTimer.Interval = TimeSpan.FromMilliseconds(350); buildTimer.Stop(); buildTimer.Start(); }
    }

    void MarkChanged()
    {
        if (!dirty) { dirty = true; UpdateTitle(); }
        if (filePath == null) { scratchTimer.Stop(); scratchTimer.Start(); }
    }

    void UpdateTitle()
    {
        var name = filePath != null ? Path.GetFileName(filePath) : "Untitled";
        FileTitle.Text = (dirty && filePath != null ? "● " : "") + name + (filePath != null ? "  —  " + Path.GetDirectoryName(filePath) : "  (kept automatically until you save)");
        Title = name + " — Kinema Studio";
    }

    void SaveScratch()
    {
        if (filePath != null) return;
        try { Directory.CreateDirectory(Settings.Folder); File.WriteAllText(Settings.ScratchPath, FullText); } catch (Exception ex) { App.Log(ex); }
    }

    /// <summary>There is one automatic file for unsaved work. Before it is reused, what is in it moves to the “earlier” folder.</summary>
    void KeepScratch(string replacement)
    {
        try
        {
            if (filePath == null && shownText) SaveScratch();
            if (!File.Exists(Settings.ScratchPath)) return;
            var old = File.ReadAllText(Settings.ScratchPath).Replace("\r\n", "\n");
            if (old == replacement || old == NewCode || old == NewGraph || Examples.All.Any(e => Examples.Get(e.Resource) == old)) return;
            Settings.KeepOld(old);
        }
        catch (Exception ex) { App.Log(ex); }
    }

    async Task<bool> Save(bool saveAs)
    {
        var target = filePath;
        if (target == null || saveAs)
        {
            target = await Dialogs.Save(this, "Save scene", filePath != null ? Path.GetDirectoryName(filePath) : null, filePath != null ? Path.GetFileName(filePath) : "scene.cs", "Kinema scene", "*.cs");
            if (target == null) return false;
        }
        return await SaveTo(target);
    }

    internal async Task<bool> SaveTo(string target)
    {
        try { File.WriteAllText(target, FullText.Replace("\n", Environment.NewLine)); }
        catch (Exception ex) { await Dialogs.Tell(this, "Could not save", ex.Message); return false; }
        filePath = target; dirty = false; settings.Touch(target); settings.LastFile = target; settings.Save();
        UpdateTitle();
        SetStatus(Icons.CheckCircle, Look.Ok, "Saved " + Path.GetFileName(target));
        return true;
    }

    /// <summary>Asks before throwing away unsaved changes to a saved file. Untitled work is kept in the “earlier” folder anyway.</summary>
    async Task<bool> ConfirmReplace()
    {
        if (!dirty || filePath == null) return true;
        if (asking) return false;
        asking = true;
        try { return await Dialogs.Ask(this, $"Save changes to {Path.GetFileName(filePath)}?", "You have changes that are not saved yet.", "Save", "Don't save", "Cancel") switch { 0 => await Save(false), 1 => true, _ => false }; }
        finally { asking = false; }
    }

    async void New_Click(object? sender, RoutedEventArgs e) { if (await ConfirmReplace()) LoadText(visual ? NewGraph : NewCode, null); }

    async void Open_Click(object? sender, RoutedEventArgs e)
    {
        if (!await ConfirmReplace()) return;
        if (await Dialogs.Open(this, "Open scene", filePath != null ? Path.GetDirectoryName(filePath) : null, "Kinema scene", "*.cs") is { } f) LoadFile(f);
    }

    async void Save_Click(object? sender, RoutedEventArgs e) => await Save(false);

    void Scenes_Click(object? sender, RoutedEventArgs e) => ScenesMenu().ShowAt(ScenesButton);

    internal MenuFlyout ScenesMenu()
    {
        var menu = new MenuFlyout { Placement = PlacementMode.BottomEdgeAlignedLeft };
        void Head(string t) { if (menu.Items.Count > 0) menu.Items.Add(new Separator()); menu.Items.Add(new MenuItem { Header = t, IsEnabled = false, FontSize = 11.5 }); }
        MenuItem Item(string t, string tip, Action open)
        {
            var i = new MenuItem { Header = new TextBlock { Text = t } }; ToolTip.SetTip(i, tip);
            i.Click += async (_, _) => { if (await ConfirmReplace()) open(); };
            return i;
        }
        foreach (var group in Examples.All.GroupBy(x => x.Visual))
        {
            Head(group.Key ? "Made with the visual editor" : "Written as code");
            foreach (var ex in group) menu.Items.Add(Item(ex.Title, ex.Description, () => LoadText(Examples.Get(ex.Resource), null)));
        }
        var recent = settings.RecentFiles.Where(File.Exists).Take(8).ToList();
        if (recent.Count > 0) { Head("Recent files"); foreach (var f in recent) menu.Items.Add(Item(Path.GetFileName(f), f, () => LoadFile(f))); }
        if (Directory.Exists(Settings.OldFolder) && new DirectoryInfo(Settings.OldFolder).GetFiles("*.cs").OrderByDescending(f => f.Name).Take(12).ToList() is { Count: > 0 } old)
        {
            menu.Items.Add(new Separator());
            var sub = new MenuItem { Header = "Earlier unsaved scenes" };
            foreach (var f in old) sub.Items.Add(Item(Path.GetFileNameWithoutExtension(f.Name).Replace("untitled ", ""), f.FullName, () => LoadText(File.ReadAllText(f.FullName), null)));
            menu.Items.Add(sub);
        }
        return menu;
    }

    // ================= building =================

    void RequestBuild()
    {
        buildTimer.Stop();
        builder.Request(Editor.Text);
        SetStatus(Icons.ProgressClock, Look.Dim, "Building…");
    }

    void Run_Click(object? sender, RoutedEventArgs e) { firstBuild = true; preview.Seek(0); RequestBuild(); }
    void Live_Click(object? sender, RoutedEventArgs e) { settings.LiveMode = LiveToggle.IsChecked == true; if (settings.LiveMode) RequestBuild(); }

    void OnBuilt(BuildOutcome o)
    {
        if (o.Version < shownVersion) return;
        shownVersion = o.Version;
        bool latest = o.Version == builder.LatestVersion;
        diagRenderer.Set(o.Compile.Diagnostics);
        var problems = o.Compile.Diagnostics.Select(d => new ProblemItem(d.IsError ? "error" : "warning", d.Message, d.Line, d.Column)).ToList();
        lineRenderer.ErrorLine = 0;

        if (!o.Compile.Success)
        {
            StaleBadge.IsVisible = hasGoodScene;
            if (!hasGoodScene) ShowEmpty("The preview appears as soon as the code has no errors.\nErrors are underlined in red and listed under Problems.", "");
            var errs = o.Compile.Diagnostics.Count(d => d.IsError);
            if (latest) SetStatus(Icons.AlertCircle, Look.Error, $"{errs} error{(errs == 1 ? "" : "s")} — fix {(errs == 1 ? "it" : "them")} and the preview updates automatically");
        }
        else if (o.Run is { } run)
        {
            if (run.Error != null) { problems.Insert(0, new ProblemItem("error", run.Error, run.ErrorLine, 1)); lineRenderer.ErrorLine = run.ErrorLine; }
            if (run.Scene != null) foreach (var (message, line) in run.Scene.Warnings) problems.Add(new ProblemItem("warning", message, line, 1));
            if (run.Scene != null && !run.TimedOut)
            {
                preview.SetScene(run.Scene, keepTime: !firstBuild);
                hasGoodScene = true;
                StaleBadge.IsVisible = false;
                if (run.Scene.Segments.Count == 0 && run.Scene.Mobjects.Count == 0) ShowEmpty("Nothing on screen yet.", visual ? "Connect a step to Start" : "Try  Play(Create(new Circle()));"); else EmptyHint.IsVisible = false;
                if (firstBuild) { firstBuild = false; preview.Seek(0); if (run.Scene.Duration > 0) preview.Play(); }
                if (latest)
                {
                    int steps = run.Scene.Segments.Count;
                    if (run.Error != null) SetStatus(Icons.Alert, Look.Warn, "The script stopped with an error — the preview shows everything up to that point");
                    else SetStatus(Icons.CheckCircle, Look.Ok, FormattableString.Invariant($"Built in {o.CompileTime.TotalMilliseconds + run.Elapsed.TotalMilliseconds:0} ms  ·  {steps} animation step{(steps == 1 ? "" : "s")}  ·  {run.Scene.Duration:0.##} s"));
                }
            }
            else if (latest) SetStatus(Icons.AlertCircle, Look.Error, run.Error ?? "The script did not finish");
        }
        ShowProblems(problems);
        UpdateTransport();
        Editor.TextArea.TextView.InvalidateLayer(KnownLayer.Background);
    }

    void ShowEmpty(string text, string hint) { EmptyText.Text = text; EmptyTry.Text = hint; EmptyTry.IsVisible = hint.Length > 0; EmptyHint.IsVisible = true; }

    void ShowRenderError(string msg)
    {
        var list = built.Where(p => p.Kind != "render").ToList();
        list.Insert(0, new ProblemItem("render", msg, 0, 1));
        ShowProblems(list);
        SetStatus(Icons.Alert, Look.Warn, "Drawing failed — see Problems");
    }

    internal sealed record ProblemItem(string Kind, string Message, int Line, int Column, string? Node = null);
    List<ProblemItem> built = new();
    internal List<ProblemItem> Problems => (ProblemsList.ItemsSource as List<ProblemItem>) ?? new();

    /// <summary>Lists what the build found, plus what the graph itself has to say in visual mode.</summary>
    void ShowProblems(List<ProblemItem> items)
    {
        built = items;
        var all = items;
        if (visual)
        {
            all = generated.Issues.Select(i => new ProblemItem(i.IsError ? "error" : "warning", i.Message, 0, 1, i.NodeId))
                .Concat(items.Select(p => p.Line > 0 && generated.NodesAt(p.Line) is { Count: > 0 } at ? p with { Node = at[^1] } : p)).ToList();
            NodeView.Canvas.SetIssues(all.Where(p => p.Node != null).Select(p => new Kinema.Visual.GraphIssue(p.Node!, p.Message, p.Kind != "warning")));
        }
        ProblemsList.ItemsSource = all;
        ProblemCount.Text = all.Count == 0 ? "— no problems" : $"— {all.Count}";
    }

    Control DrawProblem(ProblemItem p)
    {
        bool warn = p.Kind == "warning";
        var icon = Icons.Make(warn ? Icons.Alert : Icons.AlertCircle, 14, warn ? Look.Warn : Look.Error); icon.Margin = new Thickness(2, 2, 8, 0); icon.VerticalAlignment = VerticalAlignment.Top;
        var where = new TextBlock { Text = p.Node != null && NodeView.Canvas.Graph.Find(p.Node)?.Def is { } d ? d.Title : p.Line > 0 ? $"line {p.Line}" : "", Foreground = Look.Dim, Margin = new Thickness(10, 0, 4, 0) };
        DockPanel.SetDock(icon, Dock.Left); DockPanel.SetDock(where, Dock.Right);
        return new DockPanel { Children = { icon, where, new TextBlock { Text = p.Message, TextWrapping = TextWrapping.Wrap } } };
    }

    void OpenProblem()
    {
        if (ProblemsList.SelectedItem is not ProblemItem p) return;
        if (visual && p.Node != null) { NodeView.Canvas.Reveal(p.Node); NodeView.Canvas.Focus(); } else if (p.Line > 0) GoTo(p.Line, p.Column);
    }

    void GoTo(int line, int col)
    {
        if (visual && generated.NodesAt(line) is { Count: > 0 } at) { NodeView.Canvas.Reveal(at[0]); NodeView.Canvas.Focus(); return; }
        line = Math.Clamp(line, 1, Editor.Document.LineCount);
        var dl = Editor.Document.GetLineByNumber(line);
        Editor.CaretOffset = dl.Offset + Math.Clamp(col - 1, 0, dl.Length);
        Editor.ScrollToLine(line);
        Editor.TextArea.Focus();
    }

    // ================= status =================

    void SetStatus(string icon, IBrush brush, string text)
    {
        StatusIcon.Data = Icons.Get(icon); StatusIcon.Foreground = brush; StatusText.Text = text;
        StatusLinks.Children.Clear();
    }

    // ================= transport =================

    void UpdateTransport()
    {
        TimeText.Text = FormattableString.Invariant($"{preview.Time:0.00} / {preview.Duration:0.00} s");
        var line = preview.Duration > 0 && (preview.IsPlaying || preview.Time > 0) ? preview.CurrentLine : 0;
        lineRenderer.SetLine(line);
        if (visual) NodeView.Canvas.SetPlaying(line > 0 ? generated.NodesAt(line) : Array.Empty<string>());
        Timeline.InvalidateVisual();
    }

    void Play_Click(object? sender, RoutedEventArgs e) => preview.Toggle();
    void Restart_Click(object? sender, RoutedEventArgs e) => preview.Seek(0);
    void FrameBack_Click(object? sender, RoutedEventArgs e) => preview.Step(-1.0 / 60);
    void FrameForward_Click(object? sender, RoutedEventArgs e) => preview.Step(1.0 / 60);
    void PrevStep_Click(object? sender, RoutedEventArgs e) { if (preview.Scene is { } s) { preview.Pause(); preview.Seek(s.Segments.LastOrDefault(x => x.Start < preview.Time - 0.05)?.Start ?? 0); } }
    void NextStep_Click(object? sender, RoutedEventArgs e) { if (preview.Scene is { } s) { preview.Pause(); preview.Seek(s.Segments.FirstOrDefault(x => x.Start > preview.Time + 1e-6)?.Start ?? s.Duration); } }
    static readonly double[] Speeds = { 1, 2, 0.25, 0.5 };
    void Speed_Click(object? sender, RoutedEventArgs e)
    {
        var t = preview.Time;
        preview.Speed = Speeds[(Array.IndexOf(Speeds, preview.Speed) + 1) % Speeds.Length];
        SpeedText.Text = FormattableString.Invariant($"{preview.Speed}×");
        preview.Seek(t);
    }
    void Loop_Click(object? sender, RoutedEventArgs e) => preview.Loop = settings.Loop = LoopToggle.IsChecked == true;
    void Guides_Click(object? sender, RoutedEventArgs e) => preview.ShowGuides = GuidesToggle.IsChecked == true;

    // ================= presenting =================

    PresentationWindow? presenting;
    bool preparing, gone;
    internal PresentationWindow? Presenting => presenting;

    async void Present_Click(object? sender, RoutedEventArgs e) => await Present(null);

    /// <summary>Shows the scene full screen, step by step, from the beginning or from the step at a moment of the timeline.</summary>
    internal async Task Present(double? from)
    {
        if (presenting != null) { presenting.Activate(); return; }
        if (preparing) return;
        preparing = true;
        try
        {
            preview.Pause();
            SetStatus(Icons.ProgressClock, Look.Dim, "Preparing the presentation…");
            var code = Editor.Text;
            // a scene of its own, so editing during a talk can't disturb it
            var (c, run) = await Task.Run(() => ScriptCompiler.Build(code, TimeSpan.FromSeconds(30)));
            if (gone) return;
            if (!c.Success) { SetStatus(Icons.AlertCircle, Look.Error, "Fix the errors under Problems before presenting"); return; }
            if (run?.Scene is not { } scene || run.TimedOut) { SetStatus(Icons.AlertCircle, Look.Error, run?.Error ?? "The script did not finish"); return; }
            if (run.Error != null && await Dialogs.Ask(this, "The script stopped with an error", run.Error + "\n\nThe presentation would end there.", "Cancel", "Present anyway") != 1) { SetStatus(Icons.Alert, Look.Warn, run.Error); return; }
            if (scene.Segments.Count == 0 && scene.Mobjects.Count == 0 && !scene.HasStops) { SetStatus(Icons.InformationOutline, Look.Dim, "There is nothing to present yet"); return; }
            presenting = new PresentationWindow(scene, settings, this, from);
            presenting.Closed += (_, _) => { presenting = null; if (!gone) { SetStatus(Icons.CheckCircle, Look.Ok, "Presentation ended"); Activate(); } };
            SetStatus(Icons.Presentation, Look.Accent, scene.HasStops ? "Presenting" : "Presenting. The scene has no WaitForClick(), so it waits after every animation");
            presenting.Show();
        }
        catch (Exception ex) { App.Log(ex); presenting = null; SetStatus(Icons.AlertCircle, Look.Error, "Could not present: " + ex.Message); }
        finally { preparing = false; }
    }

    // ================= export =================

    async void Snapshot_Click(object? sender, RoutedEventArgs e)
    {
        double at = preview.Time;
        if (exportCts != null) return;
        if (await Dialogs.Save(this, "Save this frame", settings.ExportFolder, FormattableString.Invariant($"frame_{at:0.00}s.png"), "PNG image", "*.png") is { } f)
            await RunExport(new ExportOptions(f, ExportFormat.Png, settings.ExportWidth, settings.ExportHeight, 60, at));
    }

    async void Export_Click(object? sender, RoutedEventArgs e)
    {
        if (exportCts != null) { await Dialogs.Tell(this, "Already exporting", "Wait for the current export to finish, or cancel it in the status bar."); return; }
        var w = new ExportWindow(settings, filePath != null ? Path.GetFileNameWithoutExtension(filePath) : "animation", preview.Time);
        await w.ShowDialog(this);
        if (w.Result == null) return;
        settings.Save();
        await RunExport(w.Result);
    }

    internal async Task RunExport(ExportOptions o)
    {
        exportCts = new CancellationTokenSource();
        var ct = exportCts.Token;
        ExportPanel.IsVisible = true; ExportProgress.Value = 0; ExportText.Text = "Preparing…";
        var code = Editor.Text;
        var sw = Stopwatch.StartNew();
        // created here (on the UI thread) so progress callbacks are marshalled back to the UI
        var progress = new Progress<double>(p => { ExportProgress.Value = p; ExportText.Text = $"Exporting {Path.GetFileName(o.OutputPath)}  {p * 100:0}%"; });
        try
        {
            await Task.Run(() =>
            {
                // build a fresh scene so the export never fights with the live preview
                var (c, run) = ScriptCompiler.Build(code, TimeSpan.FromSeconds(30));
                if (!c.Success) throw new InvalidOperationException("The script has errors — fix them before exporting.");
                if (run?.Scene == null) throw new InvalidOperationException(run?.Error ?? "The script did not produce a scene.");
                Exporter.Export(run.Scene, o, progress, ct);
            }, ct);
            SetStatus(Icons.CheckCircle, Look.Ok, $"Exported {Path.GetFileName(o.OutputPath)} in {sw.Elapsed.TotalSeconds:0.0} s");
            void LinkTo(string text, Action act)
            {
                var t = new TextBlock { Text = text, Foreground = Look.Accent, FontSize = 12, Cursor = new Cursor(StandardCursorType.Hand) };
                t.PointerPressed += (_, _) => { try { act(); } catch (Exception ex) { SetStatus(Icons.AlertCircle, Look.Error, "Could not open it: " + ex.Message); } };
                StatusLinks.Children.Add(t);
            }
            LinkTo("Open", () => OpenOutside(o.OutputPath));
            LinkTo("Show in folder", () =>
            {
                if (OperatingSystem.IsWindows()) Process.Start("explorer.exe", o.Format == ExportFormat.PngSequence ? $"\"{o.OutputPath}\"" : $"/select,\"{o.OutputPath}\"");
                else OpenOutside(o.Format == ExportFormat.PngSequence ? o.OutputPath : Path.GetDirectoryName(o.OutputPath)!);
            });
        }
        catch (OperationCanceledException) { SetStatus(Icons.InformationOutline, Look.Dim, "Export cancelled"); }
        catch (Exception ex) { SetStatus(Icons.AlertCircle, Look.Error, "Export failed: " + ex.Message); }
        finally { ExportPanel.IsVisible = false; exportCts.Dispose(); exportCts = null; }
    }

    /// <summary>Opens a file or folder in whatever program the system uses for it.</summary>
    static void OpenOutside(string path)
    {
        if (OperatingSystem.IsWindows()) Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
        else Process.Start(new ProcessStartInfo(OperatingSystem.IsMacOS() ? "open" : "xdg-open") { ArgumentList = { path } });
    }

    void CancelExport_Click(object? sender, RoutedEventArgs e) => exportCts?.Cancel();

    // ================= manual / help =================

    void Manual_Click(object? sender, RoutedEventArgs e) { ShowManual(ManualToggle.IsChecked == true); if (!visual) settings.ShowManual = ManualToggle.IsChecked == true; }

    void ShowManual(bool show)
    {
        var (split, col) = (MainGrid.ColumnDefinitions[3], MainGrid.ColumnDefinitions[4]);
        if (!show && ManualHost.IsVisible && col.ActualWidth > 0) settings.ManualWidth = col.ActualWidth;
        ManualToggle.IsChecked = show;
        col.MinWidth = show ? 260 : 0;
        col.Width = new GridLength(show ? Math.Max(300, settings.ManualWidth) : 0); split.Width = new GridLength(show ? 5 : 0);
        ManualHost.IsVisible = ManualSplitter.IsVisible = show;
    }

    async Task ContextHelp()
    {
        ShowManual(true);
        if (visual && !Editor.TextArea.IsFocused) { manual.Navigate("visual"); return; }
        var sym = await intel.SymbolAtCaretAsync();
        if (sym != null)
        {
            if (sym is Microsoft.CodeAnalysis.IMethodSymbol { ReducedFrom: { } red }) sym = red;
            bool ctor = sym is Microsoft.CodeAnalysis.IMethodSymbol { MethodKind: Microsoft.CodeAnalysis.MethodKind.Constructor };
            var type = sym as Microsoft.CodeAnalysis.INamedTypeSymbol ?? sym.ContainingType;
            if (type?.ContainingNamespace?.Name == "Kinema")
            {
                if (type.Name.Contains('<')) { manual.ShowSymbol("MobjectExtensions", sym.Name); return; } // extension block (Animate)
                if (manual.ShowSymbol(type.Name, ReferenceEquals(type, sym) || ctor ? null : sym.Name)) return;
            }
        }
        // fall back to searching the word under the caret
        var word = WordAtCaret();
        if (word.Length > 0) manual.SearchFor(word); else manual.Navigate("home");
    }

    string WordAtCaret()
    {
        var doc = Editor.Document; int o = Editor.CaretOffset, s = o, e = o;
        while (s > 0 && (char.IsLetterOrDigit(doc.GetCharAt(s - 1)) || doc.GetCharAt(s - 1) == '_')) s--;
        while (e < doc.TextLength && (char.IsLetterOrDigit(doc.GetCharAt(e)) || doc.GetCharAt(e) == '_')) e++;
        return doc.GetText(s, e - s);
    }

    // ================= keys =================

    async void Window_KeyDown(object? sender, KeyEventArgs e)
    {
        var (ctrl, shift, plain) = (e.KeyModifiers == KeyModifiers.Control, e.KeyModifiers == (KeyModifiers.Control | KeyModifiers.Shift), e.KeyModifiers == KeyModifiers.None);
        var none = new RoutedEventArgs();
        Action? act = e.Key switch
        {
            Key.N when ctrl => () => New_Click(this, none),
            Key.O when ctrl => () => Open_Click(this, none),
            Key.S when ctrl => () => _ = Save(false),
            Key.S when shift => () => _ = Save(true),
            Key.E when ctrl => () => Export_Click(this, none),
            Key.F11 when plain => () => _ = Present(null),
            Key.F11 when e.KeyModifiers == KeyModifiers.Shift => () => _ = Present(preview.Time),
            Key.F5 when plain => () => Run_Click(this, none),
            Key.F6 when plain => preview.Toggle,
            Key.F7 when plain => () => preview.Step(-1.0 / 60),
            Key.F8 when plain => () => preview.Step(1.0 / 60),
            Key.F7 when ctrl => () => PrevStep_Click(this, none),
            Key.F8 when ctrl => () => NextStep_Click(this, none),
            Key.OemPlus or Key.Add when ctrl => () => Zoom(1),
            Key.OemMinus or Key.Subtract when ctrl => () => Zoom(-1),
            Key.D0 or Key.NumPad0 when ctrl => () => Zoom(0),
            _ => null,
        };
        if (act != null) { e.Handled = true; act(); return; }
        if (e.Key != Key.F1 || !plain) return;
        e.Handled = true;
        try { await ContextHelp(); } catch (Exception ex) { App.Log(ex); SetStatus(Icons.AlertCircle, Look.Error, "Help failed: " + ex.Message); }
    }

    void Editor_KeyDown(object? sender, KeyEventArgs e)
    {
        if (Editor.IsReadOnly) return;
        if (e.KeyModifiers == KeyModifiers.Alt && e.Key is (Key.Up or Key.Down)) { MoveLines(e.Key == Key.Up); e.Handled = true; return; }
        if (e.KeyModifiers != KeyModifiers.Control) return;
        // the key beside the right Shift has different names on different layouts
        if (e.Key is Key.OemQuestion or Key.Divide or Key.Oem7 or Key.K) { ToggleComment(); e.Handled = true; }
        else if (e.Key == Key.D) { var line = Editor.Document.GetLineByOffset(Editor.CaretOffset); Editor.Document.Insert(line.EndOffset, "\n" + Editor.Document.GetText(line)); e.Handled = true; }
    }

    /// <summary>First and last line of the selection, or the caret's line.</summary>
    (int first, int last) SelectedLines()
    {
        var doc = Editor.Document; var sel = Editor.TextArea.Selection;
        if (sel.IsEmpty) { int n = doc.GetLineByOffset(Editor.CaretOffset).LineNumber; return (n, n); }
        var s = sel.SurroundingSegment;
        return (doc.GetLineByOffset(s.Offset).LineNumber, doc.GetLineByOffset(Math.Max(s.Offset, s.EndOffset - 1)).LineNumber);
    }

    /// <summary>Moves the selected lines past the line above or below, and keeps them selected.</summary>
    void MoveLines(bool up)
    {
        var doc = Editor.Document; var (first, last) = SelectedLines();
        if (up ? first == 1 : last == doc.LineCount) return;
        var other = doc.GetLineByNumber(up ? first - 1 : last + 1);
        int start = doc.GetLineByNumber(first).Offset, end = doc.GetLineByNumber(last).EndOffset;
        string block = doc.GetText(start, end - start), line = doc.GetText(other);
        int caret = Editor.CaretOffset, from = Editor.SelectionStart, length = Editor.SelectionLength, by = up ? -(line.Length + 1) : line.Length + 1;
        if (up) doc.Replace(other.Offset, end - other.Offset, block + "\n" + line); else doc.Replace(start, other.EndOffset - start, line + "\n" + block);
        if (length > 0) { from = Math.Clamp(from + by, 0, doc.TextLength); Editor.Select(from, Math.Min(length, doc.TextLength - from)); }
        Editor.TextArea.Caret.Offset = Math.Clamp(caret + by, 0, doc.TextLength);
        Editor.TextArea.Caret.BringCaretToView();
    }

    void ToggleComment()
    {
        var doc = Editor.Document; var (first, last) = SelectedLines();
        var lines = Enumerable.Range(first, last - first + 1).Select(doc.GetLineByNumber).ToList();
        bool allCommented = lines.Where(l => doc.GetText(l).Trim().Length > 0).All(l => doc.GetText(l).TrimStart().StartsWith("//"));
        using (doc.RunUpdate())
            foreach (var l in lines)
            {
                var text = doc.GetText(l);
                if (text.Trim().Length == 0) continue;
                if (allCommented) { int at = text.IndexOf("//"); doc.Remove(l.Offset + at, text.Length > at + 2 && text[at + 2] == ' ' ? 3 : 2); }
                else doc.Insert(l.Offset + text.Length - text.TrimStart().Length, "// ");
            }
    }

    void Zoom(int dir) => Editor.FontSize = settings.FontSize = dir == 0 ? 14 : Math.Clamp(Editor.FontSize + dir, 9, 32);

    // ================= window state =================

    void RestoreWindow()
    {
        Width = settings.Width; Height = settings.Height;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        var screens = Screens?.All ?? Array.Empty<Avalonia.Platform.Screen>();
        if (!double.IsNaN(settings.Left) && !double.IsNaN(settings.Top))
        {
            var at = new PixelPoint((int)settings.Left, (int)settings.Top);
            if (screens.Any(s => s.WorkingArea.Contains(new PixelPoint(at.X + 80, at.Y + 20)))) { WindowStartupLocation = WindowStartupLocation.Manual; Position = at; }
        }
        // don't open larger than the screen
        if (screens.Count > 0 && (Screens!.Primary ?? screens[0]) is { } p) { Width = Math.Min(Width, Math.Max(MinWidth, p.WorkingArea.Width / p.Scaling)); Height = Math.Min(Height, Math.Max(MinHeight, p.WorkingArea.Height / p.Scaling - 32)); }
        if (settings.Maximized) WindowState = WindowState.Maximized;
        var cols = MainGrid.ColumnDefinitions;
        cols[0].Width = new GridLength(Math.Max(0.1, settings.EditorColumn), GridUnitType.Star); cols[2].Width = new GridLength(Math.Max(0.1, settings.PreviewColumn), GridUnitType.Star);
        cols[0].MinWidth = 280; cols[2].MinWidth = 320;
    }

    async void OnClosing(object? sender, WindowClosingEventArgs e)
    {
        if (!closing && dirty && filePath != null)
        {
            e.Cancel = true; // the answer comes later
            if (await ConfirmReplace()) { closing = true; Close(); }
            return;
        }
        if (filePath == null && shownText) SaveScratch();
        exportCts?.Cancel();
        settings.LastFile = filePath;
        settings.Maximized = WindowState == WindowState.Maximized;
        if (WindowState == WindowState.Normal) { settings.Left = Position.X; settings.Top = Position.Y; settings.Width = ClientSize.Width; settings.Height = ClientSize.Height; }
        RememberColumns();
        settings.Save();
    }
}
