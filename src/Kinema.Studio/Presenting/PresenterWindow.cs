using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform;
using Avalonia.Threading;

namespace Kinema.Studio.Presenting;

/// <summary>What the speaker sees: the picture, what comes next, the notes and the time.</summary>
public sealed class PresenterWindow : Window
{
    readonly PresentationWindow stage;
    readonly Settings settings;
    readonly Image now = new() { Stretch = Stretch.Uniform }, next = new() { Stretch = Stretch.Uniform };
    readonly SceneImage nextFrame;
    readonly Panel nextBox = new() { ClipToBounds = true, Background = Brushes.Black };
    readonly TextBlock timer = new() { FontSize = 30, FontWeight = FontWeight.SemiBold, Foreground = Look.Bright }, time = new() { FontSize = 30, Foreground = Look.Dim };
    readonly TextBlock counter = new() { FontSize = 18, Foreground = Look.Bright, VerticalAlignment = VerticalAlignment.Center, MinWidth = 90, TextAlignment = TextAlignment.Center };
    readonly TextBlock state = new() { Foreground = Look.Dim, Margin = new Thickness(12, 0), VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
    readonly TextBlock nothing = new() { Text = "End of presentation", Foreground = Look.Dim, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, IsVisible = false };
    readonly TextBlock notes = new() { TextWrapping = TextWrapping.Wrap };
    readonly ScrollViewer scroll;
    readonly Stopwatch elapsed = Stopwatch.StartNew();
    readonly DispatcherTimer tick = new() { Interval = TimeSpan.FromMilliseconds(250) };
    int shownStep = -1; Size drawnSize;

    internal string NotesText => notes.Text ?? "";
    internal string StateText => state.Text ?? "";
    internal bool HasNextPicture => nextFrame.Bitmap != null && next.IsVisible;

    internal PresenterWindow(PresentationWindow stage, Settings settings)
    {
        this.stage = stage; this.settings = settings;
        nextFrame = new SceneImage(next);
        Title = "Presenter view"; Width = 1100; Height = 680; MinWidth = 620; MinHeight = 400; Background = Look.Brush("#15161b");

        Button B(string icon, string tip, Action act, double size = 18) { var b = Look.ToolButton(icon, tip, act, size); b.Focusable = false; return b; }
        TextBlock Head(string t) { var h = new TextBlock { Text = t, Margin = new Thickness(0, 0, 0, 6) }; h.Classes.Add("section"); return h; }
        static T Docked<T>(T c, Dock d) where T : Control { DockPanel.SetDock(c, d); return c; }
        Border Framed(Control c) => new() { Background = Brushes.Black, BorderBrush = Look.Line, BorderThickness = new Thickness(1), Child = c };

        timer.Cursor = new Cursor(StandardCursorType.Hand);
        ToolTip.SetTip(timer, "Time since the start. Click to begin again from zero (T)");
        timer.PointerPressed += (_, _) => ResetTimer();
        var top = new DockPanel { Margin = new Thickness(0, 0, 0, 12), Children = { Docked(time, Dock.Right), Docked(timer, Dock.Left), new Panel() } };

        // the picture and its buttons
        var left = new StackPanel { Orientation = Orientation.Horizontal, Children = { B(Icons.ChevronLeft, "Back (←)", stage.Back, 26), counter, B(Icons.ChevronRight, "Next (Space or →)", stage.Next, 26) } };
        var right = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Children =
            {
                B(Icons.Refresh, "Play this step again (R)", stage.Replay), B(Icons.EyeOffOutline, "Black screen (B)", () => stage.Cover(Brushes.Black)),
                B(Icons.SwapHorizontal, "Swap screens (X)", stage.SwapScreens), B(Icons.Close, "End the presentation (Esc)", stage.Close),
            },
        };
        var controls = new DockPanel { Margin = new Thickness(0, 10, 0, 0), Children = { Docked(right, Dock.Right), Docked(left, Dock.Left), state } };
        var nowBox = Framed(now);
        nowBox.PointerPressed += (_, e) => { if (e.GetCurrentPoint(nowBox).Properties.IsLeftButtonPressed) stage.Next(); };
        var main = new DockPanel { Children = { Docked(controls, Dock.Bottom), nowBox } };

        // what comes next, and the notes
        nextBox.Children.Add(next); nextBox.Children.Add(nothing);
        nextBox.SizeChanged += (_, _) => stage.Redraw();
        scroll = new ScrollViewer { Content = notes, Padding = new Thickness(0, 0, 10, 0) };
        SetNotesSize(settings.NotesSize);
        var size = new StackPanel { Orientation = Orientation.Horizontal, Children = { B(Icons.Minus, "Smaller notes (−)", () => SetNotesSize(settings.NotesSize - 2), 12), B(Icons.Plus, "Larger notes (+)", () => SetNotesSize(settings.NotesSize + 2), 12) } };
        var notesHead = new DockPanel { Margin = new Thickness(0, 14, 0, 0), Children = { Docked(size, Dock.Right), Head("NOTES") } };
        var side = new Grid { RowDefinitions = new RowDefinitions("Auto,2*,Auto,3*"), Margin = new Thickness(18, 0, 0, 0) };
        foreach (var (c, r) in new (Control, int)[] { (Head("UP NEXT"), 0), (Framed(nextBox), 1), (notesHead, 2), (scroll, 3) }) { Grid.SetRow(c, r); side.Children.Add(c); }

        var body = new Grid { ColumnDefinitions = new ColumnDefinitions("8*,5*"), Children = { main, side } };
        Grid.SetColumn(side, 1);
        Content = new DockPanel { Margin = new Thickness(18, 12, 18, 14), Children = { Docked(top, Dock.Top), body } };

        AddHandler(KeyDownEvent, (_, e) =>
        {
            int by = e.Key is Key.OemPlus or Key.Add ? 2 : e.Key is Key.OemMinus or Key.Subtract ? -2 : 0;
            if (by != 0) { SetNotesSize(settings.NotesSize + by); e.Handled = true; } else stage.KeyPressed(e);
        }, RoutingStrategies.Tunnel);
        AddHandler(KeyUpEvent, (_, e) => stage.KeyReleased(e), RoutingStrategies.Tunnel);
        tick.Tick += (_, _) => Tick();
        Opened += (_, _) => { Tick(); tick.Start(); };
        Closed += (_, _) => tick.Stop();
    }

