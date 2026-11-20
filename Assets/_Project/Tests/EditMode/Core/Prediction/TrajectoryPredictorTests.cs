using System.Collections.Generic;
using NUnit.Framework;
using Spatium.Core.Bodies;
using Spatium.Core.Gravity;
using Spatium.Core.Math;
using Spatium.Core.Orbits;
using Spatium.Core.Prediction;
using Spatium.Tests.EditMode.Core.Support;

namespace Spatium.Tests.EditMode.Core.Prediction
{
    public sealed class TrajectoryPredictorTests
    {
        const double Mu = TestBodies.EarthMu;
        const double ArrivalTime = 2.0e7;

        BodyCatalog _catalog;
        IOrbitMath _math;
        IEphemeris _ephemeris;
        ITrajectoryPredictor _predictor;
        ITrajectorySampler _sampler;

        [SetUp]
        public void SetUp()
        {
            _catalog = TestBodies.CreateCatalog();
            _math = new KeplerOrbitMath();
            _ephemeris = new KeplerEphemeris(_catalog, _math);
            var rig = new PlanningRig(_catalog);
            _predictor = rig.Predictor;
            _sampler = rig.Sampler;
        }

        static StateVector Leo()
        {
            double r = TestTrajectories.ParkingRadius;
            return new StateVector(new Vector3d(r, 0, 0), new Vector3d(0, System.Math.Sqrt(Mu / r), 0));
        }

        [Test]
        public void Low_orbit_is_one_closed_revolution()
        {
            TrajectoryPrediction prediction = Predict(TestBodies.Earth, Leo(), 0.0, 8, 30 * TestBodies.Day);

            Assert.That(prediction.Patches.Count, Is.EqualTo(1));
            TrajectoryPatch patch = prediction.Patches[0];
            Assert.That(patch.End, Is.EqualTo(TrajectoryPatchEnd.ClosedOrbit));
            double r = TestTrajectories.ParkingRadius;
            Assert.That(patch.Duration, Is.EqualTo(2 * System.Math.PI * System.Math.Sqrt(r * r * r / Mu)).Within(1e-9).Percent);
        }

        [Test]
        public void Translunar_flyby_predicts_Earth_then_Moon_then_Earth_with_continuous_handovers()
        {
            StateVector s = TestTrajectories.TranslunarInjection(_ephemeris, ArrivalTime, -1.5e7, out double t0);
            double burn = s.Velocity.Magnitude - System.Math.Sqrt(Mu / TestTrajectories.ParkingRadius);
            Assert.That(burn, Is.EqualTo(3_130.0).Within(1).Percent, "TLI from 200 km");

            TrajectoryPrediction prediction = Predict(TestBodies.Earth, s, t0, 8, 40 * TestBodies.Day);
            IReadOnlyList<TrajectoryPatch> patches = prediction.Patches;

            Assert.That(patches.Count, Is.GreaterThanOrEqualTo(3));
            Assert.That(patches[0].Body, Is.EqualTo(TestBodies.Earth));
            Assert.That(patches[0].End, Is.EqualTo(TrajectoryPatchEnd.ReferenceChange));
            Assert.That(patches[1].Body, Is.EqualTo(TestBodies.Moon));
            Assert.That(patches[1].Elements.Eccentricity, Is.GreaterThan(1.0), "a flyby is hyperbolic about the Moon");
            Assert.That(_math.PeriapsisRadius(patches[1].Elements), Is.GreaterThan(TestBodies.MoonRadius), "misses the surface");
            Assert.That(patches[1].End, Is.EqualTo(TrajectoryPatchEnd.ReferenceChange));
            Assert.That(patches[2].Body, Is.EqualTo(TestBodies.Earth));

            AssertChained(patches);
        }

