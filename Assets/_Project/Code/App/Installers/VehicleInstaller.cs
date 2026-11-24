using Spatium.Core.Flight;
using Spatium.Core.Gravity;
using Spatium.Core.Propulsion;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Flight;
using VContainer;

namespace Spatium.App.Installers
{
    /// <summary>
    /// The vehicle in Core (S5 T8 split of <see cref="SandboxLifetimeScope"/>, review E8): mass properties, topology, propellant, separation and
    /// staging with its rules (UX return-and-entry §3), the factory and the telemetry, the pilot's input buffer, and the phases that step a
    /// vehicle's guidance, control, propulsion, gravity and integration. Their place in the step is written out in the scope.
    /// </summary>
    static class VehicleInstaller
    {
        public static void Register(IContainerBuilder builder, FlightControlSettings flight)
        {
            builder.Register<MassPropertiesCalculator>(Lifetime.Scoped).As<IMassProperties, IMassPropertiesRecorder, IPartMassDistribution>();
            builder.Register<VehicleTopology>(Lifetime.Scoped).As<IVehicleTopology>();
            builder.Register<PropellantSource>(Lifetime.Scoped).As<IPropellantSource>();
            builder.Register<StatePointRecentring>(Lifetime.Scoped).As<IStatePointRecentring>();
            builder.Register<SeparationService>(Lifetime.Scoped).As<ISeparationService>();
            builder.Register<StagingService>(Lifetime.Scoped).As<IStagingService>();
            // The staging rules (UX return-and-entry §3): the Control phase applies them, the HUD reads the next request from them.
            builder.RegisterInstance(flight.Staging);
            builder.Register<DepartingStage>(Lifetime.Scoped).As<IDepartingStage>();
            builder.Register<StagingRules>(Lifetime.Scoped).As<IStagingRules, IStagingReadout>();
            builder.Register<StageRoles>(Lifetime.Scoped).As<IStageRoles>();
            builder.Register<VehicleFactory>(Lifetime.Scoped).As<IVehicleFactory>();
            builder.Register<VehicleTelemetry>(Lifetime.Scoped).As<IVehicleTelemetry>();
            builder.Register<VehicleModuleQuery>(Lifetime.Scoped).As<IVehicleModuleQuery>();
            builder.Register<ControlInputBuffer>(Lifetime.Scoped).AsSelf().As<IControlInputBuffer>();

            builder.Register<GuidancePhase>(Lifetime.Scoped);
            builder.Register<ControlPhase>(Lifetime.Scoped);
            builder.Register<PropulsionPhase>(Lifetime.Scoped);
            builder.Register<GravityPhase>(Lifetime.Scoped);
            builder.Register<IntegrationPhase>(Lifetime.Scoped);
        }
    }
}
