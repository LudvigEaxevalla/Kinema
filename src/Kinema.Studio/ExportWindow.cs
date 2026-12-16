using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;

namespace Kinema.Studio;

/// <summary>Chooses format, size and destination for an export.</summary>
public sealed class ExportWindow : Window
{
    readonly Settings settings;
    readonly ComboBox format = new() { HorizontalAlignment = HorizontalAlignment.Stretch }, res = new() { HorizontalAlignment = HorizontalAlignment.Stretch }, fps = new() { HorizontalAlignment = HorizontalAlignment.Stretch }, quality = new() { HorizontalAlignment = HorizontalAlignment.Stretch };
    readonly TextBox path = new() { MinWidth = 360, VerticalContentAlignment = VerticalAlignment.Center };
    readonly TextBlock note = new() { TextWrapping = TextWrapping.Wrap, Foreground = Look.Dim, Margin = new Thickness(0, 10, 0, 0), MaxWidth = 500 };
    readonly string baseName; readonly double currentTime;
    readonly bool hasFfmpeg = Exporter.FindFfmpeg() != null;
    public ExportOptions? Result { get; private set; }

    static readonly (string label, ExportFormat f, string ext)[] Formats =
    {
        ("MP4 video (H.264)", ExportFormat.Mp4, ".mp4"), ("GIF animation", ExportFormat.Gif, ".gif"), ("WebM video (VP9)", ExportFormat.WebM, ".webm"),
        ("PNG image sequence", ExportFormat.PngSequence, ""), ("PNG image of the current frame", ExportFormat.Png, ".png"),
    };
    static readonly (string label, int w, int h)[] Sizes = { ("480p  (854×480)", 854, 480), ("720p  (1280×720)", 1280, 720), ("1080p (1920×1080)", 1920, 1080), ("1440p (2560×1440)", 2560, 1440), ("4K    (3840×2160)", 3840, 2160) };
    static readonly int[] Rates = { 24, 30, 60 };

