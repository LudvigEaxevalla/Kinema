// Epicycles: circles riding on circles draw a curve

// (radius, speed) of each rotating arm
var arms = new (double r, double speed)[] { (1.6, 1), (0.7, -3), (0.35, 5), (0.2, -7) };
var t = new ValueTracker(0);
var centre = new Vec2(-1.5, 0);

// Position of the tip of every arm at time s
List<Vec2> Joints(double s)
{
    var pts = new List<Vec2> { centre };
    foreach (var (r, speed) in arms) pts.Add(pts[^1] + Vec2.Polar(r, speed * s));
    return pts;
}

var mechanism = Always(() =>
{
    var j = Joints(t.Value);
    var g = new Group();
    for (int i = 0; i < arms.Length; i++)
    {
        g.Add(new Circle(arms[i].r, Blue).MoveTo(j[i]).SetStroke(opacity: 0.35, width: 2));
        g.Add(new Line(j[i], j[i + 1], White) { StrokeWidth = 2.5 });
    }
    g.Add(new Dot(j[^1], 0.07, Yellow));
    return g;
});
var drawing = Always(() => new ParametricCurve(s => Joints(s)[^1], 0, Math.Max(t.Value, 1e-3), Yellow, samples: 600));

Add(drawing);
Play(FadeIn(mechanism));
Play(t.Animate.SetValue(TAU).Duration(8).Easing(Ease.Linear));
Play(FadeOut(mechanism), drawing.Animate.SetColor(Pink));
Wait();
