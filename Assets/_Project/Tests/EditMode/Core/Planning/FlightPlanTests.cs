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
    /// <summary>Plan edits and revision (UX §3.1–3.2), the node basis and its re-anchoring across an SOI change (brief §B, §G B).</summary>
    public sealed class FlightPlanTests
    {
        const double Mu = TestBodies.EarthMu;
        const double T0 = 1_000.0;

        PlanningRig _rig;
        VehicleState _vehicle;

        [SetUp]
        public void SetUp()
        {
            _rig = new PlanningRig(PlanarTestBodies.CreateCatalog());
            _vehicle = _rig.Place(PlanarTestBodies.Earth, Leo(0.0), T0);
        }

        static double Period => MathD.TwoPi * System.Math.Sqrt(TestTrajectories.ParkingRadius * TestTrajectories.ParkingRadius * TestTrajectories.ParkingRadius / Mu);

        static StateVector Leo(double angle)
        {
            double r = TestTrajectories.ParkingRadius;
            return new StateVector(new Vector3d(System.Math.Cos(angle), System.Math.Sin(angle), 0) * r,
                new Vector3d(-System.Math.Sin(angle), System.Math.Cos(angle), 0) * System.Math.Sqrt(Mu / r));
        }

        [Test]
        public void Edits_keep_nodes_in_time_order_with_stable_ids_and_bump_the_revision()
        {
            PlanEditResult a = _rig.Editor.Add(_vehicle.Id, T0 + 2_000.0);
            PlanEditResult b = _rig.Editor.Add(_vehicle.Id, T0 + 1_000.0);
            Assert.That(a.Applied && b.Applied, Is.True);
            FlightPlan plan = _rig.Reader.PlanOf(_vehicle.Id);
            Assert.That(plan.Count, Is.EqualTo(2));
            Assert.That(plan.Nodes[0].Id, Is.EqualTo(b.NodeId), "time order, not creation order");
            Assert.That(plan.Nodes[0].FrameBody, Is.EqualTo(PlanarTestBodies.Earth), "anchored to the patch's body");
            Assert.That(plan.Revision, Is.EqualTo(2));

            Assert.That(_rig.Editor.SetComponents(_vehicle.Id, a.NodeId, 10, -2, 3).Revision, Is.EqualTo(3));
            Assert.That(_rig.Reader.PlanOf(_vehicle.Id).Nodes[1].DeltaVMagnitude, Is.EqualTo(System.Math.Sqrt(113)).Within(1e-12));

            // A move cannot pass the next node or the present: it stops a separation short (UX §3.2).
            PlanEditResult past = _rig.Editor.Move(_vehicle.Id, b.NodeId, T0 + 5_000.0);
            Assert.That(past.Clamped, Is.True);
            Assert.That(past.Time, Is.EqualTo(T0 + 2_000.0 - _rig.Planning.MinimumNodeSeparation));
            PlanEditResult early = _rig.Editor.Move(_vehicle.Id, b.NodeId, T0 - 50.0);
            Assert.That(early.Clamped, Is.True);
            Assert.That(early.Time, Is.EqualTo(T0));

            Assert.That(_rig.Editor.Delete(_vehicle.Id, b.NodeId).Applied, Is.True);
            PlanEditResult c = _rig.Editor.Add(_vehicle.Id, T0 + 3_000.0);
            Assert.That(c.NodeId, Is.GreaterThan(a.NodeId), "ids are never reused");
            Assert.That(_rig.Editor.Delete(_vehicle.Id, b.NodeId).Outcome, Is.EqualTo(PlanEditOutcome.NoNode));
            PlanEditResult cleared = _rig.Editor.Clear(_vehicle.Id);
            Assert.That(_rig.Reader.PlanOf(_vehicle.Id).Count, Is.Zero);
            Assert.That(cleared.Revision, Is.EqualTo(plan.Revision + 6));
            Assert.That(_rig.Editor.Add(_vehicle.Id, T0 - 1.0).Outcome, Is.EqualTo(PlanEditOutcome.InPast));
        }

        [Test]
        public void Plan_invariants_hold_for_adds_boxed_moves_and_burning_nodes()
        {
            int first = _rig.Editor.Add(_vehicle.Id, T0 + 1000.0).NodeId;
            Assert.That(_rig.Editor.Add(_vehicle.Id, T0 + 1000.0).Outcome, Is.EqualTo(PlanEditOutcome.TooClose), "an add on an existing node's time");
            // A plan the editor could not make (adds keep a separation), e.g. from an older save: the middle node is boxed in.
            int second = 2, third = 3;
            _vehicle.FlightPlan = new FlightPlan(new[]
            {
                _vehicle.FlightPlan.Nodes[0], new ManoeuvreNode(second, T0 + 1001.5, PlanarTestBodies.Earth, 0, 0, 0),
                new ManoeuvreNode(third, T0 + 1001.8, PlanarTestBodies.Earth, 0, 0, 0),
            }, 4, _vehicle.FlightPlan.Revision + 1);
            int revision = _vehicle.FlightPlan.Revision;
            PlanEditResult boxed = _rig.Editor.Move(_vehicle.Id, second, T0 + 1002.0);
            Assert.That(boxed.Outcome, Is.EqualTo(PlanEditOutcome.NoRoom), "0.8 s between its neighbours, a 1 s separation each side: no room");
            Assert.That(_vehicle.FlightPlan.Revision, Is.EqualTo(revision), "and nothing changed");

            // EXEC burning the first node: every edit of it is refused; the others are free.
            _vehicle.Program.Engage(Spatium.Core.Flight.FlightProgramId.Execute, null);
            _vehicle.Program.Execution = new Spatium.Core.Flight.NodeExecutionMemory { NodeId = first, Phase = Spatium.Core.Flight.ProgramPhase.ExecBurn };
            Assert.That(_rig.Editor.SetComponents(_vehicle.Id, first, 10, 0, 0).Outcome, Is.EqualTo(PlanEditOutcome.Burning));
            Assert.That(_rig.Editor.Delete(_vehicle.Id, first).Outcome, Is.EqualTo(PlanEditOutcome.Burning));
            Assert.That(_rig.Editor.SetComponents(_vehicle.Id, third, 10, 0, 0).Outcome, Is.EqualTo(PlanEditOutcome.Applied));
        }

        [Test]
        public void One_orbit_later_is_one_period_and_refused_on_an_open_path()
        {
            int id = _rig.Editor.Add(_vehicle.Id, T0 + 600.0).NodeId;
            PlanEditResult later = _rig.Editor.ShiftOrbits(_vehicle.Id, id, 1);
            Assert.That(later.Applied, Is.True);
            Assert.That(later.Time, Is.EqualTo(T0 + 600.0 + Period).Within(1e-6));
            Assert.That(_rig.Editor.ShiftOrbits(_vehicle.Id, id, -1).Time, Is.EqualTo(T0 + 600.0).Within(1e-6));

            // After an escape burn the second node sits on a hyperbola: no next orbit.
            _rig.Editor.SetComponents(_vehicle.Id, id, 3_500.0, 0, 0);
            int second = _rig.Editor.Add(_vehicle.Id, T0 + 3_600.0).NodeId;
            Assert.That(_rig.Editor.ShiftOrbits(_vehicle.Id, second, 1).Outcome, Is.EqualTo(PlanEditOutcome.OpenPath));
        }

        [Test]
        public void A_landed_vehicle_has_no_trajectory_to_plan_on()
        {
            _vehicle.Situation = Situation.Landed;
            Assert.That(_rig.Editor.Add(_vehicle.Id, T0 + 100.0).Outcome, Is.EqualTo(PlanEditOutcome.NoTrajectory));
        }

        [Test]
        public void Manoeuvre_basis_is_orthonormal_and_right_handed()
        {
            var states = new[]
            {
                Leo(0.3),
                new StateVector(new Vector3d(7e6, -2e6, 3e5), new Vector3d(1e3, 7.4e3, -2e3)),
                new StateVector(new Vector3d(-4e8, 1e7, 2e7), new Vector3d(-100.0, -950.0, 30.0)),
            };
            foreach (StateVector s in states)
            {
                ManoeuvreBasis b = ManoeuvreBasis.At(s);
                Assert.That(b.Prograde.Magnitude, Is.EqualTo(1).Within(1e-15));
                Assert.That(b.Normal.Magnitude, Is.EqualTo(1).Within(1e-15));
                Assert.That(b.Radial.Magnitude, Is.EqualTo(1).Within(1e-15));
                Assert.That(Vector3d.Dot(b.Prograde, b.Normal), Is.EqualTo(0).Within(1e-15));
                Assert.That(Vector3d.Dot(b.Prograde, b.Radial), Is.EqualTo(0).Within(1e-15));
                Assert.That(Vector3d.Dot(b.Normal, b.Radial), Is.EqualTo(0).Within(1e-15));
                Assert.That(Vector3d.Distance(Vector3d.Cross(b.Prograde, b.Normal), b.Radial), Is.LessThan(1e-15));
                Assert.That(Vector3d.Dot(b.Radial, s.Position), Is.GreaterThanOrEqualTo(0), "radial points out (rv ≥ 0 side)");
            }
        }

        [Test]
        public void Moving_a_node_across_an_SOI_change_keeps_its_inertial_delta_v()
        {
            // Brief §G B: re-anchoring preserves the inertial Δv vector to 1e-12 relative; the frame body becomes the Moon.
            StateVector moon = _rig.Ephemeris.StateRelativeToParent(PlanarTestBodies.Moon, T0);
            double rc = moon.Position.Magnitude;
            double rv = rc - 50_000_000.0;
            double behind = 20.0 * MathD.DegreesToRadians;
            double angle = System.Math.Atan2(moon.Position.Y, moon.Position.X) - behind;
            var outer = new StateVector(new Vector3d(System.Math.Cos(angle), System.Math.Sin(angle), 0) * rv,
                new Vector3d(-System.Math.Sin(angle), System.Math.Cos(angle), 0) * System.Math.Sqrt(Mu / rv));
            _rig.Place(PlanarTestBodies.Earth, outer, T0);
            VehicleState vehicle = _rig.Universe.Vehicles[0];
            TrajectoryPrediction path = _rig.PredictPlan(vehicle, BodyId.None, 2);
            double entry = path.Patches[0].EndTime;

            int id = _rig.Editor.Add(vehicle.Id, entry - 3_600.0).NodeId;
            _rig.Editor.SetComponents(vehicle.Id, id, 12.0, -3.0, 5.0);
            Assert.That(_rig.Anchoring.TryAnchor(vehicle.Id, FlightPlan.Empty, entry - 3_600.0, PredictionPrecision.Fine, out ManoeuvreAnchor before), Is.True);
            Assert.That(before.Body, Is.EqualTo(PlanarTestBodies.Earth));
            Vector3d inertial = before.Basis.ToInertial(12.0, -3.0, 5.0);

            PlanEditResult moved = _rig.Editor.Move(vehicle.Id, id, entry + 3_600.0);
            Assert.That(moved.Applied && moved.Reanchored, Is.True);
            ManoeuvreNode node = _rig.Reader.PlanOf(vehicle.Id).Nodes[0];
            Assert.That(node.FrameBody, Is.EqualTo(PlanarTestBodies.Moon));
            Assert.That(_rig.Anchoring.TryAnchor(vehicle.Id, FlightPlan.Empty, entry + 3_600.0, PredictionPrecision.Fine, out ManoeuvreAnchor after), Is.True);
            Assert.That(after.Body, Is.EqualTo(PlanarTestBodies.Moon));
            Vector3d kept = node.DeltaVIn(after.Basis);
            Assert.That(Vector3d.Distance(kept, inertial) / inertial.Magnitude, Is.LessThan(1e-12));
            Assert.That(node.Prograde, Is.Not.EqualTo(12.0).Within(1e-3), "the components did change");
        }

        [Test]
        public void A_node_applies_its_delta_v_in_its_own_frame_body_basis()
        {
            // A node recorded in the Earth's frame but sitting inside the Moon's region adds the Earth-frame basis vector.
            var rig = new PlanningRig(PlanarTestBodies.CreateCatalog());
            StateVector moon = rig.Ephemeris.StateRelativeToParent(PlanarTestBodies.Moon, 0.0);
            var near = new StateVector(new Vector3d(20_000_000.0, 0, 0), new Vector3d(0, 300.0, 50.0));
            const double at = 600.0;
            var node = new ManoeuvreNode(1, at, PlanarTestBodies.Earth, 7.0, 2.0, -4.0);
            var prediction = new TrajectoryPrediction();
            rig.Predictor.Predict(new PredictionRequest(PlanarTestBodies.Moon, near, 0.0, 3, 3_600.0, BodyId.None, PredictionPrecision.Fine), new[] { node }, prediction);

            TrajectoryPatch before = prediction.Patches[0], after = prediction.Patches[1];
            Assert.That(before.End, Is.EqualTo(TrajectoryPatchEnd.Manoeuvre));
            Assert.That(after.AfterNode, Is.EqualTo(0));
            Assert.That(after.IsPlanned && !before.IsPlanned, Is.True);
            StateVector inEarth = before.EndState + rig.Ephemeris.StateRelativeTo(PlanarTestBodies.Moon, PlanarTestBodies.Earth, at);
            Vector3d expected = ManoeuvreBasis.At(inEarth).ToInertial(7.0, 2.0, -4.0);
            Assert.That(Vector3d.Distance(after.StartState.Velocity - before.EndState.Velocity, expected), Is.LessThan(1e-12));
            Assert.That(moon.Position.Magnitude, Is.GreaterThan(0));
        }

        [Test]
        public void Node_states_follow_time_ignition_and_reach()
        {
            var classifier = new NodeStateClassifier(new NullNodeExecutionStatus(), _rig.Planning);
            int first = _rig.Editor.Add(_vehicle.Id, T0 + 1_000.0).NodeId;
            int second = _rig.Editor.Add(_vehicle.Id, T0 + 6_000.0).NodeId;
            FlightPlan plan = _rig.Reader.PlanOf(_vehicle.Id);
            TrajectoryPrediction prediction = _rig.PredictPlan(_vehicle, BodyId.None);

            Assert.That(classifier.Classify(_vehicle.Id, plan, 0, prediction, T0, 100.0), Is.EqualTo(ManoeuvreNodeState.Next));
            Assert.That(classifier.Classify(_vehicle.Id, plan, 1, prediction, T0, 100.0), Is.EqualTo(ManoeuvreNodeState.Planned));
            Assert.That(classifier.Classify(_vehicle.Id, plan, 0, prediction, T0 + 1_000.0 - 100.0 - 60.0, 100.0), Is.EqualTo(ManoeuvreNodeState.Imminent),
                "within the lead plus 60 s");
            Assert.That(classifier.Classify(_vehicle.Id, plan, 0, prediction, T0 + 1_001.0, 100.0), Is.EqualTo(ManoeuvreNodeState.Missed));
            Assert.That(classifier.Classify(_vehicle.Id, plan, 1, prediction, T0 + 1_001.0, 100.0), Is.EqualTo(ManoeuvreNodeState.Next), "next after a missed one");

            // A deorbit burn on the first node ends the path in impact before the second: INVALID.
            _rig.Editor.SetComponents(_vehicle.Id, first, -400.0, 0, 0);
            plan = _rig.Reader.PlanOf(_vehicle.Id);
            prediction = _rig.PredictPlan(_vehicle, BodyId.None);
            Assert.That(prediction.ReachesNode(1), Is.False);
            Assert.That(classifier.Classify(_vehicle.Id, plan, 1, prediction, T0, 100.0), Is.EqualTo(ManoeuvreNodeState.Invalid));
            Assert.That(second, Is.GreaterThan(first));
        }
    }
}