        [Test]
        public void Sample_times_are_the_instants_of_the_sampled_points()
        {
            // The map turns a picked point into a time with them: point k must be the propagated state at time k, on an
            // eccentric Earth patch (uneven in time) and on the Moon's hyperbola.
            StateVector s = TestTrajectories.TranslunarInjection(_ephemeris, ArrivalTime, -1.5e7, out double t0);
            TrajectoryPrediction prediction = Predict(TestBodies.Earth, s, t0, 8, 40 * TestBodies.Day);
            const int count = 64;
            var points = new Vector3d[count];
            var times = new double[count];
            for (int p = 0; p < 2; p++)
            {
                TrajectoryPatch patch = prediction.Patches[p];
                _sampler.Sample(patch, points, count);
                _sampler.SampleTimes(patch, times, count);
                Assert.That(times[0], Is.EqualTo(patch.StartTime).Within(1e-6));
                Assert.That(times[count - 1], Is.EqualTo(patch.EndTime).Within(1e-3));
                double mu = _catalog.Get(patch.Body).GravitationalParameter;
                for (int k = 0; k < count; k += 7)
                {
                    Vector3d propagated = _math.Propagate(patch.StartState, mu, times[k] - patch.StartTime).Position;
                    Assert.That(Vector3d.Distance(propagated, points[k]), Is.LessThan(1e-6 * propagated.Magnitude), $"patch {p} point {k}");
                }
            }
        }

        [Test]
        public void Aiming_at_the_Moon_ends_in_impact_on_its_surface()
        {
            StateVector s = TestTrajectories.TranslunarInjection(_ephemeris, ArrivalTime, 0.0, out double t0);
            TrajectoryPrediction prediction = Predict(TestBodies.Earth, s, t0, 8, 40 * TestBodies.Day);
            TrajectoryPatch last = prediction.Patches[prediction.Patches.Count - 1];

            Assert.That(last.Body, Is.EqualTo(TestBodies.Moon));
            Assert.That(last.End, Is.EqualTo(TrajectoryPatchEnd.Impact));
            Assert.That(last.EndState.Position.Magnitude, Is.EqualTo(TestBodies.MoonRadius).Within(1e-6).Percent);
        }

        [Test]
        public void Escape_continues_about_the_Sun()
        {
            const double t0 = 1.0e7;
            TrajectoryPrediction prediction = Predict(TestBodies.Earth, TestTrajectories.Escape(_ephemeris, t0), t0, 2, 400 * TestBodies.Day);

            Assert.That(prediction.Patches.Count, Is.EqualTo(2));
            Assert.That(prediction.Patches[0].End, Is.EqualTo(TrajectoryPatchEnd.ReferenceChange));
            Assert.That(prediction.Patches[1].Body, Is.EqualTo(TestBodies.Sun));
            AssertChained(prediction.Patches);
        }

        [Test]
        public void Suborbital_hop_ends_in_impact_at_the_surface()
        {
            Vector3d up = new Vector3d(1, 2, 3).Normalized;
            Vector3d east = Vector3d.Cross(Vector3d.UnitZ, up).Normalized;
            var hop = new StateVector(up * (TestBodies.EarthRadius + 100_000.0), up * 2_000.0 + east * 1_500.0);

            TrajectoryPrediction prediction = Predict(TestBodies.Earth, hop, 0.0, 4, TestBodies.Day);

            Assert.That(prediction.Patches.Count, Is.EqualTo(1));
            Assert.That(prediction.Patches[0].End, Is.EqualTo(TrajectoryPatchEnd.Impact));
            Assert.That(prediction.Patches[0].EndState.Position.Magnitude, Is.EqualTo(TestBodies.EarthRadius).Within(1e-9).Percent);
            Assert.That(Vector3d.Dot(prediction.Patches[0].EndState.Position, prediction.Patches[0].EndState.Velocity), Is.LessThan(0), "falling");
        }

        [Test]
        public void Hohmann_node_raises_apoapsis_to_GEO()
        {
            const double r1 = TestTrajectories.ParkingRadius, r2 = 4.2164e7;
            double dv1 = System.Math.Sqrt(Mu / r1) * (System.Math.Sqrt(2 * r2 / (r1 + r2)) - 1); // ≈ 2.45 km/s
            var nodes = new[] { new ManoeuvreNode(1, 1_000.0, BodyId.None, dv1, 0.0, 0.0) };

            TrajectoryPrediction prediction = Predict(TestBodies.Earth, Leo(), 0.0, 4, 2 * TestBodies.Day, nodes);
            IReadOnlyList<TrajectoryPatch> patches = prediction.Patches;

            Assert.That(patches[0].End, Is.EqualTo(TrajectoryPatchEnd.Manoeuvre));
            Assert.That(patches[0].EndTime, Is.EqualTo(1_000.0));
            Assert.That(patches[1].StartTime, Is.EqualTo(1_000.0));
            Assert.That(_math.ApoapsisRadius(patches[1].Elements), Is.EqualTo(r2).Within(1e-9).Percent);
            Assert.That(_math.PeriapsisRadius(patches[1].Elements), Is.EqualTo(r1).Within(1e-9).Percent);
            Assert.That(patches[1].End, Is.EqualTo(TrajectoryPatchEnd.ClosedOrbit));
        }

