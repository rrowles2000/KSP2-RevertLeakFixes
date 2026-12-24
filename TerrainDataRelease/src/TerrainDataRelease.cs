using System;
using HarmonyLib;
using Redux.ExtraModTypes;
using UnityEngine;

namespace TerrainDataRelease
{
    // Related to leak L2303fa: at the main menu AtmosphereScatterManager._currentPqs still refers to the last planet's destroyed
    // surface (PQS), and through its PQSDecalController to PqsDecalData, whose HeightData and AlphaData are the large arrays.
    // The controller's OnDestroy disposes its native copies but keeps this reference. Here the destroyed controller drops it.
    // Only that reference goes: the data asset itself, which another controller may use, is not touched. L2303fa itself (the
    // small destroyed PQS) stays.
    // Runs whenever a planet surface is destroyed: leaving to the menu, or when another body's surface replaces it.
    // Not on an ordinary revert, where the surface is parked and used again (LocalSpaceParking); if one could not be parked it is
    // destroyed, and its replacement brings its own reference.
    public class TerrainDataReleasePlugin : KerbalMod
    {
        public override void OnInitialized()
        {
            base.OnInitialized();
            try { var h = new Harmony("TerrainDataRelease"); h.PatchAll(typeof(TerrainDataReleasePlugin).Assembly); Debug.Log("[TerrainDataRelease] patched"); RevertLeakFixes.PatchCheck.Watch(h, "TerrainDataRelease"); }
            catch (Exception e) { Debug.LogError("[TerrainDataRelease] not patched: " + e); }
        }
    }

    [HarmonyPatch(typeof(PQSDecalController), "OnDestroy")]
    static class ReleaseOnDestroy
    {
        static bool failed;

        // a finalizer, so it also runs if the disposal throws (a void finalizer leaves the exception as it was)
        static void Finalizer(PQSDecalController __instance)
        {
            try
            {
                var data = __instance.PqsDecalData;
                if (data is null) return;      // not == null: the asset may already be destroyed while its arrays are still held
                __instance.PqsDecalData = null;
                long bytes = 2L * ((data.HeightData?.Length ?? 0) + (long)(data.AlphaData?.Length ?? 0));
                Debug.Log("[TerrainDataRelease] surface destroyed: let go of its terrain data (" + bytes / 1000000 + " MB)");
            }
            catch (Exception e) { if (!failed) { failed = true; Debug.LogError("[TerrainDataRelease] " + e); } }
        }
    }
}
