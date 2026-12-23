#!/bin/bash
# Exports 43 projects 6 ways with the original FamiStudio and with this version, and compares the files byte by byte (about 2 minutes, 6 programs at once).
#   bash run.sh <folder with the original FamiStudio.dll> <folder with the new FamiStudio.dll> <empty folder for the results> [python]
# How to get the original : "git archive 7911fc1" in FamiStudio-master, then "dotnet build -c Release" there.
HERE="$(cd "$(dirname "$0")" && pwd)"; SRC="$HERE/../../FamiStudio-master/FamiStudio-master"; export DOTNET_ROOT="${DOTNET_ROOT:-$HOME/.dotnet}"; export UP="$1" NEW="$2" OUT="$3"; PY="${4:-python}"; mkdir -p "$OUT/up" "$OUT/new" "$OUT/tmp"
one() {
    b=$1; k=$2; f="$3"; n=$(basename "$f" .fms); D="$UP"; [ $b = new ] && D="$NEW"; o="$OUT/$b/$n"; x=
    case $k in nsf) a=nsf-export; e=nsf;; rom) a=rom-export; e=nes;; asm) a=famistudio-asm-export; e=asm;; wav) a=wav-export; e=wav; x=-wav-export-duration:60;; ut) a=unit-test; e=ut.txt;; txt) a=famistudio-txt-export; e=fs.txt;; esac
    t="$OUT/tmp/$b$n$k"; mkdir -p "$t"; export TMP="$(cygpath -m "$t")"; export TEMP="$TMP"
    timeout 300 "$DOTNET_ROOT/dotnet.exe" "$(cygpath -m "$D/FamiStudio.dll")" "$(cygpath -m "$f")" $a "$(cygpath -m "$o.$e")" $x > "$o.$k.log" 2>&1 || echo "FAIL $b $n $k $?"
}
export -f one
{ for b in ${SIDES:-up new}; do for k in ${KINDS:-nsf rom asm wav ut txt}; do for f in "$SRC/FamiStudio/UnitTests/"*.fms "$SRC/Setup/Demo Songs/"*.fms "$SRC/Setup/Demo Instruments/"*.fms; do [ -f "$f" ] && printf '%s\0%s\0%s\0' $b $k "$f"; done; done; done; } | xargs -0 -n 3 -P ${JOBS:-6} bash -c 'one "$@"' _
[ -n "$SKIPCMP" ] || "$PY" -I "$HERE/cmp.py" "$OUT" "$SRC/FamiStudio/UnitTests"
