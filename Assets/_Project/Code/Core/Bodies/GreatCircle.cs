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

        /// <summary>
        /// The central angle between two points (rad; haversine: 2·asin √(sin²(Δφ/2) + cos φ₁ cos φ₂ sin²(Δλ/2))) — times the radius, the
        /// distance along the surface (the entry column's RNG).
        /// </summary>
        public static double Angle(GeodeticCoordinate from, GeodeticCoordinate to)
        {
            double sinLat = System.Math.Sin(0.5 * (to.Latitude - from.Latitude));
            double sinLon = System.Math.Sin(0.5 * Math.MathD.WrapPi(to.Longitude - from.Longitude));
            double h = sinLat * sinLat + System.Math.Cos(from.Latitude) * System.Math.Cos(to.Latitude) * sinLon * sinLon;
            return 2 * System.Math.Asin(System.Math.Min(1, System.Math.Sqrt(h)));
        }
    }
}
