#!/bin/bash
# encoders.sh <name> [at folder] : what every converter gives with the sounds of all the demos, in 4 parts at the same time.
# The list goes to res/encoders-<name>.txt. Two lists of the same sounds must be identical.
. "$(dirname "$0")/env.sh"; mkdir -p "$W/res"; F=(); while read -r f; do F+=("$(cygpath -m "$f")"); done < <(find "$U/Demos (.fms, .wav)" -name "*.fms" | sort)
for p in 0 1 2 3; do (mkdir -p "$W/run/enc-$1-$p"; cd "$W/run/enc-$1-$p"; PART=$p/4 "$DOTNET" "$WM/${2:-at}/AppTests.dll" encoders list.txt "${F[@]}" > log.txt 2>&1) & done; wait
cat "$W/run/enc-$1-"?/list.txt | tr -d "\r" | sort > "$W/res/encoders-$1.txt"; tail -n 1 -q "$W/run/enc-$1-"?/log.txt; grep -h -i "exception\|error" "$W/run/enc-$1-"?/log.txt | head; cat "$W/run/enc-$1-"?/log.txt | grep "of sound" | awk '{n=$1; for(i=2;i<=NF;i++) if($i=="s"){s=$(i-1)} else if($i=="ms,"){m=$(i-1)}; k=substr($0,3,12); S[k]+=s; M[k]+=m} END{for(k in S) printf "  %s %6.0f ms per second of sound\n", k, M[k]/S[k]}' | sort
