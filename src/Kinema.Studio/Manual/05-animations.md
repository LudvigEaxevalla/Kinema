# Animations

`Play(...)` runs animations; when it returns, time has moved on. Several animations in one `Play` run **at the same time** and the call lasts as long as the longest.

```csharp
var c = new Circle(1, Blue).Shift(Left * 3);
var t = new Text("Hello", 60).Shift(Right * 2);
Play(Create(c), Write(t));      // together
Play(FadeOut(c));               // then this
Wait(0.5);                      // hold half a second
Play(Indicate(t));
```

## Appearing and disappearing

| Animation | Effect |
|---|---|
| `Create(obj)` / `Uncreate(obj)` | draw / erase the outline |
| `Write(obj)` / `Unwrite(obj)` | handwriting — best for text and maths |
| `FadeIn(obj, shift: Up)` / `FadeOut(obj, shift: Down)` | fade (optionally sliding) |
| `GrowFromCenter(obj)`, `GrowFromPoint(obj, p)`, `GrowFromEdge(obj, Down)` | grow from nothing |
| `GrowArrow(arrow)` | grow an arrow from its start |
| `SpinInFromNothing(obj)` / `ShrinkToCenter(obj)` | spin in / shrink away |
| `FadeOutAll()` | fade everything out |

## Movement and emphasis

| Animation | Effect |
|---|---|
| `obj.Animate.…` | animate any change — see [The .Animate property](animate) |
| `Transform(a, b)` | morph a into b — see [Transforms](transforms) |
| `Rotate(obj, angle)` | rotate along a true circular path |
| `MoveAlongPath(obj, path)` | follow another object's outline |
| `Indicate(obj)`, `Circumscribe(obj)`, `Flash(point)`, `Wiggle(obj)` | draw attention |
| `Animate(obj, (m, t) => …)` | your own code, with eased progress t from 0 to 1 |

## Timing

Chain these onto any animation:

- `.Duration(2)` — length in seconds (default 1).
- `.Easing(Ease.Linear)` — the speed curve (default `Ease.Smooth`). See [Easing](easing).
- `.After(0.5)` — start half a second into the `Play` call.
- `.Lag(0.1)` — for objects with many parts, start each part a little later.

`Play(3, a, b)` stretches all the given animations to 3 seconds.

## Sequences and staggering

```csharp
var dots = new Group(Enumerable.Range(0, 8).Select(i => (Mobject)new Dot(Vec2.Polar(2, i * TAU / 8), 0.15, Hsv(i * 45))));
Play(LaggedStart(0.2, dots.Children.Select(d => GrowFromCenter(d)).ToArray()));
Play(Succession(Indicate(dots[0]), Indicate(dots[4]), Rotate(dots, PI, Origin)));
```

- `LaggedStart(lag, …)` starts each animation `lag` × (its duration) after the previous one.
- `Together(…)` groups animations into one.
- `Succession(…)` plays them one after another.

## Waiting for a key press

`WaitForClick()` makes a presentation stop there until you press a key or click. See [Presenting](presenting).

## Instant changes

`Add(obj)` and `Remove(obj)` put objects on or off screen without animation. Any method called outside `Play` (like `obj.Shift(Up)`) also happens instantly.
