using System.Reflection;
using System.Runtime.Loader;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

namespace Kinema.Scripting;

/// <summary>A compiler message mapped to the user's script.</summary>
public sealed record ScriptDiagnostic(int Start, int Length, int Line, int Column, string Message, bool IsError, string Id);

public sealed class CompileResult
{
    public bool Success { get; init; }
    public IReadOnlyList<ScriptDiagnostic> Diagnostics { get; init; } = Array.Empty<ScriptDiagnostic>();
    internal byte[]? Image { get; init; }
}

public sealed class RunResult
{
    public Scene? Scene { get; init; }
    public string? Error { get; init; }
    public int ErrorLine { get; init; }
    public TimeSpan Elapsed { get; init; }
    public bool TimedOut { get; init; }
}

/// <summary>Compiles Kinema scripts (C# top-level statements) and runs them to build a <see cref="Scene"/>.</summary>
public static class ScriptCompiler
{
    /// <summary>Imports every script gets automatically.</summary>
    public const string GlobalUsings =
        "global using System;\nglobal using System.Linq;\nglobal using System.Collections.Generic;\nglobal using Kinema;\nglobal using static Kinema.Api;\nglobal using Math = System.Math;\n";

    public static readonly CSharpParseOptions ParseOptions = new(LanguageVersion.Preview, DocumentationMode.Parse, SourceCodeKind.Regular);

    static readonly Lazy<IReadOnlyList<MetadataReference>> refs = new(BuildReferences);
    public static IReadOnlyList<MetadataReference> References => refs.Value;

    static IReadOnlyList<MetadataReference> BuildReferences()
    {
        var list = new List<MetadataReference>();
        var tpa = ((string?)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES") ?? "").Split(Path.PathSeparator);
        foreach (var path in tpa)
        {
            var name = Path.GetFileNameWithoutExtension(path);
            bool keep = name is "mscorlib" or "netstandard" or "System" or "System.Runtime" or "System.Private.CoreLib"
                || (name.StartsWith("System.") && !name.StartsWith("System.Windows") && !name.StartsWith("System.Xaml") && !name.StartsWith("System.Printing")
                    && !name.StartsWith("System.Private.") && !name.StartsWith("System.Drawing.Common") && !name.StartsWith("System.Design"));
            if (keep && File.Exists(path)) list.Add(WithDocs(path));
        }
        list.Add(WithDocs(typeof(Scene).Assembly.Location));
        return list;
    }

    static MetadataReference WithDocs(string path)
    {
        var xml = Path.ChangeExtension(path, ".xml");
        return File.Exists(xml) ? MetadataReference.CreateFromFile(path, documentation: XmlDocumentationProvider.CreateFromFile(xml)) : MetadataReference.CreateFromFile(path);
    }

    public static CSharpCompilationOptions CompilationOptions => new(OutputKind.ConsoleApplication,
        optimizationLevel: OptimizationLevel.Debug, allowUnsafe: false, nullableContextOptions: NullableContextOptions.Disable,
        specificDiagnosticOptions: new Dictionary<string, ReportDiagnostic> { ["CS1701"] = ReportDiagnostic.Suppress, ["CS1702"] = ReportDiagnostic.Suppress, ["CS8321"] = ReportDiagnostic.Suppress });

    public static CompileResult Compile(string code)
    {
        var tree = CSharpSyntaxTree.ParseText(SourceText.From(code, System.Text.Encoding.UTF8), ParseOptions, path: Api.ScriptFileName);
        // an empty script (or one with only comments or methods) is fine: it is an empty scene
        bool hasCode = tree.GetCompilationUnitRoot().Members.Any(m => m is Microsoft.CodeAnalysis.CSharp.Syntax.GlobalStatementSyntax);
        var usings = CSharpSyntaxTree.ParseText(SourceText.From(hasCode ? GlobalUsings : GlobalUsings + "{ }\n", System.Text.Encoding.UTF8), ParseOptions, path: "usings.cs");
        var comp = CSharpCompilation.Create("KinemaScript_" + Guid.NewGuid().ToString("N"), new[] { usings, tree }, References, CompilationOptions);

        using var pe = new MemoryStream();
        var emit = comp.Emit(pe, options: new Microsoft.CodeAnalysis.Emit.EmitOptions(debugInformationFormat: Microsoft.CodeAnalysis.Emit.DebugInformationFormat.Embedded));
        var diags = emit.Diagnostics
            .Where(d => d.Severity >= DiagnosticSeverity.Warning && d.Location.SourceTree == tree)
            .Select(d =>
            {
                var span = d.Location.SourceSpan; var pos = d.Location.GetLineSpan().StartLinePosition;
                return new ScriptDiagnostic(span.Start, span.Length, pos.Line + 1, pos.Character + 1, d.GetMessage(), d.Severity == DiagnosticSeverity.Error, d.Id);
            })
            .OrderBy(d => d.Start).ToList();
        // errors outside the user's file (should not happen) still block the build
        var otherErrors = emit.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error && d.Location.SourceTree != tree).ToList();
        foreach (var e in otherErrors) diags.Add(new ScriptDiagnostic(0, 0, 1, 1, e.GetMessage(), true, e.Id));
        return new CompileResult { Success = emit.Success, Diagnostics = diags, Image = emit.Success ? pe.ToArray() : null };
    }

