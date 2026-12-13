# KSP2 Redux: revert memory fixes

Four small mods that free memory after **Revert to Launch** on KSP2 Redux. Without them, each revert keeps a copy of
the previous flight in memory (the launched craft and the save's other vessels), so memory use grows with every revert.
With all four installed, a test flight with 3 reverts ends with **no earlier flights left in memory** and about
**1.3 GB less Mono heap**.

These are stopgap mods. They will be retired as soon as Redux includes equivalent changes. Thanks to the Redux team
for keeping KSP2 going.

Tested on **Redux beta 26w47a** (Unity 6000.6.8f1). Requires SpaceWarp 2.

## The mods

| Mod | What it does |
|---|---|
| [ExitDataSnapshot](ExitDataSnapshot/src/ExitDataSnapshot.cs) | Stores the revert tracker's launch record (`StateReversionTracker.exitDataVAB`) as a snapshot (the game's own `SerializedModuleData.Snapshot`) instead of a reference to the live craft's module data. |
| [RevertRelease](RevertRelease/src/RevertRelease.cs) | Releases the revert tracker's vessel (`StateReversionTracker._activeVessel`) after a revert, and the launch record when the revert data is reset. |
| [MessagePoolClear](MessagePoolClear/src/MessagePoolClear.cs) | Clears the vessel (`VesselMessage.Vessel`) from vessel messages when they are recycled into the message pool. |
| [GantryRelease](GantryRelease/src/GantryRelease.cs) | Releases the vessel the launch-pad gantry measured (`PositionGantryByVesselSize`) once the gantry is placed. |

**Install all four for the full effect.** A single reference to any vessel of an earlier flight keeps that whole flight
in memory, so the memory is only freed once all four references are gone. Each mod is independent and safe to remove.

## Results

Test flight: Redux only (no other mods except a test harness), a save on the pad with 20 other craft; climb to 5 km and
revert to launch, 3 times. After each revert a GC is forced and the simulation objects of earlier flights that are still
alive are counted.

| Mods installed | Earlier-flight sim objects alive after revert 1 / 2 / 3 | Mono used after GC, revert 3 |
|---|---|---|
| none | 248 / 496 / 744 | 2,918 MB |
| ExitDataSnapshot | 248 / 496 / 496 | 2,935 MB |
| + RevertRelease | 248 / 496 / 496 | 3,291 MB |
| + MessagePoolClear | 248 / 248 / 248 | 2,652 MB |
| **all four** | **0 / 0 / 0** | **2,003 MB** |

248 sim objects = 20 vessels. Without the mods, memory grew by about 600-800 MB per revert in these flights.

Known limit: reverting to the VAB after a launch from the VAB still keeps earlier flights in memory; these four mods
cover Revert to Launch.

## Install

Download the zips from the release and copy each mod folder into `<KSP2>/mods/`.

## Build

Each mod is a SpaceWarp 2 mod using Harmony. `./build.sh` builds all four against the installed game (`KSP2=` path to the
game folder; `CSC=` path to Roslyn `csc.exe`) and copies them to `<game>/mods/<Mod>/`; `NOINSTALL=1` builds only, and
`PACK=1` also writes zips to `dist/`.

MIT licence.
