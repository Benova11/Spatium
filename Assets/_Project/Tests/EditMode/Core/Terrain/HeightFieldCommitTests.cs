using NUnit.Framework;
using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Simulation;
using Spatium.Core.Terrain;
using Spatium.Core.Vehicles;
using Spatium.Tests.EditMode.Core.Support;

namespace Spatium.Tests.EditMode.Core.Terrain
{
    /// <summary>
    /// A height field that finishes loading is staged, not applied: the commit phase applies it on a step boundary only while every
    /// vehicle on that body is more than the clearance above both the old and the new ground (T10 review: the ground must not
    /// change under a vehicle at a moment set by load speed).
    /// </summary>
    public sealed class HeightFieldCommitTests
    {
        [Test]
        public void A_staged_field_waits_while_a_vehicle_is_near_the_ground_and_is_applied_once_it_is_clear()
        {
            // A 3 km plateau over the whole Moon (10° grid).
            const int columns = 37, rows = 19;
            var samples = new short[columns * rows];
            for (int i = 0; i < samples.Length; i++)
            {
                samples[i] = 3000;
            }

            double step = 10 * MathD.DegreesToRadians;
            var field = new BodyHeightField(new HeightGrid(new HeightGridLayout(columns, rows, 0.5 * System.Math.PI, -System.Math.PI, -step, step), samples, 1.0, 0.0),
                null, 1);
            BodyCatalog catalog = TestBodies.CreateCatalog();
            var registry = new HeightFieldRegistry();
            var terrain = new HeightFieldTerrain(catalog, registry, new SphericalTerrain(catalog, null, null, 0.0));
            TestSimulation sim = TestSimulation.OverTerrain(terrain, TestLander.Catalog());
            var site = new GeodeticCoordinate(0.0, 0.4, 0.0);
            VehicleState lander = TestLander.Place(sim, TestLander.Blueprint(0), TestBodies.Moon, site, QuaternionD.Identity, 6000.0, Vector3d.Zero);
            var phase = new HeightFieldCommitPhase(registry, terrain, sim.Frames, catalog, HeightFieldCommitPhase.DefaultClearance);
            double radius = catalog.Get(TestBodies.Moon).Radius;

            registry.Register(TestBodies.Moon, field);
            phase.Step(sim.Universe, new StepContext(sim.Universe.Time, 0.02, 0));
            Assert.That(registry.TryGet(TestBodies.Moon, out _), Is.False, "≈ 3 km above the staged plateau: inside the 5 km clearance, it waits");
            Assert.That(terrain.HeightAt(TestBodies.Moon, site), Is.EqualTo(0.0), "the ground has not moved");

            lander.Position = lander.Position.Normalized * (radius + 9000.0);
            phase.Step(sim.Universe, new StepContext(sim.Universe.Time, 0.02, 1));
            Assert.That(registry.TryGet(TestBodies.Moon, out _), Is.True, "6 km above the plateau: clear, applied");
            Assert.That(registry.StagedCount, Is.EqualTo(0));
            Assert.That(terrain.HeightAt(TestBodies.Moon, site), Is.EqualTo(3000.0).Within(1e-6));
        }
    }
}
