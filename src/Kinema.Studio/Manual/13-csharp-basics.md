# C# in five minutes

You only need a small part of C# to make animations. Here is that part.

## Variables

```csharp norun
var radius = 1.5;             // a number (double)
var count = 5;                // a whole number (int)
var name = "circle";          // text (string)
var c = new Circle(radius);   // an object
```

Statements end with `;`. Text after `//` is a comment.

## Calling methods

`object.Method(arguments)`. Arguments can be named, which makes code self-explanatory, and optional ones can be skipped:

```csharp norun
var t = new Text("Hi", fontSize: 72, color: Yellow);
```

## Loops

```csharp
for (int i = 0; i < 6; i++)
{
    var s = new Square(0.6, Hsv(i * 60)).Shift(Right * (i - 2.5) * 1.2);
    Play(GrowFromCenter(s).Duration(0.3));
}
```

`foreach (var item in list) { … }` goes through every item of a list.

## Lists and LINQ

```csharp
var dots = new List<Mobject>();
for (int i = 0; i < 10; i++) dots.Add(new Dot(Vec2.Polar(2.5, i * TAU / 10), 0.12, Teal));
var group = new Group(dots);
Play(LaggedStart(0.2, dots.Select(d => FadeIn(d, scale: 3)).ToArray()));
```

`list.Select(x => …)` transforms every item; `.ToArray()` turns the result into an array, which `Play` and `LaggedStart` accept.

## Lambdas (little functions)

`x => x * x` is a function that takes `x` and returns `x * x`. Plots, updaters and `Always` all take lambdas:

```csharp norun
axes.Plot(x => Math.Sin(x) / x);
label.AddUpdater(l => l.NextTo(dot, Up));
```

## Your own helpers

Define a function anywhere in the script and call it:

```csharp
Mobject Badge(string text, Color color) =>
    new Group(new RoundedRectangle(2.4, 0.9, 0.2, color, fill: color.Darker(0.6)), new Text(text, 30, color));

var a = Badge("Kinema", Blue).Shift(Up);
var b = Badge("C#", Purple).Shift(Down);
Play(FadeIn(a, shift: Right), FadeIn(b, shift: Left));
```

## If / else

```csharp norun
if (count > 3) Play(Indicate(c));
else Wait();
```

## Maths

`Math.Sin`, `Math.Cos`, `Math.Sqrt`, `Math.Pow(x, 2)`, `Math.Abs`, `Math.Exp`, `Math.Log`, `Math.Min`, `Math.Max`, `Math.Round`. `PI`, `TAU` and `Degrees` are available directly. `RandomRange(a, b)` gives a repeatable random number.
