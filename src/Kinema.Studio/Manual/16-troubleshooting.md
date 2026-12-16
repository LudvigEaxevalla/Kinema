# Troubleshooting

**The preview shows "Code has errors".** Something doesn't compile. Errors are underlined in red and listed under Problems — double-click one to jump to it. The preview keeps showing the last working version meanwhile.

**"The name 'X' does not exist in the current context".** A typo, or the variable is used before it is declared. Names are case-sensitive: `Circle`, not `circle`.

**"Cannot convert from 'double' to 'Vec2'".** A position needs two numbers: `MoveTo((2, 1))` or `Right * 2`.

**Nothing moves.** Changes outside `Play` happen instantly. Wrap them: `Play(obj.Animate.Shift(Up))`.

**An object vanishes after a Transform.** After `ReplacementTransform(a, b)` the object on screen is `b`, so animate `b` from then on. With `Transform(a, b)` keep using `a`.

**Something appears twice.** An object was added twice, or a `Group` and its parts were both added. Add either the group or the parts.

**My updater jumps around when I scrub.** Updaters must compute positions from scratch every frame (`MoveTo`, `NextTo`, `Become`), not nudge them with `Shift`. See [Updaters](updaters).

**"The script took longer than 8 s".** There is probably an endless loop, e.g. a `while` whose condition never becomes false.

**"More than 5000 Play/Wait calls".** A loop is calling `Play` too often. Put animations into one `Play` with `LaggedStart` instead.

**"The font … is not installed".** The scene asks for a font this computer doesn't have, so the standard one is used. Pick another with the **Font** button, or install the font and restart Kinema.

**A node is faded.** It isn't connected to the steps that follow Start, so it isn't part of the animation yet.

**I typed over my old scene.** Scenes that were never saved are kept under Examples › Earlier unsaved scenes (the last 20).

**Decimal numbers use a dot.** Scripts always run with invariant formatting (3.14, not 3,14), so animations look the same on every computer.

**Video export says ffmpeg was not found.** Install ffmpeg (`winget install ffmpeg`, or `sudo apt install ffmpeg` on Linux) and restart Kinema, or export PNG images.
