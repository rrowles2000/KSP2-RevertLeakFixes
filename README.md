# KSP2 Redux: memory leak fixes

Small mods that free memory KSP2 Redux keeps after a flight, a revert, a visit to the VAB or a return to the main menu.
Without them, earlier flights stay in memory and memory use grows the longer you play. **Each mod fixes one cause**, works on
its own and is safe to remove.

The repository holds 63 mods. 61 of them have been flown together; two have not (see the end of the list).

**[LeakPack](LeakPack/README.md) is all of them in one mod**, with a switch for each fix. Use either the pack or the single mods.

These are stopgap mods. They will be retired as soon as Redux includes equivalent changes. Thanks to the Redux team
for keeping KSP2 going.

Tested on **Redux 0.2.9.0 beta 26w47a** (Unity 6000.6.8f1). Requires SpaceWarp 2.

## The mods

A single reference to any craft of an earlier flight keeps that whole flight in memory, so memory is often freed only once
several references are gone. Install the whole set for the full effect.

### Revert to Launch (the first four)

| Mod | What it does |
|---|---|
| [ExitDataSnapshot](ExitDataSnapshot/src/ExitDataSnapshot.cs) | Stores the revert tracker's launch record (`StateReversionTracker.exitDataVAB`) as a snapshot (the game's own `SerializedModuleData.Snapshot`) instead of a reference to the live craft's module data. |
| [RevertRelease](RevertRelease/src/RevertRelease.cs) | Releases the revert tracker's vessel (`StateReversionTracker._activeVessel`) after a revert, and the launch record when the revert data is reset. |
| [MessagePoolClear](MessagePoolClear/src/MessagePoolClear.cs) | Clears the vessel (`VesselMessage.Vessel`) from vessel messages when they are recycled into the message pool. |
| [GantryRelease](GantryRelease/src/GantryRelease.cs) | Releases the vessel the launch-pad gantry measured (`PositionGantryByVesselSize`) once the gantry is placed. |

### While playing: reverts, loads, the VAB and leaving a flight

