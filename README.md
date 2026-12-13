# KSP2 Redux: revert leak fixes

Four small mods. Each one fixes a single fault in the game code that keeps the old craft in memory after
**Revert to Launch**. Together they release every old craft after every revert. With all four
installed, a test flight with 3 reverts ends with **0 old simulation objects alive** and about
**1.3 GB less Mono heap** than without them.

They are written as mods so they can be used now. Each fault is a one-line or few-line fix in the game
source, and the suggested fixes are given below. These four mods are not needed once the fixes are in Redux.

Measured on **Redux beta 26w47a** (Ksp2Redux.dll 0.0.9818.22105, Unity 6000.6.8f1). Line numbers refer to
the decompiled Ksp2Redux.dll of that build.

| Mod | Fault | Suggested source fix |
|---|---|---|
| [ExitDataSnapshot](ExitDataSnapshot/src/ExitDataSnapshot.cs) | `StateReversionTracker.exitDataVAB` holds the **live** ModuleData of the launched craft | build it with `cloneModuleData: true` (or `SerializedModuleData.Snapshot`) |
| [RevertRelease](RevertRelease/src/RevertRelease.cs) | `StateReversionTracker._activeVessel` and `exitDataVAB` are never cleared | make `_activeVessel` a local; clear both in `ResetRevertDataAction` |
| [MessagePoolClear](MessagePoolClear/src/MessagePoolClear.cs) | 10 `VesselMessage` subclasses override `Clear()` without `base.Clear()`, so pooled messages keep their vessel | call `base.Clear()` |
| [GantryRelease](GantryRelease/src/GantryRelease.cs) | `PositionGantryByVesselSize` keeps the last vessel it measured | null the fields once the gantry is placed |

