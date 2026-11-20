namespace Spatium.Gameplay.Bodies
{
    /// <summary>
    /// The one home of the offset between the simulation's time scale and civil time. Simulation time is Terrestrial Time
    /// (TT) seconds since J2000 (2000-01-01 12:00 TT); clocks shown to the player are UTC.
    /// </summary>
    public static class TimeScales
    {
        /// <summary>
        /// TT − UTC, s: 32.184 s (TT − TAI) plus the 37 leap seconds of TAI − UTC in force since 2017-01-01. Leap seconds
        /// announced after 2017 are not modelled, so the offset is exact from 2017 on and the clock reads up to a few
        /// seconds off for dates before it.
        /// </summary>
        public const double TerrestrialMinusUtcSeconds = 69.184;
    }
}
