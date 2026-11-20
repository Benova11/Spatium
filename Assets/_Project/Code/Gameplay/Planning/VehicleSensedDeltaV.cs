using Spatium.Core.Math;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;

namespace Spatium.Gameplay.Planning
{
    /// <summary>
    /// <see cref="ISensedDeltaVSource"/> over Core's accelerometer integral (<see cref="IVehicleReader.SensedDeltaV"/>: the proper
    /// acceleration summed by the integration phase — thrust, and drag in air; never gravity). Read through the universe reader;
    /// a vehicle that no longer exists is not sensed.
    /// </summary>
    public sealed class VehicleSensedDeltaV : ISensedDeltaVSource
    {
        readonly IUniverseReader _universe;

        public VehicleSensedDeltaV(IUniverseReader universe)
        {
            _universe = universe;
        }

        public bool TryGetSensedDeltaV(VehicleId vehicle, out Vector3d sensed)
        {
            if (_universe.TryGetVehicle(vehicle, out IVehicleReader reader))
            {
                sensed = reader.SensedDeltaV;
                return true;
            }

            sensed = Vector3d.Zero;
            return false;
        }
    }
}
