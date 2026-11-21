using System;

namespace Spatium.Core.Assembly
{
    /// <summary>
    /// The assembly screen's estimate of an ascent's gravity + steering + drag loss from the lift-off thrust-to-weight ψ₀
    /// (immutable data, pure): loss ≈ <see cref="Coefficient"/>/ψ₀ − <see cref="Offset"/>, ψ₀ clamped to
    /// [<see cref="MinimumThrustToWeight"/>, <see cref="MaximumThrustToWeight"/>]; below the minimum there is no estimate (NaN —
    /// the budget shows a caution instead of a number).
    /// <para>Source: a fit through the two stock vehicles as flown on their programs to 200 km due east from 28.5° N (LongRun
    /// <c>MissionRunTests</c>, <c>Lv9MissionTests</c>): LV-1 ψ₀ 1.44 → 1,478 m/s, LV-9 ψ₀ 1.32 → 1,623 m/s. The 1/ψ₀ form is the
    /// gravity loss's leading term (g·t_burn, t_burn ∝ 1/ψ₀ for a given mass ratio; Turner, "Rocket and Spacecraft Propulsion"
    /// §4). Uncertain ±10 % away from the two fit points (the T10 astrodynamics review); <see cref="None"/> for legs without an ascent.</para>
    /// </summary>
    public sealed class AscentLossModel
    {
        /// <summary>No ascent loss: the leg's Δv as authored.</summary>
        public static readonly AscentLossModel None = new AscentLossModel();

        /// <summary>The fit: 2,300/ψ₀ − 120 m/s on ψ₀ ∈ [1.1, 2.5], uncertain ±10 %.</summary>
        public static readonly AscentLossModel Default = new AscentLossModel(2300.0, 120.0, 1.1, 2.5, 0.10);

        AscentLossModel()
        {
            MinimumThrustToWeight = 0.0;
            MaximumThrustToWeight = double.PositiveInfinity;
        }

        public AscentLossModel(double coefficient, double offset, double minimumThrustToWeight, double maximumThrustToWeight, double uncertainty)
        {
            if (!(coefficient > 0)) throw new ArgumentOutOfRangeException(nameof(coefficient));
            if (!(minimumThrustToWeight > 1) || !(maximumThrustToWeight > minimumThrustToWeight)) throw new ArgumentException("The T/W range needs 1 < min < max.");
            if (!(uncertainty >= 0)) throw new ArgumentOutOfRangeException(nameof(uncertainty));
            Coefficient = coefficient;
            Offset = offset;
            MinimumThrustToWeight = minimumThrustToWeight;
            MaximumThrustToWeight = maximumThrustToWeight;
            Uncertainty = uncertainty;
            Exists = true;
        }

        /// <summary>False for <see cref="None"/>.</summary>
        public bool Exists { get; }

        /// <summary>m/s per unit 1/ψ₀.</summary>
        public double Coefficient { get; }

        /// <summary>m/s.</summary>
        public double Offset { get; }

        /// <summary>Below this lift-off T/W there is no estimate.</summary>
        public double MinimumThrustToWeight { get; }

        /// <summary>Above this the loss is held at its value here.</summary>
        public double MaximumThrustToWeight { get; }

        /// <summary>The estimate's stated relative uncertainty (0.10 = ±10 %).</summary>
        public double Uncertainty { get; }

        /// <summary>True when <paramref name="liftOffThrustToWeight"/> lies at or above the estimate's floor (always for <see cref="None"/>).</summary>
        public bool Covers(double liftOffThrustToWeight) => !Exists || !(liftOffThrustToWeight < MinimumThrustToWeight);

        /// <summary>
        /// The loss for lift-off T/W <paramref name="liftOffThrustToWeight"/>, m/s; below the floor the loss at the floor (the most
        /// the estimate can say: a lower bound — check <see cref="Covers"/>); 0 for <see cref="None"/>.
        /// </summary>
        public double Loss(double liftOffThrustToWeight)
        {
            if (!Exists)
            {
                return 0.0;
            }

            double psi = !(liftOffThrustToWeight >= MinimumThrustToWeight) ? MinimumThrustToWeight : System.Math.Min(MaximumThrustToWeight, liftOffThrustToWeight);
            return Coefficient / psi - Offset;
        }
    }
}
