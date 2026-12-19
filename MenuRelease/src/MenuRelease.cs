using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using KSP.Game;
using KSP.Messages;
using Redux.ExtraModTypes;
using Unity.Entities;
using UnityEngine;

namespace MenuRelease
{
    // 15 Dec 2026. Frees memory on the main menu. After leaving a game, several game and Redux objects that live on keep
    // references to the last game's vessels, parts and planets until the next load replaces them (about 500 MB in our tests).
    // Two seconds after the game has shut down on the way to the main menu, those references are cleared: each one is a stale
    // reference that the next load sets again (or a scratch list that is filled again before use).
    public class MenuReleasePlugin : KerbalMod
    {
        internal static MenuReleasePlugin Instance;

        public override void OnInitialized()
        {
            base.OnInitialized();
            Instance = this;
            try { var h = new Harmony("MenuRelease"); h.PatchAll(typeof(MenuReleasePlugin).Assembly); Debug.Log("[MenuRelease] patched"); RevertLeakFixes.PatchCheck.Watch(h, "MenuRelease"); }
            catch (Exception e) { Debug.LogError("[MenuRelease] not patched: " + e.Message); }
        }

        internal void Schedule() => StartCoroutine(ReleaseSoon());

        IEnumerator ReleaseSoon()
        {
            yield return new WaitForSecondsRealtime(2f);
            Releaser.Run("2 s");
            yield return new WaitForSecondsRealtime(8f);   // again: some menu objects pick up a stale reference after the first pass
            Releaser.Run("10 s");
        }
    }

    // the game's shutdown on the way to the main menu ends with MessageCenter.Shutdown (GameInstance.CoroutineShutdown)
    [HarmonyPatch(typeof(MessageCenter), "Shutdown")]
    static class AfterShutdown
    {
        static void Postfix()
        {
            try { MenuReleasePlugin.Instance?.Schedule(); }
            catch (Exception e) { Debug.LogError("[MenuRelease] " + e.Message); }
        }
    }

    // every action group, weakly, so the ones of the last game can be emptied on the main menu (ActionGroup.Clear unsubscribes)
    [HarmonyPatch]
    static class TrackActionGroups
    {
        internal static readonly List<WeakReference> Groups = new List<WeakReference>();
        static MethodBase TargetMethod() => AccessTools.FirstConstructor(AccessTools.TypeByName("KSP.Sim.impl.ActionGroup"), c => c.GetParameters().Length == 1);
        static void Postfix(object __instance)
        {
            if (Groups.Count >= 4096) Groups.RemoveAll(w => !w.IsAlive);
            Groups.Add(new WeakReference(__instance));
        }
    }

    static class Releaser
    {
        const BindingFlags All = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        static readonly List<string> log = new List<string>();

        static object Get(object o, string name)
        {
            if (o == null) return null;
            for (var t = o is Type st ? st : o.GetType(); t != null; t = t.BaseType)
            {
                object inst = o is Type ? null : o;
                var f = t.GetField(name, All | BindingFlags.DeclaredOnly); if (f != null) return f.GetValue(inst);
                var p = t.GetProperty(name, All | BindingFlags.DeclaredOnly); if (p != null) return p.GetValue(inst, null);
            }
            throw new MissingMemberException((o is Type tt ? tt : o.GetType()).Name + "." + name);
        }

        static object Path(object o, string path) { foreach (var n in path.Split('.')) { o = Get(o, n); if (o == null) return null; } return o; }

        static void SetNull(object o, string name)
        {
            for (var t = o.GetType(); t != null; t = t.BaseType)
            {
                var f = t.GetField(name, All | BindingFlags.DeclaredOnly); if (f != null) { f.SetValue(o, null); return; }
            }
            throw new MissingMemberException(o.GetType().Name + "." + name);
        }

        static void ClearList(object list) { if (list is IList l) l.Clear(); else if (list is IDictionary d) d.Clear(); else list?.GetType().GetMethod("Clear", Type.EmptyTypes)?.Invoke(list, null); }

        static Type T(string n) => AccessTools.TypeByName(n) ?? throw new TypeLoadException(n);

