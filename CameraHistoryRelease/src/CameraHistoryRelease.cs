using System;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using KSP.Game;
using Redux.ExtraModTypes;
using Redux.Rendering;
using UnityEngine;

namespace CameraHistoryRelease
{
    // Leak L08706d: TemporalHistoryCuts (static) remembers the camera and camera solution of the last flight frame, to see when the
    // view jumps. It is only updated while the game's current camera is drawn, so after quitting to the main menu it keeps the last
    // flight's solution, which refers to the destroyed UniverseCameraManager and through it to the old craft.
    // Found in flight 20261224-135653-vab-vab_56_map_list: 155.8 MB kept by this alone at the second main menu.
    // The game only compares these fields with the camera being drawn. Empty, they differ from the next flight's camera, so its
    // first frame counts as a camera cut, which a new camera does anyway. A camera that still exists is left alone, and so is the
    // solution while the game has a camera manager.
    // When: once each time the game has finished going to the main menu (GameManager.LoadingFlow finished: the old scene is
    // destroyed, the menu is loaded). That flow also ends at start-up, when there is nothing to clear. Not on a revert, a load
    // or in the VAB: those use another flow. No game method is patched.
    public class CameraHistoryReleasePlugin : KerbalMod
    {
        static bool failed;

        public override void OnInitialized()
        {
            base.OnInitialized();
            try
            {
                RuntimeHelpers.RunClassConstructor(typeof(Release).TypeHandle);   // a renamed game field stops the mod here
                GameManager.Instance.LoadingFlow.FlowFinished += OnMainMenu;
                Debug.Log("[CameraHistoryRelease] waiting for the main menu");
            }
            catch (Exception e) { Debug.LogError("[CameraHistoryRelease] not active: " + e); }
        }

        // must not throw: the game's flow still has work to do after its FlowFinished listeners
        static void OnMainMenu(object sender, EventArgs args)
        {
            try { Release.Run(); }
            catch (Exception e)
            {
                if (failed) return;
                failed = true;
                Debug.LogError("[CameraHistoryRelease] " + e);
            }
        }
    }

    static class Release
    {
        static readonly FieldInfo Camera = F("_camera"), Solution = F("_solution"), ResetCamera = F("_resetCamera");

        internal static void Run()
        {
            string freed = "";
            var game = GameManager.Instance.Game;
            if ((game == null || game.CameraManager == null) && Solution.GetValue(null) != null)
            {
                Solution.SetValue(null, null);
                freed += " solution";
            }
            freed += Drop(Camera, "camera") + Drop(ResetCamera, "reset-camera");
            if (freed != "") Debug.Log("[CameraHistoryRelease] main menu: let go of the last flight's:" + freed);
        }

        static string Drop(FieldInfo field, string label)
        {
            if (!Dead(field.GetValue(null))) return "";
            field.SetValue(null, null);
            return " " + label;
        }

        static FieldInfo F(string name) => AccessTools.Field(typeof(TemporalHistoryCuts), name) ?? throw new MissingFieldException("TemporalHistoryCuts." + name);

        // set, but destroyed: Unity's == null is true for a destroyed object, "is null" only for a real null
        static bool Dead(object value) => value is UnityEngine.Object o && o == null;
    }
}
