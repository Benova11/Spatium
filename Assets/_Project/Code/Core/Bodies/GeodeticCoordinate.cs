using System;

namespace Spatium.Core.Bodies
{
    /// <summary>
    /// A place on or above a spherical body: latitude and longitude (rad, body-fixed, east-positive) and
    /// altitude above the body's reference radius (m).
    /// </summary>
    public readonly struct GeodeticCoordinate : IEquatable<GeodeticCoordinate>
    {
        /// <summary>Latitude, rad, in [-π/2, π/2].</summary>
        public readonly double Latitude;

        /// <summary>Longitude, rad, east-positive, in [-π, π).</summary>
        public readonly double Longitude;

        /// <summary>Height above the reference radius, m.</summary>
        public readonly double Altitude;

        public GeodeticCoordinate(double latitude, double longitude, double altitude)
        {
            Latitude = latitude;
            Longitude = longitude;
            Altitude = altitude;
        }

        public bool Equals(GeodeticCoordinate other) =>
            Latitude.Equals(other.Latitude) && Longitude.Equals(other.Longitude) && Altitude.Equals(other.Altitude);

        public override bool Equals(object obj) => obj is GeodeticCoordinate other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(Latitude, Longitude, Altitude);
        public static bool operator ==(GeodeticCoordinate a, GeodeticCoordinate b) => a.Equals(b);
        public static bool operator !=(GeodeticCoordinate a, GeodeticCoordinate b) => !a.Equals(b);
        public override string ToString() => $"lat={Latitude:R} lon={Longitude:R} alt={Altitude:R}";
    }
}
