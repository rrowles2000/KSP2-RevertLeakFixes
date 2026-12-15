using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using KSP.Messages;
using Redux.ExtraModTypes;
using UnityEngine;

namespace MessagePoolClear
{
    // 13 Dec 2026. Frees memory after Revert to Launch: vessel messages recycled into the message pool can keep the
    // vessel they last carried. A postfix on each VesselMessage subclass's Clear() sets Vessel = null when the message is recycled.
    // Measured: kztest 20261213-095018 / 095711 / 100410 (revert-census).
    public class MessagePoolClearPlugin : KerbalMod
    {
        public override void OnInitialized()
        {
            base.OnInitialized();
            try
            {
                var h = new Harmony("MessagePoolClear");
                var post = new HarmonyMethod(typeof(MessagePoolClearPlugin), nameof(Postfix));
                var names = new List<string>();
                Type[] types;
                try { types = typeof(VesselMessage).Assembly.GetTypes(); }
                catch (ReflectionTypeLoadException e) { types = Array.FindAll(e.Types, t => t != null); }
                foreach (var t in types)
                {
                    if (t == typeof(VesselMessage) || !typeof(VesselMessage).IsAssignableFrom(t)) continue;
                    var m = t.GetMethod("Clear", BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly, null, Type.EmptyTypes, null);
                    if (m == null || m.GetMethodBody() == null) continue;
                    h.Patch(m, postfix: post);
                    names.Add(t.Name);
                }
                Debug.Log("[MessagePoolClear] patched Clear() of " + names.Count + " vessel messages: " + string.Join(", ", names)); RevertLeakFixes.PatchCheck.Watch(h, "MessagePoolClear");
            }
            catch (Exception e) { Debug.LogError("[MessagePoolClear] not patched: " + e); }
        }

        static void Postfix(object __instance)
        {
            if (__instance is VesselMessage vm) vm.Vessel = null;
        }
    }
}
