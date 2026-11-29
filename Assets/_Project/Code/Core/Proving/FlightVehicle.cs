using System;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Proving
{
    /// <summary>A vehicle as one flight flies it (immutable): its blueprint and the part catalogue its parts come from (read-only, shareable across threads).</summary>
    public sealed class FlightVehicle
    {
        public FlightVehicle(PartCatalog parts, VehicleBlueprint blueprint)
        {
            Parts = parts ?? throw new ArgumentNullException(nameof(parts));
            Blueprint = blueprint ?? throw new ArgumentNullException(nameof(blueprint));
        }

        public PartCatalog Parts { get; }
        public VehicleBlueprint Blueprint { get; }
    }
}
