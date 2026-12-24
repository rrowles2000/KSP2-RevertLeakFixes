using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using KSP.Game;
using KSP.Rendering;
using KSP.Sim.impl;
using Redux.ExtraModTypes;
using Redux.Rendering.Eclipses;
using UnityEngine;

namespace EclipseTableRelease
{
    // Leak: EclipseOccluderTable._indexOf and CelestialBodyStarManager._localEclipseOccluders (no leak ID; two cut slots of the
    // main-menu test of 15 Dec 2026). One cause: the star manager fills both every frame of a flight, each time emptying them first,
    // and on the main menu its OnLateUpdate returns before that. The table is static and the star manager belongs to the graphics
    // manager, which the game keeps on the way to the menu, so the planets of the last game stay in both.
    // When: once each time the game has finished going to the main menu (GameManager.LoadingFlow finished: the old scene is
    // destroyed, the menu is loaded). That flow also ends at start-up, when there is nothing to clear. Not on a revert, a load
    // or in the VAB: those use another flow, and there the next flight overwrites the reference anyway. No game method is patched.
    public class EclipseTableReleasePlugin : KerbalMod
    {
        static bool failed;

        public override void OnInitialized()
        {
            base.OnInitialized();
            try
            {
                Release.Check();
                GameManager.Instance.LoadingFlow.FlowFinished += OnMainMenu;
                Debug.Log("[EclipseTableRelease] waiting for the main menu");
            }
            catch (Exception e) { Debug.LogError("[EclipseTableRelease] not active: " + e); }
        }

        // must not throw: the game's flow still has work to do after its FlowFinished listeners
        static void OnMainMenu(object sender, EventArgs args)
        {
            try { Release.Run(); }
            catch (Exception e)
            {
                if (failed) return;
                failed = true;
                Debug.LogError("[EclipseTableRelease] " + e);
            }
        }
    }

    static class Release
    {
        static readonly FieldInfo Index = AccessTools.Field(typeof(EclipseOccluderTable), "_indexOf");
        static readonly FieldInfo Local = AccessTools.Field(typeof(CelestialBodyStarManager), "_localEclipseOccluders");

        internal static void Check()
        {
            if (Index == null || Local == null) throw new MissingFieldException("EclipseOccluderTable._indexOf / CelestialBodyStarManager._localEclipseOccluders");
        }

        internal static void Run()
        {
            var index = (Dictionary<CelestialBodyComponent, int>)Index.GetValue(null);
            int n = index.Count, local = 0;
            index.Clear();
            foreach (var manager in Resources.FindObjectsOfTypeAll<CelestialBodyStarManager>())
            {
                var list = (List<CelestialBodyComponent>)Local.GetValue(manager);
                if (list == null) continue;
                local += list.Count;
                list.Clear();
            }
            if (n + local > 0) Debug.Log("[EclipseTableRelease] main menu: let go of " + n + " planets in the table, " + local + " in the local list");
        }
    }
}
