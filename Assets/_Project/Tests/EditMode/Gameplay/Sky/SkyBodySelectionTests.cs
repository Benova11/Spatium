using NUnit.Framework;
using Spatium.Core.Bodies;
using Spatium.Core.Terrain;
using Spatium.Gameplay.Sky;
using Spatium.Gameplay.Terrain;
using Spatium.Tests.EditMode.Core;
using UnityEngine;

namespace Spatium.Tests.EditMode.Gameplay.Sky
{
    /// <summary>
    /// Which body the sky draws as its planet and which as its companion (Sprint 4 T7, ADR-0021): the origin's body is the planet
    /// (so the hand-over is the sphere-of-influence change), a planet's companion is its moon, a moon's its planet; and while terrain patches draw a body with height data the sky's sphere sits under its lowest ground — never above
    /// the camera on the surface, never seen through the patches.
    /// </summary>
    public sealed class SkyBodySelectionTests
    {
        const double LowestGround = -9200.0;

        sealed class FakeFields : IHeightFieldSource
        {
            public bool MoonHasField = true;

            public bool TryGet(BodyId body, out BodyHeightField field)
            {
                field = null;
                return MoonHasField && body == TestBodies.Moon;
            }
        }

        sealed class FakeRelief : ITerrainRelief
        {
            public double LowestGround(BodyId body) => body == TestBodies.Moon ? SkyBodySelectionTests.LowestGround : 0.0;
        }

        static (SkyBodySelection selection, TerrainSettings settings) Create(FakeFields fields)
        {
            BodyCatalog catalog = TestBodies.CreateCatalog();
            var settings = ScriptableObject.CreateInstance<TerrainSettings>();
            return (new SkyBodySelection(catalog, new TerrainActivation(fields, catalog, new FakeRelief(), settings)), settings);
        }

        [Test]
        public void The_origins_body_is_the_planet_and_its_moon_or_parent_the_companion()
        {
            (SkyBodySelection selection, TerrainSettings settings) = Create(new FakeFields());

            SkyBodies fromEarth = selection.Select(TestBodies.Earth, 200000);
            Assert.That(fromEarth.Planet, Is.EqualTo(TestBodies.Earth));
            Assert.That(fromEarth.Companion, Is.EqualTo(TestBodies.Moon), "the Earth's moon");

            SkyBodies fromMoon = selection.Select(TestBodies.Moon, 100000);
            Assert.That(fromMoon.Planet, Is.EqualTo(TestBodies.Moon), "inside the Moon's sphere of influence the airless Moon is the sky's planet");
            Assert.That(fromMoon.Companion, Is.EqualTo(TestBodies.Earth), "a moon looks back at its planet");

            Assert.That(selection.Select(TestBodies.Sun, 1e9).Companion, Is.EqualTo(TestBodies.Earth), "the root's first planet");
            Object.DestroyImmediate(settings);
        }

        [Test]
        public void While_patches_draw_the_ground_the_skys_sphere_sits_under_the_lowest_ground()
        {
            (SkyBodySelection selection, TerrainSettings settings) = Create(new FakeFields());
            double below = settings.ActivationAltitude - 1.0, above = settings.ActivationAltitude + 1.0;

            Assert.That(selection.Select(TestBodies.Moon, above).PlanetRadius, Is.EqualTo(TestBodies.MoonRadius), "above the hand-over: the datum sphere");
            Assert.That(selection.Select(TestBodies.Moon, below).PlanetRadius,
                Is.EqualTo(TestBodies.MoonRadius + LowestGround - settings.SkyGroundMargin), "below: under the lowest ground");
            // On the mare floor (−1.9 km) the camera stays above the sky's sphere.
            Assert.That(selection.Select(TestBodies.Moon, -1940).PlanetRadius, Is.LessThan(TestBodies.MoonRadius - 1940));
            Assert.That(selection.Select(TestBodies.Earth, 0).PlanetRadius, Is.EqualTo(TestBodies.EarthRadius), "no height data: the Earth keeps its sphere");
            Object.DestroyImmediate(settings);
        }

        [Test]
        public void A_body_without_height_data_keeps_the_skys_sphere_at_every_altitude()
        {
            (SkyBodySelection selection, TerrainSettings settings) = Create(new FakeFields { MoonHasField = false });
            Assert.That(selection.Select(TestBodies.Moon, 50).PlanetRadius, Is.EqualTo(TestBodies.MoonRadius));
            Object.DestroyImmediate(settings);
        }
    }
}
