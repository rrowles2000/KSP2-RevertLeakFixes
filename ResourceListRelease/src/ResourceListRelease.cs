using System;
using System.Runtime.CompilerServices;
using HarmonyLib;
using KSP.Api.CoreTypes;
using KSP.Game;
using Redux.ExtraModTypes;
using UnityEngine;

namespace ResourceListRelease
{
    // Leaks L6880b8 and Lfc81b4: after a flight the old ViewDataProvider still reaches the last craft through its
    // ResourceDataProvider: PartContainers has one entry per part that holds resources, each with that part (_associatedPart), and
    // the entries of NonStageableResources hold the craft's resource container. Its Reset lets go of the craft but leaves both
    // lists full; only SyncTo and a staging or part change empty them, and they fill them again.
    // Runs once each time ViewDataProvider shuts down: on leaving to the menu, on a revert and on a load. That provider is not used
    // again: each load makes a new ViewController with new providers. It has unsubscribed from its messages by then.
    // The lists are emptied without telling the display, which reads them only when told of a change, so no rows are touched.
    // The VAB does not use this class. StagingDataRelease clears another field of this provider at the same moment; both can run.
    public class ResourceListReleasePlugin : KerbalMod
    {
        public override void OnInitialized()
        {
            base.OnInitialized();
            try
            {
                RuntimeHelpers.RunClassConstructor(typeof(Fields).TypeHandle);   // a renamed game field stops here: nothing is patched
                var h = new Harmony("ResourceListRelease");
                h.PatchAll(typeof(ResourceListReleasePlugin).Assembly);
                Debug.Log("[ResourceListRelease] patched");
                RevertLeakFixes.PatchCheck.Watch(h, "ResourceListRelease");
            }
            catch (Exception e) { Debug.LogError("[ResourceListRelease] not patched: " + e); }
        }

        static bool failed;
        internal static void Failed(Exception e)
        {
            if (failed) return;
            failed = true;
            Debug.LogError("[ResourceListRelease] release failed (logged once): " + e);
        }
    }

    static class Fields
    {
        internal static readonly AccessTools.FieldRef<ResourceDataProvider, ContextListProperty<ResourceInfoDataContext>> NonStageable =
            AccessTools.FieldRefAccess<ResourceDataProvider, ContextListProperty<ResourceInfoDataContext>>("NonStageableResources");
    }

    [HarmonyPatch(typeof(ViewDataProvider), nameof(ViewDataProvider.Shutdown))]
    static class AfterShutdown
    {
        // a finalizer also runs when Shutdown throws; being void, it passes the exception on
        static void Finalizer(ViewDataProvider __instance)
        {
            try { Release(__instance.ResourceDataProvider); }
            catch (Exception e) { ResourceListReleasePlugin.Failed(e); }
        }

        static void Release(ResourceDataProvider data)
        {
            if (data == null) return;
            var parts = data.PartContainers;
            var resources = Fields.NonStageable(data);
            int p = parts?.Count ?? 0, r = resources?.Count ?? 0;
            if (p + r == 0) return;
            parts?.ClearInternal(fireEvent: false);
            resources?.ClearInternal(fireEvent: false);
            Debug.Log("[ResourceListRelease] flight data shut down: let go of " + p + " parts with resources, " + r + " other resources");
        }
    }
}
