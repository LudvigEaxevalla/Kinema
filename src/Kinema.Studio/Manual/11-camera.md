# Camera

`Camera` is the visible frame. It behaves like any object, so you can move and scale it — instantly, or with `.Animate`:

- **Zoom in:** `Camera.Animate.Scale(0.5)` (a smaller frame shows less, so things look bigger).
- **Pan:** `Camera.Animate.MoveTo(obj)` or `Camera.Animate.Shift(Right * 3)`.
- **Zoom out again:** `Camera.Animate.Scale(2).MoveTo(Origin)`.

```csharp
var plane = new NumberPlane();
var dot = new Dot((3, 2), 0.1, Yellow);
var label = new MathTex(@"(3,\,2)", 28, Yellow).NextTo(dot, UR, 0.1);
Add(plane, dot, label);
Wait(0.5);
Play(Camera.Animate.Scale(0.3).MoveTo(dot).Duration(2));
Wait();
Play(Camera.Animate.Scale(1 / 0.3).MoveTo(Origin).Duration(2));
```

Line widths scale with the zoom, just like a real camera. `Camera.Zoom` tells you the current zoom factor and `Camera.FrameWidth` the visible width.

> Note: `ToEdge` and `ToCorner` always use the default (un-zoomed) frame.
