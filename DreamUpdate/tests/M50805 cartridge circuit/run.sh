#!/bin/bash
# Simulates the circuit with 7 phrases of the real chip (all at once), and compares it with the recording of the cartridge.   bash run.sh [beta] [python]
HERE="$(cd "$(dirname "$0")" && pwd)"; W="$HERE/../../Chip research/M50805 research/aerobics forum wavs"; B="${1:-500}"; PY="${2:-python}"; export DOTNET_ROOT="${DOTNET_ROOT:-$HOME/.dotnet}"; O="$(mktemp -d)"
"$DOTNET_ROOT/dotnet.exe" build "$(cygpath -m "$HERE/Circuit.csproj")" -c Release "-p:OutDir=$(cygpath -m "$O")/bin/" "-p:BaseIntermediateOutputPath=$(cygpath -m "$O")/obj/" > "$O/build.txt" 2>&1 || { cat "$O/build.txt"; exit 1; }
for k in 0 1 2 3 4 6 7; do "$DOTNET_ROOT/dotnet.exe" "$(cygpath -m "$O/bin/Circuit.dll")" $B 0.2 "$(cygpath -m "$W/aerobics$k.wav")" "$(cygpath -m "$O/c${k}_$B.f32")" & done; wait
"$PY" "$(cygpath -m "$HERE/compare.py")" "$(cygpath -m "$O")" $B; rm -r "${O:?}"
