using System;
using System.Reflection;
using HarmonyLib;
using KSP.OAB;
using Redux.ExtraModTypes;
using SpaceWarp2.API.Backend.SaveGameManager;
using SpaceWarp2.API.SaveGameManager;
using UnityEngine;

namespace ColorPickerSaveRelease
{
    // 13 Dec 2026. Frees memory after leaving the VAB: the VAB color picker registers a campaign save entry ("Redux.ColorManager")
    // whose callbacks refer to the picker, so the entry keeps the closed picker and the VAB's craft. When the picker is destroyed
    // and the entry still refers to it, the entry's callbacks are replaced by ones that do the same with no picker (save: nothing,
    // load: nothing, new: data unchanged). The entry and its saved data stay registered; the next picker registers again as before.
    // Measured with the other VAB-revert fixes: kztest 20261213-151205 (953 -> 0 earlier-flight sim objects, -469 MB Mono heap).
    public class ColorPickerSaveReleasePlugin : KerbalMod
    {
        public override void OnInitialized()
        {
            base.OnInitialized();
            try { var h = new Harmony("ColorPickerSaveRelease"); h.PatchAll(typeof(ColorPickerSaveReleasePlugin).Assembly); Debug.Log("[ColorPickerSaveRelease] patched"); RevertLeakFixes.PatchCheck.Watch(h, "ColorPickerSaveRelease"); }
            catch (Exception e) { Debug.LogError("[ColorPickerSaveRelease] not patched: " + e.Message); }
        }
    }

    [HarmonyPatch(typeof(ObjectAssemblyColorPicker), "OnDestroy")]
    static class AfterPickerDestroyed
    {
        const string Guid = "Redux.ColorManager";

        static void Postfix(ObjectAssemblyColorPicker __instance)
        {
            var list = ModSaves.PluginCampaignData;
            if (list == null) return;
            foreach (var e in list)
            {
                if (e == null || e.ModGuid != Guid) continue;
                if (!RefersTo(e.LoadEventCallback, __instance) && !RefersTo(e.SaveEventCallback, __instance) && !RefersTo(e.NewEventCallback, __instance)) continue;
                e.SaveEventCallback = data => { };
                e.LoadEventCallback = data => { };
                e.NewEventCallback = data => data;
                Debug.Log("[ColorPickerSaveRelease] VAB closed: color picker save entry no longer refers to the closed picker (data kept)");
            }
        }

        // the callbacks are adapters whose closure holds the picker's own methods: look one level into the closure
        static bool RefersTo(Delegate d, object picker)
        {
            if (d == null) return false;
            if (ReferenceEquals(d.Target, picker)) return true;
            var t = d.Target; if (t == null) return false;
            foreach (var f in t.GetType().GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
                if (f.GetValue(t) is Delegate inner)
                    foreach (var x in inner.GetInvocationList()) if (ReferenceEquals(x.Target, picker)) return true;
            return false;
        }
    }
}
