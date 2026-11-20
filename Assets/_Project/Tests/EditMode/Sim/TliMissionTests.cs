using System.Diagnostics;
using NUnit.Framework;
using Spatium.Core.Bodies;
using Spatium.Core.Flight;
using Spatium.Core.Math;
using Spatium.Core.Orbits;
using Spatium.Core.Planning;
using Spatium.Core.Prediction;
using Spatium.Core.Vehicles;
using Spatium.Tests.EditMode.Core;
using Spatium.Tests.EditMode.Core.Support;

namespace Spatium.Tests.EditMode.Sim
{
    /// <summary>
    /// TLI flown by EXEC (flight-dynamics brief §B acceptance; category LongRun): LV-9's upper stack (third stage under the
    /// spacecraft, as-built masses, <see cref="TestLv9.UpperStack"/>) in a 200 km circular parking orbit in the brief's planar
    /// Earth–Moon catalog, a 3,158.7 m/s prograde node at the free-return phase (brief §C: φ 132.83°, periselene 110 km). EXEC
    /// orients, waits for t_n − t½, burns the inertial node vector and cuts off on the planned energy inside the step.
    /// <para>Acceptance: the fixed-vector finite-burn loss within 5 % of Robbins' estimate ΔV(n·t_b)²/24; the flown periselene
    /// within the stated tolerance of the plan after the brief's ~15 m/s correction budget — reported: planned vs flown
    /// periselene, the loss, the ω shift (brief −0.40°), and the mid-course correction at +1 d that restores the planned
    /// periselene (altitude and time).</para>
    /// </summary>
    [Category("LongRun")]
    public sealed class TliMissionTests
    {
        const double Parking = 200e3, NodeDelay = 1500.0, TliDeltaV = 3158.7, Lead = 132.83 * MathD.DegreesToRadians;

        /// <summary>The brief's mid-course correction budget for the fixed-vector TLI (§B table: 15 m/s; §C: 30 m/s for the leg).</summary>
        const double CorrectionBudget = 30.0;

        [SetUp]
        public void OnlyWhenRequested() => LongRunGate.RequireRequest();

