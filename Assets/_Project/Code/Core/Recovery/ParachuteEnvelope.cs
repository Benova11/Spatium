using Spatium.Core.Aerodynamics;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Recovery
{
    /// <summary>
    /// The one home of the parachute deploy rules (M5 brief §F): what tears a canopy, when the barometric rule deploys, and the
    /// envelope read-out (UX §10.1, §17 <c>chutes[].envelope</c>). Pure.
    /// </summary>
    public static class ParachuteEnvelope
    {
        /// <summary>True when the flow tears an opening or open canopy: q or Mach over its limit.</summary>
        public static bool Tears(ParachuteDeployLimits limits, in FlightConditions flight) =>
            flight.DynamicPressure > limits.MaxDynamicPressure || flight.Mach > limits.MaxMach;

        /// <summary>The first limit the set is outside now, in <see cref="ParachuteLimit"/> order (<see cref="ParachuteLimit.None"/> inside).</summary>
        public static ParachuteLimit FirstViolation(ParachuteDeployLimits limits, in FlightConditions flight) =>
            !flight.Air.HasAir ? ParachuteLimit.NoAir
            : flight.DynamicPressure > limits.MaxDynamicPressure ? ParachuteLimit.DynamicPressure
            : flight.Mach > limits.MaxMach ? ParachuteLimit.Mach
            : flight.Altitude > limits.MaxAltitude ? ParachuteLimit.AboveBand
            : flight.Altitude < limits.MinAltitude ? ParachuteLimit.BelowBand
            : ParachuteLimit.None;

        /// <summary>The barometric rule: at or below the set's automatic altitude and inside its whole envelope.</summary>
        public static bool AutoDeployNow(ParachuteModuleDefinition definition, in FlightConditions flight) =>
            flight.Altitude <= definition.AutoDeployAltitude && FirstViolation(definition.Limits, in flight) == ParachuteLimit.None;

        /// <summary>
        /// Seconds until the set is inside its envelope at the present rates (0 inside; +∞ when a limit is not closing): per limit
        /// outside, its excess over its rate of change — q and Mach from <paramref name="dynamicPressureRate"/> and
        /// <paramref name="machRate"/>, the band from <paramref name="verticalSpeed"/> — the largest of them. A linear estimate.
        /// </summary>
        public static double TimeToInside(ParachuteDeployLimits limits, in FlightConditions flight, double verticalSpeed, double dynamicPressureRate,
            double machRate)
        {
            if (!flight.Air.HasAir)
            {
                return double.PositiveInfinity;
            }

            double wait = 0;
            wait = System.Math.Max(wait, Closing(flight.DynamicPressure - limits.MaxDynamicPressure, -dynamicPressureRate));
            wait = System.Math.Max(wait, Closing(flight.Mach - limits.MaxMach, -machRate));
            wait = System.Math.Max(wait, Closing(flight.Altitude - limits.MaxAltitude, -verticalSpeed));
            wait = System.Math.Max(wait, Closing(limits.MinAltitude - flight.Altitude, verticalSpeed));
            return wait;
        }

        /// <summary>0 when <paramref name="excess"/> ≤ 0; else excess / closing rate, +∞ when not closing.</summary>
        static double Closing(double excess, double closingRate) =>
            !(excess > 0) ? 0 : closingRate > 0 ? excess / closingRate : double.PositiveInfinity;
    }
}
