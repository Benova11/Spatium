using System;
using System.Collections.Generic;

namespace Spatium.Core.LifeSupport
{
    /// <summary>
    /// The life-support consequences (M6 brief §2; NASA-STD-3001 Vol. 2, OCHMO CO₂ brief; one home, mapped from the simulation settings
    /// asset): the cabin's nominal O₂ and CO₂ partial pressures, the CO₂ warning levels (at least one), the impairment and the incapacitation level, the O₂ impaired and
    /// incapacitation levels, and the time without water to impairment and to incapacitation. Pa and s.
    /// </summary>
    public sealed class LifeSupportSettings
    {
        readonly double[] _carbonDioxideWarnings;

        public LifeSupportSettings(double nominalOxygen, double nominalCarbonDioxide, IReadOnlyList<double> carbonDioxideWarnings, double carbonDioxideImpaired,
            double carbonDioxideLost, double oxygenImpaired, double oxygenLost, double waterImpaired, double waterLost)
        {
            if (!(nominalOxygen > oxygenImpaired) || !(oxygenImpaired > oxygenLost) || !(oxygenLost >= 0)) throw new ArgumentOutOfRangeException(nameof(oxygenImpaired));
            if (!(carbonDioxideLost > nominalCarbonDioxide) || !(waterLost > waterImpaired)) throw new ArgumentOutOfRangeException(nameof(carbonDioxideLost));
            if (!(carbonDioxideImpaired > nominalCarbonDioxide) || !(carbonDioxideImpaired < carbonDioxideLost)) throw new ArgumentOutOfRangeException(nameof(carbonDioxideImpaired));
            if (carbonDioxideWarnings == null || carbonDioxideWarnings.Count == 0) throw new ArgumentException("at least one CO₂ warning level", nameof(carbonDioxideWarnings));
            NominalOxygen = nominalOxygen;
            NominalCarbonDioxide = nominalCarbonDioxide;
            _carbonDioxideWarnings = new double[carbonDioxideWarnings.Count];
            for (int i = 0; i < _carbonDioxideWarnings.Length; i++)
            {
                if (!(carbonDioxideWarnings[i] > nominalCarbonDioxide) || !(carbonDioxideWarnings[i] < carbonDioxideLost))
                {
                    throw new ArgumentOutOfRangeException(nameof(carbonDioxideWarnings), "a CO₂ warning level lies between the nominal and the incapacitation level");
                }

                _carbonDioxideWarnings[i] = carbonDioxideWarnings[i];
            }

            Array.Sort(_carbonDioxideWarnings);
            CarbonDioxideImpaired = carbonDioxideImpaired;
            CarbonDioxideLost = carbonDioxideLost;
            OxygenImpaired = oxygenImpaired;
            OxygenLost = oxygenLost;
            WaterImpaired = waterImpaired;
            WaterLost = waterLost;
        }

        public static LifeSupportSettings Default { get; } =
            new LifeSupportSettings(21e3, 0.4e3, new[] { 1e3, 2e3, 4e3 }, 2e3, 8e3, 15e3, 10e3, 86400.0, 3 * 86400.0);

        public double NominalOxygen { get; }
        public double NominalCarbonDioxide { get; }

        /// <summary>CO₂ levels that warn (rising), Pa, ascending.</summary>
        public IReadOnlyList<double> CarbonDioxideWarnings => _carbonDioxideWarnings;

        /// <summary>The CO₂ level at and above which the crew is impaired, Pa (2 kPa: the second warning's value, its own setting).</summary>
        public double CarbonDioxideImpaired { get; }

        public double CarbonDioxideLost { get; }
        public double OxygenImpaired { get; }
        public double OxygenLost { get; }
        public double WaterImpaired { get; }
        public double WaterLost { get; }
    }
}
