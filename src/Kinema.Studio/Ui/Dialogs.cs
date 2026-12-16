using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;

namespace Kinema.Studio;

/// <summary>Message boxes and file pickers.</summary>
public static class Dialogs
{
    /// <summary>Asks a question. Returns the index of the chosen button, or -1 if closed.</summary>
    public static async Task<int> Ask(Window owner, string title, string message, params string[] buttons)
    {
        int result = -1;
        var w = new Window
        {
            Title = title, SizeToContent = SizeToContent.WidthAndHeight, CanResize = false, ShowInTaskbar = false, WindowStartupLocation = WindowStartupLocation.CenterOwner, Background = Look.Panel,
        };
        var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Spacing = 8, Margin = new Thickness(0, 18, 0, 0) };
        for (int i = 0; i < buttons.Length; i++)
        {
            int k = i;
            var b = new Button { Content = buttons[i], Padding = new Thickness(16, 6), MinWidth = 76, HorizontalContentAlignment = HorizontalAlignment.Center, IsDefault = i == 0 };
            if (i == 0) b.Classes.Add("accent");
            b.Click += (_, _) => { result = k; w.Close(); };
            row.Children.Add(b);
        }
        w.Content = new StackPanel
        {
            Margin = new Thickness(22, 18, 22, 18), MaxWidth = 460,
            Children = { new TextBlock { Text = title, FontSize = 16, FontWeight = FontWeight.SemiBold, Margin = new Thickness(0, 0, 0, 8) }, new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap, LineHeight = 20 }, row },
        };
        w.KeyDown += (_, e) => { if (e.Key == Key.Escape) w.Close(); };
        w.Opened += (_, _) => { w.Activate(); ((Button)row.Children[0]).Focus(); }; // so Enter and the arrow keys work at once
        await w.ShowDialog(owner);
        return result;
    }

    public static Task Tell(Window owner, string title, string message) => Ask(owner, title, message, "OK");

    static async Task<IStorageFolder?> Folder(Window w, string? path) => path != null && Directory.Exists(path) ? await w.StorageProvider.TryGetFolderFromPathAsync(path) : null;

    public static async Task<string?> Open(Window w, string title, string? folder, string typeName, string pattern)
    {
        var r = await w.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions { Title = title, SuggestedStartLocation = await Folder(w, folder), FileTypeFilter = new[] { new FilePickerFileType(typeName) { Patterns = new[] { pattern } }, FilePickerFileTypes.All } });
        return r.Count > 0 ? r[0].TryGetLocalPath() : null;
    }

    public static async Task<string?> Save(Window w, string title, string? folder, string name, string typeName, string pattern)
    {
        var r = await w.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = title, SuggestedStartLocation = await Folder(w, folder), SuggestedFileName = name, DefaultExtension = pattern.TrimStart('*', '.'), ShowOverwritePrompt = true,
            FileTypeChoices = new[] { new FilePickerFileType(typeName) { Patterns = new[] { pattern } } },
        });
        return r?.TryGetLocalPath();
    }

    public static async Task<string?> PickFolder(Window w, string title, string? folder)
    {
        var r = await w.StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions { Title = title, SuggestedStartLocation = await Folder(w, folder) });
        return r.Count > 0 ? r[0].TryGetLocalPath() : null;
    }
}
