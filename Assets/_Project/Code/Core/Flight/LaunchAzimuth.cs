using Spatium.Core.Math;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// The launch azimuth flown over a rotating body and the inertial plane it puts the orbit in (pure, SI, rad). The orbit's
    /// inertial velocity at insertion is the surface-relative one plus the surface's eastward speed v_rot; with β the azimuth flown
    /// (clockwise from north, surface-relative) and β_i the inertial one, tan β = (v_o sin β_i − v_rot)/(v_o cos β_i), so
    /// A·sin β_i − A·cos β_i·tan β = v_rot, i.e. A·sin(β_i − β) = v_rot·cos β, and β_i = β + asin(v_rot cos β / v_o) (the standard
    /// rotating-Earth launch-azimuth correction, derived here; flight-dynamics brief §A asks for the plane from the site and the
    /// inertial azimuth at lift-off).
    /// Due east (β = π/2) needs no correction, and the plane's inclination is the site's latitude.
    /// </summary>
    public static class LaunchAzimuth
    {
        /// <summary>β_i from the azimuth flown <paramref name="azimuth"/>, the surface's eastward speed and the orbital speed at insertion.</summary>
        public static double Inertial(double azimuth, double rotationSpeed, double orbitalSpeed) =>
            azimuth + System.Math.Asin(MathD.Clamp(rotationSpeed * System.Math.Cos(azimuth) / orbitalSpeed, -1, 1));

        /// <summary>
        /// The inertial azimuth that puts the orbit at <paramref name="inclination"/> from a site at <paramref name="latitude"/>, northbound
        /// (the ascending pass): cos i = cos φ · sin β_i (spherical trigonometry of the ground track's first point), so β_i = asin(cos i / cos φ) —
        /// π/2 (due east) at i = |φ|, 0 (due north) for a polar orbit, negative (west of north) above 90°. NaN when |cos i| &gt; cos φ (an
        /// inclination under the latitude is not reached directly).
        /// </summary>
        public static double InertialForInclination(double inclination, double latitude)
        {
            double sine = System.Math.Cos(inclination) / System.Math.Cos(latitude);
            return System.Math.Abs(sine) > 1 + 1e-12 ? double.NaN : System.Math.Asin(MathD.Clamp(sine, -1, 1));
        }

        /// <summary>
        /// The azimuth to fly (surface-relative, clockwise from north) for <paramref name="inclination"/> from a site at
        /// <paramref name="latitude"/> whose surface moves east at <paramref name="rotationSpeed"/>, for an insertion at
        /// <paramref name="orbitalSpeed"/>: the inertial velocity v_o(sin β_i, cos β_i) (east, north) less the surface's (v_rot, 0), so
        /// β = atan2(v_o sin β_i − v_rot, v_o cos β_i) — the inverse of <see cref="Inertial"/>. NaN when the inclination is not reached directly.
        /// </summary>
        public static double ForInclination(double inclination, double latitude, double rotationSpeed, double orbitalSpeed)
        {
            double inertial = InertialForInclination(inclination, latitude);
            return double.IsNaN(inertial)
                ? double.NaN
                : System.Math.Atan2(orbitalSpeed * System.Math.Sin(inertial) - rotationSpeed, orbitalSpeed * System.Math.Cos(inertial));
        }

        /// <summary>
        /// The unit normal î_h = r̂ × d̂ of the plane through the body's centre and the site (unit up <paramref name="up"/>) heading
        /// along the inertial azimuth <paramref name="inertialAzimuth"/>: d̂ = north·cos β_i + east·sin β_i (the r × v sense).
        /// </summary>
        public static Vector3d PlaneNormal(Vector3d up, Vector3d east, Vector3d north, double inertialAzimuth) =>
            Vector3d.Cross(up, north * System.Math.Cos(inertialAzimuth) + east * System.Math.Sin(inertialAzimuth)).Normalized;
    }
}
