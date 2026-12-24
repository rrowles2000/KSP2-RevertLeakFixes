using System;
using System.Collections.Generic;
using I2.Loc;
using KSP.Game;
using Redux.ExtraModTypes;
using UnityEngine;

namespace LocalizeTargetRelease
{
    // Leak Lb6f884: LocalizeTarget_TextMeshPro_UGUI.mTarget. Each Localize component makes a small helper object (a ScriptableObject)
    // that points at its text. When the text and the component are destroyed nothing destroys the helper (Localize.OnDestroy only
    // leaves a list), so it keeps the destroyed text, with its character arrays, until Unity next clears unused assets.
    // Only helpers that no existing Localize component uses are touched: GetFinalTerms reads mTarget.font unchecked, so a helper
    // still in use must keep its text. That means some destroyed texts may be left on purpose.
    // When: once each time the game has finished going to the main menu (GameManager.LoadingFlow finished: the old scene is
    // destroyed, the menu is loaded). Not on a revert, a load or in the VAB: those use another flow. That flow also ends at
    // start-up, when there is normally nothing to clear. No game method is patched.
    public class LocalizeTargetReleasePlugin : KerbalMod
    {
        static bool failed;

        public override void OnInitialized()
        {
            base.OnInitialized();
            try
            {
                Release.Check();
                GameManager.Instance.LoadingFlow.FlowFinished += OnMainMenu;
                Debug.Log("[LocalizeTargetRelease] waiting for the main menu");
            }
            catch (Exception e) { Debug.LogError("[LocalizeTargetRelease] not active: " + e); }
        }

        // must not throw: the game's flow still has work to do after its FlowFinished listeners
        static void OnMainMenu(object sender, EventArgs args)
        {
            try { Release.Run(); }
            catch (Exception e)
            {
                if (failed) return;
                failed = true;
                Debug.LogError("[LocalizeTargetRelease] " + e);
            }
        }
    }

    static class Release
    {
        // public fields, so a missing one stops the mod from loading; nothing to look up
        internal static void Check() { }

        internal static void Run()
        {
            HashSet<ILocalizeTarget> used = null;
            int n = 0;
            foreach (var t in Resources.FindObjectsOfTypeAll<LocalizeTarget_TextMeshPro_UGUI>())
            {
                if (t.mTarget is null || t.mTarget != null) continue;      // empty, or the text still exists
                if (used == null)
                {
                    used = new HashSet<ILocalizeTarget>();
                    foreach (var l in Resources.FindObjectsOfTypeAll<Localize>()) if (!(l.mLocalizeTarget is null)) used.Add(l.mLocalizeTarget);
                }
                if (used.Contains(t)) continue;
                t.mTarget = null;
                n++;
            }
            if (n > 0) Debug.Log("[LocalizeTargetRelease] main menu: let go of " + n + " destroyed text(s)");
        }
    }
}
