using System;
using Spatium.Core.Vehicles;

namespace Spatium.Gameplay.Vehicles.Data
{
    /// <summary>A tank module (authoring form): one resource and its capacity, kg.</summary>
    [Serializable]
    public sealed class TankModuleData : PartModuleData
    {
        public string resource;
        public double capacity;

        public override IPartModuleDefinition ToDefinition() => new TankModuleDefinition(new ResourceId(resource), capacity);
    }
}
