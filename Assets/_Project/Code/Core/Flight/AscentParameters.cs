using System;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// The data of a scripted ascent to a circular orbit (immutable; SI). Flown by <see cref="GravityTurnGuidance"/>:
    /// <list type="number">
    /// <item>Vertical rise until the air-relative speed reaches <see cref="PitchOverSpeed"/>; then a pitch kick of
    /// <see cref="PitchKick"/> from the vertical toward <see cref="LaunchAzimuth"/>, held until the air-relative velocity
    /// has tilted as far.</item>
    /// <item>Gravity turn: the nose on the air-relative prograde (zero angle of attack) through max-Q, with the throttle
    /// bucket keeping the dynamic pressure under <see cref="MaxDynamicPressure"/> — until, past max-Q, the dynamic
    /// pressure has fallen below <see cref="HandoverDynamicPressure"/> (or, airless, the vehicle is above
    /// <see cref="HandoverAltitude"/>).</item>
    /// <item>Powered explicit guidance (UPFG-lite, flight-dynamics brief §A) to <see cref="TargetAltitude"/> circular in the
    /// plane flown at the hand-over: <see cref="InsertionMode"/>, the corrector's <see cref="ConvergenceTolerance"/> over
    /// <see cref="ConvergedCycles"/> cycles, the terminal freeze below <see cref="FreezeTime"/>; done when the periapsis is
    /// within <see cref="OrbitTolerance"/> of the target and the engines have stopped.</item>
    /// </list>
    /// Throughout, the throttle keeps the sensed acceleration under <see cref="MaxAcceleration"/>, and a pure jettison stage
    /// (a fairing) fires above <see cref="JettisonAltitude"/> once the dynamic pressure is under <see cref="JettisonDynamicPressure"/>.
    /// The program never fires an activation beyond the vehicle's payload marker (<c>IVehicleReader.AscentStageLimit</c>), and its
    /// attitude commands are bounded by <see cref="AttitudeLimits"/>.
    /// </summary>
    public sealed class AscentParameters
    {
        /// <summary>For a save's reader (S6 gate-4 S4): a field the file lacks keeps this default.</summary>
        AscentParameters()
        {
        }

        public AscentParameters(
            double targetAltitude,
            double pitchOverSpeed,
            double pitchKick,
            double handoverDynamicPressure,
            double handoverAltitude,
            double launchAzimuth,
            double maxAcceleration,
            double maxDynamicPressure,
            double jettisonAltitude,
            double jettisonDynamicPressure,
            double orbitTolerance,
            double steeringErrorLimit,
            double releaseThrustToWeight,
            double bucketStart,
            InsertionMode insertionMode,
            double safeAltitude,
            double freezeTime,
            double convergenceTolerance,
            int convergedCycles,
            GuidanceTuning tuning,
            AttitudeLimits attitudeLimits)
        {
            Tuning = tuning ?? throw new ArgumentNullException(nameof(tuning));
            if (!(targetAltitude > 0)) throw new ArgumentOutOfRangeException(nameof(targetAltitude));
            if (!(pitchOverSpeed >= 0)) throw new ArgumentOutOfRangeException(nameof(pitchOverSpeed));
            if (!(pitchKick >= 0) || pitchKick >= 0.5 * System.Math.PI) throw new ArgumentOutOfRangeException(nameof(pitchKick));
            if (!(handoverDynamicPressure >= 0)) throw new ArgumentOutOfRangeException(nameof(handoverDynamicPressure));
            if (!(handoverAltitude >= 0) || handoverAltitude >= targetAltitude) throw new ArgumentOutOfRangeException(nameof(handoverAltitude));
            if (!(maxAcceleration > 0)) throw new ArgumentOutOfRangeException(nameof(maxAcceleration));
            if (!(maxDynamicPressure > 0)) throw new ArgumentOutOfRangeException(nameof(maxDynamicPressure));
            if (!(jettisonAltitude >= 0)) throw new ArgumentOutOfRangeException(nameof(jettisonAltitude));
            if (!(jettisonDynamicPressure >= 0)) throw new ArgumentOutOfRangeException(nameof(jettisonDynamicPressure));
            if (!(orbitTolerance > 0)) throw new ArgumentOutOfRangeException(nameof(orbitTolerance));
            if (!(steeringErrorLimit > 0)) throw new ArgumentOutOfRangeException(nameof(steeringErrorLimit));
            if (!(releaseThrustToWeight > 0)) throw new ArgumentOutOfRangeException(nameof(releaseThrustToWeight));
            if (!(bucketStart > 0) || !(bucketStart < 1)) throw new ArgumentOutOfRangeException(nameof(bucketStart));
            if (!Enum.IsDefined(typeof(InsertionMode), insertionMode)) throw new ArgumentOutOfRangeException(nameof(insertionMode));
            if (!(safeAltitude > 0)) throw new ArgumentOutOfRangeException(nameof(safeAltitude));
            if (!(freezeTime > 0)) throw new ArgumentOutOfRangeException(nameof(freezeTime));
            if (!(convergenceTolerance > 0) || !(convergenceTolerance < 1)) throw new ArgumentOutOfRangeException(nameof(convergenceTolerance));
            if (convergedCycles < 1) throw new ArgumentOutOfRangeException(nameof(convergedCycles));
            TargetAltitude = targetAltitude;
            PitchOverSpeed = pitchOverSpeed;
            PitchKick = pitchKick;
            HandoverDynamicPressure = handoverDynamicPressure;
            HandoverAltitude = handoverAltitude;
            LaunchAzimuth = launchAzimuth;
            MaxAcceleration = maxAcceleration;
            MaxDynamicPressure = maxDynamicPressure;
            JettisonAltitude = jettisonAltitude;
            JettisonDynamicPressure = jettisonDynamicPressure;
            OrbitTolerance = orbitTolerance;
            SteeringErrorLimit = steeringErrorLimit;
            ReleaseThrustToWeight = releaseThrustToWeight;
            BucketStart = bucketStart;
            InsertionMode = insertionMode;
            SafeAltitude = safeAltitude;
            FreezeTime = freezeTime;
            ConvergenceTolerance = convergenceTolerance;
            ConvergedCycles = convergedCycles;
            AttitudeLimits = attitudeLimits;
        }

        /// <summary>This program with another open loop: pitch-over speed (m/s), kick (rad) and max-Q bucket limit (Pa) — a trim's choice.</summary>
        public AscentParameters WithOpenLoop(double pitchOverSpeed, double pitchKick, double maxDynamicPressure) =>
            Copy(TargetAltitude, LaunchAzimuth, pitchOverSpeed, pitchKick, maxDynamicPressure);

        /// <summary>This program flown to another circular altitude (m) on another launch azimuth (rad clockwise from north, surface-relative).</summary>
        public AscentParameters WithTarget(double targetAltitude, double launchAzimuth) =>
            Copy(targetAltitude, launchAzimuth, PitchOverSpeed, PitchKick, MaxDynamicPressure);

        AscentParameters Copy(double targetAltitude, double launchAzimuth, double pitchOverSpeed, double pitchKick, double maxDynamicPressure) =>
            new AscentParameters(targetAltitude, pitchOverSpeed, pitchKick, HandoverDynamicPressure, HandoverAltitude, launchAzimuth, MaxAcceleration,
                maxDynamicPressure, JettisonAltitude, JettisonDynamicPressure, OrbitTolerance, SteeringErrorLimit, ReleaseThrustToWeight, BucketStart, InsertionMode,
                SafeAltitude, FreezeTime, ConvergenceTolerance, ConvergedCycles, Tuning, AttitudeLimits);

        /// <summary>Altitude of the circular orbit flown to, m.</summary>
        public double TargetAltitude { get; }

        /// <summary>Air-relative speed at which the pitch kick starts, m/s.</summary>
        public double PitchOverSpeed { get; }

        /// <summary>The pitch kick: the nose's tilt from the vertical, held until the air-relative velocity has tilted as far, rad.</summary>
        public double PitchKick { get; }

        /// <summary>Past max-Q, the gravity turn hands over to powered guidance once the dynamic pressure is below this, Pa.</summary>
        public double HandoverDynamicPressure { get; }

        /// <summary>Powered guidance takes over at this altitude at the latest (the only rule without air), m.</summary>
        public double HandoverAltitude { get; }

        /// <summary>The heading flown, rad clockwise from north (π/2 = due east; a due-east launch gives inclination = latitude).</summary>
        public double LaunchAzimuth { get; }

        /// <summary>Throttle is reduced to keep the sensed acceleration at or below this, m/s² (never below the engines' minimum throttle).</summary>
        public double MaxAcceleration { get; }

        /// <summary>The max-Q throttle bucket holds the dynamic pressure under this, Pa (never below the engines' minimum throttle).</summary>
        public double MaxDynamicPressure { get; }

        /// <summary>A pure jettison stage (one that separates without lighting or dropping a running engine — a fairing) fires above this altitude, m …</summary>
        public double JettisonAltitude { get; }

        /// <summary>… once the dynamic pressure is below this, Pa.</summary>
        public double JettisonDynamicPressure { get; }

        /// <summary>The orbit is reached when the periapsis is within this of the target (and the engines have stopped), m. The one completion tolerance.</summary>
        public double OrbitTolerance { get; }

        /// <summary>
        /// The commanded direction is never more than this from where the nose points, rad: the pitch kick and the hand-over
        /// to powered guidance are followed at a bounded rate, with a bounded torque demand — the gimbals' side force is what
        /// bends the stack.
        /// </summary>
        public double SteeringErrorLimit { get; }

        /// <summary>On the pad, the clamps release (the next stage) once the thrust-to-weight reaches this (or the engines are fully spooled).</summary>
        public double ReleaseThrustToWeight { get; }

        /// <summary>The max-Q bucket starts throttling down at this fraction of <see cref="MaxDynamicPressure"/>, 0..1.</summary>
        public double BucketStart { get; }

        /// <summary>How powered guidance inserts: <see cref="Flight.InsertionMode.Auto"/> burns direct and falls back to the free-radius mode.</summary>
        public InsertionMode InsertionMode { get; }

        /// <summary>The free-radius mode never cuts off below this altitude, m (brief §A: the atmosphere's top + 10 km; 150 km for Earth).</summary>
        public double SafeAltitude { get; }

        /// <summary>T_freeze: powered guidance stops correcting and holds its steering below this time-to-go, s.</summary>
        public double FreezeTime { get; }

        /// <summary>A guidance cycle converges when the change in time-to-go is under this fraction of it …</summary>
        public double ConvergenceTolerance { get; }

        /// <summary>… for this many cycles in a row; only then is the solution steered on.</summary>
        public int ConvergedCycles { get; }

        /// <summary>The corrector's remaining tunables (Auto's triggers, re-convergence, the convergence timeout).</summary>
        public GuidanceTuning Tuning { get; }

        /// <summary>
        /// The launcher's bounds on its attitude command while the ascent flies (slew rate, angular acceleration): every command —
        /// the kick, the turn, the hand-over to powered guidance, a staging — reaches the gimbals no faster than these
        /// (flight-dynamics brief M5 finding 1: a hand-over step at full gimbal authority bent the upper stack to 95 % of failure).
        /// </summary>
        public AttitudeLimits AttitudeLimits { get; }
    }
}
