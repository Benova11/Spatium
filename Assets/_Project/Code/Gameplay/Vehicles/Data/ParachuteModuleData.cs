using System;
using Spatium.Core.Math;
using Spatium.Core.Vehicles;

namespace Spatium.Gameplay.Vehicles.Data
{
    /// <summary>
    /// One parachute set (authoring form; M5 brief §F): its name and deployment order, canopy count, C_D·S per canopy, m², nominal
    /// diameter D₀, m, fill constant n (t_f = n·D₀/v), reefing (fraction of the full area for a time, s), deploy limits (q, Pa; Mach;
    /// altitude band, m), the barometric rule's altitude, m, and the riser attach point, m, part frame.
    /// </summary>
    [Serializable]
    public sealed class ParachuteModuleData : PartModuleData
    {
        public string setName = "Main";
        public int order;
        public int canopies = 1;
        public double dragAreaPerCanopy;
        public double nominalDiameter;
        public double fillConstant = 8;
        public double reefFraction = 1;
        public double reefDuration;
        public double maxDynamicPressure;
        public double maxMach;
        public double minAltitude;
        public double maxAltitude;
        public double autoDeployAltitude;
        public double attachX;
        public double attachY;
        public double attachZ;

        public override IPartModuleDefinition ToDefinition() =>
            new ParachuteModuleDefinition(setName, order, canopies, dragAreaPerCanopy, nominalDiameter, fillConstant, reefFraction, reefDuration,
                new ParachuteDeployLimits(maxDynamicPressure, maxMach, minAltitude, maxAltitude), autoDeployAltitude, new Vector3d(attachX, attachY, attachZ));
    }
}
