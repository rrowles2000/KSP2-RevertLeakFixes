using System;
using System.Collections;
using System.Reflection;
using HarmonyLib;
using KSP.Game;
using Redux.ExtraModTypes;
using Redux.ResourceFlow;
using Unity.Entities;
using UnityEngine;

namespace ResourceFlowRelease
{
    // Leak: ResourceFlowSystem._active (no leak ID; a cut slot of the main-menu test of 15 Dec 2026).
    // _active is a work list of the vessels' resource networks. OnUpdate empties it before filling it, not after, and returns
    // before that when no networks are registered or time stands still. ResourceNetwork.Dispose takes a network out of _networks
    // only, so after the last flight _active still lists the networks, and through them the vessels and their parts.
    // When: once each time the game has finished going to the main menu (GameManager.LoadingFlow finished: the old scene is
    // destroyed, the menu is loaded). That flow also ends at start-up, when there is nothing to clear. Not on a revert, a load
    // or in the VAB: those use another flow, and there the next flight overwrites the reference anyway. No game method is patched.
    public class ResourceFlowReleasePlugin : KerbalMod
    {
        static bool failed;

        public override void OnInitialized()
        {
            base.OnInitialized();
            try
            {
                Release.Check();
                GameManager.Instance.LoadingFlow.FlowFinished += OnMainMenu;
                Debug.Log("[ResourceFlowRelease] waiting for the main menu");
            }
            catch (Exception e) { Debug.LogError("[ResourceFlowRelease] not active: " + e); }
        }

        // must not throw: the game's flow still has work to do after its FlowFinished listeners
        static void OnMainMenu(object sender, EventArgs args)
        {
            try { Release.Run(); }
            catch (Exception e)
            {
                if (failed) return;
                failed = true;
                Debug.LogError("[ResourceFlowRelease] " + e);
            }
        }
    }

    static class Release
    {
        static readonly FieldInfo Active = AccessTools.Field(typeof(ResourceFlowSystem), "_active");

        internal static void Check() { if (Active == null) throw new MissingFieldException("ResourceFlowSystem._active"); }

        internal static void Run()
        {
            var world = World.DefaultGameObjectInjectionWorld;
            var system = world != null && world.IsCreated ? world.GetExistingSystemManaged<ResourceFlowSystem>() : null;
            if (system == null) return;
            var active = (IList)Active.GetValue(system);
            int n = active.Count;
            if (n == 0) return;
            active.Clear();      // OnUpdate fills it again from _networks
            Debug.Log("[ResourceFlowRelease] main menu: let go of " + n + " resource networks");
        }
    }
}
