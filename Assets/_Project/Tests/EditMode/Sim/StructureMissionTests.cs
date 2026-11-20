using NUnit.Framework;
using Spatium.Core.Aerodynamics;
using Spatium.Core.Flight;
using Spatium.Core.Math;
using Spatium.Core.Simulation;
using Spatium.Core.Structure;
using Spatium.Core.Vehicles;
using Spatium.Tests.EditMode.Core.Support;

namespace Spatium.Tests.EditMode.Sim
{
    /// <summary>
    /// Structural loads in flight (category LongRun, ADR-0018), on LV-1 (<see cref="TestVehicles.Lv1"/>) with the default
    /// joint limits (<see cref="StructuralLimitRules"/>): the nominal ascent stays under 60 % at every connection; a hard
    /// pitch-over near max-Q breaks it on bending at its most utilised joint, and the pieces fly on stably until they are
    /// down.
    /// </summary>
    [Category("LongRun")]
    public sealed class StructureMissionTests
    {
        /// <summary>The pitch-over starts on the way up to max-Q (LV-1 peaks at ≈ 31 kPa), Pa.</summary>
        const double ForcingPressure = 25000;

        /// <summary>Time the pieces are given to come down after the pitch-over, s.</summary>
        const double Horizon = 900;

        /// <summary>Tumbling debris stays well under this, rad/s (aerodynamic damping bounds it; a runaway would not).</summary>
        const double MaxDebrisRate = 10;

        [SetUp]
        public void OnlyWhenRequested() => LongRunGate.RequireRequest();

        [Test]
        public void LV1_nominal_ascent_peaks_below_60_percent_at_every_connection()
        {
            var mission = new AscentMission(TestVehicles.Lv1(), AscentMission.Lv1Parameters);
            Assert.That(mission.Fly(1500), Is.True, "orbit reached");
            MissionRunTests.Report(mission);
            TestContext.WriteLine(mission.Structure.Table());
            Assert.That(mission.Sim.Events.Broken, Is.Empty, "nothing broke");
            Assert.That(mission.Structure.MaxUtilisation, Is.LessThan(0.6), "every connection under 60 % of its limit");
            Assert.That(mission.Vehicle.MaxStructuralLoad.Utilisation, Is.EqualTo(mission.Structure.MaxUtilisation).Within(1e-12), "the saved peak");
        }

        /// <summary>
        /// Off-nominal: from q = 25 kPa on the way up to max-Q the program keeps the throttle and staging but the nose is
        /// commanded <paramref name="degrees"/> above the air-relative prograde — a hard pitch-over. LV-1 must break first at
        /// the connection whose bending utilisation is highest, on bending, near max-Q; then every piece must fly on with a
        /// finite state and bounded angular rate until it is on the ground.
        /// <para>The default limits survive the attitude controller's full gimbal authority and a steady angle of attack up
        /// to ≈ 45° at max-Q: the slice's aerodynamics give cross-flow normal force only (∝ sin²α, no slender-body lift),
        /// so a held 12° loads LV-1's worst joint to under 10 % in bending (see the task report).</para>
        /// </summary>
        [TestCase(60.0)]
        [TestCase(90.0)]
        public void LV1_pitched_hard_over_near_max_Q_breaks_on_bending_at_its_most_utilised_joint_and_the_debris_stays_stable(double degrees)
        {
            double pitch = degrees * MathD.DegreesToRadians;
            var mission = new AscentMission(TestVehicles.Lv1(), AscentMission.Lv1Parameters);
            TestSimulation sim = mission.Sim;
            VehicleState vehicle = mission.Vehicle;
            mission.Engage();
            sim.StepUntil(() => vehicle.Situation == Situation.Flying && Air(sim, vehicle).DynamicPressure >= ForcingPressure, 5000);
            double forcedAt = sim.Universe.Time;

            int expectedChild = -1;
            double pressureAtBreak = 0, maxRate = 0;
            double end = forcedAt + Horizon;
            while (sim.Universe.Time < end && !AllDown(sim))
            {
                if (sim.Events.Broken.Count == 0)
                {
                    ControlInput program = sim.Guidance.Guide(sim.Reader(vehicle), mission.Program);
                    sim.Inputs.Write(vehicle.Id, new ControlInput(program.Throttle, 0, 0, 0, AttitudeMode.HoldDirection, PitchedOver(sim, vehicle, pitch), program.StageRequestCount));
                }

                sim.Steps(1);
                if (expectedChild < 0 && sim.Events.Broken.Count > 0)
                {
                    // The whole vehicle's loads of the breaking step are still on it (the pieces are evaluated next step).
                    expectedChild = HighestBendingUtilisation(sim, vehicle.Structure);
                    pressureAtBreak = Air(sim, vehicle).DynamicPressure;
                    sim.Inputs.Write(vehicle.Id, new ControlInput(0, 0, 0, 0, AttitudeMode.StabilityAssist, Vector3d.Zero, vehicle.Commands.LastStageRequestCount));
                }

                foreach (VehicleState piece in sim.Universe.Vehicles)
                {
                    Assert.That(Finite(piece.Position) && Finite(piece.Velocity) && Finite(piece.AngularVelocity), Is.True, $"{piece.Name} state finite");
                    maxRate = System.Math.Max(maxRate, piece.AngularVelocity.Magnitude);
                }
            }

            foreach (PartBroken broken in sim.Events.Broken)
            {
                TestContext.WriteLine($"T+{broken.Time - forcedAt:F2} s: {broken.Vehicle} broke at part #{broken.PartInstanceId} on {broken.Component}, {broken.Load / 1000:F0} k of {broken.Limit / 1000:F0} k");
            }

            foreach (VehicleState piece in sim.Universe.Vehicles)
            {
                TestContext.WriteLine($"{piece.Name} ({piece.Parts.Count} parts, {piece.Stages.Count} stages): {piece.Situation}");
            }

            TestContext.WriteLine($"q at the first break {pressureAtBreak / 1000:F1} kPa; largest angular rate {maxRate:F2} rad/s; all down by T+{sim.Universe.Time - forcedAt:F0} s");
            Assert.That(sim.Events.Broken, Is.Not.Empty, "it broke");
            Assert.That(sim.Events.Broken[0].Component, Is.EqualTo(LoadComponent.Bending), "on bending");
            Assert.That(sim.Events.Broken[0].PartInstanceId, Is.EqualTo(expectedChild), "at the connection with the highest bending utilisation");
            Assert.That(pressureAtBreak, Is.GreaterThan(20000), "near max-Q");
            Assert.That(maxRate, Is.LessThan(MaxDebrisRate), "angular rates bounded");
            Assert.That(AllDown(sim), Is.True, "every piece on the ground within the horizon");
        }

