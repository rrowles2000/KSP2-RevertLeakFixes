using System;
using System.Reflection;
using HarmonyLib;
using KSP.Game;
using KSP.Rendering;
using Redux.ExtraModTypes;
using UnityEngine;

namespace PostProcessRelease
{
    // Leaks L9ed8f2, L12d7ea, Lafb35e, Le19cc3: at the main menu PostProcessingSystem still has the screen effect volumes of the last
    // game's star and planet, and these keep that game's destroyed effect profiles, settings and exposure.
    // The graphics manager survives the way to the menu. The volumes are only removed on a change of sphere of influence
    // (OnSOIExited), which leaving a game is not. The body prefabs that own the profiles are let go there (GameInstance.Shutdown).
    // Side effect of the leak, from reading the code: the next load at the same planet calls OnSOIEntered, which returns at once
    // because the name is unchanged, so the volume with the destroyed profile stays and is skipped when drawing (VolumeMirror.Sync).
    // Here the game's own OnSOIExited is called for both: it destroys the volumes and empties the names, as they are at start-up.
    // The next load then builds them again (LoadStartingCelestialBodyFlowAction > InitStartingBodyLighting > OnSOIEntered).
    // LightingSystem's planet name is left alone: that call does not look at it, and lighting code uses it as a dictionary key.
    // When: once each time the game has finished going to the main menu (GameManager.LoadingFlow finished: the old scene is
    // destroyed, the menu is loaded). That flow also ends at start-up, when there is nothing to remove. Not on a revert, a load
    // or in the VAB: those use another flow, and a revert keeps the prefabs, so the volumes stay good. No game method is patched.
    public class PostProcessReleasePlugin : KerbalMod
    {
        static bool failed;

        public override void OnInitialized()
        {
            base.OnInitialized();
            try
            {
                Release.Check();
                GameManager.Instance.LoadingFlow.FlowFinished += OnMainMenu;
                Debug.Log("[PostProcessRelease] waiting for the main menu");
            }
            catch (Exception e) { Debug.LogError("[PostProcessRelease] not active: " + e); }
        }

        // must not throw: the game's flow still has work to do after its FlowFinished listeners
        static void OnMainMenu(object sender, EventArgs args)
        {
            try { Release.Run(); }
            catch (Exception e)
            {
                if (failed) return;
                failed = true;
                Debug.LogError("[PostProcessRelease] " + e);
            }
        }
    }

    static class Release
    {
        static readonly FieldInfo Star = AccessTools.Field(typeof(PostProcessingSystem), "_currentStarVolumeOverride");
        static readonly FieldInfo Body = AccessTools.Field(typeof(PostProcessingSystem), "_currentBodyVolumeOverride");

        internal static void Check()
        {
            if (Star == null || Body == null) throw new MissingFieldException("PostProcessingSystem._currentStarVolumeOverride / _currentBodyVolumeOverride");
        }

        internal static void Run()
        {
            var game = GameManager.Instance.Game;
            var graphics = game == null ? null : game.GraphicsManager;
            var effects = graphics == null ? null : graphics.PostProcessingSystem;
            if (effects == null) return;
            int volumes = 0, dead = 0;
            Count(Star, effects, ref volumes, ref dead);
            Count(Body, effects, ref volumes, ref dead);
            if (volumes == 0) return;
            effects.OnSOIExited(true);
            effects.OnSOIExited(false);
            Debug.Log("[PostProcessRelease] main menu: removed " + volumes + " star/planet effect volumes, " + dead + " with a destroyed profile");
        }

        static void Count(FieldInfo field, PostProcessingSystem effects, ref int volumes, ref int dead)
        {
            var o = (PostProcessVolumeOverride)field.GetValue(effects);
            if (o is null) return;
            volumes++;
            if (o == null || o.postProcessVolume == null || o.postProcessVolume.sharedProfile == null) dead++;
        }
    }
}
