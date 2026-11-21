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

        /// <summary>
        /// How far this engine's plume opens in vacuum (the plume shader's expansion; 0 = its class's: a booster's or a vacuum
        /// engine's). A low-expansion nozzle firing in vacuum is under-expanded: its exhaust balloons out wide.
        /// </summary>
        public double plumeVacuumExpansion;

        /// <summary>The plume's brightness in vacuum relative to its sea-level brightness (0 = its class's).</summary>
        public double plumeVacuumIntensity;

        /// <summary>
        /// The one rule for "is this a booster?": an engine whose sea-level Isp is at least this fraction of its vacuum Isp
        /// is a sea-level engine (a booster); below it, a vacuum engine. Its plume and its sound follow the answer.
        /// </summary>
        public const double SeaLevelEngineMinIspRatio = 0.5;

        /// <summary>True for an engine built to burn at sea level (see <see cref="SeaLevelEngineMinIspRatio"/>).</summary>
        public bool IsSeaLevelEngine => seaLevelIsp >= vacuumIsp * SeaLevelEngineMinIspRatio;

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
