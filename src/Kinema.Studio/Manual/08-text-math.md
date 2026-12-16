# Text and maths

## Text

```csharp
var title = new Text("Kinema", 96, Blue);
var sub = new Text("animations in C#", 36, Gray, italic: true).NextTo(title, Down);
Play(Write(title));
Play(FadeIn(sub, shift: Up * 0.3));
```

`new Text(text, fontSize, color, font, bold, italic, align)` — any installed font works (see below). Use `\n` for several lines.

Each visible character is a part of the text (spaces are skipped), so `title[0]` is the first letter. Pick out words with `Part`:

```csharp
var t = new Text("The quick brown fox", 48);
t.Highlight("quick", Yellow);      // recolour every "quick"
Add(t);
Play(Indicate(t.Part("fox")));
```

## Fonts

Press **Font** in the toolbar to see every installed font with a sample. Choosing one changes the text on the caret's line, or all text in the scene, and the preview follows as you go through the list. The same button has a tab for the code editor's own font and size.

In code, a font belongs to one text, and `DefaultFont` sets it for every text after it:

```csharp
DefaultFont("Georgia");
var a = new Text("Georgia, from DefaultFont", 48);
var b = new Text("Arial, just here", 48, font: "Arial").NextTo(a, Down, 0.5);
Play(Write(a), Write(b));
```

Inside the quotes, a list of the installed fonts appears.

> Fonts differ between computers. If a font is missing, Kinema uses its standard font and says so under Problems. Kinema brings its own look-alikes for its standard, maths and code fonts, so scenes that don't choose a font look almost the same on Windows and Linux.

## Maths (MathTex)

`MathTex` lays out formulas written in a LaTeX-like syntax. No LaTeX installation is needed. Use a verbatim string `@"…"` so backslashes stay as they are.

```csharp
var f = new MathTex(@"f(x) = \frac{1}{\sqrt{2\pi}} e^{-x^2/2}", 56);
Play(Write(f));
```

| You write | You get |
|---|---|
| `x^2`, `x^{n+1}` | superscript |
| `a_i`, `a_{ij}` | subscript |
| `\frac{a}{b}` | fraction |
| `\sqrt{x}`, `\sqrt[3]{x}` | roots |
| `\alpha \beta \pi \theta \Omega` … | Greek letters |
| `\sum_{i=1}^{n}`, `\prod`, `\int_0^1`, `\oint` | big operators |
| `\cdot \times \pm \le \ge \ne \approx \to \infty \in` | symbols |
| `\sin \cos \log \ln \lim \max` | function names (upright) |
| `\text{words}`, `\mathbf{v}` | upright / bold text |
| `\vec{v}`, `\hat{x}`, `\bar{x}`, `\overline{AB}` | accents |
| `\,` `\;` `\quad` | spacing |

> Note: MathTex is a compact built-in typesetter, not full LaTeX. Matrices, `\begin{…}` environments and alignment with `&` are not supported.

## Numbers that change

`DecimalNumber` displays a value that can change during the animation:

```csharp
var n = new DecimalNumber(0, decimals: 1, fontSize: 72, suffix: " %");
Add(n);
Play(n.Animate.SetValue(100).Duration(3));
```

To make it follow something else every frame, see [Updaters](updaters).
