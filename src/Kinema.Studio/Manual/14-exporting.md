# Exporting

Press **Export** (Ctrl+E) and choose:

| Format | Notes |
|---|---|
| MP4 video (H.264) | plays everywhere — the usual choice |
| GIF animation | for chats and web pages; keep it small (480p–720p, 24–30 fps) |
| WebM video (VP9) | small files, good for the web |
| PNG image sequence | one PNG per frame, for further editing |
| PNG image | just the frame where the playhead is |

The camera icon under the preview also saves the current frame as a PNG.

Video and GIF export use **ffmpeg**. If it is missing, install it and restart Kinema: `winget install ffmpeg` on Windows, or for example `sudo apt install ffmpeg` on Linux. (You can also set the `KINEMA_FFMPEG` environment variable to its full path.). PNG export always works.

Exports run in the background, from a fresh copy of your script, so you can keep editing. The progress bar in the status bar has a Cancel button.

`FrameRate(30);` in a script sets its default frame rate for command-line renders.

## Command line

Kinema also comes with a command-line renderer, handy for batch jobs. On Windows it is `app\cli\kinema.exe`; on Linux the installed `kinema` command does both: alone it opens the editor, with `render` or `check` it works in the terminal.

```csharp norun
kinema check scene.cs                         // compile, run, list the timeline
kinema render scene.cs -o out.mp4             // 1080p60 video
kinema render scene.cs -o out.gif --res 854x480 --fps 24
kinema render scene.cs -o still.png --at 3.5  // one frame at 3.5 s
```
