using System;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using KSP.Game;
using KSP.Rendering;
using KSP.Rendering.Planets;
using Redux.ExtraModTypes;
using UnityEngine;

namespace RenderMaterialRelease
{
    // Leaks L366646 Lf6fa69 La9c7b3: when a game ends, the Cleanup of AtmosphereScatterManager, CelestialBodyLensFlareSystem and
    // CubemapReflectionSystem destroys a material each but leaves a reference to it. The atmosphere's is in its render hook, which
    // stays registered on the main menu and tests the material with Unity's == null, as the lens flares do: null and destroyed are
    // the same there. The VAB sky is only used in the VAB. The next load makes new materials. Living ones are left alone.
    // When: once each time the game has finished going to the main menu (GameManager.LoadingFlow finished: the old scene is
    // destroyed, the menu is loaded). That flow also ends at start-up, when there is nothing to clear. Not on a revert, a load
    // or in the VAB: those use another flow. No game method is patched.
    public class RenderMaterialReleasePlugin : KerbalMod
    {
        static bool failed;

        public override void OnInitialized()
        {
            base.OnInitialized();
            try
            {
                RuntimeHelpers.RunClassConstructor(typeof(Release).TypeHandle);   // a renamed game field stops the mod here
                GameManager.Instance.LoadingFlow.FlowFinished += OnMainMenu;
                Debug.Log("[RenderMaterialRelease] waiting for the main menu");
            }
            catch (Exception e) { Debug.LogError("[RenderMaterialRelease] not active: " + e); }
        }

        // must not throw: the game's flow still has work to do after its FlowFinished listeners
        static void OnMainMenu(object sender, EventArgs args)
        {
            try { Release.Run(); }
            catch (Exception e)
            {
                if (failed) return;
                failed = true;
                Debug.LogError("[RenderMaterialRelease] " + e);
            }
        }
    }

    static class Release
    {
        static readonly FieldInfo Hook = F(typeof(AtmosphereScatterManager), "_postHook");
        static readonly FieldInfo Visibility = F(typeof(CelestialBodyLensFlareSystem), "_visibilityMaterial");
        static readonly FieldInfo VabSky = F(typeof(CubemapReflectionSystem), "_oabSkybox");

        internal static void Run()
        {
            var game = GameManager.Instance.Game;
            var graphics = game == null ? null : game.GraphicsManager;
            if (graphics == null) return;
            var lighting = graphics.LightingSystem;
            if (lighting == null) return;
            string freed = "";
            var atmosphere = lighting.AtmosphereScatterManager;
            var hook = atmosphere == null ? null : (PostAtmosphereRenderHook)Hook.GetValue(atmosphere);
            if (hook != null && Dead(hook.Material)) { hook.Material = null; freed += " atmosphere"; }
            freed += Drop(Visibility, lighting.LensFlareSystem, "sun-visibility") + Drop(VabSky, lighting.CubemapReflectionSystem, "VAB-sky");
            if (freed != "") Debug.Log("[RenderMaterialRelease] main menu: let go of destroyed materials:" + freed);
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
