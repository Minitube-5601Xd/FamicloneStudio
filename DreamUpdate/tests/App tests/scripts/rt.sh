#!/bin/bash
# rt.sh <mode> [args] : runs a test in its own folder. The output goes to res/<mode>.txt too.
. "$(dirname "$0")/env.sh"; mkdir -p "$W/run/$1" "$W/res"; cd "$W/run/$1"; "$DOTNET" "$WM/at/AppTests.dll" "$@" 2>&1 | tee "$W/res/$1.txt"
