using System.Text.Json;

namespace Kinema.Studio;

public sealed class Settings
{
    public string? LastFile { get; set; }
    public double FontSize { get; set; } = 14;
    public bool LiveMode { get; set; } = true;
    public bool ShowManual { get; set; } = true;
    public bool Loop { get; set; } = true;
    public double Left { get; set; } = double.NaN;
    public double Top { get; set; } = double.NaN;
    public double Width { get; set; } = 1500;
    public double Height { get; set; } = 900;
    public bool Maximized { get; set; }
    public double EditorColumn { get; set; } = 1.0;
    public double PreviewColumn { get; set; } = 1.15;
    public double ManualWidth { get; set; } = 400;
    public string ExportFolder { get; set; } = DefaultExportFolder;
    public int ExportWidth { get; set; } = 1920;
    public int ExportHeight { get; set; } = 1080;
    public int ExportFps { get; set; } = 60;
    public string ExportFormat { get; set; } = "Mp4";
    /// <summary>Font of the code editor; empty means the one that ships with Kinema.</summary>
    public string EditorFont { get; set; } = "";
    /// <summary>Fonts picked lately for text in animations.</summary>
    public List<string> RecentFonts { get; set; } = new();
    /// <summary>Whether presenting opens the presenter view. Until that is chosen: when there is a second screen.</summary>
    public bool? PresenterView { get; set; }
    /// <summary>Text size of the speaker notes.</summary>
    public double NotesSize { get; set; } = 20;
    /// <summary>How much of the editor side the node graph takes in visual mode (the generated code gets the rest).</summary>
    public double GraphShare { get; set; } = 0.68;
    public List<string> RecentFiles { get; set; } = new();

    /// <summary>Where settings live. KINEMA_HOME overrides it, which tests use to stay away from real settings.</summary>
    public static string Folder => Environment.GetEnvironmentVariable("KINEMA_HOME") is { Length: > 0 } home ? home : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData, Environment.SpecialFolderOption.DoNotVerify), "Kinema");
    static string DefaultExportFolder => new[] { Environment.SpecialFolder.MyVideos, Environment.SpecialFolder.UserProfile }.Select(f => Environment.GetFolderPath(f)).FirstOrDefault(p => p.Length > 0 && Directory.Exists(p)) ?? Environment.CurrentDirectory;
    // Left and Top start out as NaN, which plain JSON can't hold
    static readonly JsonSerializerOptions Json = new() { WriteIndented = true, NumberHandling = System.Text.Json.Serialization.JsonNumberHandling.AllowNamedFloatingPointLiterals };
    static string FilePath => Path.Combine(Folder, "settings.json");
    /// <summary>Where unsaved work is kept between sessions.</summary>
    public static string ScratchPath => Path.Combine(Folder, "untitled.cs");

    /// <summary>Keeps a copy of an unsaved scene before something replaces it.</summary>
    public static void KeepOld(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        try
        {
            Directory.CreateDirectory(OldFolder);
            var files = new DirectoryInfo(OldFolder).GetFiles("*.cs").OrderByDescending(f => f.Name).ToList();
            if (files.Count > 0 && File.ReadAllText(files[0].FullName) == text) return;
            File.WriteAllText(Path.Combine(OldFolder, $"untitled {DateTime.Now:yyyy-MM-dd HH.mm.ss}.cs"), text);
            foreach (var f in files.Skip(19)) f.Delete();
        }
        catch { }
    }
    public static string OldFolder => Path.Combine(Folder, "earlier");

    public static Settings Load()
    {
        try { if (File.Exists(FilePath)) return JsonSerializer.Deserialize<Settings>(File.ReadAllText(FilePath), Json) ?? new(); } catch { }
        return new Settings();
    }
    public void Save()
    {
        try { Directory.CreateDirectory(Folder); File.WriteAllText(FilePath, JsonSerializer.Serialize(this, Json)); } catch { }
    }
    public void Touch(string file)
    {
        RecentFiles.Remove(file); RecentFiles.Insert(0, file);
        if (RecentFiles.Count > 10) RecentFiles.RemoveRange(10, RecentFiles.Count - 10);
    }
}
