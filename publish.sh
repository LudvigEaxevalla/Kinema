#!/bin/sh
# Builds dist/kinema-linux-x64.tar.gz (or pass another system, such as linux-arm64).
set -eu
cd "$(dirname "$0")"
rid="${1:-linux-x64}"
rm -rf "dist/$rid"
dotnet publish src/Kinema.Studio -c Release -r "$rid" --self-contained true -p:SatelliteResourceLanguages=en -o "dist/$rid"
dotnet run tools/pack-linux.cs -- "dist/$rid" packaging/linux src/Kinema.Studio/kinema.ico "dist/kinema-$rid.tar.gz"
rm -rf "dist/$rid"
