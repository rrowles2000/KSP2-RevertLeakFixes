#!/usr/bin/env bash
# Builds LeakPack.dll against the installed KSP2 Redux runtime and installs it.
# Rerun after a Redux update.
set -euo pipefail
cd "$(dirname "${BASH_SOURCE[0]}")"
KSP2="${KSP2:-$HOME/.steam/steam/steamapps/common/Kerbal Space Program 2}"
MANAGED="$KSP2/KSP2_x64_Data/Managed"
CSC="${CSC:-$(find -L "$HOME/.steam/steam/steamapps/common" -path '*wine/mono*Roslyn/csc.exe' 2>/dev/null | sort | tail -1 || true)}"
[ -f "$CSC" ] || { echo "csc.exe not found; set CSC=" >&2; exit 1; }
mkdir -p obj
{
  echo "-target:library -nostdlib+ -langversion:9.0 -optimize+ -nologo"
  echo "-out:obj/LeakPack.dll"
  for dll in "$MANAGED"/*.dll; do echo "-r:\"$dll\""; done
  # the single mods' own sources, all but MenuRelease (an early try at the same main-menu leaks, the single fixes came after it)
  ls src/*.cs ../*/src/*.cs | grep -v -e '^../MenuRelease/' -e '^../LeakPack/'
} > obj/csc.rsp
mono "$CSC" @obj/csc.rsp
[ "${NOINSTALL:-}" = 1 ] && exit 0
# the game's Linux process is "Unity Main Thre" with args "S:\...\KSP2_x64.exe" (pgrep -x KSP2_x64.exe never matches)
if pgrep -f '^S:.*KSP2_x64[.]exe' >/dev/null; then echo "KSP2 is running - built obj/LeakPack.dll, NOT installed (quit the game first)" >&2; exit 2; fi
DEST="$KSP2/mods/LeakPack"
mkdir -p "$DEST"
cp obj/LeakPack.dll swinfo.json "$DEST/"
echo "Installed to $DEST"
