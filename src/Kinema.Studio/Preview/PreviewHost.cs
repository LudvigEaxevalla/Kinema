using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;
using Kinema.Scripting;
using SkiaSharp;

namespace Kinema.Studio;

using Vector = Avalonia.Vector;

/// <summary>Shows a scene in an Image, rendering with SkiaSharp straight into its bitmap, and handles playback.</summary>
public sealed class PreviewHost
{
    readonly Image image;
    readonly Control container;
    readonly Renderer renderer = new() { ShowGuides = false };
    WriteableBitmap? bitmap;
    Scene? scene;
    readonly Stopwatch clock = new();
    double playStartTime;
    bool dirty = true, scheduled;

    public PreviewHost(Image image, Control container)
    {
        this.image = image; this.container = container;
        container.SizeChanged += (_, _) => { bitmap = null; Invalidate(); };
        container.AttachedToVisualTree += (_, _) => { scheduled = false; Invalidate(); };
    }

    public Scene? Scene => scene;
    public double Time { get; private set; }
    public double Duration => scene?.Duration ?? 0;
    public bool IsPlaying { get; private set; }
    public bool Loop { get; set; } = true;
    public double Speed { get; set; } = 1;
    public bool ShowGuides { get => renderer.ShowGuides; set { renderer.ShowGuides = value; Invalidate(); } }
    public event Action? TimeChanged;
    public event Action<bool>? PlayingChanged;
    public event Action<string>? RenderError;

    public void SetScene(Scene? s, bool keepTime = true)
    {
        scene = s;
        if (!keepTime) Time = 0;
        if (scene != null && Time > scene.Duration) Time = scene.Duration;
        if (IsPlaying) { playStartTime = Time; clock.Restart(); }
        Invalidate();
    }

    public void Play()
    {
        if (scene == null) return;
        if (Time >= Duration - 1e-6) Time = 0;
        IsPlaying = true; playStartTime = Time; clock.Restart();
        PlayingChanged?.Invoke(true);
        Invalidate();
    }
    public void Pause() { if (!IsPlaying) return; IsPlaying = false; clock.Stop(); Invalidate(); PlayingChanged?.Invoke(false); }
    public void Toggle() { if (IsPlaying) Pause(); else Play(); }
    public void Seek(double t)
    {
        Time = Math.Clamp(t, 0, Duration);
        if (IsPlaying) { playStartTime = Time; clock.Restart(); }
        Invalidate(); TimeChanged?.Invoke();
    }
    public void Step(double seconds) { Pause(); Seek(Time + seconds); }

    /// <summary>Asks for a new frame. Nothing runs while the preview is idle.</summary>
    public void Invalidate() { dirty = true; Schedule(); }

    void Schedule()
    {
        if (scheduled || TopLevel.GetTopLevel(container) is not { } top) return;
        scheduled = true;
        top.RequestAnimationFrame(_ => { scheduled = false; OnFrame(); });
    }

    void OnFrame()
    {
        if (IsPlaying && scene != null)
        {
            var t = playStartTime + clock.Elapsed.TotalSeconds * Speed;
            if (t >= Duration)
            {
                if (Loop && Duration > 0) { t %= Math.Max(Duration, 1e-3); playStartTime = t; clock.Restart(); }
                else { t = Duration; Time = t; Pause(); }
            }
            Time = t; dirty = true;
            TimeChanged?.Invoke();
        }
        if (dirty) Render();
        if (IsPlaying) Schedule();
    }

    void Render()
    {
        dirty = false;
        var scale = TopLevel.GetTopLevel(container)?.RenderScaling ?? 1;
        double availW = Math.Max(16, container.Bounds.Width), availH = Math.Max(9, container.Bounds.Height);
        double w = availW, h = w * 9 / 16;
        if (h > availH) { h = availH; w = h * 16 / 9; }
        int pw = (int)Math.Clamp(w * scale, 16, 2560), ph = (int)Math.Clamp(h * scale, 9, 1440);
        if (bitmap == null || bitmap.PixelSize.Width != pw || bitmap.PixelSize.Height != ph)
        {
            bitmap = new WriteableBitmap(new PixelSize(pw, ph), new Vector(96, 96), PixelFormat.Bgra8888, AlphaFormat.Premul);
            image.Source = bitmap;
            image.Width = w; image.Height = h;
        }
        using (var fb = bitmap.Lock())
        {
            using var surface = SKSurface.Create(new SKImageInfo(pw, ph, SKColorType.Bgra8888, SKAlphaType.Premul), fb.Address, fb.RowBytes);
            if (scene == null) surface.Canvas.Clear(new SKColor(11, 13, 18));
            else
            {
                try { renderer.Render(scene, Time, surface.Canvas, pw, ph); }
                catch (Exception ex)
                {
                    var (msg, _) = ScriptCompiler.Describe(ex);
                    var text = "While drawing at " + Time.ToString("0.00") + " s: " + msg;
                    Dispatcher.UIThread.Post(() => { Pause(); RenderError?.Invoke(text); });
                }
            }
            surface.Canvas.Flush();
        }
        image.InvalidateVisual();
    }

    /// <summary>The line in the script that is animating right now (0 if none).</summary>
    public int CurrentLine => scene?.SegmentAt(Time)?.Line ?? 0;
}
