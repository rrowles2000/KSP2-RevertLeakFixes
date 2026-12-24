using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using KSP.Game;
using Redux.ExtraModTypes;
using UnityEngine;

namespace ClosedWindowRelease
{
    // Leaks L82200b _flightHud, L572db4 _kscMenu, L905b1a _escapeMenu, L19b640 _globalHeader, L9e5d5c _rdCenter,
    // L220ea0 _mouseOverRayCastCamera, L183fff Curtain, L816eb9 LoadingBar, L90395e _curtainCanvas (all UIManager),
    // L9fb0bf MapProvider._core and L0e3088 GameInstance.ResearchInventoryManager.
    // UIManager, MapProvider and GameInstance live as long as the game program. On the way to the menu the windows are destroyed
    // (UIManager.ClearAllModules, and the scene clean-up for the rest), but these fields keep pointing at them, and so keep what
    // the windows still refer to. The three curtain fields point at the old loading screen, destroyed when the game starts
    // (EnsureUitkLoadingCurtainExists); nothing reads them after that.
    // Safe to empty: at the menu after start-up the window, map and research fields are empty too, and every load from the menu
    // fills them again (UIManager.InitializeSystems tests == null, MapProvider.InitializeSystems and the research window's Awake
    // always set). The camera is tested before use and set again at each camera change.
    // One reader outlives a game: PhysicsForceDisplaySystem reads UI.FlightHud.IsVisible every frame while force arrows are
    // switched on. If they were left on, _flightHud is kept.
    // When: once each time the game has finished going to the main menu (GameManager.LoadingFlow finished: the old scene is
    // destroyed, the menu is loaded). Not on a revert, a load or in the VAB: those use another flow. That flow also ends at
    // start-up: then only the three curtain fields are cleared. No game method is patched.
    public class ClosedWindowReleasePlugin : KerbalMod
    {
        static bool failed;

        public override void OnInitialized()
        {
            base.OnInitialized();
            try
            {
                Release.Check();
                GameManager.Instance.LoadingFlow.FlowFinished += OnMainMenu;
                Debug.Log("[ClosedWindowRelease] waiting for the main menu");
            }
            catch (Exception e) { Debug.LogError("[ClosedWindowRelease] not active: " + e); }
        }

        // must not throw: the game's flow still has work to do after its FlowFinished listeners
        static void OnMainMenu(object sender, EventArgs args)
        {
            try { Release.Run(); }
            catch (Exception e)
            {
                if (failed) return;
                failed = true;
                Debug.LogError("[ClosedWindowRelease] " + e);
            }
        }
    }

    static class Release
    {
        static readonly string[] Names = { "_kscMenu", "_escapeMenu", "_globalHeader", "_rdCenter", "_mouseOverRayCastCamera", "Curtain", "LoadingBar", "_curtainCanvas" };
        static readonly List<FieldInfo> Fields = new List<FieldInfo>();
        static readonly FieldInfo FlightHud = AccessTools.Field(typeof(UIManager), "_flightHud");
        static readonly FieldInfo MapCore = AccessTools.Field(typeof(MapProvider), "_core");

        internal static void Check()
        {
            foreach (var n in Names) Fields.Add(AccessTools.Field(typeof(UIManager), n) ?? throw new MissingFieldException("UIManager." + n));
            if (FlightHud == null) throw new MissingFieldException("UIManager._flightHud");
            if (MapCore == null) throw new MissingFieldException("MapProvider._core");
        }

        internal static void Run()
        {
            var game = GameManager.Instance.Game;
            if (game == null) return;
            var gone = new List<string>();
            var ui = game.UI;
            if (ui != null)
            {
                foreach (var f in Fields) Clear(f, ui, gone);
                var arrows = game.PhysicsForceDisplaySystem;
                if (arrows == null || !arrows.IsDisplayed) Clear(FlightHud, ui, gone);
            }
            if (game.Map != null) Clear(MapCore, game.Map, gone);
            if (Dead(game.ResearchInventoryManager)) { game.ResearchInventoryManager = null; gone.Add("ResearchInventoryManager"); }
            if (gone.Count > 0) Debug.Log("[ClosedWindowRelease] main menu: let go of " + gone.Count + " closed windows: " + string.Join(" ", gone));
        }

        static void Clear(FieldInfo f, object owner, List<string> gone)
        {
            if (!Dead(f.GetValue(owner))) return;
            f.SetValue(owner, null);
            gone.Add(f.Name);
        }

        // destroyed by the game, but still referenced (Unity's == is true for destroyed objects)
        static bool Dead(object o) => o is UnityEngine.Object u && u == null;
    }
}
