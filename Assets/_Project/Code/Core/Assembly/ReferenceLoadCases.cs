using Spatium.Core.Math;

namespace Spatium.Core.Assembly
{
    /// <summary>
    /// The reference cases' data (immutable; UX §9 — values for the <c>astrodynamicist</c> to confirm): pad gravity, the
    /// max-Q case, the case the centre of pressure is quoted at, and the acceleration the ascent program holds a burn under.
    /// </summary>
    public sealed class ReferenceLoadCases
    {
        public ReferenceLoadCases(double padGravity, AeroCase maxQ, AeroCase centreOfPressure, double ratioOfSpecificHeats, double ascentAccelerationLimit)
        {
            PadGravity = padGravity;
            MaxQ = maxQ;
            CentreOfPressure = centreOfPressure;
            RatioOfSpecificHeats = ratioOfSpecificHeats;
            AscentAccelerationLimit = ascentAccelerationLimit > 0 ? ascentAccelerationLimit : double.PositiveInfinity;
        }

        /// <summary>
        /// Pad and lift-off at g0 = 9.80665 m/s²; max-Q at q 35 kPa, Mach 1.2, α 3°; CoP at Mach 0.8, α 3°; γ 1.4; no
        /// acceleration limit (the engine side sets the ascent program's through <see cref="WithAscentAccelerationLimit"/>).
        /// </summary>
        public static readonly ReferenceLoadCases Default = new ReferenceLoadCases(PhysicalConstants.StandardGravity,
            new AeroCase(1.2, 3.0 * MathD.DegreesToRadians, 35000.0),
            new AeroCase(0.8, 3.0 * MathD.DegreesToRadians, 35000.0),
            1.4, double.PositiveInfinity);

        /// <summary>Gravity on the pad and at lift-off, m/s².</summary>
        public double PadGravity { get; }
        /// <summary>The max-Q case.</summary>
        public AeroCase MaxQ { get; }
        /// <summary>The case the centre of pressure is quoted at (UX <c>cop_case</c>).</summary>
        public AeroCase CentreOfPressure { get; }
        /// <summary>γ of air: static pressure p = 2q / (γ M²) for a case's engines and air.</summary>
        public double RatioOfSpecificHeats { get; }

        /// <summary>
        /// The sensed acceleration (thrust / mass) the ascent program throttles a burn to, m/s² (the program's own value, from
        /// the flight settings a design flies with); +∞ when none. A stage's burnout case is evaluated at the smaller of its
        /// full-thrust acceleration and this.
        /// </summary>
        public double AscentAccelerationLimit { get; }

        /// <summary>True when an acceleration limit is set.</summary>
        public bool HasAccelerationLimit => !double.IsPositiveInfinity(AscentAccelerationLimit);

        /// <summary>These cases with the ascent program's acceleration limit <paramref name="limit"/>, m/s².</summary>
        public ReferenceLoadCases WithAscentAccelerationLimit(double limit) =>
            new ReferenceLoadCases(PadGravity, MaxQ, CentreOfPressure, RatioOfSpecificHeats, limit);

        /// <summary>The static pressure of <paramref name="flow"/>, Pa: p = 2q / (γ M²).</summary>
        public double PressureOf(AeroCase flow) => flow.Mach > 0 ? 2 * flow.DynamicPressure / (RatioOfSpecificHeats * flow.Mach * flow.Mach) : 0;
    }
}
