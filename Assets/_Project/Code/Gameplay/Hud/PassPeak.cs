namespace Spatium.Gameplay.Hud
{
    /// <summary>
    /// The peak of the current pass through the air (UX gate S3: launch values never carry into entry — peak g and max-Q start again
    /// at the boundary). Core keeps one peak per flight with the time it was set (the thermal record's peak acceleration,
    /// <c>VehicleState.MaxDynamicPressure</c>); a pass starts each time the vehicle comes down through the boundary. The pass peak is
    /// Core's peak when Core's was set inside the pass (exact, whatever the frame rate), else the largest value sampled since the pass
    /// began (the pass has not yet beaten the launch). Above the boundary there is no pass: NaN. Pure state; one per quantity shown.
    /// </summary>
    public sealed class PassPeak
    {
        double _start = double.NegativeInfinity, _sampled;
        bool _above;

        /// <summary>The pass's peak; NaN above the boundary.</summary>
        public double Peak { get; private set; } = double.NaN;

        /// <summary>True once the pass began by coming down through the boundary (an entry), false for the launch's.</summary>
        public bool Entering { get; private set; }

        /// <summary>
        /// Advances the rule: <paramref name="above"/> the vehicle is above the boundary now; <paramref name="value"/> the quantity now;
        /// <paramref name="flightPeak"/> and <paramref name="flightPeakTime"/> Core's flight-wide peak and when it was set; <paramref name="now"/>, s.
        /// </summary>
        public void Update(bool above, double value, double flightPeak, double flightPeakTime, double now)
        {
            if (above)
            {
                _above = true;
                _start = now;
                _sampled = 0;
                Peak = double.NaN;
                return;
            }

            if (_above)
            {
                _above = false;
                Entering = true;
            }

            if (value > _sampled)
            {
                _sampled = value;
            }

            Peak = flightPeakTime >= _start && flightPeak > _sampled ? flightPeak : _sampled;
        }

        /// <summary>Forgets the flight (another vehicle, a checkpoint restore).</summary>
        public void Reset()
        {
            _start = double.NegativeInfinity;
            _sampled = 0;
            _above = false;
            Entering = false;
            Peak = double.NaN;
        }
    }
}
