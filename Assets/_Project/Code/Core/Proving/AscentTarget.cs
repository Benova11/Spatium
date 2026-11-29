using System;
using Spatium.Core.Bodies;

namespace Spatium.Core.Proving
{
    /// <summary>
    /// Where an ascent goes (immutable, SI): a circular orbit of <see cref="Altitude"/> over the site's body at <see cref="Inclination"/> to its
    /// equator, entered northbound from the site (the ascending pass). An inclination below the site's latitude cannot be flown directly
    /// (it needs a plane change); the launch azimuth is due east for an inclination equal to the latitude.
    /// </summary>
    public sealed class AscentTarget
    {
        public AscentTarget(double altitude, double inclination)
        {
            if (!(altitude > 0)) throw new ArgumentOutOfRangeException(nameof(altitude));
            if (!(inclination >= 0) || inclination > System.Math.PI) throw new ArgumentOutOfRangeException(nameof(inclination));
            Altitude = altitude;
            Inclination = inclination;
        }

        /// <summary>Circular orbit altitude over the body's reference radius, m.</summary>
        public double Altitude { get; }

        /// <summary>Orbit normal to the body's north pole, rad (0..π; above π/2 retrograde, e.g. sun-synchronous ≈ 97°).</summary>
        public double Inclination { get; }

        /// <summary>Due east from <paramref name="site"/>: the lowest inclination it reaches directly (its latitude).</summary>
        public static AscentTarget DueEast(ILaunchSite site, double altitude) => new AscentTarget(altitude, System.Math.Abs(site.Location.Latitude));

        public override string ToString() => $"{Altitude / 1000:F0} km circular at {Inclination * 180 / System.Math.PI:F1}°";
    }
}
