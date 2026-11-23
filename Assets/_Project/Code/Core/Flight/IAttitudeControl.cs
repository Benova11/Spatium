using Spatium.Core.Math;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// One vehicle's torque for a step (the Control phase's attitude part): the pilot's rotation input scaled to the authority, else the
    /// attitude mode's target through the one controller, shared over the actuators (<see cref="ITorqueActuators"/>), which burn thruster
    /// propellant for what they deliver.
    /// </summary>
    public interface IAttitudeControl
    {
        void Fly(VehicleState vehicle, in ControlInput input, in StepContext context);
    }

    /// <summary>The reference <see cref="IAttitudeControl"/>.</summary>
    public sealed class AttitudeControl : IAttitudeControl
    {
        readonly IMassProperties _mass;
        readonly IAttitudeController _controller;
        readonly IAttitudeTargetTable _targets;
        readonly ITorqueActuators _actuators;

        public AttitudeControl(IMassProperties mass, IAttitudeController controller, IAttitudeTargetTable targets, ITorqueActuators actuators)
        {
            _mass = mass;
            _controller = controller;
            _targets = targets;
            _actuators = actuators;
        }

        public void Fly(VehicleState vehicle, in ControlInput input, in StepContext context)
        {
            MassProperties massProperties = _mass.Get(vehicle);
            Vector3d available = _actuators.AvailableTorque(vehicle, in massProperties);
            Vector3d torque = Vector3d.Zero;
            if (input.HasRotationInput)
            {
                torque = new Vector3d(
                    -MathD.Clamp(input.Pitch, -1, 1) * available.X,
                    MathD.Clamp(input.Yaw, -1, 1) * available.Y,
                    -MathD.Clamp(input.Roll, -1, 1) * available.Z);
            }
            else if (_targets.For(input.AttitudeMode).TryGetTarget(vehicle, in input, out AttitudeCommand command))
            {
                torque = _controller.TorqueFor(vehicle, in command, massProperties.Inertia, available, vehicle.Program.AttitudeLimits, in context);
            }

            _actuators.Apply(vehicle, in massProperties, torque, in context);
        }
    }
}
