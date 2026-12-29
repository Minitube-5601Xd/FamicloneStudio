#!/bin/bash
# mesen.sh <rom> <bin> <name> <frames> <voices> [cycles per bit] [shots] [pads] : runs the check
SP="<folder>"; W=$(cygpath -m "$SP"); MAP="$SP/rom_poly$5.dbg"
sym(){ grep "name=\"$1\"" "$MAP" | grep -o "val=0x[0-9A-F]*" | head -1 | cut -c5-; }
mkdir -p "$SP/out"; { echo "NAME='$W/out/$3' BIN='$(cygpath -m "$2")' FRAMES=$4 GEN=$(sym gen) PLAY=$(sym play) SHOTS={${7:-}} PADS=${8:-nil} PER=${6:-54}"; cat "$SP/check.lua"; } > "$SP/out/$3.lua"
rm -f "$SP/out/$3.log"; timeout 60 "$SP/mes/Mesen.exe" --testrunner "$(cygpath -w "$1")" "$(cygpath -w "$SP/out/$3.lua")" >/dev/null 2>&1; echo "== $3 (exit $?)"; grep -v "region\|dmc\." "$SP/out/$3.log"
