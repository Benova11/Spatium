namespace Spatium.Core.Vehicles
{
    /// <summary>
    /// A store of one life-support consumable (oxygen, water, food, LiOH; M6 brief §2). Consumed mass stays on board as waste (no venting;
    /// &lt; 0.1 % of the return stage's Δv), so a store does not change the vehicle's mass: its full load is in the part's dry mass, and
    /// its state is a <see cref="StoreModuleState"/>, not a tank. Starts full.
    /// </summary>
    public sealed class ConsumableStoreModuleDefinition : IPartModuleDefinition
    {
        public ConsumableStoreModuleDefinition(ResourceId resource, double capacity, SupplyOrder order)
        {
            Resource = resource;
            Capacity = System.Math.Max(0, capacity);
            Order = order;
        }

        public ResourceId Resource { get; }

        /// <summary>Capacity, kg.</summary>
        public double Capacity { get; }

        public SupplyOrder Order { get; }

        public IPartModuleState CreateState() => new StoreModuleState(Capacity);
    }
}
