using System.Collections.Generic;
using NUnit.Framework;
using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Orbits;
using Spatium.Core.Prediction;
using Spatium.Tests.EditMode.Core.Support;

namespace Spatium.Tests.EditMode.Core.Prediction
{
    /// <summary>
    /// M4 brief §G area C, against closed forms: the Laplace SOI, SOI exit on the reference hyperbola, SOI entry and closest
    /// approach on coplanar circular orbits, the boundary transform, and the events list.
    /// </summary>
    public sealed class PatchedConicEventTests
    {
        PlanningRig _rig;

        [SetUp]
        public void SetUp() => _rig = new PlanningRig(PlanarTestBodies.CreateCatalog());

        double MoonSoi => _rig.Catalog.Get(PlanarTestBodies.Moon).SphereOfInfluenceRadius;

        [Test]
        public void Moon_sphere_of_influence_is_the_Laplace_radius()
        {
            // ρ = a (μ_M/μ_E)^(2/5) with a = 384,748 km (brief §C: 66,243 km, not the Hill radius 61,580 km).
            Assert.That(MoonSoi, Is.EqualTo(66_243_000.0).Within(5_000.0));
        }

        [Test]
        public void SOI_exit_on_the_reference_hyperbola_takes_the_closed_form_time()
        {
            // Brief §C: v∞ 1,068.25 m/s, r_p 1,847.4 km → e = 1.42999; t = √(|a|³/μ)(e sinh F − F), cosh F = (1 + ρ/|a|)/e.
            const double vInf = 1068.25, rp = 1_847_400.0;
            double mu = _rig.Mu(PlanarTestBodies.Moon);
            double a = mu / (vInf * vInf);
            double e = 1.0 + rp / a;
            Assert.That(e, Is.EqualTo(1.42999).Within(1e-5));
            double coshF = (1.0 + MoonSoi / a) / e;
            double f = System.Math.Log(coshF + System.Math.Sqrt(coshF * coshF - 1.0));
            double expected = System.Math.Sqrt(a * a * a / mu) * (e * System.Math.Sinh(f) - f);
            Assert.That(expected / 3600.0, Is.EqualTo(14.774).Within(0.001), "the brief's 14.774 h with this catalog's ρ");

            const double t0 = 1.0e6;
            var periapsis = new StateVector(new Vector3d(rp, 0, 0), new Vector3d(0, System.Math.Sqrt(vInf * vInf + 2 * mu / rp), 0));
            var prediction = new TrajectoryPrediction();
            _rig.Predictor.Predict(new PredictionRequest(PlanarTestBodies.Moon, periapsis, t0, 2, 10 * 86400.0, BodyId.None, PredictionPrecision.Fine), null, prediction);

            TrajectoryPatch patch = prediction.Patches[0];
            Assert.That(patch.End, Is.EqualTo(TrajectoryPatchEnd.ReferenceChange));
            Assert.That(patch.Kind, Is.EqualTo(TrajectoryPatchKind.Escape));
            Assert.That(patch.NextBody, Is.EqualTo(PlanarTestBodies.Earth));
            Assert.That(patch.Duration, Is.EqualTo(expected).Within(1.0), "brief tolerance 1 s");
            Assert.That(patch.Duration, Is.EqualTo(expected).Within(1e-3), "met far inside it");
        }

