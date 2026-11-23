using Spatium.Core.Assembly;
using Spatium.Core.Bodies;
using Spatium.Core.Flight;
using Spatium.Core.Mission;
using Spatium.Core.Planning;
using Spatium.Core.Simulation;
using Spatium.Gameplay.Flight;
using VContainer;

namespace Spatium.App.Installers
{
    /// <summary>
    /// The way home in Core (Sprint 5 T4; M5 brief §A–§D, UX §6.2, §8–§10, §12.1): ASCENT from a surface and its window, the return planners
    /// and read-outs, ENTRY with its guidance, the mission record and the checkpoint phase (its checkpoints are disk autosaves: SaveInstaller). The two programs join the flight-program
    /// table and the recorder and checkpoint phases the step order in <see cref="SandboxLifetimeScope"/>; the tunables come from the
    /// flight-control asset (one home).
    /// </summary>
    static class ReturnInstaller
    {
        public static void Register(IContainerBuilder builder, FlightControlSettings flight)
        {
            builder.RegisterInstance(flight.SurfaceAscent);
            builder.RegisterInstance(flight.EntryGuidance);
            builder.RegisterInstance(flight.ReturnPlanning);
            builder.RegisterInstance(flight.ReturnSearch);
            builder.Register(resolver =>
            {
                ILaunchSite site = resolver.Resolve<ILaunchSite>();
                AscentParameters ascent = flight.AscentProgram;
                return ReturnBudget.From(MissionTargetCatalog.For(resolver.Resolve<IBodyCatalog>().Get(site.Body), site, ascent.LaunchAzimuth,
                    ascent.TargetAltitude).LunarLandingAndReturn);
            }, Lifetime.Scoped);

            // Return planning (brief §B).
            builder.Register<ReturnAsymptote>(Lifetime.Scoped).As<IReturnAsymptote>();
            builder.Register<ReturnPlanner>(Lifetime.Scoped).As<ITransEarthPlanner, IReturnCorrectionPlanner>();
            builder.Register<EntryMass>(Lifetime.Scoped).As<IEntryMass>();
            builder.Register<ReturnReadouts>(Lifetime.Scoped).As<IReturnReadouts>();

            // ASCENT from a surface (brief §A): one strategy per phase in its table.
            builder.Register<LiftOffStageReader>(Lifetime.Scoped).As<ILiftOffStage>();
            builder.Register<AscentPlaneRule>(Lifetime.Scoped).As<IAscentPlaneRule>();
            builder.Register<SurfaceAscentGuidance>(Lifetime.Scoped).As<ISurfaceAscentGuidance>();
            builder.Register<SurfaceLaunchWindow>(Lifetime.Scoped).As<ISurfaceLaunchWindow>();
            builder.Register<SurfaceLiftOffPhase>(Lifetime.Scoped);
            builder.Register<SurfaceRisePhase>(Lifetime.Scoped);
            builder.Register<SurfacePitchPhase>(Lifetime.Scoped);
            builder.Register<SurfaceGuidedPhase>(Lifetime.Scoped);
            builder.Register<SurfaceCutOffPhase>(Lifetime.Scoped);
            builder.Register(resolver => new SurfaceAscentProgram(resolver.Resolve<ILiftOffStage>(), resolver.Resolve<IBodyCatalog>(), resolver.Resolve<IAttitudeAuthority>(),
                resolver.Resolve<IDepartingStage>(), new ISurfaceAscentPhase[]
                {
                    resolver.Resolve<SurfaceLiftOffPhase>(), resolver.Resolve<SurfaceRisePhase>(), resolver.Resolve<SurfacePitchPhase>(),
                    resolver.Resolve<SurfaceGuidedPhase>(), resolver.Resolve<SurfaceCutOffPhase>(),
                }, resolver.Resolve<StagingSettings>(), resolver.Resolve<SurfaceAscentSettings>()), Lifetime.Scoped);

            // ENTRY (brief §C–§D, UX §8.1, §9.3).
            builder.Register<EntryTrajectoryModel>(Lifetime.Scoped).As<IEntryTrajectoryModel>();
            builder.Register<EntryGuidance>(Lifetime.Scoped).As<IEntryGuidance>();
            builder.Register<EntryNavigation>(Lifetime.Scoped).As<IEntryNavigation>();
            builder.Register<EntryEngagement>(Lifetime.Scoped).As<IEntryEngagement>();
            builder.Register<EntryProgramReadouts>(Lifetime.Scoped).As<IEntryProgramReadouts>();
            builder.Register<EntryPrepPhase>(Lifetime.Scoped);
            builder.Register<EntryArmedPhase>(Lifetime.Scoped);
            builder.Register<EntryCapturePhase>(Lifetime.Scoped);
            builder.Register<EntryGuidedPhase>(Lifetime.Scoped);
            builder.Register<EntryFinalPhase>(Lifetime.Scoped);
            builder.Register<EntryChutesPhase>(Lifetime.Scoped);
            builder.Register<EntrySplashdownPhase>(Lifetime.Scoped);
            builder.Register<EntryEstimator>(Lifetime.Scoped).As<IEntryEstimator>();
            // The pilot's modes (UX §9.3; S5 T9): one strategy per mode id in the table.
            builder.Register<IEntryModeTable>(resolver =>
            {
                EntryGuidanceSettings settings = resolver.Resolve<EntryGuidanceSettings>();
                return new EntryModeTable(new IEntryMode[]
                {
                    new EntryGuidedMode(settings), new EntryManualMode(settings), new EntrySpinMode(settings), new EntryBackupMode(settings),
                });
            }, Lifetime.Scoped);
            builder.Register(resolver => new EntryProgram(resolver.Resolve<IEntryEngagement>(), resolver.Resolve<IEntryNavigation>(), resolver.Resolve<IBodyCatalog>(),
                new IEntryPhase[]
                {
                    resolver.Resolve<EntryPrepPhase>(), resolver.Resolve<EntryArmedPhase>(), resolver.Resolve<EntryCapturePhase>(),
                    resolver.Resolve<EntryGuidedPhase>(), resolver.Resolve<EntryFinalPhase>(), resolver.Resolve<EntryChutesPhase>(),
                    resolver.Resolve<EntrySplashdownPhase>(),
                }, resolver.Resolve<IEntryModeTable>(), resolver.Resolve<IEntryCorridorRule>(), resolver.Resolve<EntryGuidanceSettings>()), Lifetime.Scoped);

            // The mission record (UX §10.4) and the in-memory checkpoints (UX §12.1).
            builder.Register<MissionLegRules>(Lifetime.Scoped).As<IMissionLegRules>();
            builder.Register<MissionVehicleFacts>(Lifetime.Scoped).As<IMissionVehicleFacts>();
            builder.Register<MissionRecorderPhase>(Lifetime.Scoped);
            builder.Register<StateShape>(Lifetime.Scoped).As<IStateShape>();
            builder.Register<StateCopier>(Lifetime.Scoped).As<IStateCopier>();
            builder.Register<StateHasher>(Lifetime.Scoped).As<IStateHasher>();
            builder.Register<ISimulationRestore>(resolver => new SimulationRestore(
                new object[] { resolver.Resolve<UniverseState>(), resolver.Resolve<ControlInputBuffer>() }, resolver.Resolve<IStateCopier>(),
                resolver.Resolve<ISimulationClockControl>(), resolver.Resolve<System.Collections.Generic.IReadOnlyList<ICheckpointRestoreListener>>()),
                Lifetime.Scoped);
            builder.Register<CheckpointPhase>(Lifetime.Scoped);
        }
    }
}
