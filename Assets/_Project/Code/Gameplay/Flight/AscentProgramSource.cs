using Spatium.Core.Flight;
using Spatium.Gameplay.Flow;

namespace Spatium.Gameplay.Flight
{
    /// <inheritdoc cref="IAscentProgramSource"/>
    /// <remarks>
    /// The kick of a design (a vehicle that brings only its thrust-to-weight) follows <see cref="DerivedKick"/>: the default
    /// kick, tuned on the reference vehicle, scaled by the square of the excess thrust-to-weight over the reference's.
    /// </remarks>
    public sealed class AscentProgramSource : IAscentProgramSource
    {
        /// <summary>The derived kick is never smaller than this share of the default (a vehicle barely over T/W 1 still turns).</summary>
        public const double MinKickShare = 0.4;

        /// <summary>… and never larger than this share of it (a light, fast vehicle tips over into the dense air).</summary>
        public const double MaxKickShare = 1.2;

        readonly FlightControlSettings _settings;
        readonly ISessionRequestSource _request;
        AscentParameters _program;

        public AscentProgramSource(FlightControlSettings settings, ISessionRequestSource request)
        {
            _settings = settings;
            _request = request;
        }

        public AscentParameters Program => _program ??= Build(_settings.AscentProgram, _settings.AscentKickReferenceThrustToWeight,
            _request.CurrentSession?.AscentProgram ?? VehicleAscentProgram.Defaults);

        /// <summary>
        /// <paramref name="defaults"/> with <paramref name="vehicle"/>'s values over them; a vehicle without a kick but with a
        /// lift-off thrust-to-weight gets <see cref="DerivedKick"/>.
        /// </summary>
        public static AscentParameters Build(AscentParameters defaults, double referenceThrustToWeight, VehicleAscentProgram vehicle)
        {
            double kick = !double.IsNaN(vehicle.PitchKick) ? vehicle.PitchKick
                : !double.IsNaN(vehicle.LiftOffThrustToWeight) ? DerivedKick(defaults.PitchKick, referenceThrustToWeight, vehicle.LiftOffThrustToWeight)
                : defaults.PitchKick;
            return new AscentParameters(
                defaults.TargetAltitude,
                Or(vehicle.PitchOverSpeed, defaults.PitchOverSpeed),
                kick,
                Or(vehicle.HandoverDynamicPressure, defaults.HandoverDynamicPressure),
                Or(vehicle.HandoverAltitude, defaults.HandoverAltitude),
                defaults.LaunchAzimuth,
                Or(vehicle.MaxAcceleration, defaults.MaxAcceleration),
                Or(vehicle.MaxDynamicPressure, defaults.MaxDynamicPressure),
                defaults.JettisonAltitude,
                defaults.JettisonDynamicPressure,
                defaults.OrbitTolerance,
                defaults.SteeringErrorLimit,
                defaults.ReleaseThrustToWeight,
                defaults.BucketStart,
                defaults.CutoffMargin,
                defaults.MinTimeToGo);
        }

        /// <summary>
        /// The kick for a vehicle of lift-off thrust-to-weight <paramref name="thrustToWeight"/>, rad: the default kick
        /// <paramref name="defaultKick"/> (tuned at <paramref name="referenceThrustToWeight"/>) × ((T/W − 1)/(T/W_ref − 1))²,
        /// within [<see cref="MinKickShare"/>, <see cref="MaxKickShare"/>] of the default. The excess thrust is what lifts the
        /// path out of the dense air: a vehicle with less of it climbs out more slowly, so the same kick lays it over sooner and
        /// lower; it needs a smaller one. The square is fitted to the two stock vehicles' tuned kicks (LV-1: 7° at 1.44; LV-9:
        /// 3.5° at 1.32, flown 3–4°; the rule gives it 3.75°, which reaches orbit with the default pitch-over and q limit).
        /// </summary>
        public static double DerivedKick(double defaultKick, double referenceThrustToWeight, double thrustToWeight)
        {
            double excess = (thrustToWeight - 1.0) / (referenceThrustToWeight - 1.0);
            double share = excess * System.Math.Abs(excess);
            if (double.IsNaN(share))
            {
                return defaultKick;
            }

            return defaultKick * System.Math.Max(MinKickShare, System.Math.Min(MaxKickShare, share));
        }

        static double Or(double value, double fallback) => double.IsNaN(value) ? fallback : value;
    }
}
