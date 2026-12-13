using System;
using HarmonyLib;
using KSP.Animation;
using KSP.Sim.impl;
using Redux.ExtraModTypes;
using UnityEngine;

namespace GantryRelease
{
    // 13 Dec 2026. Frees memory after Revert to Launch: the launch-pad gantry keeps the vessel it last measured
    // (_targetVesselBehavior / _initVesselComponent). Once the gantry is placed (_gantryRepositioned), both are released.
    // Measured: kztest 20261213-100410 (without) / 101040 (with: 0 earlier-flight objects after 3 reverts).
    public class GantryReleasePlugin : KerbalMod
    {
        public override void OnInitialized()
        {
            base.OnInitialized();
            try { new Harmony("GantryRelease").PatchAll(typeof(GantryReleasePlugin).Assembly); Debug.Log("[GantryRelease] patched"); }
            catch (Exception e) { Debug.LogError("[GantryRelease] not patched: " + e); }
        }
    }

    [HarmonyPatch(typeof(PositionGantryByVesselSize), "UpdateGantryPosition")]
    static class AfterPlace
    {
        static readonly AccessTools.FieldRef<PositionGantryByVesselSize, bool> Placed =
            AccessTools.FieldRefAccess<PositionGantryByVesselSize, bool>("_gantryRepositioned");
        static readonly AccessTools.FieldRef<PositionGantryByVesselSize, VesselBehavior> Target =
            AccessTools.FieldRefAccess<PositionGantryByVesselSize, VesselBehavior>("_targetVesselBehavior");
        static readonly AccessTools.FieldRef<PositionGantryByVesselSize, VesselComponent> Init =
            AccessTools.FieldRefAccess<PositionGantryByVesselSize, VesselComponent>("_initVesselComponent");

        static void Postfix(PositionGantryByVesselSize __instance)
        {
            if (!Placed(__instance) || (Target(__instance) == null && Init(__instance) == null)) return;
            Target(__instance) = null;
            Init(__instance) = null;
            Debug.Log("[GantryRelease] gantry placed: let go of the measured vessel");
        }
    }
}
