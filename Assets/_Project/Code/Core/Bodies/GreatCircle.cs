namespace Spatium.Core.Bodies
{
    /// <summary>Great-circle navigation on a sphere (pure formulas; e.g. Williams, "Aviation Formulary").</summary>
    public static class GreatCircle
    {
        /// <summary>
        /// The point reached from <paramref name="from"/> by travelling the central angle <paramref name="angle"/> (rad) on initial
        /// heading <paramref name="heading"/> (rad from north toward east): φ₂ = asin(sin φ₁ cos δ + cos φ₁ sin δ cos θ),
        /// λ₂ = λ₁ + atan2(sin θ sin δ cos φ₁, cos δ − sin φ₁ sin φ₂). Altitude 0; longitude wrapped to (−π, π].
        /// </summary>
        public static GeodeticCoordinate Destination(GeodeticCoordinate from, double heading, double angle)
        {
            double sinLat = System.Math.Sin(from.Latitude), cosLat = System.Math.Cos(from.Latitude);
            double sinD = System.Math.Sin(angle), cosD = System.Math.Cos(angle);
            double lat = System.Math.Asin(Math.MathD.Clamp(sinLat * cosD + cosLat * sinD * System.Math.Cos(heading), -1, 1));
            double lon = from.Longitude + System.Math.Atan2(System.Math.Sin(heading) * sinD * cosLat, cosD - sinLat * System.Math.Sin(lat));
            return new GeodeticCoordinate(lat, Math.MathD.WrapPi(lon), 0);
        }
    }
}
