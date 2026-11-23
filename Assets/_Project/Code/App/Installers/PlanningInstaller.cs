using Spatium.Core.Planning;
using Spatium.Core.Simulation;
using Spatium.Core.Prediction;
using Spatium.Gameplay.Map;
using Spatium.Gameplay.Planning;
using Spatium.UI.Hud;
using Spatium.UI.Map;
using VContainer;
using VContainer.Unity;

namespace Spatium.App.Installers
{
    /// <summary>
    /// Planning on the map (Sprint 4 T5; planning UX §2–§5, §8): the tunables from their asset (Core's prediction and planning
    /// settings mapped once), Core's planning services, the planning read model and commands, warp to next event, the map's
    /// focus, plan layer and interaction, and the HUD's and map's planning views. Their place in the frame order is written out
    /// in <see cref="SandboxLifetimeScope"/>.
    /// </summary>
    static class PlanningInstaller
    {
        public static void RegisterSettings(IContainerBuilder builder, PlanningSettingsAsset settings)
        {
            builder.RegisterInstance(settings);
            builder.RegisterInstance(settings.ToPredictionSettings());
            builder.RegisterInstance(settings.ToPlanningSettings());
            builder.RegisterInstance(settings.ToOutboundPlanningSettings());
        }

        public static void RegisterCore(IContainerBuilder builder)
        {
            builder.Register<ImpactSearch>(Lifetime.Scoped).As<IImpactSearch>();
            builder.Register<ClosestApproachSearch>(Lifetime.Scoped).As<IClosestApproachSearch>();
            builder.Register<TrajectoryPredictor>(Lifetime.Scoped).As<ITrajectoryPredictor>();
            builder.Register<TrajectorySampler>(Lifetime.Scoped).As<ITrajectorySampler>();
            builder.Register<FlightPlanReader>(Lifetime.Scoped).As<IFlightPlanReader>();
            builder.Register<ManoeuvreAnchoring>(Lifetime.Scoped).As<IManoeuvreAnchoring>();
            builder.Register<FlightPlanEditor>(Lifetime.Scoped).As<IFlightPlanEditor>();
            builder.Register<TargetEditor>(Lifetime.Scoped).As<ITargetEditor, IDescentSiteWriter>();
            builder.Register<NodeBurnCalculator>(Lifetime.Scoped).As<INodeBurnCalculator>();
            // EXEC's status and the one home of a node's burn timing (Sprint 4 T4); the g-limit is EXEC's.
            builder.Register<Spatium.Core.Flight.NodeExecutionStatus>(Lifetime.Scoped).As<INodeExecutionStatus>();
            builder.Register<INodeBurnTiming>(resolver => new NodeBurnTiming(resolver.Resolve<Spatium.Core.Simulation.IUniverseReader>(),
                resolver.Resolve<IFlightPlanReader>(), resolver.Resolve<INodeBurnCalculator>(), resolver.Resolve<PlanningSettings>(),
                resolver.Resolve<Spatium.Core.Flight.NodeExecutionSettings>().MaxAcceleration), Lifetime.Scoped);
            builder.Register<NodeStateClassifier>(Lifetime.Scoped).As<INodeStateClassifier>();
            builder.Register<TargetReadoutCalculator>(Lifetime.Scoped).As<ITargetReadoutCalculator>();
            builder.Register<EncounterAnalysis>(Lifetime.Scoped).As<IEncounterAnalysis>();
            // A node's engage-by (UX return-and-entry §4): the turn time from the attitude authority, the margin from EXEC's settings.
            builder.Register<NodeEngageTiming>(Lifetime.Scoped).As<INodeEngageTiming, Spatium.Core.Simulation.ICheckpointRestoreListener>();
            builder.Register<NextEventQuery>(Lifetime.Scoped);
            builder.Register<PadLaunchWindow>(Lifetime.Scoped).As<IPadLaunchWindow>();
            // The path's events, and on the pad the launch window toward the target (UX return-and-entry §5.3).
            builder.Register<INextEventQuery>(resolver => new PadAwareNextEventQuery(resolver.Resolve<NextEventQuery>(), resolver.Resolve<IPadLaunchWindow>(),
                resolver.Resolve<IUniverseReader>(), resolver.Resolve<PlanningSettings>()), Lifetime.Scoped);
            // Launch windows toward a body (Sprint 4 T8): the home of the launch-window read-out (no UI consumer yet).
            builder.Register<LaunchWindowCalculator>(Lifetime.Scoped).As<ILaunchWindowCalculator>();
            // The outbound planners (S5 T8, one home with the reference mission): the free-return TLI, the arrival correction, the passes
            // over a site and the deorbit, the launch opportunity.
            builder.Register<SitePassPlanner>(Lifetime.Scoped).As<ISitePassPlanner>();
            builder.Register<OutboundPlanner>(Lifetime.Scoped).As<IArrivalReadout, IFreeReturnPlanner, IArrivalCorrectionPlanner>();
            builder.Register<LunarLaunchPlanner>(Lifetime.Scoped).As<ILunarLaunchPlanner>();
        }

