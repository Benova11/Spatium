using System;
using System.Collections.Generic;

namespace Spatium.Core.Assembly
{
    /// <summary>
    /// The reference ascent's altitude against time since lift-off (immutable data): the path the assembly screen assumes a
    /// stage fired on the pad flies through the air (<see cref="StageConditionKind.Ascent"/>), so its back-pressure loss is
    /// figured from the atmosphere along it. Between samples the altitude is interpolated linearly; past the last sample it
    /// goes on along the last segment's slope.
    /// </summary>
    public sealed class ReferenceAscent
    {
        public ReferenceAscent(IReadOnlyList<double> times, IReadOnlyList<double> altitudes)
        {
            if (times == null || altitudes == null || times.Count != altitudes.Count || times.Count < 2)
            {
                throw new ArgumentException("A reference ascent needs at least two (time, altitude) samples.");
            }

            Times = times;
            Altitudes = altitudes;
        }

        /// <summary>
        /// LV-1 on the default ascent program (the program's tuning vehicle; <c>FlightControlSettings</c>), as flown by
        /// <c>MissionRunTests.LV1_flies_through_max_Q…</c> through the 1976 standard atmosphere from 28.5° N: altitude every 5 s
        /// to T+140 s (61 km, 0.2 % of sea-level pressure). LV-9 (lift-off T/W 1.32) climbs more slowly — 8.1 km at T+60 s
        /// against LV-1's 10.2 — so this path gives it a back-pressure loss about 10 % low (49 against 54 m/s flown).
        /// </summary>
        public static readonly ReferenceAscent Default = new ReferenceAscent(
            new double[] { 0, 5, 10, 15, 20, 25, 30, 35, 40, 45, 50, 55, 60, 65, 70, 75, 80, 85, 90, 95, 100, 105, 110, 115, 120, 125, 130, 135, 140 },
            new double[]
            {
                40, 90, 260, 570, 1010, 1590, 2330, 3240, 4320, 5580, 7020, 8570, 10230, 11990, 13910, 16020, 18310, 20800, 23480, 26350,
                29410, 32660, 36110, 39750, 43600, 47660, 51930, 56440, 61150,
            });

        /// <summary>Time since lift-off of each sample, s (ascending).</summary>
        public IReadOnlyList<double> Times { get; }

        /// <summary>Altitude above the body's reference radius at each sample, m.</summary>
        public IReadOnlyList<double> Altitudes { get; }

        /// <summary>The altitude <paramref name="time"/> s after lift-off, m.</summary>
        public double AltitudeAt(double time)
        {
            int last = Times.Count - 1;
            if (time <= Times[0])
            {
                return Altitudes[0];
            }

            int k = 1;
            while (k < last && Times[k] < time)
            {
                k++;
            }

            double t0 = Times[k - 1], t1 = Times[k];
            return Altitudes[k - 1] + (Altitudes[k] - Altitudes[k - 1]) * (time - t0) / (t1 - t0);
        }
    }
}