| Mod | What it does |
|---|---|
| [ActionGroupRelease](ActionGroupRelease/src/ActionGroupRelease.cs) | Frees memory after a scene change: part actions stop listening to the part data when the part's module is destroyed. |
| [AtmosphereRendererRelease](AtmosphereRendererRelease/src/AtmosphereRendererRelease.cs) | Fixes a list that grew with every load: both atmosphere shells of an unloaded planet are taken off the drawing list, not just the outer one. |
| [CameraVesselRelease](CameraVesselRelease/src/CameraVesselRelease.cs) | Frees memory after leaving a flight: the closed flight camera lets go of the last craft and planet it was showing. |
| [ColorPickerSaveRelease](ColorPickerSaveRelease/src/ColorPickerSaveRelease.cs) | Frees memory after leaving the VAB: the color picker's campaign save entry stops referring to the closed picker (saved data kept). |
| [CrewPortraitRelease](CrewPortraitRelease/src/CrewPortraitRelease.cs) | Frees memory after leaving a flight: the crew portrait panel takes its data out of the flight's shared data when it is closed. |
| [DebrisListRelease](DebrisListRelease/src/DebrisListRelease.cs) | Frees memory after leaving a flight: the list used to check the debris limit is emptied, so debris of the last game is not kept. |
| [DetachedPartsRelease](DetachedPartsRelease/src/DetachedPartsRelease.cs) | Frees memory after leaving a flight: the simulation forgets which craft each part came from once everything has been unloaded. |
| [DragRelease](DragRelease/src/DragRelease.cs) | Frees memory after leaving a flight: the drag calculation lets go of the last craft's parts once the simulation stops. |
| [EngineColliderPrune](EngineColliderPrune/src/EngineColliderPrune.cs) | Frees memory after a revert: removes destroyed parts from the engines' collider lookup. |
| [GoButtonRelease](GoButtonRelease/src/GoButtonRelease.cs) | Frees memory after leaving a flight: the GO button stops listening to the staging data when it is removed. |
| [GroundContactRelease](GroundContactRelease/src/GroundContactRelease.cs) | Frees memory after leaving a flight: the mission tracker lets go of the last craft whose ground speed it was watching. |
| [HudLabelsRelease](HudLabelsRelease/src/HudLabelsRelease.cs) | Frees memory after leaving a flight: the closed name labels of the flight display let go of the last crafts and waypoints. |
| [ImpactForecastRevertRelease](ImpactForecastRevertRelease/src/ImpactForecastRevertRelease.cs) | Frees memory after a revert or on entering the VAB: the landing forecast lets go of a craft that is no longer in the game. |
| [ListViewRelease](ListViewRelease/src/ListViewRelease.cs) | Frees memory after a window is closed for good: its lists stop listening to game data that lives on, so the closed window can be freed. |
| [ManeuverRelease](ManeuverRelease/src/ManeuverRelease.cs) | Frees memory after leaving a flight: the maneuver planner lets go of the last craft when the simulation is unloaded. |
| [MapListRelease](MapListRelease/src/MapListRelease.cs) | Frees memory after closing the map: the list of map entries by type lets go of the closed map's entries, and with them the old craft. |
| [OABEventsRelease](OABEventsRelease/src/OABEventsRelease.cs) | Frees memory after leaving the VAB: releases the VAB UI events the console keeps. |
| [OABStatsHomeWorld](OABStatsHomeWorld/src/OABStatsHomeWorld.cs) | Frees memory after a revert: the VAB part stats follow the current home world instead of keeping the previous one. |
| [PlumeSourceRelease](PlumeSourceRelease/src/PlumeSourceRelease.cs) | Frees memory in the VAB after a flight: the engine plume list lets go of engines that no longer exist, and with them the old craft. |
| [ProbeCamRelease](ProbeCamRelease/src/ProbeCamRelease.cs) | Frees memory after a scene change: a probe part's portrait camera lets go of the part when the part is unloaded. |
| [ResearchWindowRelease](ResearchWindowRelease/src/ResearchWindowRelease.cs) | Frees memory after leaving a flight: the closed research inventory window and the last craft's science storage are let go. |
| [ResourceListRelease](ResourceListRelease/src/ResourceListRelease.cs) | Frees memory after leaving a flight: the resource display empties its lists of the last craft's fuel tanks and resources when it shuts down. |
| [SavedGameRelease](SavedGameRelease/src/SavedGameRelease.cs) | Frees memory after loading a game: the science manager lets go of the loading steps, and the save they carried, once its data is ready. |
| [ScannerWindowRevertRelease](ScannerWindowRevertRelease/src/ScannerWindowRevertRelease.cs) | Frees memory after a revert or on entering the VAB: the closed resource scanner window lets go of a craft that is no longer in the game. |
| [ScienceWindowRelease](ScienceWindowRelease/src/ScienceWindowRelease.cs) | Frees memory after a load: the debug science window's vessel list is emptied before each load fills it again, so craft from earlier loads are not kept. |
| [StagingDataRelease](StagingDataRelease/src/StagingDataRelease.cs) | Frees memory after leaving a flight: the staging and resource displays let go of the last craft's delta-v and staging data when they shut down. |
| [StagingPanelRelease](StagingPanelRelease/src/StagingPanelRelease.cs) | Frees memory after leaving a flight or the VAB: the staging panel no longer leaves an unused link behind that keeps the closed panel in memory. |
| [TerrainDataRelease](TerrainDataRelease/src/TerrainDataRelease.cs) | Frees memory after leaving a flight: a destroyed planet surface lets go of its terrain height data. |
| [ViewMapRelease](ViewMapRelease/src/ViewMapRelease.cs) | Frees memory during a long session: the table that matches parts to their visible objects drops the entries the game only blanks. |

### On the main menu

