using System;
using System.Collections;
using System.Reflection;
using HarmonyLib;
using KSP.Game;
using KSP.Sim.impl;
using Redux.ExtraModTypes;
using Redux.Simulation.ImpactPrediction;
using Unity.Entities;
using UnityEngine;

namespace ImpactForecastRevertRelease
{
    // After a revert or on entering the VAB, the landing forecast (ImpactPredictionSystem, two ImpactPredictors) still has the craft,
    // planet and part list its last calculation worked from (ImpactAerodynamics, _lastStageParts, _environmentBody). The predictor
    // drops its own craft, but these stay until the next forecast through an atmosphere. ImpactForecastRelease clears them at the
    // main menu only; this mod does it while playing, and works with or without that one.
    // Found in flight 20261224-160040-vab-vab_57_camera_history: ImpactAerodynamics._sourceParts holds all 208 parts of the old
    // craft after a revert to the VAB.
    // When: looked at once a second, not at the revert itself, when a calculation may still be running. Cleared only when
    // - the forecast's craft is not the one the game now has under that ID (a revert loads a new craft with the same ID), and
    // - the predictor has moved on from that craft, and no calculation is running.
    // Every new calculation sets all of these fields before it reads them. No game method is patched.
    public class ImpactForecastRevertReleasePlugin : KerbalMod
    {
        public override void OnInitialized()
        {
            base.OnInitialized();
            try
            {
                Release.Check();
                var go = new GameObject("ImpactForecastRevertRelease");
                DontDestroyOnLoad(go);
                go.AddComponent<Watcher>();
                Debug.Log("[ImpactForecastRevertRelease] watching for finished forecasts");
            }
            catch (Exception e) { Debug.LogError("[ImpactForecastRevertRelease] not active: " + e); }
        }
    }

    sealed class Watcher : MonoBehaviour
    {
        float next;

        void Update()
        {
            if (Time.realtimeSinceStartup < next) return;
            next = Time.realtimeSinceStartup + 1;
            try { Release.Run(); }
            catch (Exception e)
            {
                enabled = false;    // once is enough: it would fail every second
                Debug.LogError("[ImpactForecastRevertRelease] stopped: " + e);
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
                if (p == null) continue;
                var aero = Aero.GetValue(p);
                if (!(AeroVessel.GetValue(aero) is VesselComponent vessel)) continue;    // nothing kept
                if (ReferenceEquals(Vessel.GetValue(p), vessel) || (bool)Solving.GetValue(p) || (bool)JobRunning.GetValue(p)) continue;    // in use
                if (InGame(vessel)) continue;
                var source = (IList)AeroParts.GetValue(aero);
                forecasts++; parts += source.Count;
                source.Clear();
                ((IList)StageParts.GetValue(p)).Clear();
                AeroVessel.SetValue(aero, null);
                AeroBody.SetValue(aero, null);
                AeroOnly.SetValue(aero, null);
                EnvironmentBody.SetValue(p, null);
            }
            if (forecasts > 0) Debug.Log("[ImpactForecastRevertRelease] let go of " + forecasts + " finished forecast(s), " + parts + " parts");
        }

        static bool InGame(VesselComponent vessel)
        {
            var game = GameManager.Instance == null ? null : GameManager.Instance.Game;
            var universe = game == null ? null : game.UniverseModel;
            var sim = vessel.SimulationObject;
            return universe != null && sim != null && ReferenceEquals(universe.FindVesselComponent(sim.GlobalId), vessel);
        }
    }
}
