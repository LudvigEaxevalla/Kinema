// Self-checking tests for the engine and the code-intelligence layer. Run: dotnet run --project tests/Kinema.Tests
using Kinema;
using Kinema.Scripting;

if (args is ["examples"])
{
    foreach (var (file, make) in VisualExamples.All) { File.WriteAllText(Path.Combine(VisualExamples.Folder, file), VisualExamples.Text(make())); Console.WriteLine("Wrote " + file); }
    return 0;
}

int failed = 0, passed = 0;
void Check(string name, bool ok, string detail = "")
{
    if (ok) passed++; else failed++;
    Console.WriteLine($"{(ok ? "PASS" : "FAIL")}  {name}{(ok || detail == "" ? "" : "  — " + detail)}");
}

// ---------- code intelligence ----------
var ws = new ScriptWorkspace();
await ws.WarmUpAsync();

async Task<List<string>> Complete(string code, char? typed = null)
{
    var caret = code.IndexOf('|'); code = code.Remove(caret, 1);
    var doc = ws.Update(code);
    return (await ws.GetCompletionsAsync(doc, caret, typed)).Select(c => c.DisplayText).ToList();
}

var c1 = await Complete("var c = new Circle();\nc.|", '.');
Check("members after '.' on a Circle", c1.Contains("Shift<>") || c1.Contains("Shift"), string.Join(",", c1.Take(15)));
Check("Animate property is offered", c1.Contains("Animate"), string.Join(",", c1.Where(x => x.StartsWith("A"))));
Check("Circle-specific member offered", c1.Contains("PointAtAngle"));
var c2 = await Complete("Play(C|", 'C');
Check("global Api functions offered", c2.Contains("Create"), string.Join(",", c2.Take(10)));
var c3 = await Complete("var c = new Circle();\nPlay(c.Animate.|", '.');
Check("builder methods after .Animate.", c3.Contains("Shift") && c3.Contains("SetColor"));
var c4 = await Complete("var x = new |");
Check("types after 'new '", c4.Contains("Circle") && c4.Contains("MathTex"), string.Join(",", c4.Take(10)));
Check("nothing from namespaces that aren't in use", !(await Complete("Play(Write(Z|", 'Z')).Contains("ZLibStream"));
var c5 = await Complete("var e = Ease.|", '.');
Check("easing functions listed", c5.Contains("Smooth") && c5.Contains("Bounce"));

var sigCode = "Play(Create(new Circle(1.5, "; var sig = await ws.GetSignatureHelpAsync(ws.Update(sigCode), sigCode.Length);
Check("signature help inside new Circle(", sig != null && sig.Signatures.Any(s => s.Prefix.Contains("Circle")), sig == null ? "null" : string.Join(" | ", sig.Signatures.Select(s => s.Prefix + string.Join(", ", s.Parameters))));
Check("active parameter is the colour", sig != null && sig.Signatures[sig.ActiveSignature].ActiveParameter == 1, sig == null ? "" : sig.Signatures[sig.ActiveSignature].ActiveParameter.ToString());

var qiCode = "var c = new Circle(); Play(Create(c));"; var qi = await ws.GetQuickInfoAsync(ws.Update(qiCode), qiCode.IndexOf("Create") + 2);
Check("hover info shows docs", qi != null && qi.Contains("outline"), qi ?? "null");

var sym = await ws.GetSymbolAsync(ws.Update("var c = new Circle(); c.Shift(Up);"), "var c = new Circle(); c.Sh".Length);
Check("F1 symbol resolves extension method", sym?.Name == "Shift", sym?.ToDisplayString() ?? "null");

var api = ApiReference.Build();
Check("API reference has objects and animations", api.Any(t => t.Name == "Circle" && t.Category == "Objects") && api.Any(t => t.Name == "Api" && t.Members.Any(m => m.Name == "Play")), api.Count.ToString());

