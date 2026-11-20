namespace Spatium.Core.Flight
{
    /// <summary>
    /// A landing site's read-outs (UX §7.4 card, §12 "Site": <c>site.lat_rad</c>, <c>.lon_rad</c>, <c>.elevation_m</c>,
    /// <c>.slope_rad</c>, <c>.sun_elevation_rad</c>, <c>.range_m</c>, <c>.bearing_rad</c>, <c>.crossrange_next_pass_m</c>,
    /// <c>.time_next_pass_s</c>), an immutable value from <see cref="ILandingSiteReadouts"/>. SI; NaN where it does not apply
    /// (no vehicle, or the vehicle about another body).
    /// </summary>
    public readonly struct SiteReadout
    {
        public SiteReadout(double latitude, double longitude, double elevation, double slope, double sunElevation, double range, double bearing,
            double crossrangeNextPass, double timeNextPass)
        {
            Latitude = latitude;
            Longitude = longitude;
            Elevation = elevation;
            Slope = slope;
            SunElevation = sunElevation;
            Range = range;
            Bearing = bearing;
            CrossrangeNextPass = crossrangeNextPass;
            TimeNextPass = timeNextPass;
        }

        /// <summary>rad, body-fixed.</summary>
        public double Latitude { get; }

        /// <summary>rad, body-fixed, east positive.</summary>
        public double Longitude { get; }

        /// <summary>The terrain's height above the body's reference radius, m.</summary>
        public double Elevation { get; }

        /// <summary>The ground's slope over the lander's footprint: the largest angle of the terrain normal from the vertical at the centre and four points on the footprint's rim, rad.</summary>
        public double Slope { get; }

        /// <summary>The Sun's elevation above the site's horizon now, rad (the lighting rule: 7–20° at landing, reference mission §1.3).</summary>
        public double SunElevation { get; }

        /// <summary>Great-circle distance on the reference sphere from the point below the vehicle to the site, m.</summary>
        public double Range { get; }

        /// <summary>The site's bearing from the point below the vehicle, rad clockwise from north.</summary>
        public double Bearing { get; }

        /// <summary>The site's distance from the vehicle's orbit plane when the vehicle next passes it, m (+ north of the track).</summary>
        public double CrossrangeNextPass { get; }

        /// <summary>When the vehicle next passes the site (its nearest approach along the orbit), s since J2000.</summary>
        public double TimeNextPass { get; }
    }
}
