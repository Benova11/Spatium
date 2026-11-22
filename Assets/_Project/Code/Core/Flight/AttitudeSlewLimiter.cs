using Spatium.Core.Math;
using Spatium.Core.Simulation;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// The reference <see cref="IAttitudeSlewLimiter"/>: a rate limiter on the commanded direction with a second-order shaper on
    /// what it holds back.
    /// <list type="number">
    /// <item><b>Carry.</b> The command turns with its target by the target's own turn over the last step, up to ω_s·dt: a
    /// target turning slower than ω_s (prograde through a gravity turn, a guidance law's steering) is followed exactly, as if
    /// there were no limiter.</item>
    /// <item><b>Shape.</b> What is left between command and target — a jump (a program's hand-over, a new mode) or the attitude
    /// to turn through at an engage — closes at a relative rate r sized to stop on the target in whole steps at b·α_s
    /// (≈ √(2·b·α_s·θ), at most θ/dt and ω_s; θ the angle left, b = <see cref="BrakingMargin"/>), r moving toward it by at most
    /// α_s·dt per step. A step command so becomes a ramp at ω_s with α_s corners and stops on the target.</item>
    /// </list>
    /// The command's <see cref="SlewCommand.Rate"/> and <see cref="SlewCommand.Acceleration"/> are this closing motion only (the
    /// controller feeds them forward; the carried motion it follows as a plain loop does). Rotation about the nose is dropped (it
    /// moves no direction). Stateless: the state is the <see cref="SlewCommand"/>.
    /// </summary>
    public sealed class AttitudeSlewLimiter : IAttitudeSlewLimiter
    {
        /// <summary>
        /// The braking curve assumes this share of α_s, so the discrete steps always brake in time (a full-α_s curve overshoots by
        /// ≈ α_s·dt² and dithers about the target). A property of the shaper, not a tunable.
        /// </summary>
        const double BrakingMargin = 0.9;

        public SlewCommand Step(in SlewCommand previous, Vector3d nose, Vector3d angularVelocity, Vector3d target, in SlewProfile profile, in StepContext context)
        {
            double dt = context.DeltaTime;
            Vector3d goal = target.Normalized;
            Vector3d direction;
            Vector3d rate;
            if (previous.IsContinuedAt(context.StepIndex))
            {
                // Where the last step's closing motion took the command (its mean rate: the rate changed at a constant
                // acceleration), then carried with the target's own turn, at most ω_s·dt.
                direction = QuaternionD.FromRotationVector((previous.Rate - previous.Acceleration * (0.5 * dt)) * dt).Rotate(previous.Direction);
                Vector3d turn = Turn(previous.Target, goal, Vector3d.Zero);
                double turned = turn.Magnitude;
                double allowed = profile.SlewRate * dt;
                if (turned > allowed)
                {
                    turn *= allowed / turned;
                }

                direction = QuaternionD.FromRotationVector(turn).Rotate(direction).Normalized;
                rate = previous.Rate;
            }
            else
            {
                direction = nose.Normalized;
                rate = angularVelocity - direction * Vector3d.Dot(angularVelocity, direction);
            }

            Vector3d toGo = Turn(direction, goal, rate);
            double angle = toGo.Magnitude;
            Vector3d wanted = Vector3d.Zero;
            if (angle > 0 && dt > 0)
            {
                wanted = toGo * (System.Math.Min(profile.SlewRate, System.Math.Min(Braking(BrakingMargin * profile.SlewAcceleration, angle, dt), angle / dt)) / angle);
            }

            Vector3d change = wanted - rate;
            double step = profile.SlewAcceleration * dt;
            double magnitude = change.Magnitude;
            if (magnitude > step)
            {
                change *= step / magnitude;
            }

            Vector3d next = rate + change;
            next -= direction * Vector3d.Dot(next, direction);
            return new SlewCommand(direction, next, dt > 0 ? (next - rate) / dt : Vector3d.Zero, goal, context.StepIndex);
        }

        /// <summary>
        /// The largest rate that still stops within <paramref name="angle"/> braking at <paramref name="acceleration"/> in whole
        /// steps of <paramref name="dt"/>: n·a·dt with a·dt²·n(n+1)/2 = angle (→ √(2·a·angle) for many steps).
        /// </summary>
        static double Braking(double acceleration, double angle, double dt)
        {
            double step = acceleration * dt;
            return step > 0 ? 0.5 * step * (System.Math.Sqrt(1 + 8 * angle / (step * dt)) - 1) : 0;
        }

        /// <summary>The rotation vector turning <paramref name="from"/> onto <paramref name="to"/> (both unit), about the axis across them.</summary>
        static Vector3d Turn(Vector3d from, Vector3d to, Vector3d rate)
        {
            Vector3d axis = Vector3d.Cross(from, to);
            double sine = axis.Magnitude;
            double angle = System.Math.Atan2(sine, Vector3d.Dot(from, to));
            if (!(angle > 0))
            {
                return Vector3d.Zero;
            }

            // Antiparallel: any axis across will do; the one the command already turns about, else one fixed by the frame.
            return (sine > 1e-12 ? axis / sine : Across(from, rate)) * angle;
        }

        static Vector3d Across(Vector3d direction, Vector3d rate)
        {
            if (rate.SqrMagnitude > 0)
            {
                return rate.Normalized;
            }

            Vector3d other = System.Math.Abs(direction.X) < 0.9 ? Vector3d.UnitX : Vector3d.UnitY;
            return Vector3d.Cross(direction, other).Normalized;
        }
    }
}
