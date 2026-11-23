using Spatium.Core.Bodies;

namespace Spatium.Core.Planning
{
    /// <summary>The one rule that places an entry against its body's corridor, and the speed above which a climb leaves the air (S5 T9: behind an interface, review C13).</summary>
    public interface IEntryCorridorRule
    {
        /// <param name="corridor">The body's corridor (it exists).</param>
        /// <param name="mu">The body's gravitational parameter, m³/s².</param>
        /// <param name="interfaceRadius">The interface's radius, m.</param>
        /// <param name="flightPathAngle">The inertial flight-path angle at the interface, rad (NaN when the conic does not reach it).</param>
        /// <param name="speed">The inertial speed at the interface, m/s (NaN when the conic does not reach it).</param>
        EntryCorridorFit Fit(EntryCorridor corridor, double mu, double interfaceRadius, double flightPathAngle, double speed);

        /// <summary>The local circular speed √(μ/r), m/s: the skip-out limit applies above it (and ENTRY's skip-out test).</summary>
        double CircularSpeed(double mu, double radius);
    }

    /// <summary>
    /// The reference <see cref="IEntryCorridorRule"/> (M5 brief finding 3, §B): steeper than the steep limit is
    /// <see cref="EntryCorridorFit.TooSteep"/> in every regime; below the local circular speed √(μ/r_EI) the conic cannot leave
    /// again, so any entry that reaches the interface and is not too steep <see cref="EntryCorridorFit.Captures"/> (a return from
    /// Earth orbit at −0.5…−2°); above it, shallower than the shallow limit — or a perigee above the interface — skips out
    /// (<see cref="EntryCorridorFit.TooShallow"/>), else <see cref="EntryCorridorFit.InCorridor"/>. Stated: the steep limit is the
    /// corridor's lunar-return value (10 g with full lift-up at 11 km/s), conservative for slower entries.
    /// </summary>
    public sealed class EntryFitRule : IEntryCorridorRule
    {
        public EntryCorridorFit Fit(EntryCorridor corridor, double mu, double interfaceRadius, double flightPathAngle, double speed)
        {
            if (double.IsNaN(flightPathAngle))
            {
                return EntryCorridorFit.TooShallow;
            }

            if (flightPathAngle < corridor.SteepLimit)
            {
                return EntryCorridorFit.TooSteep;
            }

            if (!(speed > CircularSpeed(mu, interfaceRadius)))
            {
                return EntryCorridorFit.Captures;
            }

            return flightPathAngle > corridor.ShallowLimit ? EntryCorridorFit.TooShallow : EntryCorridorFit.InCorridor;
        }

        public double CircularSpeed(double mu, double radius) => System.Math.Sqrt(mu / radius);
    }
}
