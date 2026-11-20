using System;
using System.Collections.Generic;
using Spatium.Core.Math;
using Spatium.Core.Vehicles;

namespace Spatium.Gameplay.Vehicles.Data
{
    /// <summary>An engine module (authoring form): thrust in N, Isp in s, gimbal range in degrees, spool time in s.</summary>
    [Serializable]
    public sealed class EngineModuleData : PartModuleData
    {
        public double vacuumThrust;
        public double vacuumIsp;
        public double seaLevelIsp;
        public double minThrottle = 0.4;
        public List<PropellantRatioData> propellants = new List<PropellantRatioData>();
        public double gimbalRangeDegrees = 5;
        public int restarts = -1;
        public double spoolTime = 1.5;

        public override IPartModuleDefinition ToDefinition()
        {
            var ratios = new List<PropellantRatio>(propellants.Count);
            for (int i = 0; i < propellants.Count; i++)
            {
                ratios.Add(new PropellantRatio(new ResourceId(propellants[i].resource), propellants[i].massFraction));
            }

            return new EngineModuleDefinition(vacuumThrust, vacuumIsp, seaLevelIsp, minThrottle, ratios,
                gimbalRangeDegrees * MathD.DegreesToRadians, restarts, spoolTime);
        }
    }
}