        [Test]
        public void SOI_entry_on_coplanar_circular_orbits_matches_the_law_of_cosines()
        {
            // Vehicle on a circle r_v inside the Moon's r_c, 20° behind it; Δθ falls at n_v − n_c; entry when
            // cos Δθ = (r_v² + r_c² − ρ²)/(2 r_v r_c) (brief §G C).
            const double t0 = 0.0;
            StateVector moon = _rig.Ephemeris.StateRelativeToParent(PlanarTestBodies.Moon, t0);
            double rc = moon.Position.Magnitude;
            double nc = Vector3d.Cross(moon.Position, moon.Velocity).Magnitude / (rc * rc);
            double rv = rc - 50_000_000.0;
            double nv = System.Math.Sqrt(TestBodies.EarthMu / (rv * rv * rv));
            double behind = 20.0 * MathD.DegreesToRadians;
            StateVector vehicle = Circular(rv, -behind, TestBodies.EarthMu);

            double rho = MoonSoi;
            double entryAngle = System.Math.Acos((rv * rv + rc * rc - rho * rho) / (2 * rv * rc));
            double expected = (behind - entryAngle) / (nv - nc);

            var prediction = new TrajectoryPrediction();
            _rig.Predictor.Predict(new PredictionRequest(PlanarTestBodies.Earth, vehicle, t0, 2, 30 * 86400.0, BodyId.None, PredictionPrecision.Fine), null, prediction);

            Assert.That(prediction.Patches[0].Kind, Is.EqualTo(TrajectoryPatchKind.Encounter));
            Assert.That(prediction.Patches[0].EndTime - t0, Is.EqualTo(expected).Within(1e-3), "brief tolerance 1e-3 s");
            TrajectoryEvent entry = Find(prediction, TrajectoryEventKind.ReferenceChange);
            Assert.That(entry.Body, Is.EqualTo(PlanarTestBodies.Moon));
            Assert.That(entry.OtherBody, Is.EqualTo(PlanarTestBodies.Earth));
            Assert.That(entry.Distance, Is.EqualTo(rho).Within(1e-3 * 2000), "on the sphere (within the time tolerance × relative speed)");
        }

        [Test]
        public void Closest_approach_on_coplanar_circular_orbits_is_the_radius_difference_when_aligned()
        {
            // 150,000 km inside the Moon's orbit (well outside its SOI), 30° behind: CA at Δθ = 0, distance r_c − r_v.
            const double t0 = 0.0;
            StateVector moon = _rig.Ephemeris.StateRelativeToParent(PlanarTestBodies.Moon, t0);
            double rc = moon.Position.Magnitude;
            double nc = Vector3d.Cross(moon.Position, moon.Velocity).Magnitude / (rc * rc);
            double rv = rc - 150_000_000.0;
            double nv = System.Math.Sqrt(TestBodies.EarthMu / (rv * rv * rv));
            double behind = 30.0 * MathD.DegreesToRadians;
            StateVector vehicle = Circular(rv, -behind, TestBodies.EarthMu);

            var prediction = new TrajectoryPrediction();
            _rig.Predictor.Predict(new PredictionRequest(PlanarTestBodies.Earth, vehicle, t0, 2, 30 * 86400.0, PlanarTestBodies.Moon, PredictionPrecision.Fine), null, prediction);

            TrajectoryEvent ca = Find(prediction, TrajectoryEventKind.ClosestApproach);
            Assert.That(ca.Body, Is.EqualTo(PlanarTestBodies.Moon));
            Assert.That(ca.Time - t0, Is.EqualTo(behind / (nv - nc)).Within(1e-2));
            Assert.That(ca.Distance, Is.EqualTo(rc - rv).Within(1e-3));
            Assert.That(ca.State.Position.Magnitude, Is.EqualTo(ca.Distance).Within(1e-6), "state relative to the target");
        }

