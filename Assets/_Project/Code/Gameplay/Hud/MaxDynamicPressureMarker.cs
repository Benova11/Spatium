namespace Spatium.Gameplay.Hud
{
    /// <summary>
    /// When max-Q has passed (UX spec §2.7): given the dynamic pressure now and the flight's peak so far (Core's peak-hold,
    /// <c>IVehicleReader.MaxDynamicPressure</c>), the peak counts as passed once q has fallen a set fraction below it — the
    /// hysteresis keeps a ripple at the top of the bucket from announcing it early — and only for a peak worth naming. A
    /// later climb above the announced peak (re-entry) re-arms it. Pure state over its inputs; one per vehicle shown.
    /// </summary>
    public sealed class MaxDynamicPressureMarker
    {
        /// <summary>True once the current peak has passed (the marker shows), until q climbs above it again.</summary>
        public bool Passed { get; private set; }

        /// <summary>The peak announced when <see cref="Passed"/> turned true, Pa; NaN before.</summary>
        public double AnnouncedPeak { get; private set; } = double.NaN;

        /// <summary>
        /// Advances the rule; true on the call where the peak becomes passed (the advisory's moment).
        /// </summary>
        /// <param name="dynamicPressure">q now, Pa.</param>
        /// <param name="peak">The flight's highest q so far, Pa.</param>
        /// <param name="dropFraction">How far below the peak q must fall, as a fraction of it (0.05 = 5 %).</param>
        /// <param name="minimumPeak">A smaller peak is never announced, Pa (a hop off the pad has no max-Q).</param>
        public bool Update(double dynamicPressure, double peak, double dropFraction, double minimumPeak)
        {
            if (double.IsNaN(dynamicPressure) || double.IsNaN(peak))
            {
                return false;
            }

            if (Passed)
            {
                if (dynamicPressure > AnnouncedPeak)
                {
                    Passed = false;
                }

                return false;
            }

            if (peak >= minimumPeak && dynamicPressure <= peak * (1.0 - dropFraction))
            {
                Passed = true;
                AnnouncedPeak = peak;
                return true;
            }

            return false;
        }

        /// <summary>Forgets the flight (a new vehicle is shown).</summary>
        public void Reset()
        {
            Passed = false;
            AnnouncedPeak = double.NaN;
        }
    }
}
