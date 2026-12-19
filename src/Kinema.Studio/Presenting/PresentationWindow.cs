using System.Diagnostics;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform;
using Avalonia.Threading;

namespace Kinema.Studio.Presenting;

using Line = Avalonia.Controls.Shapes.Rectangle;

/// <summary>Shows a scene full screen, one step for each key press or click. This is what the audience sees.</summary>
public sealed class PresentationWindow : Window
{
    readonly Presentation show;
    readonly Settings settings;
    readonly Renderer renderer = new();
    readonly Image image = new() { Stretch = Stretch.Fill, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
    readonly SceneImage frame;
    readonly Border cover = new() { IsVisible = false, Background = Brushes.Black };
    readonly StackPanel end = new() { IsVisible = false, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
    readonly TextBlock counter = new() { VerticalAlignment = VerticalAlignment.Center, TextAlignment = TextAlignment.Center, MinWidth = 74, Foreground = Look.Text };
    readonly Border bar;
    readonly Stopwatch clock = new();
    readonly DispatcherTimer idle = new() { Interval = TimeSpan.FromSeconds(2.5) };
    readonly HashSet<Key> held = new();
    readonly IReadOnlyList<Screen> screens;
    int stageScreen;
    bool scheduled, closed, logged;
    string digits = "";
    Point? lastMouse;
    PresenterWindow? presenter;

    internal Presentation Playback => show;
    internal PresenterWindow? SpeakerView => presenter;
    internal bool IsCovered => cover.IsVisible;
    internal bool BarShown => bar.IsVisible;
    internal string Counter => digits.Length > 0 ? "Go to " + digits : show.Ended ? "End" : $"{show.Index + 1} / {show.Steps.Count}";

    public PresentationWindow(Scene scene, Settings settings, Window from, double? startAt = null)
    {
        this.settings = settings;
        show = new Presentation(scene);
        if (startAt is { } t) show.Start(show.StepAt(t));
        frame = new SceneImage(image);

        Title = "Kinema presentation"; Icon = from.Icon; MinWidth = 320; MinHeight = 180; Width = 1280; Height = 720;
        // the same colour around the picture on screens that aren't 16:9
        var c = scene.Background;
        Background = new SolidColorBrush(Avalonia.Media.Color.FromRgb((byte)(c.R * 255), (byte)(c.G * 255), (byte)(c.B * 255)));

        end.Children.Add(new TextBlock { Text = "End of presentation", FontSize = 20, Foreground = Look.Dim, HorizontalAlignment = HorizontalAlignment.Center });
        end.Children.Add(new TextBlock { Text = "Press a key or click to close", FontSize = 14, Foreground = Look.Dim, HorizontalAlignment = HorizontalAlignment.Center });

        bar = MakeBar();
        Content = new Panel { Background = Brushes.Transparent, Children = { image, cover, end, bar } };

        AddHandler(KeyDownEvent, (_, e) => KeyPressed(e), RoutingStrategies.Tunnel);
        AddHandler(KeyUpEvent, (_, e) => KeyReleased(e), RoutingStrategies.Tunnel);
        Deactivated += (_, _) => held.Clear();
        PointerPressed += OnClick;
        PointerMoved += (_, e) =>
        {
            // systems also report a move when a window appears under a mouse that is lying still
            var p = e.GetPosition(this); var before = lastMouse; lastMouse = p;
            if (before is { } b && Math.Abs(b.X - p.X) + Math.Abs(b.Y - p.Y) > 3) ShowBar();
        };
        idle.Tick += (_, _) => { if (!bar.IsPointerOver) HideBar(); };
        HideBar();

        // with a second screen the audience gets it, and the presenter view stays where Kinema is
        screens = from.Screens?.All ?? Array.Empty<Screen>();
        var own = from.Screens?.ScreenFromWindow(from);
        int home = Math.Max(0, screens.ToList().FindIndex(s => s.Equals(own)));
        bool notes = settings.PresenterView ?? screens.Count > 1;
        stageScreen = notes && screens.Count > 1 ? (home + 1) % screens.Count : home;
        PlaceOn(stageScreen);

        Opened += (_, _) =>
        {
            KeepAwake(true);
            WindowState = WindowState.FullScreen;
            if (notes) OpenPresenter();
            Activate(); Focus();
            clock.Restart(); Refresh();
        };
        SizeChanged += (_, _) => Refresh();
        Closed += (_, _) => { closed = true; idle.Stop(); KeepAwake(false); presenter?.Close(); renderer.Dispose(); };
    }

    // ---------------- picture ----------------

    internal void Redraw() => Refresh();
    /// <summary>Asks for a new frame. Nothing runs while the presentation waits.</summary>
    void Refresh()
    {
        if (closed) return;
        counter.Text = Counter;
        end.IsVisible = show.Ended;
        presenter?.Update();
        if (scheduled) return;
        scheduled = true;
        RequestAnimationFrame(_ => { scheduled = false; if (!closed) OnFrame(); });
    }

    void OnFrame()
    {
        // after a hitch it carries on from where it was, rather than skipping ahead
        show.Advance(Math.Min(clock.Elapsed.TotalSeconds, 0.1)); clock.Restart();
        presenter?.DrawNext(); // first, because it moves the scene's objects
        frame.Draw(ClientSize, RenderScaling, (canvas, w, h) => Paint(canvas, w, h, show.Show));
        presenter?.ShowCurrent(frame);
        if (show.IsPlaying) Refresh(); else presenter?.Update();
    }

    internal void Paint(SkiaSharp.SKCanvas canvas, int w, int h, Action pose)
    {
        if (show.Ended) { canvas.Clear(SkiaSharp.SKColors.Black); return; }
        try { pose(); renderer.Draw(show.Scene, canvas, w, h); }
        catch (Exception ex) { if (!logged) { logged = true; App.Log(ex); } }
    }

    // ---------------- control ----------------

    internal void Next()
    {
        if (cover.IsVisible) { Cover(null); return; }
        if (show.Ended) { Close(); return; }
        Do(show.Next);
    }
    internal void Back() => Do(show.Back);
    internal void Replay() => Do(() => show.Start(show.Index));
    internal void GoTo(int index) => Do(() => show.Start(index));
    void Do(Action a) { cover.IsVisible = false; a(); clock.Restart(); Refresh(); }

    /// <summary>Hides the picture behind black or white. The same colour again (or null) shows it.</summary>
    internal void Cover(IBrush? color)
    {
        bool same = cover.IsVisible && ReferenceEquals(cover.Background, color);
        cover.IsVisible = color != null && !same;
        if (color != null) cover.Background = color;
        Refresh();
    }

    void OnClick(object? sender, PointerPressedEventArgs e)
    {
        switch (e.GetCurrentPoint(this).Properties.PointerUpdateKind)
        {
            case PointerUpdateKind.LeftButtonPressed or PointerUpdateKind.XButton2Pressed: Next(); break;
            case PointerUpdateKind.RightButtonPressed or PointerUpdateKind.XButton1Pressed: Back(); break;
        }
    }

    /// <summary>Keys work the same in this window and in the presenter view.</summary>
    internal void KeyPressed(KeyEventArgs e)
    {
        if (e.KeyModifiers is not (KeyModifiers.None or KeyModifiers.Shift)) return;
        // holding a key down must not race through the steps
        if (!held.Add(e.Key)) { e.Handled = true; return; }
        int digit = e.Key is >= Key.D0 and <= Key.D9 ? e.Key - Key.D0 : e.Key is >= Key.NumPad0 and <= Key.NumPad9 ? e.Key - Key.NumPad0 : -1;
        if (digit >= 0) { if (digits.Length < 4) digits += digit; ShowBar(); Refresh(); e.Handled = true; return; }
        var typed = digits; digits = "";
        Action? act = e.Key switch
        {
            Key.Enter when typed.Length > 0 => () => GoTo(int.Parse(typed) - 1),
            Key.Escape when typed.Length > 0 => Refresh,
            Key.Space or Key.Enter or Key.Right or Key.Down or Key.PageDown or Key.N => Next,
            Key.Left or Key.Up or Key.PageUp or Key.Back => Back,
            Key.Home => () => GoTo(0),
            Key.End => () => Do(() => show.Finish(show.Steps.Count - 1)),
            Key.R => Replay,
            Key.B or Key.OemPeriod => () => Cover(Brushes.Black),
            Key.W => () => Cover(Brushes.White),
            Key.P or Key.S => TogglePresenter,
            Key.X => SwapScreens,
            Key.T => () => presenter?.ResetTimer(),
            Key.F => ToggleFullScreen,
            Key.Escape => Close,
            _ => null,
        };
        if (act != null) { e.Handled = true; act(); }
        else if (typed.Length > 0) Refresh();
    }
    internal void KeyReleased(KeyEventArgs e) => held.Remove(e.Key);

    // ---------------- bar ----------------

    Border MakeBar()
    {
        Button B(string icon, string tip, Action act) { var b = Look.ToolButton(icon, tip, act, 18); b.Focusable = false; ToolTip.SetPlacement(b, PlacementMode.Top); return b; }
        Line Gap() => new() { Width = 1, Fill = Look.PopupLine, Margin = new Thickness(6, 4) };
        var row = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Children =
            {
                B(Icons.ChevronLeft, "Back (← or right-click)", Back), counter, B(Icons.ChevronRight, "Next (Space, → or click)", Next), Gap(),
                B(Icons.Refresh, "Play this step again (R)", Replay), B(Icons.EyeOffOutline, "Black screen (B)", () => Cover(Brushes.Black)),
                B(Icons.Presentation, "Presenter view with notes (P)", TogglePresenter), B(Icons.Fullscreen, "Full screen or window (F)", ToggleFullScreen), Gap(),
                B(Icons.Close, "End the presentation (Esc)", Close),
            },
        };
        var box = Look.PopupFrame(row, 5);
        box.HorizontalAlignment = HorizontalAlignment.Center; box.VerticalAlignment = VerticalAlignment.Bottom; box.Margin = new Thickness(0, 0, 0, 24); box.Cursor = new Cursor(StandardCursorType.Arrow);
        box.PointerPressed += (_, e) => e.Handled = true; // a near miss isn't a click on the picture
        return box;
    }

    void ShowBar() { bar.IsVisible = true; Cursor = Cursor.Default; idle.Stop(); idle.Start(); }
    void HideBar() { bar.IsVisible = false; Cursor = new Cursor(StandardCursorType.None); idle.Stop(); if (digits.Length > 0) { digits = ""; Refresh(); } }

    // ---------------- windows ----------------

    void PlaceOn(int screen)
    {
        if (screen >= screens.Count) return;
        var s = screens[screen];
        WindowStartupLocation = WindowStartupLocation.Manual;
        double w = Math.Min(1280, s.WorkingArea.Width / s.Scaling * 0.8), h = w * 9 / 16;
        Width = w; Height = h;
        Position = new PixelPoint(s.WorkingArea.X + (int)((s.WorkingArea.Width - w * s.Scaling) / 2), s.WorkingArea.Y + (int)((s.WorkingArea.Height - h * s.Scaling) / 2));
    }

    void ToggleFullScreen() => WindowState = WindowState == WindowState.FullScreen ? WindowState.Normal : WindowState.FullScreen;

    internal void TogglePresenter()
    {
        if (presenter != null) { presenter.Close(); return; }
        OpenPresenter(); Activate();
        settings.PresenterView = true;
    }

    void OpenPresenter()
    {
        var p = presenter = new PresenterWindow(this, settings) { Icon = Icon };
        p.Closed += (_, _) =>
        {
            presenter = null; held.Clear();
            if (closed) return;
            settings.PresenterView = false;
            Activate();
        };
        // it fills a screen of its own, or sits in the middle of the only one
        if (screens.Count > 0) p.PlaceOn(screens[(stageScreen + screens.Count - 1) % screens.Count]);
        if (screens.Count > 1) p.WindowState = WindowState.Maximized;
        p.Show();
        Refresh();
    }

    /// <summary>Moves the picture to the next screen, and the presenter view to the one it came from.</summary>
    internal async void SwapScreens()
    {
        if (screens.Count < 2 || swapping) return;
        swapping = true;
        var old = screens[stageScreen]; var state = WindowState;
        stageScreen = (stageScreen + 1) % screens.Count;
        // window managers ignore a change that comes right after another, so each gets a moment
        WindowState = WindowState.Normal;
        if (presenter != null) presenter.WindowState = WindowState.Normal;
        await Task.Delay(150);
        if (!closed) { PlaceOn(stageScreen); presenter?.PlaceOn(old); }
        await Task.Delay(150);
        if (!closed) { WindowState = state; if (presenter != null) presenter.WindowState = WindowState.Maximized; Activate(); Refresh(); }
        swapping = false;
    }
    bool swapping;

    /// <summary>Stops the screen from turning off during a talk (Windows only).</summary>
    static void KeepAwake(bool on) { if (OperatingSystem.IsWindows()) SetThreadExecutionState(on ? 0x80000003 : 0x80000000); }
    [DllImport("kernel32.dll")] static extern uint SetThreadExecutionState(uint flags);
}
