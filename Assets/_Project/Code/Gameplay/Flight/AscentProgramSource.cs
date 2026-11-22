using Spatium.Core.Flight;
using Spatium.Gameplay.Flow;
using Spatium.Gameplay.Vehicles;

namespace Spatium.Gameplay.Flight
{
    /// <inheritdoc cref="IAscentProgramSource"/>
    /// <remarks>
    /// The kick of a design (a vehicle that brings only its thrust-to-weight) follows Core's rule (<see cref="AscentKick.Derived"/>):
    /// the default kick, tuned on the reference vehicle, scaled by the square of the excess thrust-to-weight over the reference's.
    /// </remarks>
    public sealed class AscentProgramSource : IAscentProgramSource
    {
        readonly FlightControlSettings _settings;
        readonly ISessionRequestSource _request;
        readonly IStockVehicles _stock;
        AscentParameters _program;

        public AscentProgramSource(FlightControlSettings settings, ISessionRequestSource request, IStockVehicles stock)
        {
            _settings = settings;
            _request = request;
            _stock = stock;
        }

        /// <remarks>Without a session request the default stock vehicle is on the pad (<c>SpawnLaunchVehicleCommand</c>): its program flies.</remarks>
        public AscentParameters Program => _program ??= Build(_settings.AscentProgram, _settings.AscentKickReferenceThrustToWeight,
            _request.CurrentSession?.AscentProgram ?? _stock.Default.AscentProgram);

        /// <summary>
        /// <paramref name="defaults"/> with <paramref name="vehicle"/>'s values over them; a vehicle without a kick but with a
        /// lift-off thrust-to-weight gets <see cref="AscentKick.Derived"/>.
        /// </summary>
        public static AscentParameters Build(AscentParameters defaults, double referenceThrustToWeight, VehicleAscentProgram vehicle)
        {
            double kick = !double.IsNaN(vehicle.PitchKick) ? vehicle.PitchKick
                : !double.IsNaN(vehicle.LiftOffThrustToWeight) ? AscentKick.Derived(defaults.PitchKick, referenceThrustToWeight, vehicle.LiftOffThrustToWeight)
                : defaults.PitchKick;
            return new AscentParameters(
                targetAltitude: defaults.TargetAltitude,
                pitchOverSpeed: Or(vehicle.PitchOverSpeed, defaults.PitchOverSpeed),
                pitchKick: kick,
                handoverDynamicPressure: Or(vehicle.HandoverDynamicPressure, defaults.HandoverDynamicPressure),
                handoverAltitude: Or(vehicle.HandoverAltitude, defaults.HandoverAltitude),
                launchAzimuth: defaults.LaunchAzimuth,
                maxAcceleration: Or(vehicle.MaxAcceleration, defaults.MaxAcceleration),
                maxDynamicPressure: Or(vehicle.MaxDynamicPressure, defaults.MaxDynamicPressure),
                jettisonAltitude: defaults.JettisonAltitude,
                jettisonDynamicPressure: defaults.JettisonDynamicPressure,
                orbitTolerance: defaults.OrbitTolerance,
                steeringErrorLimit: defaults.SteeringErrorLimit,
                releaseThrustToWeight: defaults.ReleaseThrustToWeight,
                bucketStart: defaults.BucketStart,
                insertionMode: defaults.InsertionMode,
                safeAltitude: defaults.SafeAltitude,
                freezeTime: defaults.FreezeTime,
                convergenceTolerance: defaults.ConvergenceTolerance,
                convergedCycles: defaults.ConvergedCycles,
                tuning: defaults.Tuning,
                attitudeLimits: defaults.AttitudeLimits);
        }

        static double Or(double value, double fallback) => double.IsNaN(value) ? fallback : value;
    }
}
