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

        /// <summary>The periselene the MCC aims at (the free return's 110 km, brief §C), m.</summary>
        const double MccPeriselene = 110e3;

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

            ProgramOutcome tliOutcome = vehicle.Program.Outcome;
            ProgramReport tliReport = vehicle.Program.Report;
            double flownDeltaV = (vehicle.SensedDeltaV - sensedAtIgnition).Magnitude;
            double loss = flownDeltaV - TliDeltaV;
            EncounterReadout flown = Encounter(sim, vehicle.ReferenceBody, vehicle.State, sim.Universe.Time, null);
            double omegaShift = Periapsis(vehicle.State, mu) - Periapsis(impulsive, mu);
            // The mid-course correction (addendum: post-MCC acceptance): solved at +1 d for a 110 km periselene at the planned
            // arrival, put in the plan, and flown by EXEC after a rails coast.
            double mccTime = sim.Universe.Time + 86400.0;
            double correction = Correction(sim, vehicle.State, sim.Universe.Time, mccTime, MccPeriselene, planned.PeriapsisTime, out double[] mcc,
                out EncounterReadout corrected);
            int mccNode = sim.PlanEditor.Add(vehicle.Id, mccTime).NodeId;
            sim.PlanEditor.SetComponents(vehicle.Id, mccNode, mcc[0], 0, mcc[1]);
            sim.Inputs.TryRead(vehicle.Id, out ControlInput coasting);
            // EXEC engaged before the coast, as the engage-by rule asks (UX return-and-entry §4): it turns, then waits on rails.
            sim.Inputs.Write(vehicle.Id, coasting.Commanded(0, AttitudeMode.StabilityAssist, Vector3d.Zero).WithProgram(FlightProgramId.Execute));
            // M6 (brief §8 procedure): the wings out for the coast — stowed, the battery would die in ≈ 5.6 h — and in again before the burn
            // (S3 at 0.9 g is over their 0.5 g limit).
            sim.Inputs.TryRead(vehicle.Id, out ControlInput engaged);
            sim.Inputs.Write(vehicle.Id, engaged.WithAppendages(DeployCommand.Deploy, DeployCommand.Deploy));
            sim.Steps(2);
            sim.Clock.RequestWarpRate(10000);
            for (int frame = 0; frame < 200000 && sim.Universe.Time < mccTime - 3600; frame++)
            {
                sim.Clock.RequestWarpRate(System.Math.Min(10000, System.Math.Max(1, (mccTime - 3600 - sim.Universe.Time) / 0.3)));
                sim.Coordinator.Advance(0.1);
            }

            sim.Inputs.TryRead(vehicle.Id, out engaged);
            sim.Inputs.Write(vehicle.Id, engaged.WithAppendages(DeployCommand.Stow, DeployCommand.Stow));
            sim.Clock.RequestWarpRate(1);
            sim.Steps(2000);
            sim.Clock.RequestWarpRate(10000);
            for (int frame = 0; frame < 200000 && sim.Clock.WarpRate > 1 || frame < 2; frame++)
            {
                sim.Coordinator.Advance(0.1);
            }

            double arrivedAt = sim.Universe.Time;
            sim.Clock.RequestWarpRate(1);
            sim.StepUntil(() => vehicle.Program.Outcome != ProgramOutcome.None
                                 && (vehicle.Program.Report.NodeId == mccNode || vehicle.Program.Outcome != ProgramOutcome.Completed), 20000);
            FlightProgramState mccRun = vehicle.Program;
            EncounterReadout final = Encounter(sim, vehicle.ReferenceBody, vehicle.State, sim.Universe.Time, null);
            TestContext.WriteLine($"MCC node {mcc[0]:F2} P, {mcc[1]:F2} R m/s at +1 d; warp stopped {mccTime - arrivedAt:F1} s before the node; " +
                                  $"{mccRun.Outcome}, residual {mccRun.Report.Value2 * 1000:F1} mm/s; periselene after it {final.PeriapsisAltitude / 1000:F1} km");

            TestContext.WriteLine($"upper stack {mass / 1000:F1} t; t_b {estimate.BurnTime:F1} s, t½ {estimate.IgnitionLead:F1} s, ignition at t_n − {NodeDelay - ignition:F2} s; " +
                                  $"{tliOutcome}, residual {tliReport.Value1:F4} m/s (energy measure), {ms} ms wall");
            TestContext.WriteLine($"Δv flown {flownDeltaV:F1} m/s: loss {loss:F2} m/s vs Robbins {estimate.FiniteBurnLoss:F2} m/s ({(loss / estimate.FiniteBurnLoss - 1) * 100:F1} %); " +
                                  $"ω shift {omegaShift * MathD.RadiansToDegrees:F3}°");
            TestContext.WriteLine($"periselene: planned {planned.PeriapsisAltitude / 1000:F1} km at +{planned.PeriapsisTime / 3600:F2} h; flown {flown.PeriapsisAltitude / 1000:F1} km " +
                                  $"at +{flown.PeriapsisTime / 3600:F2} h; MCC at +1 d {correction:F2} m/s → {corrected.PeriapsisAltitude / 1000:F1} km at +{corrected.PeriapsisTime / 3600:F2} h");

            Assert.That(tliOutcome, Is.EqualTo(ProgramOutcome.Completed));
            Assert.That(NodeDelay - ignition, Is.EqualTo(estimate.IgnitionLead).Within(sim.Settings.FixedStep), "t_start = t_n − t½ to one step");
            Assert.That(System.Math.Abs(tliReport.Value1), Is.LessThanOrEqualTo(0.02), "residual ≤ 0.02 m/s (energy measure, cut-off in the step)");
            Assert.That(loss, Is.EqualTo(estimate.FiniteBurnLoss).Within(0.05 * estimate.FiniteBurnLoss), "fixed-vector loss = Robbins ± 5 %");
            Assert.That(flown.Kind, Is.EqualTo(EncounterKind.SphereOfInfluence).Or.EqualTo(EncounterKind.Impact),
                "the flown path enters the Moon's sphere (uncorrected, the ω shift alone moves periselene by ~1,000 km: brief §B error budget)");
            Assert.That(correction, Is.LessThanOrEqualTo(CorrectionBudget), "the correction fits the brief's budget");
            Assert.That(mccRun.Outcome, Is.EqualTo(ProgramOutcome.Completed), "EXEC flew the MCC");
            Assert.That(final.PeriapsisAltitude, Is.InRange(100e3, 150e3), "post-MCC periselene 100–150 km");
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
        static double Correction(TestSimulation sim, StateVector state, double time, double at, double altitude, double arrival, out double[] components, out EncounterReadout result)
        {
            double[] x = { 0.0, 0.0 };
            components = x;
            result = null;
            for (int iteration = 0; iteration < 12; iteration++)
            {
                result = Encounter(sim, PlanarTestBodies.Earth, state, time, new[] { new ManoeuvreNode(1, at, PlanarTestBodies.Earth, x[0], 0, x[1]) });
                double f0 = (result.PeriapsisAltitude - altitude) / 1000.0, f1 = (result.PeriapsisTime - arrival) / 60.0;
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
                    jacobian[0, j] = ((g.PeriapsisAltitude - altitude) / 1000.0 - f0) / 0.01;
                    jacobian[1, j] = ((g.PeriapsisTime - arrival) / 60.0 - f1) / 0.01;
                }

                double det = jacobian[0, 0] * jacobian[1, 1] - jacobian[0, 1] * jacobian[1, 0];
                x[0] -= (jacobian[1, 1] * f0 - jacobian[0, 1] * f1) / det;
                x[1] -= (-jacobian[1, 0] * f0 + jacobian[0, 0] * f1) / det;
            }

            return System.Math.Sqrt(x[0] * x[0] + x[1] * x[1]);
        }
    }
}
