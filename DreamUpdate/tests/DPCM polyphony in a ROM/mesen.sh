#!/bin/bash
# mesen.sh <rom> <bin> <name> <frames> [shots] [pads] : runs the check
SP="<folder>"; W=$(cygpath -m "$SP")
MAP="<project>/FamiStudio-master/FamiStudio-master/FamiStudio/Rom/rom_poly.dbg"
sym(){ grep "name=\"$1\"" "$MAP" | grep -o "val=0x[0-9A-F]*" | head -1 | cut -c5-; }
mkdir -p "$SP/out"; { echo "NAME='$W/out/$3' BIN='$W/$2' FRAMES=$4 GEN=$(sym gen) PLAY=$(sym play) SHOTS={${5:-}} PADS=${6:-nil} PER=${7:-54}"; cat "$SP/check.lua"; } > "$SP/out/$3.lua"
rm -f "$SP/out/$3.log"; timeout 100 "$SP/mes/Mesen.exe" --testrunner "$(cygpath -w "$SP/$1")" "$(cygpath -w "$SP/out/$3.lua")" >/dev/null 2>&1; echo "== $3 (exit $?)"; cat "$SP/out/$3.log"
