using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;

namespace Spatium.Core.VehicleSystems
{
    /// <summary>The reference <see cref="IRailsEvents"/>: the warp schedules and the vehicle systems.</summary>
    public sealed class RailsEvents : IRailsEvents
    {
        readonly IWarpEventSchedule _schedule;
        readonly IVehicleSystems _systems;

        public RailsEvents(IWarpEventSchedule schedule, IVehicleSystems systems)
        {
            _schedule = schedule;
            _systems = systems;
        }

        public bool TryGetNextStop(UniverseState universe, double horizon, out double time)
        {
            double now = universe.Time;
            time = double.PositiveInfinity;
            if (_schedule.TryGetNextEvent(now, out double scheduled))
            {
                time = scheduled;
            }

            if (universe.TryGetVehicle(universe.ActiveVehicleId, out VehicleState active) &&
                _systems.NextStop(active, now, System.Math.Min(horizon, time - now), out SystemStop stop) && stop.Time < time)
            {
                time = stop.Time;
            }

            return !double.IsPositiveInfinity(time);
        }

        public void Advance(UniverseState universe, in StepContext context)
        {
            for (int i = 0; i < universe.Vehicles.Count; i++)
            {
                _systems.Advance(universe.Vehicles[i], context.Time, context.DeltaTime);
            }
        }
    }
}
