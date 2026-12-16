// Graphing a function with a moving tangent line

var axes = new Axes(x: (-1, 6, 1), y: (-1, 4, 1), width: 10, height: 6, numbers: true).Shift(Down * 0.3);
var labels = axes.AxisLabels("x", "f(x)");
Func<double, double> f = x => 0.12 * Math.Pow(x - 3, 3) - 0.5 * (x - 3) + 1.8;
var graph = axes.Plot(f, 0, 5.6, Blue);

Play(Create(axes), FadeIn(labels));
Play(Create(graph).Duration(2));

// The area under the curve
var area = axes.Area(f, 1, 4, Blue, 0.3);
Play(FadeIn(area));

// A ValueTracker is an invisible number we can animate.
// Updaters (Always) rebuild objects from it on every frame.
var x = new ValueTracker(1);
var dot = Always(() => axes.DotAt(x.Value, f(x.Value), Yellow, 0.1));
var tangent = Always(() => axes.TangentLine(f, x.Value, 3, Pink));
var slope = Always(() =>
{
    const double h = 1e-4;
    var m = (f(x.Value + h) - f(x.Value)) / h;
    return new MathTex($@"\text{{slope}} = {m:0.00}", 36, Pink).ToCorner(UL);
});

Play(FadeIn(dot), Create(tangent), FadeIn(slope));
Play(x.Animate.SetValue(5).Duration(4));
Play(x.Animate.SetValue(2.2).Duration(2));
Wait();
