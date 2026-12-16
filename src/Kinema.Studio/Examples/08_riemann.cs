// Riemann sums: more, thinner rectangles approach the true area

var axes = new Axes(x: (0, 4, 1), y: (0, 5, 1), width: 8, height: 5.5, numbers: true).Shift(Down * 0.4);
Func<double, double> f = x => 0.3 * x * x + 0.5;
var graph = axes.Plot(f, 0, 4, Yellow);
var title = new MathTex(@"\int_0^{4} \left(0.3x^2 + 0.5\right) dx", 40).ToCorner(UL);

Play(Create(axes), Write(title));
Play(Create(graph));

Mobject rects = axes.RiemannRectangles(f, 0.5, 3.5, 1);
Play(LaggedStart(0.1, rects.Children.Select(r => GrowFromEdge(r, Down)).ToArray()));
foreach (var dx in new[] { 0.5, 0.25, 0.1, 0.05 })
{
    var finer = axes.RiemannRectangles(f, 0.5, 3.5, dx);
    Play(ReplacementTransform(rects, finer));
    rects = finer;
}
Play(FadeIn(axes.Area(f, 0.5, 3.5, Blue, 0.5)), FadeOut(rects));
Wait();
