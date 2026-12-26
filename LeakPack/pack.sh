#!/usr/bin/env bash
# pack.sh in      the 61 single leak fix mods out of the game's mods folder (moved to ksp2-redux/backups/before-leakpack/), LeakPack in
# pack.sh out     the other way round: exactly as before
set -euo pipefail; cd "$(dirname "$0")"
G="${KSP2:-$HOME/.steam/steam/steamapps/common/Kerbal Space Program 2}/mods"; B=../../../backups/before-leakpack
OLD=$(grep -oE 'Add<\w+' src/Fixes.cs | cut -c5- | grep -v '^WindSamplerRelease$')      # that one was never installed
! pgrep -f '^S:.*KSP2_x64[.]exe' >/dev/null || { echo "game running - nothing done"; exit 1; }
! pgrep -f 'kztest run' >/dev/null || { echo "a test flight is running - nothing done"; exit 1; }
case "${1:-}" in
in) [ ! -e "$B" ] || { echo "$B exists - already done?"; exit 1; }; [ ! -e "$G/LeakPack" ] || { echo "LeakPack is already in the game"; exit 1; }
  for m in $OLD; do [ -d "$G/$m" ] || { echo "$m is not in the game - nothing done"; exit 1; }; done; [ -f obj/LeakPack.dll ] || { echo "not built"; exit 1; }
  mkdir -p "$B"; for m in $OLD; do mv "$G/$m" "$B/"; done; mkdir "$G/LeakPack"; cp obj/LeakPack.dll swinfo.json "$G/LeakPack/"; echo "in: $(ls "$G" | wc -l) mods";;
out) [ -d "$B" ] || { echo "no $B"; exit 1; }
  rm -f "$G"/LeakPack/{LeakPack.dll,swinfo.json,LeakPack-config.json}; rmdir "$G/LeakPack"; for m in $OLD; do mv "$B/$m" "$G/"; done; rmdir "$B"; echo "out: $(ls "$G" | wc -l) mods";;
*) sed -n 2,3p "$0"; exit 2;; esac
