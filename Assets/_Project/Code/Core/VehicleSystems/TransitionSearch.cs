namespace Spatium.Core.VehicleSystems
{
    /// <summary>
    /// Finds a piecewise-constant signal's first change after <c>t₀</c> (M6 brief §1 step 4): samples at a step (72 per revolution),
    /// then bisects the bracket to the tolerance (1 ms). The time returned is the bracket's upper end, so the state there is already the
    /// new one. A change shorter than the sample step can be missed (a LEO pass under 73 s): stated.
    /// </summary>
    public static class TransitionSearch
    {
        /// <summary>
        /// True with <paramref name="at"/> the first time in (<paramref name="from"/>, <paramref name="to"/>] at which the state differs
        /// from <paramref name="state"/> (the state at <paramref name="from"/>).
        /// </summary>
        public static bool First<T>(ref T signal, int state, double from, double to, double step, double tolerance, out double at) where T : struct, ITimeSignal
        {
            at = double.PositiveInfinity;
            if (!(to > from))
            {
                return false;
            }

            double h = step > 0 ? System.Math.Min(step, to - from) : to - from;
            double low = from;
            while (low < to)
            {
                double high = System.Math.Min(to, low + h);
                if (signal.StateAt(high) != state)
                {
                    while (high - low > tolerance)
                    {
                        double mid = 0.5 * (low + high);
                        if (signal.StateAt(mid) != state)
                        {
                            high = mid;
                        }
                        else
                        {
                            low = mid;
                        }
                    }

                    at = high;
                    return true;
                }

                low = high;
            }

            return false;
        }
    }
}
