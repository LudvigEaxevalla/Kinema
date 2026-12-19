# Getting started

Kinema turns a short C# script into an animation. You describe *what* should appear and *how* it should move; Kinema records it as a timeline you can scrub, preview and export.

> Rather not type? Press **Visual** in the toolbar and build the scene from nodes. See [The visual editor](visual).

## Your first scene

Every script is a list of statements that run from top to bottom. Try this — press **▶ Open** to load it into the editor:

```csharp
var circle = new Circle(1.5, Blue);   // make a shape
Play(Create(circle));                 // draw it (1 second)
Play(circle.Animate.Shift(Right * 3));// slide it right
Wait();                               // hold for a second
```

Three ideas cover almost everything:

- **Objects** are made with `new`: `new Circle()`, `new Text("Hi")`, `new Axes()`. See [Shapes](shapes).
- **Animations** are passed to `Play(...)`: `Create`, `Write`, `FadeIn`, `Transform`… See [Animations](animations).
- **`.Animate`** animates any change: `Play(square.Animate.Rotate(PI / 4))`. See [The .Animate property](animate).

## The live preview

The preview rebuilds a moment after you stop typing. If your code has an error, the preview keeps showing the last version that worked and the problem is underlined in red.

- Click the preview (or press **F6**) to play or pause.
- Drag on the **timeline** under the preview to scrub. Each block is one `Play` or `Wait` call; double-click a block to jump to its line.
- While playing, the line that is animating is highlighted in the editor.
- **F5** rebuilds and plays from the beginning.

## Getting help while you type

- Type a `.` after an object to see everything it can do, or press **Ctrl+Space** anywhere.
- After typing `(` you see the parameters a function takes.
- Brackets and quotes close themselves. Type the closing one, or press End, to move past it.
- Hover over any name to read what it does.
- Put the caret on a name and press **F1** to open its page in this manual.

> Tip: Untitled work is kept automatically between sessions. Use Save (Ctrl+S) to give it a file name.

## Where next?

Want to show a scene to an audience, one step per key press? See [Presenting](presenting).

Read [Coordinates and colours](coordinates) and [Shapes](shapes), then open some examples from the **Examples** menu and change things to see what happens.
