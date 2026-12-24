using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using HarmonyLib;
using KSP.Sim.DeltaV;
using KSP.Sim.Maneuver;
using KSP.Sim.impl;
using Redux.ExtraModTypes;
using UnityEngine;

namespace ManeuverRelease
{
    // Holds the last craft at the main menu (route SpaceSimulation.maneuvers; no leak ID of its own).
    // ManeuverProvider.Dispose unsubscribes but keeps _activeVesselPlan, _stagingComponent and the stage lists of the last burn
    // (_usedStages, _burnStages). A "no vessel" message clears only _activeVesselPlan.
    // Runs once per simulation, at the end of Dispose (called only by SpaceSimulation.UnloadAll): on leaving to the menu, on a revert
    // and on a load. The provider is not used again: each load makes a new SpaceSimulation with a new one. Its display
    // callbacks all check _activeVesselPlan for null first.
    public class ManeuverReleasePlugin : KerbalMod
    {
        public override void OnInitialized()
        {
            base.OnInitialized();
            try
            {
                RuntimeHelpers.RunClassConstructor(typeof(Fields).TypeHandle);   // a renamed game field stops here: nothing is patched
                var h = new Harmony("ManeuverRelease");
                h.PatchAll(typeof(ManeuverReleasePlugin).Assembly);
                Debug.Log("[ManeuverRelease] patched");
                RevertLeakFixes.PatchCheck.Watch(h, "ManeuverRelease");
            }
            catch (Exception e) { Debug.LogError("[ManeuverRelease] not patched: " + e); }
        }

        static bool failed;
        internal static void Failed(Exception e)
        {
            if (failed) return;
            failed = true;
            Debug.LogError("[ManeuverRelease] release failed (logged once): " + e);
        }
    }

    static class Fields
    {
        internal static readonly AccessTools.FieldRef<ManeuverProvider, ManeuverPlanComponent> Plan =
            AccessTools.FieldRefAccess<ManeuverProvider, ManeuverPlanComponent>("_activeVesselPlan");
        internal static readonly AccessTools.FieldRef<ManeuverProvider, StagingComponent> Staging =
            AccessTools.FieldRefAccess<ManeuverProvider, StagingComponent>("_stagingComponent");
        internal static readonly AccessTools.FieldRef<ManeuverProvider, List<DeltaVStageInfo>> UsedStages =
            AccessTools.FieldRefAccess<ManeuverProvider, List<DeltaVStageInfo>>("_usedStages");
        internal static readonly AccessTools.FieldRef<ManeuverProvider, List<OdeSolverStageComponent>> BurnStages =
            AccessTools.FieldRefAccess<ManeuverProvider, List<OdeSolverStageComponent>>("_burnStages");
    }

    [HarmonyPatch(typeof(ManeuverProvider), nameof(ManeuverProvider.Dispose))]
    static class AfterDispose
    {
        // a finalizer also runs when Dispose throws; being void, it passes the exception on
        static void Finalizer(ManeuverProvider __instance)
        {
            try { Release(__instance); }
            catch (Exception e) { ManeuverReleasePlugin.Failed(e); }
        }

        static void Release(ManeuverProvider provider)
        {
            bool plan = !(Fields.Plan(provider) is null), staging = !(Fields.Staging(provider) is null);
            int stages = (Fields.UsedStages(provider)?.Count ?? 0) + (Fields.BurnStages(provider)?.Count ?? 0);
            if (!plan && !staging && stages == 0) return;
            Fields.Plan(provider) = null;
            Fields.Staging(provider) = null;
            Fields.UsedStages(provider)?.Clear();
            Fields.BurnStages(provider)?.Clear();
            Debug.Log("[ManeuverRelease] planner disposed: let go of plan " + (plan ? 1 : 0) + ", staging " + (staging ? 1 : 0) + ", burn stages " + stages);
        }
    }
}
