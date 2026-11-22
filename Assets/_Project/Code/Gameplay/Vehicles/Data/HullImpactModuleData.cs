using System;
using Spatium.Core.Vehicles;

namespace Spatium.Gameplay.Vehicles.Data
{
    /// <summary>
    /// A hull built to come down on it (authoring form; M5 brief §G): its touchdown limits, m/s — on land (and the pad) hard above and
    /// destroyed above, on water the same. A vehicle without one takes the contact settings' defaults.
    /// </summary>
    [Serializable]
    public sealed class HullImpactModuleData : PartModuleData
    {
        public double landHardSpeed;
        public double landDestructionSpeed;
        public double waterHardSpeed;
        public double waterDestructionSpeed;

        public override IPartModuleDefinition ToDefinition() =>
            new HullImpactModuleDefinition(landHardSpeed, landDestructionSpeed, waterHardSpeed, waterDestructionSpeed);
    }
}
