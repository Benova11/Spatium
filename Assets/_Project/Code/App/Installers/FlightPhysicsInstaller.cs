using Spatium.Core.Aerodynamics;
using Spatium.Core.Atmosphere;
using Spatium.Core.Flight;
using Spatium.Core.Propulsion;
using Spatium.Core.Planning;
using Spatium.Core.Recovery;
using Spatium.Core.Thermal;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Session;
using VContainer;

namespace Spatium.App.Installers
{
    /// <summary>
    /// Flight physics in Core (S5 T8 split of <see cref="SandboxLifetimeScope"/>, review E8): the attitude controller and its actuators, the
    /// atmosphere and the flight conditions, aerodynamics, the entry read-outs and prediction, parachutes, heating and part loss — with their
    /// step phases. Every tunable is mapped from the simulation settings asset (one home, rules §9); the phase order is the scope's.
    /// </summary>
    static class FlightPhysicsInstaller
    {
        public static void Register(IContainerBuilder builder, SimulationSettingsAsset simulation)
        {
            // Attitude (S5 T2: slew and acceleration limits, stage-level thrusters).
            builder.RegisterInstance(simulation.ToAttitudeControllerSettings());
            builder.Register<AttitudeSlewLimiter>(Lifetime.Scoped).As<IAttitudeSlewLimiter>();
            builder.Register<AttitudeController>(Lifetime.Scoped).As<IAttitudeController>();
            builder.Register<AttitudeTargetTable>(Lifetime.Scoped).As<IAttitudeTargetTable>();
            builder.Register<TorqueActuators>(Lifetime.Scoped).As<ITorqueActuators>();

            // The air and what it does (S2, S5 T3).
            builder.Register<LayeredAtmosphereModel>(Lifetime.Scoped).As<IAtmosphereModel>();
            builder.Register<AtmosphericAmbient>(Lifetime.Scoped).As<IAmbientConditions>();
            builder.Register<FlightConditionsCalculator>(Lifetime.Scoped).As<IFlightConditions>();
            builder.Register<StackShadowing>(Lifetime.Scoped).As<IStackShadowing>();
            builder.Register<HeatShieldWake>(Lifetime.Scoped).As<IHeatShieldWake>();
            builder.Register<EntryFitRule>(Lifetime.Scoped).As<IEntryCorridorRule>();
            builder.Register<EntryPredictor>(Lifetime.Scoped).As<IEntryPredictor>();
            builder.Register<ParachuteReadouts>(Lifetime.Scoped).As<IParachuteReadouts>();
            builder.Register<EntryReadouts>(Lifetime.Scoped).As<IEntryReadouts>();
            builder.Register<AerodynamicsPhase>(Lifetime.Scoped);
            builder.Register<ParachutePhase>(Lifetime.Scoped);

            // Heating, ablation and the parts it costs (S5 T3, T9).
            builder.Register<PartLoss>(Lifetime.Scoped).As<IPartLoss>();
            builder.RegisterInstance(simulation.ToThermalSettings());
            builder.Register<StagnationHeating>(Lifetime.Scoped).As<IStagnationHeating>();
            builder.Register<ThermalPhase>(Lifetime.Scoped);
        }
    }
}
