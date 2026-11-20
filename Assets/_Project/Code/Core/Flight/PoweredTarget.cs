namespace Spatium.Core.Flight
{
    /// <summary>
    /// The orbit a powered-explicit-guidance burn flies to and how it judges its solution (SI; flight-dynamics brief §A):
    /// a circular orbit of radius r_t about a body of gravitational parameter μ, in the plane frozen when the burn starts;
    /// the insertion mode; the lowest radius the free-radius mode may cut off at; the thrust-acceleration limit; and the
    /// corrector's convergence test and terminal freeze.
    /// </summary>
    public readonly struct PoweredTarget
    {
        public PoweredTarget(double radius, double gravitationalParameter, InsertionMode mode, double safeRadius, double maxAcceleration,
            double convergenceTolerance, int convergedCycles, double freezeTime, GuidanceTuning tuning)
        {
            Tuning = tuning ?? GuidanceTuning.Default;
            Radius = radius;
            GravitationalParameter = gravitationalParameter;
            Mode = mode;
            SafeRadius = safeRadius;
            MaxAcceleration = maxAcceleration;
            ConvergenceTolerance = convergenceTolerance;
            ConvergedCycles = convergedCycles;
            FreezeTime = freezeTime;
        }

        /// <summary>r_t, m from the body's centre.</summary>
        public double Radius { get; }

        /// <summary>μ, m³/s².</summary>
        public double GravitationalParameter { get; }

        public InsertionMode Mode { get; }

        /// <summary>In <see cref="InsertionMode.ViaApoapsis"/> the cut-off radius is never below this, m.</summary>
        public double SafeRadius { get; }

        /// <summary>a_max, m/s².</summary>
        public double MaxAcceleration { get; }

        /// <summary>A cycle converges when |Δt_go|/t_go is under this.</summary>
        public double ConvergenceTolerance { get; }

        /// <summary>… for this many cycles in a row.</summary>
        public int ConvergedCycles { get; }

        /// <summary>T_freeze, s: below this t_go the corrector stops and the steering is held.</summary>
        public double FreezeTime { get; }

        /// <summary>The corrector's remaining tunables.</summary>
        public GuidanceTuning Tuning { get; }

        /// <summary>√(μ/r_t), m/s.</summary>
        public double CircularSpeed => System.Math.Sqrt(GravitationalParameter / Radius);
    }
}
