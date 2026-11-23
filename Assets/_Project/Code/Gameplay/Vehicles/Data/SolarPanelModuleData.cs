using System;
using Spatium.Core.Math;
using Spatium.Core.Vehicles;

namespace Spatium.Gameplay.Vehicles.Data
{
    /// <summary>
    /// A solar wing (authoring form of <see cref="SolarPanelModuleDefinition"/>; M6 brief §1): cell area, m²; cells × packing efficiency; the
    /// one-axis tracker's boom axis in the part frame; deploy time, s; the deployed load limit in g₀.
    /// </summary>
    [Serializable]
    public sealed class SolarPanelModuleData : PartModuleData
    {
        public double area = 6.0;
        public double efficiency = 0.255;
        public double boomX = 1, boomY, boomZ;
        public double deployTime = 30;
        public double loadLimitG = 0.5;

        public override IPartModuleDefinition ToDefinition() =>
            new SolarPanelModuleDefinition(area, efficiency, new Vector3d(boomX, boomY, boomZ), deployTime, loadLimitG * PhysicalConstants.StandardGravity);
    }
}
