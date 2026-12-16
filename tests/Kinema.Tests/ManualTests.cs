using System.Text.RegularExpressions;
using Kinema.Scripting;

/// <summary>Every sample in the manual must compile and run, and every link must lead somewhere.</summary>
static class ManualTests
{
    public static void Run(Action<string, bool, string> check)
    {
        var folder = Path.Combine(VisualExamples.Folder, "..", "Manual");
        var pages = Directory.GetFiles(folder, "*.md").ToDictionary(f => Regex.Replace(Path.GetFileNameWithoutExtension(f), @"^\d+-", ""), f => File.ReadAllText(f).Replace("\r", ""));
        foreach (var (id, text) in pages)
        {
            var bad = new List<string>(); int n = 0;
            foreach (Match m in Regex.Matches(text, "```csharp\n(.*?)```", RegexOptions.Singleline))
            {
                n++;
                var (c, run) = ScriptCompiler.Build(m.Groups[1].Value, TimeSpan.FromSeconds(20));
                if (!c.Success || run?.Error != null) bad.Add($"sample {n}: " + (c.Diagnostics.FirstOrDefault(d => d.IsError)?.Message ?? run?.Error));
            }
            foreach (Match m in Regex.Matches(text, @"\]\(([a-z-]+)\)")) if (!pages.ContainsKey(m.Groups[1].Value) && m.Groups[1].Value is not ("api" or "home")) bad.Add("link to " + m.Groups[1].Value);
            check($"manual: {id} ({n} samples)", bad.Count == 0, string.Join("; ", bad));
        }
    }
}
