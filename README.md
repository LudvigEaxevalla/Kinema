# Kinema

Mathematical animations in C#, inspired by manim — with a dedicated IDE for Windows and Linux: live preview, Roslyn autocomplete, a visual node editor that writes the C# for you, a presentation mode that plays the next step on a key press or click, and a built-in manual.

```csharp
var circle = new Circle(1.5, Blue).SetFill(Blue, 0.3);
Play(Create(circle));
Play(Transform(circle, new Square(3, Orange)));
Play(circle.Animate.Rotate(PI / 4).Shift(Right * 2));
Wait();
```

## Install

.NET and the fonts are included, so there is nothing to set up first.

- **Windows 10 or 11 (64-bit):** download and run [Kinema-Setup.exe](https://github.com/LudvigEaxevalla/Kinema/releases/latest/download/Kinema-Setup.exe). It installs for your user only. The installer isn't signed, so Windows may show "Windows protected your PC"; choose **More info**, then **Run anyway**.
- **Linux (x64):** download [kinema-linux-x64.tar.gz](https://github.com/LudvigEaxevalla/Kinema/releases/latest/download/kinema-linux-x64.tar.gz), then:

  ```sh
  tar xzf kinema-linux-x64.tar.gz
  ./kinema/install.sh
  ```

  After that, `kinema` opens the IDE and `kinema render scene.cs -o out.mp4` renders from a terminal.

Video and GIF export needs **ffmpeg** (`winget install ffmpeg`, or `sudo apt install ffmpeg`); PNG export works without it. If ffmpeg isn't on PATH, set `KINEMA_FFMPEG` to its full path.

## Build it

Needs the .NET 10 SDK. `dotnet run --project src/Kinema.Studio` starts the IDE, and `dotnet run --project src/Kinema.Cli -- render scene.cs -o out.mp4` renders (run it with no arguments for options).

`publish.cmd` builds everything: `app\Kinema.exe`, the command line `app\cli\kinema.exe`, and the two downloads above in `dist\` (the installer needs [Inno Setup 6](https://jrsoftware.org/isinfo.php)). On Linux, `publish.sh` builds the Linux package (add `linux-arm64` for ARM). The version number is in `Directory.Build.props`.

## Layout

| Project | What it is |
|---|---|
| `src/Kinema.Core` | the engine: objects (Mobjects), animations, timeline/snapshots, MathTex layout, SkiaSharp renderer, ffmpeg exporter |
| `src/Kinema.Scripting` | Roslyn: compiles scripts (C# top-level statements), runs them sandboxed in a collectible load context with a timeout, and provides completion / signature help / quick info / API reference |
| `src/Kinema.Visual` | the node graph without any UI: node catalogue, graph, C# generator, layout, saving |
| `src/Kinema.Studio` | the IDE (Avalonia and AvaloniaEdit: editor, node canvas in `Nodes/`, presentation windows in `Presenting/`, live preview, timeline, manual, export) |
| `src/Kinema.Cli` | `kinema check` / `kinema render` |
| `tests/Kinema.Tests` | self-checking tests: `dotnet run --project tests/Kinema.Tests` (add `-- examples` to rewrite the visual example scenes) |
| `tests/Kinema.Studio.Tests` | drives the real window without a screen: `dotnet run --project tests/Kinema.Studio.Tests -- <folder for screenshots>` |

## How it works

A script runs once, top to bottom. Every `Play`/`Wait` records a timeline segment together with a snapshot of every object's state. To show time *t*, the scene restores the snapshot of the segment containing *t*, lets that segment's animations set themselves to their progress, then runs updaters. Because each frame is computed from a snapshot, the preview can jump anywhere on the timeline instantly, and export renders the same frames.

Presenting uses the same timeline. `WaitForClick` and `LoopUntilClick` record a stop with a snapshot of its own, and `Presentation` (in the engine, without any UI) turns the stops into steps.

Writing an updater? It must set state from scratch every frame (`MoveTo`, `NextTo`, `Become`), not nudge it.

Bundled fonts (Selawik, STIX Two, Cascadia Mono; all under the SIL Open Font License) stand in for Segoe UI, Cambria and Consolas where those are missing. `KINEMA_BUNDLED_FONTS=1` forces them, and `KINEMA_HOME` moves the settings folder, which the tests use.

The manual lives in `src/Kinema.Studio/Manual/*.md` (shown in the IDE, with runnable code blocks); the API reference is generated from the XML docs in `Kinema.Core`. Examples are in `src/Kinema.Studio/Examples/`.

## Licence

Kinema is free to use, change and share under the [MIT licence](LICENSE). The bundled libraries and fonts keep their own licences, listed in [packaging/licenses](packaging/licenses/THIRD-PARTY.txt).
