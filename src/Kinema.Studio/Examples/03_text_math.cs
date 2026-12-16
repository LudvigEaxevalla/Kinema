// Text and equations

var heading = new Text("Solving an equation", 44, Yellow).ToEdge(Up);
Play(Write(heading));

// MathTex understands a LaTeX-like syntax: ^ _ \frac \sqrt \pi \alpha …
var steps = new[]
{
    @"2x + 3 = 11",
    @"2x = 11 - 3",
    @"2x = 8",
    @"x = \frac{8}{2}",
    @"x = 4",
};
var current = new MathTex(steps[0], 72);
Play(Write(current));
foreach (var s in steps.Skip(1))
{
    Wait(0.4);
    var next = new MathTex(s, 72);
    Play(ReplacementTransform(current, next));
    current = next;
}
Play(Circumscribe(current, Green));

// Colour parts of a sentence
var sentence = new Text("Kinema draws text with any installed font.", 32).Shift(Down * 2);
sentence.Highlight("any installed font", Teal);
Play(FadeIn(sentence, shift: Up * 0.5));

// A few more formulas
var formulas = new Group(
    new MathTex(@"a^2 + b^2 = c^2", 40),
    new MathTex(@"\int_0^1 x^2\,dx = \frac{1}{3}", 40),
    new MathTex(@"\sum_{n=1}^{\infty} \frac{1}{n^2} = \frac{\pi^2}{6}", 40),
    new MathTex(@"x = \frac{-b \pm \sqrt{b^2 - 4ac}}{2a}", 40)
).Arrange(Down, 0.5).ToEdge(Right);
Play(current.Animate.ToEdge(Left).Scale(0.7), FadeOut(sentence));
Play(LaggedStart(0.3, formulas.Children.Select(f => Write(f)).ToArray()));
Wait();
