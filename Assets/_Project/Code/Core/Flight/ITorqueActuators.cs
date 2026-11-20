using Spatium.Core.Math;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Flight
{
    /// <summary>A vehicle's torque authority (reaction wheels, engine gimbals) and how a demand is shared among them.</summary>
    public interface ITorqueActuators
    {
        /// <summary>Largest torque about each vehicle axis, N·m (≥ 0), from wheels plus gimbals at the engines' current thrust.</summary>
        Vector3d AvailableTorque(VehicleState vehicle, in MassProperties massProperties);

        /// <summary>
        /// Commands the actuators to produce <paramref name="torque"/> (N·m, vehicle frame): reaction wheels first (their
        /// torque goes straight into the force accumulator), the remainder as engine gimbal commands (applied by propulsion).
        /// </summary>
        void Apply(VehicleState vehicle, in MassProperties massProperties, Vector3d torque);
    }
}
