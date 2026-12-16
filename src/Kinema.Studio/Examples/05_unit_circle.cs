// A point travelling round the unit circle traces a sine wave

var R = 1.5;
var centre = new Vec2(-4, 0);
var circle = new Circle(R, Blue).MoveTo(centre);
var axes = new Axes(x: (0, 2 * PI, PI / 2), y: (-1, 1, 0.5), width: 7.5, height: 2 * R, tips: false).Shift(Right * 2.2);

var angle = new ValueTracker(0);
Vec2 OnCircle() => centre + Vec2.Polar(R, angle.Value);

var radius = Always(() => new Line(centre, OnCircle(), White));
var dot = Always(() => new Dot(OnCircle(), 0.09, Yellow));
var bridge = Always(() => new DashedLine(OnCircle(), axes.C2P(angle.Value, Math.Sin(angle.Value)), Gray));
var trace = Always(() => axes.Plot(Math.Sin, 0, Math.Max(angle.Value, 1e-3), Yellow));
var label = new MathTex(@"y = \sin\theta", 40, Yellow).NextTo(axes, Up, 0.3);

Play(Create(circle), Create(axes));
Add(trace);
Play(FadeIn(radius), FadeIn(dot), FadeIn(bridge), Write(label));
Play(angle.Animate.SetValue(2 * PI).Duration(6).Easing(Ease.Linear));
Wait();
