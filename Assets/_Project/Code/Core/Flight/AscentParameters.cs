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
    /// <item>Closed loop to <see cref="TargetAltitude"/> circular; done when the periapsis is within
    /// <see cref="OrbitTolerance"/> of the target and the engines have stopped.</item>
    /// </list>
    /// Throughout, the throttle keeps the sensed acceleration under <see cref="MaxAcceleration"/>, and a pure jettison stage
    /// (a fairing) fires above <see cref="JettisonAltitude"/> once the dynamic pressure is under <see cref="JettisonDynamicPressure"/>.
    /// </summary>
    public sealed class AscentParameters
    {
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
            double cutoffMargin,
            double minTimeToGo)
        {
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
            if (!(cutoffMargin >= 0)) throw new ArgumentOutOfRangeException(nameof(cutoffMargin));
            if (!(minTimeToGo > 0)) throw new ArgumentOutOfRangeException(nameof(minTimeToGo));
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
            CutoffMargin = cutoffMargin;
            MinTimeToGo = minTimeToGo;
        }

        /// <summary>Altitude of the circular orbit flown to, m.</summary>
        public double TargetAltitude { get; }

        /// <summary>Air-relative speed at which the pitch kick starts, m/s.</summary>
        public double PitchOverSpeed { get; }

        /// <summary>The pitch kick: the nose's tilt from the vertical, held until the air-relative velocity has tilted as far, rad.</summary>
        public double PitchKick { get; }

        /// <summary>Past max-Q, the gravity turn hands over to the closed loop once the dynamic pressure is below this, Pa.</summary>
        public double HandoverDynamicPressure { get; }

        /// <summary>The closed loop takes over at this altitude at the latest (the only rule without air), m.</summary>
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
        /// The commanded direction is never more than this from where the nose points, rad: the pitch kick and the closed
        /// loop's command (a step of tens of degrees at the hand-over from the gravity turn) are followed at a bounded rate,
        /// with a bounded torque demand — the gimbals' side force is what bends the stack.
        /// </summary>
        public double SteeringErrorLimit { get; }

        /// <summary>On the pad, the clamps release (the next stage) once the thrust-to-weight reaches this (or the engines are fully spooled).</summary>
        public double ReleaseThrustToWeight { get; }

        /// <summary>The max-Q bucket starts throttling down at this fraction of <see cref="MaxDynamicPressure"/>, 0..1.</summary>
        public double BucketStart { get; }

        /// <summary>While burning, a periapsis this close to the target cuts the engines off, m.</summary>
        public double CutoffMargin { get; }

        /// <summary>The closed loop's time-to-go floor, s (its gains grow as 1/t_go² near cut-off).</summary>
        public double MinTimeToGo { get; }
    }
}
