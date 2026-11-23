using NUnit.Framework;
using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Orbits;
using Spatium.Core.Planning;
using Spatium.Core.Prediction;
using Spatium.Core.Vehicles;
using Spatium.Tests.EditMode.Core.Support;

namespace Spatium.Tests.EditMode.Core.Planning
{
    /// <summary>
    /// Brief §C read-outs in the planar test catalog (§G C): TLI vis-viva, the free return (3,158.7 m/s, φ 132.83°, periselene
    /// 110 km, return perigee 50 km), encounter kinds, and the target block (relative inclination, phase, relative nodes).
    /// </summary>
    public sealed class EncounterAndTargetTests
    {
        const double Mu = TestBodies.EarthMu;
        static readonly double Parking = TestTrajectories.ParkingRadius;

        PlanningRig _rig;

        [SetUp]
        public void SetUp() => _rig = new PlanningRig(PlanarTestBodies.CreateCatalog());

        /// <summary>200 km circular, prograde in the Moon's plane, <paramref name="lead"/> behind the Moon at <paramref name="time"/>.</summary>
        StateVector Parking_(double lead, double time)
        {
            Vector3d moon = _rig.Ephemeris.StateRelativeToParent(PlanarTestBodies.Moon, time).Position;
            double angle = System.Math.Atan2(moon.Y, moon.X) - lead;
            var u = new Vector3d(System.Math.Cos(angle), System.Math.Sin(angle), 0);
            return new StateVector(u * Parking, Vector3d.Cross(Vector3d.UnitZ, u) * System.Math.Sqrt(Mu / Parking));
        }

        [TestCase(384_748_000.0, 3_131.4)]
        [TestCase(450_000_000.0, 3_144.8)]
        public void TLI_node_result_equals_vis_viva(double apoapsis, double briefDeltaV)
        {
            // Brief §C table: Δv_TLI = √(μ(2/r − 2/(r + r_a))) − √(μ/r) from 200 km; read-outs equal vis-viva to 0.1 m/s.
            double deltaV = System.Math.Sqrt(Mu * (2 / Parking - 2 / (Parking + apoapsis))) - System.Math.Sqrt(Mu / Parking);
            Assert.That(deltaV, Is.EqualTo(briefDeltaV).Within(0.1));

            // Burn with the Moon on the burn side, so the apoapsis is far from it.
            VehicleState vehicle = _rig.Place(PlanarTestBodies.Earth, Parking_(0.0, 0.0), 0.0);
            int id = _rig.Editor.Add(vehicle.Id, 100.0).NodeId;
            _rig.Editor.SetComponents(vehicle.Id, id, deltaV, 0, 0);
            TrajectoryPrediction prediction = _rig.PredictPlan(vehicle, PlanarTestBodies.Moon);
            var result = new NodeResult();
            _rig.Encounters.ResultOf(prediction, 0, PlanTarget.ForBody(PlanarTestBodies.Moon), result);

            Assert.That(result.Reached && result.IsClosed, Is.True);
            Assert.That(result.Body, Is.EqualTo(PlanarTestBodies.Earth));
            // dr_a/dv ≈ 4.2e6 m per m/s here, so 0.1 m/s is ~420 km: 1 km is far inside the brief's tolerance.
            Assert.That(result.ApoapsisAltitude + TestBodies.EarthRadius, Is.EqualTo(apoapsis).Within(1_000.0));
            Assert.That(result.PeriapsisAltitude + TestBodies.EarthRadius, Is.EqualTo(Parking).Within(1.0));
        }

