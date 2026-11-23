using System;
using Spatium.Core.Vehicles;

namespace Spatium.Gameplay.Vehicles.Data
{
    /// <summary>
    /// A life-support store (authoring form of <see cref="ConsumableStoreModuleDefinition"/>; M6 brief §2): the resource (oxygen, water, food,
    /// lioh), its capacity, kg (in the part's dry mass: used mass is kept as waste), and its order (primary; a reserve opens when the primary is empty).
    /// </summary>
    [Serializable]
    public sealed class ConsumableStoreModuleData : PartModuleData
    {
        public string resource;
        public double capacity;
        public SupplyOrder supply = SupplyOrder.Primary;

        public override IPartModuleDefinition ToDefinition() => new ConsumableStoreModuleDefinition(new ResourceId(resource), capacity, supply);
    }
}
