using System;
using HarmonyLib;
using KSP.UI.Binding;
using Redux.ExtraModTypes;
using UnityEngine;

namespace ListViewRelease
{
    // Leaks Leeba52 L9c5982 L4da8d4 L4339dc L4349f8 L944c0a L7fe0d5 L265f7d, part of L9f8f34: a list on screen (UIList_ListView)
    // listens to the data list it shows, through its ContextListView. When the data outlives the window, that subscription
    // keeps the destroyed list, its rows' container and its create/delete-row methods in memory.
    // UIList_ListView.OnDestroy unbinds the view only when it shows part of a list (_usesVisibleRange), and the base class only
    // detaches from the data context, so an ordinary list never unsubscribes.
    // Runs whenever any such list is destroyed: leaving a flight, the VAB or the game, and wherever the game destroys a panel.
    // It only ends the subscription. ContextListView.Unbind is not used: it also deletes the rows and hands them back to pools
    // that may already be gone.
    public class ListViewReleasePlugin : KerbalMod
    {
        public override void OnInitialized()
        {
            base.OnInitialized();
            try { Tally.Create(); var h = new Harmony("ListViewRelease"); h.PatchAll(typeof(ListViewReleasePlugin).Assembly); Debug.Log("[ListViewRelease] patched"); RevertLeakFixes.PatchCheck.Watch(h, "ListViewRelease"); }
            catch (Exception e) { Debug.LogError("[ListViewRelease] not patched: " + e); }
        }
    }

    [HarmonyPatch(typeof(UIList_ListView), "OnDestroy")]
    static class AfterListDestroyed
    {
        static bool failed;

        static void Postfix(UIList_ListView __instance)
        {
            try
            {
                var view = __instance.ListView;
                if (view == null || view.ItemSourceProperty == null) return;
                view.ItemSourceProperty = null;      // unsubscribes; with no source the view does not touch its rows
                Tally.Add();
            }
            catch (Exception e) { if (!failed) { failed = true; Debug.LogError("[ListViewRelease] " + e); } }
        }
    }

    // Many lists go at once: one log line for them all, 2 s after the first. Switched off in between.
    class Tally : MonoBehaviour
    {
        static Tally instance;
        int count; float due;

        internal static void Create()
        {
            var go = new GameObject("ListViewRelease.Tally"); DontDestroyOnLoad(go);
            instance = go.AddComponent<Tally>(); instance.enabled = false;
        }

        internal static void Add()
        {
            if (instance == null) return;
            if (instance.count++ == 0) { instance.due = Time.realtimeSinceStartup + 2; instance.enabled = true; }
        }

        void Update()
        {
            if (Time.realtimeSinceStartup < due) return;
            Debug.Log("[ListViewRelease] let go of " + count + " destroyed list(s)");
            count = 0; enabled = false;
        }
    }
}
