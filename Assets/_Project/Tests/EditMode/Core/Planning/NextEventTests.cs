using NUnit.Framework;
using Spatium.Core.Math;
using Spatium.Core.Orbits;
using Spatium.Core.Planning;
using Spatium.Core.Vehicles;
using Spatium.Tests.EditMode.Core.Support;

namespace Spatium.Tests.EditMode.Core.Planning
{
    /// <summary>"Warp to next event" (UX §3.6) and the plan's warp stop at ignition − lead (UX §5.1).</summary>
    public sealed class NextEventTests
    {
        const double Mu = TestBodies.EarthMu;
        const double T0 = 10_000.0;
        static readonly double Ve = 363.0 * PhysicalConstants.StandardGravity;

        PlanningRig _rig;
        NodeBurnCalculator _burns;
        NodeBurnTiming _timing;
        NextEventQuery _query;
        VehicleState _vehicle;
        double _toPeriapsis;

        [SetUp]
        public void SetUp()
        {
            _rig = new PlanningRig(PlanarTestBodies.CreateCatalog());
            var s3 = new StageSummary(4, "s3", false, 1.0, 4_061.0, 0.0, Ve, StageEngineCondition.Ready, 2, 930_000.0, 930_000.0 / Ve, 258_500.0, 0.0, 0.0);
            _burns = new NodeBurnCalculator(new FixedStageStack(s3), _rig.Planning);
            _timing = new NodeBurnTiming(_rig.UniverseReader, _rig.Reader, _burns, _rig.Planning, double.PositiveInfinity);
            _query = new NextEventQuery(_rig.UniverseReader, _rig.Reader, _rig.Predictor, _timing, NullNodeEngageTiming.Instance, _rig.Planning, _rig.Settings);

            // At apogee of a 200 × 1,000 km orbit: periapsis is half a period away.
            double rp = TestTrajectories.ParkingRadius, ra = TestBodies.EarthRadius + 1_000_000.0;
            double va = System.Math.Sqrt(Mu * (2 / ra - 2 / (rp + ra)));
            _vehicle = _rig.Place(PlanarTestBodies.Earth, new StateVector(new Vector3d(ra, 0, 0), new Vector3d(0, va, 0)), T0);
            double a = 0.5 * (rp + ra);
            _toPeriapsis = System.Math.PI * System.Math.Sqrt(a * a * a / Mu);
        }

        [Test]
        public void With_no_plan_the_next_event_is_periapsis_with_the_safe_lead()
        {
            Assert.That(_query.TryGetNext(_vehicle.Id, out NextEvent next), Is.True);
            Assert.That(next.Kind, Is.EqualTo(NextEventKind.Periapsis));
            Assert.That(next.EventTime, Is.EqualTo(T0 + _toPeriapsis).Within(1e-6));
            Assert.That(next.ArrivalTime, Is.EqualTo(next.EventTime - _rig.Planning.WarpArrivalLead).Within(1e-9));
        }

        [Test]
        public void A_node_comes_first_at_its_half_delta_v_ignition()
        {
            int id = _rig.Editor.Add(_vehicle.Id, T0 + 1_000.0).NodeId;
            _rig.Editor.SetComponents(_vehicle.Id, id, 3_131.4, 0, 0);

            Assert.That(_query.TryGetNext(_vehicle.Id, out NextEvent next), Is.True);
            Assert.That(next.Kind, Is.EqualTo(NextEventKind.NodeIgnition));
            Assert.That(next.NodeId, Is.EqualTo(id));
            Assert.That(next.EventTime, Is.EqualTo(T0 + 1_000.0 - 352.1).Within(0.1), "t_n − t½ (brief §B)");
            Assert.That(next.ArrivalTime, Is.EqualTo(next.EventTime - 60.0).Within(1e-9));

            var schedule = new PlanWarpSchedule(_rig.UniverseReader, _rig.Reader, _timing);
            Assert.That(schedule.TryGetNextEvent(T0, out double stop), Is.True);
            Assert.That(stop, Is.EqualTo(next.ArrivalTime).Within(1e-9), "rails jumps stop where warp-to-next arrives");
            Assert.That(schedule.TryGetNextEvent(stop, out double ignition), Is.True, "then the ignition itself (S4 T4: no jump over the burn)");
            Assert.That(ignition, Is.EqualTo(next.EventTime).Within(1e-9));
            Assert.That(schedule.TryGetNextEvent(ignition, out _), Is.False, "nothing after it");
        }

        [Test]
        public void Inside_the_lead_the_arrival_is_now_and_past_nodes_are_skipped()
        {
            int id = _rig.Editor.Add(_vehicle.Id, T0 + 380.0).NodeId;
            _rig.Editor.SetComponents(_vehicle.Id, id, 3_131.4, 0, 0);
            Assert.That(_query.TryGetNext(_vehicle.Id, out NextEvent next), Is.True);
            Assert.That(next.Kind, Is.EqualTo(NextEventKind.NodeIgnition));
            Assert.That(next.ArrivalTime, Is.EqualTo(T0), "within the lead: arrive now, never before");

            _rig.Universe.Restore(T0 + 400.0, 0, 0.02);
            Assert.That(_query.TryGetNext(_vehicle.Id, out next), Is.True);
            Assert.That(next.Kind, Is.Not.EqualTo(NextEventKind.NodeIgnition), "a missed node is not an event");
        }
    }
}
