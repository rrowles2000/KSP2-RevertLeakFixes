using System;
using System.Collections.Generic;
using HarmonyLib;
using KSP.Sim.impl;
using Redux.ExtraModTypes;
using UnityEngine;

namespace ViewMapRelease
{
    // ModelViewMap matches each simulation object (craft, part) to its visible object. When the visible object goes,
    // ModelViewBinding.Unbind(view) sets the simulation object's entry to null but leaves the entry, and with it the simulation
    // object, until the whole simulation is unloaded (a revert, a load or the main menu).
    // Found in the memory graph of flight 20261224-171801-vab-escape-search, after leaving a flight for the VAB.
    // When: right after each ModelViewMap.Unbind. The entry is taken out only if it is still null. The only reader,
    // FromModel, answers null for an empty entry and for a missing one, and nothing lists the table. A simulation object that
    // gets a visible object again is simply added again.
    public class ViewMapReleasePlugin : KerbalMod
    {
        public override void OnInitialized()
        {
            base.OnInitialized();
            try
            {
                System.Runtime.CompilerServices.RuntimeHelpers.RunClassConstructor(typeof(AfterUnbind).TypeHandle);   // a renamed game field stops here
                var h = new Harmony("ViewMapRelease");
                h.PatchAll(typeof(ViewMapReleasePlugin).Assembly);
                Debug.Log("[ViewMapRelease] patched");
                RevertLeakFixes.PatchCheck.Watch(h, "ViewMapRelease");
            }
            catch (Exception e) { Debug.LogError("[ViewMapRelease] not patched: " + e); }
        }
    }

    [HarmonyPatch(typeof(ModelViewMap), nameof(ModelViewMap.Unbind))]
    static class AfterUnbind
    {
        static readonly AccessTools.FieldRef<ModelViewMap, ModelViewBinding<SimulationObjectModel, SimulationObjectView>> Binding =
            AccessTools.FieldRefAccess<ModelViewMap, ModelViewBinding<SimulationObjectModel, SimulationObjectView>>("_simObjectToViewObjectMap");
        static readonly AccessTools.FieldRef<ModelViewBinding<SimulationObjectModel, SimulationObjectView>, IDictionary<SimulationObjectModel, SimulationObjectView>> Views =
            AccessTools.FieldRefAccess<ModelViewBinding<SimulationObjectModel, SimulationObjectView>, IDictionary<SimulationObjectModel, SimulationObjectView>>("_modelToViewMap");
        static bool failed, said;

        static void Prefix(ModelViewMap __instance, SimulationObjectView view, out SimulationObjectModel __state)
        {
            __state = null;
            try { if (!(view is null)) __state = __instance.FromView(view); }
            catch (Exception e) { Failed(e); }
        }

        static void Postfix(ModelViewMap __instance, SimulationObjectModel __state)
        {
            if (__state is null) return;
            try
            {
                var views = Views(Binding(__instance));
                if (!views.TryGetValue(__state, out var now) || !(now is null)) return;
                views.Remove(__state);
                if (said) return;
                said = true;
                Debug.Log("[ViewMapRelease] first empty entry taken out (logged once)");
            }
            catch (Exception e) { Failed(e); }
        }

        static void Failed(Exception e)
        {
            if (failed) return;
            failed = true;
            Debug.LogError("[ViewMapRelease] release failed (logged once): " + e);
        }
    }
}
