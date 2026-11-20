using System;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// The data of a scripted ascent (immutable; SI). The pitch program is a function of altitude so it can be retuned
    /// (atmosphere, other vehicles) without code: vertical until <see cref="PitchOverSpeed"/> (surface-relative), then the
    /// nose's elevation above the horizon falls from 90° as e = 90° − (90° − <see cref="FinalPitch"/>)·f^<see cref="TurnShape"/>
    /// with f = altitude / <see cref="TurnEndAltitude"/> clamped to [0, 1].
    /// </summary>
    public sealed class AscentParameters
    {
        public AscentParameters(
            double targetApoapsisAltitude,
            double targetPeriapsisAltitude,
            double pitchOverSpeed,
            double turnEndAltitude,
            double turnShape,
            double finalPitch,
            double launchAzimuth,
            double maxAcceleration)
        {
            if (!(targetApoapsisAltitude > 0)) throw new ArgumentOutOfRangeException(nameof(targetApoapsisAltitude));
            if (!(targetPeriapsisAltitude > 0) || targetPeriapsisAltitude > targetApoapsisAltitude) throw new ArgumentOutOfRangeException(nameof(targetPeriapsisAltitude));
            if (!(turnEndAltitude > 0)) throw new ArgumentOutOfRangeException(nameof(turnEndAltitude));
            if (!(turnShape > 0)) throw new ArgumentOutOfRangeException(nameof(turnShape));
            if (!(maxAcceleration > 0)) throw new ArgumentOutOfRangeException(nameof(maxAcceleration));
            TargetApoapsisAltitude = targetApoapsisAltitude;
            TargetPeriapsisAltitude = targetPeriapsisAltitude;
            PitchOverSpeed = pitchOverSpeed;
            TurnEndAltitude = turnEndAltitude;
            TurnShape = turnShape;
            FinalPitch = finalPitch;
            LaunchAzimuth = launchAzimuth;
            MaxAcceleration = maxAcceleration;
        }

        /// <summary>The ascent burn stops once the apoapsis reaches this altitude, m.</summary>
        public double TargetApoapsisAltitude { get; }

        /// <summary>The circularisation burn stops once the periapsis reaches this altitude, m.</summary>
        public double TargetPeriapsisAltitude { get; }

        /// <summary>Surface-relative speed at which the pitch program starts, m/s.</summary>
        public double PitchOverSpeed { get; }

        /// <summary>Altitude at which the nose reaches <see cref="FinalPitch"/>, m.</summary>
        public double TurnEndAltitude { get; }

        /// <summary>Exponent of the turn (below 1 turns early, above 1 late).</summary>
        public double TurnShape { get; }

        /// <summary>The nose's elevation above the horizon at the end of the turn, rad.</summary>
        public double FinalPitch { get; }

        /// <summary>The heading flown, rad clockwise from north (π/2 = due east; a due-east launch gives inclination = latitude).</summary>
        public double LaunchAzimuth { get; }

        /// <summary>Throttle is reduced to keep the sensed acceleration at or below this, m/s².</summary>
        public double MaxAcceleration { get; }
    }
}
