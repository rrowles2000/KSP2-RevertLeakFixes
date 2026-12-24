using System;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using KSP.Game;
using KSP.Rendering;
using Redux.ExtraModTypes;
using UnityEngine;

namespace MenuCameraRelease
{
    // Leak L094cb1: GraphicsManager._mainMenuCamera is looked up once, when the game starts. The first load destroys that camera
    // (UnloadMainMenuFlowAction) and the field keeps it until the game is closed; later main menus have a camera of their own.
    // Every reader tests it with Unity's == null first, which treats null and a destroyed camera the same; leaving the menu then
    // looks for the present one. The field is not pointed at the new camera: that would change how loading and anti-aliasing treat
    // it, and leave it destroyed again after the next load. A camera that still exists is left alone.
    // When: once each time the game has finished going to the main menu (GameManager.LoadingFlow finished: the old scene is
    // destroyed, the menu is loaded). That flow also ends at start-up, when there is nothing to clear. Not on a revert, a load
    // or in the VAB: those use another flow. No game method is patched.
    public class MenuCameraReleasePlugin : KerbalMod
    {
        static bool failed;

        public override void OnInitialized()
        {
            base.OnInitialized();
            try
            {
                RuntimeHelpers.RunClassConstructor(typeof(Release).TypeHandle);   // a renamed game field stops the mod here
                GameManager.Instance.LoadingFlow.FlowFinished += OnMainMenu;
                Debug.Log("[MenuCameraRelease] waiting for the main menu");
            }
            catch (Exception e) { Debug.LogError("[MenuCameraRelease] not active: " + e); }
        }

        // must not throw: the game's flow still has work to do after its FlowFinished listeners
        static void OnMainMenu(object sender, EventArgs args)
        {
            try { Release.Run(); }
            catch (Exception e)
            {
                if (failed) return;
                failed = true;
                Debug.LogError("[MenuCameraRelease] " + e);
            }
        }
    }

    static class Release
    {
        static readonly FieldInfo MenuCamera = F(typeof(GraphicsManager), "_mainMenuCamera");

        internal static void Run()
        {
            var game = GameManager.Instance.Game;
            var graphics = game == null ? null : game.GraphicsManager;
            if (graphics == null) return;
            string freed = Drop(MenuCamera, graphics, "camera");
            if (freed != "") Debug.Log("[MenuCameraRelease] main menu: let go of the first main menu's camera");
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
