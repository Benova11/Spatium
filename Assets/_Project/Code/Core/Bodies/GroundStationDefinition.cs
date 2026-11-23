namespace Spatium.Core.Bodies
{
    /// <summary>
    /// A ground station on a body (M6 brief §3; producer decision: three DSN-like sites, 10° mask): where it is, its dish (34 m, η 0.6 →
    /// 55.7 dBi at 2.2 GHz) and the elevation below which it does not track. Data on the body's definition.
    /// </summary>
    public sealed class GroundStationDefinition
    {
        public GroundStationDefinition(string name, double latitude, double longitude, double altitude, double apertureDiameter, double apertureEfficiency,
            double elevationMask)
        {
            Name = name ?? string.Empty;
            Location = new GeodeticCoordinate(latitude, longitude, altitude);
            ApertureDiameter = apertureDiameter;
            ApertureEfficiency = apertureEfficiency;
            ElevationMask = elevationMask;
        }

        public string Name { get; }

        /// <summary>Latitude, longitude (rad) and altitude (m).</summary>
        public GeodeticCoordinate Location { get; }

        /// <summary>Dish diameter, m.</summary>
        public double ApertureDiameter { get; }

        public double ApertureEfficiency { get; }

        /// <summary>The lowest elevation it tracks at, rad.</summary>
        public double ElevationMask { get; }
    }
}
