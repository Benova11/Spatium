using NUnit.Framework;
using Spatium.Core.Math;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;
using Spatium.Tests.EditMode.Core.Support;

namespace Spatium.Tests.EditMode.Core.Vehicles
{
    public sealed class SeparationTests
    {
        static Vector3d LinearMomentum(UniverseState universe, TestSimulation sim)
        {
            Vector3d p = Vector3d.Zero;
            foreach (VehicleState v in universe.Vehicles)
            {
                p += v.Velocity * sim.Mass.Get(v).Mass;
            }

            return p;
        }

        /// <summary>Total angular momentum about the BCI origin: orbital (r × m v) plus spin (R I ω).</summary>
        static Vector3d AngularMomentum(UniverseState universe, TestSimulation sim)
        {
            Vector3d l = Vector3d.Zero;
            foreach (VehicleState v in universe.Vehicles)
            {
                MassProperties mp = sim.Mass.Get(v);
                l += Vector3d.Cross(v.Position, v.Velocity * mp.Mass) + v.Attitude.Rotate(mp.Inertia * v.AngularVelocity);
            }

            return l;
        }

        [Test]
        public void Separation_conserves_linear_and_angular_momentum()
        {
            TestSimulation sim = TestSimulation.FreeSpace();
            VehicleState vehicle = sim.Factory.Create(TestParts.TwoStage(), new VehiclePlacement(
                TestSimulation.Body,
                new Spatium.Core.Orbits.StateVector(new Vector3d(6.7e6, 1.2e5, -3.0e4), new Vector3d(120, 7600, 35)),
                QuaternionD.AxisAngle(new Vector3d(1, 2, 3), 0.7),
                new Vector3d(0.12, -0.31, 0.05),
                Situation.Flying));

            Vector3d p0 = LinearMomentum(sim.Universe, sim);
            Vector3d l0 = AngularMomentum(sim.Universe, sim);
            sim.Separation.Separate(sim.Universe, vehicle, TestParts.Decoupler, TestParts.DecouplerImpulse);
            Vector3d p1 = LinearMomentum(sim.Universe, sim);
            Vector3d l1 = AngularMomentum(sim.Universe, sim);

            Assert.That(sim.Universe.Vehicles.Count, Is.EqualTo(2));
            Assert.That((p1 - p0).Magnitude / p0.Magnitude, Is.LessThan(1e-9), $"linear momentum {p0} → {p1}");
            Assert.That((l1 - l0).Magnitude / l0.Magnitude, Is.LessThan(1e-9), $"angular momentum {l0} → {l1}");
        }

        [Test]
        public void Ejection_impulse_gives_the_expected_relative_speed_along_the_connection_axis()
        {
            TestSimulation sim = TestSimulation.FreeSpace();
            VehicleState upper = sim.SpawnFlying(TestParts.TwoStage());
            sim.Universe.ActiveVehicleId = upper.Id;

            VehicleState lower = sim.Separation.Separate(sim.Universe, upper, TestParts.Decoupler, TestParts.DecouplerImpulse);

            double mUpper = TestParts.PodMass + TestParts.TankS2Dry + TestParts.TankS2Lox + TestParts.TankS2Rp1 + TestParts.EngineS2Dry;
            double mLower = TestParts.DecouplerDry + TestParts.TankS1Dry + TestParts.TankS1Lox + TestParts.TankS1Rp1 + TestParts.EngineS1Dry + TestParts.ClampDry;
            Assert.That(sim.Mass.Get(upper).Mass, Is.EqualTo(mUpper).Within(1e-9));
            Assert.That(sim.Mass.Get(lower).Mass, Is.EqualTo(mLower).Within(1e-9));

            // J (1/m_a + 1/m_b), the lower stage pushed down the stack (−Z), the upper up; no spin from an on-axis push.
            Vector3d relative = lower.Velocity - upper.Velocity;
            double expected = TestParts.DecouplerImpulse * (1 / mUpper + 1 / mLower);
            Assert.That(relative.Magnitude, Is.EqualTo(expected).Within(1e-9).Percent);
            Assert.That(Vector3d.Angle(relative, -Vector3d.UnitZ), Is.LessThan(1e-12));
            Assert.That(upper.AngularVelocity.Magnitude + lower.AngularVelocity.Magnitude, Is.LessThan(1e-15));

            // The pod's half keeps the id and stays active; the new vehicle carries the decoupler (it stays with its children).
            Assert.That(sim.Universe.ActiveVehicleId, Is.EqualTo(upper.Id));
            Assert.That(upper.IndexOfPart(TestParts.Pod), Is.GreaterThanOrEqualTo(0));
            Assert.That(lower.IndexOfPart(TestParts.Decoupler), Is.GreaterThanOrEqualTo(0));
            Assert.That(lower.Id, Is.Not.EqualTo(upper.Id));
            Assert.That(sim.Events.Separations.Count, Is.EqualTo(1));
            Assert.That(sim.Events.Separations[0].Vehicle, Is.EqualTo(upper.Id));
            Assert.That(sim.Events.Separations[0].Separated, Is.EqualTo(lower.Id));
        }

        /// <summary>
        /// LV-1's fairing stands on the adapter's base plane: it is ejected along its own node's outward direction, forward
        /// along the stack, away from what it enclosed — never aft into the stack. Coasting in free space, the two centres of
        /// mass then separate monotonically over the next 2 s.
        /// </summary>
        [Test]
        public void A_fairing_is_ejected_forward_away_from_the_stack_and_the_pieces_separate()
        {
            TestSimulation sim = TestSimulation.FreeSpace();
            VehicleState vehicle = sim.SpawnFlying(TestVehicles.Lv1());
            VehicleState fairing = sim.Separation.Separate(sim.Universe, vehicle, TestVehicles.Lv1Fairing, 3000);

            Vector3d nose = vehicle.Attitude.Rotate(Vector3d.UnitZ);
            Assert.That(Vector3d.Dot(fairing.Velocity - vehicle.Velocity, nose), Is.GreaterThan(0), "the fairing moves off forward");

            double distance = Vector3d.Distance(fairing.Position, vehicle.Position);
            for (int i = 0; i < 100; i++)
            {
                sim.Steps(1);
                double now = Vector3d.Distance(fairing.Position, vehicle.Position);
                Assert.That(now, Is.GreaterThan(distance), $"centres separating at step {i}");
                distance = now;
            }
        }
    }
}
