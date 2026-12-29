#!/bin/bash
# Every test, 4 at a time, the slow ones first. Then compares with the last version (all.sh "results of 1.7.2").
. "$(dirname "$0")/env.sh"; H="$(cd "$(dirname "$0")" && pwd)"; B="$T/${1:-results of 1.7.2}"
slow="stereo0 v154 stereo1 v153 demohash onechip2 options limit onechip3 vt369rates stereo2 saveinst playstop0 stereospeed"; rest=$(ls "$B" | grep -v "^fuzz\|^fz[0-9]\|^encoders\|^slow-" | sed 's/.txt//' | grep -v -w -F "$(echo $slow | tr ' ' '\n')"); new="synthloops synthoctaves synthkits synthpresets synthclicks synthdpcm synthsave synthpoly synthpolyrom cleandpcm"
echo $slow $rest $new | tr ' ' '\n' | awk '!x[$0]++' | xargs -P 4 -I{} bash -c '"$0/rt.sh" {} > /dev/null 2>&1' "$H"
cl(){ sed -E 's/[0-9.,]+ ms//g; s/[0-9.,]+ (x|times) real time//g' "$1" | tr -d '\r'; }
for f in "$B"/*.txt; do n=$(basename "$f"); case $n in fuzz*|fz[0-9]*|encoders*|slow-*) continue;; esac; if [ "$(cl "$f")" == "$(cl "$W/res/$n")" ]; then s="$s ${n%.txt}"; else echo "DIFFERENT : $n"; diff <(cl "$f") <(cl "$W/res/$n") | head -8 | cut -c1-240; fi; done; echo "the same :$s"; grep -l "Unhandled exception" "$W/res/"*.txt
