using System.Collections.Generic;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Simulation
{
    /// <summary>Read-only view of the universe for views, UI and the engine side (continuous data; events go through the sink).</summary>
    public interface IUniverseReader
    {
        /// <summary>Simulation time, s since J2000.</summary>
        double Time { get; }

        /// <summary>Every vehicle, in creation order. The list is live: read it each frame, don't keep it.</summary>
        IReadOnlyList<IVehicleReader> Vehicles { get; }

        /// <summary>The active vehicle's id; <see cref="VehicleId.None"/> for none.</summary>
        VehicleId ActiveVehicleId { get; }

        /// <summary>The active vehicle, if there is one.</summary>
        bool TryGetActiveVehicle(out IVehicleReader vehicle);

        /// <summary>A vehicle by id, if it exists.</summary>
        bool TryGetVehicle(VehicleId id, out IVehicleReader vehicle);
    }
}
