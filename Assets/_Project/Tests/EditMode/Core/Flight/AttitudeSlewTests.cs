using NUnit.Framework;
using Spatium.Core.Flight;
using Spatium.Core.Math;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;
using Spatium.Tests.EditMode.Core.Support;

namespace Spatium.Tests.EditMode.Core.Flight
{
    /// <summary>
    /// The attitude-command limits (flight-dynamics brief M5 finding 1) against their analytic shapes: the shaped command's
    /// trapezoid, the controller's acceleration cap, and thruster torque from geometry.
    /// </summary>
    public sealed class AttitudeSlewTests
    {
        const double Degree = MathD.DegreesToRadians, Dt = 0.02;

        /// <summary>
        /// A 90° step command becomes a trapezoid: the rate never above ω_s, its change never above α_s·dt, the command on the target
        /// in θ/ω_s + ω_s/α_s (braking at 0.9 α_s adds under a quarter of ω_s/α_s), and it stops there — no overshoot beyond 2·α_s·dt².
        /// </summary>
        [Test]
        public void A_step_command_becomes_a_ramp_at_the_limits_and_stops_on_the_target()
        {
            // α_c 0.01 rad/s² (the limit) → α_s = 0.8 × 0.01; ω_s 1°/s.
            var limits = new AttitudeLimits(1 * Degree, 0.01);
            var inertia = new Matrix3d(1, 0, 0, 0, 1, 0, 0, 0, 1);
            SlewProfile profile = SlewProfile.For(AttitudeControllerSettings.Default, new Vector3d(1, 1, 1), in inertia, in limits);
            Assert.That(profile.SlewRate, Is.EqualTo(1 * Degree).Within(1e-12));
            Assert.That(profile.SlewAcceleration, Is.EqualTo(0.008).Within(1e-12));

            var limiter = new AttitudeSlewLimiter();
            Vector3d target = Vector3d.UnitX;
            var command = default(SlewCommand);
            double maxRate = 0, maxChange = 0, closest = double.PositiveInfinity, overshoot = 0, arrived = double.NaN;
            Vector3d previousRate = Vector3d.Zero;
            for (long k = 0; k < 20000; k++)
            {
                command = limiter.Step(in command, Vector3d.UnitZ, Vector3d.Zero, target, in profile, new StepContext(k * Dt, Dt, k));
                maxRate = System.Math.Max(maxRate, command.Rate.Magnitude);
                maxChange = System.Math.Max(maxChange, (command.Rate - previousRate).Magnitude);
                previousRate = command.Rate;
                double error = Vector3d.Angle(command.Direction, target);
                closest = System.Math.Min(closest, error);
                overshoot = System.Math.Max(overshoot, error - closest);
                if (double.IsNaN(arrived) && error < 1e-9)
                {
                    arrived = k * Dt;
                }
            }

            double expected = 90 * Degree / profile.SlewRate + profile.SlewRate / profile.SlewAcceleration;
            TestContext.WriteLine($"arrived {arrived:F2} s (trapezoid {expected:F2} s), peak rate {maxRate / Degree:F4}°/s, overshoot {overshoot / Degree:E2}°");
            Assert.That(maxRate, Is.LessThanOrEqualTo(profile.SlewRate * (1 + 1e-12)), "rate at most ω_s");
            Assert.That(maxChange, Is.LessThanOrEqualTo(profile.SlewAcceleration * Dt * (1 + 1e-9)), "acceleration at most α_s");
            Assert.That(arrived, Is.InRange(expected, expected + 0.25 * profile.SlewRate / profile.SlewAcceleration), "the trapezoid's time, braking at 0.9 α_s");
            Assert.That(profile.TimeFor(90 * Degree), Is.EqualTo(expected).Within(1e-9), "the forecast is the trapezoid");
            Assert.That(overshoot, Is.LessThanOrEqualTo(2 * profile.SlewAcceleration * Dt * Dt), "no overshoot beyond 2·α_s·dt²");
        }

