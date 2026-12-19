using SkiaSharp;

namespace Kinema;

/// <summary>Draws a scene at a point in time onto a SkiaSharp canvas.</summary>
public sealed class Renderer : IDisposable
{
    readonly SKPaint fill = new() { IsAntialias = true, Style = SKPaintStyle.Fill };
    readonly SKPaint stroke = new() { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeCap = SKStrokeCap.Round, StrokeJoin = SKStrokeJoin.Round };
    readonly SKPath path = new();

    /// <summary>Draw a faint frame border and centre cross (preview only).</summary>
    public bool ShowGuides { get; set; }

    /// <summary>Seeks the scene to <paramref name="time"/> and draws it into a <paramref name="width"/>×<paramref name="height"/> pixel area.</summary>
    public void Render(Scene scene, double time, SKCanvas canvas, int width, int height)
    {
        scene.Seek(time);
        Draw(scene, canvas, width, height);
    }

    /// <summary>Draws the scene as its objects are now, without moving to a time first.</summary>
    public void Draw(Scene scene, SKCanvas canvas, int width, int height)
    {
        canvas.Clear(ToSk(scene.Background, 1));
        var cam = scene.Camera;
        var cb = cam.Bounds; var c = (cb.Min + cb.Max) / 2;
        double fw = Math.Max(1e-6, cb.Max.X - cb.Min.X), fh = Math.Max(1e-6, cb.Max.Y - cb.Min.Y);
        double scale = Math.Min(width / fw, height / fh);
        double ox = width / 2.0, oy = height / 2.0;
        double strokeScale = height / 1080.0 * (Scene.DefaultFrameWidth / fw);
        SKPoint P(Vec2 v) => new((float)(ox + (v.X - c.X) * scale), (float)(oy - (v.Y - c.Y) * scale));

        if (ShowGuides)
        {
            using var g = new SKPaint { Color = new SKColor(255, 255, 255, 18), Style = SKPaintStyle.Stroke, StrokeWidth = 1, IsAntialias = true };
            canvas.DrawLine(P(new Vec2(c.X, cb.Min.Y)), P(new Vec2(c.X, cb.Max.Y)), g);
            canvas.DrawLine(P(new Vec2(cb.Min.X, c.Y)), P(new Vec2(cb.Max.X, c.Y)), g);
        }

        foreach (var m in scene.DrawList())
        {
            if (m.Path.IsEmpty || m.Opacity <= 0) continue;
            bool doFill = m.FillOpacity > 0, doStroke = m.StrokeWidth > 0 && m.StrokeOpacity > 0;
            if (!doFill && !doStroke) continue;
            var geo = m.DrawFrom > 0 || m.DrawTo < 1 ? m.Path.Partial(m.DrawFrom, m.DrawTo) : m.Path;
            if (geo.IsEmpty) continue;
            path.Reset();
            path.FillType = SKPathFillType.Winding;
            foreach (var sp in geo.SubPaths)
            {
                var pts = sp.Points;
                path.MoveTo(P(pts[0]));
                for (int k = 1; k + 2 < pts.Length; k += 3) path.CubicTo(P(pts[k]), P(pts[k + 1]), P(pts[k + 2]));
                if (sp.Closed) path.Close();
            }
            if (doFill)
            {
                fill.Color = ToSk(m.FillColor, m.FillOpacity * m.Opacity);
                canvas.DrawPath(path, fill);
            }
            if (doStroke)
            {
                stroke.Color = ToSk(m.StrokeColor, m.StrokeOpacity * m.Opacity);
                stroke.StrokeWidth = (float)Math.Max(0.5, m.StrokeWidth * strokeScale);
                if (m.DashLength > 0)
                {
                    var d = (float)Math.Max(1, m.DashLength * scale);
                    using var fx = SKPathEffect.CreateDash(new[] { d, d * 0.8f }, 0);
                    stroke.PathEffect = fx;
                    canvas.DrawPath(path, stroke);
                    stroke.PathEffect = null;
                }
                else canvas.DrawPath(path, stroke);
            }
        }
    }

    /// <summary>Renders a single frame to a new bitmap.</summary>
    public SKBitmap RenderBitmap(Scene scene, double time, int width, int height)
    {
        var bmp = new SKBitmap(new SKImageInfo(width, height, SKColorType.Bgra8888, SKAlphaType.Premul));
        using var canvas = new SKCanvas(bmp);
        Render(scene, time, canvas, width, height);
        return bmp;
    }

    static SKColor ToSk(Color c, double alpha) =>
        new((byte)(Color.C(c.R) * 255), (byte)(Color.C(c.G) * 255), (byte)(Color.C(c.B) * 255), (byte)(Color.C(c.A * alpha) * 255));

    public void Dispose() { fill.Dispose(); stroke.Dispose(); path.Dispose(); }
}
