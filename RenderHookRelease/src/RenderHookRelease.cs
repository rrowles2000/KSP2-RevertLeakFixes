using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using KSP.Messages;
using Redux.ExtraModTypes;
using Redux.Rendering;
using UnityEngine;

namespace RenderHookRelease
{
    // Leaks L8e63c3 Ld06cea L6503c2 Lb67fbd Lff13c7 L3dff58 L057b87 Ld9452a Lf7eede Lb81422 L66d0b8: at the main menu
    // CameraRenderHooksFeature._passes still refers to render hooks of the last flight, and through them to its cameras and clouds.
    // EnqueueHooks fills the pass slots from the first one up and never empties those it does not need; the menu uses fewer than a
    // flight. The hooks themselves are unregistered correctly.
    // Runs once per return to the main menu, 2 s after the game's shutdown (which ends with MessageCenter.Shutdown), when the
    // flight's objects are destroyed and have unregistered. Not on a revert: there the new flight fills the same slots again.
    // Only slots whose hook is no longer registered are emptied. Coroutines resume between frames' rendering, and EnqueueHooks
    // always sets a slot's hook before queueing it, so rendering never meets an empty slot.
    // CameraRenderHooks.Unregister is not patched: it is small enough to be inlined into its callers, and it can be called
    // while a queued pass still needs its hook.
    public class RenderHookReleasePlugin : KerbalMod
    {
        internal static RenderHookReleasePlugin Instance;
        Coroutine pending;

        public override void OnInitialized()
        {
            base.OnInitialized();
            Instance = this;
            try { var h = new Harmony("RenderHookRelease"); h.PatchAll(typeof(RenderHookReleasePlugin).Assembly); Debug.Log("[RenderHookRelease] patched"); RevertLeakFixes.PatchCheck.Watch(h, "RenderHookRelease"); }
            catch (Exception e) { Debug.LogError("[RenderHookRelease] not patched: " + e); }
        }

        internal void Schedule()
        {
            if (pending != null) StopCoroutine(pending);
            pending = StartCoroutine(ReleaseSoon());
        }

        IEnumerator ReleaseSoon()
        {
            yield return new WaitForSecondsRealtime(2f);
            pending = null;
            Slots.Release();
        }
    }

    [HarmonyPatch(typeof(MessageCenter), "Shutdown")]
    static class AfterShutdown
    {
        static void Postfix()
        {
            try { if (RenderHookReleasePlugin.Instance != null) RenderHookReleasePlugin.Instance.Schedule(); }
            catch (Exception e) { Slots.Fail(e); }
        }
    }

    static class Slots
    {
        static bool failed;

        internal static void Fail(Exception e) { if (!failed) { failed = true; Debug.LogError("[RenderHookRelease] " + e); } }

        internal static void Release()
        {
            try
            {
                var passes = AccessTools.Field(typeof(CameraRenderHooksFeature), "_passes");
                FieldInfo hook = AccessTools.Field(AccessTools.Inner(typeof(CameraRenderHooksFeature), "HookPass"), "Hook");
                int n = 0;
                foreach (var feature in Resources.FindObjectsOfTypeAll<CameraRenderHooksFeature>())
                    foreach (var pass in (IEnumerable)passes.GetValue(feature))
                    {
                        var h = hook.GetValue(pass);
                        if (h == null || Registered(CameraRenderHooks.Hooks, h)) continue;
                        hook.SetValue(pass, null);
                        n++;
                    }
                if (n > 0) Debug.Log("[RenderHookRelease] main menu: let go of " + n + " unused render hooks");
            }
            catch (Exception e) { Fail(e); }
        }

        static bool Registered(IReadOnlyList<ICameraRenderHook> hooks, object h)
        {
            for (int i = 0; i < hooks.Count; i++) if (ReferenceEquals(hooks[i], h)) return true;
            return false;
        }
    }
}
