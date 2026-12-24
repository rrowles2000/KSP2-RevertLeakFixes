using System;
using System.Collections;
using System.Reflection;
using HarmonyLib;
using KSP.Game;
using Redux.ExtraModTypes;
using Redux.Simulation.ImpactPrediction;
using Unity.Entities;
using UnityEngine;

namespace ImpactForecastRelease
{
    // Found by reading the code (no leak ID): the landing forecast (ImpactPredictionSystem, two ImpactPredictors) lives as long as
    // the game program. With no craft to forecast, a predictor drops its own craft and planet but not what its last calculation
    // worked from: the craft, planet and part list in its ImpactAerodynamics, and _lastStageParts and _environmentBody.
    // They are filled when a forecast is made for a craft that will come down through an atmosphere: with the game's default
    // settings that needs the map to be open, so a flight that never opens the map leaves nothing here.
    // Every new calculation sets all of them first. One that is still running is left alone.
    // When: once each time the game has finished going to the main menu (GameManager.LoadingFlow finished). That flow also ends at
    // start-up, when there is nothing to clear. Not on a revert, a load or in the VAB. No game method is patched.
    public class ImpactForecastReleasePlugin : KerbalMod
    {
        static bool failed;

        public override void OnInitialized()
        {
            base.OnInitialized();
            try
            {
                Release.Check();
                GameManager.Instance.LoadingFlow.FlowFinished += OnMainMenu;
                Debug.Log("[ImpactForecastRelease] waiting for the main menu");
            }
            catch (Exception e) { Debug.LogError("[ImpactForecastRelease] not active: " + e); }
        }

        // must not throw: the game's flow still has work to do after its FlowFinished listeners
        static void OnMainMenu(object sender, EventArgs args)
        {
            try { Release.Run(); }
            catch (Exception e)
            {
                if (failed) return;
                failed = true;
                Debug.LogError("[ImpactForecastRelease] " + e);
            }
        }
    }

    static class Release
    {
        // ImpactPredictor and ImpactAerodynamics are internal to the game
        static readonly FieldInfo Predictors = AccessTools.Field(typeof(ImpactPredictionSystem), "_predictors");
        static readonly Type Predictor = Predictors?.FieldType.GetElementType();
        static readonly FieldInfo Vessel = Of(Predictor, "_vessel"), Solving = Of(Predictor, "_solving"), JobRunning = Of(Predictor, "_jobRunning"),
            StageParts = Of(Predictor, "_lastStageParts"), EnvironmentBody = Of(Predictor, "_environmentBody"), Aero = Of(Predictor, "_aero");
        static readonly FieldInfo AeroVessel = Of(Aero?.FieldType, "_vessel"), AeroBody = Of(Aero?.FieldType, "_frameBody"),
            AeroParts = Of(Aero?.FieldType, "_sourceParts"), AeroOnly = Of(Aero?.FieldType, "_only");

        static FieldInfo Of(Type type, string name) => type == null ? null : AccessTools.Field(type, name);

        internal static void Check()
        {
            foreach (var f in new[] { Predictors, Vessel, Solving, JobRunning, StageParts, EnvironmentBody, Aero, AeroVessel, AeroBody, AeroParts, AeroOnly })
                if (f == null) throw new MissingFieldException("a field of ImpactPredictionSystem, ImpactPredictor or ImpactAerodynamics is gone");
        }

        internal static void Run()
        {
            var world = World.DefaultGameObjectInjectionWorld;
            var system = world != null && world.IsCreated ? world.GetExistingSystemManaged<ImpactPredictionSystem>() : null;
            if (system == null || !(Predictors.GetValue(system) is Array predictors)) return;
            int forecasts = 0, parts = 0;
            foreach (var p in predictors)
            {
                if (p == null || Vessel.GetValue(p) != null || (bool)Solving.GetValue(p) || (bool)JobRunning.GetValue(p)) continue;    // in use
                var aero = Aero.GetValue(p);
                var stage = (IList)StageParts.GetValue(p);
                var source = (IList)AeroParts.GetValue(aero);
                if (AeroVessel.GetValue(aero) == null && stage.Count == 0 && source.Count == 0 && EnvironmentBody.GetValue(p) == null) continue;
                forecasts++; parts += source.Count;
                stage.Clear(); source.Clear();
                AeroVessel.SetValue(aero, null);
                AeroBody.SetValue(aero, null);
                AeroOnly.SetValue(aero, null);
                EnvironmentBody.SetValue(p, null);
            }
            if (forecasts > 0) Debug.Log("[ImpactForecastRelease] main menu: let go of " + forecasts + " finished forecast(s), " + parts + " parts");
        }
    }
}
