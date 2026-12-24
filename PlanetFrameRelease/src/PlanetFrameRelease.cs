using System;
using System.Reflection;
using HarmonyLib;
using KSP.Game;
using KSP.Sim.impl;
using Redux.ExtraModTypes;
using UnityEngine;

namespace PlanetFrameRelease
{
    // Leak L78eda7: UniverseModel lives as long as the game program and keeps the InertialFrame of the last game. Its
    // _bodyMotionFrame still refers to the planet it followed, and through that to the planet's parents and their destroyed
    // surfaces (CelestialBodyComponent.SurfaceProvider). UniverseModel.Reset disposes the frame's transform but not this link.
    // The frame is finished with at the menu: every load makes a new one (SpaceSimulation.CreateUniverseModel).
    // PositionUpdated is emptied as well: setting universalTime, which a fixed update may still do, calls it with a position in
    // the planet's frame. Without listeners that is only arithmetic. FloatingOrigin, the other reader of the planet frame, tests
    // for a living UniverseView first.
    // When: once each time the game has finished going to the main menu (GameManager.LoadingFlow finished), and only if the
    // universe has been reset and has no view. That flow also ends at start-up, when there is nothing to clear. Not on a revert,
    // a load or in the VAB. No game method is patched.
    public class PlanetFrameReleasePlugin : KerbalMod
    {
        static bool failed;

        public override void OnInitialized()
        {
            base.OnInitialized();
            try
            {
                Release.Check();
                GameManager.Instance.LoadingFlow.FlowFinished += OnMainMenu;
                Debug.Log("[PlanetFrameRelease] waiting for the main menu");
            }
            catch (Exception e) { Debug.LogError("[PlanetFrameRelease] not active: " + e); }
        }

        // must not throw: the game's flow still has work to do after its FlowFinished listeners
        static void OnMainMenu(object sender, EventArgs args)
        {
            try { Release.Run(); }
            catch (Exception e)
            {
                if (failed) return;
                failed = true;
                Debug.LogError("[PlanetFrameRelease] " + e);
            }
        }
    }

    static class Release
    {
        static readonly FieldInfo Planet = AccessTools.Field(typeof(InertialFrame), "_bodyMotionFrame");
        static readonly FieldInfo Listeners = AccessTools.Field(typeof(InertialFrame), "PositionUpdated");

        internal static void Check()
        {
            if (Planet == null || Listeners == null) throw new MissingFieldException("InertialFrame: _bodyMotionFrame or PositionUpdated");
        }

        internal static void Run()
        {
            var game = GameManager.Instance.Game;
            if (game == null || game.UniverseView != null) return;       // a view that is in use
            var universe = game.UniverseModel;
            if (universe is null || universe.GalacticOrigin != null) return;       // not reset: still in use
            var frame = universe.inertialReferenceFrame;
            if (frame == null || Planet.GetValue(frame) == null) return;
            Listeners.SetValue(frame, null);
            Planet.SetValue(frame, null);
            Debug.Log("[PlanetFrameRelease] main menu: the old reference frame let go of its planet");
        }
    }
}
