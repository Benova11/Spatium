using System;
using Spatium.Core.Vehicles;

namespace Spatium.Gameplay.Vehicles.Data
{
    /// <summary>A tank module (authoring form): one resource, its capacity, kg, and the ullage pressure it is held at, Pa.</summary>
    [Serializable]
    public sealed class TankModuleData : PartModuleData
    {
        public string resource;
        public double capacity;

        [UnityEngine.Tooltip("Gauge pressure the tank is held at, Pa (0: unpressurised). Stiffens and preloads the part's barrel.")]
        public double ullagePressure = TankModuleDefinition.DefaultUllagePressure;

        public override IPartModuleDefinition ToDefinition() => new TankModuleDefinition(new ResourceId(resource), capacity, ullagePressure);
    }
}