        static object System(string typeName)
        {
            var t = T(typeName);
            foreach (var w in World.All) { var s = w.GetExistingSystemManaged(t); if (s != null) return s; }
            return null;
        }

        static void Step(string name, Func<string> act)
        {
            string r;
            try { r = act() ?? "ok"; } catch (Exception e) { r = "FAILED " + e.GetType().Name + ": " + e.Message; }
            log.Add(name + " " + r);
        }

        internal static void Run(string when)
        {
            var game = GameManager.Instance?.Game;
            if (game == null) return;
            try { if (game.GlobalGameState.GetGameState().GameState != GameState.MainMenu) { Debug.Log("[MenuRelease] not on the main menu, skipped"); return; } }
            catch { }
            log.Clear();

            // Redux: structural force frames by owner (its own dispose + clear)
            Step("force-frames", () => { AccessTools.Method(T("Redux.Ecs.Structural.StructuralPhysicsService"), "DisposeForceFrames").Invoke(null, null); return null; });
            // Redux: pooled render-hook passes still pointing at hooks that are no longer registered
            Step("hook-passes", () =>
            {
                Type ft = T("Redux.Rendering.CameraRenderHooksFeature"), ht = T("Redux.Rendering.CameraRenderHooks");
                var live = new HashSet<object>(); foreach (var h in (IEnumerable)ht.GetProperty("Hooks", All).GetValue(null, null)) live.Add(h);
                int n = 0;
                foreach (var f in Resources.FindObjectsOfTypeAll(ft))
                    foreach (var hp in (IEnumerable)Get(f, "_passes"))
                    {
                        var hf = hp.GetType().GetField("Hook", All); var h = hf.GetValue(hp);
                        if (h != null && !live.Contains(h)) { hf.SetValue(hp, null); n++; }
                    }
                live.Clear();
                return n + " cleared";
            });
            // Redux ECS scratch lists (cleared before use, not after)
            Step("resource-flow-active", () => { var s = System("Redux.ResourceFlow.ResourceFlowSystem"); if (s == null) return "no system"; ClearList(Get(s, "_active")); return null; });
            Step("drag-modules", () =>
            {
                var s = System("Redux.Ecs.Modules.DragSystem"); if (s == null) return "no system";
                ClearList(Get(s, "_modules"));
                s.GetType().GetField("_modulesOrderVersion", All).SetValue(s, -1);
                s.GetType().GetField("_modulesListVersion", All).SetValue(s, -1);
                return null;
            });
            Step("eclipse-table", () => { ClearList(Get(T("Redux.Rendering.Eclipses.EclipseOccluderTable"), "_indexOf")); return null; });
            // game: stale references to the last game's objects
            Step("transmitter", () => { var r = Get(game, "ResearchInventoryManager"); if (r == null) return "none"; SetNull(r, "_transmitterToUse"); return null; });
            Step("report-storage", () =>
            {
                int n = 0;
                var p = Path(game, "ViewController.DataProvider.ResearchReportDataProvider"); if (p != null) { SetNull(p, "_scienceStorageComponent"); n++; }
                var instr = Path(game, "UI._flightHud._instruments") as IDictionary;
                if (instr != null)
                    foreach (var v in instr.Values)
                    {
                        if (v == null) continue;
                        var f = v.GetType().GetField("_viewDataProvider", All); if (f == null) continue;
                        var q = Path(f.GetValue(v), "ResearchReportDataProvider"); if (q != null) { SetNull(q, "_scienceStorageComponent"); n++; }
                    }
                return n + " cleared";
            });
            // StagingDataProvider.Reset releases its data source but keeps VesselDeltaV (the last vessel's delta-v component, and
            // through it every part); each reader fetches it again from the data source when it is null
            // ResourceDataProvider.Reset likewise unsubscribes from the last vessel's staging component but keeps it in
            // _stagingComponent, and through its VesselDVComponent the same delta-v component; SyncTo sets it again on the next vessel
            Step("staging-deltav", () =>
            {
                var dp = Path(game, "ViewController.DataProvider"); if (dp == null) return "none";
                int n = 0;
                var s = Get(dp, "StagingDataProvider");
                if (s != null && Get(s, "VesselDeltaV") != null) { SetNull(s, "VesselDeltaV"); n++; }
                var r = Get(dp, "ResourceDataProvider");
                var sc = Get(r, "_stagingComponent");
                if (sc != null)
                {
                    var h = Delegate.CreateDelegate(typeof(Action), r, AccessTools.Method(r.GetType(), "OnStagingStackChanged"));
                    sc.GetType().GetEvent("StagingStackChanged", All).RemoveEventHandler(sc, h);
                    SetNull(r, "_stagingComponent"); n++;
                }
                return n + " cleared";
            });
            Step("pqs-vessel", () =>
            {
                int n = 0, pq = 0;
                foreach (var pqs in Resources.FindObjectsOfTypeAll(T("KSP.Rendering.Planets.PQS"))) pq++;
                foreach (var r in Resources.FindObjectsOfTypeAll(T("KSP.Rendering.Planets.PQSRenderer")))
                    if (Get(r, "activeSimVessel") != null) { SetNull(r, "activeSimVessel"); n++; }
                return n + " cleared (" + pq + " PQS)";
            });
            Step("action-groups", () =>
            {
                int n = 0; var clear = T("KSP.Sim.impl.ActionGroup").GetMethod("Clear", All | BindingFlags.DeclaredOnly, null, Type.EmptyTypes, null);
                foreach (var w in TrackActionGroups.Groups) { var g = w.Target; if (g != null && ((IList)g).Count > 0) { clear.Invoke(g, null); n++; } }
                TrackActionGroups.Groups.RemoveAll(w => !w.IsAlive);
                return n + " emptied";
            });
            Step("maneuver-staging", () => { var m = Path(game, "SpaceSimulation.maneuvers"); if (m == null) return "none"; SetNull(m, "_stagingComponent"); return null; });
            Step("observer", () =>
            {
                var managers = new List<object> { Get(game, "CameraManager") };
                foreach (var pp in Resources.FindObjectsOfTypeAll(T("KSP.Rendering.PostProcessingSystem"))) managers.Add(Get(pp, "CameraManager"));
                var seen = new HashSet<object>(); int n = 0;
                foreach (var m in managers)
                {
                    var o = Path(m, "_physicsCameraStack.FlightCamRig.Observer");
                    if (o == null || !seen.Add(o)) continue;
                    SetNull(o, "_observingSimObj"); SetNull(o, "_referenceBody"); n++;
                }
                seen.Clear(); managers.Clear();
                return n + " cleared";
            });
            Step("ground-contact", () =>
            {
                var h = Path(game, "ViewController.propertyViewHandle"); if (h == null) return "none";
                AccessTools.Property(h.GetType(), "ActiveVesselGroundContactHistory").SetValue(h, ((KSP.Sim.impl.VesselComponent)null, false, default(DateTime)), null);
                return null;
            });
            Step("flood-fill", () => { var f = Get(T("KSP.Sim.ResourceSystem.ResourceFlowPriorityQuerySolver"), "SharedFloodFillFrontier"); f.GetType().GetMethod("Clear", Type.EmptyTypes).Invoke(f, null); return null; });
            Step("frame-snap", () => { ClearList(Get(T("KSP.Sim.impl.InertialFrame"), "onFrameSnapComplete")); return null; });
            Step("pro-flare", () => { var f = Get(game.GraphicsManager, "_proFlare"); if (f == null) return "none"; SetNull(f, "transformModel"); return null; });
            Step("eclipse-occluders", () =>
            {
                int n = 0;
                foreach (var m in Resources.FindObjectsOfTypeAll(T("KSP.Rendering.CelestialBodyStarManager"))) { ClearList(Get(m, "_localEclipseOccluders")); n++; }
                return n + " cleared";
            });
            Step("roster-ksc", () => { var k = Path(game, "SessionManager.KerbalRosterManager"); if (k == null) return "none"; SetNull(k, "_ksc"); return null; });

            Debug.Log("[MenuRelease] released (" + when + "): " + string.Join("; ", log));
            log.Clear();
        }
    }
}