| Mod | What it does |
|---|---|
| [CameraHistoryRelease](CameraHistoryRelease/src/CameraHistoryRelease.cs) | Frees memory on the main menu: the check for sudden camera jumps lets go of the last flight's camera, and with it the old craft. |
| [CameraManagerRelease](CameraManagerRelease/src/CameraManagerRelease.cs) | Frees memory on the main menu: the graphics, reflection and post-processing managers let go of the last game's camera manager. |
| [ClosedWindowRelease](ClosedWindowRelease/src/ClosedWindowRelease.cs) | Frees memory on the main menu: the interface lets go of the flight, space center, research, map and pause windows that were closed with the last game. |
| [CrewCamRelease](CrewCamRelease/src/CrewCamRelease.cs) | Frees memory on the main menu: the crew portrait cameras let go of their destroyed parent object. |
| [EclipseTableRelease](EclipseTableRelease/src/EclipseTableRelease.cs) | Frees memory on the main menu: the eclipse shadow tables let go of the last game's planets. |
| [FlareTransformRelease](FlareTransformRelease/src/FlareTransformRelease.cs) | Frees memory on the main menu: the graphics manager lets go of the last game's sun flare, and with it the planets. |
| [FlightCameraRelease](FlightCameraRelease/src/FlightCameraRelease.cs) | Frees memory on the main menu: water, reflections and lens flares let go of the last game's cameras. |
| [FlightViewRelease](FlightViewRelease/src/FlightViewRelease.cs) | Frees memory on the main menu: eight places let go of the last game's flight view. |
| [FloodFillRelease](FloodFillRelease/src/FloodFillRelease.cs) | Frees memory on the main menu: the fuel flow search lets go of the last game's parts. |
| [ForceArrowRelease](ForceArrowRelease/src/ForceArrowRelease.cs) | Frees memory on the main menu: the force arrow display lets go of its destroyed arrows and of the last craft. |
| [FrameSnapRelease](FrameSnapRelease/src/FrameSnapRelease.cs) | Frees memory on the main menu: the moving reference frame lets go of the last game's objects. |
| [HitListRelease](HitListRelease/src/HitListRelease.cs) | Frees memory on the main menu: the right-click panel lets go of the last things that were under the mouse. |
| [ImpactForecastRelease](ImpactForecastRelease/src/ImpactForecastRelease.cs) | Frees memory on the main menu: the landing forecast lets go of the last craft it made a forecast for. |
| [KscReferenceRelease](KscReferenceRelease/src/KscReferenceRelease.cs) | Frees memory on the main menu: the kerbal roster lets go of the last game's space center. |
| [LaunchpadListRelease](LaunchpadListRelease/src/LaunchpadListRelease.cs) | Tidies up on the main menu: the launchpad window lets go of the destroyed parent object of its craft list. |
| [LocalizeTargetRelease](LocalizeTargetRelease/src/LocalizeTargetRelease.cs) | Frees memory on the main menu: translation helpers whose text no longer exists let go of it. |
| [MenuCameraRelease](MenuCameraRelease/src/MenuCameraRelease.cs) | Frees memory on the main menu: the graphics manager lets go of the first main menu's camera. |
| [PlanetFrameRelease](PlanetFrameRelease/src/PlanetFrameRelease.cs) | Frees memory on the main menu: the finished game's reference frame lets go of the last planet it followed, and so of the planets' surfaces. |
| [PostProcessRelease](PostProcessRelease/src/PostProcessRelease.cs) | On the main menu, removes the screen effects (exposure, bloom, colour) of the last game's planet and sun, so the next load builds them fresh. |
| [RenderHookRelease](RenderHookRelease/src/RenderHookRelease.cs) | Frees memory at the main menu: the renderer lets go of the last flight's drawing effects that are no longer in use. |
| [RenderMaterialRelease](RenderMaterialRelease/src/RenderMaterialRelease.cs) | Frees memory on the main menu: atmosphere, sun visibility and VAB sky let go of materials the game has already destroyed. |
| [ResourceFlowRelease](ResourceFlowRelease/src/ResourceFlowRelease.cs) | Frees memory on the main menu: the resource flow calculation lets go of the last game's vessels. |
| [RosterBoothRelease](RosterBoothRelease/src/RosterBoothRelease.cs) | Frees memory on the main menu: the kerbal roster lets go of the last game's portrait photo booth. |
| [ScannerWindowRelease](ScannerWindowRelease/src/ScannerWindowRelease.cs) | Frees memory on the main menu: the resource gathering window lets go of the last craft it was opened for. |
| [SceneLightRelease](SceneLightRelease/src/SceneLightRelease.cs) | Frees memory on the main menu: the lighting and lens flares let go of the last game's sun lights. |
| [StructuralForceRelease](StructuralForceRelease/src/StructuralForceRelease.cs) | Frees memory on the main menu: the structural physics lets go of the last game's parts. |
| [TerrainReferenceRelease](TerrainReferenceRelease/src/TerrainReferenceRelease.cs) | Frees memory on the main menu: the atmosphere rendering lets go of the last game's planet surface. |
| [TerrainVesselRelease](TerrainVesselRelease/src/TerrainVesselRelease.cs) | Frees memory on the main menu: destroyed planet terrain lets go of the last vessel. |

