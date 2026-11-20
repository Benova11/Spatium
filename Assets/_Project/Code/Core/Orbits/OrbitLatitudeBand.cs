using Spatium.Core.Math;

namespace Spatium.Core.Orbits
{
    /// <summary>
    /// The latitude band a conic's ground track covers (pure geometry, the one home for it): every point of an orbit in a
    /// plane inclined i to the body's equator lies at |latitude| ≤ min(i, π − i) (the plane through the centre reaches that
    /// latitude at its highest point). Used by the rails floor (brief §E Blocker 2: floor(i) = R + MaxHeightInBand(|lat| ≤ i)
    /// + margin) and the impact search.
    /// </summary>
    public static class OrbitLatitudeBand
    {
        /// <summary>
        /// The highest |latitude| (rad, in [0, π/2]) on the conic through <paramref name="state"/> about a body whose north pole
        /// is <paramref name="pole"/> (unit, inertial axes). A radial (degenerate) state gives the latitude of its line.
        /// </summary>
        public static double MaxLatitude(StateVector state, Vector3d pole)
        {
            Vector3d h = Vector3d.Cross(state.Position, state.Velocity);
            double hMagnitude = h.Magnitude;
            if (!(hMagnitude > 0))
            {
                double r = state.Position.Magnitude;
                return r > 0 ? System.Math.Abs(System.Math.Asin(MathD.Clamp(Vector3d.Dot(state.Position, pole) / r, -1, 1))) : System.Math.PI / 2;
            }

            double inclination = System.Math.Acos(MathD.Clamp(Vector3d.Dot(h, pole) / hMagnitude, -1, 1));
            return System.Math.Min(inclination, System.Math.PI - inclination);
        }
    }
}
