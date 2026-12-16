# Easing

Easing controls how progress speeds up and slows down. Set it with `.Easing(…)` on any animation:

```csharp
var names = new[] { "Linear", "Smooth", "InOut", "Back", "Elastic", "Bounce" };
var fns = new[] { Ease.Linear, Ease.Smooth, Ease.InOut, Ease.Back, Ease.Elastic, Ease.Bounce };
var anims = new List<Animation>();
for (int i = 0; i < names.Length; i++)
{
    var y = 2.5 - i;
    Add(new Text(names[i], 26, Gray).MoveTo((-5, y)));
    var d = new Dot((-3.5, y), 0.12, Hsv(i * 55));
    Add(d);
    anims.Add(d.Animate.Shift(Right * 8).Duration(2).Easing(fns[i]));
}
Play(anims.ToArray());
```

| Ease | Feel |
|---|---|
| `Ease.Smooth` | gentle start and stop (default) |
| `Ease.Linear` | constant speed — good for rotations and tracking |
| `Ease.In` / `Ease.Out` / `Ease.InOut` | cubic acceleration / deceleration |
| `Ease.RushInto` / `Ease.RushFrom` | fast at the end / at the start |
| `Ease.Back` | overshoots slightly, then settles |
| `Ease.Elastic` | springy wobble into place |
| `Ease.Bounce` | bounces at the end |
| `Ease.ThereAndBack` | goes and returns (used by `Indicate`) |
| `Ease.Wiggle` | shakes and returns |
| `Ease.Instant` | jumps at the end |

Write your own as a function from 0–1 to 0–1: `.Easing(t => t * t)`. `Ease.Squish(Ease.Smooth, 0.2, 0.8)` runs an ease only between 20 % and 80 % of the time.
