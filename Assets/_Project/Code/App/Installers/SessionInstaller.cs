using Spatium.Gameplay.Bodies;
using Spatium.Gameplay.Cameras;
using Spatium.Gameplay.Flight;
using Spatium.Gameplay.Session;
using Spatium.Gameplay.Sites;
using Spatium.Gameplay.Sky;
using Spatium.Gameplay.Space;
using Spatium.Gameplay.Ui;
using Spatium.Gameplay.Vehicles;
using Spatium.Services.Input;
using Spatium.Services.Time;
using VContainer;

namespace Spatium.App.Installers
{
    /// <summary>
    /// The session's engine side (S5 T8 split of <see cref="SandboxLifetimeScope"/>, review E8): the input adapter gated by the UI, the
    /// floating origin, the session gate and commands, the part and effect art, the launch facility, the flight controls, warp and focus,
    /// the sky and the vehicles' views. The scene's components and the frame order stay in the scope.
    /// </summary>
    static class SessionInstaller
    {
        public static void Register(IContainerBuilder builder)
        {
            // The Input System adapter, and its keys gated by the UI in one place (a field typing, the flight menu up): every flight,
            // session, camera and planning consumer reads the gated decorator; the pointer is gated per action by the map.
            builder.Register<InputSystemControls>(Lifetime.Scoped).AsSelf().As<IPointerInput>();
            builder.Register(
                resolver =>
                {
                    InputSystemControls controls = resolver.Resolve<InputSystemControls>();
                    return new UiGatedInput(controls, controls, controls, controls, resolver.Resolve<IUiGate>(), resolver.Resolve<IUiKeyboardRelease>(),
                        resolver.Resolve<ITimeProvider>());
                },
                Lifetime.Scoped).As<IFlightInput, ISessionInput, ICameraInput, IPlanningInput>();
            builder.Register<FloatingOrigin>(Lifetime.Scoped).As<IFloatingOrigin, IFloatingOriginControl>();
            builder.Register<SessionGate>(Lifetime.Scoped).As<ISessionGate, ISessionGateControl>();
            builder.Register<SessionCommands>(Lifetime.Scoped).AsSelf().As<ISessionCommands>();

            builder.Register<PartVisualLibrary>(Lifetime.Scoped).AsSelf().As<IPartVisualLibrary>();
            builder.Register<EffectVisualLibrary>(Lifetime.Scoped).AsSelf().As<IEffectVisualLibrary>();
            builder.Register<LaunchFacilitySelection>(Lifetime.Scoped).As<ILaunchFacilitySelection>();
            builder.Register<LaunchSiteViewFactory>(Lifetime.Scoped);
            builder.Register<VehicleViewFactory>(Lifetime.Scoped).As<IVehicleViewFactory>();
            builder.Register<LegPoses>(Lifetime.Scoped).As<ILegPoses>();

            builder.Register<AscentProgramSource>(Lifetime.Scoped).As<IAscentProgramSource>();
            builder.Register<SystemsControls>(Lifetime.Scoped).As<ISystemsControls, ISystemsControlInput>();
            builder.Register<FlightProgramControls>(Lifetime.Scoped);
            builder.Register<FlightControlPresenter>(Lifetime.Scoped).AsSelf().As<IFlightControlState, IFlightCommands, IAutopilot>();
            builder.Register<WarpPresenter>(Lifetime.Scoped).AsSelf().As<IWarpCommands, IWarpLadder>();
            builder.Register<FocusPresenter>(Lifetime.Scoped).AsSelf().As<ICameraFocus, IOriginShift>();
            builder.Register<AtmosphereAirSource>(Lifetime.Scoped).As<IAirFractionSource>();
            builder.Register<VehicleEnvironment>(Lifetime.Scoped).As<IVehicleEnvironment>();
            builder.Register<LaunchSiteFrame>(Lifetime.Scoped).As<ILaunchSiteFrame>();
            builder.Register<LaunchSitePresenter>(Lifetime.Scoped);
            builder.Register<SkyPresenter>(Lifetime.Scoped).AsSelf().As<ISkyPlanet>();
            builder.Register<SunShadowPresenter>(Lifetime.Scoped);
            builder.Register<VehiclesPresenter>(Lifetime.Scoped).AsSelf().As<IVehicleViewReader, IVehicleViewLookup, IVehicleExhaustReader>();
            builder.Register<TerrainStreamingPresenter>(Lifetime.Scoped);
        }
    }
}
