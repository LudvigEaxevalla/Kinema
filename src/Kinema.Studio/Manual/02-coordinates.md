# Coordinates and colours

## The screen

The visible frame is **8 units tall** and about **14.2 units wide**. The point `(0, 0)` is the centre, `x` grows to the right and `y` grows **upwards**.

| Edge | Value |
|---|---|
| Top / bottom | y = 4 / y = −4 |
| Left / right | x ≈ −7.1 / x ≈ 7.1 |

Points are `Vec2` values. You can write a tuple anywhere a point is expected:

```csharp
var d = new Dot((2, 1));          // the point x = 2, y = 1
d.MoveTo((-3, -2));
Add(d);
```

## Directions

These constants make positioning readable: `Up`, `Down`, `Left`, `Right`, the corners `UL`, `UR`, `DL`, `DR`, and `Origin`. Multiply them to go further:

```csharp
var s = new Square();
s.Shift(Right * 3 + Up);   // 3 right and 1 up
Add(s);
```

Useful `Vec2` helpers: `Vec2.Polar(radius, angle)`, `p.Rotate(angle)`, `p.Length`, `Vec2.Distance(a, b)`, `Lerp(a, b, t)`.

## Angles

Angles are in **radians**. Use `PI`, `TAU` (a full turn) or multiply by `Degrees`: `square.Rotate(45 * Degrees)`.

## Colours

Built-in colours: `White`, `Gray`, `LightGray`, `DarkGray`, `Black`, `Blue`, `DarkBlue`, `Teal`, `Green`, `Yellow`, `Gold`, `Orange`, `Red`, `Maroon`, `Pink`, `Purple`, `Brown`.

Make your own with a hex string, RGB or HSV:

```csharp
var a = new Circle(1, "#ff8800").Shift(Left * 4);      // strings convert automatically
var b = new Circle(1, Rgb(120, 200, 255));
var c = new Circle(1, Hsv(300, 0.6, 1)).Shift(Right * 4);
Add(a, b, c);
Play(a.Animate.SetColor(Blue.Lighter(0.4)), c.Animate.SetColor(Red.Darker()));
```

`Color.Gradient(count, colours…)` gives evenly blended colours, and `group.SetGradient(Blue, Pink)` colours a group's parts along a gradient.

Change the background with `Background(Hex("#101820"));`.
