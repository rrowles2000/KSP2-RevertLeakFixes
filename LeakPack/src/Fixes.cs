namespace LeakPack
{
    // The fixes and their switches, grouped as in ../../README.md. A fix's code is in ../../<Name>/src.
    public partial class LeakPackPlugin
    {
        void Fixes()
        {
            section = "Revert to Launch";
            Add<ExitDataSnapshot.ExitDataSnapshotPlugin>("Exit Data Snapshot", "Frees memory after Revert to Launch: stores the revert tracker's launch record as a snapshot instead of a reference to the live craft.");
            Add<RevertRelease.RevertReleasePlugin>("Revert Release", "Frees memory after Revert to Launch: releases the vessel and launch record the revert tracker keeps.");
            Add<MessagePoolClear.MessagePoolClearPlugin>("Message Pool Clear", "Frees memory after Revert to Launch: clears the vessel from vessel messages when they are recycled into the message pool.");
            Add<GantryRelease.GantryReleasePlugin>("Gantry Release", "Frees memory after Revert to Launch: releases the vessel the launch-pad gantry measured once the gantry is placed.");

            section = "While playing";
            Add<ActionGroupRelease.ActionGroupReleasePlugin>("Action Group Release", "Frees memory after a scene change: part actions stop listening to the part data when the part's module is destroyed.");
            Add<AtmosphereRendererRelease.AtmosphereRendererReleasePlugin>("Atmosphere Renderer Release", "Fixes a list that grew with every load: both atmosphere shells of an unloaded planet are taken off the drawing list, not just the outer one.");
            Add<CameraVesselRelease.CameraVesselReleasePlugin>("Camera Vessel Release", "Frees memory after leaving a flight: the closed flight camera lets go of the last craft and planet it was showing.");
            Add<ColorPickerSaveRelease.ColorPickerSaveReleasePlugin>("Color Picker Save Release", "Frees memory after leaving the VAB: the color picker's campaign save entry stops referring to the closed picker (saved data kept).");
            Add<CrewPortraitRelease.CrewPortraitReleasePlugin>("Crew Portrait Release", "Frees memory after leaving a flight: the crew portrait panel takes its data out of the flight's shared data when it is closed.");
            Add<DebrisListRelease.DebrisListReleasePlugin>("Debris List Release", "Frees memory after leaving a flight: the list used to check the debris limit is emptied, so debris of the last game is not kept.");
            Add<DetachedPartsRelease.DetachedPartsReleasePlugin>("Detached Parts Release", "Frees memory after leaving a flight: the simulation forgets which craft each part came from once everything has been unloaded.");
            Add<DragRelease.DragReleasePlugin>("Drag Release", "Frees memory after leaving a flight: the drag calculation lets go of the last craft's parts once the simulation stops.");
            Add<EngineColliderPrune.EngineColliderPrunePlugin>("Engine Collider Prune", "Frees memory after a revert: removes destroyed parts from the engines' collider lookup.");
            Add<GoButtonRelease.GoButtonReleasePlugin>("Go Button Release", "Frees memory after leaving a flight: the GO button stops listening to the staging data when it is removed.");
            Add<GroundContactRelease.GroundContactReleasePlugin>("Ground Contact Release", "Frees memory after leaving a flight: the mission tracker lets go of the last craft whose ground speed it was watching.");
            Add<HudLabelsRelease.HudLabelsReleasePlugin>("HUD Labels Release", "Frees memory after leaving a flight: the closed name labels of the flight display let go of the last crafts and waypoints.");
            Add<ImpactForecastRevertRelease.ImpactForecastRevertReleasePlugin>("Impact Forecast Revert Release", "Frees memory after a revert or on entering the VAB: the landing forecast lets go of a craft that is no longer in the game.");
            Add<ListViewRelease.ListViewReleasePlugin>("List View Release", "Frees memory after a window is closed for good: its lists stop listening to game data that lives on, so the closed window can be freed.");
            Add<ManeuverRelease.ManeuverReleasePlugin>("Maneuver Release", "Frees memory after leaving a flight: the maneuver planner lets go of the last craft when the simulation is unloaded.");
            Add<MapListRelease.MapListReleasePlugin>("Map List Release", "Frees memory after closing the map: the list of map entries by type lets go of the closed map's entries, and with them the old craft.");
            Add<OABEventsRelease.OABEventsReleasePlugin>("OAB Events Release", "Frees memory after leaving the VAB: releases the VAB UI events the console keeps.");
            Add<OABStatsHomeWorld.OABStatsHomeWorldPlugin>("OAB Stats Home World", "Frees memory after a revert: the VAB part stats follow the current home world instead of keeping the previous one.");
            Add<PlumeSourceRelease.PlumeSourceReleasePlugin>("Plume Source Release", "Frees memory in the VAB after a flight: the engine plume list lets go of engines that no longer exist, and with them the old craft.");
            Add<ProbeCamRelease.ProbeCamReleasePlugin>("Probe Cam Release", "Frees memory after a scene change: a probe part's portrait camera lets go of the part when the part is unloaded.");
            Add<ResearchWindowRelease.ResearchWindowReleasePlugin>("Research Window Release", "Frees memory after leaving a flight: the closed research inventory window and the last craft's science storage are let go.");
            Add<ResourceListRelease.ResourceListReleasePlugin>("Resource List Release", "Frees memory after leaving a flight: the resource display empties its lists of the last craft's fuel tanks and resources when it shuts down.");
            Add<SavedGameRelease.SavedGameReleasePlugin>("Saved Game Release", "Frees memory after loading a game: the science manager lets go of the loading steps, and the save they carried, once its data is ready.");
            Add<ScannerWindowRevertRelease.ScannerWindowRevertReleasePlugin>("Scanner Window Revert Release", "Frees memory after a revert or on entering the VAB: the closed resource scanner window lets go of a craft that is no longer in the game.");
            Add<ScienceWindowRelease.ScienceWindowReleasePlugin>("Science Window Release", "Frees memory after a load: the debug science window's vessel list is emptied before each load fills it again, so craft from earlier loads are not kept.");
            Add<StagingDataRelease.StagingDataReleasePlugin>("Staging Data Release", "Frees memory after leaving a flight: the staging and resource displays let go of the last craft's delta-v and staging data when they shut down.");
            Add<StagingPanelRelease.StagingPanelReleasePlugin>("Staging Panel Release", "Frees memory after leaving a flight or the VAB: the staging panel no longer leaves an unused link behind that keeps the closed panel in memory.");
            Add<TerrainDataRelease.TerrainDataReleasePlugin>("Terrain Data Release", "Frees memory after leaving a flight: a destroyed planet surface lets go of its terrain height data.");
            Add<ViewMapRelease.ViewMapReleasePlugin>("View Map Release", "Frees memory during a long session: the table that matches parts to their visible objects drops the entries the game only blanks.");

            section = "On the main menu";
            Add<CameraHistoryRelease.CameraHistoryReleasePlugin>("Camera History Release", "Frees memory on the main menu: the check for sudden camera jumps lets go of the last flight's camera, and with it the old craft.");
            Add<CameraManagerRelease.CameraManagerReleasePlugin>("Camera Manager Release", "Frees memory on the main menu: the graphics, reflection and post-processing managers let go of the last game's camera manager.");
            Add<ClosedWindowRelease.ClosedWindowReleasePlugin>("Closed Window Release", "Frees memory on the main menu: the interface lets go of the flight, space center, research, map and pause windows that were closed with the last game.");
            Add<CrewCamRelease.CrewCamReleasePlugin>("Crew Cam Release", "Frees memory on the main menu: the crew portrait cameras let go of their destroyed parent object.");
            Add<EclipseTableRelease.EclipseTableReleasePlugin>("Eclipse Table Release", "Frees memory on the main menu: the eclipse shadow tables let go of the last game's planets.");
            Add<FlareTransformRelease.FlareTransformReleasePlugin>("Flare Transform Release", "Frees memory on the main menu: the graphics manager lets go of the last game's sun flare, and with it the planets.");
            Add<FlightCameraRelease.FlightCameraReleasePlugin>("Flight Camera Release", "Frees memory on the main menu: water, reflections and lens flares let go of the last game's cameras.");
            Add<FlightViewRelease.FlightViewReleasePlugin>("Flight View Release", "Frees memory on the main menu: eight places let go of the last game's flight view.");
            Add<FloodFillRelease.FloodFillReleasePlugin>("Flood Fill Release", "Frees memory on the main menu: the fuel flow search lets go of the last game's parts.");
            Add<ForceArrowRelease.ForceArrowReleasePlugin>("Force Arrow Release", "Frees memory on the main menu: the force arrow display lets go of its destroyed arrows and of the last craft.");
            Add<FrameSnapRelease.FrameSnapReleasePlugin>("Frame Snap Release", "Frees memory on the main menu: the moving reference frame lets go of the last game's objects.");
            Add<HitListRelease.HitListReleasePlugin>("Hit List Release", "Frees memory on the main menu: the right-click panel lets go of the last things that were under the mouse.");
            Add<ImpactForecastRelease.ImpactForecastReleasePlugin>("Impact Forecast Release", "Frees memory on the main menu: the landing forecast lets go of the last craft it made a forecast for.");
            Add<KscReferenceRelease.KscReferenceReleasePlugin>("KSC Reference Release", "Frees memory on the main menu: the kerbal roster lets go of the last game's space center.");
            Add<LaunchpadListRelease.LaunchpadListReleasePlugin>("Launchpad List Release", "Tidies up on the main menu: the launchpad window lets go of the destroyed parent object of its craft list.");
            Add<LocalizeTargetRelease.LocalizeTargetReleasePlugin>("Localize Target Release", "Frees memory on the main menu: translation helpers whose text no longer exists let go of it.");
            Add<MenuCameraRelease.MenuCameraReleasePlugin>("Menu Camera Release", "Frees memory on the main menu: the graphics manager lets go of the first main menu's camera.");
            Add<PlanetFrameRelease.PlanetFrameReleasePlugin>("Planet Frame Release", "Frees memory on the main menu: the finished game's reference frame lets go of the last planet it followed, and so of the planets' surfaces.");
            Add<PostProcessRelease.PostProcessReleasePlugin>("Post Process Release", "On the main menu, removes the screen effects (exposure, bloom, colour) of the last game's planet and sun, so the next load builds them fresh.");
            Add<RenderHookRelease.RenderHookReleasePlugin>("Render Hook Release", "Frees memory at the main menu: the renderer lets go of the last flight's drawing effects that are no longer in use.");
            Add<RenderMaterialRelease.RenderMaterialReleasePlugin>("Render Material Release", "Frees memory on the main menu: atmosphere, sun visibility and VAB sky let go of materials the game has already destroyed.");
            Add<ResourceFlowRelease.ResourceFlowReleasePlugin>("Resource Flow Release", "Frees memory on the main menu: the resource flow calculation lets go of the last game's vessels.");
            Add<RosterBoothRelease.RosterBoothReleasePlugin>("Roster Booth Release", "Frees memory on the main menu: the kerbal roster lets go of the last game's portrait photo booth.");
            Add<ScannerWindowRelease.ScannerWindowReleasePlugin>("Scanner Window Release", "Frees memory on the main menu: the resource gathering window lets go of the last craft it was opened for.");
            Add<SceneLightRelease.SceneLightReleasePlugin>("Scene Light Release", "Frees memory on the main menu: the lighting and lens flares let go of the last game's sun lights.");
            Add<StructuralForceRelease.StructuralForceReleasePlugin>("Structural Force Release", "Frees memory on the main menu: the structural physics lets go of the last game's parts.");
            Add<TerrainReferenceRelease.TerrainReferenceReleasePlugin>("Terrain Reference Release", "Frees memory on the main menu: the atmosphere rendering lets go of the last game's planet surface.");
            Add<TerrainVesselRelease.TerrainVesselReleasePlugin>("Terrain Vessel Release", "Frees memory on the main menu: destroyed planet terrain lets go of the last vessel.");

            section = "Not tested yet";
            Add<WindSamplerRelease.WindSamplerReleasePlugin>("Wind Sampler Release", "Frees memory after a camera change: plants let go of the wind-sampler renderers that were replaced.", false);
        }
    }
}
