#!/bin/sh
# Installs Kinema for the current user. No root needed.
#   ./install.sh              install or update
#   ./install.sh --uninstall  remove it (your scenes and settings stay)
set -eu
data="${XDG_DATA_HOME:-$HOME/.local/share}"
app="$data/kinema-studio"
bin="$HOME/.local/bin"
desktop="$data/applications/kinema.desktop"
icon="$data/icons/hicolor/256x256/apps/kinema.png"

if [ "${1:-}" = "--uninstall" ]; then
    rm -rf "$app"
    rm -f "$bin/kinema" "$desktop" "$icon"
    echo "Kinema was removed. Settings are still in ${XDG_CONFIG_HOME:-$HOME/.config}/Kinema."
    exit 0
fi

here=$(cd "$(dirname "$0")" && pwd)
[ -x "$here/app/Kinema" ] || { echo "Run this from the unpacked Kinema folder." >&2; exit 1; }
rm -rf "$app"
mkdir -p "$app" "$bin" "$(dirname "$desktop")" "$(dirname "$icon")"
cp -R "$here/app/." "$app/"
cp "$here/kinema.png" "$icon"
ln -sf "$app/Kinema" "$bin/kinema"
cat > "$desktop" <<END
[Desktop Entry]
Type=Application
Name=Kinema
Comment=Make animations with C# or nodes
Exec="$app/Kinema" %f
Icon=kinema
Categories=Graphics;Development;Education;
StartupWMClass=Kinema
Terminal=false
END
command -v update-desktop-database >/dev/null 2>&1 && update-desktop-database "$(dirname "$desktop")" 2>/dev/null || true

echo "Installed. Start Kinema from your applications menu, or run: kinema"
echo "To render from a terminal: kinema render scene.cs -o out.mp4"
case ":$PATH:" in *":$bin:"*) ;; *) echo "Note: $bin is not on your PATH yet. Log out and in, or add it in your shell's settings." ;; esac
PATH="$PATH:/sbin:/usr/sbin" ldconfig -p 2>/dev/null | grep -q libfontconfig.so.1 || echo "Note: the fontconfig library seems to be missing, and Kinema needs it (for example: sudo apt install libfontconfig1)."
command -v ffmpeg >/dev/null 2>&1 || echo "Note: ffmpeg is not installed. Video and GIF export need it (for example: sudo apt install ffmpeg)."
