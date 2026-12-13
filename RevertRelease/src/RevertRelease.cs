using System;
using Game.Data;
using HarmonyLib;
using KSP.Sim;
using KSP.Sim.impl;
using Redux.ExtraModTypes;
using UnityEngine;

namespace RevertRelease
{
    // 13 Dec 2026. The game's revert tracker keeps one whole craft for the rest of the session (release test, kztest runs
    // 20261213-084715 / 085054: nulling these two fields on the main menu freed 20 vessels' sim objects and 451 MB of Mono heap).
    // StateReversionTracker.cs (Ksp2Redux 26w47a):
    //   _activeVessel (:89) is written and read only inside the DelayedStateSave callback (:313-323) - never read afterwards.
    //   exitDataVAB (:81) is read later: PositionGantryByVesselSize (:228) and the VAB-launch callback (:375), so it stays during a session.
    //   ResetRevertDataAction.DoAction (:49-55, quit to menu) clears the save buffers but neither field; Shutdown (:145-152) only unsubscribes.
    // So: after a revert, let go of _activeVessel; when the revert data is reset (session end), also exitDataVAB.
    public class RevertReleasePlugin : KerbalMod
    {
        public override void OnInitialized()
        {
            base.OnInitialized();
            try { new Harmony("RevertRelease").PatchAll(typeof(RevertReleasePlugin).Assembly); Debug.Log("[RevertRelease] patched"); }
            catch (Exception e) { Debug.LogError("[RevertRelease] not patched: " + e.Message); }
        }
    }

    static class Fields
    {
        internal static readonly AccessTools.FieldRef<StateReversionTracker, VesselComponent> ActiveVessel =
            AccessTools.FieldRefAccess<StateReversionTracker, VesselComponent>("_activeVessel");
        internal static readonly AccessTools.FieldRef<StateReversionTracker, SerializedAssembly> ExitDataVAB =
            AccessTools.FieldRefAccess<StateReversionTracker, SerializedAssembly>("exitDataVAB");
        internal static readonly AccessTools.FieldRef<StateReversionTracker.ResetRevertDataAction, StateReversionTracker> Tracker =
            AccessTools.FieldRefAccess<StateReversionTracker.ResetRevertDataAction, StateReversionTracker>("_tracker");
    }

    [HarmonyPatch(typeof(StateReversionTracker), "OnRevertToLaunch")]
    static class AfterRevertToLaunch
    {
        static void Postfix(StateReversionTracker __instance)
        {
            if (Fields.ActiveVessel(__instance) == null) return;
            Fields.ActiveVessel(__instance) = null;
            Debug.Log("[RevertRelease] revert to launch: let go of the launched vessel (_activeVessel)");
        }
    }

    [HarmonyPatch(typeof(StateReversionTracker), "OnRevertToVAB")]
    static class AfterRevertToVAB
    {
        static void Postfix(StateReversionTracker __instance)
        {
            if (Fields.ActiveVessel(__instance) == null) return;
            Fields.ActiveVessel(__instance) = null;
            Debug.Log("[RevertRelease] revert to VAB: let go of the launched vessel (_activeVessel)");
        }
    }

    [HarmonyPatch(typeof(StateReversionTracker.ResetRevertDataAction), "DoAction")]
    static class OnResetRevertData
    {
        static void Postfix(StateReversionTracker.ResetRevertDataAction __instance)
        {
            var t = Fields.Tracker(__instance);
            if (t == null) return;
            bool had = Fields.ExitDataVAB(t) != null || Fields.ActiveVessel(t) != null;
            Fields.ExitDataVAB(t) = null;
            Fields.ActiveVessel(t) = null;
            if (had) Debug.Log("[RevertRelease] revert data reset: let go of exitDataVAB and _activeVessel");
        }
    }
}
