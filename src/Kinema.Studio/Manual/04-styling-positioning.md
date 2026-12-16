# Styling and positioning

Methods that change an object return the same object, so you can **chain** them:

```csharp
var s = new Square(1.5).SetFill(Blue, 0.5).SetStroke(White, 6).Rotate(PI / 8).Shift(Left * 2);
Add(s);
```

## Style

| Method | What it does |
|---|---|
| `SetColor(c)` | outline and fill colour (including all parts) |
| `SetFill(color, opacity)` | fill; opacity 0 = none, 1 = solid |
| `SetStroke(color, width, opacity)` | outline; width 0 = none |
| `SetOpacity(o)` | fade the whole object (0–1) |
| `SetGradient(c1, c2, …)` | colour the parts along a gradient |
| `SetDash(length)` | dashed outline |
| `SetZ(n)` | drawing order — higher is on top |

## Position and size

| Method | What it does |
|---|---|
| `Shift(Right * 2)` | move by a vector |
| `MoveTo(point)` / `MoveTo(other)` | centre on a point / another object |
| `NextTo(other, Right, buff)` | place beside another object |
| `ToEdge(Up)`, `ToCorner(UL)` | snap to the edge or corner of the screen |
| `AlignTo(other, Left)` | line up the same edge as another object |
| `Scale(2)`, `Stretch(2, 1)` | resize (around the centre) |
| `SetWidth(w)`, `SetHeight(h)` | resize to an exact size |
| `Rotate(angle)` | rotate (radians) around the centre or a point |
| `FlipHorizontal()`, `FlipVertical()` | mirror |
| `Arrange(Down, buff)` | line up a group's children |
| `ArrangeInGrid(rows, cols)` | grid layout for a group's children |

```csharp
var title = new Text("Shapes", 40).ToEdge(Up);
var a = new Circle(0.8, Red);
var b = new Square(1.4, Green).NextTo(a, Right, 0.5);
var c = new Triangle(0.9, Blue).NextTo(b, Right, 0.5);
var label = new Text("three shapes", 28, Gray).NextTo(b, Down);
Add(title, a, b, c, label);
```

## Reading positions

`obj.Center`, `obj.Width`, `obj.Height`, `obj.GetTop()`, `obj.GetLeft()`, `obj.GetEdge(UR)` (a corner), `obj.Start`/`obj.End` (first/last point of a path) and `obj.PointAt(0.5)` (half-way along the outline).

> Tip: changing an object outside `Play(...)` happens instantly. To make a change animate, use `.Animate` — see the next page.
