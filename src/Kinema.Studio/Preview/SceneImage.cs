using Avalonia;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using SkiaSharp;

namespace Kinema.Studio;

using Vector = Avalonia.Vector;

/// <summary>A 16:9 picture that SkiaSharp draws straight into, as large as fits the space it is given.</summary>
public sealed class SceneImage(Image image)
{
    public WriteableBitmap? Bitmap { get; private set; }

    public void Draw(Size space, double scaling, Action<SKCanvas, int, int> paint)
    {
        double w = Math.Max(16, space.Width), availH = Math.Max(9, space.Height), h = w * 9 / 16;
        if (h > availH) { h = availH; w = h * 16 / 9; }
        int pw = (int)Math.Clamp(w * scaling, 16, 2560), ph = (int)Math.Clamp(h * scaling, 9, 1440);
        if (Bitmap == null || Bitmap.PixelSize.Width != pw || Bitmap.PixelSize.Height != ph)
            Bitmap = new WriteableBitmap(new PixelSize(pw, ph), new Vector(96, 96), PixelFormat.Bgra8888, AlphaFormat.Premul);
        image.Source = Bitmap; image.Width = w; image.Height = h;
        using (var fb = Bitmap.Lock())
        {
            using var surface = SKSurface.Create(new SKImageInfo(pw, ph, SKColorType.Bgra8888, SKAlphaType.Premul), fb.Address, fb.RowBytes);
            paint(surface.Canvas, pw, ph);
            surface.Canvas.Flush();
        }
        image.InvalidateVisual();
    }
}
