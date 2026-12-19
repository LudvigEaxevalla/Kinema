// A presentation: press F11 (or Present in the toolbar), then Space or click for each step
// WaitForClick() is where it stops. The purple flags on the timeline show the same places.

Notes("Say hello and introduce the topic.\nThe title draws itself when the presentation starts.");
var title = new Text("Why is the area πr²?", 68, Yellow);
Play(Write(title));
WaitForClick();

Notes("Ask the audience first: how would you measure something round?");
var circle = new Circle(1.8, Blue).SetFill(Blue, 0.3).Shift(Left * 3.5);
var radius = new Line(circle.Center, circle.GetRight(), White);
var r = new MathTex("r", 44);
r.AddUpdater(m => m.MoveTo(circle.Center + (radius.End - circle.Center) * 1.2)); // stays at the radius' tip
Play(title.Animate.Scale(0.6).ToEdge(Up));
Play(Create(circle));
Play(Create(radius), Write(r));
WaitForClick();

// Everything in here repeats until you move on
Notes("This keeps turning while you talk: whichever way the radius points, it is just as long.");
LoopUntilClick(() =>
{
    Play(Rotate(radius, TAU, circle.Center).Duration(4).Easing(Ease.Linear));
});

Notes("Cut the circle into rings and roll them out: they make a triangle.");
var triangle = new Polygon(V(0, -1.8), V(0, 0), V(5.2, -1.8)).SetColor(Teal).SetFill(Teal, 0.3).Shift(Up * 0.9 + Right * 0.6);
Play(TransformFromCopy(circle, triangle).Duration(1.5));
WaitForClick();

Play(Write(new MathTex("r", 36).NextTo(triangle, Left)), Write(new MathTex(@"2\pi r", 36).NextTo(triangle, Down)));
WaitForClick();

Notes("Half of base times height. Pause here for questions.");
var formula = new MathTex(@"\frac{1}{2} \cdot 2\pi r \cdot r = \pi r^2", 56, Yellow).ToEdge(Down);
Play(Write(formula));
Play(Circumscribe(formula));
