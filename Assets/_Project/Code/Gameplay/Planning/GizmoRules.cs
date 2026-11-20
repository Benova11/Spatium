namespace Spatium.Gameplay.Planning
{
    /// <summary>
    /// The node gizmo's arithmetic (planning UX §3.2, §14.1), pure: a handle on a spring is rate control —
    /// rate = unit × (d / d₀)³ m/s per second for a pull of d pixels outward, capped, ×0.1 with <c>Caps Lock</c>; a wheel notch,
    /// key press or bracket is one step, ×10 with <c>Alt</c>, ×0.1 with <c>Caps Lock</c>. An immutable value built from the
    /// planning asset.
    /// </summary>
    public sealed class GizmoRules
    {
        public GizmoRules(double rateUnit, double rateDisplacementPixels, double rateCap, double step, double coarseFactor, double fineFactor)
        {
            RateUnit = rateUnit;
            RateDisplacementPixels = rateDisplacementPixels;
            RateCap = rateCap;
            Step = step;
            CoarseFactor = coarseFactor;
            FineFactor = fineFactor;
        }

        /// <summary>The rate at d = d₀, m/s per second (UX: 1).</summary>
        public double RateUnit { get; }

        /// <summary>d₀, pixels (UX: 24).</summary>
        public double RateDisplacementPixels { get; }

        /// <summary>The highest rate, m/s per second (UX: 500).</summary>
        public double RateCap { get; }

        /// <summary>One step, m/s (UX: 1).</summary>
        public double Step { get; }

        /// <summary>The <c>Alt</c> factor (UX: ×10).</summary>
        public double CoarseFactor { get; }

        /// <summary>The <c>Caps Lock</c> factor (UX: ×0.1).</summary>
        public double FineFactor { get; }

        /// <summary>
        /// The Δv rate for a handle pulled <paramref name="displacementPixels"/> outward along its direction (0 when pushed
        /// inward or not at all), m/s per second; ×<see cref="FineFactor"/> when <paramref name="fine"/> (cap scaled with it).
        /// </summary>
        public double Rate(double displacementPixels, bool fine)
        {
            if (!(displacementPixels > 0) || RateDisplacementPixels <= 0)
            {
                return 0.0;
            }

            double x = displacementPixels / RateDisplacementPixels;
            double rate = System.Math.Min(RateUnit * x * x * x, RateCap);
            return fine ? rate * FineFactor : rate;
        }

        /// <summary>One step of <paramref name="baseStep"/> with the modifiers: ×<see cref="CoarseFactor"/> with <paramref name="coarse"/>, else ×<see cref="FineFactor"/> with <paramref name="fine"/>.</summary>
        public double Scaled(double baseStep, bool coarse, bool fine) => coarse ? baseStep * CoarseFactor : fine ? baseStep * FineFactor : baseStep;

        /// <summary>One Δv step (wheel notch, key press) with the modifiers, m/s.</summary>
        public double DeltaVStep(bool coarse, bool fine) => Scaled(Step, coarse, fine);
    }
}
