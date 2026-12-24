using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using KSP.Api;
using KSP.Api.CoreTypes;
using KSP.UI;
using KSP.UI.Binding;
using Redux.ExtraModTypes;
using UnityEngine;

namespace StagingPanelRelease
{
    // Leaks L4349f8 L944c0a L7fe0d5 L265f7d and the staging panel's four pools in L9f8f34.
    // StagingUIBindRoot.Start makes a data context on top of the provider's "stagingBin", gives it two values and then drops it:
    // no one can ever read it. But making it also subscribed it to the bin's ContextChanged event, and through the wrapper it was
    // resolved with (WrappedSubContextFromStack.ParentOverride) it points back at the panel. So for as long as the staging data
    // lives, it holds the panel, its drag-drop logic and its pools. The panel's OnDestroy cannot undo this: it kept no reference.
    // The panel's own "stagingUI" sub-context is not at fault: it is added to the panel's own context, not to the provider's.
    // When: once per panel, straight after its Start (each flight load, revert and VAB visit that makes a panel). Only that dropped
    // context is unsubscribed, found by all of: it listens to the bin, it was resolved through this very panel, and it has
    // "#stageIndex" of its own. Nothing the panel uses is touched, and no other panel's.
    public class StagingPanelReleasePlugin : KerbalMod
    {
        public override void OnInitialized()
        {
            base.OnInitialized();
            try
            {
                RuntimeHelpers.RunClassConstructor(typeof(Fields).TypeHandle);   // a renamed game member stops here: nothing is patched
                var h = new Harmony("StagingPanelRelease");
                h.PatchAll(typeof(StagingPanelReleasePlugin).Assembly);
                Debug.Log("[StagingPanelRelease] patched");
                RevertLeakFixes.PatchCheck.Watch(h, "StagingPanelRelease");
            }
            catch (Exception e) { Debug.LogError("[StagingPanelRelease] not patched: " + e); }
        }
    }

    static class Fields
    {
        internal static readonly AccessTools.FieldRef<ContextBindRoot, DataContext> PanelContext =
            AccessTools.FieldRefAccess<ContextBindRoot, DataContext>("context");
        internal static readonly AccessTools.FieldRef<DataContext, Action<IDataContextReadonly>> Listeners =
            AccessTools.FieldRefAccess<DataContext, Action<IDataContextReadonly>>("ContextChanged");
        static readonly Type Wrapper = AccessTools.Inner(typeof(DataContext), "WrappedSubContextFromStack")
            ?? throw new MissingMemberException("DataContext.WrappedSubContextFromStack");
        static readonly MethodInfo Wrapped = Getter("WrappedContext"), Parent = Getter("ParentOverride");

        static MethodInfo Getter(string name) =>
            AccessTools.PropertyGetter(Wrapper, name) ?? throw new MissingMemberException("WrappedSubContextFromStack." + name);

        internal static bool IsWrapper(object o) => o != null && o.GetType() == Wrapper;
        internal static object Inside(object wrapper) => Wrapped.Invoke(wrapper, null);
        internal static object ResolvedThrough(object wrapper) => Parent.Invoke(wrapper, null);
    }

    [HarmonyPatch(typeof(StagingUIBindRoot), "Start")]
    static class AfterStart
    {
        static bool failed;

        // a finalizer also runs when Start throws half-way; being void, it passes the exception on
        static void Finalizer(StagingUIBindRoot __instance)
        {
            try { Release(__instance); }
            catch (Exception e) { if (!failed) { failed = true; Debug.LogError("[StagingPanelRelease] release failed (logged once): " + e); } }
        }

        static void Release(StagingUIBindRoot panel)
        {
            var own = Fields.PanelContext(panel);
            if (own == null || !own.TryResolveSubContext("stagingBin", out var found)) return;
            object bin = found;
            while (Fields.IsWrapper(bin)) bin = Fields.Inside(bin);
            if (!(bin is DataContext data)) return;
            var listeners = Fields.Listeners(data);
            if (listeners == null) return;

            var dropped = new List<DataContext>();
            foreach (var d in listeners.GetInvocationList())
                if (d.Target is DataContext c && !dropped.Contains(c) && c.Properties.ContainsKey("#stageIndex")
                    && Fields.IsWrapper(c.GetStackParent()) && ReferenceEquals(Fields.ResolvedThrough(c.GetStackParent()), own))
                    dropped.Add(c);
            foreach (var c in dropped) c.SetStackParent(null, fireEvent: false);      // unsubscribes
            if (dropped.Count > 0) Debug.Log("[StagingPanelRelease] staging panel opened: cut " + dropped.Count + " unused link(s) to it");
        }
    }
}
