using NUnit.Framework;
using Spatium.Core.Bodies;
using Spatium.Core.Contact;
using Spatium.Core.Flight;
using Spatium.Core.Math;
using Spatium.Core.Vehicles;
using Spatium.Tests.EditMode.Core.Support;

namespace Spatium.Tests.EditMode.Core.Contact
{
    /// <summary>The landing read-outs (brief §D) checked against the simulation flying them: ballistic impact and the full-thrust stop.</summary>
    public sealed class SurfaceReadoutTests
    {
        static readonly BodyId Moon = TestBodies.Moon;
        static readonly GeodeticCoordinate Site = new GeodeticCoordinate(0.0, 0.4, 0.0);

        /// <summary>The powered lander, pads <paramref name="height"/> over the flat Moon, sinking at <paramref name="sink"/>, engine lit at zero throttle.</summary>
        static VehicleState Descending(TestSimulation sim, double height, double sink)
        {
            Vector3d up = sim.Frames.SurfacePosition(Moon, Site, 0).Normalized;
            VehicleState lander = TestLander.Place(sim, TestLander.Powered(0), Moon, Site, QuaternionD.Identity, height, up * -sink);
            sim.Input(lander, 0, AttitudeMode.Free, Vector3d.Zero, 1);
            sim.Steps(1);
            return lander;
        }

        [Test]
        public void Radar_altitude_and_time_to_impact_match_the_engine_off_fall()
        {
            TestSimulation sim = TestSimulation.OverTerrain(TestSimulation.FlatGround(), TestLander.Catalog(0));
            VehicleState lander = Descending(sim, 200.0, 5.0);
            Assert.That(sim.Readouts.TryGet(lander.Id, 0, out SurfaceReadout start), Is.True);
            Assert.That(start.RadarAltitude, Is.EqualTo(200.0 - 5.0 * 0.02).Within(0.01), "the pads, one step into the fall");
            Assert.That(start.VerticalSpeed, Is.EqualTo(-5.0).Within(0.05));
            Assert.That(start.HorizontalSpeed, Is.LessThan(1e-6));

            int steps = sim.StepUntil(() => lander.GroundContact.Count > 0, 5000);
            TestContext.WriteLine($"time to impact {start.TimeToImpact:F3} s, first contact after {steps * 0.02:F2} s");
            Assert.That(steps * 0.02, Is.EqualTo(start.TimeToImpact).Within(0.03));
        }

        [Test]
        public void Lighting_the_engine_at_the_latest_ignition_time_stops_the_descent_just_above_the_ground()
        {
            TestSimulation sim = TestSimulation.OverTerrain(TestSimulation.FlatGround(), TestLander.Catalog(0));
            VehicleState lander = Descending(sim, 800.0, 30.0);
            Assert.That(sim.Readouts.TryGet(lander.Id, 0, out SurfaceReadout start), Is.True);
            TestContext.WriteLine($"stop height {start.StopHeight:F1} m of {start.RadarAltitude:F1} m, ignite in {start.IgnitionLatest:F2} s, " +
                $"hover throttle {start.HoverThrottle:F3}, hover time {start.HoverTime:F0} s, tip angle {start.TipAngle * 180 / System.Math.PI:F1}°");
            Assert.That(start.StopHeight, Is.LessThan(start.RadarAltitude), "not yet too late");
            Assert.That(start.HoverThrottle, Is.InRange(0.3, 0.8));

            int coast = (int)System.Math.Floor(start.IgnitionLatest / 0.02);
            sim.Steps(coast);
            sim.Input(lander, 1.0, AttitudeMode.Free, Vector3d.Zero, 1);
            sim.StepUntil(() => sim.Readouts.TryGet(lander.Id, 0, out SurfaceReadout now) && now.VerticalSpeed >= 0, 5000);
            sim.Readouts.TryGet(lander.Id, 0, out SurfaceReadout end);
            TestContext.WriteLine($"stopped {end.RadarAltitude:F2} m above the ground");
            // The formula holds the mass fixed; burning lightens the lander, so it stops a little high — never below.
            Assert.That(end.RadarAltitude, Is.InRange(0.0, 0.05 * start.RadarAltitude));
        }
    }
}
