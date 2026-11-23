using Spatium.Core.Math;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Flight
{
    /// <summary>A vehicle's torque authority (the fixed sources — wheels, attitude thrusters — and engine gimbals) and how a demand is shared among them.</summary>
    public interface ITorqueActuators
    {
        /// <summary>Largest torque about each vehicle axis, N·m (≥ 0), from the fixed sources (about the centre of mass now) plus gimbals at the engines' current thrust.</summary>
        Vector3d AvailableTorque(VehicleState vehicle, in MassProperties massProperties);

        /// <summary>
        /// Commands the actuators to produce <paramref name="torque"/> (N·m, vehicle frame): the fixed sources first (their
        /// torque goes straight into the force accumulator, and a thruster's burns its host's propellant over the step), the remainder as engine
        /// gimbal commands (applied by propulsion).
        /// </summary>
        void Apply(VehicleState vehicle, in MassProperties massProperties, Vector3d torque, in StepContext context);
    }
}
