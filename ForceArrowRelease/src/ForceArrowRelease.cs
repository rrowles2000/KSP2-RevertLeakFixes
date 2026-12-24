using System;
using System.Reflection;
using HarmonyLib;
using KSP.Game;
using KSP.UI.Flight;
using Redux.ExtraModTypes;
using UnityEngine;

namespace ForceArrowRelease
{
    // Leak Leac0e7: PhysicsForceDisplaySystem._forceContainer, the parent object of the force arrows. Shutdown destroys it on the way
    // to the menu but keeps the reference. If the arrows were used, _activeVessel and _activeVesselPartOwner also keep the last
    // craft; Shutdown does not clear those either.
    // After Shutdown nothing reads the three fields: the system is out of the update loop and its message handlers are removed.
    // Initialize makes a new container, and the craft fields are set again before they are read (or tested for null).
    // When: once each time the game has finished going to the main menu (GameManager.LoadingFlow finished: the old scene is
    // destroyed, the menu is loaded). Not on a revert, a load or in the VAB: those use another flow. That flow also ends at
    // start-up, when there is nothing to clear. No game method is patched.
    public class ForceArrowReleasePlugin : KerbalMod
    {
        static bool failed;

        public override void OnInitialized()
        {
            base.OnInitialized();
            try
            {
                Release.Check();
                GameManager.Instance.LoadingFlow.FlowFinished += OnMainMenu;
                Debug.Log("[ForceArrowRelease] waiting for the main menu");
            }
            catch (Exception e) { Debug.LogError("[ForceArrowRelease] not active: " + e); }
        }

        // must not throw: the game's flow still has work to do after its FlowFinished listeners
        static void OnMainMenu(object sender, EventArgs args)
        {
            try { Release.Run(); }
            catch (Exception e)
            {
                if (failed) return;
                failed = true;
                Debug.LogError("[ForceArrowRelease] " + e);
            }
        }
    }

    static class Release
    {
        static readonly FieldInfo Container = Field("_forceContainer"), Vessel = Field("_activeVessel"),
            Owner = Field("_activeVesselPartOwner"), Running = Field("_isInitialized");

        static FieldInfo Field(string name) => AccessTools.Field(typeof(PhysicsForceDisplaySystem), name);

        internal static void Check()
        {
            if (Container == null || Vessel == null || Owner == null || Running == null)
                throw new MissingFieldException("PhysicsForceDisplaySystem: _forceContainer, _activeVessel, _activeVesselPartOwner or _isInitialized");
        }

        internal static void Run()
        {
            var game = GameManager.Instance.Game;
            var arrows = game == null ? null : game.PhysicsForceDisplaySystem;
            if (arrows == null || (bool)Running.GetValue(arrows)) return;      // still running: start-up
            bool container = Dead(Container.GetValue(arrows)), craft = Vessel.GetValue(arrows) != null || Owner.GetValue(arrows) != null;
            if (container) Container.SetValue(arrows, null);
            if (craft) { Vessel.SetValue(arrows, null); Owner.SetValue(arrows, null); }
            if (container || craft) Debug.Log("[ForceArrowRelease] main menu: let go of" + (container ? " the arrow container" : "") + (craft ? " the last craft" : ""));
        }

        // destroyed by the game, but still referenced (Unity's == is true for destroyed objects)
        static bool Dead(object o) => o is UnityEngine.Object u && u == null;
    }
}