        [Test]
        public void Free_return_search_reproduces_the_brief()
        {
            // Newton on (Δv, φ) for periselene 110 km and return perigee 50 km, from the brief's values (§C table). The free return
            // has two solution families (≈ 3,155–3,160 and ≈ 3,175–3,178 m/s; T10 review): the start picks the family, so nothing
            // here assumes the solution is unique.
            var readout = new EncounterReadout();
            double[] x = SolveFreeReturn(3_158.7, 132.83 * MathD.DegreesToRadians, readout);
            TestContext.WriteLine($"free return: Δv {x[0]:F2} m/s, φ {x[1] * MathD.RadiansToDegrees:F3}°, periselene {readout.PeriapsisAltitude / 1000:F1} km, " +
                $"return perigee {readout.ReturnPeriapsisAltitude / 1000:F1} km, v∞ {readout.VInfinity:F1} m/s, " +
                $"SOI entry +{(readout.SoiEntryTime - 0.0) / 3600:F1} h, periselene +{readout.PeriapsisTime / 3600:F1} h, exit +{readout.SoiExitTime / 3600:F1} h, " +
                $"entry γ {readout.ReturnEntryFlightPathAngle * MathD.RadiansToDegrees:F2}°");

            Assert.That(readout.Kind, Is.EqualTo(EncounterKind.SphereOfInfluence));
            Assert.That(readout.PeriapsisAltitude, Is.EqualTo(110_000.0).Within(10_000.0));
            Assert.That(readout.ReturnPeriapsisAltitude, Is.EqualTo(50_000.0).Within(10_000.0));
            Assert.That(x[0], Is.EqualTo(3_158.7).Within(10.0), "the task's acceptance (brief: 3,159 ± 10)");
            Assert.That(x[0], Is.EqualTo(3_158.7).Within(1.0), "brief §G: 1 m/s");
            Assert.That(x[1] * MathD.RadiansToDegrees, Is.EqualTo(132.83).Within(0.05), "brief §G: φ 0.05°");
            Assert.That(readout.HasReturn && readout.ReturnsToAtmosphere && readout.InEntryCorridor, Is.True, "a 50 km return perigee: γ_EI ≈ −6.0°, in the corridor");
            Assert.That(readout.ReturnBody, Is.EqualTo(PlanarTestBodies.Earth));
            Assert.That(readout.IsRetrograde, Is.True, "a circumlunar free return passes behind the Moon");
            Assert.That(readout.VInfinity, Is.EqualTo(1_068.0).Within(15.0));
            Assert.That(readout.SoiEntryTime / 3600.0, Is.EqualTo(54.3).Within(1.0));
            Assert.That(readout.PeriapsisTime / 3600.0, Is.EqualTo(69.0).Within(1.0));
            Assert.That(readout.ReturnEntryFlightPathAngle * MathD.RadiansToDegrees, Is.InRange(-7.4, -5.2));
        }

        /// <summary>
        /// The second family (T10 review: ≈ 3,175–3,178 m/s): started there, the same search meets the same two constraints with a
        /// faster, different transfer — a free return is not unique.
        /// </summary>
        [Test]
        public void Free_return_has_a_second_solution_family()
        {
            var readout = new EncounterReadout();
            double[] x = SolveFreeReturn(SecondFamilyDeltaV, SecondFamilyLead * MathD.DegreesToRadians, readout);
            TestContext.WriteLine($"second family: Δv {x[0]:F2} m/s, φ {x[1] * MathD.RadiansToDegrees:F3}°, periselene {readout.PeriapsisAltitude / 1000:F1} km +{readout.PeriapsisTime / 3600:F1} h, " +
                $"return perigee {readout.ReturnPeriapsisAltitude / 1000:F1} km, v∞ {readout.VInfinity:F1} m/s");
            Assert.That(readout.PeriapsisAltitude, Is.EqualTo(110_000.0).Within(10_000.0));
            Assert.That(readout.ReturnPeriapsisAltitude, Is.EqualTo(50_000.0).Within(10_000.0));
            Assert.That(x[0], Is.InRange(3_175.0, 3_180.0), "the review's ≈ 3,175–3,178 (this model: 3,178.5)");
            Assert.That(x[0] - 3_158.7, Is.GreaterThan(15.0), "a different solution from the brief's");
        }

        /// <summary>
        /// The real Moon's distance at the mission epoch, D = 369,600 km, in the same planar model (T10 review reference values):
        /// Δv 3,155 ± 10 m/s, periselene +65.6 h, v∞ 1,079 m/s, lead ≈ 131.7° (this model finds 132.4°: within 1°, the review's
        /// lead is the looser number).
        /// </summary>
        [Test]
        public void Free_return_at_the_real_Moon_distance()
        {
            _rig = new PlanningRig(PlanarTestBodies.CreateCatalog(369_600_000.0));
            var readout = new EncounterReadout();
            double[] x = SolveFreeReturn(3_155.4, 132.45 * MathD.DegreesToRadians, readout);
            TestContext.WriteLine($"D 369,600 km: Δv {x[0]:F2} m/s, φ {x[1] * MathD.RadiansToDegrees:F3}°, periselene +{readout.PeriapsisTime / 3600:F1} h, v∞ {readout.VInfinity:F1} m/s");
            Assert.That(readout.PeriapsisAltitude, Is.EqualTo(110_000.0).Within(10_000.0));
            Assert.That(readout.ReturnPeriapsisAltitude, Is.EqualTo(50_000.0).Within(10_000.0));
            Assert.That(x[0], Is.EqualTo(3_155.0).Within(10.0));
            Assert.That(readout.PeriapsisTime / 3600.0, Is.EqualTo(65.6).Within(1.0));
            Assert.That(readout.VInfinity, Is.EqualTo(1_079.0).Within(15.0));
            Assert.That(x[1] * MathD.RadiansToDegrees, Is.EqualTo(131.7).Within(1.0));
        }