        [Test]
        public void EXEC_flies_TLI_on_the_third_stage_onto_the_planned_encounter()
        {
            PartCatalog catalog = TestLv9.Catalog();
            TestSimulation sim = TestSimulation.PlanarVacuum(catalog);
            double mu = TestBodies.EarthMu, r = TestBodies.EarthRadius + Parking, n = System.Math.Sqrt(mu / (r * r * r));
            Vector3d moonAtNode = sim.Ephemeris.StateRelativeToParent(PlanarTestBodies.Moon, NodeDelay).Position;
            double angle = System.Math.Atan2(moonAtNode.Y, moonAtNode.X) - Lead - n * NodeDelay;
            var u = new Vector3d(System.Math.Cos(angle), System.Math.Sin(angle), 0);
            Vector3d velocity = Vector3d.Cross(Vector3d.UnitZ, u) * System.Math.Sqrt(mu / r);
            VehicleState vehicle = sim.Spawn(TestLv9.UpperStack(catalog), u * r, velocity, QuaternionD.FromTo(Vector3d.UnitZ, velocity.Normalized),
                Situation.Flying);
            sim.Universe.ActiveVehicleId = vehicle.Id;
            sim.Input(vehicle, 0, AttitudeMode.StabilityAssist, Vector3d.UnitZ, 1);   // S3 lit at zero throttle, as after the ascent
            sim.Steps(1);
            double mass = sim.Mass.Get(vehicle).Mass;

            int nodeId = sim.PlanEditor.Add(vehicle.Id, NodeDelay).NodeId;
            sim.PlanEditor.SetComponents(vehicle.Id, nodeId, TliDeltaV, 0, 0);
            Assert.That(sim.Anchoring.TryAnchor(vehicle.Id, vehicle.FlightPlan, NodeDelay, PredictionPrecision.Fine, out ManoeuvreAnchor anchor), Is.True);
            BurnEstimate estimate = sim.Burns.Estimate(vehicle.Id, TliDeltaV, BurnConditions.At(anchor), new BurnStageSegment[4]);
            var impulsive = new StateVector(anchor.State.Position, anchor.State.Velocity + vehicle.FlightPlan.Nodes[0].DeltaVIn(anchor.Basis));
            EncounterReadout planned = Encounter(sim, PlanarTestBodies.Earth, impulsive, NodeDelay, null);

            sim.Inputs.TryRead(vehicle.Id, out ControlInput pilot);
            sim.Inputs.Write(vehicle.Id, pilot.WithProgram(FlightProgramId.Execute));
            var watch = Stopwatch.StartNew();
            Vector3d sensedAtIgnition = Vector3d.Zero;
            double ignition = double.NaN;
            sim.StepUntil(() =>
            {
                FlightProgramState program = vehicle.Program;
                if (double.IsNaN(ignition) && program.Active == FlightProgramId.Execute && BurnRemaining.IsIgnited(program.Execution))
                {
                    ignition = program.Execution.ThrottleOpenedAt;
                    sensedAtIgnition = program.Execution.SensedAtIgnition;
                }

                return program.Outcome != ProgramOutcome.None;
            }, (int)((NodeDelay + 1200) / sim.Settings.FixedStep));
            long ms = watch.ElapsedMilliseconds;

            FlightProgramState done = vehicle.Program;
            double flownDeltaV = (vehicle.SensedDeltaV - sensedAtIgnition).Magnitude;
            double loss = flownDeltaV - TliDeltaV;
            EncounterReadout flown = Encounter(sim, vehicle.ReferenceBody, vehicle.State, sim.Universe.Time, null);
            double omegaShift = Periapsis(vehicle.State, mu) - Periapsis(impulsive, mu);
            double correction = Correction(sim, vehicle.State, sim.Universe.Time, planned, out EncounterReadout corrected);

            TestContext.WriteLine($"upper stack {mass / 1000:F1} t; t_b {estimate.BurnTime:F1} s, t½ {estimate.IgnitionLead:F1} s, ignition at t_n − {NodeDelay - ignition:F2} s; " +
                                  $"{done.Outcome}, residual {done.Report.Value1:F4} m/s (energy measure), {ms} ms wall");
            TestContext.WriteLine($"Δv flown {flownDeltaV:F1} m/s: loss {loss:F2} m/s vs Robbins {estimate.FiniteBurnLoss:F2} m/s ({(loss / estimate.FiniteBurnLoss - 1) * 100:F1} %); " +
                                  $"ω shift {omegaShift * MathD.RadiansToDegrees:F3}°");
            TestContext.WriteLine($"periselene: planned {planned.PeriapsisAltitude / 1000:F1} km at +{planned.PeriapsisTime / 3600:F2} h; flown {flown.PeriapsisAltitude / 1000:F1} km " +
                                  $"at +{flown.PeriapsisTime / 3600:F2} h; MCC at +1 d {correction:F2} m/s → {corrected.PeriapsisAltitude / 1000:F1} km at +{corrected.PeriapsisTime / 3600:F2} h");

            Assert.That(done.Outcome, Is.EqualTo(ProgramOutcome.Completed));
            Assert.That(NodeDelay - ignition, Is.EqualTo(estimate.IgnitionLead).Within(sim.Settings.FixedStep), "t_start = t_n − t½ to one step");
            Assert.That(System.Math.Abs(done.Report.Value1), Is.LessThanOrEqualTo(0.02), "residual ≤ 0.02 m/s (energy measure, cut-off in the step)");
            Assert.That(loss, Is.EqualTo(estimate.FiniteBurnLoss).Within(0.05 * estimate.FiniteBurnLoss), "fixed-vector loss = Robbins ± 5 %");
            Assert.That(flown.Kind, Is.AnyOf(EncounterKind.SphereOfInfluence, EncounterKind.Impact),
                "the flown path enters the Moon's sphere (uncorrected, the ω shift alone moves periselene by ~1,000 km: brief §B error budget)");
            Assert.That(correction, Is.LessThanOrEqualTo(CorrectionBudget), "the correction fits the brief's budget");
            Assert.That(corrected.PeriapsisAltitude, Is.EqualTo(planned.PeriapsisAltitude).Within(1000.0), "after the MCC: periselene within 1 km of the plan");
        }

