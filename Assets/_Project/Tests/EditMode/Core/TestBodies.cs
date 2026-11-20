using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Orbits;

namespace Spatium.Tests.EditMode.Core
{
    /// <summary>
    /// A Sun/Earth/Moon catalog from published values, for tests only (spec §3: test data, not a second home
    /// for tunables). Sources:
    /// <list type="bullet">
    /// <item>μ: Sun 1.32712440018e20 (DE405/IERS), Earth 3.986004418e14 (WGS-84/IERS), Moon 4.9048695e12 (DE421).</item>
    /// <item>Radii: Sun 6.957e8 (IAU 2015 nominal), Earth 6.3781366e6 (equatorial, IERS), Moon 1.7374e6 (mean).</item>
    /// <item>Earth: sidereal day 86164.0905 s; obliquity 23.4392911° (IAU 1980 at J2000); Greenwich mean sidereal
    /// angle at J2000 280.46061837° (Meeus 12.4). Heliocentric mean elements at J2000 (Standish, JPL "Approximate
    /// Positions of the Planets", Table 1, EM barycentre): a = 1.00000261 AU, e = 0.01671123, i ≈ 0 (taken as 0, so
    /// Ω = 0), ϖ = 102.93768193°, L = 100.46457166° → ω = ϖ, M = L − ϖ.</item>
    /// <item>Moon (about the Earth, J2000 ecliptic): a = 384 400 km, e = 0.0549, i = 5.145°; mean arguments at J2000
    /// from Meeus ch. 47 (ELP-2000/82): Ω = 125.0445479°, ϖ = L′ − M′ = 83.3530513° → ω = ϖ − Ω, M′ = 134.9633964°.
    /// Rotation: sidereal 27.321661 d (synchronous); axis ecliptic north tilted 1.543° away from the orbit pole
    /// (Cassini state); prime-meridian angle 38.3213° (IAU W₀, approximate here).</item>
    /// <item>Sun: sidereal rotation 25.38 d; pole tilted 7.25° to the ecliptic, node 75.76° (Carrington).</item>
    /// </list>
    /// </summary>
    public static class TestBodies
    {
        public const double AstronomicalUnit = 1.495978707e11;
        public const double Day = 86400.0;

        public const double SunMu = 1.32712440018e20;
        public const double EarthMu = 3.986004418e14;
        public const double MoonMu = 4.9048695e12;

        public const double EarthRadius = 6.3781366e6;
        public const double MoonRadius = 1.7374e6;
        public const double EarthSiderealDay = 86164.0905;
        public const double EarthObliquity = 23.4392911 * MathD.DegreesToRadians;

        public static readonly BodyId Sun = new BodyId("sun");
        public static readonly BodyId Earth = new BodyId("earth");
        public static readonly BodyId Moon = new BodyId("moon");

        /// <summary>Earth's north pole in the J2000 ecliptic axes: the equatorial pole rotated by the obliquity about +X.</summary>
        public static Vector3d EarthPole => new Vector3d(0.0, System.Math.Sin(EarthObliquity), System.Math.Cos(EarthObliquity));

        public static BodyCatalog CreateCatalog()
        {
            const double deg = MathD.DegreesToRadians;

            double sunPoleTilt = 7.25 * deg;
            double sunNode = 75.76 * deg;
            var sun = new CelestialBodyDefinition(
                Sun, "Sun", BodyId.None, SunMu, 6.957e8, 25.38 * Day, 0.0,
                new Vector3d(System.Math.Sin(sunPoleTilt) * System.Math.Sin(sunNode), -System.Math.Sin(sunPoleTilt) * System.Math.Cos(sunNode), System.Math.Cos(sunPoleTilt)),
                default, AtmosphereDefinition.None);

            var earthOrbit = new OrbitalElements(
                1.00000261 * AstronomicalUnit, 0.01671123, 0.0, 0.0,
                102.93768193 * deg, (100.46457166 - 102.93768193) * deg, 0.0);
            var earth = new CelestialBodyDefinition(
                Earth, "Earth", Sun, EarthMu, EarthRadius, EarthSiderealDay, 280.46061837 * deg, EarthPole,
                earthOrbit, new AtmosphereDefinition(140_000.0));

            double moonNode = 125.0445479 * deg;
            double moonPerigee = 83.3530513 * deg;
            var moonOrbit = new OrbitalElements(
                3.844e8, 0.0549, 5.145 * deg, moonNode, MathD.WrapTwoPi(moonPerigee - moonNode), 134.9633964 * deg, 0.0);
            double moonPoleTilt = 1.543 * deg;
            var moonPole = new Vector3d(
                -System.Math.Sin(moonPoleTilt) * System.Math.Sin(moonNode), System.Math.Sin(moonPoleTilt) * System.Math.Cos(moonNode), System.Math.Cos(moonPoleTilt));
            var moon = new CelestialBodyDefinition(
                Moon, "Moon", Earth, MoonMu, MoonRadius, 27.321661 * Day, 38.3213 * deg, moonPole,
                moonOrbit, AtmosphereDefinition.None);

            // Deliberately authored child-first: the catalog must order parents before children itself.
            return new BodyCatalog(new[] { moon, earth, sun });
        }
    }
}