        [Test]
        public void Closest_approach_on_an_inclined_miss_matches_a_brute_force_scan()
        {
            // Brief §G C: a non-encounter, the predictor vs a 1 s brute-force scan (1 km, 1 s). Real (inclined, eccentric) Moon.
            var rig = new PlanningRig(TestBodies.CreateCatalog());
            const double arrival = 2.0e7;
            StateVector s = TestTrajectories.TranslunarInjection(rig.Ephemeris, arrival, -2.0e8, out double t0);
            var prediction = new TrajectoryPrediction();
            rig.Predictor.Predict(new PredictionRequest(TestBodies.Earth, s, t0, 2, 20 * 86400.0, TestBodies.Moon, PredictionPrecision.Fine), null, prediction);
            TrajectoryEvent ca = Find(prediction, TrajectoryEventKind.ClosestApproach);

            double best = double.PositiveInfinity, bestTime = double.NaN;
            TrajectoryPatch patch = prediction.Patches[0];
            for (double t = patch.StartTime; t <= patch.EndTime; t += 1.0)
            {
                StateVector v = rig.OrbitMath.Propagate(patch.StartState, TestBodies.EarthMu, t - patch.StartTime);
                double d = (v.Position - rig.Ephemeris.StateRelativeToParent(TestBodies.Moon, t).Position).Magnitude;
                if (d < best)
                {
                    best = d;
                    bestTime = t;
                }
            }

            Assert.That(ca.Distance, Is.EqualTo(best).Within(1_000.0));
            Assert.That(ca.Distance, Is.LessThanOrEqualTo(best + 1e-3), "the refined minimum is no worse than the scan");
            Assert.That(ca.Time, Is.EqualTo(bestTime).Within(1.0));
        }

        [Test]
        public void SOI_transform_is_continuous_and_lunar_energy_is_conserved_on_the_patch()
        {
            // Brief §G C guard: inertial continuity 1e-9 relative; selenocentric ε conserved on the Moon patch 1e-10 relative.
            var rig = new PlanningRig(TestBodies.CreateCatalog());
            StateVector s = TestTrajectories.TranslunarInjection(rig.Ephemeris, 2.0e7, -1.5e7, out double t0);
            var prediction = new TrajectoryPrediction();
            rig.Predictor.Predict(new PredictionRequest(TestBodies.Earth, s, t0, 4, 40 * 86400.0, BodyId.None, PredictionPrecision.Fine), null, prediction);
            IReadOnlyList<TrajectoryPatch> patches = prediction.Patches;
            Assert.That(patches[1].Body, Is.EqualTo(TestBodies.Moon));

            for (int i = 1; i < patches.Count; i++)
            {
                TrajectoryPatch before = patches[i - 1], after = patches[i];
                StateVector reexpressed = after.StartState + rig.Ephemeris.StateRelativeTo(after.Body, before.Body, after.StartTime);
                Assert.That(Vector3d.Distance(reexpressed.Position, before.EndState.Position) / before.EndState.Position.Magnitude, Is.LessThan(1e-9));
                Assert.That(Vector3d.Distance(reexpressed.Velocity, before.EndState.Velocity) / before.EndState.Velocity.Magnitude, Is.LessThan(1e-9));
            }

            TrajectoryPatch lunar = patches[1];
            double mu = TestBodies.MoonMu;
            double start = rig.OrbitMath.SpecificEnergy(lunar.StartState, mu), end = rig.OrbitMath.SpecificEnergy(lunar.EndState, mu);
            Assert.That(System.Math.Abs(end - start) / System.Math.Abs(start), Is.LessThan(1e-10));
        }

        [Test]
        public void Events_are_in_time_order_and_name_their_bodies()
        {
            var rig = new PlanningRig(TestBodies.CreateCatalog());
            StateVector s = TestTrajectories.TranslunarInjection(rig.Ephemeris, 2.0e7, -1.5e7, out double t0);
            var prediction = new TrajectoryPrediction();
            rig.Predictor.Predict(new PredictionRequest(TestBodies.Earth, s, t0, 4, 40 * 86400.0, TestBodies.Moon, PredictionPrecision.Fine), null, prediction);

            IReadOnlyList<TrajectoryEvent> events = prediction.Events;
            for (int i = 1; i < events.Count; i++)
            {
                Assert.That(events[i].Time, Is.GreaterThanOrEqualTo(events[i - 1].Time), $"event {i} in order");
            }

            int changes = 0;
            foreach (TrajectoryEvent e in events)
            {
                if (e.Kind == TrajectoryEventKind.ReferenceChange)
                {
                    TrajectoryPatch ended = prediction.Patches[e.PatchIndex];
                    Assert.That(e.Time, Is.EqualTo(ended.EndTime));
                    Assert.That(e.OtherBody, Is.EqualTo(ended.Body));
                    Assert.That(e.Body, Is.EqualTo(prediction.Patches[e.PatchIndex + 1].Body));
                    changes++;
                }
                else if (e.Kind == TrajectoryEventKind.Periapsis && prediction.Patches[e.PatchIndex].Body == TestBodies.Moon)
                {
                    Assert.That(e.Distance, Is.EqualTo(rig.OrbitMath.PeriapsisRadius(prediction.Patches[e.PatchIndex].Elements)).Within(1e-3), "periselene");
                }
            }

            Assert.That(changes, Is.EqualTo(2), "SOI entry and exit");
            Assert.That(prediction.Patches[0].Kind, Is.EqualTo(TrajectoryPatchKind.Encounter));
            Assert.That(prediction.Patches[1].Kind, Is.EqualTo(TrajectoryPatchKind.Escape));
        }

