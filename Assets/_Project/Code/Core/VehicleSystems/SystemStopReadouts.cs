using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;

namespace Spatium.Core.VehicleSystems
{
    /// <summary>
    /// The next resource warp stop of a vehicle as the HUD reads it (UX living-vehicle §3 the <c>stop:</c> clause, §7 the reason under the ladder,
    /// <c>;</c> to a resource stop): <see cref="IVehicleSystems.NextStop"/> over the read-out horizon, by id.
    /// </summary>
    public interface ISystemStopReadouts
    {
        /// <summary>The first warp stop of <paramref name="vehicle"/> after now within the read-out horizon; false when none.</summary>
        bool TryGetNextStop(VehicleId vehicle, out SystemStop stop);
    }

    /// <summary>The reference <see cref="ISystemStopReadouts"/> (the forecast walk on a copy: not for every frame — the UI caches it).</summary>
    public sealed class SystemStopReadouts : ISystemStopReadouts
    {
        readonly UniverseState _universe;
        readonly IVehicleSystems _systems;
        readonly SystemsForecastSettings _search;

        public SystemStopReadouts(UniverseState universe, IVehicleSystems systems, SystemsForecastSettings search)
        {
            _universe = universe;
            _systems = systems;
            _search = search;
        }

        public bool TryGetNextStop(VehicleId id, out SystemStop stop)
        {
            stop = default;
            return _universe.TryGetVehicle(id, out VehicleState vehicle) && vehicle.Situation != Situation.Destroyed && vehicle.Situation != Situation.Prelaunch
                   && _systems.NextStop(vehicle, _universe.Time, _search.ReadoutHorizon, out stop);
        }
    }
}
