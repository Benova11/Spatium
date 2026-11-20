using System.Collections.Generic;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Simulation
{
    /// <summary>The read-only view over the session's <see cref="UniverseState"/>.</summary>
    public sealed class UniverseReader : IUniverseReader
    {
        readonly UniverseState _universe;

        public UniverseReader(UniverseState universe)
        {
            _universe = universe;
        }

        public double Time => _universe.Time;

        public IReadOnlyList<IVehicleReader> Vehicles => _universe.Vehicles;

        public VehicleId ActiveVehicleId => _universe.ActiveVehicleId;

        public bool TryGetActiveVehicle(out IVehicleReader vehicle) => TryGetVehicle(_universe.ActiveVehicleId, out vehicle);

        public bool TryGetVehicle(VehicleId id, out IVehicleReader vehicle)
        {
            bool found = _universe.TryGetVehicle(id, out VehicleState state);
            vehicle = state;
            return found;
        }
    }
}
