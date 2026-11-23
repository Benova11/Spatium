using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Orbits;

namespace Spatium.Tests.EditMode.Core
{
    /// <summary>
    /// A Sun/Earth/Moon catalog from published values, for tests only (spec §3: test data, not a second home
    /// for tunables). Sources:
    /// <list type="bullet">
    /// <item>μ: Sun 1.32712440018e20 (DE405/IERS), Earth 3.986004418e14 (WGS-84/IERS), Moon 4.902800e12 (DE440).</item>
    /// <item>Radii: Sun 6.957e8 (IAU 2015 nominal), Earth 6.3781366e6 (equatorial, IERS), Moon 1.7374e6 (mean).</item>
    /// <item>Earth: rotation period 86164.0989 s — the stellar day (ERA rate 1.00273781191135448 turns per UT1 day); the
    /// frame is fixed at J2000 with no precession, so the mean sidereal day 86164.0905 s (which includes precession) would
    /// drift 0.4° by 2031; obliquity 23.4392911° (IAU 1980 at J2000); Greenwich mean sidereal
    /// angle at J2000 280.46061837° (Meeus 12.4). Heliocentric mean elements at J2000 (Standish, JPL "Approximate
    /// Positions of the Planets", Table 1, EM barycentre): a = 1.00000261 AU, e = 0.01671123, i ≈ 0 (taken as 0, so
    /// Ω = 0), ϖ = 102.93768193°, L = 100.46457166° → ω = ϖ, M = L − ϖ.</item>
    /// <item>Moon (about the Earth, J2000 ecliptic): a = 384 748 km (the mean semi-major axis: with μ_E + μ_M it gives the
    /// sidereal month 27.321661 d; the conventional 384 400 km gives 27.2845 d and puts the Moon ~200° off by 2031),
    /// e = 0.0549, i = 5.145°. Mean elements re-epoched to the game's start <see cref="GameEpoch"/> (2031-03-18 14:40 UTC,
    /// T = 0.3120906533 Julian centuries) from Meeus ch. 47 (ELP-2000/82) mean arguments of date, precessed to the J2000
    /// ecliptic by subtracting p_A = 1.396971°·T from the longitudes: L′ = 297.0877703°, M′ = 24.2705533°,
    /// F = 56.1050549°, Ω = 240.9829105° → ω = F − M′ = 31.8345016°, M = M′. Fixed elements: no apsidal or nodal motion,
    /// so the position drifts by up to ~3° within weeks (design spec §8). Rotation: synchronous, period = the Kepler period
    /// 2π√(a³/(μ_E + μ_M)); axis tilted 1.543° from ecliptic north away from the orbit pole (Cassini state, node at the
    /// epoch); rotation angle at J2000 157.3546651° so that body +X (lon 0) faces the Earth on average: angle(t) =
    /// ω + M(t) + 180° measured from the ascending node, which is the zero-angle X of this pole.</item>    /// <item>Sun: sidereal rotation 25.38 d; pole tilted 7.25° to the ecliptic, node 75.76° (Carrington).</item>
    /// </list>
    /// </summary>
    public static class TestBodies
    {
        public const double AstronomicalUnit = 1.495978707e11;
        public const double Day = 86400.0;

        public const double SunMu = 1.32712440018e20;
        public const double EarthMu = 3.986004418e14;
        public const double MoonMu = 4.902800e12;

        /// <summary>The game's start, 2031-03-18 14:40 UTC, s after J2000 (the Moon's element epoch).</summary>
        public const double GameEpoch = 984_883_200.0;

        public const double MoonSemiMajorAxis = 3.84748e8;

        public const double EarthRadius = 6.3781366e6;
        public const double MoonRadius = 1.7374e6;
        public const double EarthSiderealDay = 86164.0989;
        public const double EarthObliquity = 23.4392911 * MathD.DegreesToRadians;

        public static readonly BodyId Sun = new BodyId("sun");
        public static readonly BodyId Earth = new BodyId("earth");
        public static readonly BodyId Moon = new BodyId("moon");

        /// <summary>Earth's north pole in the J2000 ecliptic axes: the equatorial pole rotated by the obliquity about +X.</summary>
        public static Vector3d EarthPole => new Vector3d(0.0, System.Math.Sin(EarthObliquity), System.Math.Cos(EarthObliquity));

