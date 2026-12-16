using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Kinema.Visual;

namespace Kinema.Studio.Nodes;

/// <summary>The searchable list for adding a node: categories until something is typed, then the best matches.</summary>
public sealed class NodeMenu : UserControl
{
    readonly TextBox search = new() { PlaceholderText = "Search: circle, move, repeat…", MinHeight = 32, VerticalContentAlignment = VerticalAlignment.Center };
    readonly ListBox list = new() { Background = Brushes.Transparent, Margin = new Thickness(0, 6, 0, 0) };
    readonly TextBlock about = new() { TextWrapping = TextWrapping.Wrap, FontSize = 12, Foreground = Look.Dim, Margin = new Thickness(4, 6, 4, 0), Height = 34 };
    readonly Func<NodeDef, bool> fits;

    public event Action<NodeDef>? Picked;
    public event Action? Cancelled;

    public NodeMenu(Func<NodeDef, bool> fits)
    {
        this.fits = fits;
        var root = new DockPanel();
        DockPanel.SetDock(search, Dock.Top); DockPanel.SetDock(about, Dock.Bottom);
        root.Children.Add(search); root.Children.Add(about); root.Children.Add(list);
        Content = root;
        // a string is a category heading
        list.ItemTemplate = new FuncDataTemplate<object>((o, _) => o switch
        {
            NodeDef d => new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { new Border { Width = 9, Height = 9, CornerRadius = new CornerRadius(3), Background = GraphCanvas.HeadOf(d) }, new TextBlock { Text = d.Title } } },
            string s => new TextBlock { Text = s.ToUpperInvariant(), FontSize = 10.5, FontWeight = FontWeight.SemiBold, Foreground = Look.Dim, Margin = new Thickness(0, 5, 0, 0) },
            _ => null,
        });
        list.ContainerPrepared += (_, e) => { var heading = list.Items[e.Index] is string; e.Container.IsEnabled = !heading; e.Container.MinHeight = 0; };
        list.SelectionChanged += (_, _) => about.Text = (list.SelectedItem as NodeDef)?.Summary ?? "";
        list.Tapped += (_, _) => Choose();
        search.TextChanged += (_, _) => Fill();
        search.AddHandler(KeyDownEvent, OnKey, Avalonia.Interactivity.RoutingStrategies.Tunnel);
        list.AddHandler(KeyDownEvent, OnKey, Avalonia.Interactivity.RoutingStrategies.Tunnel);
        Fill();
    }

    public void Start() => Dispatcher.UIThread.Post(() => search.Focus(), DispatcherPriority.Loaded);

    void Fill()
    {
        var q = search.Text?.Trim() ?? "";
        var rows = new List<object>();
        if (q.Length > 0) rows.AddRange(Catalog.Search(q).Where(fits));
        else
            foreach (var c in Catalog.Categories)
            {
                var inside = Catalog.All.Where(d => d.Category == c && d.Kind != NodeKind.Start && fits(d)).ToList();
                if (inside.Count > 0) { rows.Add(c); rows.AddRange(inside); }
            }
        list.ItemsSource = rows;
        list.SelectedIndex = rows.FindIndex(r => r is NodeDef);
        about.Text = rows.Count == 0 ? "Nothing matches." : (list.SelectedItem as NodeDef)?.Summary ?? "";
        if (list.SelectedIndex >= 0) list.ScrollIntoView(0);
    }

    void OnKey(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape) { e.Handled = true; Cancelled?.Invoke(); }
        else if (e.Key is Key.Enter or Key.Tab) { e.Handled = true; Choose(); }
        else if (e.Key is Key.Down or Key.Up)
        {
            e.Handled = true; int step = e.Key == Key.Down ? 1 : -1, i = list.SelectedIndex + step;
            while (i >= 0 && i < list.ItemCount && list.Items[i] is string) i += step;
            if (i >= 0 && i < list.ItemCount) { list.SelectedIndex = i; list.ScrollIntoView(i); }
        }
    }
    void Choose() { if (list.SelectedItem is NodeDef d) Picked?.Invoke(d); }
}