**Why all four are needed:** one live reference to any old vessel keeps the **whole old universe**
alive (the launched craft plus the save's other 20 vessels and everything they reference). So the
memory is released only when the last of the four references is gone. Each fix on its own shows little
or nothing.

## Evidence

Test flight: game with Redux only (no other mods except our test harness), a save on the pad with 20
other craft. Each cycle climbs to 5 km and reverts to launch, 3 times. After each revert we force a GC
and count the simulation objects of earlier flights that are still alive, using weak references taken at
each load. At the end, a heap census walks every static, Unity object and GC handle and lists every
live -> old reference.

| Mods installed | Old sim objects alive after revert 1 / 2 / 3 | Mono used after GC, revert 3 | Heap only reachable through old craft |
|---|---|---|---|
| none (stock) | 248 / 496 / 744 ¹ | 2,918 MB ¹ | 1,045 MB ² |
| ExitDataSnapshot | 248 / 496 / 496 | 2,935 MB | 1,061 MB |
| + RevertRelease | 248 / 496 / 496 | 3,291 MB | 1,061 MB |
| + MessagePoolClear | 248 / 248 / 248 | 2,652 MB | n/a |
| **all four** | **0 / 0 / 0** | **2,003 MB** | **0 MB** |
| all but ExitDataSnapshot | 248 / 248 / 248 | 2,637 MB | 514 MB |

¹ Stock flights without the census: counts from one 4-revert flight (Mono used after GC 1,360 MB at start, 3,857 MB after revert 4),
2,918 MB from a second flight that also measured before each revert;
about +600 to +800 MB per revert. ² Stock census flight after 3 reverts.
248 sim objects = 20 vessels: the save's other craft, re-made by each revert, with the old copies kept.

Holder chains from the census (stock):

- `GameInstance.stateRevTracker.exitDataVAB` -> `SerializedPart.PartModulesState` -> `SerializedModuleData._dataObject`
  (the **live** ModuleData) -> `OnSymmetricalPropertyChanged` / `ModuleProperty.OnChangedValue` / `DataContext.actions` /
  `Data_Transmitter._resourceFlowRequestBroker` -> old `PartComponent` / `Module_*` -> old craft. (64 of 94 chains.)
- `StateReversionTracker._activeVessel` -> old `VesselComponent`.
- After those two were fixed, these were left: `VesselSituationChangedMessage.<Vessel>k__BackingField` (in the MessageCenter
  pool) -> old `VesselComponent`, and `PositionGantryByVesselSize._targetVesselBehavior` -> old `VesselBehavior`.

## The faults in the game code

### 1. exitDataVAB aliases the live craft (ExitDataSnapshot)

`StateReversionTracker.DelayedStateSave`, callback, else branch (launch that is not from a clean VAB), StateReversionTracker.cs:315:

```csharp
exitDataVAB = SerializationUtility.VesselToSerializable(_activeVessel.SimulationObject, isAutosave: false);
```

`SerializationUtility.SerializePart` (SerializationUtility.cs:225) uses `new SerializedPartModule(values, cloneModuleData: false)`,
so each entry is `new SerializedModuleData(moduleData)`, which keeps `_dataObject = moduleData`, the live instance
(SerializedModuleData.cs:104-111). The tracker keeps `exitDataVAB` for the rest of the session. After that, the only reader is
`PositionGantryByVesselSize.UpdateBasedOnLastSerializedAssembly` (:228), which reads only `location`.

**Fix:** capture a value copy here: `cloneModuleData: true` for this call, or `SerializedModuleData.Snapshot`, which already
exists for exactly this (:120, "decoupled from the source instance").
**The mod:** a postfix on the callback (`<>c__DisplayClass37_0.<DelayedStateSave>b__0`, found by signature). It runs after the
callback has written its save buffers, and replaces each aliasing entry with `SerializedModuleData.Snapshot(live)`
(1,648 entries on a 208-part craft, one time at launch).

Not checked: `LaunchFromVAB` (:385) stores the OAB's assembly. Whether that one aliases live data too has not been tested.

### 2. The tracker never lets go (RevertRelease)

- `_activeVessel` (:89) is written and read only inside the `DelayedStateSave` callback (:313-323), but it is a field, so the
  launched vessel stays referenced.
- `ResetRevertDataAction.DoAction` (:49-55, used on quit to menu) clears the save buffers but neither `exitDataVAB` nor
  `_activeVessel`, and `Shutdown()` (:145-152) only unsubscribes. So one whole craft generation lives until the game exits,
  even on the main menu. Nulling the two fields on the main menu freed 20 vessels and 451 MB.

**Fix:** make `_activeVessel` a local; in `ResetRevertDataAction.DoAction` also set `exitDataVAB = null`.
**The mod:** nulls `_activeVessel` after `OnRevertToLaunch` / `OnRevertToVAB`, and both fields after `ResetRevertDataAction.DoAction`.

### 3. Pooled vessel messages keep their vessel (MessagePoolClear)

`MessageCenter.RecycleMessage` (MessageCenter.cs:193-204) calls `message.Clear()` and pushes the message into a pool.
`VesselMessage.Clear()` sets `Vessel = null`, but these overrides do not call `base.Clear()`:

VesselChangingMessage.cs:17, VesselCommNetConnectionStatusChangedMessage.cs:21, VesselControlOwnerChangedMessage.cs:16,
VesselControlStateChangedMessage.cs:21, VesselDestroyedMessage.cs:22, VesselInsufficientControlMessage.cs:15,
VesselLaunchedMessage.cs:22, VesselLostControlMessage.cs:22, VesselScienceSituationChangedMessage.cs:21,
VesselSituationChangedMessage.cs:21 (VesselIdentityChangedMessage does call it).

So each pooled message keeps the last vessel it carried. After a revert, that is an old vessel.

**Fix:** add `base.Clear();` to each override. It may be worth checking other message bases for the same pattern.
**The mod:** a postfix on every `Clear()` override of a `VesselMessage` subclass that sets `Vessel = null`.

### 4. The launch-pad gantry keeps the last vessel (GantryRelease)

`PositionGantryByVesselSize._targetVesselBehavior` (:70) and `_initVesselComponent` (:72) are set before each placement
(:120, :136, :242) and read only while placing (`UpdateGantryPosition`, and `GetSignedOffsetBetweenVesselLocalAndBBFacingGantry` :200).
They are never cleared, and the gantry outlives the revert.

**Fix:** null both at the end of a successful `UpdateGantryPosition` (or in `OnDisable`).
**The mod:** exactly that, as a postfix that runs when `_gantryRepositioned` is true.

Not checked in game: how the gantry looks after a revert. By construction it is placed before the fields are nulled.

## Build / install

Each mod is a SpaceWarp 2 mod (`swinfo.json`, depends on SpaceWarp2) using Harmony. `./build.sh` builds all four against the
installed game (`KSP2=` path to the game folder; `CSC=` path to Roslyn `csc.exe`) and copies them to `<game>/mods/<Mod>/`;
`NOINSTALL=1` builds only, and `PACK=1` also writes zips to `dist/`. The mods are independent: install any subset.

MIT licence.
