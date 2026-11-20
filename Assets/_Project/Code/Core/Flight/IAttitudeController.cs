using Spatium.Core.Math;

namespace Spatium.Core.Flight
{
    /// <summary>Turns an attitude error into a torque demand.</summary>
    public interface IAttitudeController
    {
        /// <summary>
        /// The torque (N·m, vehicle frame) that brings <paramref name="attitude"/> to <paramref name="target"/> and stops
        /// there, never exceeding <paramref name="availableTorque"/> (per-axis magnitudes, vehicle frame).
        /// </summary>
        /// <param name="attitude">Current vehicle → inertial rotation.</param>
        /// <param name="angularVelocity">Current angular velocity, rad/s, vehicle frame.</param>
        /// <param name="target">Wanted vehicle → inertial rotation.</param>
        /// <param name="inertia">Inertia tensor about the centre of mass, vehicle frame.</param>
        /// <param name="availableTorque">Largest torque about each vehicle axis, N·m (≥ 0).</param>
        Vector3d TorqueFor(QuaternionD attitude, Vector3d angularVelocity, QuaternionD target, in Matrix3d inertia, Vector3d availableTorque);
    }
}
