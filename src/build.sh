#!/bin/sh
# Builds CastMaker.exe on Linux. Needs: mono-mcs, gcc, binutils-mingw-w64.
# Usage: ./build.sh [reference assemblies]
# The reference assemblies list what really exists in Windows' .NET Framework:
#   git clone --depth 1 https://github.com/mono/reference-assemblies
set -e
cd "$(dirname "$0")"
R="${1:-reference-assemblies}/v4.6.1"
[ -f "$R/mscorlib.dll" ] || { echo "Missing: $R (see the top of this script)"; exit 1; }
x86_64-w64-mingw32-windres --preprocessor=gcc --preprocessor-arg=-E --preprocessor-arg=-xc --preprocessor-arg=-DRC_INVOKED -O res app.rc -o app.res
mcs -unsafe -optimize -noconfig -nostdlib -langversion:7 -optimize+ -target:winexe -platform:anycpu -out:CastMaker.exe -win32res:app.res -resource:strings.txt,strings.txt -resource:codebooks.bin,codebooks.bin -resource:health_swap.dll,health_swap.dll -resource:skins.dll,skins.dll -resource:stats.dll,stats.dll -resource:story.dll,story.dll -resource:voices.dll,voices.dll -resource:relics.dll,relics.dll -resource:characters.dll,characters.dll -resource:events.txt,events.txt -resource:licenses.txt,licenses.txt -resource:spell.txt,spell.txt \
  -r:"$R/mscorlib.dll" -r:"$R/System.dll" -r:"$R/System.Core.dll" -r:"$R/System.Numerics.dll" -r:"$R/System.Drawing.dll" -r:"$R/System.Windows.Forms.dll" -r:"$R/System.IO.Compression.dll" -r:"$R/System.IO.Compression.FileSystem.dll" -r:"$R/System.Web.Extensions.dll" Window.cs Theme.cs Maker.cs Frames.cs Extract.cs Unity.cs Body.cs Effect.cs Sound.cs Music.cs Musics.cs Canvas.cs Gl.cs Duel.cs Arena.cs Stretch.cs Textures.cs Stats.cs Voices.cs Figure.cs Hero3D.cs Characters.cs Guide.cs Own.cs $(find decoders -name "*.cs" | grep -v AssemblyInfo) Story.cs RealmFile.cs Realms.cs Apk.cs Models.cs
