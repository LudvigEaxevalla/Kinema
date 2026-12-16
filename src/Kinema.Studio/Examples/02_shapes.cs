// Shapes, colours and positioning

// Every shape takes optional size, outline colour and fill colour
var shapes = new Group(
    new Circle(0.8, Red, fill: Red.Darker(0.5)),
    new Square(1.5, Green),
    new RegularPolygon(6, 0.85, Blue),
    new Triangle(0.9, Yellow, fill: Yellow).SetOpacity(0.8),
    new Ellipse(1.8, 1, Purple)
).Arrange(Right, buff: 0.6);   // line them up with 0.6 units between them

Play(LaggedStart(0.2, shapes.Children.Select(s => Create(s)).ToArray()));
Wait(0.5);

// Rearrange: .Animate works on groups too
Play(shapes.Animate.Arrange(Down, 0.25).ToEdge(Left).Scale(0.7));

// Lines, arrows and dashed lines
var a = new Dot(Right * 1 + Up * 2, 0.1, Teal);
var b = new Dot(Right * 5 + Down * 1, 0.1, Teal);
var arrow = new Arrow(a.Center, b.Center, Teal, buff: 0.2);
var dashed = new DashedLine(a.Center, new Vec2(b.Center.X, a.Center.Y), Gray);
Play(FadeIn(a), FadeIn(b));
Play(GrowArrow(arrow), Create(dashed));

// Morph between very different shapes
var blob = new Circle(1, Orange).SetFill(Orange, 0.5).MoveTo((3, -2));
Play(GrowFromCenter(blob));
Play(Transform(blob, new Star(7, 1.2, 0.6, Pink, fill: Pink).MoveTo(blob)));
Play(Transform(blob, new Square(1.6, Blue).SetFill(Blue, 0.5).MoveTo(blob).Rotate(PI / 8), pathArc: PI / 2));
Play(Rotate(blob, PI), Circumscribe(shapes));
Wait();
