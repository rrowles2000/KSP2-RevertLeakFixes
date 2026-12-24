using System;
using System.Reflection;
using HarmonyLib;
using KSP.Game;
using KSP.Sim.impl;
using Redux.ExtraModTypes;
using UnityEngine;

namespace KscReferenceRelease
{
    // Leak: KerbalRosterManager._ksc (no leak ID; a cut slot of the main-menu test of 15 Dec 2026).
    // The roster manager lives as long as the game program and keeps the space center object of the last universe; its Shutdown
    // does not clear it. The next load sets it again (OnCelestialBodiesLoaded). Not cleared in Shutdown, because that also runs on a
    // revert, where the roster is loaded before the new space center exists and may still ask for the old one's ID (KSCGuid).
    // After the main menu that ID reads as empty until the planets are loaded, as on the first load after starting the game.
    // When: once each time the game has finished going to the main menu (GameManager.LoadingFlow finished: the old scene is
    // destroyed, the menu is loaded). That flow also ends at start-up, when there is nothing to clear. Not on a revert, a load
    // or in the VAB: those use another flow, and there the next flight overwrites the reference anyway. No game method is patched.
    public class KscReferenceReleasePlugin : KerbalMod
    {
        static bool failed;

        public override void OnInitialized()
        {
            base.OnInitialized();
            try
            {
                Release.Check();
                GameManager.Instance.LoadingFlow.FlowFinished += OnMainMenu;
                Debug.Log("[KscReferenceRelease] waiting for the main menu");
            }
            catch (Exception e) { Debug.LogError("[KscReferenceRelease] not active: " + e); }
        }

        // must not throw: the game's flow still has work to do after its FlowFinished listeners
        static void OnMainMenu(object sender, EventArgs args)
        {
            try { Release.Run(); }
            catch (Exception e)
            {
                if (failed) return;
                failed = true;
                Debug.LogError("[KscReferenceRelease] " + e);
            }
        }
    }

    static class Release
    {
        static readonly FieldInfo Ksc = AccessTools.Field(typeof(KerbalRosterManager), "_ksc");

        internal static void Check() { if (Ksc == null) throw new MissingFieldException("KerbalRosterManager._ksc"); }

        internal static void Run()
        {
            var game = GameManager.Instance.Game;
            var roster = game == null ? null : game.SessionManager?.KerbalRosterManager;
            if (roster == null || Ksc.GetValue(roster) == null) return;
            Ksc.SetValue(roster, null);
            Debug.Log("[KscReferenceRelease] main menu: let go of the space center");
        }
    }
}