    public ExportWindow(Settings settings, string baseName, double currentTime)
    {
        this.settings = settings; this.baseName = baseName; this.currentTime = currentTime;
        Title = "Export"; SizeToContent = SizeToContent.WidthAndHeight; CanResize = false; ShowInTaskbar = false; WindowStartupLocation = WindowStartupLocation.CenterOwner; Background = Look.Panel;
        foreach (var f in Formats) format.Items.Add(f.label);
        foreach (var s in Sizes) res.Items.Add(s.label);
        foreach (var r in Rates) fps.Items.Add(r + " fps");
        quality.Items.Add("Best (larger file)"); quality.Items.Add("High"); quality.Items.Add("Small file");
        format.SelectedIndex = Math.Max(0, Array.FindIndex(Formats, f => f.f.ToString() == settings.ExportFormat));
        res.SelectedIndex = Math.Max(0, Array.FindIndex(Sizes, s => s.w == settings.ExportWidth));
        fps.SelectedIndex = Math.Max(0, Array.IndexOf(Rates, settings.ExportFps));
        quality.SelectedIndex = 1;
        format.SelectionChanged += (_, _) => { UpdatePath(); UpdateNote(); };
        UpdatePath(); UpdateNote();

        var grid = new Grid { Margin = new Thickness(20), ColumnDefinitions = new ColumnDefinitions("Auto,*") };
        void Row(string? label, Control el)
        {
            int r = grid.RowDefinitions.Count; grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            Grid.SetRow(el, r); grid.Children.Add(el);
            if (label == null) { Grid.SetColumnSpan(el, 2); return; }
            var l = new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 6, 16, 6) };
            Grid.SetRow(l, r); Grid.SetColumn(el, 1); el.Margin = new Thickness(0, 6); grid.Children.Add(l);
        }
        Row("Format", format); Row("Size", res); Row("Frame rate", fps); Row("Quality", quality);
        var browse = new Button { Content = "Browse…", Margin = new Thickness(6, 0, 0, 0), Padding = new Thickness(10, 4) };
        browse.Click += async (_, _) => await Browse();
        DockPanel.SetDock(browse, Dock.Right);
        Row("Save to", new DockPanel { Children = { browse, path } });
        Row(null, note);

        var ok = new Button { Content = "Export", IsDefault = true, Padding = new Thickness(18, 6) }; ok.Classes.Add("accent");
        var cancel = new Button { Content = "Cancel", IsCancel = true, Padding = new Thickness(18, 6) };
        ok.Click += async (_, _) => await Accept();
        cancel.Click += (_, _) => Close();
        Row(null, new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Spacing = 8, Margin = new Thickness(0, 16, 0, 0), Children = { ok, cancel } });
        Content = grid;
        KeyDown += (_, e) => { if (e.Key == Key.Escape) Close(); };
    }

    (string label, ExportFormat f, string ext) Fmt => Formats[Math.Max(0, format.SelectedIndex)];
    bool NeedsFfmpeg => Fmt.f is ExportFormat.Mp4 or ExportFormat.Gif or ExportFormat.WebM;

    void UpdatePath()
    {
        var dir = Directory.Exists(settings.ExportFolder) ? settings.ExportFolder : new Settings().ExportFolder;
        var name = Fmt.f == ExportFormat.PngSequence ? baseName + "_frames" : Fmt.f == ExportFormat.Png ? $"{baseName}_{currentTime:0.00}s".Replace(',', '.') + ".png" : baseName + Fmt.ext;
        path.Text = Path.Combine(dir, name);
    }

    void UpdateNote()
    {
        fps.IsEnabled = Fmt.f != ExportFormat.Png;
        quality.IsEnabled = Fmt.f is ExportFormat.Mp4 or ExportFormat.WebM;
        note.Text = NeedsFfmpeg && !hasFfmpeg
            ? $"ffmpeg was not found, so video and GIF export won't work. Install it ({(OperatingSystem.IsWindows() ? "winget install ffmpeg" : "for example: sudo apt install ffmpeg")}) and restart Kinema, or export PNG images instead."
            : Fmt.f == ExportFormat.Gif ? "GIFs get big quickly. 480p or 720p at 24–30 fps is usually plenty."
            : Fmt.f == ExportFormat.Png ? $"Saves the frame at {currentTime:0.00} s (where the preview playhead is)."
            : "The whole timeline is rendered. Rendering runs in the background, so you can keep editing.";
    }

    async Task Browse()
    {
        var folder = Path.GetDirectoryName(path.Text);
        if (Fmt.f == ExportFormat.PngSequence)
        {
            if (await Dialogs.PickFolder(this, "Folder for the images", folder) is { } d) path.Text = Path.Combine(d, baseName + "_frames");
        }
        else if (await Dialogs.Save(this, "Export to", folder, Path.GetFileName(path.Text) ?? baseName, Fmt.label, "*" + Fmt.ext) is { } f) path.Text = f;
    }

    async Task Accept()
    {
        var p = path.Text?.Trim() ?? "";
        if (p.Length == 0) return;
        if (NeedsFfmpeg && !hasFfmpeg) { await Dialogs.Tell(this, "ffmpeg is needed", "This format needs ffmpeg. Choose PNG, or install ffmpeg."); return; }
        if (File.Exists(p) && await Dialogs.Ask(this, "Replace the file?", $"{Path.GetFileName(p)} already exists.", "Replace", "Cancel") != 0) return;
        var size = Sizes[Math.Max(0, res.SelectedIndex)];
        int rate = Rates[Math.Max(0, fps.SelectedIndex)];
        int crf = quality.SelectedIndex switch { 0 => 14, 2 => 26, _ => 18 };
        settings.ExportFolder = Path.GetDirectoryName(p) ?? settings.ExportFolder;
        settings.ExportWidth = size.w; settings.ExportHeight = size.h; settings.ExportFps = rate; settings.ExportFormat = Fmt.f.ToString();
        Result = new ExportOptions(p, Fmt.f, size.w, size.h, rate, Fmt.f == ExportFormat.Png ? currentTime : null, crf);
        Close();
    }
}
