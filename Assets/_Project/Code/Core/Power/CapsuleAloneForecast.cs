namespace Spatium.Core.Power
{
    /// <summary>
    /// The one estimator of a vehicle flying on its battery alone (UX living-vehicle §6.2 the jettison confirm, §10 the mission summary, UX gate S6
    /// blocker 3: the entry's power caution): no generation, the flight load until splashdown, the recovered load after it. The battery delivers
    /// (SoC − floor)·C·η before the bus drops; drawing P for t takes P·t/η out of it. SI: J, W, s. Pure.
    /// </summary>
    public static class CapsuleAloneForecast
    {
        /// <summary>Seconds from now to the floor at a steady <paramref name="load"/> (W); +∞ with no load.</summary>
        public static double Endurance(double stateOfCharge, double floor, double capacity, double efficiency, double load) =>
            load > 0 ? System.Math.Max(0.0, stateOfCharge - floor) * capacity * efficiency / load : double.PositiveInfinity;

        /// <summary>The state of charge after drawing <paramref name="load"/> W for <paramref name="seconds"/> s (not clamped: below the floor is short).</summary>
        public static double StateOfChargeAfter(double stateOfCharge, double load, double seconds, double capacity, double efficiency) =>
            stateOfCharge - load * System.Math.Max(0.0, seconds) / efficiency / capacity;

        /// <summary>
        /// When the bus drops (s, simulation time): from <paramref name="from"/> on <paramref name="flightLoad"/> until <paramref name="splash"/>, then
        /// on <paramref name="recoveredLoad"/>; +∞ when it never does (no load); <paramref name="from"/> when already at the floor.
        /// </summary>
        public static double EmptyAt(double stateOfCharge, double floor, double capacity, double efficiency, double from, double splash, double flightLoad,
            double recoveredLoad)
        {
            double usable = (stateOfCharge - floor) * capacity * efficiency;
            if (!(usable > 0))
            {
                return from;
            }

            double flight = System.Math.Max(0.0, splash - from);
            if (flightLoad > 0 && usable <= flightLoad * flight)
            {
                return from + usable / flightLoad;
            }

            usable -= System.Math.Max(0.0, flightLoad) * flight;
            return recoveredLoad > 0 ? from + flight + usable / recoveredLoad : double.PositiveInfinity;
        }
    }
}
