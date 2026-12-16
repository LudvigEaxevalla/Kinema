using System.Diagnostics;
using SkiaSharp;

namespace Kinema;

public enum ExportFormat { Mp4, Gif, WebM, PngSequence, Png }

/// <summary>Settings for exporting a scene.</summary>
public sealed record ExportOptions(string OutputPath, ExportFormat Format = ExportFormat.Mp4, int Width = 1920, int Height = 1080, int Fps = 60, double? StillTime = null, int Quality = 18);

/// <summary>Writes scenes to video files (via ffmpeg), GIFs, or PNG images.</summary>
public static class Exporter
{
    /// <summary>Path to ffmpeg, or null if not found. Set KINEMA_FFMPEG to override.</summary>
    public static string? FindFfmpeg()
    {
        var env = Environment.GetEnvironmentVariable("KINEMA_FFMPEG");
        if (!string.IsNullOrEmpty(env) && File.Exists(env)) return env;
        var exe = OperatingSystem.IsWindows() ? "ffmpeg.exe" : "ffmpeg";
        foreach (var dir in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator))
        {
            try { var p = Path.Combine(dir.Trim('"'), exe); if (File.Exists(p)) return p; } catch { }
        }
        var local = Path.Combine(AppContext.BaseDirectory, exe);
        return File.Exists(local) ? local : null;
    }

    /// <summary>Exports a freshly built scene. <paramref name="progress"/> receives 0–1.</summary>
    public static void Export(Scene scene, ExportOptions o, IProgress<double>? progress = null, CancellationToken cancel = default)
    {
        using var renderer = new Renderer();
        int w = o.Width & ~1, h = o.Height & ~1; // even sizes for video encoders
        if (o.Format == ExportFormat.Png)
        {
            using var bmp = renderer.RenderBitmap(scene, o.StillTime ?? scene.Duration, w, h);
            SavePng(bmp, o.OutputPath);
            progress?.Report(1);
            return;
        }
        int frames = Math.Max(1, (int)Math.Ceiling(scene.Duration * o.Fps) + 1);
        if (o.Format == ExportFormat.PngSequence)
        {
            Directory.CreateDirectory(o.OutputPath);
            for (int i = 0; i < frames; i++)
            {
                cancel.ThrowIfCancellationRequested();
                using var bmp = renderer.RenderBitmap(scene, i / (double)o.Fps, w, h);
                SavePng(bmp, Path.Combine(o.OutputPath, $"frame_{i:D5}.png"));
                progress?.Report((i + 1) / (double)frames);
            }
            return;
        }

        var ffmpeg = FindFfmpeg() ?? throw new InvalidOperationException("ffmpeg was not found. Install it (" + (OperatingSystem.IsWindows() ? "winget install ffmpeg" : "sudo apt install ffmpeg") + ") or set KINEMA_FFMPEG to its full path. PNG export works without it.");
        string codec = o.Format switch
        {
            ExportFormat.Mp4 => $"-c:v libx264 -preset medium -crf {o.Quality} -pix_fmt yuv420p -movflags +faststart",
            ExportFormat.WebM => $"-c:v libvpx-vp9 -b:v 0 -crf {o.Quality + 12} -pix_fmt yuv420p",
            _ => "-vf \"split[a][b];[a]palettegen=stats_mode=diff[p];[b][p]paletteuse=dither=sierra2_4a\" -loop 0",
        };
        var args = $"-y -loglevel error -f rawvideo -pix_fmt bgra -s {w}x{h} -r {o.Fps} -i - {codec} \"{o.OutputPath}\"";
        var psi = new ProcessStartInfo(ffmpeg, args) { RedirectStandardInput = true, RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true };
        using var proc = Process.Start(psi) ?? throw new InvalidOperationException("Could not start ffmpeg.");
        var errTask = proc.StandardError.ReadToEndAsync();
        using var surfaceBmp = new SKBitmap(new SKImageInfo(w, h, SKColorType.Bgra8888, SKAlphaType.Premul));
        using var canvas = new SKCanvas(surfaceBmp);
        var stdin = proc.StandardInput.BaseStream;
        try
        {
            for (int i = 0; i < frames; i++)
            {
                cancel.ThrowIfCancellationRequested();
                renderer.Render(scene, i / (double)o.Fps, canvas, w, h);
                canvas.Flush();
                stdin.Write(surfaceBmp.GetPixelSpan());
                progress?.Report((i + 1) / (double)frames);
            }
            stdin.Close();
            proc.WaitForExit();
        }
        catch (Exception) when (cancel.IsCancellationRequested)
        {
            try { proc.Kill(); } catch { }
            try { File.Delete(o.OutputPath); } catch { }
            throw new OperationCanceledException();
        }
        catch (IOException)
        {
            // ffmpeg quit early; fall through to report its error
        }
        proc.WaitForExit();
        if (proc.ExitCode != 0) throw new InvalidOperationException("ffmpeg failed: " + errTask.Result.Trim());
    }

    static void SavePng(SKBitmap bmp, string path)
    {
        using var img = SKImage.FromBitmap(bmp);
        using var data = img.Encode(SKEncodedImageFormat.Png, 100);
        using var fs = File.Create(path);
        data.SaveTo(fs);
    }
}
