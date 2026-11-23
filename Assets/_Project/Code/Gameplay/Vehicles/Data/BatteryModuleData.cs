using System;
using Spatium.Core.Vehicles;

namespace Spatium.Gameplay.Vehicles.Data
{
    /// <summary>A battery (authoring form of <see cref="BatteryModuleDefinition"/>; M6 brief §1): capacity, kWh; largest charge rate, W.</summary>
    [Serializable]
    public sealed class BatteryModuleData : PartModuleData
    {
        public double capacityKilowattHours;
        public double maxPower;

        public override IPartModuleDefinition ToDefinition() => new BatteryModuleDefinition(capacityKilowattHours * 3.6e6, maxPower);
    }
}
