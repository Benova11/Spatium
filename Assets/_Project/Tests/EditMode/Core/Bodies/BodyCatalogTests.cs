using System;
using NUnit.Framework;
using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Orbits;

namespace Spatium.Tests.EditMode.Core.Bodies
{
    public sealed class BodyCatalogTests
    {
        [Test]
        public void Spheres_of_influence_match_the_published_radii()
        {
            BodyCatalog catalog = TestBodies.CreateCatalog();

            // Laplace SOI: Earth ≈ 9.25e8 m, Moon ≈ 6.6e7 m (e.g. Curtis, Orbital Mechanics, Table A.2).
            Assert.That(catalog.Get(TestBodies.Earth).SphereOfInfluenceRadius, Is.EqualTo(9.25e8).Within(0.5).Percent);
            Assert.That(catalog.Get(TestBodies.Moon).SphereOfInfluenceRadius, Is.EqualTo(6.6e7).Within(1).Percent);
            Assert.That(catalog.Get(TestBodies.Sun).SphereOfInfluenceRadius, Is.EqualTo(double.PositiveInfinity));
        }

        [Test]
        public void Bodies_are_ordered_parents_before_children()
        {
            BodyCatalog catalog = TestBodies.CreateCatalog(); // authored moon, earth, sun

            Assert.That(catalog.Root, Is.EqualTo(TestBodies.Sun));
            Assert.That(catalog.Bodies[0].Id, Is.EqualTo(TestBodies.Sun));
            Assert.That(catalog.Bodies[1].Id, Is.EqualTo(TestBodies.Earth));
            Assert.That(catalog.Bodies[2].Id, Is.EqualTo(TestBodies.Moon));
            Assert.That(catalog.ChildrenOf(TestBodies.Earth), Is.EqualTo(new[] { TestBodies.Moon }));
        }

        [Test]
        public void An_unknown_parent_is_rejected()
        {
            var orphan = new CelestialBodyDefinition(
                new BodyId("phobos"), "Phobos", new BodyId("mars"), 7.1e5, 1.1e4, 27_554.0, 0.0, Vector3d.UnitZ,
                new OrbitalElements(9.376e6, 0.0151, 0.0, 0.0, 0.0, 0.0, 0.0), AtmosphereDefinition.None);
            var sun = new CelestialBodyDefinition(
                TestBodies.Sun, "Sun", BodyId.None, TestBodies.SunMu, 6.957e8, 2.2e6, 0.0, Vector3d.UnitZ, default, AtmosphereDefinition.None);

            Assert.Throws<ArgumentException>(() => new BodyCatalog(new[] { sun, orphan }));
        }
    }
}
