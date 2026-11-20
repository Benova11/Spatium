using Spatium.Core.Math;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// A critically damped PD controller on the rotation-vector attitude error, in the vehicle frame:
    /// τ = I (ω_n² e − 2 ω_n ω) + ω × I ω. The natural frequency follows the vehicle: ω_n = √(α / θ_sat) with α the
    /// weakest controllable axis's angular acceleration (available torque / moment of inertia), capped by
    /// <see cref="AttitudeControllerSettings.MaxNaturalFrequency"/>. The demand is scaled down uniformly to the available
    /// torque (direction kept); an axis with no authority gets none.
    /// </summary>
    public sealed class AttitudeController : IAttitudeController
    {
        readonly AttitudeControllerSettings _settings;

        public AttitudeController(AttitudeControllerSettings settings)
        {
            _settings = settings;
        }

        public Vector3d TorqueFor(QuaternionD attitude, Vector3d angularVelocity, QuaternionD target, in Matrix3d inertia, Vector3d availableTorque)
        {
            double alpha = double.PositiveInfinity;
            alpha = WeakestAcceleration(alpha, availableTorque.X, inertia.M00);
            alpha = WeakestAcceleration(alpha, availableTorque.Y, inertia.M11);
            alpha = WeakestAcceleration(alpha, availableTorque.Z, inertia.M22);
            if (double.IsPositiveInfinity(alpha))
            {
                return Vector3d.Zero;
            }

            double omegaN = System.Math.Min(System.Math.Sqrt(alpha / _settings.SaturationAngle), _settings.MaxNaturalFrequency);

            // Error as the body-frame rotation taking the current attitude to the target (angle in [0, π]).
            Vector3d error = (attitude.Inverse * target).ToRotationVector();
            Vector3d w = angularVelocity;
            Vector3d wanted = error * (omegaN * omegaN) - w * (2 * omegaN);
            Vector3d torque = inertia * wanted + Vector3d.Cross(w, inertia * w);

            double scale = 1;
            scale = Limit(scale, torque.X, availableTorque.X);
            scale = Limit(scale, torque.Y, availableTorque.Y);
            scale = Limit(scale, torque.Z, availableTorque.Z);
            return new Vector3d(
                availableTorque.X > 0 ? torque.X * scale : 0,
                availableTorque.Y > 0 ? torque.Y * scale : 0,
                availableTorque.Z > 0 ? torque.Z * scale : 0);
        }

        static double WeakestAcceleration(double current, double torque, double moment) =>
            torque > 0 && moment > 0 ? System.Math.Min(current, torque / moment) : current;

        static double Limit(double scale, double demand, double available)
        {
            double magnitude = System.Math.Abs(demand);
            return available > 0 && magnitude > available ? System.Math.Min(scale, available / magnitude) : scale;
        }
    }
}
