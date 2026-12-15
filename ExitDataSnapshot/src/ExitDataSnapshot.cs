using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Game.Data;
using HarmonyLib;
using KSP.Game;
using KSP.Sim;
using KSP.Sim.Definitions;
using Redux.ExtraModTypes;
using UnityEngine;

namespace ExitDataSnapshot
{
    // 13 Dec 2026. Frees memory after Revert to Launch: the revert tracker's launch record (exitDataVAB) refers to the
    // live craft's module data, which keeps the old craft alive after a revert. After the launch record is written, each such
    // entry is replaced with the game's own SerializedModuleData.Snapshot (same data, no live reference).
    // Measured: kztest revert-census runs 20261213-005601 (without) / 101040 (all four mods: 0 earlier-flight objects).
    public class ExitDataSnapshotPlugin : KerbalMod
    {
        public override void OnInitialized()
        {
            base.OnInitialized();
            try
            {
                var target = Patch.FindCallback();
                if (target == null) { Debug.LogError("[ExitDataSnapshot] DelayedStateSave callback not found - not patched"); return; }
                var h = new Harmony("ExitDataSnapshot"); h.Patch(target, postfix: new HarmonyMethod(typeof(Patch), nameof(Patch.Postfix)));
                Debug.Log("[ExitDataSnapshot] patched " + target.DeclaringType.Name + "." + target.Name); RevertLeakFixes.PatchCheck.Watch(h, "ExitDataSnapshot");
            }
            catch (Exception e) { Debug.LogError("[ExitDataSnapshot] not patched: " + e); }
        }
    }

    static class Patch
    {
        static readonly AccessTools.FieldRef<StateReversionTracker, SerializedAssembly> ExitDataVAB =
            AccessTools.FieldRefAccess<StateReversionTracker, SerializedAssembly>("exitDataVAB");
        static readonly FieldInfo DataObject = AccessTools.Field(typeof(SerializedModuleData), "_dataObject");
        static FieldInfo _thisField;

        // The compiler-generated lambda in DelayedStateSave: (LoadOrSaveCampaignTicket, bool) on a display class holding <>4__this.
        internal static MethodInfo FindCallback()
        {
            foreach (var t in typeof(StateReversionTracker).GetNestedTypes(BindingFlags.NonPublic | BindingFlags.Public))
            {
                var self = t.GetField("<>4__this", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (self == null || self.FieldType != typeof(StateReversionTracker)) continue;
                foreach (var m in t.GetMethods(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.DeclaredOnly))
                {
                    if (!m.Name.StartsWith("<DelayedStateSave>")) continue;
                    var p = m.GetParameters();
                    if (p.Length != 2 || p[0].ParameterType != typeof(LoadOrSaveCampaignTicket) || p[1].ParameterType != typeof(bool)) continue;
                    _thisField = self;
                    return m;
                }
            }
            return null;
        }

        internal static void Postfix(object __instance)
        {
            try
            {
                if (!(_thisField.GetValue(__instance) is StateReversionTracker tracker)) return;
                var asm = ExitDataVAB(tracker);
                if (asm?.parts == null) return;
                int swapped = 0, failed = 0;
                foreach (var part in asm.parts)
                {
                    if (part?.PartModulesState == null) continue;
                    foreach (var pm in part.PartModulesState)
                    {
                        var list = pm.ModuleData;
                        if (list == null) continue;
                        for (int i = 0; i < list.Count; i++)
                        {
                            if (!(DataObject.GetValue(list[i]) is ModuleData live)) continue;
                            try { list[i] = SerializedModuleData.Snapshot(live); swapped++; }
                            catch (Exception e) { failed++; if (failed == 1) Debug.LogWarning("[ExitDataSnapshot] snapshot failed (" + live.GetType().Name + "): " + e.Message); }
                        }
                    }
                }
                Debug.Log("[ExitDataSnapshot] exitDataVAB: " + swapped + " live module data replaced by snapshots, " + failed + " kept live, parts " + asm.parts.Count);
            }
            catch (Exception e) { Debug.LogError("[ExitDataSnapshot] " + e); }
        }
    }
}
