# The .Animate property

Every object has `.Animate`. Chain changes after it, and pass the result to `Play` — Kinema smoothly blends from how the object looks now to how it would look after those changes.

```csharp
var sq = new Square(2, Blue);
Add(sq);
Play(sq.Animate.Shift(Right * 3));
Play(sq.Animate.Rotate(PI / 4).Scale(0.5).SetColor(Orange));
Play(sq.Animate.SetFill(Orange, 0.8).MoveTo(Origin).Duration(2));
```

Available after `.Animate`: `Shift`, `MoveTo`, `Scale`, `Stretch`, `Rotate`, `FlipHorizontal`, `FlipVertical`, `SetColor`, `SetFill`, `SetStroke`, `SetOpacity`, `SetWidth`, `SetHeight`, `NextTo`, `ToEdge`, `ToCorner`, `Arrange`, `Become`, and for numbers `SetValue` / `IncrementValue`. For anything else use `.Do(m => …)`:

```csharp
var t = new Triangle(1.5, Pink);
Add(t);
Play(t.Animate.Do(m => m.ApplyFunction(p => (p.X * 2, p.Y + 0.3 * Math.Sin(3 * p.X)))));
```

Timing works like any animation: `.Duration(…)`, `.Easing(…)`, `.After(…)`.

> Note: `.Animate.Rotate` moves points in straight lines, so a half-turn shrinks through the middle. For a real spin use `Play(Rotate(obj, PI))`.

## Several objects at once

Pass several to the same `Play`:

```csharp
var a = new Circle(1, Red).Shift(Left * 2);
var b = new Circle(1, Blue).Shift(Right * 2);
Add(a, b);
Play(a.Animate.Shift(Right * 4), b.Animate.Shift(Left * 4));
```
