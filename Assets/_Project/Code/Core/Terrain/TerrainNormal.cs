using Spatium.Core.Math;

namespace Spatium.Core.Terrain
{
    /// <summary>
    /// The ground normal of a height field over the sphere, body-fixed axes (pure functions). The surface is
    /// P(φ, λ) = ρ û with ρ = R + h(φ, λ); with ê, n̂, û the local east, north and up,
    /// ∂P/∂φ = h_φ û + ρ n̂ and ∂P/∂λ = h_λ û + ρ cos φ ê, so (∂P/∂λ × ∂P/∂φ)/(ρ² cos φ) = û − (h_φ/ρ) n̂ − (h_λ/(ρ cos φ)) ê,
    /// normalised. At a pole (cos φ → 0) the longitude term is dropped (a height field that is single-valued there has h_λ → 0).
    /// </summary>
    public static class TerrainNormal
    {
        /// <summary>The radial unit vector at latitude <paramref name="latitude"/>, longitude <paramref name="longitude"/> (rad).</summary>
        public static Vector3d Radial(double latitude, double longitude)
        {
            double cosLat = System.Math.Cos(latitude);
            return new Vector3d(cosLat * System.Math.Cos(longitude), cosLat * System.Math.Sin(longitude), System.Math.Sin(latitude));
        }

        /// <summary>
        /// The unit normal of the surface ρ = <paramref name="radius"/> (R + h) at (<paramref name="latitude"/>,
        /// <paramref name="longitude"/>) with slopes ∂h/∂φ = <paramref name="dHeightDLatitude"/> and ∂h/∂λ =
        /// <paramref name="dHeightDLongitude"/> (m/rad).
        /// </summary>
        public static Vector3d FromGradient(double latitude, double longitude, double radius, double dHeightDLatitude, double dHeightDLongitude)
        {
            double sinLat = System.Math.Sin(latitude), cosLat = System.Math.Cos(latitude);
            double sinLon = System.Math.Sin(longitude), cosLon = System.Math.Cos(longitude);
            var east = new Vector3d(-sinLon, cosLon, 0);
            var north = new Vector3d(-sinLat * cosLon, -sinLat * sinLon, cosLat);
            var up = new Vector3d(cosLat * cosLon, cosLat * sinLon, sinLat);
            double eastSlope = cosLat > 1e-12 ? dHeightDLongitude / (radius * cosLat) : 0.0;
            return (up - north * (dHeightDLatitude / radius) - east * eastSlope).Normalized;
        }
    }
}