        [Test]
        public void Manoeuvre_basis_is_right_handed_with_radial_pointing_out()
        {
            ManoeuvreBasis basis = ManoeuvreBasis.At(Leo());

            Assert.That(Vector3d.Distance(basis.Prograde, Vector3d.UnitY), Is.LessThan(1e-15));
            Assert.That(Vector3d.Distance(basis.Normal, Vector3d.UnitZ), Is.LessThan(1e-15));
            Assert.That(Vector3d.Distance(basis.Radial, Vector3d.UnitX), Is.LessThan(1e-15));
        }

        [Test]
        public void Sampled_points_lie_on_the_patch_from_start_to_end()
        {
            StateVector s = TestTrajectories.TranslunarInjection(_ephemeris, ArrivalTime, -1.5e7, out double t0);
            TrajectoryPrediction prediction = Predict(TestBodies.Earth, s, t0, 8, 40 * TestBodies.Day);
            var points = new Vector3d[64];

            foreach (TrajectoryPatch patch in prediction.Patches)
            {
                _sampler.Sample(patch, points, points.Length);
                double scale = patch.StartState.Position.Magnitude;
                Assert.That(Vector3d.Distance(points[0], patch.StartState.Position) / scale, Is.LessThan(1e-8), $"{patch.Body} start");
                Assert.That(Vector3d.Distance(points[points.Length - 1], patch.EndState.Position) / scale, Is.LessThan(1e-8), $"{patch.Body} end");

                // Every point is in the orbit plane and no closer than periapsis.
                Vector3d h = Vector3d.Cross(patch.StartState.Position, patch.StartState.Velocity).Normalized;
                foreach (Vector3d point in points)
                {
                    Assert.That(System.Math.Abs(Vector3d.Dot(point, h)) / point.Magnitude, Is.LessThan(1e-9), "in the orbit plane");
                    Assert.That(point.Magnitude, Is.GreaterThanOrEqualTo(_math.PeriapsisRadius(patch.Elements) * (1 - 1e-9)));
                }
            }
        }

        /// <summary>Each patch starts where the previous ended, in the common inertial sense.</summary>
        void AssertChained(IReadOnlyList<TrajectoryPatch> patches)
        {
            for (int i = 1; i < patches.Count; i++)
            {
                TrajectoryPatch previous = patches[i - 1];
                TrajectoryPatch next = patches[i];
                Assert.That(next.StartTime, Is.EqualTo(previous.EndTime));

                StateVector offset = _ephemeris.StateRelativeTo(next.Body, previous.Body, next.StartTime);
                StateVector reexpressed = next.StartState + offset;
                Assert.That(Vector3d.Distance(previous.EndState.Position, reexpressed.Position), Is.LessThan(1e-3), $"position jump into patch {i}");
                Assert.That(Vector3d.Distance(previous.EndState.Velocity, reexpressed.Velocity), Is.LessThan(1e-6), $"velocity jump into patch {i}");
            }
        }

        TrajectoryPrediction Predict(BodyId body, StateVector state, double time, int maxPatches, double horizon)
        {
            var prediction = new TrajectoryPrediction();
            _predictor.Predict(body, state, time, maxPatches, horizon, prediction);
            return prediction;
        }

        TrajectoryPrediction Predict(BodyId body, StateVector state, double time, int maxPatches, double horizon, IReadOnlyList<ManoeuvreNode> nodes)
        {
            var prediction = new TrajectoryPrediction();
            _predictor.Predict(new PredictionRequest(body, state, time, maxPatches, horizon, BodyId.None, PredictionPrecision.Fine), nodes, prediction);
            return prediction;
        }
    }
}
