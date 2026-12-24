#!/usr/bin/env bash
# Builds (and, unless NOINSTALL=1, installs) all sixty-two mods. Each mod also builds alone: <Mod>/build.sh
# Needs mono + the Roslyn csc.exe (found under Steam's Proton/wine mono; or set CSC=) and the game at $KSP2.
# PACK=1 also writes dist/<Mod>-<version>.zip (BepInEx/SpaceWarp layout: <Mod>/<dll + swinfo.json>).
set -euo pipefail
cd "$(dirname "${BASH_SOURCE[0]}")"
for m in ExitDataSnapshot RevertRelease MessagePoolClear GantryRelease EngineColliderPrune OABEventsRelease ColorPickerSaveRelease OABStatsHomeWorld ActionGroupRelease ProbeCamRelease ScienceWindowRelease WindSamplerRelease DragRelease TerrainDataRelease SavedGameRelease AtmosphereRendererRelease RenderHookRelease StagingDataRelease GroundContactRelease DetachedPartsRelease ManeuverRelease CameraVesselRelease HudLabelsRelease ResearchWindowRelease ListViewRelease GoButtonRelease TerrainVesselRelease ResourceFlowRelease StructuralForceRelease FloodFillRelease FrameSnapRelease EclipseTableRelease FlareTransformRelease KscReferenceRelease ResourceListRelease DebrisListRelease ImpactForecastRelease ScannerWindowRelease StagingPanelRelease CrewPortraitRelease PostProcessRelease ClosedWindowRelease HitListRelease RosterBoothRelease ForceArrowRelease CrewCamRelease LaunchpadListRelease LocalizeTargetRelease FlightViewRelease CameraManagerRelease FlightCameraRelease SceneLightRelease TerrainReferenceRelease RenderMaterialRelease MenuCameraRelease PlanetFrameRelease MapListRelease CameraHistoryRelease ImpactForecastRevertRelease PlumeSourceRelease ScannerWindowRevertRelease ViewMapRelease; do
  echo "== $m"; NOINSTALL="${NOINSTALL:-}" "$m/build.sh"
  if [ "${PACK:-}" = 1 ]; then
    v=$(python3 -c "import json;print(json.load(open('$m/swinfo.json'))['version'])")
    mkdir -p dist/stage/$m && cp "$m/obj/$m.dll" "$m/swinfo.json" dist/stage/$m/
    (cd dist/stage && rm -f ../$m-$v.zip && zip -qr ../$m-$v.zip $m) && echo "packed dist/$m-$v.zip"
  fi
done
rm -rf dist/stage