        /// <summary>
        /// The controller never asks for more angular acceleration than the cap: a pod with 20× the cap's authority turned 30° under
        /// a 0.5°/s² limit sees |I⁻¹τ| ≤ the cap on every step, and arrives without overshooting past 0.1°.
        /// </summary>
        [Test]
        public void The_controller_s_demand_stays_under_the_acceleration_cap_and_settles()
        {
            TestSimulation sim = TestSimulation.FreeSpace();
            VehicleState pod = sim.SpawnFlying(TestParts.PodOnly());
            MassProperties mass = sim.Mass.Get(pod);
            Vector3d available = sim.Actuators.AvailableTorque(pod, in mass);
            var limits = new AttitudeLimits(1 * Degree, 0.5 * Degree);
            Assert.That(available.X / mass.Inertia.M00, Is.GreaterThan(20 * limits.MaxAngularAcceleration), "authority far above the cap");

            var controller = new AttitudeController(AttitudeControllerSettings.Default, new AttitudeSlewLimiter());
            Vector3d goal = QuaternionD.AxisAngle(Vector3d.UnitY, 30 * Degree).Rotate(Vector3d.UnitZ);
            AttitudeCommand target = AttitudeCommand.Hold(QuaternionD.FromTo(Vector3d.UnitZ, goal));
            double peak = 0, closest = double.PositiveInfinity, overshoot = 0;
            for (long k = 0; k < 6000; k++)
            {
                Vector3d torque = controller.TorqueFor(pod, in target, mass.Inertia, available, in limits, new StepContext(k * Dt, Dt, k));
                Vector3d alpha = mass.Inertia.Inverse * (torque - Vector3d.Cross(pod.AngularVelocity, mass.Inertia * pod.AngularVelocity));
                peak = System.Math.Max(peak, alpha.Magnitude);
                Vector3d mean = pod.AngularVelocity + alpha * (0.5 * Dt);
                pod.AngularVelocity += alpha * Dt;
                pod.Attitude = (pod.Attitude * QuaternionD.FromRotationVector(mean * Dt)).Normalized;
                double error = Vector3d.Angle(pod.Attitude.Rotate(Vector3d.UnitZ), goal);
                closest = System.Math.Min(closest, error);
                overshoot = System.Math.Max(overshoot, error - closest);
            }

            double final = Vector3d.Angle(pod.Attitude.Rotate(Vector3d.UnitZ), goal);
            TestContext.WriteLine($"peak demand {peak / Degree:F4}°/s², overshoot {overshoot / Degree:F4}°, final {final / Degree:E2}°");
            Assert.That(peak, Is.LessThanOrEqualTo(limits.MaxAngularAcceleration * (1 + 1e-6)), "demand under the cap");
            Assert.That(overshoot, Is.LessThan(0.1 * Degree), "critically damped within the caps");
            Assert.That(final, Is.LessThan(0.01 * Degree), "settled");
        }

        /// <summary>
        /// Four blocks of F at radius R, a distance L from the centre of mass along the axis: pitch and yaw 2F(R + L), roll 4FR
        /// (the module's sum of couples); one block off the axis at (x, 0, z): (|z|F, xF, xF).
        /// </summary>
        [Test]
        public void Thruster_torque_follows_from_the_geometry()
        {
            const double f = 2000, r = 4.5, height = -2.25, partZ = -30;
            var ring = new AttitudeThrusterModuleDefinition(4, f, r, height);
            Vector3d ringTorque = ring.TorqueAbout(new Vector3d(0, 0, partZ), QuaternionD.Identity, Vector3d.Zero);
            double l = System.Math.Abs(partZ + height);
            Assert.That(ringTorque.X, Is.EqualTo(2 * f * (r + l)).Within(1e-6));
            Assert.That(ringTorque.Y, Is.EqualTo(2 * f * (r + l)).Within(1e-6));
            Assert.That(ringTorque.Z, Is.EqualTo(4 * f * r).Within(1e-6));

            const double x = 2.2, z = 3.0;
            var block = new AttitudeThrusterModuleDefinition(1, 220, 0, 0);
            Vector3d blockTorque = block.TorqueAbout(new Vector3d(x, 0, z), QuaternionD.Identity, Vector3d.Zero);
            Assert.That(blockTorque.X, Is.EqualTo(z * 220).Within(1e-9));
            Assert.That(blockTorque.Y, Is.EqualTo(x * 220).Within(1e-9));
            Assert.That(blockTorque.Z, Is.EqualTo(x * 220).Within(1e-9));
        }
    }
}