        /// <summary>Where a scan of lead and Δv finds the second family's crossing of the 50 km return perigee (planar catalog): 135.0°, 3,178.5 m/s.</summary>
        const double SecondFamilyDeltaV = 3_178.4, SecondFamilyLead = 135.0;

        /// <summary>Damped Newton on (Δv, φ) for periselene 110 km and return perigee 50 km from the given start; returns (Δv, φ).</summary>
        double[] SolveFreeReturn(double deltaV, double lead, EncounterReadout readout)
        {
            var x = new[] { deltaV, lead };
            var f = new double[2];
            for (int iteration = 0; iteration < 30; iteration++)
            {
                Residual(x, f, readout);
                if (System.Math.Abs(f[0]) < 10.0 && System.Math.Abs(f[1]) < 10.0)
                {
                    break;
                }

                double[] step = { 1e-3, 1e-7 };
                var jacobian = new double[2, 2];
                for (int j = 0; j < 2; j++)
                {
                    var shifted = (double[])x.Clone();
                    shifted[j] += step[j];
                    var g = new double[2];
                    Residual(shifted, g, readout);
                    jacobian[0, j] = (g[0] - f[0]) / step[j];
                    jacobian[1, j] = (g[1] - f[1]) / step[j];
                }

                double det = jacobian[0, 0] * jacobian[1, 1] - jacobian[0, 1] * jacobian[1, 0];
                double d0 = (jacobian[1, 1] * f[0] - jacobian[0, 1] * f[1]) / det;
                double d1 = (-jacobian[1, 0] * f[0] + jacobian[0, 0] * f[1]) / det;
                double damping = System.Math.Min(1.0, 0.5 / System.Math.Max(System.Math.Abs(d0), 1e-12));
                x[0] -= damping * d0;
                x[1] -= damping * d1;
            }

            Residual(x, f, readout);
            return x;
        }

        [Test]
        public void Encounter_kinds_from_too_little_to_too_much()
        {
            var target = PlanTarget.ForBody(PlanarTestBodies.Moon);
            var readout = new EncounterReadout();

            Encounter(3_100.0, 132.83 * MathD.DegreesToRadians, readout, target);
            Assert.That(readout.Kind, Is.EqualTo(EncounterKind.ClosestApproach), "short of the Moon");
            Assert.That(readout.ClosestDistance, Is.GreaterThan(_rig.Catalog.Get(PlanarTestBodies.Moon).SphereOfInfluenceRadius));
            Vector3d between = readout.VehiclePositionInParentFrame - _rig.Ephemeris.StateRelativeToParent(PlanarTestBodies.Moon, readout.ClosestTime).Position;
            Assert.That(between.Magnitude, Is.EqualTo(readout.ClosestDistance).Within(1e-3), "the vehicle at CA, in the Earth's frame");

            // 0.45 m/s short of the free return: periselene falls by ~557 km per m/s (brief §C) — into the ground.
            Encounter(3_158.3, 132.83 * MathD.DegreesToRadians, readout, target);
            Assert.That(readout.Kind, Is.EqualTo(EncounterKind.Impact));
            Assert.That(readout.ImpactTime, Is.EqualTo(readout.Time));
            Assert.That(readout.ImpactTime, Is.GreaterThan(readout.SoiEntryTime));
            Assert.That(readout.PeriapsisAltitude, Is.LessThan(0.0));
            Assert.That(readout.HasReturn, Is.False);

            Encounter(3_158.7, 132.83 * MathD.DegreesToRadians, readout, PlanTarget.None);
            Assert.That(readout.Kind, Is.EqualTo(EncounterKind.SphereOfInfluence), "with no target, the first SOI entry");
            Assert.That(readout.Body, Is.EqualTo(PlanarTestBodies.Moon));
            Assert.That(readout.PeriapsisTerrainAltitude, Is.EqualTo(readout.PeriapsisAltitude).Within(1e-6), "spherical ground at the datum");
        }

