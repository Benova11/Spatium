using Spatium.Core.Math;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// The attitude controller. Every commanded attitude is first shaped (<see cref="IAttitudeSlewLimiter"/>: the nose direction
    /// turns at no more than ω_s with α_s corners, <see cref="SlewProfile"/>), then tracked by a critically damped loop on the
    /// rotation-vector error e (vehicle frame) with the shaped command's closing motion (rate ω_c, acceleration α_ff) fed forward:
    /// <code>
    /// v = ê · min(ω_n|e|/2, √(α_c|e|), ω_s)              the rate wanted toward the command
    /// α = α_ff + 2ω_n (v − (ω − ω_c)),  |α| ≤ α_c          the demand, capped
    /// τ = I α + ω × I ω − d̂                               d̂ the disturbance estimate
    /// </code>
    /// For small errors v = ω_n e/2 and the loop is the critically damped α = α_ff + ω_n² e − 2ω_n(ω − ω_c); a large error is
    /// closed on a braking curve at α_c without overshoot. The cap α_c bounds what the loop asks for to follow its command (the
    /// gimbals never slam); the torque the vehicle meets besides its control — air, thrust off the centre of mass — is estimated
    /// step to step (<see cref="DisturbanceEstimate"/>) and countered in full, so the cap never lets the air turn a launcher.
    /// <para><b>About one axis</b> (<see cref="AttitudeCommand.IsAxisOnly"/>, the lifting entry): the error is the target's rotation
    /// about that axis only, nothing is shaped or fed forward (the shaped command follows the nose), the rate is damped on every axis,
    /// and the disturbance is countered about that axis only — the air's moment about the others is the vehicle's own trim.</para>
    /// The total is scaled down uniformly to the available torque (direction kept); an axis with no authority gets none. On rails
    /// (<see cref="Situation.Coasting"/>, torque-free) it commands nothing and keeps no memory. Writes the shaped command and the
    /// estimate to <c>VehicleCommands</c>.
    /// </summary>
    public sealed class AttitudeController : IAttitudeController
    {
        readonly AttitudeControllerSettings _settings;
        readonly IAttitudeSlewLimiter _limiter;

        public AttitudeController(AttitudeControllerSettings settings, IAttitudeSlewLimiter limiter)
        {
            _settings = settings;
            _limiter = limiter;
        }

        public Vector3d TorqueFor(VehicleState vehicle, in AttitudeCommand command, in Matrix3d inertia, Vector3d availableTorque, in AttitudeLimits limits, in StepContext context)
        {
            SlewProfile profile = SlewProfile.For(_settings, availableTorque, in inertia, in limits);
            if (!profile.HasAuthority || vehicle.Situation == Situation.Coasting)
            {
                return Vector3d.Zero;
            }

            VehicleCommands commands = vehicle.Commands;
            QuaternionD attitude = vehicle.Attitude;
            bool axisOnly = command.IsAxisOnly;
            QuaternionD target = command.Target;
            Vector3d w = vehicle.AngularVelocity;
            double dt = context.DeltaTime;
            // An axis-only command shapes nothing: the shaped command follows the nose, so a return to a full hold starts from it.
            Vector3d targetNose = axisOnly ? attitude.Rotate(Vector3d.UnitZ) : target.Rotate(Vector3d.UnitZ);
            SlewCommand slew = _limiter.Step(commands.Slew, attitude.Rotate(Vector3d.UnitZ), attitude.Rotate(w), targetNose, in profile, in context);
            commands.Slew = slew;

            // The target turned so its nose lies on the shaped direction (its roll, where it holds one, kept).
            QuaternionD commanded = (QuaternionD.FromTo(targetNose, slew.Direction) * target).Normalized;
            QuaternionD toBody = attitude.Inverse;
            Vector3d error = (toBody * (axisOnly ? target : commanded)).ToRotationVector();
            Vector3d axis = axisOnly ? toBody.Rotate(command.Axis) : Vector3d.Zero;
            if (axisOnly)
            {
                error = axis * Vector3d.Dot(error, axis);
            }

            // The command's closing rate at the step's start (the vehicle's ω is too); the feed-forward changes it over the step. A
            // target that turns by itself (prograde through a gravity turn) is carried, not fed forward: the loop follows it as a
            // plain loop does — the lag 2ω/ω_n the ascent programs are tuned with.
            Vector3d commandRate = axisOnly ? Vector3d.Zero : toBody.Rotate(slew.Rate - slew.Acceleration * dt);
            Vector3d feedForward = axisOnly ? Vector3d.Zero : toBody.Rotate(slew.Acceleration);

            double omegaN = profile.NaturalFrequency;
            double size = error.Magnitude;
            Vector3d toward = Vector3d.Zero;
            if (size > 0)
            {
                double speed = System.Math.Min(0.5 * omegaN * size, System.Math.Sqrt(profile.ControlAcceleration * size));
                if (profile.SlewRate > 0)
                {
                    speed = System.Math.Min(speed, profile.SlewRate);
                }

                toward = error * (speed / size);
            }

            Vector3d wanted = feedForward + (toward - (w - commandRate)) * (2 * omegaN);
            double demand = wanted.Magnitude;
            if (demand > profile.ControlAcceleration)
            {
                wanted *= profile.ControlAcceleration / demand;
            }

            Vector3d gyroscopic = Vector3d.Cross(w, inertia * w);
            Vector3d disturbance = Disturbance(commands.Disturbance, w, gyroscopic, in inertia, in context);
            Vector3d countered = axisOnly ? axis * Vector3d.Dot(disturbance, axis) : disturbance;
            Vector3d torque = inertia * wanted + gyroscopic - countered;
            double scale = 1;
            scale = Limit(scale, torque.X, availableTorque.X);
            scale = Limit(scale, torque.Y, availableTorque.Y);
            scale = Limit(scale, torque.Z, availableTorque.Z);
            var control = new Vector3d(
                availableTorque.X > 0 ? torque.X * scale : 0,
                availableTorque.Y > 0 ? torque.Y * scale : 0,
                availableTorque.Z > 0 ? torque.Z * scale : 0);
            commands.Disturbance = new DisturbanceEstimate(disturbance, w, control, context.StepIndex);
            return control;
        }

        /// <summary>
        /// The disturbance torque, filtered: what turned the vehicle over the last step beyond the control it was given,
        /// I·Δω/dt + ω × Iω − τ_control; zero when the last step had no estimate.
        /// </summary>
        Vector3d Disturbance(in DisturbanceEstimate previous, Vector3d w, Vector3d gyroscopic, in Matrix3d inertia, in StepContext context)
        {
            double dt = context.DeltaTime;
            if (!previous.IsContinuedAt(context.StepIndex) || !(dt > 0))
            {
                return Vector3d.Zero;
            }

            Vector3d measured = inertia * ((w - previous.AngularVelocity) / dt) + gyroscopic - previous.Control;
            double gain = System.Math.Min(1.0, dt / _settings.DisturbanceTimeConstant);
            return previous.Torque + (measured - previous.Torque) * gain;
        }

        static double Limit(double scale, double demand, double available)
        {
            double magnitude = System.Math.Abs(demand);
            return available > 0 && magnitude > available ? System.Math.Min(scale, available / magnitude) : scale;
        }
    }
}
