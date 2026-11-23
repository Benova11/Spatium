using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;

namespace Spatium.Core.VehicleSystems
{
    /// <summary>
    /// The vehicle systems in a fixed step (early in the order, before Guidance and Control, so the bus and the propellant they consult
    /// are this step's): appendages over their load limit are torn off (<see cref="IAppendageLoads"/>), then every vehicle's rules advance
    /// over the step — the very <see cref="IVehicleSystems.Advance"/> a rails jump calls over its span. No step limit: every rule is
    /// piecewise-constant-rate (brief §9 numerics).
    /// </summary>
    public sealed class VehicleSystemsPhase : ISimulationPhase
    {
        readonly IVehicleSystems _systems;
        readonly IAppendageLoads _loads;

        public VehicleSystemsPhase(IVehicleSystems systems, IAppendageLoads loads)
        {
            _systems = systems;
            _loads = loads;
        }

        public double MaxStep => double.PositiveInfinity;

        public void Step(UniverseState universe, in StepContext context)
        {
            int count = universe.Vehicles.Count;
            for (int i = 0; i < count; i++)
            {
                _loads.Check(universe, universe.Vehicles[i], context.Time);
            }

            count = universe.Vehicles.Count;
            for (int i = 0; i < count; i++)
            {
                _systems.Advance(universe.Vehicles[i], context.Time, context.DeltaTime);
            }
        }
    }
}