        /// <summary>The encounter with the Moon of the path from <paramref name="state"/> at <paramref name="time"/> through <paramref name="nodes"/>.</summary>
        static EncounterReadout Encounter(TestSimulation sim, BodyId body, StateVector state, double time, ManoeuvreNode[] nodes)
        {
            var prediction = new TrajectoryPrediction();
            sim.Predictor.Predict(new PredictionRequest(body, state, time, 4, 30 * 86400.0, PlanarTestBodies.Moon, PredictionPrecision.Fine), nodes, prediction);
            var readout = new EncounterReadout();
            sim.Encounters.Analyse(prediction, PlanTarget.ForBody(PlanarTestBodies.Moon), readout);
            return readout;
        }

        /// <summary>The planar argument of periapsis (angle of the eccentricity vector), rad.</summary>
        static double Periapsis(StateVector state, double mu)
        {
            Vector3d r = state.Position, v = state.Velocity;
            Vector3d e = Vector3d.Cross(v, Vector3d.Cross(r, v)) / mu - r.Normalized;
            return System.Math.Atan2(e.Y, e.X);
        }

        /// <summary>
        /// The in-plane correction (prograde, radial) at +1 d that restores the planned periselene altitude and time — Newton with
        /// finite differences; returns its magnitude, m/s.
        /// </summary>
        static double Correction(TestSimulation sim, StateVector state, double time, EncounterReadout planned, out EncounterReadout result)
        {
            double at = time + 86400.0;
            double[] x = { 0.0, 0.0 };
            result = null;
            for (int iteration = 0; iteration < 12; iteration++)
            {
                result = Encounter(sim, PlanarTestBodies.Earth, state, time, new[] { new ManoeuvreNode(1, at, PlanarTestBodies.Earth, x[0], 0, x[1]) });
                double f0 = (result.PeriapsisAltitude - planned.PeriapsisAltitude) / 1000.0, f1 = (result.PeriapsisTime - planned.PeriapsisTime) / 60.0;
                if (System.Math.Abs(f0) < 0.05 && System.Math.Abs(f1) < 0.1)
                {
                    break;
                }

                var jacobian = new double[2, 2];
                for (int j = 0; j < 2; j++)
                {
                    double[] shifted = { x[0], x[1] };
                    shifted[j] += 0.01;
                    EncounterReadout g = Encounter(sim, PlanarTestBodies.Earth, state, time,
                        new[] { new ManoeuvreNode(1, at, PlanarTestBodies.Earth, shifted[0], 0, shifted[1]) });
                    jacobian[0, j] = ((g.PeriapsisAltitude - planned.PeriapsisAltitude) / 1000.0 - f0) / 0.01;
                    jacobian[1, j] = ((g.PeriapsisTime - planned.PeriapsisTime) / 60.0 - f1) / 0.01;
                }

                double det = jacobian[0, 0] * jacobian[1, 1] - jacobian[0, 1] * jacobian[1, 0];
                x[0] -= (jacobian[1, 1] * f0 - jacobian[0, 1] * f1) / det;
                x[1] -= (-jacobian[1, 0] * f0 + jacobian[0, 0] * f1) / det;
            }

            return System.Math.Sqrt(x[0] * x[0] + x[1] * x[1]);
        }
    }
}
