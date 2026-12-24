using System;
using System.Reflection;
using HarmonyLib;
using KSP.Game;
using Redux.ExtraModTypes;
using UnityEngine;

namespace CrewCamRelease
{
    // Leak L3e2bee: NonIVACrewCamManager._managerObject, the parent object of the crew portrait seats and probe cameras.
    // The manager lives as long as the game program. Its Shutdown destroys the object but keeps the reference.
    // Shutdown copes with an empty field (?.), and every load runs Initialize, which makes a new object when the old one is empty or
    // destroyed, before any part asks for a camera.
    // When: once each time the game has finished going to the main menu (GameManager.LoadingFlow finished: the old scene is
    // destroyed, the menu is loaded). Not on a revert, a load or in the VAB: those use another flow. That flow also ends at
    // start-up, when there is nothing to clear. No game method is patched.
    public class CrewCamReleasePlugin : KerbalMod
    {
        static bool failed;

        public override void OnInitialized()
        {
            base.OnInitialized();
            try
            {
                Release.Check();
                GameManager.Instance.LoadingFlow.FlowFinished += OnMainMenu;
                Debug.Log("[CrewCamRelease] waiting for the main menu");
            }
            catch (Exception e) { Debug.LogError("[CrewCamRelease] not active: " + e); }
        }

        // must not throw: the game's flow still has work to do after its FlowFinished listeners
        static void OnMainMenu(object sender, EventArgs args)
        {
            try { Release.Run(); }
            catch (Exception e)
            {
                if (failed) return;
                failed = true;
                Debug.LogError("[CrewCamRelease] " + e);
            }
        }
    }

    static class Release
    {
        static readonly FieldInfo Parent = AccessTools.Field(typeof(NonIVACrewCamManager), "_managerObject");

        internal static void Check() { if (Parent == null) throw new MissingFieldException("NonIVACrewCamManager._managerObject"); }

        internal static void Run()
        {
            var game = GameManager.Instance.Game;
            var cams = game == null ? null : game.SessionManager?.NonIVACrewCamManager;
            if (cams == null || !Dead(Parent.GetValue(cams))) return;
            Parent.SetValue(cams, null);
            Debug.Log("[CrewCamRelease] main menu: let go of the destroyed crew camera parent");
        }

        // destroyed by the game, but still referenced (Unity's == is true for destroyed objects)
        static bool Dead(object o) => o is UnityEngine.Object u && u == null;
    }
}
