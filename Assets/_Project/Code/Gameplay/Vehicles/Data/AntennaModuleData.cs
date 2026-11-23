using System;
using Spatium.Core.Math;
using Spatium.Core.Vehicles;

namespace Spatium.Gameplay.Vehicles.Data
{
    /// <summary>
    /// An antenna (authoring form of <see cref="AntennaModuleDefinition"/>; M6 brief §3): carrier, Hz; RF power, W; dish diameter, m (0: omni)
    /// and aperture efficiency; field-of-regard half-angle, degrees (180: all round) about the mount normal (part frame); deploy time, s (0:
    /// fixed); deployed load limit in g₀ (0: none). Its DC draw is the part's electrical load entry.
    /// </summary>
    [Serializable]
    public sealed class AntennaModuleData : PartModuleData
    {
        public double frequency = 2.2e9;
        public double transmitPower;
        public double apertureDiameter;
        public double apertureEfficiency;
        public double fieldOfRegardDegrees = 180;
        public double normalX = 1, normalY, normalZ;
        public double deployTime;
        public double loadLimitG;

        public override IPartModuleDefinition ToDefinition() =>
            new AntennaModuleDefinition(frequency, transmitPower, apertureDiameter, apertureEfficiency, fieldOfRegardDegrees * MathD.DegreesToRadians,
                new Vector3d(normalX, normalY, normalZ), deployTime, loadLimitG * PhysicalConstants.StandardGravity);
    }
}
