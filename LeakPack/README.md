# Leak Pack

All the memory leak fixes of this repository in one mod, each with its own switch. Install it **instead of** the single mods.

## Switches
In the game's settings, on the mod's own page (Leak Pack); also in `LeakPack-config.json` in the mod's folder.
- A switch counts **from the next start of the game**. A fix that is off is not loaded at all.
- "Leak Pack" (first switch) turns all of them off or on together.
- All 62 fixes are on. WindSamplerRelease was off until 26 Dec 2026; flown on its own on 21 Dec and in the pack on 26 Dec, its 12 old renderers are gone.
- MenuRelease is not in the pack. It was an early try at the main-menu leaks; the single fixes came after it and clear most of the same places.
- If a single mod is also installed, that one is used and the pack leaves its fix out (Player.log says so).
- Player.log: `[LeakPack] started: 62 of 62 fixes working` (a fix that is off is named there), and `[LeakPack] not working: ...` if a game update broke one.

## Source
- `../<Name>/src`: the fixes. The pack compiles the **same files** as the single mods, so change a fix there and build both.
- `src/Fixes.cs`: list of fixes, groups and texts. A new fix needs a line there. `src/LeakPack.cs`: switches and start.
- `src/Shared.cs`: stand-ins for `KerbalMod` and `Harmony`, so that each fix applies only its own patches. A fix must keep its name as namespace and Harmony ID.
- `src/PatchCheck.cs`: as `../Common/PatchCheck.cs`, but one watcher for all fixes instead of one each.
- Build + install: `./build.sh`; build only: `NOINSTALL=1 ./build.sh`. `./pack.sh in | out` swaps the pack and the single mods in the game's folder.

## Tests
`tests/run.sh`, no game needed:
- SameIL: every method of the fixes against the DLLs of the single mods. 26 Dec 2026: 428 the same, 0 differences.
- PatchSet: the patches each fix puts on the game's real code, pack against single mods: equal. Seven fixes cannot be patched on system Mono (either way), so only a flight shows those.

Flown 26 Dec 2026, all without exceptions, broken patches or errors from a fix (the first two with 61 fixes, before WindSamplerRelease was on):

| Flight | Single mods | Pack |
|---|---|---|
| `leak`, memory held at start / after 4 more loads | 833 / 857 MB (pack_leak) | 832 / 856 MB (leakpack_leak); 0 old simulation objects |
| `revert-menu`, old simulation objects after the revert / on the main menu | not flown with all of them | 0 / 3 (leakpack_menu); 3 is also what the 61 single mods left in the VAB test |
| VAB, launch, 3 reverts: old simulation objects after revert 1 / 2 / 3 | not flown with all of them | 57 / 0 / 0 (pack_wiped, 2 flights); 10,769 / 11,207 / 0 in leakpack_vab, see below |
| `leakpack-switch`: Closed Window Release off, main menu | - | the closed windows are held again (11 more places), the rest is not; 3 old simulation objects (leakpack_switch) |

32 MB of the 857 / 856 MB is the test tool's own list. Not checked: the settings page.

The 10,769 / 11,207 of leakpack_vab came from the test tool: old copies of its heap snapshot's table still named the craft. With the table wiped after each snapshot (pack_wiped, 2 flights) and with no snapshot at all (pack_nosnap, 3 flights) it is 57 after the first revert (19 different objects) and 0 after each later one.
