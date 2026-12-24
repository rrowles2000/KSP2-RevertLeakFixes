using System;
using System.Collections.Generic;
using HarmonyLib;
using KSP.Map;
using Redux.ExtraModTypes;
using UnityEngine;

namespace MapListRelease
{
    // 24 Dec 2026. Frees memory after closing the map: MapUI.MapUIItemsByObjectType (static) lists every entry of the map's object
    // picker. When the map closes, MapUI.OnMapShutdown destroys the entries and empties EntryLookup, but not this list, which stays
    // full until the map is next opened (MapUI.Configure). Each entry refers to its craft or planet, so after a revert or on the
    // main menu the list keeps the old craft and all their parts.
    // Found in flight 20261224-134329-vab-search: the list reaches all 458 old objects after a revert to the VAB.
    // When: the map closes, or its window is destroyed. Only entries of that window (or destroyed ones) are taken out. The
    // dictionary's keys stay: the game removes single entries with MapUIItemsByObjectType[type].Remove(entry), which needs the key.
    // Nothing in the game reads the list otherwise. Favourites (FavoritedMapUIItems) are not touched.
    public class MapListReleasePlugin : KerbalMod
    {
        public override void OnInitialized()
        {
            base.OnInitialized();
            try { var h = new Harmony("MapListRelease"); h.PatchAll(typeof(MapListReleasePlugin).Assembly); Debug.Log("[MapListRelease] patched"); RevertLeakFixes.PatchCheck.Watch(h, "MapListRelease"); }
            catch (Exception e) { Debug.LogError("[MapListRelease] not patched: " + e.Message); }
        }
    }

    [HarmonyPatch(typeof(MapUI), "OnMapShutdown")]
    static class AfterMapClosed
    {
        static void Postfix(MapUI __instance) => Release.Run(__instance, "map closed");
    }

    [HarmonyPatch(typeof(MapUI), "OnDestroy")]
    static class AfterMapDestroyed
    {
        static void Postfix(MapUI __instance) => Release.Run(__instance, "map window destroyed");
    }

    static class Release
    {
        static readonly AccessTools.FieldRef<MapUISelectableEntry, MapUI> Owner =
            AccessTools.FieldRefAccess<MapUISelectableEntry, MapUI>("_mapUI");
        static bool failed;

        internal static void Run(MapUI map, string when)
        {
            try
            {
                var byType = MapUI.MapUIItemsByObjectType;
                if (byType == null) return;
                int n = 0;
                foreach (List<MapUISelectableEntry> list in byType.Values)
                    if (list != null) n += list.RemoveAll(e => e == null || ReferenceEquals(Owner(e), map));     // == null: destroyed too
                if (n > 0) Debug.Log("[MapListRelease] " + when + ": let go of " + n + " map entries");
            }
            catch (Exception e)
            {
                if (failed) return;
                failed = true;
                Debug.LogError("[MapListRelease] " + e);
            }
        }
    }
}