    void Tick()
    {
        var t = elapsed.Elapsed;
        timer.Text = t.ToString(t.TotalHours >= 1 ? @"h\:mm\:ss" : @"m\:ss");
        time.Text = DateTime.Now.ToString("t");
    }
    internal void ResetTimer() { elapsed.Restart(); Tick(); }

    void SetNotesSize(double size) { notes.FontSize = settings.NotesSize = Math.Clamp(size, 12, 48); notes.LineHeight = notes.FontSize * 1.45; }

    internal void PlaceOn(Screen s)
    {
        WindowStartupLocation = WindowStartupLocation.Manual;
        var a = s.WorkingArea; double w = Math.Min(1100, a.Width / s.Scaling * 0.9), h = Math.Min(680, a.Height / s.Scaling * 0.9);
        Width = w; Height = h;
        Position = new PixelPoint(a.X + (int)((a.Width - w * s.Scaling) / 2), a.Y + (int)((a.Height - h * s.Scaling) / 2));
    }

    internal void Update()
    {
        var show = stage.Playback;
        counter.Text = stage.Counter;
        state.Text = stage.IsCovered ? "The audience sees a blank screen" : show.Ended ? "" : !show.IsPlaying ? "Waiting for you" : show.Step.LoopFrom != null ? "Repeating until you move on" : "Playing…";
        var text = show.Ended ? "" : show.Step.Notes;
        notes.Text = text.Length > 0 ? text : "No notes for this step. Add them in the scene with Notes(\"…\").";
        notes.Foreground = text.Length > 0 ? Look.Bright : Look.Dim;
    }

    /// <summary>Shows the same picture as the audience sees.</summary>
    internal void ShowCurrent(SceneImage frame) { now.Source = frame.Bitmap; now.InvalidateVisual(); }

    /// <summary>Draws where the next step ends up, when that has changed.</summary>
    internal void DrawNext()
    {
        var show = stage.Playback; var room = nextBox.Bounds.Size;
        int step = show.Ended ? show.Steps.Count : show.Index + 1;
        if (room.Width < 1 || step == shownStep && drawnSize == room) return;
        if (step != shownStep) scroll.Offset = default;
        shownStep = step; drawnSize = room;
        bool any = step < show.Steps.Count;
        next.IsVisible = any; nothing.IsVisible = !any;
        if (any) nextFrame.Draw(room, RenderScaling, (canvas, w, h) => stage.Paint(canvas, w, h, () => show.Show(show.Steps[step])));
    }
}
