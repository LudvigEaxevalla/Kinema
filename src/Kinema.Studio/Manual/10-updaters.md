# Updaters and trackers

Sometimes an object should always depend on others: a line between two moving dots, a label that follows a point, a number that shows a distance. Kinema has three tools for this.

## Always — rebuild every frame

`Always(() => …)` creates an object from a function and rebuilds it on every frame:

```csharp
var a = new Dot(Left * 3, 0.12, Blue);
var b = new Dot(Right * 3, 0.12, Red);
var link = Always(() => new Line(a.Center, b.Center, Gray));
Add(link, a, b);
Play(a.Animate.Shift(Up * 2), b.Animate.Shift(Down * 2));
Play(Rotate(a, TAU, Origin).Duration(2));
```

## AddUpdater — adjust an object every frame

```csharp
var dot = new Dot(Left * 3, 0.12, Yellow);
var label = new Text("me", 30, Yellow);
label.AddUpdater(l => l.NextTo(dot, Up, 0.2));
Add(dot, label);
Play(dot.Animate.Shift(Right * 6).Duration(2));
```

Updaters can also read the time in seconds: `obj.AddUpdater((o, time) => …)`. Remove them with `ClearUpdaters()`.

> Important: write updaters that **set** things from scratch (like `NextTo`, `MoveTo`, `Become`) rather than nudging them (`Shift` a little every frame). Kinema lets you jump to any moment on the timeline, so each frame must be computable on its own.

## ValueTracker — an invisible number you can animate

```csharp
var k = new ValueTracker(1);
var axes = new Axes(x: (-3, 3, 1), y: (-1, 9, 2), width: 8, height: 6);
var graph = Always(() => axes.Plot(x => k.Value * x * x, color: Yellow));
var text = Always(() => new MathTex($@"y = {k.Value:0.0}\,x^2", 44, Yellow).ToCorner(UL));
Add(axes, graph, text);
Play(k.Animate.SetValue(3).Duration(2));
Play(k.Animate.SetValue(0.3).Duration(2));
```

Read it with `k.Value`; animate it with `k.Animate.SetValue(x)` or `IncrementValue(dx)`.

## DecimalNumber with an updater

```csharp
var t = new ValueTracker(0);
var n = new DecimalNumber(0, 2, 64);
n.AddUpdater(m => m.Value = Math.Sqrt(t.Value));
var cap = new MathTex(@"\sqrt{t} =", 64).NextTo(n, Left);
Add(cap, n);
Play(t.Animate.SetValue(2).Duration(3));
```
