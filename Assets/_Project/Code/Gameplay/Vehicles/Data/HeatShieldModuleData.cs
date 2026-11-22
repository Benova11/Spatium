using System;
using Spatium.Core.Vehicles;

namespace Spatium.Gameplay.Vehicles.Data
{
    /// <summary>
    /// An ablative heat shield (authoring form; M5 brief §E): the ablator resource (a tank on the same part), the surface limit, K, the
    /// effective heat of ablation, J/kg, the emissivity, the mean/stagnation flux factor, the wetted/base area factor, the ablator at which
    /// it burns through, kg, and how long it tolerates an over-limit flux, s. The nose radius is the part's aero data.
    /// </summary>
    [Serializable]
    public sealed class HeatShieldModuleData : PartModuleData
    {
        public string ablator = "ablator";
        public double maxTemperature = 3300;
        public double ablationHeat = 3e7;
        public double emissivity = HeatShieldModuleDefinition.DefaultEmissivity;
        public double meanToStagnation = HeatShieldModuleDefinition.DefaultMeanToStagnation;
        public double wettedAreaFactor = HeatShieldModuleDefinition.DefaultWettedAreaFactor;
        public double minimumAblator;
        public double overLimitTolerance = HeatShieldModuleDefinition.DefaultOverLimitTolerance;

        public override IPartModuleDefinition ToDefinition() =>
            new HeatShieldModuleDefinition(new ResourceId(ablator), maxTemperature, ablationHeat, emissivity, meanToStagnation, wettedAreaFactor,
                minimumAblator, overLimitTolerance);
    }
}
