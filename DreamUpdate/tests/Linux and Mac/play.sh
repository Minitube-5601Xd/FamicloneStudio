#!/bin/bash
# play.sh <folder of the app> <folder for the WAVs> : 20 seconds of each demo, and of a song with all the chips.
here="$(cd "$(dirname "$0")" && pwd)"; mkdir -p "$2"; bad=0
for song in "$here"/../../demos/*.fms "$here/../App tests/all chips.fms"; do
    name="$(basename "$song" .fms)"; dotnet "$1/FamiStudio.dll" "$song" wav-export "$2/$name.wav" -wav-export-duration:20
    if [ -s "$2/$name.wav" ]; then echo "$name : done"; else echo "$name : NOTHING"; bad=1; fi
done
exit $bad
