# Shapes

All shapes are centred on the origin when created. Most take a size, an outline `color` and an optional `fill` colour.

```csharp
var row = new Group(
    new Circle(0.7, Red),
    new Square(1.3, Green, fill: Green),
    new Rectangle(2, 1, Blue),
    new RoundedRectangle(2, 1.2, 0.3, Teal),
    new Triangle(0.8, Yellow),
    new RegularPolygon(6, 0.7, Purple),
    new Star(5, 0.8, 0.35, Gold, fill: Gold)
).Arrange(Right, 0.35);
Play(LaggedStart(0.15, row.Children.Select(s => Create(s)).ToArray()));
```

## Reference

| Shape | Created with |
|---|---|
| Circle | `new Circle(radius, color, fill)` |
| Ellipse | `new Ellipse(width, height, color, fill)` |
| Dot (filled point) | `new Dot(point, radius, color)` |
| Arc | `new Arc(radius, startAngle, angle, color)` |
| Sector (pie slice) | `new Sector(radius, startAngle, angle, color)` |
| Annulus (ring) | `new Annulus(innerRadius, outerRadius, color)` |
| Square / Rectangle | `new Square(side)`, `new Rectangle(width, height)` |
| Rounded rectangle | `new RoundedRectangle(width, height, cornerRadius)` |
| Polygon | `new Polygon((0,0), (2,0), (1,2))` |
| Regular polygon / Triangle | `new RegularPolygon(sides, radius)`, `new Triangle(radius)` |
| Star | `new Star(points, outerRadius, innerRadius)` |
| Line / dashed line | `new Line(start, end)`, `new DashedLine(start, end)` |
| Arrow | `new Arrow(start, end)`, `new DoubleArrow(...)`, `new Vector(direction)` |
| Box around something | `new SurroundingRectangle(target)` |
| Curly brace | `new Brace(target, Down)` — then `brace.Label("text")` |
| Function graph | `new FunctionGraph(x => Math.Sin(x), -3, 3)` |
| Parametric curve | `new ParametricCurve(t => (Math.Cos(t), Math.Sin(2*t)), 0, TAU)` |

## Groups

A `Group` bundles objects so they move, style and animate together. Access parts with `group[0]`, `group.Count` and `group.Children`.

```csharp
var face = new Group(new Circle(2, Yellow), new Dot((-0.7, 0.6), 0.2), new Dot((0.7, 0.6), 0.2), new Arc(1.1, PI * 1.15, PI * 0.7, Yellow));
Play(Create(face));
Play(face.Animate.Scale(0.5).ToCorner(UR));
```

## Custom shapes

For anything else, build a path with `PathBuilder` and put it in a plain `Mobject`:

```csharp
var path = new PathBuilder()
    .MoveTo((-2, 0)).CubicTo((-1, 3), (1, -3), (2, 0))
    .LineTo((2, -1)).Close().Build();
var shape = new Mobject { Path = path, StrokeColor = Pink, FillColor = Pink, FillOpacity = 0.3 };
Play(Create(shape));
```
