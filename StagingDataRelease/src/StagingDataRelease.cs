using System;
using System.Runtime.CompilerServices;
using HarmonyLib;
using KSP.Game;
using KSP.Sim.impl;
using Redux.ExtraModTypes;
using UnityEngine;

namespace StagingDataRelease
{
    // Leak L110c6f: after a flight the old ViewDataProvider still reaches the last craft through two of its parts:
    // StagingDataProvider.VesselDeltaV and ResourceDataProvider._stagingComponent (both lead to the delta-v component, and on to
    // the parts). Their Reset lets go of the data source but not of these two fields.
    // Runs once each time ViewDataProvider shuts down: on leaving to the menu, on a revert and on a load. That provider is not used
    // again (each load makes a new ViewController with new providers) and every reader copes with null.
    // StagingDataProvider.Reset itself is left alone: the VAB has its own StagingDataProvider and sets VesselDeltaV itself.
    public class StagingDataReleasePlugin : KerbalMod
    {
        public override void OnInitialized()
        {
            base.OnInitialized();
            try
            {
                RuntimeHelpers.RunClassConstructor(typeof(Fields).TypeHandle);   // a renamed game field stops here: nothing is patched
                var h = new Harmony("StagingDataRelease");
                h.PatchAll(typeof(StagingDataReleasePlugin).Assembly);
                Debug.Log("[StagingDataRelease] patched");
                RevertLeakFixes.PatchCheck.Watch(h, "StagingDataRelease");
            }
            catch (Exception e) { Debug.LogError("[StagingDataRelease] not patched: " + e); }
        }

        static bool failed;
        internal static void Failed(Exception e)
        {
            if (failed) return;
            failed = true;
            Debug.LogError("[StagingDataRelease] release failed (logged once): " + e);
        }
    }

    static class Fields
    {
        internal static readonly AccessTools.FieldRef<ResourceDataProvider, StagingComponent> Staging =
            AccessTools.FieldRefAccess<ResourceDataProvider, StagingComponent>("_stagingComponent");
    }

    [HarmonyPatch(typeof(ViewDataProvider), nameof(ViewDataProvider.Shutdown))]
    static class AfterShutdown
    {
        // a finalizer also runs when Shutdown throws; being void, it passes the exception on
        static void Finalizer(ViewDataProvider __instance)
        {
            try { Release(__instance); }
            catch (Exception e) { StagingDataReleasePlugin.Failed(e); }
        }

        static void Release(ViewDataProvider data)
        {
            bool deltaV = false, staging = false;
            var s = data.StagingDataProvider;
            if (s != null && !(s.VesselDeltaV is null)) { s.VesselDeltaV = null; deltaV = true; }
            var r = data.ResourceDataProvider;     // its Reset has already unsubscribed from the staging component
            if (r != null && !(Fields.Staging(r) is null)) { Fields.Staging(r) = null; staging = true; }
            if (deltaV || staging)
                Debug.Log("[StagingDataRelease] flight data shut down: let go of" + (deltaV ? " delta-v" : "") + (deltaV && staging ? " and" : "") + (staging ? " staging" : ""));
        }
    }
}
