using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace Kinema.Studio.Nodes;

/// <summary>The graph with its row of buttons.</summary>
public sealed class GraphEditor : UserControl
{
    public GraphCanvas Canvas { get; } = new();
    readonly Button undo, redo;

    public GraphEditor()
    {
        static Button Make(string icon, string text, string tip, Action act)
        {
            var b = Look.ToolButton(icon, tip, act, 14);
            if (text.Length > 0) b.Content = new StackPanel { Children = { Icons.Make(icon, 14), new TextBlock { Text = text, FontSize = 12.5, VerticalAlignment = VerticalAlignment.Center } } };
            return b;
        }
        var add = Make(Icons.Plus, "Add node", "Add a node (Tab, or right-click where you want it)", () => { });
        add.Click += (_, _) => Canvas.ShowAddMenu(new Point(12, 4));
        undo = Make(Icons.Undo, "", "Undo (Ctrl+Z)", Canvas.Undo); redo = Make(Icons.Redo, "", "Redo (Ctrl+Y)", Canvas.Redo);
        var bar = new StackPanel
        {
            Orientation = Orientation.Horizontal, Margin = new Thickness(4, 2),
            Children =
            {
                add, undo, redo, Make(Icons.TrashCanOutline, "", "Delete the selection (Delete)", Canvas.DeleteSelected),
                Make(Icons.AutoFix, "Tidy", "Arrange the nodes neatly", Canvas.Tidy), Make(Icons.FitToPageOutline, "Show all", "Zoom to see the whole graph (Home)", Canvas.FitAll),
            },
        };
        var hint = new TextBlock { Text = "Drag dot to dot to connect  ·  wheel zooms  ·  right-drag pans", FontSize = 11.5, Foreground = Look.Dim, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 12, 0), HorizontalAlignment = HorizontalAlignment.Right, TextTrimming = TextTrimming.CharacterEllipsis };
        DockPanel.SetDock(bar, Dock.Left);
        var top = new Border { Background = Look.Panel, BorderBrush = Look.Line, BorderThickness = new Thickness(0, 0, 0, 1), Child = new DockPanel { Children = { bar, hint } } };
        DockPanel.SetDock(top, Dock.Top);
        Content = new DockPanel { Children = { top, Canvas } };
        Canvas.Changed += Update; Update();
    }

    void Update() { undo.IsEnabled = Canvas.CanUndo; redo.IsEnabled = Canvas.CanRedo; }
    public void Load(Kinema.Visual.Graph g) { Canvas.Load(g); Update(); }
}