        [Test]
        public void Impact_meets_the_terrain_not_the_reference_radius()
        {
            // Finding 3: a ground 3 km above the datum stops the path 3 km up.
            var rig = new PlanningRig(PlanarTestBodies.CreateCatalog(),
                catalog => new Spatium.Core.Terrain.SphericalTerrain(catalog, new[] { new Spatium.Core.Terrain.BodySurfaceHeight(PlanarTestBodies.Moon, 3_000.0) }, null, 0.0));
            double mu = TestBodies.MoonMu, r = TestBodies.MoonRadius + 50_000.0;
            var falling = new StateVector(new Vector3d(r, 0, 0), new Vector3d(-200.0, 0.8 * System.Math.Sqrt(mu / r), 0));
            var prediction = new TrajectoryPrediction();
            rig.Predictor.Predict(new PredictionRequest(PlanarTestBodies.Moon, falling, 0.0, 2, 86400.0, BodyId.None, PredictionPrecision.Fine), null, prediction);

            TrajectoryPatch patch = prediction.Patches[0];
            Assert.That(patch.End, Is.EqualTo(TrajectoryPatchEnd.Impact));
            Assert.That(patch.EndState.Position.Magnitude, Is.EqualTo(TestBodies.MoonRadius + 3_000.0).Within(1e-3));
            Assert.That(Find(prediction, TrajectoryEventKind.Impact).Time, Is.EqualTo(patch.EndTime));
        }

        [Test]
        public void Impact_search_uses_the_latitude_band_the_orbit_covers()
        {
            // Highlands: 5 km above |lat| > 30°, datum elsewhere. A 2 km periapsis on an equatorial orbit clears it; the same
            // orbit tilted 90° with periapsis over 60° N hits the highlands, 5 km up, poleward of 30°.
            var rig = new PlanningRig(PlanarTestBodies.CreateCatalog(), catalog => new BandTerrain(30.0 * MathD.DegreesToRadians, 5_000.0));
            double mu = TestBodies.MoonMu;
            double rp = TestBodies.MoonRadius + 2_000.0, ra = TestBodies.MoonRadius + 100_000.0;
            double vp = System.Math.Sqrt(mu * (2 / rp - 2 / (rp + ra)));

            var prediction = new TrajectoryPrediction();
            var equatorial = new StateVector(new Vector3d(rp, 0, 0), new Vector3d(0, vp, 0));
            rig.Predictor.Predict(new PredictionRequest(PlanarTestBodies.Moon, equatorial, 0.0, 2, 86400.0, BodyId.None, PredictionPrecision.Fine), null, prediction);
            Assert.That(prediction.Patches[0].End, Is.EqualTo(TrajectoryPatchEnd.ClosedOrbit), "equatorial: below the highland height, but no highland under it");

            double lat = 60.0 * MathD.DegreesToRadians;
            Vector3d up = new Vector3d(System.Math.Cos(lat), 0, System.Math.Sin(lat));
            Vector3d north = new Vector3d(-System.Math.Sin(lat), 0, System.Math.Cos(lat));
            // Start half a revolution earlier at apoapsis (over 60° S), heading to periapsis over 60° N.
            var polar = new StateVector(-up * ra, -north * (vp * rp / ra));
            rig.Predictor.Predict(new PredictionRequest(PlanarTestBodies.Moon, polar, 0.0, 2, 86400.0, BodyId.None, PredictionPrecision.Fine), null, prediction);
            TrajectoryPatch patch = prediction.Patches[0];
            Assert.That(patch.End, Is.EqualTo(TrajectoryPatchEnd.Impact));
            Assert.That(patch.EndState.Position.Magnitude, Is.EqualTo(TestBodies.MoonRadius + 5_000.0).Within(1e-3));
            GeodeticCoordinate where = rig.Frames.ToGeodetic(PlanarTestBodies.Moon, patch.EndState.Position, patch.EndTime);
            Assert.That(System.Math.Abs(where.Latitude), Is.GreaterThan(30.0 * MathD.DegreesToRadians));
        }

