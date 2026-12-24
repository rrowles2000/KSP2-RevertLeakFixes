using System;
using System.Runtime.CompilerServices;
using HarmonyLib;
using KSP.Sim.impl;
using Redux.ExtraModTypes;
using UnityEngine;

namespace GroundContactRelease
{
    // Leaks L45a07b and L78eda7: PropertyViewHandle.ActiveVesselGroundContactHistory still names the last active vessel. The class
    // clears its other records in UnInitialize but misses this one, and the menu keeps the old ViewController that owns it.
    // Runs when the handle unsubscribes (UnSubscribeToMessages, called once when its ViewController is unloaded): on leaving to the
    // menu, on a revert and on a load. The value set here is the game's own "no active vessel" value; the next ViewController
    // has a new handle.
    public class GroundContactReleasePlugin : KerbalMod
    {
        public override void OnInitialized()
        {
            base.OnInitialized();
            try
            {
                RuntimeHelpers.RunClassConstructor(typeof(Fields).TypeHandle);   // a renamed game field stops here: nothing is patched
                var h = new Harmony("GroundContactRelease");
                h.PatchAll(typeof(GroundContactReleasePlugin).Assembly);
                Debug.Log("[GroundContactRelease] patched");
                RevertLeakFixes.PatchCheck.Watch(h, "GroundContactRelease");
            }
            catch (Exception e) { Debug.LogError("[GroundContactRelease] not patched: " + e); }
        }

        static bool failed;
        internal static void Failed(Exception e)
        {
            if (failed) return;
            failed = true;
            Debug.LogError("[GroundContactRelease] release failed (logged once): " + e);
        }
    }

    static class Fields
    {
        internal static readonly AccessTools.FieldRef<PropertyViewHandle, (VesselComponent, bool, DateTime)> History =
            AccessTools.FieldRefAccess<PropertyViewHandle, (VesselComponent, bool, DateTime)>("<ActiveVesselGroundContactHistory>k__BackingField");
    }

    [HarmonyPatch(typeof(PropertyViewHandle), nameof(PropertyViewHandle.UnSubscribeToMessages))]
    static class AfterUnsubscribe
    {
        // a finalizer also runs when the original throws; being void, it passes the exception on
        static void Finalizer(PropertyViewHandle __instance)
        {
            try { Release(__instance); }
            catch (Exception e) { GroundContactReleasePlugin.Failed(e); }
        }

        static void Release(PropertyViewHandle handle)
        {
            if (Fields.History(handle).Item1 is null) return;
            Fields.History(handle) = (null, false, default(DateTime));
            Debug.Log("[GroundContactRelease] mission tracker stopped: let go of the watched vessel");
        }
    }
}
