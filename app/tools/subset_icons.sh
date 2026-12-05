#!/bin/zsh
# Rebuilds Resources/Fonts/MaterialSymbolsRounded.ttf with only the icons listed in tools/icons.txt.
# Needs: pip install fonttools brotli. Source: Google's material-design-icons repository (Apache-2.0).
set -e
cd "$(dirname "$0")/.."
B="https://raw.githubusercontent.com/google/material-design-icons/master/variablefont"
T=$(mktemp -d)
curl -sSfL -o $T/full.ttf "$B/MaterialSymbolsRounded%5BFILL,GRAD,opsz,wght%5D.ttf"
curl -sSfL -o $T/cp "$B/MaterialSymbolsRounded%5BFILL,GRAD,opsz,wght%5D.codepoints"
U=$(for n in $(cat tools/icons.txt); do grep "^$n " $T/cp | awk '{print "U+"$2}'; done | paste -sd, -)
fonttools varLib.instancer $T/full.ttf FILL=0 GRAD=0 opsz=24 wght=400 -o $T/static.ttf -q
pyftsubset $T/static.ttf --unicodes="$U" --no-layout-closure --output-file=StockReport.App/Resources/Fonts/MaterialSymbolsRounded.ttf
echo "Done. Regenerate Controls/Icons.cs if you added icons."
