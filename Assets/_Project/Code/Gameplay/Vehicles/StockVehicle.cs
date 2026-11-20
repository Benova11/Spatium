using Spatium.Core.Vehicles;
using Spatium.Gameplay.Flight;

namespace Spatium.Gameplay.Vehicles
{
    /// <summary>A stock vehicle in its Core form: id, display name, blueprint and its own ascent program. Immutable.</summary>
    public sealed class StockVehicle
    {
        public StockVehicle(string id, string name, VehicleBlueprint blueprint, VehicleAscentProgram ascentProgram)
        {
            Id = id;
            Name = name;
            Blueprint = blueprint;
            AscentProgram = ascentProgram ?? VehicleAscentProgram.Defaults;
        }

        public string Id { get; }

        public string Name { get; }

        public VehicleBlueprint Blueprint { get; }

        /// <summary>The vehicle's own ascent program (from its asset).</summary>
        public VehicleAscentProgram AscentProgram { get; }
    }
}
