#!/bin/bash
# Runs every export made by "AppTests mmc5eng" in the NES emulator and checks the PCM samples.
#   run.sh <nesemu.exe> <python with numpy>       Build nesemu first : zig cc -O2 nesemu.c -o nesemu.exe (or any C compiler)
H="$(cd "$(dirname "$0")" && pwd)"; D="$H/../App tests/out/mmc5"; cd "$D" || exit 1; export EMU="$1"
one() { n=${1%.*}; b=${n%_dual}; pal=0; hz=60; case $b in *_pal) pal=1; hz=50;; esac; song=0; case $b in busy*) song=1;; esac
  last=$(tail -1 "$b.txt" | tr -d '\r' | cut -d' ' -f2); "$EMU" "$1" "$1.log" $((last / hz + 4)) $song $pal > "$1.emu.txt"; }
export -f one; ls *.nsf *.nes | xargs -P 4 -I{} bash -c 'one "{}"'
for b in tones speech busy busyft dmctones dmcspeech; do "$2" "$(cygpath -m "$H/compare.py")" . ${b}_ntsc ${b}_pal > "$b.cmp" & done; wait
for b in tones speech busy busyft dmctones dmcspeech; do cat "$b.cmp"; done
