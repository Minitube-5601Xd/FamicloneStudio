#!/bin/bash
# fuzz.sh <song.fms> <seed> <seconds> [view] : uses the app at random in a hidden window (see Fuzz170.cs). Each one has its own settings.
. "$(dirname "$0")/env.sh"; N="fuzz-$2${4:+-$4}"; mkdir -p "$W/run/$N" "$W/res" "$W/set-$N"; cp "$W/set/FamiStudio.ini" "$W/set-$N/"; export FAMICLONESTUDIO_SETTINGS="$(cygpath -w "$W")\\set-$N"
cd "$W/run/$N"; timeout $(($3 + 60)) "$DOTNET" "$WM/${AT:-at}/AppTests.dll" fuzz "$(cygpath -w "$1")" "$2" "$3" $4 > "$W/res/$N.txt" 2>&1; echo "exit $?" >> "$W/res/$N.txt"
