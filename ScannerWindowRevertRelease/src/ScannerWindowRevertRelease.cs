using System;
using System.Reflection;
using HarmonyLib;
using KSP.Game;
using KSP.Sim.impl;
using Redux.ExtraModTypes;
using Redux.UI.Flight;
using UnityEngine;

namespace ScannerWindowRevertRelease
{
    // The resource scanner window (ResourceScannerWindowController) lives as long as the game program and remembers the craft it was
    // last given (_vessel) and that craft's scanner modules. After a revert or on entering the VAB that is the old craft.
    // ScannerWindowRelease clears it at the main menu only; this mod does it while playing, and works with or without that one.
    // Found in the memory graph of flight 20261224-134329-vab-search: _vessel reaches all 229 objects of the old craft.
    // When: looked at once a second. Cleared only while the window is closed, and only if the craft is not the one the game now has
    // under that ID (a revert loads a new craft with the same ID). Each time the window is shown it takes the active craft again
    // and, having no list, looks the scanners up again. No game method is patched.
    public class ScannerWindowRevertReleasePlugin : KerbalMod
    {
        public override void OnInitialized()
        {
            base.OnInitialized();
            try
            {
                Release.Check();
                var go = new GameObject("ScannerWindowRevertRelease");
                DontDestroyOnLoad(go);
                go.AddComponent<Watcher>();
                Debug.Log("[ScannerWindowRevertRelease] watching for old craft");
            }
            catch (Exception e) { Debug.LogError("[ScannerWindowRevertRelease] not active: " + e); }
        }
    }

    sealed class Watcher : MonoBehaviour
    {
        float next;

        void Update()
        {
            if (Time.realtimeSinceStartup < next) return;
            next = Time.realtimeSinceStartup + 1;
            try { Release.Run(); }
            catch (Exception e)
            {
                enabled = false;    // once is enough: it would fail every second
                Debug.LogError("[ScannerWindowRevertRelease] stopped: " + e);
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
            if (!(Vessel.GetValue(window) is VesselComponent vessel) || InGame(vessel)) return;
            Vessel.SetValue(window, null);
            Scanners.SetValue(window, null);
            Debug.Log("[ScannerWindowRevertRelease] let go of the old craft");
        }

        static bool InGame(VesselComponent vessel)
        {
            var game = GameManager.Instance == null ? null : GameManager.Instance.Game;
            var universe = game == null ? null : game.UniverseModel;
            var sim = vessel.SimulationObject;
            return universe != null && sim != null && ReferenceEquals(universe.FindVesselComponent(sim.GlobalId), vessel);
        }
    }
}
