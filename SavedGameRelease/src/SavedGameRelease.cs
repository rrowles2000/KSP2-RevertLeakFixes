using System;
using HarmonyLib;
using KSP.Game.Science;
using Redux.ExtraModTypes;
using UnityEngine;

namespace SavedGameRelease
{
    // Leak L542230: ScienceManager keeps the "carry on loading" callback it was given (_onInitialized) for as long as it lives.
    // Through it the finished load flow stays in memory, with that flow's steps and the load data they share (the save).
    // Nothing in the game ever clears it: ScienceManager.Dispose only empties the tech nodes, and the field is replaced only
    // when the next load makes a new ScienceManager.
    // Runs on every game load (first load, revert, quick-load), at the moment the last of the three science data stores
    // reports ready. That is the only time the callback is called; each store reports once. Before then it is left alone:
    // the load is still waiting for it.
    public class SavedGameReleasePlugin : KerbalMod
    {
        public override void OnInitialized()
        {
            base.OnInitialized();
            try { var h = new Harmony("SavedGameRelease"); h.PatchAll(typeof(SavedGameReleasePlugin).Assembly); Debug.Log("[SavedGameRelease] patched"); RevertLeakFixes.PatchCheck.Watch(h, "SavedGameRelease"); }
            catch (Exception e) { Debug.LogError("[SavedGameRelease] not patched: " + e); }
        }
    }

    static class Fields
    {
        internal static readonly AccessTools.FieldRef<ScienceManager, Action> Callback =
            AccessTools.FieldRefAccess<ScienceManager, Action>("_onInitialized");
        internal static bool failed;
        internal static void Fail(Exception e) { if (failed) return; failed = true; Debug.LogError("[SavedGameRelease] " + e); }
    }

    [HarmonyPatch(typeof(ScienceManager), "OnDataStoreInitialized")]
    static class AfterStoreReady
    {
        // the callback as it was before the call: only that one may be cleared, not one set while the load carried on inside it
        static void Prefix(ScienceManager __instance, out Action __state)
        {
            __state = null;
            try { __state = Fields.Callback(__instance); } catch (Exception e) { Fields.Fail(e); }
        }

        // Not reached when the original throws, e.g. a store that reports ready at once, before the next store exists.
        static void Postfix(ScienceManager __instance, Action __state)
        {
            try
            {
                if (__state == null) return;
                // same test as the original: all three ready means it has just called the callback
                if (!(__instance.TechNodeDataStore?.IsInitialized ?? false)
                    || !(__instance.ScienceRegionsDataProvider?.IsInitialized ?? false)
                    || !(__instance.ScienceExperimentsDataStore?.IsInitialized ?? false)) return;
                if (!ReferenceEquals(Fields.Callback(__instance), __state)) return;
                Fields.Callback(__instance) = null;
                Debug.Log("[SavedGameRelease] science data ready: let go of the load callback");
            }
            catch (Exception e) { Fields.Fail(e); }
        }
    }
}
