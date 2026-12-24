using System;
using System.Collections;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using KSP.Game;
using KSP.Rendering;
using KSP.Sim.impl;
using Redux.ExtraModTypes;
using Unity.Entities;
using UnityEngine;

namespace FlightViewRelease
{
    // Leaks L9f003b L7e2448 L976438 L58bd03 L51e364 L22f361 La97fc2 L7992de: GameInstance, GraphicsManager, FloatingOrigin, the
    // star, ambient-light and skybox managers and PhysicsSpaceProvider all keep the last game's destroyed UniverseView, its
    // scaled space or its physics space transform. They outlive the game played, nothing in the game's shutdown clears these
    // fields, and the next load only overwrites them. They are cleared together: one left over keeps the view.
    // Afterwards the fields are empty as on the first main menu after starting the game, and the next load sets them in the same
    // steps as the first (UniverseView.New, CreateUniverseViewFlowAction, GraphicsManager.Init).
    // The star, ambient-light and skybox managers use their view unchecked in every late update; GraphicsManager.Cleanup takes
    // them off the update list when a game ends. That is checked here: if one is still on the list, nothing is cleared.
    // When: once each time the game has finished going to the main menu (GameManager.LoadingFlow finished: the old scene is
    // destroyed, the menu is loaded). That flow also ends at start-up, when there is nothing to clear. Not on a revert, a load
    // or in the VAB: those use another flow. No game method is patched.
    public class FlightViewReleasePlugin : KerbalMod
    {
        static bool failed;

        public override void OnInitialized()
        {
            base.OnInitialized();
            try
            {
                RuntimeHelpers.RunClassConstructor(typeof(Release).TypeHandle);   // a renamed game field stops the mod here
                GameManager.Instance.LoadingFlow.FlowFinished += OnMainMenu;
                Debug.Log("[FlightViewRelease] waiting for the main menu");
            }
            catch (Exception e) { Debug.LogError("[FlightViewRelease] not active: " + e); }
        }

        // must not throw: the game's flow still has work to do after its FlowFinished listeners
        static void OnMainMenu(object sender, EventArgs args)
        {
            try { Release.Run(); }
            catch (Exception e)
            {
                if (failed) return;
                failed = true;
                Debug.LogError("[FlightViewRelease] " + e);
            }
        }
    }

    static class Release
    {
        static readonly FieldInfo GraphicsView = F(typeof(GraphicsManager), "UniverseView");
        static readonly FieldInfo StarView = F(typeof(CelestialBodyStarManager), "UniverseView");
        static readonly FieldInfo StarScaled = F(typeof(CelestialBodyStarManager), "ScaledSpace");
        static readonly FieldInfo ProbeView = F(typeof(CelestialBodyGIProbeManager), "UniverseView");
        static readonly FieldInfo SkyView = F(typeof(SkyboxManager), "_universeView");
        static readonly FieldInfo OriginView = F(typeof(FloatingOrigin), "universeView");
        static readonly FieldInfo PhysicsRoot = F(typeof(PhysicsSpaceProvider), "transform");
        static readonly FieldInfo Updates = F(typeof(GameInstance), "_lateUpdateList");
        static readonly FieldInfo NewUpdates = F(typeof(GameInstance), "_pendingLateUpdateAdds");

        internal static void Run()
        {
            var game = GameManager.Instance.Game;
            if (game == null || game.UniverseView != null) return;       // no game, or a view that is in use
            var graphics = game.GraphicsManager;
            var lighting = graphics == null ? null : graphics.LightingSystem;
            object star = null, probes = null, sky = null;
            if (lighting != null) { star = lighting.CelestialBodyStarManager; probes = lighting.CelestialBodyGIProbeManager; sky = lighting.SkyboxManager; }
            if (Updating(game, star) || Updating(game, probes) || Updating(game, sky))
            {
                Debug.LogWarning("[FlightViewRelease] main menu: the lighting is still being updated, nothing cleared");
                return;
            }

            int n = 0;
            if (Dead(game.UniverseView)) { game.UniverseView = null; n++; }
            n += Drop(GraphicsView, graphics) + Drop(StarView, star) + Drop(StarScaled, star) + Drop(ProbeView, probes) + Drop(SkyView, sky);
            var world = World.DefaultGameObjectInjectionWorld;
            if (world != null && world.IsCreated)
                n += Drop(OriginView, world.GetExistingSystemManaged<FloatingOrigin>()) + Drop(PhysicsRoot, world.GetExistingSystemManaged<PhysicsSpaceProvider>());
            if (n > 0) Debug.Log("[FlightViewRelease] main menu: let go of the last flight view in " + n + " places");
        }

        static bool Updating(GameInstance game, object item)
        {
            if (item == null) return false;
            foreach (var list in new[] { Updates, NewUpdates })
                foreach (var entry in (IEnumerable)list.GetValue(game)) if (ReferenceEquals(entry, item)) return true;
            return false;
        }

        static int Drop(FieldInfo field, object owner)
        {
            if (owner == null || !Dead(field.GetValue(owner))) return 0;
            field.SetValue(owner, null);
            return 1;
        }

        static FieldInfo F(Type type, string name) => AccessTools.Field(type, name) ?? throw new MissingFieldException(type.Name + "." + name);

        // set, but destroyed: Unity's == null is true for a destroyed object, "is null" only for a real null
        static bool Dead(object value) => value is UnityEngine.Object o && o == null;
    }
}
