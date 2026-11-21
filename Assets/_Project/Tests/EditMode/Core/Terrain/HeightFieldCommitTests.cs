using NUnit.Framework;
using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Orbits;
using Spatium.Core.Simulation;
using Spatium.Core.Terrain;
using Spatium.Core.Vehicles;
using Spatium.Tests.EditMode.Core.Support;

namespace Spatium.Tests.EditMode.Core.Terrain
{
    /// <summary>
    /// A height field that finishes loading is staged, not applied: the commit phase applies it on a step boundary only while every
    /// free vehicle on that body is more than the clearance above both the old and the new ground (T10 review: the ground must not
    /// change under a vehicle at a moment set by load speed). A landed vehicle does not block it: it is re-seated on the new ground.
    /// </summary>
    public sealed class HeightFieldCommitTests
    {
        static readonly GeodeticCoordinate Site = new GeodeticCoordinate(0.0, 0.4, 0.0);

        [Test]
        public void A_staged_field_waits_while_a_vehicle_is_near_the_ground_and_is_applied_once_it_is_clear()
        {
            BodyCatalog catalog = TestBodies.CreateCatalog();
            var registry = new HeightFieldRegistry();
            var terrain = new HeightFieldTerrain(catalog, registry, new SphericalTerrain(catalog, null, null, 0.0));
            TestSimulation sim = TestSimulation.OverTerrain(terrain, TestLander.Catalog());
            VehicleState lander = TestLander.Place(sim, TestLander.Blueprint(0), TestBodies.Moon, Site, QuaternionD.Identity, 6000.0, Vector3d.Zero);
            var phase = new HeightFieldCommitPhase(registry, terrain, sim.Frames, catalog, HeightFieldCommitPhase.DefaultClearance);
            double radius = catalog.Get(TestBodies.Moon).Radius;

            registry.Register(TestBodies.Moon, Plateau(3000));
            phase.Step(sim.Universe, new StepContext(sim.Universe.Time, 0.02, 0));
            Assert.That(registry.TryGet(TestBodies.Moon, out _), Is.False, "≈ 3 km above the staged plateau: inside the 5 km clearance, it waits");
            Assert.That(terrain.HeightAt(TestBodies.Moon, Site), Is.EqualTo(0.0), "the ground has not moved");

            lander.Position = lander.Position.Normalized * (radius + 9000.0);
            phase.Step(sim.Universe, new StepContext(sim.Universe.Time, 0.02, 1));
            Assert.That(registry.TryGet(TestBodies.Moon, out _), Is.True, "6 km above the plateau: clear, applied");
            Assert.That(registry.StagedCount, Is.EqualTo(0));
            Assert.That(terrain.HeightAt(TestBodies.Moon, Site), Is.EqualTo(3000.0).Within(1e-6));
        }

        /// <summary>
        /// Review item 7: a landed vehicle used to block a staged field for ever. A lander landed and held on a 1 000 m plateau; a field
        /// moving that ground by Δh is staged. A flying vehicle 1 km above the ground still blocks it; once that one is clear the field is
        /// applied on the next step and the lander is re-seated: its radius moves by exactly Δh, it stays at rest on the turning ground,
        /// Landed and held (the hold keeps it at the new height on later steps).
        /// </summary>
        [TestCase(300.0)]
        [TestCase(-300.0)]
        public void Terrain_commit_while_landed_reseats_the_lander_by_the_change_in_ground_height(double change)
        {
            const double groundHeight = 1000.0;
            BodyCatalog catalog = TestBodies.CreateCatalog();
            var registry = new HeightFieldRegistry();
            var terrain = new HeightFieldTerrain(catalog, registry, new SphericalTerrain(catalog, null, null, 0.0));
            registry.Register(TestBodies.Moon, Plateau(groundHeight));
            registry.CommitStaged(TestBodies.Moon);
            TestSimulation sim = TestSimulation.OverTerrain(terrain, TestLander.Catalog());
            var ground = new GeodeticCoordinate(Site.Latitude, Site.Longitude, groundHeight);

            // Pads on the ground, at rest, held: one step lets the surface hold anchor it.
            VehicleState lander = TestLander.Place(sim, TestLander.Blueprint(0), TestBodies.Moon, ground, QuaternionD.Identity, 0.0, Vector3d.Zero);
            lander.Situation = Situation.Landed;
            sim.Steps(1);
            Assert.That(lander.SurfaceAnchor.IsSet, Is.True, "held");
            double before = lander.Position.Magnitude;

            // A free vehicle 1 km above the ground over the lander.
            var flyingAt = new GeodeticCoordinate(Site.Latitude, Site.Longitude, groundHeight + 1000.0);
            Vector3d flyingPosition = sim.Frames.SurfacePosition(TestBodies.Moon, flyingAt, sim.Universe.Time);
            VehicleState flying = sim.Factory.Create(TestLander.Blueprint(0), new VehiclePlacement(TestBodies.Moon,
                new StateVector(flyingPosition, sim.Frames.RotationVelocityAt(TestBodies.Moon, flyingPosition)), QuaternionD.Identity, Vector3d.Zero,
                Situation.Flying));
            var phase = new HeightFieldCommitPhase(registry, terrain, sim.Frames, catalog, HeightFieldCommitPhase.DefaultClearance);

            registry.Register(TestBodies.Moon, Plateau(groundHeight + change));
            phase.Step(sim.Universe, new StepContext(sim.Universe.Time, sim.Settings.FixedStep, 0));
            Assert.That(registry.StagedCount, Is.EqualTo(1), "the flying vehicle 1 km up still blocks the commit");
            Assert.That(lander.Position.Magnitude, Is.EqualTo(before), "the lander has not moved");

            flying.Position = flying.Position.Normalized * (catalog.Get(TestBodies.Moon).Radius + groundHeight + 20000.0);
            phase.Step(sim.Universe, new StepContext(sim.Universe.Time, sim.Settings.FixedStep, 1));
            Assert.That(registry.StagedCount, Is.EqualTo(0), "the free vehicle is clear and the landed one does not block: applied");
            Assert.That(terrain.HeightAt(TestBodies.Moon, ground), Is.EqualTo(groundHeight + change).Within(1e-6));
            AssertSeated(sim, lander, before + change);

            sim.Steps(50);
            AssertSeated(sim, lander, before + change);
        }

        static void AssertSeated(TestSimulation sim, VehicleState lander, double radius)
        {
            Assert.That(lander.Position.Magnitude, Is.EqualTo(radius).Within(1e-6), "moved by exactly the change in ground height");
            Vector3d surfaceVelocity = lander.Velocity - sim.Frames.RotationVelocityAt(TestBodies.Moon, lander.Position);
            Assert.That(surfaceVelocity.Magnitude, Is.LessThan(1e-9), "at rest on the ground");
            Assert.That(lander.Situation, Is.EqualTo(Situation.Landed));
            Assert.That(lander.SurfaceAnchor.IsSet, Is.True, "still held");
        }

        /// <summary>A plateau <paramref name="height"/> m high over the whole Moon (10° grid): exact under the interpolation.</summary>
        static BodyHeightField Plateau(double height)
        {
            const int columns = 37, rows = 19;
            var samples = new short[columns * rows];
            for (int i = 0; i < samples.Length; i++)
            {
                samples[i] = (short)height;
            }

            double step = 10 * MathD.DegreesToRadians;
            return new BodyHeightField(new HeightGrid(new HeightGridLayout(columns, rows, 0.5 * System.Math.PI, -System.Math.PI, -step, step), samples, 1.0, 0.0),
                null, 1);
        }
    }
}
