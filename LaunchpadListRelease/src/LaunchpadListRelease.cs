using System;
using System.Reflection;
using HarmonyLib;
using KSP.Game;
using KSP.Utilities;
using Redux.ExtraModTypes;
using UnityEngine;

namespace LaunchpadListRelease
{
    // Leak Lb5ac1b: LaunchpadDialog._fileEntryPrefabPool._poolParent. The launchpad window lives as long as the game program, but its
    // pool makes its parent object at the top level of the scene, where the clean-up on the way to the menu destroys it.
    // The pool only uses the field to park entries handed back to it, which this window never does (it destroys its entries and
    // the pool makes new ones), and in Dispose, which tests it. No parent just means the top level of the scene.
    // Small: one destroyed Transform, the same one for the rest of the session.
    // When: once each time the game has finished going to the main menu (GameManager.LoadingFlow finished: the old scene is
    // destroyed, the menu is loaded). Not on a revert, a load or in the VAB: those use another flow. That flow also ends at
    // start-up, when there is nothing to clear. No game method is patched.
    public class LaunchpadListReleasePlugin : KerbalMod
    {
        static bool failed;

        public override void OnInitialized()
        {
            base.OnInitialized();
            try
            {
                Release.Check();
                GameManager.Instance.LoadingFlow.FlowFinished += OnMainMenu;
                Debug.Log("[LaunchpadListRelease] waiting for the main menu");
            }
            catch (Exception e) { Debug.LogError("[LaunchpadListRelease] not active: " + e); }
        }

        // must not throw: the game's flow still has work to do after its FlowFinished listeners
        static void OnMainMenu(object sender, EventArgs args)
        {
            try { Release.Run(); }
            catch (Exception e)
            {
                if (failed) return;
                failed = true;
                Debug.LogError("[LaunchpadListRelease] " + e);
            }
        }
    }

    static class Release
    {
        static readonly FieldInfo Pool = AccessTools.Field(typeof(LaunchpadDialog), "_fileEntryPrefabPool");
        static readonly FieldInfo Parent = AccessTools.Field(typeof(GameObjectPool<LaunchpadDialogFileEntry>), "_poolParent");

        internal static void Check()
        {
            if (Pool == null) throw new MissingFieldException("LaunchpadDialog._fileEntryPrefabPool");
            if (Parent == null) throw new MissingFieldException("GameObjectPool._poolParent");
        }

        internal static void Run()
        {
            var game = GameManager.Instance.Game;
            var dialog = game == null ? null : game.LaunchpadDialog;
            var pool = dialog == null ? null : Pool.GetValue(dialog);
            if (pool == null || !Dead(Parent.GetValue(pool))) return;
            Parent.SetValue(pool, null);
            Debug.Log("[LaunchpadListRelease] main menu: let go of the destroyed list parent");
        }

        // destroyed by the game, but still referenced (Unity's == is true for destroyed objects)
        static bool Dead(object o) => o is UnityEngine.Object u && u == null;
    }
}
