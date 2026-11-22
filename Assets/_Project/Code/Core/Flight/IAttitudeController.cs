using Spatium.Core.Math;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Flight
{
    /// <summary>Turns a commanded attitude into a torque demand, the command limited in rate and acceleration on the way.</summary>
    public interface IAttitudeController
    {
        /// <summary>
        /// The torque (N·m, vehicle frame) that brings <paramref name="vehicle"/> to <paramref name="command"/>'s target (for an axis-only
        /// command, its rotation about that axis: <see cref="AttitudeCommand"/>) — first shaped to
        /// the vehicle's authority and <paramref name="limits"/> (the shaped command is kept on <c>VehicleCommands.Slew</c>) — and
        /// stops there, never exceeding <paramref name="availableTorque"/> (per-axis magnitudes, vehicle frame).
        /// </summary>
        /// <param name="vehicle">The vehicle: its attitude and angular velocity (vehicle frame), and its command memory (written).</param>
        /// <param name="command">Wanted vehicle → inertial rotation, and how much of it is held.</param>
        /// <param name="inertia">Inertia tensor about the centre of mass, vehicle frame.</param>
        /// <param name="availableTorque">Largest torque about each vehicle axis, N·m (≥ 0).</param>
        /// <param name="limits">The vehicle's own bounds now (<see cref="AttitudeLimits.None"/>: its authority only).</param>
        /// <param name="context">The step.</param>
        Vector3d TorqueFor(VehicleState vehicle, in AttitudeCommand command, in Matrix3d inertia, Vector3d availableTorque, in AttitudeLimits limits, in StepContext context);
    }
}
