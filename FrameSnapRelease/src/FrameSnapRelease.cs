using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using KSP.Game;
using KSP.Sim.impl;
using Redux.ExtraModTypes;
using UnityEngine;

namespace FrameSnapRelease
{
    // Leak: InertialFrame.onFrameSnapComplete (no leak ID; a cut slot of the main-menu test of 15 Dec 2026).
    // This static list collects the follow-up actions of one frame snap. SnapTo empties it before a snap, not after running the
    // actions, so the actions of the last snap, and the vessels, parts and planets they belong to, stay until the next one.
    // When: once each time the game has finished going to the main menu (GameManager.LoadingFlow finished: the old scene is
    // destroyed, the menu is loaded). That flow also ends at start-up, when there is nothing to clear. Not on a revert, a load
    // or in the VAB: those use another flow, and there the next flight overwrites the reference anyway. No game method is patched.
    public class FrameSnapReleasePlugin : KerbalMod
    {
        static bool failed;

        public override void OnInitialized()
        {
            base.OnInitialized();
            try
            {
                Release.Check();
                GameManager.Instance.LoadingFlow.FlowFinished += OnMainMenu;
                Debug.Log("[FrameSnapRelease] waiting for the main menu");
            }
            catch (Exception e) { Debug.LogError("[FrameSnapRelease] not active: " + e); }
        }

        // must not throw: the game's flow still has work to do after its FlowFinished listeners
        static void OnMainMenu(object sender, EventArgs args)
        {
            try { Release.Run(); }
            catch (Exception e)
            {
                if (failed) return;
                failed = true;
                Debug.LogError("[FrameSnapRelease] " + e);
            }
        }
    }

    static class Release
    {
        static readonly FieldInfo Actions = AccessTools.Field(typeof(InertialFrame), "onFrameSnapComplete");

        internal static void Check() { if (Actions == null) throw new MissingFieldException("InertialFrame.onFrameSnapComplete"); }

        internal static void Run()
        {
            var actions = (List<Action>)Actions.GetValue(null);
            int n = actions.Count;
            if (n == 0) return;
            actions.Clear();     // all of them have run already
            Debug.Log("[FrameSnapRelease] main menu: let go of " + n + " finished snap actions");
        }
    }
}
