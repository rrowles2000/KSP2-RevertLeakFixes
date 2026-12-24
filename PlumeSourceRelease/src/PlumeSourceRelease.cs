using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Redux.ExtraModTypes;
using Redux.VFX.Plume.Volumetric;
using UnityEngine;

namespace PlumeSourceRelease
{
    // VolumetricPlumeRenderer.SourceGroups (static) lists the engines whose plumes were last drawn. It is emptied only when plumes are
    // next drawn. When the last engine is gone the game empties its plume groups, but not this list, so in the VAB it keeps the
    // engines of the last flight, and through them the old craft and all its parts.
    // Found in the memory graph of flight 20261224-134329-vab-search: the list reaches all 229 objects of the old craft.
    // When: looked at once a second. Only engines that Unity has destroyed are taken out; the game rebuilds the whole list from the
    // live engines on every frame that draws plumes. No game method is patched.
    public class PlumeSourceReleasePlugin : KerbalMod
    {
        public override void OnInitialized()
        {
            base.OnInitialized();
            try
            {
                Release.Check();
                var go = new GameObject("PlumeSourceRelease");
                DontDestroyOnLoad(go);
                go.AddComponent<Watcher>();
                Debug.Log("[PlumeSourceRelease] watching for destroyed engines");
            }
            catch (Exception e) { Debug.LogError("[PlumeSourceRelease] not active: " + e); }
        }
    }

    sealed class Watcher : MonoBehaviour
    {
        float next;

        void Update()
        {
            if (Time.realtimeSinceStartup < next) return;
            next = Time.realtimeSinceStartup + 1;
            try { Release.Run(); }
            catch (Exception e)
            {
                enabled = false;    // once is enough: it would fail every second
                Debug.LogError("[PlumeSourceRelease] stopped: " + e);
            }
        }
    }

    static class Release
    {
        static readonly FieldInfo Groups = AccessTools.Field(typeof(VolumetricPlumeRenderer), "SourceGroups");
        static readonly List<object> dead = new List<object>();

        internal static void Check()
        {
            if (Groups == null || !typeof(IDictionary).IsAssignableFrom(Groups.FieldType)) throw new MissingFieldException("VolumetricPlumeRenderer.SourceGroups");
        }

        internal static void Run()
        {
            if (!(Groups.GetValue(null) is IDictionary groups) || groups.Count == 0) return;
            try
            {
                foreach (var key in groups.Keys)
                    if (key is UnityEngine.Object o && o == null) dead.Add(key);    // == null: destroyed
                foreach (var key in dead) groups.Remove(key);
                if (dead.Count > 0) Debug.Log("[PlumeSourceRelease] let go of " + dead.Count + " destroyed engines");
            }
            finally { dead.Clear(); }
        }
    }
}