        [Test]
        public void Target_block_relative_inclination_phase_and_nodes()
        {
            // LEO inclined 28.5° to the Moon's plane, node line along +X, the vehicle at its northernmost point (u = 90°).
            double i = 28.5 * MathD.DegreesToRadians;
            var normal = new Vector3d(0, -System.Math.Sin(i), System.Math.Cos(i));
            var r = Vector3d.Cross(normal, Vector3d.UnitX).Normalized * Parking;
            Vector3d v = Vector3d.Cross(normal, r.Normalized) * System.Math.Sqrt(Mu / Parking);
            var state = new StateVector(r, v);
            Assert.That(r.Z, Is.GreaterThan(0));

            TargetReadout t = _rig.TargetReadouts.Compute(PlanarTestBodies.Earth, state, 0.0, PlanTarget.ForBody(PlanarTestBodies.Moon));
            double period = MathD.TwoPi * System.Math.Sqrt(Parking * Parking * Parking / Mu);
            Assert.That(t.Kind, Is.EqualTo(TargetKind.Body));
            Assert.That(t.RelativeInclination, Is.EqualTo(i).Within(1e-12));
            Assert.That(t.TimeToDescendingNode, Is.EqualTo(0.25 * period).Within(1e-6));
            Assert.That(t.TimeToAscendingNode, Is.EqualTo(0.75 * period).Within(1e-6));
            Assert.That(t.PlaneChangeAtAscendingNode, Is.EqualTo(2 * System.Math.Sqrt(Mu / Parking) * System.Math.Sin(i / 2)).Within(1e-6));
            Assert.That(t.Distance, Is.EqualTo((r - _rig.Ephemeris.StateRelativeToParent(PlanarTestBodies.Moon, 0).Position).Magnitude).Within(1e-6));

            // On the pad (S6 T6, the gate's `REL AN dv 163 962 m/s`): the ground's 465 m/s is a conic through the Earth — no relative nodes.
            Vector3d pad = r.Normalized * TestBodies.EarthRadius;
            TargetReadout onPad = _rig.TargetReadouts.Compute(PlanarTestBodies.Earth, new StateVector(pad, Vector3d.Cross(normal, pad.Normalized) * 465.0), 0.0,
                PlanTarget.ForBody(PlanarTestBodies.Moon));
            Assert.That(onPad.RelativeInclination, Is.EqualTo(i).Within(1e-12), "the plane is still the pad's");
            Assert.That(double.IsNaN(onPad.TimeToAscendingNode) && double.IsNaN(onPad.PlaneChangeAtAscendingNode), Is.True, "no node on the pad");
            Assert.That(double.IsNaN(onPad.TimeToDescendingNode) && double.IsNaN(onPad.PlaneChangeAtDescendingNode), Is.True);

            // Coplanar, the Moon 132.83° ahead.
            double lead = 132.83 * MathD.DegreesToRadians;
            TargetReadout phase = _rig.TargetReadouts.Compute(PlanarTestBodies.Earth, Parking_(lead, 5_000.0), 5_000.0, PlanTarget.ForBody(PlanarTestBodies.Moon));
            Assert.That(phase.HasPhaseAngle, Is.True);
            Assert.That(phase.PhaseAngle, Is.EqualTo(lead).Within(1e-12));
            Assert.That(phase.RelativeInclination, Is.EqualTo(0).Within(1e-12));

            TargetReadout own = _rig.TargetReadouts.Compute(PlanarTestBodies.Earth, state, 0.0, PlanTarget.ForBody(PlanarTestBodies.Earth));
            Assert.That(own.IsReferenceBody, Is.True);
            Assert.That(own.HasPhaseAngle, Is.False);
        }

        void Residual(double[] x, double[] f, EncounterReadout readout)
        {
            Encounter(x[0], x[1], readout, PlanTarget.ForBody(PlanarTestBodies.Moon));
            f[0] = readout.PeriapsisAltitude - 110_000.0;
            f[1] = readout.ReturnPeriapsisAltitude - 50_000.0;
        }

        /// <summary>TLI of <paramref name="deltaV"/> prograde at t = 0 with the Moon <paramref name="lead"/> ahead: the encounter.</summary>
        void Encounter(double deltaV, double lead, EncounterReadout into, PlanTarget target)
        {
            StateVector leo = Parking_(lead, 0.0);
            var tli = new StateVector(leo.Position, leo.Velocity + leo.Velocity.Normalized * deltaV);
            var prediction = new TrajectoryPrediction();
            _rig.Predictor.Predict(new PredictionRequest(PlanarTestBodies.Earth, tli, 0.0, 4, 30 * 86400.0, target.Body, PredictionPrecision.Fine), null, prediction);
            _rig.Encounters.Analyse(prediction, target, into);
        }
    }
}
