using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using KSP.Animation;
using KSP.Sim.impl;
using Redux.ExtraModTypes;
using UnityEngine;

namespace GantryRelease
{
    // 13 Dec 2026. Frees memory after a revert: the launch-pad gantry keeps the vessel it last measured
    // (_targetVesselBehavior / _initVesselComponent). Once the gantry is placed (_gantryRepositioned), both are released.
    // 0.2.0: on a launch from the VAB the gantry's start-up routine (InitAndUpdateCoroutine) can still be waiting for the
    // vessel's bounds when the gantry is placed another way; with the vessel released that wait threw a NullReferenceException
    // (kztest 20261213-162112 with, 162653 without). The wait now reads "not ready" when the vessel was released, so the routine
    // simply stops where it would have thrown.
    // Measured: kztest 20261213-100410 (without) / 101040 (with: 0 earlier-flight objects after 3 reverts); VAB launch
    // 20261213-162653 (without: 953 earlier-flight sim objects held after each revert).
    public class GantryReleasePlugin : KerbalMod
    {
        public override void OnInitialized()
        {
            base.OnInitialized();
            try { var h = new Harmony("GantryRelease"); h.PatchAll(typeof(GantryReleasePlugin).Assembly); Debug.Log("[GantryRelease] patched"); RevertLeakFixes.PatchCheck.Watch(h, "GantryRelease"); }
            catch (Exception e) { Debug.LogError("[GantryRelease] not patched: " + e); }
        }
    }

    static class Gantry
    {
        internal static readonly AccessTools.FieldRef<PositionGantryByVesselSize, bool> Placed =
            AccessTools.FieldRefAccess<PositionGantryByVesselSize, bool>("_gantryRepositioned");
        internal static readonly AccessTools.FieldRef<PositionGantryByVesselSize, VesselBehavior> Target =
            AccessTools.FieldRefAccess<PositionGantryByVesselSize, VesselBehavior>("_targetVesselBehavior");
        internal static readonly AccessTools.FieldRef<PositionGantryByVesselSize, VesselComponent> Init =
            AccessTools.FieldRefAccess<PositionGantryByVesselSize, VesselComponent>("_initVesselComponent");
    }

    [HarmonyPatch(typeof(PositionGantryByVesselSize), "UpdateGantryPosition")]
    static class AfterPlace
    {
        static void Postfix(PositionGantryByVesselSize __instance)
        {
            if (!Gantry.Placed(__instance) || (Gantry.Target(__instance) == null && Gantry.Init(__instance) == null)) return;
            Gantry.Target(__instance) = null;
            Gantry.Init(__instance) = null;
            Debug.Log("[GantryRelease] gantry placed: let go of the measured vessel");
        }
    }

    // The start-up routine's wait conditions are compiler-made bool methods named after it; guard the ones that read the vessel.
    [HarmonyPatch]
    static class SafeWait
    {
        static IEnumerable<MethodBase> TargetMethods()
        {
            var field = AccessTools.Field(typeof(PositionGantryByVesselSize), "_targetVesselBehavior");
            foreach (var m in typeof(PositionGantryByVesselSize).GetMethods(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
            {
                if (m.ReturnType != typeof(bool) || m.GetParameters().Length != 0 || !m.Name.StartsWith("<InitAndUpdateCoroutine>", StringComparison.Ordinal)) continue;
                bool reads = false;
                try { reads = PatchProcessor.GetOriginalInstructions(m).Any(i => i.operand is FieldInfo f && f == field); } catch { }
                if (reads) yield return m;
            }
        }

        static bool Prefix(PositionGantryByVesselSize __instance, ref bool __result)
        {
            if (Gantry.Target(__instance) != null) return true;
            __result = false;      // vessel released: not ready (the routine stops here instead of throwing)
            return false;
        }
    }
}
