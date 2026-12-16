// Welcome to Kinema!
// Everything you see on the right is made by this C# script.
// Edit anything — the preview updates as you type.
//
//   F5  play from the start        F6  play / pause
//   F1  help for the word under the caret
//   Ctrl+Space  suggestions        Ctrl+E  export a video

var title = new Text("Hello, Kinema!", 72).SetGradient(Blue, Purple);
Play(Write(title));
Play(title.Animate.Scale(0.6).ToEdge(Up));

// Shapes are created with `new`, styled with chained methods…
var circle = new Circle(1.2, Blue).SetFill(Blue, 0.25).Shift(Left * 3);
var square = new Square(2, Orange).SetFill(Orange, 0.25);
var star = new Star(5, 1.2, 0.5, Yellow).Shift(Right * 3);

// …and animated with Play(...). Several animations at once run together.
Play(Create(circle), GrowFromCenter(square), SpinInFromNothing(star));
Wait(0.5);

// .Animate turns any change into a smooth animation
Play(square.Animate.Rotate(PI / 4).SetColor(Green));
Play(circle.Animate.Shift(Up).Scale(0.6), star.Animate.Shift(Down).SetFill(Yellow, 1));

// Transform morphs one shape into another
Play(Transform(circle, new Triangle(1, Pink).Shift(Left * 3 + Up)));

// Maths is built in
var eq = new MathTex(@"e^{i\pi} + 1 = 0", 64).Shift(Down * 2.4);
Play(Write(eq));
Play(Indicate(eq));
Wait();
Play(FadeOut(title, shift: Up), FadeOut(circle), FadeOut(square), FadeOut(star), FadeOut(eq, shift: Down));
