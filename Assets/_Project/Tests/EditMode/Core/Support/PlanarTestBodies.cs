using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Orbits;

namespace Spatium.Tests.EditMode.Core.Support
{
    /// <summary>
    /// The M4 brief's planar test catalog (§C, §G "planar test catalog: e = i = 0"): the Earth as the root, with its equator in
    /// the X–Y plane (pole +Z), and the Moon on a circular orbit of a = 384,748 km in that plane, at longitude 0 at t = 0.
    /// μ and radii as <see cref="TestBodies"/> (published values). The Moon is airless and rotates synchronously.
    /// </summary>
    public static class PlanarTestBodies
    {
        public static readonly BodyId Earth = TestBodies.Earth;
        public static readonly BodyId Moon = TestBodies.Moon;

        /// <summary>The planar catalog (the Moon at the brief's a = 384,748 km).</summary>
        public static BodyCatalog CreateCatalog() => CreateCatalog(TestBodies.MoonSemiMajorAxis);

        /// <summary>The planar catalog with the Moon on a circle of radius <paramref name="moonDistance"/>, m (e.g. the real Moon's D at an epoch).</summary>
        public static BodyCatalog CreateCatalog(double moonDistance)
        {
            var earth = new CelestialBodyDefinition(
                Earth, "Earth", BodyId.None, TestBodies.EarthMu, TestBodies.EarthRadius, TestBodies.EarthSiderealDay, 0.0, Vector3d.UnitZ,
                default, TestBodies.EarthAtmosphere());
            double a = moonDistance;
            double month = MathD.TwoPi * System.Math.Sqrt(a * a * a / (TestBodies.EarthMu + TestBodies.MoonMu));
            var moon = new CelestialBodyDefinition(
                Moon, "Moon", Earth, TestBodies.MoonMu, TestBodies.MoonRadius, month, 0.0, Vector3d.UnitZ,
                new OrbitalElements(a, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0), AtmosphereDefinition.None);
            return new BodyCatalog(new[] { earth, moon });
        }
    }
}
