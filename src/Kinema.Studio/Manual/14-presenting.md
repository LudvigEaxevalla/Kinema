# Presenting

Press **Present** in the toolbar (or **F11**) to show your scene full screen. Each key press or click plays the next step, then the picture waits for you. **Shift+F11** starts at the playhead instead of the beginning.

It works with any scene: if you haven't said where to stop, it waits after every `Play`. A `Wait` after it belongs to the same step.

## Choosing where it stops

Put `WaitForClick()` where you want to pause and talk. Once a scene has one, those are the only places where it stops.

```csharp
var title = new Text("Pythagoras", 80);
var proof = new MathTex("a^2 + b^2 = c^2", 72);

Play(Write(title));
WaitForClick();

Play(title.Animate.Scale(0.6).ToEdge(Up));
Play(Write(proof));           // plays right after the title has moved
WaitForClick();

ClearScreen();                // nothing disappears until you press a key
Add(new Text("Questions?"));
```

The purple flags on the timeline show the stops. The preview and exported videos don't pause at them, so add a `Wait` as well if a video needs the time.

## Something that keeps moving

`LoopUntilClick` repeats what is inside it until you move on, so the screen isn't frozen while you talk. It is a stop of its own: no `WaitForClick` is needed after it.

```csharp
var wheel = new Square(2, Blue);
Play(Create(wheel));
LoopUntilClick(() =>
{
    Play(Rotate(wheel, TAU).Duration(4).Easing(Ease.Linear));
});
Play(FadeOut(wheel));
```

It looks smoothest when the part ends as it began, like a full turn.

## Speaker notes

`Notes("…")` adds notes to the step it stands in, meaning everything up to the next stop. Use `\n` for a new line.

```csharp
Notes("Welcome everyone.\nMention the break at 10:30.");
Play(Write(new Text("Good morning")));
WaitForClick();
```

The audience never sees them. They are in the **presenter view**, together with the next step, a timer and the clock. With two screens it opens by itself: the presentation goes to the other screen and the presenter view stays where Kinema is. Press **P** to open or close it, and **X** to swap the screens.

## Keys while presenting

Clickers and presentation remotes work too.

| Key | Action |
|---|---|
| Space, Enter, → , ↓, Page Down, click | next step (if something is still moving, it jumps to the end of that first) |
| ←, ↑, Page Up, Backspace, right-click | back to the previous stop |
| R | play this step again |
| Home / End | first / last step |
| a number, then Enter | go to that step |
| B / W | black / white screen; press again to return |
| P | presenter view |
| X | swap screens |
| F | full screen or window, for example to share the window in a video call |
| T | restart the timer |
| + / − | larger / smaller notes (in the presenter view) |
| Esc | end |

Move the mouse to show a small bar with the same buttons.

## In the visual editor

The nodes are **Wait for click**, **Repeat until click** and **Speaker notes**, under *Flow*.

> Examples › *Presentation* has stops, a part that repeats and notes to try it with.
