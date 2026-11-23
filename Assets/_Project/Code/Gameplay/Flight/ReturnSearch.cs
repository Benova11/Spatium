using System;
using System.Collections.Generic;

namespace Spatium.Gameplay.Flight
{
    /// <summary>
    /// How the map's return proposals search (UX return-and-entry §7.5; S5 T8, from <see cref="FlightControlSettings"/>): the TEI return times
    /// tried, shortest first, the earliest TEI from now and the correction's lead. SI (s). Immutable.
    /// </summary>
    public sealed class ReturnSearch
    {
        readonly double[] _returnTimes;

        public ReturnSearch(double shortest, double longest, double step, double earliest, double correctionAfter)
        {
            if (!(shortest > 0) || !(longest >= shortest) || !(step > 0) || !(earliest >= 0) || !(correctionAfter > 0))
            {
                throw new ArgumentOutOfRangeException(nameof(shortest));
            }

            int count = (int)Math.Floor((longest - shortest) / step + 1e-6) + 1;
            _returnTimes = new double[count];
            for (int i = 0; i < count; i++)
            {
                _returnTimes[i] = shortest + i * step;
            }

            Earliest = earliest;
            CorrectionAfter = correctionAfter;
        }

        /// <summary>The TEI → EI times tried, shortest first, s.</summary>
        public IReadOnlyList<double> ReturnTimes => _returnTimes;

        /// <summary>A proposed TEI burns no sooner than this from now, s.</summary>
        public double Earliest { get; }

        /// <summary>A proposed correction burns this long from now, s.</summary>
        public double CorrectionAfter { get; }
    }
}