        /// <summary>The air-relative prograde pitched up (toward the local vertical) by <paramref name="pitch"/>.</summary>
        static Vector3d PitchedOver(TestSimulation sim, VehicleState vehicle, double pitch)
        {
            Vector3d prograde = Air(sim, vehicle).AirVelocity.Normalized;
            Vector3d up = vehicle.Position.Normalized;
            Vector3d normal = (up - prograde * Vector3d.Dot(up, prograde)).Normalized;
            return prograde * System.Math.Cos(pitch) + normal * System.Math.Sin(pitch);
        }

        static FlightConditions Air(TestSimulation sim, VehicleState vehicle) =>
            sim.Conditions.For(vehicle.ReferenceBody, vehicle.Position, vehicle.Velocity, vehicle.Attitude);

        static bool AllDown(TestSimulation sim)
        {
            foreach (VehicleState piece in sim.Universe.Vehicles)
            {
                if (piece.Situation != Situation.Destroyed && piece.Situation != Situation.Landed && piece.Situation != Situation.Splashed)
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>The child part of the connection with the highest bending load over bending limit; prints every connection.</summary>
        static int HighestBendingUtilisation(TestSimulation sim, StructuralLoads loads)
        {
            int child = -1;
            double best = 0;
            for (int i = 0; i < loads.Count; i++)
            {
                ConnectionLoad load = loads[i];
                double limit = System.Math.Min(Limits(sim, load.ChildPartInstanceId).MaxBending, Limits(sim, load.ParentPartInstanceId).MaxBending);
                double utilisation = load.Bending / limit;
                TestContext.WriteLine($"  {load.ParentName} → {load.ChildName} #{load.ChildPartInstanceId}: bending {load.Bending / 1000:F0} kN·m ({utilisation * 100:F0} %), " +
                                      $"axial {load.Axial / 1000:F0} kN, shear {load.Shear / 1000:F0} kN; governing {load.Governing} {load.Utilisation * 100:F0} %");
                if (utilisation > best)
                {
                    best = utilisation;
                    child = load.ChildPartInstanceId;
                }
            }

            return child;
        }

        static StructuralLimits Limits(TestSimulation sim, int instanceId)
        {
            foreach (VehicleState piece in sim.Universe.Vehicles)
            {
                int index = piece.IndexOfPart(instanceId);
                if (index >= 0)
                {
                    return sim.Parts.Get(piece.Parts[index].DefinitionId).Structure;
                }
            }

            throw new System.InvalidOperationException($"No part #{instanceId}.");
        }

        static bool Finite(Vector3d v) => !double.IsNaN(v.X + v.Y + v.Z) && !double.IsInfinity(v.X + v.Y + v.Z);
    }
}
