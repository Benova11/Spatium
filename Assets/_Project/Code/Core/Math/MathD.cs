namespace Spatium.Core.Math
{
    /// <summary>Pure scalar helpers for Core (functions only, no state).</summary>
    public static class MathD
    {
        public static double Clamp(double value, double min, double max) => value < min ? min : value > max ? max : value;

        public static double Clamp01(double value) => Clamp(value, 0, 1);

        /// <summary>Moves <paramref name="current"/> toward <paramref name="target"/> by at most <paramref name="maxDelta"/>.</summary>
        public static double MoveTowards(double current, double target, double maxDelta)
        {
            double delta = target - current;
            if (System.Math.Abs(delta) <= maxDelta)
            {
                return target;
            }

            return current + (delta > 0 ? maxDelta : -maxDelta);
        }
    }
}
