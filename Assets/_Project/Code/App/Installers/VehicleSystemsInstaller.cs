using Spatium.Core.Comms;
using Spatium.Core.Flight;
using Spatium.Core.LifeSupport;
using Spatium.Core.Power;
using Spatium.Core.Simulation;
using Spatium.Core.VehicleSystems;
using Spatium.Gameplay.Session;
using VContainer;

namespace Spatium.App.Installers
{
    /// <summary>
    /// The living vehicle in Core (S6 T4; M6 brief): power, life support, attitude propellant and communications as closed-form rules in one
    /// table, advanced by their phase and by the rails jump (<see cref="IRailsEvents"/>), with their read-outs, the bus every powered system
    /// consults, the thruster supply, the mechanisms (legs, wings, antenna) and the appendage loads. Tunables from the simulation settings asset
    /// (one home); the phase's place in the step is the scope's.
    /// </summary>
    static class VehicleSystemsInstaller
    {
        public static void Register(IContainerBuilder builder, SimulationSettingsAsset simulation)
        {
            VehicleSystemsSettingsData data = simulation.VehicleSystems;
            builder.RegisterInstance(data.ToPowerSettings());
            builder.RegisterInstance(data.ToLifeSupportSettings());
            builder.RegisterInstance(data.ToCommsSettings());
            builder.RegisterInstance(data.ToAttitudePropellantSettings());
            builder.RegisterInstance(data.ToForecastSettings());

            builder.Register<VehiclePower>(Lifetime.Scoped).As<IVehiclePower>();
            builder.Register<VehicleSystemEventLog>(Lifetime.Scoped).As<ISystemEventLog>();
            builder.Register<ThrusterSupply>(Lifetime.Scoped).As<IThrusterSupply>();
            builder.Register<AttitudeControl>(Lifetime.Scoped).As<IAttitudeControl>();
            builder.Register<VehicleMechanisms>(Lifetime.Scoped).As<IVehicleMechanisms>();
            builder.Register<AppendageLoads>(Lifetime.Scoped).As<IAppendageLoads>();
            builder.Register<VehiclePaths>(Lifetime.Scoped).As<IVehiclePaths>();
            builder.Register<Sunlight>(Lifetime.Scoped).As<ISunlight>();

            // The models (one home each: rules, read-outs and the assembly analysis share them).
            builder.Register<LoadConditions>(Lifetime.Scoped);
            builder.Register<PowerModel>(Lifetime.Scoped).As<IPowerModel>();
            builder.Register<LifeSupportModel>(Lifetime.Scoped);
            builder.Register<LinkModel>(Lifetime.Scoped).As<ILinkModel>();

            // The rules, in their table's order: power (the bus) first, then what it feeds.
            builder.Register<PowerRule>(Lifetime.Scoped);
            builder.Register<LifeSupportRule>(Lifetime.Scoped);
            builder.Register<AttitudeHoldRule>(Lifetime.Scoped);
            builder.Register<CommsRule>(Lifetime.Scoped);
            builder.Register<MechanismsRule>(Lifetime.Scoped);
            builder.Register<DeadBandLatchRule>(Lifetime.Scoped);
            // The table (advanced in reverse over each segment, so the mechanisms act at its start and power, which the others read, last).
            builder.Register(resolver => new VehicleSystemRules(resolver.Resolve<PowerRule>(), resolver.Resolve<LifeSupportRule>(), resolver.Resolve<AttitudeHoldRule>(),
                resolver.Resolve<CommsRule>(), resolver.Resolve<MechanismsRule>(), resolver.Resolve<DeadBandLatchRule>()), Lifetime.Scoped);
            builder.Register<VehicleSystems>(Lifetime.Scoped).As<IVehicleSystems>();
            builder.Register<VehicleSystemsPhase>(Lifetime.Scoped);

            // The read-outs for the HUD, the map and the cockpit (UX living-vehicle §15).
            builder.Register<PowerReadouts>(Lifetime.Scoped).As<IPowerReadouts>();
            builder.Register<LifeSupportReadouts>(Lifetime.Scoped).As<ILifeSupportReadouts>();
            builder.Register<CommsReadouts>(Lifetime.Scoped).As<ICommsReadouts>();
            builder.Register<AttitudePropellantReadouts>(Lifetime.Scoped).As<IAttitudePropellantReadouts>();
            builder.Register<SystemStopReadouts>(Lifetime.Scoped).As<ISystemStopReadouts>();
            builder.Register<AppendageReadouts>(Lifetime.Scoped).As<IAppendageReadouts>();
            builder.Register<SeparationPowerReadouts>(Lifetime.Scoped).As<ISeparationPowerReadouts>();
            builder.Register<Spatium.Core.Vehicles.PartStages>(Lifetime.Scoped).As<Spatium.Core.Vehicles.IPartStages>();
            builder.Register<Spatium.Core.Vehicles.PartStageReadouts>(Lifetime.Scoped).As<Spatium.Core.Vehicles.IPartStageReadouts>();
            // The map's shadow and LOS rails along predicted patches (UX §3).
            builder.Register<PathSystemsSpans>(Lifetime.Scoped).As<IPathSystemsSpans>();
            builder.Register<Spatium.Core.Mission.MissionSystemsRecorderPhase>(Lifetime.Scoped);
        }
    }
}
