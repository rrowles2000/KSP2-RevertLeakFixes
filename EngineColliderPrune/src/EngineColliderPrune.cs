using System;
using System.Collections.Generic;
using HarmonyLib;
using KSP.Modules;
using KSP.Sim.impl;
using Redux.ExtraModTypes;
using UnityEngine;

namespace EngineColliderPrune
{
    // 13 Dec 2026. Frees memory after a revert: the engines' shared collider lookup (Module_Engine._colliderParts, collider -> part)
    // is only emptied when the engine count reaches zero, which a revert does not always do, so it can keep parts of the previous
    // flight. After an engine is destroyed, entries whose collider or part has been destroyed are removed on the next frame.
    // Measured with the other VAB-revert fixes: kztest 20261213-150048 (953 -> 57 earlier-flight sim objects, -450 MB Mono heap).
    public class EngineColliderPrunePlugin : KerbalMod
    {
        public override void OnInitialized()
        {
            base.OnInitialized();
            try
            {
                new Harmony("EngineColliderPrune").PatchAll(typeof(EngineColliderPrunePlugin).Assembly);
                var go = new GameObject("EngineColliderPrune"); DontDestroyOnLoad(go); go.AddComponent<Pruner>();
                Debug.Log("[EngineColliderPrune] patched");
            }
            catch (Exception e) { Debug.LogError("[EngineColliderPrune] not patched: " + e.Message); }
        }
    }

    sealed class Pruner : MonoBehaviour
    {
        internal static bool Due;
        static readonly Dictionary<Collider, PartBehavior> Lookup =
            (Dictionary<Collider, PartBehavior>)AccessTools.Field(typeof(Module_Engine), "_colliderParts").GetValue(null);
        static readonly List<Collider> gone = new List<Collider>();

        void Update()
        {
            if (!Due) return;
            Due = false;
            foreach (var kv in Lookup) if (kv.Key == null || kv.Value == null) gone.Add(kv.Key);    // Unity null = destroyed
            foreach (var c in gone) Lookup.Remove(c);
            if (gone.Count > 0) Debug.Log("[EngineColliderPrune] removed " + gone.Count + " destroyed entries from the engine collider lookup");
            gone.Clear();
        }
    }

    [HarmonyPatch(typeof(Module_Engine), "OnDestroy")]
    static class AfterEngineDestroyed
    {
        static void Postfix() => Pruner.Due = true;
    }
}
