using System;
using System.Collections;
using System.Reflection;
using HarmonyLib;
using KSP.Game;
using Redux.Ecs.Modules;
using Redux.ExtraModTypes;
using UnityEngine;

namespace DragRelease
{
    // Leak L496c21: at the main menu DragSystem._modules still lists every Module_Drag of the last flight.
    // DragSystem empties the list in OnStopRunning, but that never runs: the system only stops when the PhysicsSpaceFrame
    // entity is gone, and that entity is blanked, not removed, until the ECS world is torn down. OnUpdate returns before
    // ResolveModules (which would rebuild the list) while the simulation is off or the frame is blank.
    // So in those two cases, do here what OnStopRunning does. The list is rebuilt on the next step of a flight.
    public class DragReleasePlugin : KerbalMod
    {
        public override void OnInitialized()
        {
            base.OnInitialized();
            try { var h = new Harmony("DragRelease"); h.PatchAll(typeof(DragReleasePlugin).Assembly); Debug.Log("[DragRelease] patched"); RevertLeakFixes.PatchCheck.Watch(h, "DragRelease"); }
            catch (Exception e) { Debug.LogError("[DragRelease] not patched: " + e); }
        }
    }

    [HarmonyPatch(typeof(DragSystem), "OnUpdate")]
    static class ReleaseWhenIdle
    {
        static readonly FieldInfo Modules = AccessTools.Field(typeof(DragSystem), "_modules");
        static readonly AccessTools.FieldRef<DragSystem, int> OrderVersion = AccessTools.FieldRefAccess<DragSystem, int>("_modulesOrderVersion");
        static readonly AccessTools.FieldRef<DragSystem, int> ListVersion = AccessTools.FieldRefAccess<DragSystem, int>("_modulesListVersion");

        static void Prefix(DragSystem __instance)
        {
            if (OrderVersion(__instance) == -1) return;      // nothing resolved since the last release
            var game = GameManager.Instance?.Game;
            // the frame is blank exactly when there is no galactic origin (InertialFrameUpdateSystem.OnUpdate)
            if (game != null && game.IsSimulationRunning() && game.SpaceSimulation?.UniverseModel?.GalacticOrigin != null) return;
            var modules = (IList)Modules.GetValue(__instance);
            int n = modules.Count;
            modules.Clear();
            OrderVersion(__instance) = -1;
            ListVersion(__instance) = -1;
            if (n > 0) Debug.Log("[DragRelease] simulation off: let go of " + n + " drag modules");
        }
    }
}
