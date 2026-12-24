using System;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using KSP.Game;
using KSP.Rendering.Planets;
using Redux.ExtraModTypes;
using UnityEngine;

namespace TerrainReferenceRelease
{
    // Leak L2303fa: AtmosphereScatterManager._currentPqs keeps the destroyed planet surface (PQS) of the last flight, and through it
    // its renderer. The manager's Cleanup empties its other data but not this field; the next flight sets it (OnCameraPQSChanged).
    // Every reader tests it with Unity's == null first, which treats null and a destroyed surface the same.
    // A surface that still exists is left alone. TerrainDataRelease empties the surface; this lets go of the surface itself.
    // When: once each time the game has finished going to the main menu (GameManager.LoadingFlow finished: the old scene is
    // destroyed, the menu is loaded). That flow also ends at start-up, when there is nothing to clear. Not on a revert, a load
    // or in the VAB: those use another flow. No game method is patched.
    public class TerrainReferenceReleasePlugin : KerbalMod
    {
        static bool failed;

        public override void OnInitialized()
        {
            base.OnInitialized();
            try
            {
                RuntimeHelpers.RunClassConstructor(typeof(Release).TypeHandle);   // a renamed game field stops the mod here
                GameManager.Instance.LoadingFlow.FlowFinished += OnMainMenu;
                Debug.Log("[TerrainReferenceRelease] waiting for the main menu");
            }
            catch (Exception e) { Debug.LogError("[TerrainReferenceRelease] not active: " + e); }
        }

        // must not throw: the game's flow still has work to do after its FlowFinished listeners
        static void OnMainMenu(object sender, EventArgs args)
        {
            try { Release.Run(); }
            catch (Exception e)
            {
                if (failed) return;
                failed = true;
                Debug.LogError("[TerrainReferenceRelease] " + e);
            }
        }
    }

    static class Release
    {
        static readonly FieldInfo Surface = F(typeof(AtmosphereScatterManager), "_currentPqs");

        internal static void Run()
        {
            var game = GameManager.Instance.Game;
            var graphics = game == null ? null : game.GraphicsManager;
            if (graphics == null) return;
            var lighting = graphics.LightingSystem;
            string freed = lighting == null ? "" : Drop(Surface, lighting.AtmosphereScatterManager, "atmosphere");
            if (freed != "") Debug.Log("[TerrainReferenceRelease] main menu: let go of the last planet surface in:" + freed);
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
