using Spatium.Core.Math;

namespace Spatium.Core.Flight
{
    /// <summary>The tilt limit APPROACH and TERMINAL fly the thrust under (brief §D: ≤ 45° in APPROACH, ≤ 15° in TERMINAL). Pure.</summary>
    public static class ThrustTilt
    {
        /// <summary>
        /// A numerical guard: a commanded acceleration with no upward share is replaced by straight up at this, m/s² — a direction to
        /// hold, with the throttle then at the engines' minimum.
        /// </summary>
        const double UpwardFloor = 1e-6;

        /// <summary><paramref name="acceleration"/> with its tilt from <paramref name="up"/> held under <paramref name="maxTilt"/> (the vertical share kept).</summary>
        public static Vector3d Limited(Vector3d acceleration, Vector3d up, double maxTilt)
        {
            double vertical = Vector3d.Dot(acceleration, up);
            Vector3d horizontal = acceleration - up * vertical;
            if (!(vertical > 0))
            {
                return up * System.Math.Max(vertical, UpwardFloor);
            }

            double limit = vertical * System.Math.Tan(maxTilt);
            double magnitude = horizontal.Magnitude;
            return magnitude > limit ? up * vertical + horizontal * (limit / magnitude) : acceleration;
        }
    }
}
