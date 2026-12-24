using System;
using HarmonyLib;
using KSP.UI.Flight;
using Redux.ExtraModTypes;
using UnityEngine;

namespace GoButtonRelease
{
    // Leaks L3687bc Lbb7e81 Lbc0242: the flight screen's GO button listens to three staging values (stage count, stage ready,
    // total delta-v) on the StagingDataProvider, which outlives it. Its OnDestroy ends its message subscriptions but not these
    // three, so the destroyed button stays in memory.
    // Runs whenever a GO button is destroyed, i.e. when the flight screen is taken down: leaving to the
    // menu, and on a revert or reload (each load rebuilds the flight screen). Done just before the game's own OnDestroy, so it still happens if that throws.
    public class GoButtonReleasePlugin : KerbalMod
    {
        public override void OnInitialized()
        {
            base.OnInitialized();
            try { var h = new Harmony("GoButtonRelease"); h.PatchAll(typeof(GoButtonReleasePlugin).Assembly); Debug.Log("[GoButtonRelease] patched"); RevertLeakFixes.PatchCheck.Watch(h, "GoButtonRelease"); }
            catch (Exception e) { Debug.LogError("[GoButtonRelease] not patched: " + e); }
        }
    }

    [HarmonyPatch(typeof(UIWidget_GoButton), "OnDestroy")]
    static class BeforeGoButtonDestroyed
    {
        static readonly System.Reflection.MethodInfo Dependency = AccessTools.PropertyGetter(typeof(UIWidget_GoButton), "Dependency");
        static bool failed;

        static void Prefix(UIWidget_GoButton __instance)
        {
            try
            {
                if (Dependency.Invoke(__instance, null) == null) return;
                __instance.InjectDependency(null);       // removes the three handlers and forgets the provider
                Debug.Log("[GoButtonRelease] GO button destroyed: let go of the staging data");
            }
            catch (Exception e) { if (!failed) { failed = true; Debug.LogError("[GoButtonRelease] " + e); } }
        }
    }
}
