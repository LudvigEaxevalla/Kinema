# Graphs and axes

## Axes

```csharp
var axes = new Axes(x: (-3, 3, 1), y: (-2, 2, 1), width: 9, height: 6, numbers: true);
var sine = axes.Plot(x => Math.Sin(2 * x), color: Yellow);
var labels = axes.AxisLabels("x", "y");
Play(Create(axes), FadeIn(labels));
Play(Create(sine).Duration(2));
```

The ranges are `(min, max, step)`. `width`/`height` are the size on screen.

| Method | Gives you |
|---|---|
| `axes.C2P(x, y)` | the screen point for graph coordinates (x, y) |
| `axes.P2C(point)` | graph coordinates for a screen point |
| `axes.Plot(f, from, to, color)` | the graph of y = f(x) |
| `axes.PlotParametric(t => (x, y), t0, t1)` | a parametric curve in graph coordinates |
| `axes.Area(f, from, to, color, opacity)` | the shaded area under f |
| `axes.RiemannRectangles(f, from, to, dx)` | rectangles approximating that area |
| `axes.TangentLine(f, x, length)` | the tangent line at x |
| `axes.DotAt(x, y)` | a dot at graph coordinates |
| `axes.VerticalLine(x, y)`, `axes.HorizontalLine(x, y)` | dashed guide lines |
| `axes.AxisLabels("x", "y")` | labels at the axis ends |

Functions are ordinary C# lambdas: `x => x * x`, `x => Math.Exp(-x)`, `Math.Sin`. Points where the function is undefined (like `1 / x` at 0) are skipped automatically.

## Number plane

`new NumberPlane()` draws a grid covering the screen, one grid square per unit — handy for geometry and transformations:

```csharp
var plane = new NumberPlane();
Play(Create(plane).Duration(2));
var v = new Vector((2, 1), Yellow);
Play(GrowArrow(v));
Play(plane.Animate.Do(m => m.ApplyFunction(p => (p.X + 0.5 * p.Y, p.Y))), v.Animate.Do(m => m.ApplyFunction(p => (p.X + 0.5 * p.Y, p.Y))).Duration(2));
```

## Number line

```csharp
var line = new NumberLine(-5, 5, 1, length: 10, numbers: true);
var marker = new Triangle(0.15, Yellow, fill: Yellow).Rotate(PI).NextTo(line.NumberToPoint(2), Up, 0.1);
Add(line, marker);
```

> Tip: graphs and areas are computed when you create them. To have a graph react to a changing value, build it inside `Always(() => …)` — see [Updaters](updaters).
