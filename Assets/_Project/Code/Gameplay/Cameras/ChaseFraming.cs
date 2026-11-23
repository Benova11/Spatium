namespace Spatium.Gameplay.Cameras
{
    /// <summary>
    /// The chase camera's framing rule (UX gate N5), pure: the vehicle never shrinks to a smudge — the camera stands no farther than the
    /// distance at which the vehicle's extent spans the minimum pixel height — and the reference body's limb, when it is near enough to
    /// be in view, stays inside the frame's middle band behind the vehicle (the elevation is clamped round the limb's depression). The
    /// player's zoom and drag act inside these bounds.
    /// </summary>
    public static class ChaseFraming
    {
        /// <summary>
        /// The farthest the camera may stand (m) so that <paramref name="extent"/> (m, the vehicle's reach from its centre of mass) spans
        /// at least <paramref name="minPixels"/> on a view <paramref name="viewHeight"/> pixels tall with a vertical field of view of
        /// <paramref name="fieldOfViewDegrees"/>: h_px = H · e / (2 d tan(fov/2)) ≥ min → d ≤ H · e / (2 min tan(fov/2)).
        /// +∞ when there is nothing to measure (no extent, no view).
        /// </summary>
        public static double MaxDistance(double extent, double viewHeight, double fieldOfViewDegrees, double minPixels)
        {
            double half = System.Math.Tan(0.5 * fieldOfViewDegrees * System.Math.PI / 180.0);
            if (!(extent > 0) || !(viewHeight > 0) || !(minPixels > 0) || !(half > 0))
            {
                return double.PositiveInfinity;
            }

            return viewHeight * extent / (2.0 * minPixels * half);
        }

        /// <summary>The vehicle's height on screen, px, at <paramref name="distance"/> (the inverse of <see cref="MaxDistance"/>).</summary>
        public static double PixelHeight(double extent, double viewHeight, double fieldOfViewDegrees, double distance) =>
            viewHeight * extent / (2.0 * distance * System.Math.Tan(0.5 * fieldOfViewDegrees * System.Math.PI / 180.0));

        /// <summary>
        /// The depression of the body's limb below the local horizontal seen from <paramref name="radius"/> over a body of
        /// <paramref name="bodyRadius"/>: acos(R / r), degrees (0 on the ground); NaN below the surface or without a body.
        /// </summary>
        public static double LimbDepressionDegrees(double bodyRadius, double radius)
        {
            if (!(bodyRadius > 0) || !(radius >= bodyRadius))
            {
                return double.NaN;
            }

            return System.Math.Acos(bodyRadius / radius) * 180.0 / System.Math.PI;
        }

        /// <summary>
        /// The elevation (degrees; + = camera above, looking down) the chase uses for the asked <paramref name="elevationDegrees"/>: the
        /// limb, <paramref name="limbDepressionDegrees"/> below the horizontal, appears (e − δ) above the view's centre, so the elevation
        /// is clamped to δ ± band · fov/2, keeping the limb in the frame's middle band. Unchanged when the limb is not in view (NaN, or
        /// deeper than <paramref name="maxDepressionDegrees"/>: far from the body, where finding it would turn the camera straight down).
        /// </summary>
        public static double Elevation(double elevationDegrees, double limbDepressionDegrees, double fieldOfViewDegrees, double band,
            double maxDepressionDegrees)
        {
            if (double.IsNaN(limbDepressionDegrees) || limbDepressionDegrees > maxDepressionDegrees || !(band > 0))
            {
                return elevationDegrees;
            }

            double reach = band * 0.5 * fieldOfViewDegrees;
            double low = limbDepressionDegrees - reach, high = limbDepressionDegrees + reach;
            return elevationDegrees < low ? low : elevationDegrees > high ? high : elevationDegrees;
        }
    }
}
