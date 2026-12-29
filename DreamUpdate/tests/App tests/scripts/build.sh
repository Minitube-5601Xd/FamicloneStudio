#!/bin/bash
# build.sh [debug] : copies the source to a temporary folder and builds the app and the tests there, so the app can be open.
# With "debug", the app checks its own data all the time (Debug.Assert). It goes to other folders: appdbg, atdbg.
. "$(dirname "$0")/env.sh"; mkdir -p "$W/src" "$W/t/App tests" "$W/t/M50805 cartridge circuit" "$W/set"
C=Release; S=; [ "$1" = debug ] && C=Debug && S=dbg
rm -rf "$W/src/FamiStudio/Source"; (cd "$A" && tar cf - --exclude=bin --exclude=obj FamiStudio ThirdParty) | (cd "$W/src" && tar xf -)
(cd "$W/src/FamiStudio" && "$DOTNET" build FamiStudio.csproj -c $C -v q -nologo -p:OutputPath="$WM/app$S/" 2>&1 | grep -E "error|Elapsed" | sort -u | head -12)
[ -f "$W/app$S/FamiStudio.dll" ] || exit 1
cp "$T/"*.cs "$T/AppTests.csproj" "$W/t/App tests/"; cp "$U/Tests and tools/M50805 cartridge circuit/Circuit.cs" "$W/t/M50805 cartridge circuit/"
[ -f "$W/set/FamiStudio.ini" ] || cp "<folder> Dream Update/FamiStudio.ini" "$W/set/FamiStudio.ini"
(cd "$W/t/App tests" && "$DOTNET" build AppTests.csproj -c $C -v q -nologo "-p:App=$WM/app$S/" "-p:OutputPath=$WM/at$S/" 2>&1 | grep -E "error|Elapsed" | sort -u | head -12)
