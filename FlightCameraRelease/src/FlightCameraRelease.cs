using System;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using KSP.Game;
using KSP.Rendering;
using KSP.Rendering.Planets;
using Redux.ExtraModTypes;
using Redux.Rendering;
using UnityEngine;

namespace FlightCameraRelease
{
    // Leaks L3ce184 Lb24461 L3a267c L8b0516 Lb44ffc: the water manager, the reflection system, the lens flare batch and the
    // screen-space reflections pass keep destroyed cameras of the last flight. All four outlive the game played and only replace
    // the camera when the next one is there. Every reader tests for a destroyed camera with Unity's == or bool, which treat null
    // the same, or only compares it with the camera being drawn. A camera that still exists is left alone.
    // The reflections pass also drops its history, as on a camera cut. Its textures are kept.
    // When: once each time the game has finished going to the main menu (GameManager.LoadingFlow finished: the old scene is
    // destroyed, the menu is loaded). That flow also ends at start-up, when there is nothing to clear. Not on a revert, a load
    // or in the VAB: those use another flow. No game method is patched.
    public class FlightCameraReleasePlugin : KerbalMod
    {
        static bool failed;

        public override void OnInitialized()
        {
            base.OnInitialized();
            try
            {
                RuntimeHelpers.RunClassConstructor(typeof(Release).TypeHandle);   // a renamed game field stops the mod here
                GameManager.Instance.LoadingFlow.FlowFinished += OnMainMenu;
                Debug.Log("[FlightCameraRelease] waiting for the main menu");
            }
            catch (Exception e) { Debug.LogError("[FlightCameraRelease] not active: " + e); }
        }

        // must not throw: the game's flow still has work to do after its FlowFinished listeners
        static void OnMainMenu(object sender, EventArgs args)
        {
            try { Release.Run(); }
            catch (Exception e)
            {
                if (failed) return;
                failed = true;
                Debug.LogError("[FlightCameraRelease] " + e);
            }
        }
    }

    static class Release
    {
        static readonly FieldInfo Water = F(typeof(GraphicsManager), "WaterManager");
        static readonly FieldInfo WaterCamera = F(typeof(WaterManager), "_mainCamera");
        static readonly FieldInfo CubemapCamera = F(typeof(CubemapReflectionSystem), "_observerCubemapCamera");
        static readonly FieldInfo Batch = F(typeof(CelestialBodyLensFlareSystem), "proFlareBatch");
        static readonly FieldInfo Pass = F(typeof(ScreenSpaceReflectionsPass), "_instance");
        static readonly FieldInfo HistoryCamera = F(typeof(ScreenSpaceReflectionsPass), "_historyCamera");
        static readonly FieldInfo FlareCamera = F(typeof(ProFlareBatch), "GameCamera");
        static readonly FieldInfo FlareCameraTransform = F(typeof(ProFlareBatch), "GameCameraTransform");

        internal static void Run()
        {
            var game = GameManager.Instance.Game;
            var graphics = game == null ? null : game.GraphicsManager;
            if (graphics == null) return;
            string freed = Drop(WaterCamera, Water.GetValue(graphics), "water");
            var lighting = graphics.LightingSystem;
            if (lighting != null)
            {
                freed += Drop(CubemapCamera, lighting.CubemapReflectionSystem, "reflection-cubemap");
                var flares = lighting.LensFlareSystem;
                var batch = flares == null ? null : Batch.GetValue(flares);
                freed += Drop(FlareCamera, batch, "lens-flares") + Drop(FlareCameraTransform, batch, "lens-flares-transform");
            }
            string history = Drop(HistoryCamera, Pass.GetValue(null), "screen-reflections");
            if (history != "") ScreenSpaceReflectionsPass.ResetHistory();
            freed += history;
            if (freed != "") Debug.Log("[FlightCameraRelease] main menu: let go of destroyed cameras in:" + freed);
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
