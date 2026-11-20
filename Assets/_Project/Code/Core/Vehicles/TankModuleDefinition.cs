namespace Spatium.Core.Vehicles
{
    /// <summary>A tank of one resource. A part may carry several (e.g. a common-bulkhead LOX/RP-1 tank). Starts full.</summary>
    public sealed class TankModuleDefinition : IPartModuleDefinition
    {
        public TankModuleDefinition(ResourceId resource, double capacity)
        {
            Resource = resource;
            Capacity = capacity;
        }

        public ResourceId Resource { get; }

        /// <summary>Capacity, kg.</summary>
        public double Capacity { get; }

        public IPartModuleState CreateState() => new TankModuleState(Capacity);
    }
}
