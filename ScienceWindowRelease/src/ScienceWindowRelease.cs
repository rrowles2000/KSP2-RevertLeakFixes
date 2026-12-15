using System;
using System.Collections.Generic;
using HarmonyLib;
using KSP.Messages;
using KSP.Sim.impl;
using Redux.ExtraModTypes;
using UnityEngine;

namespace ScienceWindowRelease
{
    // 15 Dec 2026. Frees memory after a load. The debug Vessel Science window lives for the whole game and keeps a list of
    // vessels. (1) It adds every vessel each time a game load finishes: the list is emptied just before that refill.
    // (2) Leaving to the main menu ends its message subscriptions, so it keeps the last game's vessels and is never refilled:
    // at that point the list is emptied and the window is subscribed again, so it also keeps working on the next load.
    public class ScienceWindowReleasePlugin : KerbalMod
    {
        public override void OnInitialized()
        {
            base.OnInitialized();
            try { var h = new Harmony("ScienceWindowRelease"); h.PatchAll(typeof(ScienceWindowReleasePlugin).Assembly); Debug.Log("[ScienceWindowRelease] patched"); RevertLeakFixes.PatchCheck.Watch(h, "ScienceWindowRelease"); }
            catch (Exception e) { Debug.LogError("[ScienceWindowRelease] not patched: " + e.Message); }
        }
    }

    static class Window
    {
        public const string TypeName = "DebugTools.Runtime.Controllers.VesselScienceWindowController";
        public static readonly Type T = AccessTools.TypeByName(TypeName);
        public static readonly AccessTools.FieldRef<object, List<VesselComponent>> Vessels =
            AccessTools.FieldRefAccess<List<VesselComponent>>(T, "_allVessels");
        public static int released;

        public static void Release(object window, string where)
        {
            var list = Vessels(window);
            if (list == null || list.Count == 0) return;
            released += list.Count;
            list.Clear();
            Debug.Log("[ScienceWindowRelease] vessels released (" + where + "): " + released);
        }
    }

    [HarmonyPatch(Window.TypeName, "OnGameLoaded")]
    static class BeforeScienceWindowRefill
    {
        static void Prefix(object __instance)
        {
            try { Window.Release(__instance, "load"); }
            catch (Exception e) { Debug.LogError("[ScienceWindowRelease] " + e.Message); }
        }
    }

    [HarmonyPatch(typeof(MessageCenter), "Shutdown")]
    static class AtMessageShutdown
    {
        static readonly AccessTools.FieldRef<MessageCenter, Dictionary<Type, List<SubscriptionHandle>>> Subs =
            AccessTools.FieldRefAccess<MessageCenter, Dictionary<Type, List<SubscriptionHandle>>>("_subscriptions");

        // (message type, handler) pairs the window subscribes in Awake
        static readonly (Type msg, string method)[] Handlers =
        {
            (typeof(AddVesselToMapMessage), "OnVesselAdded"),
            (typeof(VesselDestroyedMessage), "OnVesselRemoved"),
            (typeof(GameLoadFinishedMessage), "OnGameLoaded"),
        };

        // the window found among the subscriptions; held only from Prefix to Postfix of this one call
        static void Prefix(MessageCenter __instance, out object __state)
        {
            __state = null;
            try
            {
                foreach (var kv in Subs(__instance))
                    foreach (var h in kv.Value)
                    {
                        var target = h.Callback?.Target;
                        if (target != null && target.GetType() == Window.T && !h.IsPersistent) { __state = target; return; }
                    }
            }
            catch (Exception e) { Debug.LogError("[ScienceWindowRelease] " + e.Message); }
        }

        static void Postfix(MessageCenter __instance, object __state)
        {
            if (__state == null) return;
            try
            {
                if (__state is UnityEngine.Object o && o == null) return;   // window destroyed
                Window.Release(__state, "main menu");
                foreach (var (msg, method) in Handlers)
                {
                    var cb = (Action<MessageCenterMessage>)Delegate.CreateDelegate(typeof(Action<MessageCenterMessage>), __state, AccessTools.Method(Window.T, method));
                    __instance.Subscribe(msg, cb);
                }
            }
            catch (Exception e) { Debug.LogError("[ScienceWindowRelease] " + e.Message); }
        }
    }
}
