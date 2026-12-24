using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using KSP.Game;
using KSP.UI;
using Redux.ExtraModTypes;
using UnityEngine;

namespace HitListRelease
{
    // Leak L6aaef9: ContextPanelController._physicsHitObjects, the objects under the mouse in the last frame that looked for them.
    // The list is only emptied when the next look starts, and CheckHitPhysics returns before that while the mouse is over the
    // interface or there is no camera, so at the menu it can keep parts of the last craft or scene.
    // Only destroyed entries are taken out. The two readers skip those anyway, and the list is refilled at the next look.
    // When: once each time the game has finished going to the main menu (GameManager.LoadingFlow finished: the old scene is
    // destroyed, the menu is loaded). Not on a revert, a load or in the VAB: those use another flow. That flow also ends at
    // start-up, when there is nothing to clear. No game method is patched.
    public class HitListReleasePlugin : KerbalMod
    {
        static bool failed;

        public override void OnInitialized()
        {
            base.OnInitialized();
            try
            {
                Release.Check();
                GameManager.Instance.LoadingFlow.FlowFinished += OnMainMenu;
                Debug.Log("[HitListRelease] waiting for the main menu");
            }
            catch (Exception e) { Debug.LogError("[HitListRelease] not active: " + e); }
        }

        // must not throw: the game's flow still has work to do after its FlowFinished listeners
        static void OnMainMenu(object sender, EventArgs args)
        {
            try { Release.Run(); }
            catch (Exception e)
            {
                if (failed) return;
                failed = true;
                Debug.LogError("[HitListRelease] " + e);
            }
        }
    }

    static class Release
    {
        static readonly FieldInfo Hits = AccessTools.Field(typeof(ContextPanelController), "_physicsHitObjects");

        internal static void Check() { if (Hits == null) throw new MissingFieldException("ContextPanelController._physicsHitObjects"); }

        internal static void Run()
        {
            var game = GameManager.Instance.Game;
            var ui = game == null ? null : game.UI;
            var panel = ui == null ? null : ui.ContextPanelController;
            if (panel == null || !(Hits.GetValue(panel) is List<GameObject> hits)) return;
            int n = hits.RemoveAll(o => o == null);      // true for destroyed objects
            if (n > 0) Debug.Log("[HitListRelease] main menu: let go of " + n + " destroyed objects last seen under the mouse");
        }
    }
}
