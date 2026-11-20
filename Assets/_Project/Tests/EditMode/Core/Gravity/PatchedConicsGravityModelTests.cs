using NUnit.Framework;
using Spatium.Core.Bodies;
using Spatium.Core.Gravity;
using Spatium.Core.Math;
using Spatium.Core.Orbits;

namespace Spatium.Tests.EditMode.Core.Gravity
{
    public sealed class PatchedConicsGravityModelTests
    {
        const double ArrivalTime = 2.0e7; // ~ 2000-08-20

        BodyCatalog _catalog;
        IOrbitMath _math;
        IEphemeris _ephemeris;
        IGravityModel _gravity;

        [SetUp]
        public void SetUp()
        {
            _catalog = TestBodies.CreateCatalog();
            _math = new KeplerOrbitMath();
            _ephemeris = new KeplerEphemeris(_catalog, _math);
            _gravity = new PatchedConicsGravityModel(_catalog, _ephemeris, _math);
        }

        [Test]
        public void Coast_is_Kepler_propagation_about_the_reference_body()
        {
            StateVector s = TestTrajectories.TranslunarInjection(_ephemeris, ArrivalTime, 0.0, out double t0);
            StateVector expected = _math.Propagate(s, TestBodies.EarthMu, 12_345.0);

            Assert.That(_gravity.Coast(TestBodies.Earth, s, t0, 12_345.0), Is.EqualTo(expected));
        }

        [Test]
        public void Translunar_coast_enters_the_Moon_SOI_continuously()
        {
            StateVector s = TestTrajectories.TranslunarInjection(_ephemeris, ArrivalTime, -1.5e7, out double t0);
            double horizon = ArrivalTime - t0 + 2 * TestBodies.Day;

            Assert.That(_gravity.TryFindReferenceChange(TestBodies.Earth, s, t0, horizon, out ReferenceChange change), Is.True);
            Assert.That(change.NewBody, Is.EqualTo(TestBodies.Moon));
            Assert.That(change.Time, Is.InRange(t0 + 3 * TestBodies.Day, ArrivalTime));

            double moonSoi = _catalog.Get(TestBodies.Moon).SphereOfInfluenceRadius;
            Assert.That(change.StateInNewFrame.Position.Magnitude, Is.EqualTo(moonSoi).Within(1e-6).Percent);
            AssertContinuous(TestBodies.Earth, s, t0, change);
        }

        [Test]
        public void Escape_trajectory_hands_over_to_the_Sun_at_the_Earth_SOI()
        {
            const double t0 = 1.0e7;
            StateVector s = TestTrajectories.Escape(_ephemeris, t0);

            Assert.That(_gravity.TryFindReferenceChange(TestBodies.Earth, s, t0, 30 * TestBodies.Day, out ReferenceChange change), Is.True);
            Assert.That(change.NewBody, Is.EqualTo(TestBodies.Sun));

            double earthSoi = _catalog.Get(TestBodies.Earth).SphereOfInfluenceRadius;
            Assert.That(_math.Propagate(s, TestBodies.EarthMu, change.Time - t0).Position.Magnitude, Is.EqualTo(earthSoi).Within(1e-9).Percent);
            AssertContinuous(TestBodies.Earth, s, t0, change);
        }

        [Test]
        public void Low_orbit_reports_no_change_over_months()
        {
            double v = System.Math.Sqrt(TestBodies.EarthMu / TestTrajectories.ParkingRadius);
            var leo = new StateVector(new Vector3d(TestTrajectories.ParkingRadius, 0, 0), new Vector3d(0, v, 0));

            Assert.That(_gravity.TryFindReferenceChange(TestBodies.Earth, leo, 0.0, 90 * TestBodies.Day, out _), Is.False);
        }

