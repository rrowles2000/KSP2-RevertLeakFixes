using System;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using KSP.Api;
using KSP.Api.CoreTypes;
using KSP.Game;
using KSP.Sim.impl;
using KSP.UI;
using Redux.ExtraModTypes;
using UnityEngine;

namespace ResearchWindowRelease
{
    // Leaks Lbaf6ba Lc79d3f L89480b L8763ef L4f7ab7, 8 of La40657, 2 of L9f8f34; also one holder of the last craft.
    // The research inventory window puts its buttons, values and row pools into the context of the ResearchReportDataProvider,
    // which outlives it, and its OnDestroy takes none of them out. It also listens to the craft's science storage, and
    // UnsubscribeFromVessel skips a craft that is being destroyed (by then Update may have dropped _curVessel as well).
    // The provider in turn never forgets the storage: SyncTo(null) and Reset leave _scienceStorageComponent set, and with it
    // the last craft.
    // Runs when the window is destroyed: leaving to the menu, and on a revert or reload (each load makes a new view controller,
    // provider and window).
    // Only this window's own entries and handlers are removed, compared by identity, so a new window that has already put its
    // own in keeps them. The storage is forgotten only when the window AND the craft are gone, whichever goes last: while a
    // window lives it reads the storage without a null check.
    // Not covered: L0e3088 (GameInstance.ResearchInventoryManager) is left, as ViewDataProvider.SetResearchManagerVisible uses
    // it without a null check. It is one reference, replaced by the next window.
    public class ResearchWindowReleasePlugin : KerbalMod
    {
        public override void OnInitialized()
        {
            base.OnInitialized();
            try { var h = new Harmony("ResearchWindowRelease"); h.PatchAll(typeof(ResearchWindowReleasePlugin).Assembly); Debug.Log("[ResearchWindowRelease] patched"); RevertLeakFixes.PatchCheck.Watch(h, "ResearchWindowRelease"); }
            catch (Exception e) { Debug.LogError("[ResearchWindowRelease] not patched: " + e); }
        }
    }

    static class Release
    {
        static readonly AccessTools.FieldRef<ResearchInventoryManagerUI, ResearchReportDataProvider> Provider =
            AccessTools.FieldRefAccess<ResearchInventoryManagerUI, ResearchReportDataProvider>("_researchReportDataProvider");
        static readonly FieldInfo Transmitter = AccessTools.Field(typeof(ResearchInventoryManagerUI), "_transmitterToUse");
        static readonly FieldInfo ReportPool = AccessTools.Field(typeof(ResearchInventoryManagerUI), "_researchReportBasePrefabPool");
        static readonly AccessTools.FieldRef<ResearchReportDataProvider, ScienceStorageComponent> Storage =
            AccessTools.FieldRefAccess<ResearchReportDataProvider, ScienceStorageComponent>("_scienceStorageComponent");
        static readonly AccessTools.FieldRef<DelegateAction, Delegate> ActionTarget =
            AccessTools.FieldRefAccess<DelegateAction, Delegate>("action");
        // the fields behind the four events the window subscribes to
        static readonly FieldInfo[] Events = new[] { "StoredReportsChanged", "ActiveTransmitterChanged", "OnControlStatusChanged", "OnTransmissionUpdated" }
            .Select(n => AccessTools.Field(typeof(ScienceStorageComponent), n)).ToArray();

        internal static void Window(ResearchInventoryManagerUI w)
        {
            Transmitter.SetValue(w, null);
            var provider = Provider(w);
            if (provider == null) return;
            int handlers = Unhook(provider.ScienceStorageComponent, w);
            int entries = Forget(provider.Context, w);
            if (handlers + entries > 0)
                Debug.Log("[ResearchWindowRelease] window destroyed: let go of " + entries + " context entries, " + handlers + " science storage handlers");
            if (HasLiveWindow(provider)) return;                                     // a newer window has taken the provider over
            var vessel = provider.DataSource;
            if (vessel == null || vessel.IsDestroyedOrBeingDestroyed) ForgetStorage(provider);   // else: at the provider's next Reset
        }