        public static void RegisterPresentation(IContainerBuilder builder, PlanningHudView hud, MapPlanningView map)
        {
            // Read model and commands (Spatium.Gameplay.Planning). The burn's remaining Δv is Core's (VehicleState.BurnRecord).
            builder.Register<PlanningPredictionServices>(Lifetime.Scoped);
            builder.Register<PlanningBurnServices>(Lifetime.Scoped);
            builder.Register<WarpToEventPresenter>(Lifetime.Scoped).AsSelf().As<IWarpToEvent>();
            builder.Register<PlanningCommands>(Lifetime.Scoped).As<IPlanningCommands, IPlanningSelection>();
            builder.Register<PlanningReadModel>(Lifetime.Scoped).AsSelf().As<IPlanningReadModel, IManoeuvreDirection>();

            // The map (Spatium.Gameplay.Map).
            builder.Register<MapPlanLayerState>(Lifetime.Scoped).As<IMapPlanLayer, IMapPlanLayerState>();
            builder.Register<MapFocus>(Lifetime.Scoped).As<IMapFocus>();
            builder.Register<MapInputs>(Lifetime.Scoped);
            builder.Register<MapPresenter>(Lifetime.Scoped).AsSelf()
                .As(typeof(IViewMode), typeof(IViewModeCommands), typeof(IMapReadModel), typeof(IMapProjection), typeof(IMapMarkerSink));
            builder.Register<MapPlanSources>(Lifetime.Scoped);
            builder.Register<MapPointerInputs>(Lifetime.Scoped);
            builder.Register<MapPlanDrawing>(Lifetime.Scoped).AsSelf().As<IMapPathPicking, IMapDrawnPaths>();
            // The shadow and LOS rails over the drawn paths (UX living-vehicle §3).
            builder.Register<MapSystemsSpans>(Lifetime.Scoped).AsSelf().As<IMapSystemsSpans>();
            builder.Register<MapSystemsRails>(Lifetime.Scoped);
            builder.Register<MapPlanInteraction>(Lifetime.Scoped).AsSelf().As<IMapInteraction>();
            // Esc's layers, innermost first (S5 T5): the mission summary, then the map's selection.
            builder.Register<IEscapeStep>(resolver => new EscapeSteps(resolver.Resolve<Spatium.Gameplay.Hud.MissionSummaryModel>(), resolver.Resolve<MapPlanInteraction>()),
                Lifetime.Scoped);

            // Views and presenters (Spatium.UI).
            builder.RegisterComponent(hud);
            builder.RegisterComponent(map);
            builder.Register<SandboxUiGate>(Lifetime.Scoped).As<Spatium.Gameplay.Ui.IUiGate, Spatium.Gameplay.Ui.IUiKeyboardRelease>();
            builder.Register<Spatium.Gameplay.Hud.NextEventLineModel>(Lifetime.Scoped).AsSelf().As<Spatium.Gameplay.Hud.INextEventLine>();
            builder.Register<PlanningHudModels>(Lifetime.Scoped);
            builder.Register<PlanningHudPresenter>(Lifetime.Scoped);
            builder.Register<MapPlanningCommands>(Lifetime.Scoped);
            builder.Register<MapHoverCardPresenter>(Lifetime.Scoped);
            builder.Register<MapNodeCardPresenter>(Lifetime.Scoped);
            builder.Register<MapNodeSystemsPresenter>(Lifetime.Scoped);
            builder.Register<MapRailHoverPresenter>(Lifetime.Scoped);
            builder.Register<MapBurnStripPresenter>(Lifetime.Scoped);
        }
    }
}
