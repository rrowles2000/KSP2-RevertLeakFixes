using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using KSP.Messages;
using Redux.ExtraModTypes;
using UnityEngine;

namespace MessagePoolClear
{
    // 13 Dec 2026. One issue: recycled vessel messages keep their vessel.
    // Game code (Ksp2Redux 26w47a): MessageCenter.RecycleMessage (MessageCenter.cs:193-204) calls message.Clear() and pools the message.
    // VesselMessage.Clear (VesselMessage.cs:20-23) sets Vessel = null, but subclasses override Clear() without base.Clear(),
    // e.g. VesselSituationChangedMessage.cs:21-25, VesselLaunchedMessage.cs:22-26 -> the pooled message holds its last VesselComponent.
    // Evidence: kztest 20261213-095018 / 095711 (revert-census, bare): live edge VesselSituationChangedMessage.<Vessel>k__BackingField -> old
    // VesselComponent after reverts. Fix: postfix every such Clear() override with Vessel = null (what base.Clear does).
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
                Debug.Log("[MessagePoolClear] patched Clear() of " + names.Count + " vessel messages: " + string.Join(", ", names));
            }
            catch (Exception e) { Debug.LogError("[MessagePoolClear] not patched: " + e); }
        }

        static void Postfix(object __instance)
        {
            if (__instance is VesselMessage vm) vm.Vessel = null;
        }
    }
}
