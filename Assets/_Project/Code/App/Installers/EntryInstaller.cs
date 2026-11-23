using Spatium.Core.Recovery;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Flight;
using Spatium.Gameplay.Hud;
using Spatium.Gameplay.Map;
using Spatium.Gameplay.Planning;
using Spatium.Gameplay.Vehicles;
using Spatium.UI.Map;
using Spatium.UI.Hud;
using VContainer;
using VContainer.Unity;

namespace Spatium.App.Installers
{
    /// <summary>
    /// The way home on screen (Sprint 5 T5; UX return-and-entry §7–§12): Core's crew-load and shield-cover read-outs, the entry read model
    /// with its guidance cues, alerts and the vehicle-lost line, the pilot's entry controls (bank and parachute keys), and the HUD's entry
    /// column. Their place in the frame order is written out in <see cref="SandboxLifetimeScope"/>.
    /// </summary>
    static class EntryInstaller
    {
        public static void Register(IContainerBuilder builder, EntryHudView entryHud)
        {
            // Core read-outs.
            builder.Register<CrewLoadReadouts>(Lifetime.Scoped).As<ICrewLoadReadouts>();
            builder.Register<ShieldCoverReadout>(Lifetime.Scoped).As<IShieldCoverReadout>();

            // Read models, alerts and controls (Spatium.Gameplay).
            builder.Register<EntrySources>(Lifetime.Scoped);
            builder.Register<EntryProgramCues>(Lifetime.Scoped).As<IEntryGuidanceCues>();
            builder.Register<EntryHudModel>(Lifetime.Scoped).AsSelf().As<IEntryHudModel>();
            builder.Register<EntryAlerts>(Lifetime.Scoped);
            builder.Register<TouchdownLimitsReader>(Lifetime.Scoped).As<ITouchdownLimitsReader>();
            builder.Register<VehicleLossAlerts>(Lifetime.Scoped).AsSelf().As<IVehicleLossReadout>();
            builder.Register<EntryControls>(Lifetime.Scoped).As<IEntryPilotCommands, IEntryPilotState, IEntryControlInput>();
            builder.Register<ReturnPlanModel>(Lifetime.Scoped).AsSelf().As<IReturnPlanModel>();
            builder.Register<MapEntryMarkers>(Lifetime.Scoped);
            builder.Register<ParachuteViewFactory>(Lifetime.Scoped).As<IParachuteViewFactory>();
            builder.Register<ParachutesPresenter>(Lifetime.Scoped);

            // View and presenter (Spatium.UI).
            builder.RegisterComponent(entryHud);
            builder.Register<EntryHudPresenter>(Lifetime.Scoped);
            builder.Register<MapNodeEntryPresenter>(Lifetime.Scoped);
            builder.Register<CheckpointAlerts>(Lifetime.Scoped);
            builder.Register<ReturnProposalSources>(Lifetime.Scoped);
            builder.Register<ReturnPlanningCommands>(Lifetime.Scoped).As<IReturnPlanningCommands>();
            builder.Register<OutboundPlanningCommands>(Lifetime.Scoped).As<IOutboundPlanningCommands>();
            builder.Register<MapReturnPresenter>(Lifetime.Scoped);
            builder.Register<SurfaceWindowModel>(Lifetime.Scoped).AsSelf().As<ISurfaceWindowModel>();
            builder.Register<SurfaceWindowPresenter>(Lifetime.Scoped);
            builder.Register<HintSystemsFacts>(Lifetime.Scoped);
            builder.Register<HintSources>(Lifetime.Scoped);
            builder.Register<HintFeed>(Lifetime.Scoped).AsSelf().As<IHintFeed>();
            builder.Register<HintPresenter>(Lifetime.Scoped);
            builder.Register<Spatium.Core.Mission.MissionRecordReader>(Lifetime.Scoped).As<Spatium.Core.Mission.IMissionRecordReader>();
            builder.Register<Spatium.Core.Mission.MissionSummaryRules>(Lifetime.Scoped).As<Spatium.Core.Mission.IMissionSummaryRules>();
            builder.Register<SplashMoment>(Lifetime.Scoped).AsSelf().As<ISplashMoment>();
            builder.Register<MissionSummaryModel>(Lifetime.Scoped).AsSelf().As<IMissionSummaryModel>();
            builder.Register<MissionSystemsSummary>(Lifetime.Scoped).AsSelf().As<IMissionSystemsSummary>();
            builder.Register<MissionSummarySources>(Lifetime.Scoped);
            builder.Register<MissionSummaryPresenter>(Lifetime.Scoped);
            // Gate B8/B9: the vehicle-lost panel and the splashdown moment on the HUD.
            builder.Register<VehicleLostModel>(Lifetime.Scoped).As<IVehicleLostModel>();
            builder.Register<VehicleLostPresenter>(Lifetime.Scoped);
            builder.Register<SplashMomentPresenter>(Lifetime.Scoped);
            builder.Register<Spatium.Gameplay.Session.RevertCommands>(Lifetime.Scoped).As<Spatium.Gameplay.Session.IRevertCommands>();
            builder.Register<Spatium.Gameplay.Session.RevertKeyPresenter>(Lifetime.Scoped);
            builder.Register<CheckpointMenuPresenter>(Lifetime.Scoped);
        }
    }
}
