using System;
using Game.Data;
using HarmonyLib;
using KSP.Sim;
using KSP.Sim.impl;
using Redux.ExtraModTypes;
using UnityEngine;

namespace RevertRelease
{
    // 13 Dec 2026. Frees memory after Revert to Launch: releases the revert tracker's vessel (_activeVessel) after a revert,
    // and _activeVessel + the launch record (exitDataVAB) when the revert data is reset at the end of a session.
    // Measured: kztest 20261213-084715 / 085054 (releasing both on the main menu freed 20 vessels and 451 MB of Mono heap).
    public class RevertReleasePlugin : KerbalMod
    {
        public override void OnInitialized()
        {
            base.OnInitialized();
            try { var h = new Harmony("RevertRelease"); h.PatchAll(typeof(RevertReleasePlugin).Assembly); Debug.Log("[RevertRelease] patched"); RevertLeakFixes.PatchCheck.Watch(h, "RevertRelease"); }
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
