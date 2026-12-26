#!/usr/bin/env bash
# Offline tests of the pack against the single mods in MODS (default: the game's mods folder, or where pack.sh put them). No game needed.
set -euo pipefail; cd "$(dirname "$0")/.."
KSP2="${KSP2:-$HOME/.steam/steam/steamapps/common/Kerbal Space Program 2}"; T=obj/t; mkdir -p $T
B=../../../backups/before-leakpack; MODS="${MODS:-$([ -d "$B" ] && echo "$B" || echo "$KSP2/mods")}"
CECIL=$(ls /usr/lib/mono/gac/Mono.Cecil/0.11*/Mono.Cecil.dll | tail -1)
N=$(grep -oE 'Add<\w+' src/Fixes.cs | cut -c5- | grep -v WindSamplerRelease)       # WindSamplerRelease was never installed: compared with its own build below
mkdir -p $T/built/WindSamplerRelease; NOINSTALL=1 ../WindSamplerRelease/build.sh; cp ../WindSamplerRelease/obj/WindSamplerRelease.dll $T/built/WindSamplerRelease/
G=$T/game; mkdir -p $G; for f in "$KSP2"/KSP2_x64_Data/Managed/*.dll; do case "${f##*/}" in mscorlib.dll|System*|netstandard.dll|Mono.*|Microsoft.*) ;; *) cp -u "$f" $G/;; esac; done
mcs -nologo -out:$G/SameIL.exe -r:"$CECIL" tests/SameIL.cs; cp "$CECIL" $G/
mono $G/SameIL.exe obj/LeakPack.dll "$MODS" $N; mono $G/SameIL.exe obj/LeakPack.dll $T/built WindSamplerRelease
mcs -nologo -out:$G/PatchSet.exe -r:$G/0Harmony.dll -r:/usr/lib/mono/4.5/Facades/netstandard.dll tests/PatchSet.cs
P=$(for n in $N; do grep -q "h.PatchAll" ../$n/src/*.cs && echo $n; done)
mono $G/PatchSet.exe single "$MODS" $P 2>$T/single.err | grep -vE '^$' > $T/single.txt; mono $G/PatchSet.exe pack obj/LeakPack.dll $P 2>$T/pack.err | grep -vE '^$' > $T/pack.txt
if cmp -s $T/single.txt $T/pack.txt; then echo "PatchSet: equal, $(grep -c '^    ' $T/pack.txt) patches of $(echo $P | wc -w) fixes, $(grep -c ' ERROR ' $T/pack.txt || true) with an error"; else echo "PatchSet: DIFFERENT"; diff $T/single.txt $T/pack.txt | head -40; exit 1; fi
