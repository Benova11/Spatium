using Spatium.Core.Math;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// The cut-off state a powered-explicit-guidance burn flies to and how it judges its solution (SI; flight-dynamics brief §A):
    /// a radius r_t about a body of gravitational parameter μ; the insertion mode; the lowest radius the free-radius mode may cut
    /// off at; the thrust-acceleration limit; and the corrector's convergence test and terminal freeze.
    /// <list type="bullet">
    /// <item><b>Plane</b>: frozen as r × v when the burn starts, unless the target names it (<see cref="InPlane"/>: the ascent's plane
    /// from the launch site and azimuth, the descent's through the gate); a named plane is re-read every cycle, so it may turn
    /// (a gate on a rotating body).</item>
    /// <item><b>Velocity at cut-off</b>: circular, √(μ/r_t) along the downrange î_z = î_h × r̂_d, unless the target gives its
    /// components in the cut-off point's frame (up r̂_d, downrange î_z, normal î_h) — <see cref="WithCutOffVelocity"/>, e.g. a
    /// descent gate's 50 m/s level and −30 m/s vertical. Downrange position stays free either way (UPFG standard mode).</item>
    /// </list>
    /// </summary>
    public readonly struct PoweredTarget
    {
        public PoweredTarget(double radius, double gravitationalParameter, InsertionMode mode, double safeRadius, double maxAcceleration,
            double convergenceTolerance, int convergedCycles, double freezeTime, GuidanceTuning tuning)
            : this(radius, gravitationalParameter, mode, safeRadius, maxAcceleration, convergenceTolerance, convergedCycles, freezeTime,
                tuning ?? GuidanceTuning.Default, Vector3d.Zero, false, 0.0, System.Math.Sqrt(gravitationalParameter / radius), 0.0)
        {
        }

        PoweredTarget(double radius, double gravitationalParameter, InsertionMode mode, double safeRadius, double maxAcceleration,
            double convergenceTolerance, int convergedCycles, double freezeTime, GuidanceTuning tuning, Vector3d planeNormal, bool hasPlane,
            double radialSpeed, double downrangeSpeed, double normalSpeed)
        {
            Tuning = tuning;
            Radius = radius;
            GravitationalParameter = gravitationalParameter;
            Mode = mode;
            SafeRadius = safeRadius;
            MaxAcceleration = maxAcceleration;
            ConvergenceTolerance = convergenceTolerance;
            ConvergedCycles = convergedCycles;
            FreezeTime = freezeTime;
            PlaneNormal = planeNormal;
            HasPlane = hasPlane;
            RadialSpeed = radialSpeed;
            DownrangeSpeed = downrangeSpeed;
            NormalSpeed = normalSpeed;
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

        /// <summary>î_h, the target plane's unit normal, when <see cref="HasPlane"/>; else the plane is r × v at the start.</summary>
        public Vector3d PlaneNormal { get; }

        /// <summary>True when the target names its plane (<see cref="PlaneNormal"/>).</summary>
        public bool HasPlane { get; }

        /// <summary>The cut-off velocity's component along r̂_d (+ = up), m/s.</summary>
        public double RadialSpeed { get; }

        /// <summary>… along the downrange î_z = î_h × r̂_d, m/s (√(μ/r_t) unless set).</summary>
        public double DownrangeSpeed { get; }

        /// <summary>… along the plane normal î_h, m/s.</summary>
        public double NormalSpeed { get; }

        /// <summary>√(μ/r_t), m/s.</summary>
        public double CircularSpeed => System.Math.Sqrt(GravitationalParameter / Radius);

        /// <summary>This target in the plane of unit normal <paramref name="normal"/> (re-read every cycle).</summary>
        public PoweredTarget InPlane(Vector3d normal) =>
            new PoweredTarget(Radius, GravitationalParameter, Mode, SafeRadius, MaxAcceleration, ConvergenceTolerance, ConvergedCycles, FreezeTime,
                Tuning, normal.Normalized, true, RadialSpeed, DownrangeSpeed, NormalSpeed);

        /// <summary>This target with the cut-off velocity (up, downrange, normal) in the cut-off point's frame, m/s.</summary>
        public PoweredTarget WithCutOffVelocity(double radial, double downrange, double normal) =>
            new PoweredTarget(Radius, GravitationalParameter, Mode, SafeRadius, MaxAcceleration, ConvergenceTolerance, ConvergedCycles, FreezeTime,
                Tuning, PlaneNormal, HasPlane, radial, downrange, normal);
    }
}