        /// <summary>
        /// The Earth's air: the US Standard Atmosphere 1976 (NOAA/NASA/USAF, NOAA-S/T 76-1562). Seven layers to 86 km
        /// geometric (84.852 km geopotential, r₀ = 6 356 766 m, g₀ = 9.80665, R = 287.05287 J/(kg·K), γ = 1.4, p₀ = 101 325 Pa),
        /// then the 1976 table's state at 90–140 km every 10 km as an exponential tail (ρ and p log-linear, T linear between
        /// nodes; exact at the nodes, at the 5 km points between them within ρ 8.3 % / p 6.4 % — worst at 115 km, ≤ 0.2 % /
        /// 1.4 % below 100 km); vacuum above 140 km. Mirrors the
        /// Earth asset seeded by <c>EditorTools/Content/UniverseContentBuilder.cs</c> (the home of the numbers).
        /// </summary>
        public static AtmosphereDefinition EarthAtmosphere() => new AtmosphereDefinition(
            140_000.0, 101325.0, 287.05287, 1.4, 9.80665, 6_356_766.0,
            new[]
            {
                new AtmosphereLayer(0, 288.15, -0.0065),
                new AtmosphereLayer(11000, 216.65, 0),
                new AtmosphereLayer(20000, 216.65, 0.001),
                new AtmosphereLayer(32000, 228.65, 0.0028),
                new AtmosphereLayer(47000, 270.65, 0),
                new AtmosphereLayer(51000, 270.65, -0.0028),
                new AtmosphereLayer(71000, 214.65, -0.002),
            },
            86_000.0,
            new[]
            {
                new AtmosphereTailNode(90_000, 186.867, 1.8435e-1, 3.4400e-6),
                new AtmosphereTailNode(100_000, 195.081, 3.2012e-2, 5.6044e-7),
                new AtmosphereTailNode(110_000, 240.000, 7.1493e-3, 9.6734e-8),
                new AtmosphereTailNode(120_000, 360.000, 2.5366e-3, 2.2199e-8),
                new AtmosphereTailNode(130_000, 469.268, 1.2503e-3, 8.1494e-9),
                new AtmosphereTailNode(140_000, 559.627, 7.2029e-4, 3.8313e-9),
            },
            new EntryCorridor(121_900.0, -7.4 * MathD.DegreesToRadians, -5.2 * MathD.DegreesToRadians,
                new EntryFootprint(2_500_000.0, 1_400_000.0, 3_500_000.0, 850.0)),
            Spatium.Core.Thermal.SuttonGraves.EarthAir);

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
                earthOrbit, EarthAtmosphere()).WithGroundStations(GroundStations());

            double moonNode = 240.9829105 * deg;
            var moonOrbit = new OrbitalElements(
                MoonSemiMajorAxis, 0.0549, 5.145 * deg, moonNode, 31.8345016 * deg, 24.2705533 * deg, GameEpoch);
            double moonPoleTilt = 1.543 * deg;
            var moonPole = new Vector3d(
                -System.Math.Sin(moonPoleTilt) * System.Math.Sin(moonNode), System.Math.Sin(moonPoleTilt) * System.Math.Cos(moonNode), System.Math.Cos(moonPoleTilt));
            double moonRotation = MathD.TwoPi * System.Math.Sqrt(MoonSemiMajorAxis * MoonSemiMajorAxis * MoonSemiMajorAxis / (EarthMu + MoonMu));
            var moon = new CelestialBodyDefinition(
                Moon, "Moon", Earth, MoonMu, MoonRadius, moonRotation, 157.3546651 * deg, moonPole,
                moonOrbit, AtmosphereDefinition.None);

            // Deliberately authored child-first: the catalog must order parents before children itself.
            return new BodyCatalog(new[] { moon, earth, sun });
        }

        /// <summary>
        /// The Earth's three DSN-like stations (M6 brief §3; producer decision; the universe asset's): Goldstone 35.4° N 116.9° W, Madrid
        /// 40.4° N 4.3° W, Canberra 35.4° S 149.0° E; 34 m at η 0.6, 10° mask.
        /// </summary>
        public static GroundStationDefinition[] GroundStations()
        {
            const double deg = MathD.DegreesToRadians, dish = 34.0, efficiency = 0.6, mask = 10 * deg;
            return new[]
            {
                new GroundStationDefinition("Goldstone", 35.4 * deg, -116.9 * deg, 0, dish, efficiency, mask),
                new GroundStationDefinition("Madrid", 40.4 * deg, -4.3 * deg, 0, dish, efficiency, mask),
                new GroundStationDefinition("Canberra", -35.4 * deg, 149.0 * deg, 0, dish, efficiency, mask),
            };
        }
    }
}
