using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;

namespace Kinema.Studio;

/// <summary>Draws the recorded Play/Wait segments as blocks with a draggable playhead.</summary>
public sealed class TimelineBar : Control
{
    PreviewHost? host;
    bool dragging;
    TimelineSegment? hover;
    static readonly IBrush Bg = Look.Panel, SegPlay = Look.Brush("#2a4b5a"), SegPlayHover = Look.Brush("#356275"), SegWait = Look.Brush("#2a2c34"), SegActive = Look.Brush("#3f7f96"), TextBrush = Look.Brush("#d8dce4"), DimText = Look.Brush("#808590");
    static readonly IPen HeadPen = new Pen(Look.Playing, 2).ToImmutable(), TickPen = new Pen(Look.Brush("#3a3d47"), 1).ToImmutable();
    static readonly IBrush StopBrush = Look.Brush("#c792ea");
    static readonly IPen StopPen = new Pen(StopBrush, 1.5).ToImmutable();
    static readonly Typeface Face = new(Look.Ui);

    public TimelineBar() { ClipToBounds = true; ToolTip.SetShowDelay(this, 300); }

    /// <summary>Raised when a segment is double-clicked (jump to its line).</summary>
    public event Action<TimelineSegment>? SegmentActivated;

    public void Attach(PreviewHost h) { host = h; h.TimeChanged += InvalidateVisual; }

    double Scale => host == null || host.Duration <= 0 ? 1 : Math.Max(1, Bounds.Width - 16) / host.Duration;
    double X(double t) => 8 + t * Scale;
    double T(double x) => (x - 8) / Scale;

    static FormattedText Write(string s, double size, IBrush brush) => new(s, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Face, size, brush);

    public override void Render(DrawingContext dc)
    {
        dc.DrawRectangle(Bg, null, new Rect(Bounds.Size));
        if (host?.Scene is not { } scene) return;
        double top = 18, h = Math.Max(4, Bounds.Height - top - 6);
        // second ticks, as many as fit
        double dur = Math.Max(scene.Duration, 1e-3);
        double step = new[] { 1.0, 2, 5, 10, 30, 60, 300 }.FirstOrDefault(s => s * Scale >= 34, 600);
        for (double t = 0; t <= dur + 1e-6; t += step)
        {
            var x = X(t);
            dc.DrawLine(TickPen, new Point(x, 12), new Point(x, top - 2));
            dc.DrawText(Write(t.ToString("0", CultureInfo.InvariantCulture) + "s", 9.5, DimText), new Point(x + 2, 0));
        }
        var current = scene.SegmentAt(host.Time);
        foreach (var s in scene.Segments)
        {
            var r = new Rect(X(s.Start) + 1, top, Math.Max(1, s.Duration * Scale - 2), h);
            var brush = ReferenceEquals(s, current) ? SegActive : s.Label == "Wait" ? SegWait : ReferenceEquals(s, hover) ? SegPlayHover : SegPlay;
            dc.DrawRectangle(brush, null, r, 3, 3);
            if (r.Width <= 24) continue;
            var ft = Write(s.Label, 11, s.Label == "Wait" && !ReferenceEquals(s, current) ? DimText : TextBrush);
            ft.MaxTextWidth = Math.Max(1, r.Width - 8); ft.MaxLineCount = 1; ft.Trimming = TextTrimming.CharacterEllipsis;
            dc.DrawText(ft, new Point(r.X + 4, r.Y + (r.Height - ft.Height) / 2));
        }
        // flags where a presentation waits
        foreach (var (time, loops, _) in scene.Stops)
        {
            var x = X(time);
            dc.DrawLine(StopPen, new Point(x, 5), new Point(x, Bounds.Height - 4));
            if (loops) dc.DrawEllipse(null, StopPen, new Point(x - 5, 8), 3, 3);
            else dc.DrawGeometry(StopBrush, null, new PolylineGeometry(new[] { new Point(x, 4), new Point(x - 8, 8), new Point(x, 12) }, true));
        }
        var hx = X(host.Time);
        dc.DrawLine(HeadPen, new Point(hx, 4), new Point(hx, Bounds.Height));
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (host == null) return;
        var p = e.GetPosition(this);
        if (e.ClickCount == 2 && Hit(p) is { } s) { SegmentActivated?.Invoke(s); return; }
        dragging = true; e.Pointer.Capture(this); host.Pause(); host.Seek(T(p.X));
    }
    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        var p = e.GetPosition(this);
        if (dragging && host != null) host.Seek(T(p.X));
        var h = Hit(p); var flag = StopAt(p);
        if (ReferenceEquals(h, hover) && flag == hoverStop) return;
        hover = h; hoverStop = flag;
        ToolTip.SetTip(this, flag is { } f ? (f.Loops ? "A presentation repeats this part until you move on" : "A presentation waits here for a key or click") + (f.Line > 0 ? $"  ·  line {f.Line}" : "") : h == null ? null : $"{h.Label}\n{h.Start:0.00}s – {h.End:0.00}s" + (h.Line > 0 ? $"  ·  line {h.Line}\nDouble-click to jump there" : ""));
        InvalidateVisual();
    }
    protected override void OnPointerReleased(PointerReleasedEventArgs e) { base.OnPointerReleased(e); dragging = false; e.Pointer.Capture(null); }
    protected override void OnPointerExited(PointerEventArgs e) { base.OnPointerExited(e); hoverStop = null; if (hover != null) { hover = null; InvalidateVisual(); } }

    (double Time, bool Loops, int Line)? hoverStop;
    (double Time, bool Loops, int Line)? StopAt(Point p)
    {
        if (host?.Scene is not { } scene || p.Y >= 18) return null;
        foreach (var s in scene.Stops) if (p.X >= X(s.Time) - 10 && p.X <= X(s.Time) + 4) return s;
        return null;
    }

    TimelineSegment? Hit(Point p)
    {
        if (host?.Scene is not { } scene || p.Y < 18) return null;
        var t = T(p.X);
        return scene.Segments.FirstOrDefault(s => t >= s.Start && t < s.End);
    }
}
