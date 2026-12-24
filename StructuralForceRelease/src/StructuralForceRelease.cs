using System;
using System.Collections;
using System.Reflection;
using HarmonyLib;
using KSP.Game;
using Redux.Ecs.Structural;
using Redux.ExtraModTypes;
using UnityEngine;

namespace StructuralForceRelease
{
    // Leak: StructuralPhysicsService.ForceFramesByOwner (no leak ID; a cut slot of the main-menu test of 15 Dec 2026).
    // This static table keeps, per vessel, the part bindings and transforms its forces were read from. ReleaseOwner, which runs when
    // a vessel's view is destroyed, empties the other per-vessel tables but not this one: old entries only go when another vessel
    // needs new frames (GetForceFrames), and on the main menu none does. The game's own DisposeForceFrames (used on quitting)
    // finishes the reading job, frees the native arrays and empties the table; the next flight makes new entries.
    // When: once each time the game has finished going to the main menu (GameManager.LoadingFlow finished: the old scene is
    // destroyed, the menu is loaded). That flow also ends at start-up, when there is nothing to clear. Not on a revert, a load
    // or in the VAB: those use another flow, and there the next flight overwrites the reference anyway. No game method is patched.
    public class StructuralForceReleasePlugin : KerbalMod
    {
        static bool failed;

        public override void OnInitialized()
        {
            base.OnInitialized();
            try
            {
                Release.Check();
                GameManager.Instance.LoadingFlow.FlowFinished += OnMainMenu;
                Debug.Log("[StructuralForceRelease] waiting for the main menu");
            }
            catch (Exception e) { Debug.LogError("[StructuralForceRelease] not active: " + e); }
        }

        // must not throw: the game's flow still has work to do after its FlowFinished listeners
        static void OnMainMenu(object sender, EventArgs args)
        {
            try { Release.Run(); }
            catch (Exception e)
            {
                if (failed) return;
                failed = true;
                Debug.LogError("[StructuralForceRelease] " + e);
            }
        }
    }

    static class Release
    {
        static readonly FieldInfo Frames = AccessTools.Field(typeof(StructuralPhysicsService), "ForceFramesByOwner");
        static readonly MethodInfo Dispose = AccessTools.Method(typeof(StructuralPhysicsService), "DisposeForceFrames");

        internal static void Check()
        {
            if (Frames == null || Dispose == null) throw new MissingMemberException("StructuralPhysicsService.ForceFramesByOwner / DisposeForceFrames");
        }

        internal static void Run()
        {
            int n = ((IDictionary)Frames.GetValue(null)).Count;
            if (n == 0) return;
            Dispose.Invoke(null, null);
            Debug.Log("[StructuralForceRelease] main menu: let go of the force frames of " + n + " vessels");
        }
    }
}