        [Test]
        public void Encounters_near_the_SOI_edge_are_neither_missed_nor_invented()
        {
            double moonSoi = _catalog.Get(TestBodies.Moon).SphereOfInfluenceRadius;
            int found = 0, checkedCases = 0;

            for (double offset = -8.0e7; offset <= 8.0e7; offset += 4.0e6)
            {
                StateVector s = TestTrajectories.TranslunarInjection(_ephemeris, ArrivalTime, offset, out double t0);
                double horizon = ArrivalTime - t0 + 3 * TestBodies.Day;

                // Ground truth by brute force: closest approach on a 20 s grid.
                double closest = double.PositiveInfinity;
                for (double dt = 0; dt <= horizon; dt += 20.0)
                {
                    Vector3d vehicle = _math.Propagate(s, TestBodies.EarthMu, dt).Position;
                    Vector3d moon = _ephemeris.StateRelativeToParent(TestBodies.Moon, t0 + dt).Position;
                    closest = System.Math.Min(closest, Vector3d.Distance(vehicle, moon));
                }

                bool reported = _gravity.TryFindReferenceChange(TestBodies.Earth, s, t0, horizon, out ReferenceChange change);
                if (System.Math.Abs(closest - moonSoi) < 1e-3 * moonSoi)
                {
                    continue; // too close to call on the grid
                }

                checkedCases++;
                bool entersSoi = closest < moonSoi;
                Assert.That(reported, Is.EqualTo(entersSoi), $"offset {offset:E2}: closest {closest:E4} vs SOI {moonSoi:E4}");
                if (reported)
                {
                    found++;
                    Assert.That(change.NewBody, Is.EqualTo(TestBodies.Moon));
                }
            }

            Assert.That(checkedCases, Is.GreaterThan(30));
            Assert.That(found, Is.GreaterThan(5).And.LessThan(checkedCases));
        }

        [Test]
        public void A_long_horizon_is_scanned_at_the_same_step_and_finds_the_same_encounters()
        {
            // 2e9 s is ~4e5 scan steps for these orbits: the old scan stretched its step past its 2e5-sample cap (aliasing
            // grazing passes); chunks keep the step, so every encounter is found at the same instant as with a short horizon.
            int compared = 0;
            for (double offset = -8.0e7; offset <= 0; offset += 8.0e6)
            {
                StateVector s = TestTrajectories.TranslunarInjection(_ephemeris, ArrivalTime, offset, out double t0);
                double horizon = ArrivalTime - t0 + 3 * TestBodies.Day;
                if (!_gravity.TryFindReferenceChange(TestBodies.Earth, s, t0, horizon, out ReferenceChange near))
                {
                    continue;
                }

                Assert.That(_gravity.TryFindReferenceChange(TestBodies.Earth, s, t0, 2.0e9, out ReferenceChange far), Is.True, $"offset {offset:E2}");
                Assert.That(far.NewBody, Is.EqualTo(near.NewBody));
                Assert.That(far.Time, Is.EqualTo(near.Time).Within(1e-3), $"offset {offset:E2}");
                compared++;
            }

            Assert.That(compared, Is.GreaterThan(3));
        }

        [Test]
        public void A_state_already_outside_the_sphere_of_influence_is_handed_over_at_once()
        {
            // 1.2 SOI radii out and falling back in: in patched conics it belongs to the Sun now, not when it next climbs.
            const double t0 = 1.0e7;
            double soi = _catalog.Get(TestBodies.Earth).SphereOfInfluenceRadius;
            var outside = new StateVector(new Vector3d(1.2 * soi, 0, 0), new Vector3d(-500, 200, 0));

            Assert.That(_gravity.TryFindReferenceChange(TestBodies.Earth, outside, t0, 0.0, out ReferenceChange change), Is.True);
            Assert.That(change.NewBody, Is.EqualTo(TestBodies.Sun));
            Assert.That(change.Time, Is.EqualTo(t0));
            AssertContinuous(TestBodies.Earth, outside, t0, change);
        }

        /// <summary>The handed-over state is the same inertial point and velocity as the coasting state at that instant.</summary>
        void AssertContinuous(BodyId oldBody, StateVector start, double t0, ReferenceChange change)
        {
            StateVector inOld = _gravity.Coast(oldBody, start, t0, change.Time - t0);
            StateVector newOrigin = _ephemeris.StateRelativeTo(change.NewBody, oldBody, change.Time);
            StateVector reexpressed = change.StateInNewFrame + newOrigin;

            Assert.That(Vector3d.Distance(inOld.Position, reexpressed.Position), Is.LessThan(1e-3), "position jump (m)");
            Assert.That(Vector3d.Distance(inOld.Velocity, reexpressed.Velocity), Is.LessThan(1e-6), "velocity jump (m/s)");
        }
    }
}
