// Updaters: objects that keep themselves in sync with others

var a = new Dot(Left * 3, 0.14, Blue);
var b = new Dot(Right * 3, 0.14, Red);

// Rebuilt every frame from the dots' positions
var line = Always(() => new Line(a.Center, b.Center, Gray));
var mid = Always(() => new Dot((a.Center + b.Center) / 2, 0.08, Yellow));
var distance = new DecimalNumber(6, 2, 36).Shift(Down * 3);
distance.AddUpdater(d => d.Value = Vec2.Distance(a.Center, b.Center));
var caption = new Text("distance", 28, Gray).NextTo(distance, Left);

// A label that follows a dot (AddUpdater keeps running code every frame)
var tag = new Text("A", 32, Blue);
tag.AddUpdater(t => t.NextTo(a, Up, 0.2));

Play(FadeIn(a), FadeIn(b), FadeIn(tag));
Play(Create(line), FadeIn(mid), FadeIn(distance), FadeIn(caption));
Play(a.Animate.Shift(Up * 2 + Right));
Play(b.Animate.Shift(Down * 1.5 + Left * 2));
Play(Rotate(a, TAU, about: Origin).Duration(3));

// Updaters can also use the scene time in seconds
var spinner = new Square(0.8, Teal).ToCorner(UR);
spinner.AddUpdater((s, time) => s.Become(new Square(0.8, Teal).ToCorner(UR).Rotate(time)));
Add(spinner);
Wait(3);
