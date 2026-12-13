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
    // 13 Dec 2026. One issue: the revert tracker's launch record aliases the LIVE craft, so a revert keeps the old craft alive.
    // Evidence: kztest runs 20261213-005601 (stock, 64 of 94 holding chains) and 012126 (46 of 76) pass
    //   GameInstance.stateRevTracker.exitDataVAB -> SerializedModuleData._dataObject (live ModuleData) -> its delegates -> old Module_* / PartComponent.
    // Game code (Ksp2Redux 26w47a):
    //   StateReversionTracker.cs:315   exitDataVAB = SerializationUtility.VesselToSerializable(activeVessel)  (in DelayedStateSave's callback, else branch)
    //   SerializationUtility.cs:225     new SerializedPartModule(module, cloneModuleData: false)  -> aliases
    //   SerializedPartModule.cs:63      cloneModuleData ? SerializedModuleData.Snapshot(value) : new SerializedModuleData(value)
    //   SerializedModuleData.cs:104-111 the aliasing constructor keeps _dataObject = the live instance; :120 Snapshot = JSON copy, "decoupled".
    // Readers of exitDataVAB afterwards: PositionGantryByVesselSize.cs:228 (location only) and the VAB-launch callback :375 (VAB path, which
    // sets exitDataVAB itself first, :385 - not touched here). So after the callback has written its buffers (:323-327), each aliasing entry is
    // swapped for the game's own Snapshot: same data, no live reference.
    public class ExitDataSnapshotPlugin : KerbalMod
    {
        public override void OnInitialized()
        {
            base.OnInitialized();
            try
            {
                var target = Patch.FindCallback();
                if (target == null) { Debug.LogError("[ExitDataSnapshot] DelayedStateSave callback not found - not patched"); return; }
                new Harmony("ExitDataSnapshot").Patch(target, postfix: new HarmonyMethod(typeof(Patch), nameof(Patch.Postfix)));
                Debug.Log("[ExitDataSnapshot] patched " + target.DeclaringType.Name + "." + target.Name);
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
