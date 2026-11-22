using Spatium.Core.Math;

namespace Spatium.Core.Vehicles
{
    /// <summary>
    /// A part module that gives attitude-control torque without thrust: a command module's reaction wheels, a stage's attitude
    /// thrusters. The one table of these sources is every module that implements this; the attitude actuators sum them, and the
    /// attitude authority asks them (no kind switch).
    /// </summary>
    public interface IControlTorqueModule : IPartModuleDefinition
    {
        /// <summary>True when the module can give any torque at all (data with no thrusters or zero torque gives none).</summary>
        bool HasControlTorque { get; }

        /// <summary>
        /// The largest torque about each vehicle axis, N·m (each ≥ 0), from this module on a part at <paramref name="partPosition"/>
        /// with <paramref name="partRotation"/> (vehicle frame), about the vehicle's <paramref name="centreOfMass"/>.
        /// </summary>
        Vector3d TorqueAbout(Vector3d partPosition, QuaternionD partRotation, Vector3d centreOfMass);
    }
}
