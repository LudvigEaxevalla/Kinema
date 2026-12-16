using System.Diagnostics;
using Kinema.Scripting;

namespace Kinema.Studio;

public sealed record BuildOutcome(int Version, CompileResult Compile, RunResult? Run, TimeSpan CompileTime);

/// <summary>Compiles and runs the script in the background whenever asked, dropping stale requests.</summary>
public sealed class BuildService
{
    int requested, running;
    string? pending; int pendingVersion;
    readonly object gate = new();
    public event Action<BuildOutcome>? Completed;
    public static TimeSpan Timeout { get; set; } = TimeSpan.FromSeconds(8);

    public int Request(string code)
    {
        lock (gate)
        {
            var v = ++requested;
            pending = code; pendingVersion = v;
            if (running == 0) { running = 1; Task.Run(Loop); }
            return v;
        }
    }

    public int LatestVersion { get { lock (gate) return requested; } }

    void Loop()
    {
        while (true)
        {
            string code; int version;
            lock (gate)
            {
                if (pending == null) { running = 0; return; }
                code = pending; version = pendingVersion; pending = null;
            }
            var sw = Stopwatch.StartNew();
            CompileResult compile;
            try { compile = ScriptCompiler.Compile(code); }
            catch (Exception ex) { compile = new CompileResult { Success = false, Diagnostics = new[] { new ScriptDiagnostic(0, 0, 1, 1, "Compiler crashed: " + ex.Message, true, "KIN") } }; }
            var compileTime = sw.Elapsed;
            lock (gate) { if (pending != null && compile.Success) continue; } // newer code waiting: skip running this one
            RunResult? run = compile.Success ? ScriptCompiler.Run(compile, Timeout) : null;
            Completed?.Invoke(new BuildOutcome(version, compile, run, compileTime));
        }
    }
}
