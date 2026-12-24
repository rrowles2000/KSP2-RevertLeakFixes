using System;
using System.Runtime.CompilerServices;
using HarmonyLib;
using KSP.Rendering.impl;
using KSP.Sim;
using KSP.Sim.impl;
using Redux.ExtraModTypes;
using UnityEngine;

namespace CameraVesselRelease
{
    // Leaks Lb744fa, Lae9db0 and L11ea70 (what hangs off them): the graphics, reflection and post-processing managers keep the
    // destroyed UniverseCameraManager until the next load gives them a new one. Its OnDestroy leaves the last vessel, planet and
    // home world in place, and its flight camera rig still has the observer, whose Cleanup keeps what it was watching.
    // This empties the destroyed manager; the three managers still hold the small empty object itself.
    // Runs once per camera manager, at the end of its OnDestroy: on leaving to the menu, on a revert and on a load. The next load
    // makes a new camera manager and observer. The observer is only touched once the game has disposed it.
    // _physicsCameraStack is left in place.
    public class CameraVesselReleasePlugin : KerbalMod
    {
        public override void OnInitialized()
        {
            base.OnInitialized();
            try
            {
                RuntimeHelpers.RunClassConstructor(typeof(Fields).TypeHandle);   // a renamed game field stops here: nothing is patched
                var h = new Harmony("CameraVesselRelease");
                h.PatchAll(typeof(CameraVesselReleasePlugin).Assembly);
                Debug.Log("[CameraVesselRelease] patched");
                RevertLeakFixes.PatchCheck.Watch(h, "CameraVesselRelease");
            }
            catch (Exception e) { Debug.LogError("[CameraVesselRelease] not patched: " + e); }
        }

        static bool failed;
        internal static void Failed(Exception e)
        {
            if (failed) return;
            failed = true;
            Debug.LogError("[CameraVesselRelease] release failed (logged once): " + e);
        }
    }

    static class Fields
    {
        internal static readonly AccessTools.FieldRef<UniverseCameraManager, VesselComponent> Vessel =
            AccessTools.FieldRefAccess<UniverseCameraManager, VesselComponent>("_activeVessel");
        internal static readonly AccessTools.FieldRef<UniverseCameraManager, CelestialBodyComponent> HomeWorld =
            AccessTools.FieldRefAccess<UniverseCameraManager, CelestialBodyComponent>("_kscCacheHomeWorld");
        internal static readonly AccessTools.FieldRef<UniverseCameraManager, FlightCameraRenderStack_Physics> Stack =
            AccessTools.FieldRefAccess<UniverseCameraManager, FlightCameraRenderStack_Physics>("_physicsCameraStack");
        internal static readonly AccessTools.FieldRef<BasicCameraRig, IUniverseObserver> Observer =
            AccessTools.FieldRefAccess<BasicCameraRig, IUniverseObserver>("<Observer>k__BackingField");
        internal static readonly AccessTools.FieldRef<TransformModel, bool> Disposed =
            AccessTools.FieldRefAccess<TransformModel, bool>("isDisposed");
        internal static readonly AccessTools.FieldRef<UniverseObserver, SimulationObjectModel> Observed =
            AccessTools.FieldRefAccess<UniverseObserver, SimulationObjectModel>("_observingSimObj");
        internal static readonly AccessTools.FieldRef<UniverseObserver, CelestialBodyComponent> Body =
            AccessTools.FieldRefAccess<UniverseObserver, CelestialBodyComponent>("_referenceBody");
        internal static readonly AccessTools.FieldRef<UniverseObserver, CelestialBodyComponent> OldBody =
            AccessTools.FieldRefAccess<UniverseObserver, CelestialBodyComponent>("_oldReferenceBody");
    }

    [HarmonyPatch(typeof(UniverseCameraManager), "OnDestroy")]
    static class AfterDestroy
    {
        // a finalizer also runs when OnDestroy throws; being void, it passes the exception on
        static void Finalizer(UniverseCameraManager __instance)
        {
            try { Release(__instance); }
            catch (Exception e) { CameraVesselReleasePlugin.Failed(e); }
        }

        // "is null" throughout: Unity's == null is true for destroyed objects, whose fields still hold things
        static void Release(UniverseCameraManager camera)
        {
            string freed = "";
            if (!(Fields.Vessel(camera) is null)) { Fields.Vessel(camera) = null; freed += " vessel"; }
            if (!(camera.CurrentPQS is null)) { camera.CurrentPQS = null; freed += " terrain"; }
            if (!(Fields.HomeWorld(camera) is null)) { Fields.HomeWorld(camera) = null; freed += " home-world"; }

            var stack = Fields.Stack(camera);
            var rig = stack is null ? null : stack.FlightCamRig;
            if (!(rig is null) && Fields.Observer(rig) is UniverseObserver o && Fields.Disposed(o)
                && !(Fields.Observed(o) is null && Fields.Body(o) is null && Fields.OldBody(o) is null))
            {
                Fields.Observed(o) = null;
                Fields.Body(o) = null;
                Fields.OldBody(o) = null;
                freed += " observer-target";
            }
            if (freed != "") Debug.Log("[CameraVesselRelease] flight camera closed: let go of" + freed);
        }
    }
}
