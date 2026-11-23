using Spatium.Core.Vehicles;
using Spatium.Gameplay.Hud;
using Spatium.Gameplay.Vehicles;
using Spatium.UI.Formatting;
using Spatium.UI.Hud;
using Spatium.UI.Map;
using VContainer;
using VContainer.Unity;

namespace Spatium.App.Installers
{
    /// <summary>
    /// The flight HUD and map overlay (UX spec §2–§3): read models, alerts, formatter, views and their presenters.
    /// Their place in the frame order is written out in <see cref="SandboxLifetimeScope"/>.
    /// </summary>
    static class HudInstaller
    {
        public static void Register(IContainerBuilder builder, HudSettings settings, FlightHudView hud, MapOverlayView mapOverlay)
        {
            builder.RegisterInstance(settings);
            builder.RegisterComponent(hud).AsSelf().As<IHudColumnBounds>();
            builder.RegisterComponent(mapOverlay);

            // Read models (Spatium.Gameplay.Hud).
            builder.Register<StageStack>(Lifetime.Scoped).As<IStageStack, IStageActivations>();
            builder.Register<StageDeltaVBudget>(Lifetime.Scoped).As<IDeltaVBudget>();
            builder.Register<FlightGeometry>(Lifetime.Scoped).As<IFlightGeometry>();
            builder.Register<MissionClock>(Lifetime.Scoped).As<IMissionClock, Spatium.Core.Simulation.ICheckpointRestoreListener>();
            builder.Register<PadWindowModel>(Lifetime.Scoped).As<IPadWindowModel>();
            builder.Register<HudPartQuery>(Lifetime.Scoped).As<IHudPartQuery>();
            // The structural read-out: Core's structure reader, named by the HUD's part labels.
            builder.Register<StructuralReadout>(Lifetime.Scoped).As<IStructuralReadout>();
            builder.Register<HudVehicleSources>(Lifetime.Scoped);
            builder.Register<HudSources>(Lifetime.Scoped);
            builder.Register<FlightHudModel>(Lifetime.Scoped).AsSelf().As<IFlightHudModel, IHudCommands>();
            builder.Register<AlertChannels>(Lifetime.Scoped);
            builder.Register<AlertVehicleSources>(Lifetime.Scoped);
            builder.Register<AlertFeed>(Lifetime.Scoped).AsSelf().As<IAlertFeed, IAlertSink>();



            // Presentation (Spatium.UI).
            builder.Register<UnitFormatter>(Lifetime.Scoped).As<IUnitFormatter>();
            builder.Register<HudVisibility>(Lifetime.Scoped).As<IHudVisibility>();
            builder.Register<HudInputs>(Lifetime.Scoped);
            builder.Register<HudCommands>(Lifetime.Scoped);
            builder.Register<FlightHudPresenter>(Lifetime.Scoped);
            builder.Register<WarpBlockPresenter>(Lifetime.Scoped);
            builder.Register<AlertLinePresenter>(Lifetime.Scoped);
            builder.Register<StageStackPresenter>(Lifetime.Scoped);
            builder.Register<OrbitBlockPresenter>(Lifetime.Scoped);
            builder.Register<PadWindowPresenter>(Lifetime.Scoped);
            builder.Register<MapOverlayPresenter>(Lifetime.Scoped);
        }

        /// <summary>
        /// The living vehicle on the HUD (UX living-vehicle §2, §3, §5, §7; S6 T6): Core's read-outs read a few times a second and graded by Core's
        /// numbers, the pins, the alerts they raise, the warp-stop reason, the SYSTEMS block and the line under the ladder. The flight's timeline is
        /// the lunar return's (Core's target data: the only crewed return).
        /// </summary>
        public static void RegisterSystems(IContainerBuilder builder, SystemsHudView view)
        {
            builder.RegisterComponent(view);
            builder.RegisterInstance(Spatium.Core.Assembly.MissionTargetCatalog.LunarTimeline);
            builder.Register<SystemsLevelRules>(Lifetime.Scoped);
            builder.Register<SystemsReadouts>(Lifetime.Scoped);
            builder.Register<SystemsReadModel>(Lifetime.Scoped).AsSelf().As<ISystemsReadModel>();
            builder.Register<SystemsPins>(Lifetime.Scoped).AsSelf().As<ISystemsPins>();
            builder.Register<SystemsAlertContext>(Lifetime.Scoped);
            builder.Register<SystemsConditionAlerts>(Lifetime.Scoped);
            builder.Register<SystemsEventAlerts>(Lifetime.Scoped);
            builder.Register<WarpStopReason>(Lifetime.Scoped).AsSelf().As<IWarpStopReason>();
            builder.Register<NextEventLinePresenter>(Lifetime.Scoped);
            builder.Register<SystemsBlockPresenter>(Lifetime.Scoped);
            builder.Register<CrewLostModel>(Lifetime.Scoped).AsSelf().As<ICrewLostModel>();
            builder.Register<CrewLostPresenter>(Lifetime.Scoped);
            builder.Register<SeparationVerdictModel>(Lifetime.Scoped).AsSelf().As<ISeparationVerdictModel>();
        }
    }
}
