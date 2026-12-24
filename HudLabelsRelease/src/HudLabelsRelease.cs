using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using HarmonyLib;
using KSP.Sim.impl;
using KSP.UI.Flight;
using Redux.ExtraModTypes;
using UnityEngine;

namespace HudLabelsRelease
{
    // Leak L82200b, follow-up: the UI manager keeps the destroyed flight HUD, and with it the destroyed label instrument. Its
    // OnDestroy removes the labels but leaves the vessels seen in the last update (_temporaryVesselsSet), and likewise the waypoints.
    // Runs once, at the end of the instrument's OnDestroy, whenever the HUD is destroyed (leaving to the menu, or a revert or load that
    // rebuilds it). A new HUD makes new sets in Initialize. The held HUD object itself is not released here.
    public class HudLabelsReleasePlugin : KerbalMod
    {
        public override void OnInitialized()
        {
            base.OnInitialized();
            try
            {
                RuntimeHelpers.RunClassConstructor(typeof(Fields).TypeHandle);   // a renamed game field stops here: nothing is patched
                var h = new Harmony("HudLabelsRelease");
                h.PatchAll(typeof(HudLabelsReleasePlugin).Assembly);
                Debug.Log("[HudLabelsRelease] patched");
                RevertLeakFixes.PatchCheck.Watch(h, "HudLabelsRelease");
            }
            catch (Exception e) { Debug.LogError("[HudLabelsRelease] not patched: " + e); }
        }

        static bool failed;
        internal static void Failed(Exception e)
        {
            if (failed) return;
            failed = true;
            Debug.LogError("[HudLabelsRelease] release failed (logged once): " + e);
        }
    }

    static class Fields
    {
        internal static readonly AccessTools.FieldRef<FlightHUDWorldLabelsInstrument, HashSet<VesselComponent>> Vessels =
            AccessTools.FieldRefAccess<FlightHUDWorldLabelsInstrument, HashSet<VesselComponent>>("_temporaryVesselsSet");
        internal static readonly AccessTools.FieldRef<FlightHUDWorldLabelsInstrument, HashSet<WaypointComponent>> Waypoints =
            AccessTools.FieldRefAccess<FlightHUDWorldLabelsInstrument, HashSet<WaypointComponent>>("_temporaryWaypointsSet");
        internal static readonly AccessTools.FieldRef<FlightHUDWorldLabelsInstrument, HashSet<WaypointComponent>> Tracked =
            AccessTools.FieldRefAccess<FlightHUDWorldLabelsInstrument, HashSet<WaypointComponent>>("_trackedWaypoints");
        internal static readonly AccessTools.FieldRef<FlightHUDWorldLabelsInstrument, Queue<IWorldLabelData>> Removals =
            AccessTools.FieldRefAccess<FlightHUDWorldLabelsInstrument, Queue<IWorldLabelData>>("_removalQueue");
        internal static readonly AccessTools.FieldRef<FlightHUDWorldLabelsInstrument, Queue<WaypointComponent>> WaypointRemovals =
            AccessTools.FieldRefAccess<FlightHUDWorldLabelsInstrument, Queue<WaypointComponent>>("_waypointRemovalQueue");
    }

    [HarmonyPatch(typeof(FlightHUDWorldLabelsInstrument), "OnDestroy")]
    static class AfterDestroy
    {
        // a finalizer also runs when OnDestroy throws; being void, it passes the exception on
        static void Finalizer(FlightHUDWorldLabelsInstrument __instance)
        {
            try { Release(__instance); }
            catch (Exception e) { HudLabelsReleasePlugin.Failed(e); }
        }

        static void Release(FlightHUDWorldLabelsInstrument labels)      // all null if Initialize never ran
        {
            int vessels = Fields.Vessels(labels)?.Count ?? 0;
            int others = (Fields.Waypoints(labels)?.Count ?? 0) + (Fields.Tracked(labels)?.Count ?? 0)
                + (Fields.Removals(labels)?.Count ?? 0) + (Fields.WaypointRemovals(labels)?.Count ?? 0);
            if (vessels + others == 0) return;
            Fields.Vessels(labels)?.Clear();
            Fields.Waypoints(labels)?.Clear();
            Fields.Tracked(labels)?.Clear();
            Fields.Removals(labels)?.Clear();
            Fields.WaypointRemovals(labels)?.Clear();
            Debug.Log("[HudLabelsRelease] HUD labels closed: let go of " + vessels + " vessels and " + others + " waypoint entries");
        }
    }
}
