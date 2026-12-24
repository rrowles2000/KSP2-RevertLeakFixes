using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using HarmonyLib;
using KSP.Api;
using KSP.Api.CoreTypes;
using KSP.UI.Flight;
using Redux.ExtraModTypes;
using UnityEngine;

namespace CrewPortraitRelease
{
    // Leak La40657: the crew portrait panel (IVAPortraits) adds its data, with its ShowNextSet and ShowPreviousSet actions, to the
    // flight's ViewDataProvider as "IVAPortraitsUI". Its OnDestroy unsubscribes from events but never takes that entry out, so a
    // provider that outlives the panel keeps the destroyed panel in memory.
    // When: each time a portrait panel is destroyed (leaving to the menu, and wherever else the game destroys the flight display).
    // The entry is found from the panel's own data (the context AddSubContext made listens to it) and taken out only if the
    // provider still shows that very entry, so a newer panel on the same provider is left alone. No change event is fired.
    public class CrewPortraitReleasePlugin : KerbalMod
    {
        public override void OnInitialized()
        {
            base.OnInitialized();
            try
            {
                RuntimeHelpers.RunClassConstructor(typeof(Fields).TypeHandle);   // a renamed game field stops here: nothing is patched
                var h = new Harmony("CrewPortraitRelease");
                h.PatchAll(typeof(CrewPortraitReleasePlugin).Assembly);
                Debug.Log("[CrewPortraitRelease] patched");
                RevertLeakFixes.PatchCheck.Watch(h, "CrewPortraitRelease");
            }
            catch (Exception e) { Debug.LogError("[CrewPortraitRelease] not patched: " + e); }
        }
    }

    static class Fields
    {
        internal static readonly AccessTools.FieldRef<IVAPortraits, DataContext> PanelData =
            AccessTools.FieldRefAccess<IVAPortraits, DataContext>("_uiData");
        internal static readonly AccessTools.FieldRef<DataContext, Action<IDataContextReadonly>> Listeners =
            AccessTools.FieldRefAccess<DataContext, Action<IDataContextReadonly>>("ContextChanged");
    }

    [HarmonyPatch(typeof(IVAPortraits), "OnDestroy")]
    static class AfterDestroy
    {
        const string Key = "IVAPortraitsUI";
        static bool failed;

        // a finalizer also runs when OnDestroy throws; being void, it passes the exception on
        static void Finalizer(IVAPortraits __instance)
        {
            try { Release(__instance); }
            catch (Exception e) { if (!failed) { failed = true; Debug.LogError("[CrewPortraitRelease] release failed (logged once): " + e); } }
        }

        static void Release(IVAPortraits panel)
        {
            var data = Fields.PanelData(panel);
            var listeners = data == null ? null : Fields.Listeners(data);      // no data: the panel was never set up
            if (listeners == null) return;

            var entries = new List<(DataContext owner, DataContext entry)>();
            foreach (var d in listeners.GetInvocationList())
                if (d.Target is DataContext entry && ReferenceEquals(entry.GetStackParent(), data)
                    && entry.GetHierarchyParent(searchStack: false) is DataContext owner
                    && owner.SubContexts.TryGetValue(Key, out var shown) && ReferenceEquals(shown, entry))
                    entries.Add((owner, entry));
            foreach (var (owner, entry) in entries)
            {
                owner.RemoveSubContextInternal(Key, fireEvent: false);
                entry.SetStackParent(null, fireEvent: false);
            }
            if (entries.Count > 0) Debug.Log("[CrewPortraitRelease] portrait panel closed: took its data out of the flight data");
        }
    }
}
