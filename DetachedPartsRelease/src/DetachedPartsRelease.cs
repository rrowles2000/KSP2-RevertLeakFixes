using System;
using System.Runtime.CompilerServices;
using HarmonyLib;
using KSP.Sim.impl;
using Redux.ExtraModTypes;
using UnityEngine;

namespace DetachedPartsRelease
{
    // Holds the last craft at the main menu (route SpaceSimulation.DetachedPartsScienceStorage; no leak ID of its own).
    // SpaceSimulation keeps three lists of which vessel a detached part came from: science storage, mission progress, travel history.
    // UnloadAll empties them first (UnloadView) and destroys the sim objects afterwards. Destroying a part detaches its neighbours
    // (PartComponent.DetachFromOwner > PartOwnerComponent.DetachPart), which fills the lists again. In flight the next late update
    // empties them (PromoteOrphanedParts), but the simulation has stopped getting updates by then.
    // Runs at the end of every UnloadAll: on leaving to the menu, on a revert and on a load. All sim objects are destroyed by then, in
    // the same call; views destroyed at the end of the frame add nothing, as the model-view map is empty. Only
    // PromoteOrphanedParts reads the lists, and the next load makes a new SpaceSimulation.
    public class DetachedPartsReleasePlugin : KerbalMod
    {
        public override void OnInitialized()
        {
            base.OnInitialized();
            try
            {
                RuntimeHelpers.RunClassConstructor(typeof(Fields).TypeHandle);   // a renamed game field stops here: nothing is patched
                var h = new Harmony("DetachedPartsRelease");
                h.PatchAll(typeof(DetachedPartsReleasePlugin).Assembly);
                Debug.Log("[DetachedPartsRelease] patched");
                RevertLeakFixes.PatchCheck.Watch(h, "DetachedPartsRelease");
            }
            catch (Exception e) { Debug.LogError("[DetachedPartsRelease] not patched: " + e); }
        }

        static bool failed;
        internal static void Failed(Exception e)
        {
            if (failed) return;
            failed = true;
            Debug.LogError("[DetachedPartsRelease] release failed (logged once): " + e);
        }
    }

    static class Fields { }     // the three lists are public

    [HarmonyPatch(typeof(SpaceSimulation), nameof(SpaceSimulation.UnloadAll))]
    static class AfterUnload
    {
        // a finalizer also runs when UnloadAll throws; being void, it passes the exception on
        static void Finalizer(SpaceSimulation __instance)
        {
            try { Release(__instance); }
            catch (Exception e) { DetachedPartsReleasePlugin.Failed(e); }
        }

        static void Release(SpaceSimulation sim)
        {
            int science = sim.DetachedPartsScienceStorage?.Count ?? 0, mission = sim.DetachedPartsMissionProgress?.Count ?? 0,
                travel = sim.DetachedPartsTravelHistory?.Count ?? 0;
            if (science + mission + travel == 0) return;
            sim.DetachedPartsScienceStorage?.Clear();
            sim.DetachedPartsMissionProgress?.Clear();
            sim.DetachedPartsTravelHistory?.Clear();
            Debug.Log("[DetachedPartsRelease] simulation unloaded: let go of " + science + " science, " + mission + " mission and " + travel + " travel records");
        }
    }
}
