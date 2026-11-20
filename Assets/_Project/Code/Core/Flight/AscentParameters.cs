using System;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// The data of a scripted ascent to a circular orbit (immutable; SI). Two phases, both retunable without code:
    /// <list type="number">
    /// <item>Open loop (the early phase, retuned by the atmosphere milestone to fly zero angle of attack through max-Q):
    /// vertical until <see cref="PitchOverSpeed"/> (surface-relative), then the nose's elevation above the horizon falls as
    /// e = 90° − (90° − <see cref="FinalPitch"/>)·f^<see cref="TurnShape"/>, f = altitude / <see cref="TurnEndAltitude"/>
    /// clamped to [0, 1], on <see cref="LaunchAzimuth"/> — until <see cref="HandoverAltitude"/>.</item>
    /// <item>Closed loop from there (<see cref="GravityTurnGuidance"/>): continuous burn to <see cref="TargetAltitude"/>
    /// circular.</item>
    /// </list>
    /// </summary>
    public sealed class AscentParameters
    {
        /// <summary>Handover altitude the compatibility constructor uses, m.</summary>
        public const double DefaultHandoverAltitude = 20000.0;

        /// <summary>Jettison altitude the compatibility constructor uses, m.</summary>
        public const double DefaultJettisonAltitude = 110000.0;

        public AscentParameters(
            double targetAltitude,
            double pitchOverSpeed,
            double turnEndAltitude,
            double turnShape,
            double finalPitch,
            double handoverAltitude,
            double launchAzimuth,
            double maxAcceleration,
            double jettisonAltitude)
        {
            if (!(targetAltitude > 0)) throw new ArgumentOutOfRangeException(nameof(targetAltitude));
            if (!(turnEndAltitude > 0)) throw new ArgumentOutOfRangeException(nameof(turnEndAltitude));
            if (!(turnShape > 0)) throw new ArgumentOutOfRangeException(nameof(turnShape));
            if (!(handoverAltitude >= 0) || handoverAltitude >= targetAltitude) throw new ArgumentOutOfRangeException(nameof(handoverAltitude));
            if (!(maxAcceleration > 0)) throw new ArgumentOutOfRangeException(nameof(maxAcceleration));
            if (!(jettisonAltitude >= 0)) throw new ArgumentOutOfRangeException(nameof(jettisonAltitude));
            TargetAltitude = targetAltitude;
            PitchOverSpeed = pitchOverSpeed;
            TurnEndAltitude = turnEndAltitude;
            TurnShape = turnShape;
            FinalPitch = finalPitch;
            HandoverAltitude = handoverAltitude;
            LaunchAzimuth = launchAzimuth;
            MaxAcceleration = maxAcceleration;
            JettisonAltitude = jettisonAltitude;
        }

        /// <summary>
        /// Compatibility form for the Sprint-1 settings asset (apoapsis/periapsis targets): the circular target is
        /// <paramref name="targetApoapsisAltitude"/>, the periapsis target is only validated, the handover and jettison
        /// altitudes take <see cref="DefaultHandoverAltitude"/> and <see cref="DefaultJettisonAltitude"/>. To be retired when
        /// the asset carries the new fields.
        /// </summary>
        public AscentParameters(
            double targetApoapsisAltitude,
            double targetPeriapsisAltitude,
            double pitchOverSpeed,
            double turnEndAltitude,
            double turnShape,
            double finalPitch,
            double launchAzimuth,
            double maxAcceleration)
            : this(targetApoapsisAltitude, pitchOverSpeed, turnEndAltitude, turnShape, finalPitch,
                System.Math.Min(DefaultHandoverAltitude, 0.5 * targetApoapsisAltitude), launchAzimuth, maxAcceleration, DefaultJettisonAltitude)
        {
            if (!(targetPeriapsisAltitude > 0) || targetPeriapsisAltitude > targetApoapsisAltitude) throw new ArgumentOutOfRangeException(nameof(targetPeriapsisAltitude));
        }

        /// <summary>Altitude of the circular orbit flown to, m.</summary>
        public double TargetAltitude { get; }

        /// <summary>Surface-relative speed at which the pitch program starts, m/s.</summary>
        public double PitchOverSpeed { get; }

        /// <summary>Altitude at which the open-loop nose would reach <see cref="FinalPitch"/>, m.</summary>
        public double TurnEndAltitude { get; }

        /// <summary>Exponent of the open-loop turn (below 1 turns early, above 1 late).</summary>
        public double TurnShape { get; }

        /// <summary>The nose's open-loop elevation above the horizon at <see cref="TurnEndAltitude"/>, rad.</summary>
        public double FinalPitch { get; }

        /// <summary>Altitude at which the closed loop takes over from the open-loop program, m.</summary>
        public double HandoverAltitude { get; }

        /// <summary>The heading flown, rad clockwise from north (π/2 = due east; a due-east launch gives inclination = latitude).</summary>
        public double LaunchAzimuth { get; }

        /// <summary>Throttle is reduced to keep the sensed acceleration at or below this, m/s² (never below the engines' minimum throttle).</summary>
        public double MaxAcceleration { get; }

        /// <summary>A pure jettison stage (one that separates without lighting or dropping a running engine — a fairing) fires above this altitude, m.</summary>
        public double JettisonAltitude { get; }
    }
}
