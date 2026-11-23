using System;

namespace Spatium.Core.Bodies
{
    /// <summary>
    /// The reference ranges of an entry from a body's interface to the ground (immutable data on its <see cref="EntryCorridor"/>;
    /// M5 brief §B "predicted landing point", §D): the downrange the entry program flies by default, the footprint from full lift-down
    /// (short) to full lift-up (long), and the time from the interface to landing. The planning read-out flies the ground track along
    /// the air-relative velocity's azimuth for <see cref="NominalRange"/>; the guidance program later refines it. Earth: 2,500 km
    /// nominal, 1,400–3,500 km, ≈ 850 s (EI → 8 km 465 s, then ≈ 6 min under the chutes; (U)).
    /// </summary>
    public sealed class EntryFootprint
    {
        public EntryFootprint(double nominalRange, double shortRange, double longRange, double duration)
        {
            if (!(shortRange > 0) || !(nominalRange >= shortRange) || !(longRange >= nominalRange) || !(duration > 0))
            {
                throw new ArgumentOutOfRangeException(nameof(nominalRange), "A footprint needs 0 < short ≤ nominal ≤ long and a positive duration.");
            }

            NominalRange = nominalRange;
            ShortRange = shortRange;
            LongRange = longRange;
            Duration = duration;
        }

        /// <summary>The entry program's default downrange from the interface to the landing, m (along the surface).</summary>
        public double NominalRange { get; }

        /// <summary>The footprint's near end: full lift-down, m.</summary>
        public double ShortRange { get; }

        /// <summary>The footprint's far end: full lift-up, m.</summary>
        public double LongRange { get; }

        /// <summary>Time from the interface to landing at the nominal range, s.</summary>
        public double Duration { get; }
    }
}
