using Spatium.Core.Math;

namespace Spatium.Core.Simulation
{
    /// <summary>
    /// The one home of rigid-body rotation stepping (pure functions): Euler's equations ω̇ = I⁻¹(τ − ω × Iω) in the
    /// body frame by RK4 with the torque held over the step, and the attitude by the rotation-vector exponential of the
    /// step's rotation (Simpson's rule over ω with a cubic-Hermite mid-step rate, plus the second-order Magnus term for
    /// body-frame, right-multiplied rotation), renormalised.
    /// </summary>
    public static class RigidBodyRotation
    {
        /// <summary>Advances <paramref name="attitude"/> (body → inertial) and the body-frame rate <paramref name="omega"/> by <paramref name="h"/>.</summary>
        public static void Step(ref QuaternionD attitude, ref Vector3d omega, in Matrix3d inertia, in Matrix3d inverse, Vector3d torque, double h)
        {
            Vector3d w0 = omega;
            Vector3d d1 = AngularAcceleration(inertia, inverse, torque, w0);
            Vector3d d2 = AngularAcceleration(inertia, inverse, torque, w0 + d1 * (0.5 * h));
            Vector3d d3 = AngularAcceleration(inertia, inverse, torque, w0 + d2 * (0.5 * h));
            Vector3d d4 = AngularAcceleration(inertia, inverse, torque, w0 + d3 * h);
            Vector3d w1 = w0 + (d1 + (d2 + d3) * 2.0 + d4) * (h / 6.0);

            Vector3d wMid = (w0 + w1) * 0.5 + (d1 - d4) * (h / 8.0);
            Vector3d rotation = (w0 + wMid * 4.0 + w1) * (h / 6.0) + Vector3d.Cross(w0, w1) * (h * h / 12.0);

            attitude = (attitude * QuaternionD.FromRotationVector(rotation)).Normalized;
            omega = w1;
        }

        static Vector3d AngularAcceleration(in Matrix3d inertia, in Matrix3d inverse, Vector3d torque, Vector3d w) =>
            inverse * (torque - Vector3d.Cross(w, inertia * w));
    }
}
