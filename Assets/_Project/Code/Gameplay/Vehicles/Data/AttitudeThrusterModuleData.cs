using System;
using Spatium.Core.Vehicles;

namespace Spatium.Gameplay.Vehicles.Data
{
    /// <summary>
    /// Attitude-control thrusters (authoring form of <see cref="AttitudeThrusterModuleDefinition"/>): thruster blocks round a ring
    /// on the part's axis, each with an along-axis and an across pair; nozzle thrust, N; ring radius and height in the part frame,
    /// m. A single block on its own part (an RCS quad) is one block of radius 0 at height 0. The torque comes from this geometry
    /// about the vehicle's centre of mass; the thrusters burn no propellant yet (RCS propellant is a later module).
    /// </summary>
    [Serializable]
    public sealed class AttitudeThrusterModuleData : PartModuleData
    {
        public int blocks = 4;
        public double thrustPerNozzle;
        public double ringRadius;
        public double ringHeight;

        public override IPartModuleDefinition ToDefinition() => new AttitudeThrusterModuleDefinition(blocks, thrustPerNozzle, ringRadius, ringHeight);
    }
}
