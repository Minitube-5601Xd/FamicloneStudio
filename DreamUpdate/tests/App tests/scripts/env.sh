# Paths for the other scripts. The builds and the outputs go to a temporary folder (W), never to the app.
U="$(cd "$(dirname "${BASH_SOURCE[0]}")/../../.." && pwd)"; A="$U/FamiStudio-master/FamiStudio-master"; T="$U/Tests and tools/App tests"
W="${FAMICLONE_WORK:-<folder>}"; WM="$(cygpath -m "$W")"; mkdir -p "$W" "$T/out"
export DOTNET_ROOT='<folder>'; DOTNET=<folder>/dotnet; export FAMICLONE_ROOT="$(cygpath -w "$U")"; export FAMICLONESTUDIO_SETTINGS="$(cygpath -w "$W")\\set"
