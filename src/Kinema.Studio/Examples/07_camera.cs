// Camera moves: Camera is an object too, so .Animate works on it

var plane = new NumberPlane();
var dots = new Group(Enumerable.Range(0, 7).Select(i =>
    (Mobject)new Dot(new Vec2(i * 2 - 6, Math.Sin(i) * 2.5), 0.15, Hsv(i * 50))));
Play(Create(plane).Duration(1.5));
Play(LaggedStart(0.15, dots.Children.Select(d => GrowFromCenter(d)).ToArray()));

// Zoom in on the first dot (smaller frame = closer)
Play(Camera.Animate.Scale(0.3).MoveTo(dots[0]));
// Visit each dot in turn
for (int i = 1; i < dots.Count; i++)
    Play(Camera.Animate.MoveTo(dots[i]).Duration(0.8));

// Zoom back out
Play(Camera.Animate.Scale(1 / 0.3).MoveTo(Origin).Duration(2));
Wait();
