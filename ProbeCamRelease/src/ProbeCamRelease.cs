using System;
using System.Collections.Generic;
using HarmonyLib;
using KSP.Game;
using KSP.Modules;
using Redux.ExtraModTypes;
using UnityEngine;

namespace ProbeCamRelease
{
    // 15 Dec 2026. Frees memory after a scene change: a probe part's portrait camera seat (NonIVASeat) keeps a reference to
    // the part's crewed-interior module after the part is unloaded (crew seats are handed back and cleared; the probe
    // camera's seat is not), which keeps the whole old craft in memory. When the module shuts down, every portrait
    // camera seat that still points at it lets go.
    public class ProbeCamReleasePlugin : KerbalMod
    {
        public override void OnInitialized()
        {
            base.OnInitialized();
            try { var h = new Harmony("ProbeCamRelease"); h.PatchAll(typeof(ProbeCamReleasePlugin).Assembly); Debug.Log("[ProbeCamRelease] patched"); RevertLeakFixes.PatchCheck.Watch(h, "ProbeCamRelease"); }
            catch (Exception e) { Debug.LogError("[ProbeCamRelease] not patched: " + e.Message); }
        }
    }

    [HarmonyPatch(typeof(Module_CrewedInterior), "OnShutdown")]
    static class BeforeInteriorShutdown
    {
        static readonly AccessTools.FieldRef<Module_CrewedInterior, List<(Camera, int)>> Cameras =
            AccessTools.FieldRefAccess<Module_CrewedInterior, List<(Camera, int)>>("_portraitCameras");
        static int released;

        static void Prefix(Module_CrewedInterior __instance)
        {
            try
            {
                var cams = Cameras(__instance);
                if (cams == null) return;
                foreach (var (cam, _) in cams)
                {
                    if (cam == null) continue;
                    var seat = cam.GetComponentInParent<NonIVASeat>(true);
                    if (seat == null || !ReferenceEquals(seat.ModuleCrewedInterior, __instance)) continue;
                    seat.ModuleCrewedInterior = null;
                    if (++released == 1 || released % 100 == 0) Debug.Log("[ProbeCamRelease] seats released: " + released);
                }
            }
            catch (Exception e) { Debug.LogError("[ProbeCamRelease] " + e.Message); }
        }
    }
}
