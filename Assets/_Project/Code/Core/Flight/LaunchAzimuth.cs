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
        /// The unit normal î_h = r̂ × d̂ of the plane through the body's centre and the site (unit up <paramref name="up"/>) heading
        /// along the inertial azimuth <paramref name="inertialAzimuth"/>: d̂ = north·cos β_i + east·sin β_i (the r × v sense).
        /// </summary>
        public static Vector3d PlaneNormal(Vector3d up, Vector3d east, Vector3d north, double inertialAzimuth) =>
            Vector3d.Cross(up, north * System.Math.Cos(inertialAzimuth) + east * System.Math.Sin(inertialAzimuth)).Normalized;
    }
}
