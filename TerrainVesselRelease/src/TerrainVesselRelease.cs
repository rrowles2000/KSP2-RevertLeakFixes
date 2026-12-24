using System;
using HarmonyLib;
using KSP.Rendering.Planets;
using KSP.Sim.impl;
using Redux.ExtraModTypes;
using UnityEngine;

namespace TerrainVesselRelease
{
    // Leak: PQSRenderer.activeSimVessel (no leak ID; a cut slot of the main-menu test of 15 Dec 2026).
    // The terrain renderer keeps the vessel it last placed the ocean collider for. Its OnDestroy does not clear it, so whatever still
    // holds the destroyed renderer also holds the vessel and all its parts.
    // When: as a terrain renderer is destroyed. That is on the way to the main menu; a revert normally parks the terrain and uses it
    // again, and then nothing happens here. Each use of the field first sets it anew (UpdateOceanCollider).
    public class TerrainVesselReleasePlugin : KerbalMod
    {
        public override void OnInitialized()
        {
            base.OnInitialized();
            try { var h = new Harmony("TerrainVesselRelease"); h.PatchAll(typeof(TerrainVesselReleasePlugin).Assembly); Debug.Log("[TerrainVesselRelease] patched"); RevertLeakFixes.PatchCheck.Watch(h, "TerrainVesselRelease"); }
            catch (Exception e) { Debug.LogError("[TerrainVesselRelease] not patched: " + e); }
        }
    }

    [HarmonyPatch(typeof(PQSRenderer), "OnDestroy")]
    static class AfterDestroy
    {
        static readonly AccessTools.FieldRef<PQSRenderer, VesselComponent> Vessel = AccessTools.FieldRefAccess<PQSRenderer, VesselComponent>("activeSimVessel");
        static bool failed;

        // a finalizer, because OnDestroy can throw when the universe is already gone; void, so the game's exception stays as it was
        static void Finalizer(PQSRenderer __instance)
        {
            try
            {
                if (Vessel(__instance) == null) return;
                Vessel(__instance) = null;
                Debug.Log("[TerrainVesselRelease] terrain destroyed: let go of the last vessel");
            }
            catch (Exception e)
            {
                if (failed) return;
                failed = true;
                Debug.LogError("[TerrainVesselRelease] " + e);
            }
        }
    }
}
