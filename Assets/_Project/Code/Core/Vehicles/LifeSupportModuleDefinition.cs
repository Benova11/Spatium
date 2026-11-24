namespace Spatium.Core.Vehicles
{
    /// <summary>
    /// A crew cabin's life support (M6 brief §2; NASA BVAD 2018 nominal rates, per crew member): the cabin's free volume and temperature
    /// (a two-number buffer: cabin O₂ and CO₂ mass, ideal gas), the supply and metabolic rates and the LiOH it burns per kilogram of CO₂.
    /// The crew is the seats of the command module on the same part. Pools are <see cref="ConsumableStoreModuleDefinition"/>s anywhere on
    /// the vehicle. No pressure, humidity, leak or temperature model (design §8). Its electrical draw is the part's load entry.
    /// </summary>
    public sealed class LifeSupportModuleDefinition : IPartModuleDefinition
    {
        /// <param name="cabinVolume">Free cabin volume, m³ (3 for the capsule: its whole outer frustum, 2.5 m base, 1.25 m top, 2.4 m long, is 6.87 m³).</param>
        /// <param name="cabinTemperature">Cabin temperature, K (295).</param>
        /// <param name="oxygenSupplyRate">O₂ drawn from the supply per crew member, kg/s (0.84 kg/d: BVAD low nominal).</param>
        /// <param name="oxygenMetabolicRate">O₂ the crew breathes from the cabin when the supply is out, kg/s (0.82 kg/d).</param>
        /// <param name="carbonDioxideRate">CO₂ produced, kg/s (1.04 kg/d).</param>
        /// <param name="waterRate">Water, kg/s (3.0 kg/d).</param>
        /// <param name="foodRate">Food incl. packaging, kg/s (1.8 kg/d).</param>
        /// <param name="lithiumHydroxidePerCarbonDioxide">LiOH incl. canister per kg of CO₂ removed (1.6/1.04).</param>
        /// <param name="scrubRate">The most CO₂ the blower and canisters remove per crew member, kg/s (above the production: a raised cabin recovers).</param>
        public LifeSupportModuleDefinition(double cabinVolume, double cabinTemperature, double oxygenSupplyRate, double oxygenMetabolicRate,
            double carbonDioxideRate, double waterRate, double foodRate, double lithiumHydroxidePerCarbonDioxide, double scrubRate)
        {
            CabinVolume = System.Math.Max(1e-3, cabinVolume);
            CabinTemperature = System.Math.Max(1, cabinTemperature);
            OxygenSupplyRate = System.Math.Max(0, oxygenSupplyRate);
            OxygenMetabolicRate = System.Math.Max(0, oxygenMetabolicRate);
            CarbonDioxideRate = System.Math.Max(0, carbonDioxideRate);
            WaterRate = System.Math.Max(0, waterRate);
            FoodRate = System.Math.Max(0, foodRate);
            LithiumHydroxidePerCarbonDioxide = System.Math.Max(0, lithiumHydroxidePerCarbonDioxide);
            ScrubRate = System.Math.Max(carbonDioxideRate, scrubRate);
        }

        public double CabinVolume { get; }
        public double CabinTemperature { get; }
        public double OxygenSupplyRate { get; }
        public double OxygenMetabolicRate { get; }
        public double CarbonDioxideRate { get; }
        public double WaterRate { get; }
        public double FoodRate { get; }
        public double LithiumHydroxidePerCarbonDioxide { get; }
        public double ScrubRate { get; }

        public IPartModuleState CreateState() => new CabinModuleState();
    }
}
