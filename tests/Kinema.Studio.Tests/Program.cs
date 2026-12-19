using System.Diagnostics;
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

// A settings folder of its own: the tests must never touch the user's.
var home = Path.Combine(Path.GetTempPath(), "kinema-ui-" + Guid.NewGuid().ToString("N")[..8]);
Environment.SetEnvironmentVariable("KINEMA_HOME", home);
Directory.CreateDirectory(home);
var shots = args.Length > 0 ? Path.GetFullPath(args[0]) : Path.Combine(home, "shots");
Directory.CreateDirectory(shots);

AppBuilder.Configure<App>().UseSkia().UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false }).WithInterFont().SetupWithoutStarting();

var t = new Ui(shots);
Tests.Run(t, home);
Console.WriteLine($"\n{t.Passed} passed, {t.Failed} failed. Screenshots: {shots}");
if (args.Length > 0) { try { Directory.Delete(home, true); } catch { } }
return t.Failed == 0 ? 0 : 1;

/// <summary>Types, clicks and looks at a window.</summary>
sealed class Ui(string shots)
{
    public int Passed, Failed;
    public Window Window = null!;

    public void Check(string name, bool ok, string? detail = null)
    {
        if (ok) Passed++; else Failed++;
        Console.WriteLine($"{(ok ? "  ok  " : " FAIL ")} {name}{(ok || detail == null ? "" : "\n        " + detail.Replace("\n", "\n        "))}");
    }
    public void Group(string name, Action body)
    {
        Console.WriteLine(name);
        try { body(); } catch (Exception ex) { Check(name + " ran to the end", false, ex.ToString()); }
    }

    public void Pump(int ms = 0)
    {
        var sw = Stopwatch.StartNew();
        do { Dispatcher.UIThread.RunJobs(); AvaloniaHeadlessPlatform.ForceRenderTimerTick(); Dispatcher.UIThread.RunJobs(); if (ms > 0) Thread.Sleep(5); } while (sw.ElapsedMilliseconds < ms);
    }
    public bool Until(Func<bool> done, int ms = 15000)
    {
        var sw = Stopwatch.StartNew();
        while (!done()) { if (sw.ElapsedMilliseconds > ms) return false; Pump(10); }
        return true;
    }

    public void Type(string text) { foreach (var c in text) { Window.KeyTextInput(c.ToString()); Pump(); } }
    public void Press(Key key, RawInputModifiers mods = RawInputModifiers.None, Window? w = null) { (w ?? Window).KeyPress(key, mods, PhysicalKey.None, null); if ((w ?? Window).IsVisible) (w ?? Window).KeyRelease(key, mods, PhysicalKey.None, null); Pump(); }
    public Point At(Visual v, Point p) => v.TranslatePoint(p, Window) ?? throw new InvalidOperationException("Not in the window.");
    public void Click(Visual v, Point? p = null, MouseButton button = MouseButton.Left, RawInputModifiers mods = RawInputModifiers.None)
    {
        var at = At(v, p ?? new Point(v.Bounds.Width / 2, v.Bounds.Height / 2));
        Window.MouseMove(at, mods); Window.MouseDown(at, button, mods); Window.MouseUp(at, button, mods); Pump();
    }
    public void Drag(Visual v, Point from, Point to, MouseButton button = MouseButton.Left, bool release = true)
    {
        Point a = At(v, from), b = At(v, to); var held = button == MouseButton.Left ? RawInputModifiers.LeftMouseButton : RawInputModifiers.RightMouseButton;
        Window.MouseMove(a); Window.MouseDown(a, button); Pump();
        for (int i = 1; i <= 8; i++) { Window.MouseMove(a + (b - a) * (i / 8.0), held); Pump(); }
        if (release) { Window.MouseUp(b, button); Pump(); }
    }
    public void Shot(string name, TopLevel? top = null)
    {
        Pump(30);
        using var f = (top ?? Window).CaptureRenderedFrame();
        f?.Save(Path.Combine(shots, name + ".png"));
    }
    /// <summary>Finds a control on screen, pop-ups included.</summary>
    public T? Find<T>(Func<T, bool>? match = null, Visual? inside = null) where T : Visual => (inside ?? Window).GetVisualDescendants().OfType<T>().FirstOrDefault(x => x.IsEffectivelyVisible && (match == null || match(x)));
    public Button? ButtonSaying(string text, Visual? inside = null) => Find<Button>(b => b.Content as string == text || b.GetVisualDescendants().OfType<TextBlock>().Any(x => x.Text == text), inside);
}
