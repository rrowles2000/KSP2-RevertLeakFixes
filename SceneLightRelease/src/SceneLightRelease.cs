using System;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using KSP.Game;
using KSP.Rendering;
using Redux.ExtraModTypes;
using UnityEngine;

namespace SceneLightRelease
{
    // Leaks L6a5e74 La53665 Ldb7a2e: GraphicsManager.Cleanup destroys the star's lights (RemoveFlightLightData), but LightingSystem
    // still refers to them as the current star's lights and ProFlareBatch as the light that tints its flares. The next load sets
    // all three when its star is loaded. Every reader tests the light with Unity's == or bool first, which treat null and a
    // destroyed light the same. A light that still exists is left alone.
    // When: once each time the game has finished going to the main menu (GameManager.LoadingFlow finished: the old scene is
    // destroyed, the menu is loaded). That flow also ends at start-up, when there is nothing to clear. Not on a revert, a load
    // or in the VAB: those use another flow. No game method is patched.
    public class SceneLightReleasePlugin : KerbalMod
    {
        static bool failed;

        public override void OnInitialized()
        {
            base.OnInitialized();
            try
            {
                RuntimeHelpers.RunClassConstructor(typeof(Release).TypeHandle);   // a renamed game field stops the mod here
                GameManager.Instance.LoadingFlow.FlowFinished += OnMainMenu;
                Debug.Log("[SceneLightRelease] waiting for the main menu");
            }
            catch (Exception e) { Debug.LogError("[SceneLightRelease] not active: " + e); }
        }

        // must not throw: the game's flow still has work to do after its FlowFinished listeners
        static void OnMainMenu(object sender, EventArgs args)
        {
            try { Release.Run(); }
            catch (Exception e)
            {
                if (failed) return;
                failed = true;
                Debug.LogError("[SceneLightRelease] " + e);
            }
        }
    }

    static class Release
    {
        static readonly FieldInfo Local = F(typeof(LightingSystem), "_currentStarLocalLight");
        static readonly FieldInfo Scaled = F(typeof(LightingSystem), "_currentStarScaledLight");
        static readonly FieldInfo Batch = F(typeof(CelestialBodyLensFlareSystem), "proFlareBatch");
        static readonly FieldInfo FlareLight = F(typeof(ProFlareBatch), "_localSpaceLight");

        internal static void Run()
        {
            var game = GameManager.Instance.Game;
            var graphics = game == null ? null : game.GraphicsManager;
            if (graphics == null) return;
            var lighting = graphics.LightingSystem;
            if (lighting == null) return;
            var flares = lighting.LensFlareSystem;
            string freed = Drop(Local, lighting, "local") + Drop(Scaled, lighting, "scaled")
                + Drop(FlareLight, flares == null ? null : Batch.GetValue(flares), "lens-flares");
            if (freed != "") Debug.Log("[SceneLightRelease] main menu: let go of destroyed sun lights:" + freed);
        }

        static string Drop(FieldInfo field, object owner, string label)
        {
            if (owner == null || !Dead(field.GetValue(owner))) return "";
            field.SetValue(owner, null);
            return " " + label;
        }

        static FieldInfo F(Type type, string name) => AccessTools.Field(type, name) ?? throw new MissingFieldException(type.Name + "." + name);

        // set, but destroyed: Unity's == null is true for a destroyed object, "is null" only for a real null
        static bool Dead(object value) => value is UnityEngine.Object o && o == null;
    }
}
