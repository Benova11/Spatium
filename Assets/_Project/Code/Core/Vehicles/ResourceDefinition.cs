namespace Spatium.Core.Vehicles
{
    /// <summary>An immutable resource definition (mapped from its asset on the engine side).</summary>
    public sealed class ResourceDefinition
    {
        public ResourceDefinition(ResourceId id, string name, double density)
        {
            Id = id;
            Name = name;
            Density = density;
        }

        public ResourceId Id { get; }
        public string Name { get; }

        /// <summary>Density, kg/m³ (tank volume ↔ mass at the UI edge); 0 for massless resources (charge).</summary>
        public double Density { get; }
    }
}