    sealed class ScriptLoadContext() : AssemblyLoadContext("KinemaScript", isCollectible: true)
    {
        protected override Assembly? Load(AssemblyName name) => null; // fall back to the host (shares Kinema.Core)
    }

    /// <summary>Runs a compiled script on a worker thread and returns the finished scene. Scripts running longer than <paramref name="timeout"/> are abandoned.</summary>
    public static RunResult Run(CompileResult compiled, TimeSpan timeout)
    {
        if (!compiled.Success || compiled.Image == null) return new RunResult { Error = "The script has compile errors." };
        var scene = new Scene();
        Exception? error = null;
        var sw = System.Diagnostics.Stopwatch.StartNew();
        var alc = new ScriptLoadContext();
        var thread = new Thread(() =>
        {
            using var _ = scene.Activate();
            Api.ResetRandom();
            try
            {
                var asm = alc.LoadFromStream(new MemoryStream(compiled.Image));
                var entry = asm.EntryPoint ?? throw new InvalidOperationException("Script has no entry point.");
                entry.Invoke(null, entry.GetParameters().Length == 0 ? null : new object[] { Array.Empty<string>() });
            }
            catch (TargetInvocationException tie) { error = tie.InnerException ?? tie; }
            catch (Exception ex) { error = ex; }
            try { scene.Finish(); } catch (Exception ex) { error ??= ex; }
        }, 64 * 1024 * 1024) { IsBackground = true, Name = "Kinema script", CurrentCulture = System.Globalization.CultureInfo.InvariantCulture, CurrentUICulture = System.Globalization.CultureInfo.InvariantCulture };
        thread.Start();
        if (!thread.Join(timeout))
            return new RunResult { Error = $"The script took longer than {timeout.TotalSeconds:0} s to run and was stopped. Check for endless loops.", TimedOut = true, Elapsed = sw.Elapsed };
        sw.Stop();
        alc.Unload();
        if (error != null)
        {
            var (msg, line) = Describe(error);
            return new RunResult { Scene = scene, Error = msg, ErrorLine = line, Elapsed = sw.Elapsed };
        }
        return new RunResult { Scene = scene, Elapsed = sw.Elapsed };
    }

    /// <summary>A friendly message and the script line for a runtime exception.</summary>
    public static (string message, int line) Describe(Exception ex)
    {
        int line = 0;
        var st = new System.Diagnostics.StackTrace(ex, true);
        foreach (var f in st.GetFrames())
            if (f.GetFileName()?.EndsWith(Api.ScriptFileName, StringComparison.OrdinalIgnoreCase) == true) { line = f.GetFileLineNumber(); break; }
        var name = ex.GetType().Name.Replace("Exception", "");
        var msg = ex switch
        {
            NullReferenceException => "Something was null (not created yet?) — " + ex.Message,
            IndexOutOfRangeException or ArgumentOutOfRangeException => "Index out of range — " + ex.Message,
            _ => $"{name}: {ex.Message}",
        };
        return (line > 0 ? $"Line {line}: {msg}" : msg, line);
    }

    /// <summary>Compiles and runs in one go.</summary>
    public static (CompileResult compile, RunResult? run) Build(string code, TimeSpan timeout)
    {
        var c = Compile(code);
        return (c, c.Success ? Run(c, timeout) : null);
    }
}