        [Test]
        public void Sampling_in_another_frame_offsets_by_the_body_at_each_point_or_at_one_epoch()
        {
            var rig = new PlanningRig(TestBodies.CreateCatalog());
            StateVector s = TestTrajectories.TranslunarInjection(rig.Ephemeris, 2.0e7, -1.5e7, out double t0);
            var prediction = new TrajectoryPrediction();
            rig.Predictor.Predict(new PredictionRequest(TestBodies.Earth, s, t0, 4, 40 * 86400.0, BodyId.None, PredictionPrecision.Fine), null, prediction);
            TrajectoryPatch lunar = prediction.Patches[1];
            var own = new Vector3d[33];
            var moving = new Vector3d[33];
            var rigid = new Vector3d[33];
            rig.Sampler.Sample(lunar, own, own.Length);
            rig.Sampler.SampleInFrame(lunar, TestBodies.Earth, moving, moving.Length);
            rig.Sampler.SampleInFrameAt(lunar, TestBodies.Earth, lunar.StartTime, rigid, rigid.Length);

            Vector3d moonAtStart = rig.Ephemeris.StateRelativeToParent(TestBodies.Moon, lunar.StartTime).Position;
            Vector3d moonAtEnd = rig.Ephemeris.StateRelativeToParent(TestBodies.Moon, lunar.EndTime).Position;
            Assert.That(Vector3d.Distance(moving[0], own[0] + moonAtStart), Is.LessThan(1e-3));
            Assert.That(Vector3d.Distance(moving[32], own[32] + moonAtEnd), Is.LessThan(1e-3), "the last point's own time is the patch end");
            Assert.That(Vector3d.Distance(rigid[32], own[32] + moonAtStart), Is.LessThan(1e-3));

            double mid = 0.5 * (lunar.StartTime + lunar.EndTime);
            Assert.That(rig.Sampler.TrySampleAt(prediction, mid, TestBodies.Earth, out TrajectoryPoint point), Is.True);
            Assert.That(point.PatchIndex, Is.EqualTo(1));
            StateVector expected = rig.OrbitMath.Propagate(lunar.StartState, TestBodies.MoonMu, mid - lunar.StartTime);
            Assert.That(Vector3d.Distance(point.StateInFrame.Position, expected.Position + rig.Ephemeris.StateRelativeToParent(TestBodies.Moon, mid).Position), Is.LessThan(1e-3));
        }

        static StateVector Circular(double radius, double angle, double mu)
        {
            var r = new Vector3d(System.Math.Cos(angle), System.Math.Sin(angle), 0) * radius;
            var v = new Vector3d(-System.Math.Sin(angle), System.Math.Cos(angle), 0) * System.Math.Sqrt(mu / radius);
            return new StateVector(r, v);
        }

        static TrajectoryEvent Find(TrajectoryPrediction prediction, TrajectoryEventKind kind)
        {
            foreach (TrajectoryEvent e in prediction.Events)
            {
                if (e.Kind == kind)
                {
                    return e;
                }
            }

            Assert.Fail($"No {kind} event.");
            return default;
        }
    }
}
