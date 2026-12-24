using System;
using System.Reflection;
using HarmonyLib;
using KSP.Game;
using Redux.ExtraModTypes;
using Redux.UI.Flight;
using UnityEngine;

namespace ScannerWindowRelease
{
    // Found by reading the code (no leak ID): the resource gathering window lives as long as the game program and keeps the craft
    // it was last filled for (_vessel) and that craft's scanner modules. Leaving a flight only hides it. Only a player who opened the
    // window in the flight is affected.
    // Each time the window is shown it first takes the active craft again (PerformWindowRefresh), and it looks the scanners up
    // again when it has no list; while it is hidden nothing uses either. Before its first use both are empty as well.
    // When: once each time the game has finished going to the main menu (GameManager.LoadingFlow finished). That flow also ends at
    // start-up, when there is nothing to clear. Not on a revert, a load or in the VAB. No game method is patched.
    public class ScannerWindowReleasePlugin : KerbalMod
    {
        static bool failed;

        public override void OnInitialized()
        {
            base.OnInitialized();
            try
            {
                Release.Check();
                GameManager.Instance.LoadingFlow.FlowFinished += OnMainMenu;
                Debug.Log("[ScannerWindowRelease] waiting for the main menu");
            }
            catch (Exception e) { Debug.LogError("[ScannerWindowRelease] not active: " + e); }
        }

        // must not throw: the game's flow still has work to do after its FlowFinished listeners
        static void OnMainMenu(object sender, EventArgs args)
        {
            try { Release.Run(); }
            catch (Exception e)
            {
                if (failed) return;
                failed = true;
                Debug.LogError("[ScannerWindowRelease] " + e);
            }
        }
    }

    static class Release
    {
        static readonly FieldInfo Vessel = AccessTools.Field(typeof(ResourceScannerWindowController), "_vessel");
        static readonly FieldInfo Scanners = AccessTools.Field(typeof(ResourceScannerWindowController), "_partComponentResourceScannerList");

        internal static void Check()
        {
            if (Vessel == null || Scanners == null) throw new MissingFieldException("ResourceScannerWindowController: _vessel or _partComponentResourceScannerList");
        }

        internal static void Run()
        {
            var window = ResourceScannerWindowController.Instance;
            if (window == null || window.IsWindowOpen) return;
            if (Vessel.GetValue(window) == null && Scanners.GetValue(window) == null) return;
            Vessel.SetValue(window, null);
            Scanners.SetValue(window, null);
            Debug.Log("[ScannerWindowRelease] main menu: let go of the last craft");
        }
    }
}
