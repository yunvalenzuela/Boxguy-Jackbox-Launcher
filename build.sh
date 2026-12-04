#!/bin/sh
# Builds "Boxguy Launcher for Jackbox.exe" on Linux or macOS.
# With the .NET SDK:  dotnet build Boxguy.csproj -c Release -o out
# With Mono instead (no .NET SDK needed):
set -e
cd "$(dirname "$0")"
R=""
for f in assets/covers/*; do n=$(basename "$f"); R="$R -resource:$f,${n%.*}.png"; done
for f in assets/fonts/*.ttf; do R="$R -resource:$f,$(basename "$f")"; done
[ -f assets/music.m4a ] && R="$R -resource:assets/music.m4a,music.m4a"
mkdir -p out
mcs -target:winexe -optimize+ -sdk:4.5 -win32res:assets/version.res \
  -r:System.Windows.Forms.dll -r:System.Drawing.dll -r:System.Runtime.Serialization.dll \
  -resource:assets/splash_rgb.jpg,splash_rgb.jpg -resource:assets/bg_xp.jpg,bg_xp.jpg -resource:assets/splash_a.png,splash_a.png $R \
  "-out:out/Boxguy Launcher for Jackbox.exe" src/*.cs
echo "Done: out/Boxguy Launcher for Jackbox.exe"
