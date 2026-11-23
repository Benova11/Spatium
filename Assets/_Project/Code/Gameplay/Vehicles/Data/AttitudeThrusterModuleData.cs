using System;
using System.Collections.Generic;
using Spatium.Core.Vehicles;

namespace Spatium.Gameplay.Vehicles.Data
{
    /// <summary>
    /// Attitude-control thrusters (authoring form of <see cref="AttitudeThrusterModuleDefinition"/>): thruster blocks round a ring on the part's
    /// axis, each with an along-axis and an across pair; nozzle thrust, N; ring radius and height in the part frame, m. A single block on its own
    /// part (an RCS quad) is one block of radius 0 at height 0. The torque comes from this geometry about the vehicle's centre of mass. M6: what
    /// they burn — steady and pulsed I_sp (s), the minimum pulse (s), the propellants by mass fraction drawn from the host's tanks (their own
    /// part's, else the parent's), and whether the host is a sealed reserve (the capsule). No propellants: free torque (a stand-in).
    /// </summary>
    [Serializable]
    public sealed class AttitudeThrusterModuleData : PartModuleData
    {
        public int blocks = 4;
        public double thrustPerNozzle;
        public double ringRadius;
        public double ringHeight;
        public double isp = 285;
        public double pulsedIsp = 200;
        public double minimumPulse = 0.030;
        public List<PropellantRatioData> propellants = new List<PropellantRatioData>();
        public SupplyOrder supply = SupplyOrder.Primary;

        public override IPartModuleDefinition ToDefinition()
        {
            var ratios = new List<PropellantRatio>(propellants.Count);
            for (int i = 0; i < propellants.Count; i++)
            {
                ratios.Add(new PropellantRatio(new ResourceId(propellants[i].resource), propellants[i].massFraction));
            }

            return new AttitudeThrusterModuleDefinition(blocks, thrustPerNozzle, ringRadius, ringHeight, new RcsPropulsion(isp, pulsedIsp, minimumPulse, ratios, supply));
        }
    }
}
