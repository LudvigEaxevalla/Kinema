# Transforms

Transforms morph one object into the shape and style of another.

```csharp
var c = new Circle(1.5, Blue).SetFill(Blue, 0.4);
Play(Create(c));
Play(Transform(c, new Square(3, Orange).SetFill(Orange, 0.4)));
Play(Transform(c, new Star(5, 1.8, 0.7, Yellow)));
```

## Which one to use

| Call | Afterwards on screen | Use when |
|---|---|---|
| `Transform(a, b)` | `a`, now looking like `b` | you keep working with `a` |
| `ReplacementTransform(a, b)` | `b` (a is gone) | stepping through versions, e.g. equations |
| `TransformFromCopy(a, b)` | both `a` and `b` | a copy should fly off and become something new |

Stepping through an equation is a classic use of `ReplacementTransform`:

```csharp
var eq = new MathTex(@"x + 2 = 5", 72);
Play(Write(eq));
var next = new MathTex(@"x = 5 - 2", 72);
Play(ReplacementTransform(eq, next));
var last = new MathTex(@"x = 3", 72);
Play(ReplacementTransform(next, last));
```

## Arcing paths

`pathArc` moves the points along a curve instead of straight lines — nice for swapping things:

```csharp
var a = new Text("A", 80, Blue).Shift(Left * 2);
var b = new Text("B", 80, Pink).Shift(Right * 2);
Add(a, b);
Play(Transform(a, b.Copy(), pathArc: PI), Transform(b, a.Copy(), pathArc: PI));
```

## Becoming instantly

`obj.Become(other)` makes `obj` look like `other` right away (no animation). Use `obj.Animate.Become(other)` to animate it when both have the same structure.
