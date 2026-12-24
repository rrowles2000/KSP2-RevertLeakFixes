using System;
using System.Collections.Generic;
using HarmonyLib;
using KSP.Rendering;
using Redux.ExtraModTypes;
using UnityEngine;

namespace AtmosphereRendererRelease
{
    // Leak L608158: GraphicsManager._scaledSpaceTransparentRenderers gains destroyed renderers with every load.
    // AddFlightLightData puts a planet's outer and inner atmosphere renderers in the list; RemoveFlightLightData takes out only the
    // outer one (and not even that if it is already destroyed). Here the ones it misses are taken out at the same moment.
    // Runs whenever a planet's distant view is removed: on a revert and on leaving to the menu (GraphicsManager.Cleanup calls
    // RemoveFlightLightData for every planet left), and in flight when a planet's distant view is unloaded.
    // Loading the planet again adds its renderers again.
    public class AtmosphereRendererReleasePlugin : KerbalMod
    {
        public override void OnInitialized()
        {
            base.OnInitialized();
            try { var h = new Harmony("AtmosphereRendererRelease"); h.PatchAll(typeof(AtmosphereRendererReleasePlugin).Assembly); Debug.Log("[AtmosphereRendererRelease] patched"); RevertLeakFixes.PatchCheck.Watch(h, "AtmosphereRendererRelease"); }
            catch (Exception e) { Debug.LogError("[AtmosphereRendererRelease] not patched: " + e); }
        }
    }

    [HarmonyPatch(typeof(GraphicsManager), "RemoveFlightLightData")]
    static class RemoveBothShells
    {
        static readonly AccessTools.FieldRef<GraphicsManager, List<Renderer>> Transparent =
            AccessTools.FieldRefAccess<GraphicsManager, List<Renderer>>("_scaledSpaceTransparentRenderers");
        static bool failed;

        // before the game's method, which drops the planet's entry and with it the way to the inner renderer
        static void Prefix(GraphicsManager __instance, string bodyName)
        {
            try
            {
                if (bodyName == null || !__instance.flightLightingData.TryGetValue(bodyName, out var light)) return;
                Renderer outer = light.scaledAtmosphereRend, inner = null;
                // sets both even when it returns false; "is null" because a destroyed component can still be read
                if (!(light.atmosphereDataModel is null))
                {
                    light.atmosphereDataModel.TryGetMeshRenderers(out _, out var innerMesh);
                    inner = innerMesh;
                }
                bool gameSkipsOuter = !(outer is null) && !outer;
                int n = Transparent(__instance).RemoveAll(r => !(r is null) && (ReferenceEquals(r, inner) || (gameSkipsOuter && ReferenceEquals(r, outer))));
                if (n > 0) Debug.Log("[AtmosphereRendererRelease] " + bodyName + " removed: let go of " + n + " atmosphere renderer(s)");
            }
            catch (Exception e) { if (!failed) { failed = true; Debug.LogError("[AtmosphereRendererRelease] " + e); } }
        }
    }
}
