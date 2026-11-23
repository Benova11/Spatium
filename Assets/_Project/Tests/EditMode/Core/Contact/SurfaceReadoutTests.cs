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
        static VehicleState Descending(TestSimulation sim, double height, double sink) =>
            Flying(sim, QuaternionD.Identity, height, Up(sim) * -sink);

        /// <summary>The powered lander at <paramref name="attitudeInLocal"/>, pads <paramref name="height"/> over the flat Moon, moving at <paramref name="velocity"/> over the ground, one step on.</summary>
        static VehicleState Flying(TestSimulation sim, QuaternionD attitudeInLocal, double height, Vector3d velocity)
        {
            VehicleState lander = TestLander.Place(sim, TestLander.Powered(0), Moon, Site, attitudeInLocal, height, velocity);
            sim.Input(lander, 0, AttitudeMode.Free, Vector3d.Zero, 1);
            sim.Steps(1);
            return lander;
        }

        /// <summary>The site's local vertical (BCI unit).</summary>
        static Vector3d Up(TestSimulation sim) => sim.Frames.SurfacePosition(Moon, Site, 0).Normalized;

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
            // The rocket-equation stop (StopBurn): within ~1 m (the constant-mass formula stopped 10.65 m high).
            Assert.That(end.RadarAltitude, Is.InRange(-0.05, 1.0));
        }
    
        [Test]
        public void Impact_speed_of_a_vertical_fall_is_the_energy_equation_s()
        {
            // Pads h = 200 m over the flat Moon, falling at v0 = 5 m/s, engine idle: v_impact = √(v0² + 2gh), g = μ/r² at the vehicle.
            const double h = 200.0, v0 = 5.0;
            TestSimulation sim = TestSimulation.OverTerrain(TestSimulation.FlatGround(), TestLander.Catalog(0));
            VehicleState lander = Descending(sim, h, v0);
            double g = sim.Catalog.Get(Moon).GravitationalParameter / lander.Position.SqrMagnitude;
            double expected = System.Math.Sqrt(v0 * v0 + 2.0 * g * h);
            Assert.That(sim.Readouts.TryGet(lander.Id, 0, out SurfaceReadout readout), Is.True);
            TestContext.WriteLine($"impact speed {readout.ImpactSpeed:F5} m/s, √(v0² + 2gh) {expected:F5} m/s");
            // One step into the fall v² + 2gh is unchanged (energy under the read-out's uniform g); the tolerance covers the step's
            // integration and g's change over the 0.1 m fallen (~1e-7 relative) — the uniform-g propagation itself is the formula.
            Assert.That(readout.ImpactSpeed, Is.EqualTo(expected).Within(1e-3));
        }

        [Test]
        public void Tilt_is_the_angle_from_the_local_vertical()
        {
            const double angle = 10.0 * System.Math.PI / 180.0;
            TestSimulation sim = TestSimulation.OverTerrain(TestSimulation.FlatGround(), TestLander.Catalog(0));
            VehicleState lander = Flying(sim, QuaternionD.AxisAngle(Vector3d.UnitX, angle), 5.0, Vector3d.Zero);
            Assert.That(sim.Readouts.TryGet(lander.Id, 0, out SurfaceReadout readout), Is.True);
            // The origin sits 8 m along the tilted axis from the site, turning the vertical by ≤ 8·sin 10°/R_Moon ≈ 8e-7 rad.
            Assert.That(readout.Tilt, Is.EqualTo(angle).Within(2e-6));
        }

        [Test]
        public void Surface_heading_is_the_horizontal_direction_above_the_floor_and_none_below()
        {
            TestSimulation slow = TestSimulation.OverTerrain(TestSimulation.FlatGround(), TestLander.Catalog(0));
            Vector3d up = Up(slow);
            Vector3d across = Vector3d.Cross(up, Vector3d.UnitZ).Normalized;
            VehicleState creeping = Flying(slow, QuaternionD.Identity, 100.0, across * (0.5 * SurfaceReadout.HeadingSpeedFloor));
            Assert.That(slow.Readouts.TryGet(creeping.Id, 0, out SurfaceReadout below), Is.True);
            Assert.That(below.SurfaceHeading.Magnitude, Is.Zero, "below the floor: no direction");

            TestSimulation fast = TestSimulation.OverTerrain(TestSimulation.FlatGround(), TestLander.Catalog(0));
            VehicleState moving = Flying(fast, QuaternionD.Identity, 100.0, across * (3.0 * SurfaceReadout.HeadingSpeedFloor) - up * 2.0);
            Assert.That(fast.Readouts.TryGet(moving.Id, 0, out SurfaceReadout above), Is.True);
            Assert.That(Vector3d.Angle(above.SurfaceHeading, across), Is.LessThan(1e-6), "the horizontal velocity's direction (the sink left out)");
            Assert.That(above.SurfaceHeading.Magnitude, Is.EqualTo(1.0).Within(1e-12));
        }

        [TestCase(60.0, 12.0, 3000.0, 0.01)]
        public void STOP_while_braking_matches_a_simulated_full_thrust_stop_down_the_velocity_line(double across, double sink, double clearance, double tolerance)
        {
            // UX return-and-entry §16 (review N12): braking across and sinking, the engine already at full thrust and the nose held
            // surface-retrograde. The read-out is taken, then the same
            // burn is flown to the stop.
            TestSimulation sim = TestSimulation.OverTerrain(TestSimulation.FlatGround(), TestLander.Catalog(0));
            Vector3d up = Up(sim);
            Vector3d acrossDirection = Vector3d.Cross(up, Vector3d.UnitZ).Normalized;
            Vector3d velocity = acrossDirection * across - up * sink;
            QuaternionD local = sim.Frames.LocalFrameToInertial(Moon, Site, 0);
            QuaternionD nose = QuaternionD.FromTo(Vector3d.UnitZ, local.Inverse.Rotate(-velocity.Normalized));
            VehicleState lander = TestLander.Place(sim, TestLander.Powered(0), Moon, Site, nose, clearance, velocity);
            for (int i = 0; i < 150; i++)
            {
                Burn(sim, lander, i == 0 ? 1 : lander.Commands.LastStageRequestCount);
            }

            Assert.That(sim.Readouts.TryGet(lander.Id, 0, out SurfaceReadout start), Is.True);
            Assert.That(start.HorizontalSpeed, Is.GreaterThan(System.Math.Abs(start.VerticalSpeed)), "braking: mostly horizontal");
            Assert.That(double.IsNaN(start.StopHeight) || double.IsInfinity(start.StopHeight), Is.False, "STOP is defined while braking");
            double height = start.RadarAltitude, last = double.PositiveInfinity, lowest = height;
            int steps = 0;
            // Flown until the surface speed is least (it passes through ~0 and the thrust then pushes it up again).
            while (steps++ < 200000 && sim.Readouts.TryGet(lander.Id, 0, out SurfaceReadout now))
            {
                double speed = System.Math.Sqrt(now.HorizontalSpeed * now.HorizontalSpeed + now.VerticalSpeed * now.VerticalSpeed);
                if (speed > last)
                {
                    break;
                }

                last = speed;
                lowest = now.RadarAltitude;
                Burn(sim, lander, lander.Commands.LastStageRequestCount);
            }

            double lost = height - lowest;
            TestContext.WriteLine($"STOP {start.StopHeight:F1} m, {start.StopDownrange:F0} m downrange; flown {lost:F1} m in {steps * sim.Settings.FixedStep:F1} s");
            Assert.That(start.StopHeight, Is.EqualTo(lost).Within(System.Math.Max(1.0, tolerance * System.Math.Abs(lost))), "the read-out's height lost is the flown one");
            Assert.That(double.IsNaN(start.StopLatitude), Is.False, "a stop point on the terrain");
        }

        /// <summary>
        /// One step at full throttle with the nose on the stop's steering (<see cref="StopTrajectory.Steer"/>: the net deceleration against
        /// the surface velocity, the thrust carrying the weight; plain retrograde where it cannot) — the read-out's ideal pointing, set on the
        /// state (the test lander's wheels lag a turning target by up to ~40°, which is the pilot's problem, not STOP's).
        /// </summary>
        static void Burn(TestSimulation sim, VehicleState lander, int stage)
        {
            Vector3d ground = sim.Frames.RotationVelocityAt(Moon, lander.Position);
            Vector3d velocity = lander.Velocity - ground;
            Vector3d up = lander.Position.Normalized;
            double vertical = Vector3d.Dot(velocity, up);
            Vector3d level = velocity - up * vertical;
            Vector3d target = -velocity;
            if (sim.Telemetry.TryGet(lander.Id, out VehicleTelemetrySnapshot telemetry) && telemetry.Mass > 0)
            {
                double g = telemetry.LocalGravity - level.SqrMagnitude / lander.Position.Magnitude;
                if (StopTrajectory.Steer(vertical, level.Magnitude, telemetry.MaxThrust / telemetry.Mass, g, out double deceleration))
                {
                    // Thrust = net − gravity: a·(−v̂) + g_eff·up.
                    target = -velocity.Normalized * deceleration + up * g;
                }
            }

            if (target.SqrMagnitude > 0)
            {
                Vector3d nose = lander.Attitude.Rotate(Vector3d.UnitZ);
                lander.Attitude = (QuaternionD.FromTo(nose, target.Normalized) * lander.Attitude).Normalized;
                lander.AngularVelocity = Vector3d.Zero;
            }

            sim.Input(lander, 1.0, AttitudeMode.Free, Vector3d.Zero, stage);
            sim.Steps(1);
        }
    }
}
