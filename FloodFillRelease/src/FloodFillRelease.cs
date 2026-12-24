using System;
using System.Collections;
using System.Reflection;
using HarmonyLib;
using KSP.Game;
using KSP.Sim.ResourceSystem;
using Redux.ExtraModTypes;
using UnityEngine;

namespace FloodFillRelease
{
    // Leak: ResourceFlowPriorityQuerySolver.SharedFloodFillFrontier (no leak ID; a cut slot of the main-menu test of 15 Dec 2026).
    // One static work queue is shared by every vessel's fuel flow search. Each search empties it before use, not after, so the
    // nodes (parts) of the last search stay in it until another vessel is searched.
    // When: once each time the game has finished going to the main menu (GameManager.LoadingFlow finished: the old scene is
    // destroyed, the menu is loaded). That flow also ends at start-up, when there is nothing to clear. Not on a revert, a load
    // or in the VAB: those use another flow, and there the next flight overwrites the reference anyway. No game method is patched.
    public class FloodFillReleasePlugin : KerbalMod
    {
        static bool failed;

        public override void OnInitialized()
        {
            base.OnInitialized();
            try
            {
                Release.Check();
                GameManager.Instance.LoadingFlow.FlowFinished += OnMainMenu;
                Debug.Log("[FloodFillRelease] waiting for the main menu");
            }
            catch (Exception e) { Debug.LogError("[FloodFillRelease] not active: " + e); }
        }

        // must not throw: the game's flow still has work to do after its FlowFinished listeners
        static void OnMainMenu(object sender, EventArgs args)
        {
            try { Release.Run(); }
            catch (Exception e)
            {
                if (failed) return;
                failed = true;
                Debug.LogError("[FloodFillRelease] " + e);
            }
        }
    }

    static class Release
    {
        static readonly FieldInfo Frontier = AccessTools.Field(typeof(ResourceFlowPriorityQuerySolver), "SharedFloodFillFrontier");
        static readonly FieldInfo Entries = Frontier == null ? null : AccessTools.Field(Frontier.FieldType, "_entries");
        static readonly MethodInfo Clear = Frontier == null ? null : AccessTools.Method(Frontier.FieldType, "Clear", Type.EmptyTypes);

        internal static void Check()
        {
            if (Entries == null || Clear == null) throw new MissingMemberException("ResourceFlowPriorityQuerySolver.SharedFloodFillFrontier");
        }

        internal static void Run()
        {
            var frontier = Frontier.GetValue(null);
            int n = ((IList)Entries.GetValue(frontier)).Count;
            if (n == 0) return;
            Clear.Invoke(frontier, null);
            Debug.Log("[FloodFillRelease] main menu: let go of " + n + " fuel flow nodes");
        }
    }
}
