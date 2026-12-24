using System;
using System.Reflection;
using HarmonyLib;
using KSP.Game;
using KSP.Rendering;
using Redux.ExtraModTypes;
using UnityEngine;

namespace FlareTransformRelease
{
    // Leak Lf2e9c1: GraphicsManager._proFlare keeps the destroyed sun flare, and its transformModel the sun's position in the last
    // game's universe. The graphics manager survives the way to the main menu and its Cleanup does not touch this field. The game
    // looks the flare up again when it is destroyed or null (SetLensFlareVisible), so for the game nothing changes.
    // A flare that is still alive is left alone.
    // When: once each time the game has finished going to the main menu (GameManager.LoadingFlow finished: the old scene is
    // destroyed, the menu is loaded). That flow also ends at start-up, when there is nothing to clear. Not on a revert, a load
    // or in the VAB: those use another flow, and there the next flight overwrites the reference anyway. No game method is patched.
    public class FlareTransformReleasePlugin : KerbalMod
    {
        static bool failed;

        public override void OnInitialized()
        {
            base.OnInitialized();
            try
            {
                Release.Check();
                GameManager.Instance.LoadingFlow.FlowFinished += OnMainMenu;
                Debug.Log("[FlareTransformRelease] waiting for the main menu");
            }
            catch (Exception e) { Debug.LogError("[FlareTransformRelease] not active: " + e); }
        }

        // must not throw: the game's flow still has work to do after its FlowFinished listeners
        static void OnMainMenu(object sender, EventArgs args)
        {
            try { Release.Run(); }
            catch (Exception e)
            {
                if (failed) return;
                failed = true;
                Debug.LogError("[FlareTransformRelease] " + e);
            }
        }
    }

    static class Release
    {
        static readonly FieldInfo Flare = AccessTools.Field(typeof(GraphicsManager), "_proFlare");

        internal static void Check() { if (Flare == null) throw new MissingFieldException("GraphicsManager._proFlare"); }

        internal static void Run()
        {
            var game = GameManager.Instance.Game;
            var graphics = game == null ? null : game.GraphicsManager;
            if (graphics == null) return;
            var flare = (ProFlare)Flare.GetValue(graphics);
            if (flare is null || flare != null) return;      // never looked up, or still alive (Unity's != sees a destroyed one as null)
            flare.transformModel = null;                     // in case something else still holds the destroyed flare
            Flare.SetValue(graphics, null);
            Debug.Log("[FlareTransformRelease] main menu: let go of the destroyed sun flare");
        }
    }
}
