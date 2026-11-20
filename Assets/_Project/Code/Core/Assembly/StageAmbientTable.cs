using System.Collections.Generic;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Assembly
{
    /// <summary>An <see cref="IStageAmbient"/> over a pressure per activation (a value holder; activations beyond the list are vacuum).</summary>
    public sealed class StageAmbientTable : IStageAmbient
    {
        readonly double[] _pressures;

        public StageAmbientTable(double[] pressures)
        {
            _pressures = pressures;
        }

        /// <summary>The pressures of resolved stage conditions.</summary>
        public static StageAmbientTable Of(IReadOnlyList<ResolvedCondition> conditions)
        {
            var pressures = new double[conditions.Count];
            for (int i = 0; i < pressures.Length; i++)
            {
                pressures[i] = conditions[i].AmbientPressure;
            }

            return new StageAmbientTable(pressures);
        }

        /// <summary>Every one of <paramref name="stages"/> activations at <paramref name="pressure"/>.</summary>
        public static StageAmbientTable Uniform(int stages, double pressure)
        {
            var pressures = new double[stages];
            for (int i = 0; i < stages; i++)
            {
                pressures[i] = pressure;
            }

            return new StageAmbientTable(pressures);
        }

        public double PressureFor(int activation) => activation >= 0 && activation < _pressures.Length ? _pressures[activation] : 0;
    }
}
