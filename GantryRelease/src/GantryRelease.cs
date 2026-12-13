using System;
using HarmonyLib;
using KSP.Animation;
using KSP.Sim.impl;
using Redux.ExtraModTypes;
using UnityEngine;

namespace GantryRelease
{
    // 13 Dec 2026. One issue: the launch-pad gantry keeps the last vessel it measured.
    // Game code (Ksp2Redux 26w47a, PositionGantryByVesselSize.cs): _targetVesselBehavior (:70) / _initVesselComponent (:72) are set before each
    // placement (:120, :136, :242) and read only while placing (UpdateGantryPosition :250-258 and GetSigned... :200); never cleared.
    // Evidence: kztest 20261213-100410 (revert-census, bare + ExitDataSnapshot + RevertRelease + MessagePoolClear): the only live edge left to the
    // old craft is PositionGantryByVesselSize._targetVesselBehavior -> VesselBehavior; 248 old sim objects (20 vessels) held after every revert.
    // Fix: once the gantry is placed (_gantryRepositioned), null both.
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
