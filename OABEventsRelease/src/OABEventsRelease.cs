using System;
using HarmonyLib;
using KSP.Game;
using KSP.OAB;
using Redux.ExtraModTypes;
using UnityEngine;

namespace OABEventsRelease
{
    // 13 Dec 2026. Frees memory after leaving the VAB: the VAB toolbar gives its UI events to the console
    // (ConsoleControl.OABEvents) and they are kept after the VAB closes, together with the VAB's craft. When the toolbar
    // is destroyed and the console still holds its events, the console's reference is cleared.
    // Measured with the other VAB-revert fixes: kztest 20261213-150820 (953 -> 0 earlier-flight sim objects, -523 MB Mono heap).
    public class OABEventsReleasePlugin : KerbalMod
    {
        public override void OnInitialized()
        {
            base.OnInitialized();
            try { var h = new Harmony("OABEventsRelease"); h.PatchAll(typeof(OABEventsReleasePlugin).Assembly); Debug.Log("[OABEventsRelease] patched"); RevertLeakFixes.PatchCheck.Watch(h, "OABEventsRelease"); }
            catch (Exception e) { Debug.LogError("[OABEventsRelease] not patched: " + e.Message); }
        }
    }

    [HarmonyPatch(typeof(ObjectAssemblyToolbar), "OnDestroy")]
    static class AfterToolbarDestroyed
    {
        static readonly AccessTools.FieldRef<ObjectAssemblyToolbar, ObjectAssemblyUIEvents> UiEvents =
            AccessTools.FieldRefAccess<ObjectAssemblyToolbar, ObjectAssemblyUIEvents>("uiEvents");

        static void Postfix(ObjectAssemblyToolbar __instance)
        {
            var console = GameManager.Instance?.Game?.ConsoleControl;
            if (console == null || console.OABEvents == null || console.OABEvents != UiEvents(__instance)) return;
            console.OABEvents = null;
            Debug.Log("[OABEventsRelease] VAB closed: let go of its UI events (ConsoleControl.OABEvents)");
        }
    }
}
