using System;
using Spatium.Core.Vehicles;

namespace Spatium.Gameplay.Vehicles.Data
{
    /// <summary>
    /// A crew cabin's life support (authoring form of <see cref="LifeSupportModuleDefinition"/>; M6 brief §2, NASA BVAD 2018 nominal): free volume,
    /// m³; temperature, K; per crew member and day, kg: O₂ from the supply (metabolic + leak allowance), O₂ breathed, CO₂ produced, water, food;
    /// LiOH (incl. canister) per kg of CO₂; the most CO₂ the blower removes per crew-day, kg.
    /// </summary>
    [Serializable]
    public sealed class LifeSupportModuleData : PartModuleData
    {
        const double Day = 86400.0;

        public double cabinVolume = 3.0;
        public double cabinTemperature = 295.0;
        public double oxygenSupplyPerDay = 0.84;
        public double oxygenMetabolicPerDay = 0.82;
        public double carbonDioxidePerDay = 1.04;
        public double waterPerDay = 3.0;
        public double foodPerDay = 1.8;
        public double lithiumHydroxidePerCarbonDioxide = 1.6 / 1.04;
        public double scrubPerDay = 2.08;

        public override IPartModuleDefinition ToDefinition() =>
            new LifeSupportModuleDefinition(cabinVolume, cabinTemperature, oxygenSupplyPerDay / Day, oxygenMetabolicPerDay / Day, carbonDioxidePerDay / Day,
                waterPerDay / Day, foodPerDay / Day, lithiumHydroxidePerCarbonDioxide, scrubPerDay / Day);
    }
}
