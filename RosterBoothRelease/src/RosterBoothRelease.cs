using System;
using System.Reflection;
using HarmonyLib;
using KSP.Game;
using Redux.ExtraModTypes;
using UnityEngine;

namespace RosterBoothRelease
{
    // Leak L46bf76: KerbalRosterManager._portraitRenderer, the photo booth that takes the kerbals' portraits.
    // The roster manager lives as long as the game program. Its Shutdown destroys the booth (Dispose) but keeps the reference, and
    // the booth still refers to the kerbals it was working on, its models and its render texture.
    // Both readers (Shutdown, GenerateKerbalPortrait) test it with Unity's == null, so empty and destroyed act the same; the next
    // load makes a new booth (OnKerbalPhotoBoothLoaded).
    // When: once each time the game has finished going to the main menu (GameManager.LoadingFlow finished: the old scene is
    // destroyed, the menu is loaded). Not on a revert, a load or in the VAB: those use another flow. That flow also ends at
    // start-up, when there is nothing to clear. No game method is patched.
    public class RosterBoothReleasePlugin : KerbalMod
    {
        static bool failed;

        public override void OnInitialized()
        {
            base.OnInitialized();
            try
            {
                Release.Check();
                GameManager.Instance.LoadingFlow.FlowFinished += OnMainMenu;
                Debug.Log("[RosterBoothRelease] waiting for the main menu");
            }
            catch (Exception e) { Debug.LogError("[RosterBoothRelease] not active: " + e); }
        }

        // must not throw: the game's flow still has work to do after its FlowFinished listeners
        static void OnMainMenu(object sender, EventArgs args)
        {
            try { Release.Run(); }
            catch (Exception e)
            {
                if (failed) return;
                failed = true;
                Debug.LogError("[RosterBoothRelease] " + e);
            }
        }
    }

    static class Release
    {
        static readonly FieldInfo Booth = AccessTools.Field(typeof(KerbalRosterManager), "_portraitRenderer");

        internal static void Check() { if (Booth == null) throw new MissingFieldException("KerbalRosterManager._portraitRenderer"); }

        internal static void Run()
        {
            var game = GameManager.Instance.Game;
            var roster = game == null ? null : game.SessionManager?.KerbalRosterManager;
            if (roster == null || !Dead(Booth.GetValue(roster))) return;
            Booth.SetValue(roster, null);
            Debug.Log("[RosterBoothRelease] main menu: let go of the destroyed photo booth");
        }

        // destroyed by the game, but still referenced (Unity's == is true for destroyed objects)
        static bool Dead(object o) => o is UnityEngine.Object u && u == null;
    }
}
