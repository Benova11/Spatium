using Spatium.Core.Vehicles;

namespace Spatium.Gameplay.Vehicles
{
    /// <summary>A stock vehicle in its Core form: id, display name and blueprint. Immutable.</summary>
    public sealed class StockVehicle
    {
        public StockVehicle(string id, string name, VehicleBlueprint blueprint)
        {
            Id = id;
            Name = name;
            Blueprint = blueprint;
        }

        public string Id { get; }

        public string Name { get; }

        public VehicleBlueprint Blueprint { get; }
    }
}
