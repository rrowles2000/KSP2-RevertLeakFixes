using System;
using System.Reflection;
using HarmonyLib;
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
}
