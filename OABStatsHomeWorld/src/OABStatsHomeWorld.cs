using System;
using HarmonyLib;
using KSP.Sim.impl;
using Redux.ExtraModTypes;
using UnityEngine;

namespace OABStatsHomeWorld
{
    // 13 Dec 2026. Frees memory after a revert: the VAB's default part stats (OABPartData.DefaultOABSituationStats) keep the
    // home world they were made with, and are only updated when VAB part data is prepared again, so after a revert they keep the
    // previous flight's home world. When a new home world is added to the universe, the stats are pointed at it.
    // Measured with the other VAB-revert fixes: kztest 20261213-151603 (9 -> 0 earlier-flight sim objects).
    public class OABStatsHomeWorldPlugin : KerbalMod
    {
        public override void OnInitialized()
        {
            base.OnInitialized();
            try { var h = new Harmony("OABStatsHomeWorld"); h.PatchAll(typeof(OABStatsHomeWorldPlugin).Assembly); Debug.Log("[OABStatsHomeWorld] patched"); RevertLeakFixes.PatchCheck.Watch(h, "OABStatsHomeWorld"); }
            catch (Exception e) { Debug.LogError("[OABStatsHomeWorld] not patched: " + e.Message); }
        }
    }

    [HarmonyPatch(typeof(UniverseModel), "AddCelestialBody")]
    static class AfterBodyAdded
    {
        static void Postfix(UniverseModel __instance, CelestialBodyComponent celestialBody)
        {
            var stats = OABPartData.DefaultOABSituationStats;
            if (stats == null || celestialBody == null || !celestialBody.isHomeWorld) return;
            var home = __instance.HomeWorld;
            if (home == null || ReferenceEquals(stats.OABCelestialBody, home)) return;
            stats.OABCelestialBody = home;
            Debug.Log("[OABStatsHomeWorld] VAB part stats now use the current home world");
        }
    }
}
