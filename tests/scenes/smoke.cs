var title = new Text("Kinema", 96).SetGradient(Blue, Purple);
Play(Write(title));
Play(title.Animate.Scale(0.5).ToEdge(Up));

var circle = new Circle(1.2, Blue).SetFill(Blue, 0.3);
var square = new Square(2, Orange).Shift(Right * 3);
Play(Create(circle), FadeIn(square, shift: Up));
Play(Transform(circle, square.Copy().Shift(Left * 6)), Rotate(square, PI / 2));

var eq = new MathTex(@"e^{i\pi} + 1 = 0", 72).Shift(Down * 2);
Play(Write(eq));
var t = new ValueTracker(0);
var num = new DecimalNumber(0, 2).NextTo(eq, Right, 0.6);
num.AddUpdater(n => n.Value = t.Value);
Add(num);
Play(2, t.Animate.SetValue(3.14159));
Play(Indicate(eq));

var axes = new Axes(x: (-3, 3, 1), y: (-2, 2, 1), width: 6, height: 4);
var g = axes.Plot(x => Math.Sin(2 * x), color: Yellow);
Play(FadeOut(title), FadeOut(eq), FadeOut(num), FadeOut(circle), FadeOut(square));
Play(Create(axes), Create(g));
Play(Camera.Animate.Scale(0.6).MoveTo(axes.C2P(1, 0)));
Wait(0.5);
