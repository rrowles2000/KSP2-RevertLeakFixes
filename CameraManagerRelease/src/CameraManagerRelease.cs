using System;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using KSP.Game;
using KSP.Rendering;
using Redux.ExtraModTypes;
using UnityEngine;

namespace CameraManagerRelease
{
    // Leaks Lb744fa L11ea70 Lae9db0: GraphicsManager, PostProcessingSystem and CubemapReflectionSystem keep the last game's
    // destroyed UniverseCameraManager. ViewController clears only GameInstance's own reference; these three are overwritten by
    // GraphicsManager.Init on the next load. CameraVesselRelease empties the destroyed manager, this lets go of the manager itself.
    // Some code asks the field for a camera unchecked (GraphicsManager.GetCurrentScaledUnityCamera, PostProcessingSystem
    // .EnableClouds). A destroyed manager has emptied its camera list and answers null, so that code fails in the same way with
    // or without this mod; none of it runs by itself on the main menu.
    // When: once each time the game has finished going to the main menu (GameManager.LoadingFlow finished: the old scene is
    // destroyed, the menu is loaded). That flow also ends at start-up, when there is nothing to clear. Not on a revert, a load
    // or in the VAB: those use another flow. No game method is patched.
    public class CameraManagerReleasePlugin : KerbalMod
    {
        static bool failed;

        public override void OnInitialized()
        {
            base.OnInitialized();
            try
            {
                RuntimeHelpers.RunClassConstructor(typeof(Release).TypeHandle);   // a renamed game field stops the mod here
                GameManager.Instance.LoadingFlow.FlowFinished += OnMainMenu;
                Debug.Log("[CameraManagerRelease] waiting for the main menu");
            }
            catch (Exception e) { Debug.LogError("[CameraManagerRelease] not active: " + e); }
        }

        // must not throw: the game's flow still has work to do after its FlowFinished listeners
        static void OnMainMenu(object sender, EventArgs args)
        {
            try { Release.Run(); }
            catch (Exception e)
            {
                if (failed) return;
                failed = true;
                Debug.LogError("[CameraManagerRelease] " + e);
            }
        }
    }

    static class Release
    {
        static readonly FieldInfo Graphics = F(typeof(GraphicsManager), "CameraManager");
        static readonly FieldInfo Post = F(typeof(PostProcessingSystem), "CameraManager");
        static readonly FieldInfo Reflection = F(typeof(CubemapReflectionSystem), "CameraManager");

        internal static void Run()
        {
            var game = GameManager.Instance.Game;
            var graphics = game == null ? null : game.GraphicsManager;
            if (graphics == null) return;
            var lighting = graphics.LightingSystem;
            string freed = Drop(Graphics, graphics, "graphics") + Drop(Post, graphics.PostProcessingSystem, "post-processing");
            if (lighting != null) freed += Drop(Reflection, lighting.CubemapReflectionSystem, "reflections");
            if (freed != "") Debug.Log("[CameraManagerRelease] main menu: let go of the last camera manager in:" + freed);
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
