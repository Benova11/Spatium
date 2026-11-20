namespace Spatium.UI.Map
{
    /// <summary>The map scale bar's length (UX spec §3.5): the largest 1-2-5 × 10ⁿ distance that fits. Pure.</summary>
    public static class ScaleBar
    {
        /// <summary>The largest 1, 2 or 5 × 10ⁿ not above <paramref name="maxMetres"/>; 0 for a non-positive input.</summary>
        public static double Nice(double maxMetres)
        {
            if (!(maxMetres > 0) || double.IsInfinity(maxMetres))
            {
                return 0;
            }

            double decade = System.Math.Pow(10, System.Math.Floor(System.Math.Log10(maxMetres)));
            // Guard the decade against Log10 rounding just below an exact power of ten.
            if (decade * 10 <= maxMetres)
            {
                decade *= 10;
            }

            double mantissa = maxMetres / decade;
            double step = mantissa >= 5 ? 5 : mantissa >= 2 ? 2 : 1;
            return step * decade;
        }
    }
}
