using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using HarmonyLib;
using KSP.Sim.impl;
using Redux.ExtraModTypes;
using UnityEngine;

namespace DebrisListRelease
{
    // Found by reading the code (no leak ID): UniverseModel._tempStorageAlLDebris. Each time a piece of debris becomes a vessel,
    // CheckDebrisBudget lists all debris to see if there is too much. It empties the list before use, not after, and UniverseModel
    // lives as long as the game program, so the debris of the last game (with its parts) stays until the next debris is made.
    // Runs at the end of every SpaceSimulation.UnloadAll: on leaving to the menu, on a revert and on a load. All sim objects are
    // destroyed by then. CheckDebrisBudget is the only user of the list; it is not emptied there, as that method can still be
    // working through it when a removal calls it again.
    public class DebrisListReleasePlugin : KerbalMod
    {
        public override void OnInitialized()
        {
            base.OnInitialized();
            try
            {
                RuntimeHelpers.RunClassConstructor(typeof(Fields).TypeHandle);   // a renamed game field stops here: nothing is patched
                var h = new Harmony("DebrisListRelease");
                h.PatchAll(typeof(DebrisListReleasePlugin).Assembly);
                Debug.Log("[DebrisListRelease] patched");
                RevertLeakFixes.PatchCheck.Watch(h, "DebrisListRelease");
            }
            catch (Exception e) { Debug.LogError("[DebrisListRelease] not patched: " + e); }
        }

        static bool failed;
        internal static void Failed(Exception e)
        {
            if (failed) return;
            failed = true;
            Debug.LogError("[DebrisListRelease] release failed (logged once): " + e);
        }
    }

    static class Fields
    {
        internal static readonly AccessTools.FieldRef<UniverseModel, List<SimulationObjectModel>> Debris =
            AccessTools.FieldRefAccess<UniverseModel, List<SimulationObjectModel>>("_tempStorageAlLDebris");
    }

    [HarmonyPatch(typeof(SpaceSimulation), nameof(SpaceSimulation.UnloadAll))]
    static class AfterUnload
    {
        // a finalizer also runs when UnloadAll throws; being void, it passes the exception on
        static void Finalizer(SpaceSimulation __instance)
        {
            try
            {
                var universe = __instance.UniverseModel;
                var list = universe is null ? null : Fields.Debris(universe);
                int n = list?.Count ?? 0;
                if (n == 0) return;
                list.Clear();
                Debug.Log("[DebrisListRelease] simulation unloaded: let go of " + n + " pieces of debris");
            }
            catch (Exception e) { DebrisListReleasePlugin.Failed(e); }
        }
    }
}