// ---------- compile + run ----------
var bad = ScriptCompiler.Compile("var c = new Circel();");
Check("compile error is reported with a line", !bad.Success && bad.Diagnostics.Any(d => d.IsError && d.Line == 1), string.Join("; ", bad.Diagnostics.Select(d => d.Message)));
Check("an empty script is an empty scene", ScriptCompiler.Build("// nothing yet\n", TimeSpan.FromSeconds(10)).run is { Error: null, Scene: not null });
var (cmp, run) = ScriptCompiler.Build("var c = new Circle();\nPlay(Create(c));\nobject o = null; o.ToString();", TimeSpan.FromSeconds(10));
Check("runtime error mapped to line 3", run?.ErrorLine == 3, run?.Error ?? "no error");
Check("partial scene kept after runtime error", run?.Scene?.Segments.Count == 1);
var (_, loop) = ScriptCompiler.Build("while (true) { }", TimeSpan.FromSeconds(2));
Check("endless loop times out", loop?.TimedOut == true);
var (_, many) = ScriptCompiler.Build("for (int i = 0; ; i++) Wait(0.01);", TimeSpan.FromSeconds(10));
Check("runaway Play/Wait loop is stopped", many?.Error?.Contains("endless loop") == true, many?.Error ?? "");

// ---------- engine determinism: seeking backwards gives identical frames ----------
var (_, det) = ScriptCompiler.Build("""
    var d = new Dot(Left * 3);
    var t = new ValueTracker(0);
    var l = Always(() => new Line(d.Center, (0, t.Value), Blue));
    Add(l);
    Play(d.Animate.Shift(Right * 6), t.Animate.SetValue(3));
    Play(Rotate(d, PI, Origin));
    """, TimeSpan.FromSeconds(10));
var s = det!.Scene!;
string Snap(double time) { s.Seek(time); return string.Join(";", s.DrawList().Select(m => m.Center.ToString())); }
var a1 = Snap(0.7); Snap(1.9); Snap(0.1); var a2 = Snap(0.7);
Check("seeking is deterministic", a1 == a2, $"{a1} vs {a2}");
Check("animated objects are added automatically, end state after Rotate", Snap(2).Contains("(-3, 0)") || Snap(2).Contains("(-3, -0)"), Snap(2));


// ---------- animations in a row inside a group ----------
var (_, nest) = ScriptCompiler.Build("""
    var a = new Dot(Left * 3); var b = new Circle(); var c = new Square().MoveTo(Right * 4);
    Add(a);
    Play(Together(Succession(a.Animate.Shift(Right * 2), a.Animate.Shift(Up * 2), Create(b), FadeOut(b)), Create(c).Duration(4)));
    Play(a.Animate.Shift(Down));
    """, TimeSpan.FromSeconds(10));
var ns = nest!.Scene!;
Vec2 DotAt(double time) { ns.Seek(time); return ns.DrawList()[0].Center; }
int Drawn(double time) { ns.Seek(time); return ns.DrawList().Count; }
Check("nested Succession continues from the previous step", nest.Error == null && (DotAt(1.999) - new Vec2(-1, 2)).Length < 0.01 && (DotAt(1) - new Vec2(-1, 0)).Length < 0.01, $"{DotAt(1)} {DotAt(1.999)} {nest.Error}");
Check("objects of later steps stay hidden until their turn", Drawn(1.5) == 2 && Drawn(2.5) == 3, $"{Drawn(1.5)} {Drawn(2.5)}");
Check("state after the group is the last step's result", (DotAt(5) - new Vec2(-1, 1)).Length < 0.01 && Drawn(5) == 2, $"{DotAt(5)} {Drawn(5)}");
var (_, fonts) = ScriptCompiler.Build("DefaultFont(\"No Such Font 123\");\nAdd(new Text(\"hi\"));", TimeSpan.FromSeconds(10));
Check("a missing font gives a warning with its line", fonts!.Error == null && fonts.Scene!.Warnings.Count == 1 && fonts.Scene.Warnings[0].Line == 1, string.Join(";", fonts.Scene!.Warnings));

EditingTests.Run(Check);
VisualTests.Run(Check);
PresentationTests.Run(Check);
ManualTests.Run(Check);

Console.WriteLine($"\n{passed} passed, {failed} failed");
return failed == 0 ? 0 : 1;
