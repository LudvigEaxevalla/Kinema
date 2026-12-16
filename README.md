# Kinema

Mathematical animations in C#, inspired by manim — with a dedicated IDE for Windows and Linux: live preview, Roslyn autocomplete, a visual node editor that writes the C# for you, and a built-in manual.

```csharp
var circle = new Circle(1.5, Blue).SetFill(Blue, 0.3);
Play(Create(circle));
Play(Transform(circle, new Square(3, Orange)));
Play(circle.Animate.Rotate(PI / 4).Shift(Right * 2));
Wait();
```

## Run it

- **Studio (IDE):** `app\Kinema.exe` — or `dotnet run --project src/Kinema.Studio`
- **Linux:** unpack `dist/kinema-linux-x64.tar.gz` and run `./install.sh` (no root, .NET included). Then `kinema` opens the IDE and `kinema render scene.cs -o out.mp4` renders.
- **Command line on Windows:** `app\cli\kinema.exe render scene.cs -o out.mp4` (run it with no arguments for options)
- Video/GIF export needs **ffmpeg** on PATH (or `KINEMA_FFMPEG`); PNG export works without it.

Rebuild everything with `publish.cmd` (Windows app and Linux package), or `publish.sh` on Linux (add `linux-arm64` for ARM).

## Layout

| Project | What it is |
|---|---|
| `src/Kinema.Core` | the engine: objects (Mobjects), animations, timeline/snapshots, MathTex layout, SkiaSharp renderer, ffmpeg exporter |
| `src/Kinema.Scripting` | Roslyn: compiles scripts (C# top-level statements), runs them sandboxed in a collectible load context with a timeout, and provides completion / signature help / quick info / API reference |
| `src/Kinema.Visual` | the node graph without any UI: node catalogue, graph, C# generator, layout, saving |
| `src/Kinema.Studio` | the IDE (Avalonia and AvaloniaEdit: editor, node canvas in `Nodes/`, live preview, timeline, manual, export) |
| `src/Kinema.Cli` | `kinema check` / `kinema render` |
| `tests/Kinema.Tests` | self-checking tests: `dotnet run --project tests/Kinema.Tests` (add `-- examples` to rewrite the visual example scenes) |
| `tests/Kinema.Studio.Tests` | drives the real window without a screen: `dotnet run --project tests/Kinema.Studio.Tests -- <folder for screenshots>` |

## How it works

A script runs once, top to bottom. Every `Play`/`Wait` records a timeline segment together with a snapshot of every object's state. To show time *t*, the scene restores the snapshot of the segment containing *t*, lets that segment's animations set themselves to their progress, then runs updaters. Because each frame is computed from a snapshot, the preview can jump anywhere on the timeline instantly, and export renders the same frames.

Writing an updater? It must set state from scratch every frame (`MoveTo`, `NextTo`, `Become`), not nudge it.

Bundled fonts (Selawik, STIX Two, Cascadia Mono; all under the SIL Open Font License) stand in for Segoe UI, Cambria and Consolas where those are missing. `KINEMA_BUNDLED_FONTS=1` forces them, and `KINEMA_HOME` moves the settings folder, which the tests use.

The manual lives in `src/Kinema.Studio/Manual/*.md` (shown in the IDE, with runnable code blocks); the API reference is generated from the XML docs in `Kinema.Core`. Examples are in `src/Kinema.Studio/Examples/`.