### Not in the tested set

| Mod | What it does |
|---|---|
| [MenuRelease](MenuRelease/src/MenuRelease.cs) | Frees memory on the main menu: references the game and Redux keep to the last game's vessels and planets are cleared when you leave to the main menu, instead of at the next load. |
| [WindSamplerRelease](WindSamplerRelease/src/WindSamplerRelease.cs) | Frees memory after a camera change: plants let go of the wind-sampler renderers that were replaced. |

## Results

"Old objects" are simulation objects (craft, parts, planets) of earlier flights that are still alive after a forced garbage
collection. Memory is Mono memory in use after that collection. All flights ran Redux with only these mods and a test harness.

### Full VAB test (24 December 2026)

A save with 20 craft and a 208-part test craft: four launches, the map, a revert to the VAB, leaving a flight for the VAB, a
revert to launch, the main menu, a second load and the main menu again. The first column already had 50 of these mods installed;
this test has not been flown without any. The test save was also cleaned of data from mods that were not installed between the
two flights, which may account for a small part of the memory difference.

| When | Old objects: 50 mods | 61 mods | Memory: 50 mods | 61 mods |
|---|---|---|---|---|
| After the revert to the VAB | 458 | **19** | 2,392 MB | **1,967 MB** |
| After leaving a flight for the VAB | 667 | **209** | 2,790 MB | **1,949 MB** |
| After the revert to launch | 1,105 | **0** | 3,007 MB | **2,014 MB** |
| Main menu, first visit | 899 | **3** | 1,666 MB | **506 MB** |
| Main menu, second visit | 896 | **3** | 1,734 MB | **516 MB** |

### Leaving a flight for the VAB, three times in a row

| Old objects after exit 1 / 2 / 3 | |
|---|---|
| Without ViewMapRelease (60 mods) | 209 / 418 / 627 |
| With ViewMapRelease (61 mods) | **209 / 209 / 209** |

### Revert to Launch, the first four mods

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

## Known limits

- The last craft left for the VAB (Esc menu) stays in memory until the next revert, load or main menu. It no longer adds up.
- Small leaks remain at the main menu; the largest measured holds about 150 KB.
- Not tested: use together with other gameplay mods, long sessions, and craft lost in crashes.

## Install

The [releases](https://github.com/rrowles2000/KSP2-RevertLeakFixes/releases) hold the first four mods only: copy each mod folder
into `<KSP2>/mods/`. The others have to be built from this repository for now.

To undo a mod, close the game and delete its folder from `<KSP2>/mods/`.

## Build

Each mod is a SpaceWarp 2 mod; some use Harmony. `./build.sh` builds every mod except MenuRelease against the installed game
(`KSP2=` path to the game folder; `CSC=` path to Roslyn `csc.exe`; needs mono) and copies them to `<game>/mods/<Mod>/`. This
includes WindSamplerRelease, which is not in the tested set. `<Mod>/build.sh` builds one mod. `NOINSTALL=1` builds only, and
`PACK=1` also writes zips to `dist/`.

MIT licence.