        internal static void ProviderReset(ResearchReportDataProvider provider)
        {
            if (Storage(provider) == null) return;
            if (HasLiveWindow(provider)) return;           // it may still read the storage; done when it is destroyed
            ForgetStorage(provider);
        }

        // the window whose "close" button is in the provider's context (this window's own is out by the time Window() asks)
        static bool HasLiveWindow(ResearchReportDataProvider provider) =>
            provider.Context != null && provider.Context.Actions.TryGetValue("CloseWindow", out var a) && a is DelegateAction d
            && ActionTarget(d)?.Target is ResearchInventoryManagerUI user && user != null;

        static void ForgetStorage(ResearchReportDataProvider provider)
        {
            if (Storage(provider) == null) return;
            Storage(provider) = null;
            Debug.Log("[ResearchWindowRelease] no window and no craft: let go of the last science storage");
        }

        static int Unhook(ScienceStorageComponent storage, ResearchInventoryManagerUI w)
        {
            if (storage == null) return 0;
            int n = 0;
            foreach (var f in Events)
            {
                var all = (Delegate)f.GetValue(storage);
                if (all == null) continue;
                var rest = all;
                foreach (var d in all.GetInvocationList())
                    if (ReferenceEquals(d.Target, w)) { rest = Delegate.Remove(rest, d); n++; }
                if (!ReferenceEquals(rest, all)) f.SetValue(storage, rest);
            }
            return n;
        }

        static int Forget(DataContext context, ResearchInventoryManagerUI w)
        {
            if (context == null) return 0;
            int n = 0;
            foreach (var key in context.Actions.Where(a => a.Value is DelegateAction d && ReferenceEquals(ActionTarget(d)?.Target, w)).Select(a => a.Key).ToList())
            { context.RemoveActionInternal(key, fireEvent: false); n++; }

            var own = new object[]
            {
                w.ActiveFilterCount, w.VesselName, w.VesselType, w.SampleScienceTotal, w.DataScienceTotal, w.DataECTotal,
                w.DataTimeTotal, w.ShowCompletedReports, w.VesselCanTransmit, w.VesselTransmitError
            };
            foreach (var key in context.Properties.Where(p => own.Any(o => o != null && ReferenceEquals(o, p.Value))).Select(p => p.Key).ToList())
            { context.RemovePropertyInternal(key, fireEvent: false); n++; }

            // prefabs and row pools sit in a sub-context; it is this window's when it holds this window's pool
            var pool = ReportPool.GetValue(w);
            if (pool != null && context.SubContexts.TryGetValue("Prefabs", out var prefabs)
                && prefabs.TryResolveProperty("ReportBasePool", out IProperty held) && ReferenceEquals(held?.GetObject(), pool))
            { context.RemoveSubContextInternal("Prefabs", fireEvent: false); n++; }
            return n;
        }
    }

    static class Errors
    {
        static bool logged;
        internal static void Log(Exception e) { if (logged) return; logged = true; Debug.LogError("[ResearchWindowRelease] " + e); }
    }

    // a finalizer, so it runs even if the window's own OnDestroy throws (that exception goes on as before)
    [HarmonyPatch(typeof(ResearchInventoryManagerUI), "OnDestroy")]
    static class AfterWindowDestroyed
    {
        static void Finalizer(ResearchInventoryManagerUI __instance)
        {
            try { Release.Window(__instance); } catch (Exception e) { Errors.Log(e); }
        }
    }

    // Reset runs at the start of every SyncTo (which then sets the new craft's storage) and from Shutdown
    [HarmonyPatch(typeof(ResearchReportDataProvider), "Reset")]
    static class AfterProviderReset
    {
        static void Postfix(ResearchReportDataProvider __instance)
        {
            try { Release.ProviderReset(__instance); } catch (Exception e) { Errors.Log(e); }
        }
    }
}
