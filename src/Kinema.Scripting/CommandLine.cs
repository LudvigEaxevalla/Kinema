using System.Diagnostics;

namespace Kinema.Scripting;

/// <summary>The command-line renderer: “check” and “render”. Used by the kinema command and, on Linux, by the one program that does both.</summary>
public static class CommandLine
{
    public static int Run(string[] args)
    {
        if (args.Length < 2 || args[0] is not ("render" or "check"))
        {
            Console.WriteLine("""
                Kinema command line
                  kinema check  <scene.cs>                      compile, run and list the timeline
                  kinema render <scene.cs> [options]            render a video or image
                    -o <path>          output file (default: <scene>.mp4)
                    --format <f>       mp4 | gif | webm | png | frames   (default from extension)
                    --res <WxH>        e.g. 1920x1080 (default), 1280x720
                    --fps <n>          frames per second (default 60, or FrameRate() in the script)
                    --at <seconds>     for png: which moment to capture (default: end)
                """);
            return args is [] or ["help" or "--help" or "-h"] ? 0 : 1;
        }

        var file = args[1];
        if (!File.Exists(file)) { Console.Error.WriteLine($"File not found: {file}"); return 1; }
        var code = File.ReadAllText(file);
        var sw = Stopwatch.StartNew();
        var compiled = ScriptCompiler.Compile(code);
        foreach (var d in compiled.Diagnostics)
            Console.Error.WriteLine($"{file}({d.Line},{d.Column}): {(d.IsError ? "error" : "warning")} {d.Id}: {d.Message}");
        if (!compiled.Success) return 2;
        Console.WriteLine($"Compiled in {sw.ElapsedMilliseconds} ms");
        var run = ScriptCompiler.Run(compiled, TimeSpan.FromSeconds(30));
        if (run.Error != null) Console.Error.WriteLine("Runtime error: " + run.Error);
        if (run.Scene == null) return 3;
        var scene = run.Scene;
        foreach (var (message, line) in scene.Warnings) Console.Error.WriteLine($"{file}({line}): warning: {message}");
        Console.WriteLine($"Built scene in {run.Elapsed.TotalMilliseconds:0} ms: {scene.Segments.Count} segments, {scene.Duration:0.##} s");

        if (args[0] == "check")
        {
            var stops = new Queue<(double Time, bool Loops, int Line)>(scene.Stops);
            void Stops(double until) { while (stops.Count > 0 && stops.Peek().Time <= until) { var p = stops.Dequeue(); Console.WriteLine($"  {p.Time,6:0.00}s          line {p.Line,-4} {(p.Loops ? "-- repeats until a click --" : "-- waits for a click --")}"); } }
            foreach (var s in scene.Segments) { Stops(s.Start); Console.WriteLine($"  {s.Start,6:0.00}s  +{s.Duration:0.00}s  line {s.Line,-4} {s.Label}"); }
            Stops(double.MaxValue);
            return run.Error == null ? 0 : 3;
        }

        string? Opt(string name) { var i = Array.IndexOf(args, name); return i >= 0 && i + 1 < args.Length ? args[i + 1] : null; }
        var output = Opt("-o") ?? Path.ChangeExtension(file, ".mp4");
        var fmtName = Opt("--format") ?? Path.GetExtension(output).TrimStart('.').ToLowerInvariant();
        var format = fmtName switch { "gif" => ExportFormat.Gif, "webm" => ExportFormat.WebM, "png" => ExportFormat.Png, "frames" => ExportFormat.PngSequence, _ => ExportFormat.Mp4 };
        var res = (Opt("--res") ?? "1920x1080").Split('x');
        int fps = int.TryParse(Opt("--fps"), out var f) ? f : scene.FrameRate;
        double? at = double.TryParse(Opt("--at"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var t) ? t : null;
        var opts = new ExportOptions(Path.GetFullPath(output), format, int.Parse(res[0]), int.Parse(res[1]), fps, at);
        sw.Restart();
        int lastPct = -1;
        Exporter.Export(scene, opts, new Direct(p => { var pct = (int)(p * 100); if (pct / 10 != lastPct / 10) { lastPct = pct; Console.Write($"\r{pct}%   "); } }));
        Console.WriteLine($"\rWrote {opts.OutputPath} in {sw.Elapsed.TotalSeconds:0.0} s");
        return 0;
    }

    /// <summary>Reports at once. Progress&lt;T&gt; reports from another thread, which can print after the last line.</summary>
    sealed class Direct(Action<double> report) : IProgress<double> { public void Report(double value) => report(value); }
}
