using Spatium.Core.Bodies;

namespace Spatium.Core.Contact
{
    /// <summary>
    /// A landed vehicle's stay (UX return-and-entry §5.1 SURFACE block, §17 <c>surface_stay.*</c>): where it stands, how long, and the
    /// sky — the Sun's and the parent body's elevation and azimuth seen from the site, the Sun's rate, the parent's phase. SI (rad, s,
    /// m, rad/s); an immutable value.
    /// </summary>
    public readonly struct SurfaceStayReadout
    {
        public SurfaceStayReadout(double landedFor, double latitude, double longitude, double elevation, double sunElevation, double sunAzimuth,
            double sunElevationRate, BodyId parent, double parentElevation, double parentAzimuth, double parentPhase, bool parentWaxing)
        {
            LandedFor = landedFor;
            Latitude = latitude;
            Longitude = longitude;
            Elevation = elevation;
            SunElevation = sunElevation;
            SunAzimuth = sunAzimuth;
            SunElevationRate = sunElevationRate;
            Parent = parent;
            ParentElevation = parentElevation;
            ParentAzimuth = parentAzimuth;
            ParentPhase = parentPhase;
            ParentWaxing = parentWaxing;
        }

        /// <summary><c>surface_stay.landed_s</c>: since touchdown, s.</summary>
        public double LandedFor { get; }

        /// <summary><c>site.lat</c>, rad.</summary>
        public double Latitude { get; }

        /// <summary><c>site.lon</c>, rad, east-positive.</summary>
        public double Longitude { get; }

        /// <summary><c>site.elevation_m</c>: the ground under the vehicle above the body's datum, m.</summary>
        public double Elevation { get; }

        /// <summary>The Sun's elevation above the local horizon, rad.</summary>
        public double SunElevation { get; }

        /// <summary>The Sun's azimuth, rad, from north through east.</summary>
        public double SunAzimuth { get; }

        /// <summary>The Sun's elevation rate, rad/s (+ rising).</summary>
        public double SunElevationRate { get; }

        /// <summary>The reference body's parent below the star (the Earth from the Moon); none on a planet.</summary>
        public BodyId Parent { get; }

        /// <summary>The parent's elevation, rad.</summary>
        public double ParentElevation { get; }

        /// <summary>The parent's azimuth, rad.</summary>
        public double ParentAzimuth { get; }

        /// <summary>The parent's illuminated fraction seen from the site, 0..1.</summary>
        public double ParentPhase { get; }

        /// <summary>The parent's illuminated fraction is growing.</summary>
        public bool ParentWaxing { get; }
    }
}
