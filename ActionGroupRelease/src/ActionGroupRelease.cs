using System;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using KSP.Api;
using KSP.Api.CoreTypes;
using KSP.Sim.Definitions;
using Redux.ExtraModTypes;
using UnityEngine;

namespace ActionGroupRelease
{
    // 15 Dec 2026. Frees memory after a scene change: a toggle action (ModuleActionGroupAction with a state property) listens
    // to its property's OnChangedValue. That property belongs to the part's module data, which can outlive the part's view
    // module (the vessel stays in the simulation while its view is rebuilt per scene), so each old view module stayed in memory
    // through its actions. When a part module is destroyed, its actions stop listening before the module drops them.
    // 23 Dec 2026 (leak L0e7a38). The vessel's own action group lists (VesselComponent._actionGroupList) keep the actions too, and
    // are not emptied when the view goes, so after a revert the old vessels still held every old module. Each action now also
    // lets go of the module's method (the game's own "no action bound" takes its place), whatever still holds the action.
    // 23 Dec 2026 (leak L8a66a6). The part menu's buttons and the stage action (ModuleAction) are kept in the part's module data
    // (ModuleData.AddAction, SetStageActivationAction), which outlives the module too: those that point to the destroyed module
    // let go of it in the same way. A rebuilt part's new module puts its own actions in their place, and those are left alone.
    public class ActionGroupReleasePlugin : KerbalMod
    {
        public override void OnInitialized()
        {
            base.OnInitialized();
            try { var h = new Harmony("ActionGroupRelease"); h.PatchAll(typeof(ActionGroupReleasePlugin).Assembly); Debug.Log("[ActionGroupRelease] patched"); RevertLeakFixes.PatchCheck.Watch(h, "ActionGroupRelease"); }
            catch (Exception e) { Debug.LogError("[ActionGroupRelease] not patched: " + e.Message); }
        }
    }

    [HarmonyPatch(typeof(PartBehaviourModule), "OnDestroy")]
    static class BeforeModuleDestroyed
    {
        static readonly MethodInfo Handler = AccessTools.Method(typeof(ModuleActionGroupAction), "StateProperty_OnChangedValue", new[] { typeof(bool) });
        static int released;

        static void Prefix(PartBehaviourModule __instance)
        {
            try { DataActions.Release(__instance); }
            catch (Exception e) { Debug.LogError("[ActionGroupRelease] " + __instance.GetType().Name + " data actions: " + e.Message); }
            var actions = __instance.ModuleActions;
            if (actions == null || Handler == null) return;
            for (int i = 0; i < actions.Count; i++)
            {
                var a = actions[i];
                if (a == null) continue;
                var prop = a.StateProperty;
                try
                {
                    a.InternalBindDelegate(null);
                    if (prop == null) continue;
                    prop.OnChangedValue -= (Action<bool>)Delegate.CreateDelegate(typeof(Action<bool>), a, Handler);
                    if (++released == 1 || released % 1000 == 0) Debug.Log("[ActionGroupRelease] actions released: " + released);
                }
                catch (Exception e) { Debug.LogError("[ActionGroupRelease] " + __instance.GetType().Name + ": " + e.Message); }
            }
        }
    }

    // the actions a part module put in its part's module data
    static class DataActions
    {
        static readonly AccessTools.FieldRef<DelegateAction, Delegate> Bound = AccessTools.FieldRefAccess<DelegateAction, Delegate>("action");
        static int released;

        internal static void Release(PartBehaviourModule module)
        {
            if (module.DataModules == null) return;
            foreach (var data in module.DataModules.Values)
            {
                var context = data?.ModuleDataContext;
                if (context == null) continue;
                foreach (var action in context.Actions.Values) Release(action, module);          // the stage action
                foreach (var sub in context.SubContexts.Values)                                   // the part menu's buttons
                    if (sub.TryResolveAction(ModuleData.ACTION_KEY_IN_SUBCONTEXT, out var action)) Release(action, module);
            }
        }

        static void Release(IAction action, PartBehaviourModule module)
        {
            if (!(action is ModuleAction a) || !PointsTo(Bound(a)?.Target, module)) return;
            a.InternalBindDelegate(null);
            if (++released == 1 || released % 1000 == 0) Debug.Log("[ActionGroupRelease] data actions released: " + released);
        }

        // the module itself, or a lambda's closure that captured it (Module_ScienceExperiment)
        static bool PointsTo(object target, PartBehaviourModule module)
        {
            if (target == null) return false;
            if (ReferenceEquals(target, module)) return true;
            if (!target.GetType().IsDefined(typeof(CompilerGeneratedAttribute), false)) return false;
            foreach (var f in target.GetType().GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
                if (ReferenceEquals(f.GetValue(target), module)) return true;
            return false;
        }
    }
}
