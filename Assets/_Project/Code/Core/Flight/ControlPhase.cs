using Spatium.Core.Math;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// First phase of a step: turns each vehicle's latest <see cref="ControlInput"/> into actuator commands — throttle,
    /// staging (one stage per step while a request is pending, see <see cref="StageRequests"/>), and a torque demand (pilot rotation input, else the attitude mode's hold)
    /// shared over the fixed torque sources and gimbals. Every commanded attitude, whichever program or mode issued it, goes
    /// through the one controller, which limits it in rate and acceleration (<see cref="SlewProfile"/>) with the engaged program's
    /// <see cref="FlightProgramState.AttitudeLimits"/>; a landing-gear command (<see cref="ControlInput.Gear"/>) moves the legs; the parachutes' arm
    /// switch and deploy requests go to the vehicle's <see cref="RecoveryState"/> (acted on by <c>Recovery.ParachutePhase</c>). A vehicle with no
    /// input written gets <c>default</c> input (throttle 0, Free).
    /// </summary>
    public sealed class ControlPhase : ISimulationPhase
    {
        readonly IControlInputBuffer _inputs;
        readonly IStagingService _staging;
        readonly IMassProperties _mass;
        readonly IAttitudeController _controller;
        readonly IAttitudeTargetTable _targets;
        readonly ITorqueActuators _actuators;
        readonly ILandingGearCommands _gear;

        public ControlPhase(
            IControlInputBuffer inputs,
            IStagingService staging,
            IMassProperties mass,
            IAttitudeController controller,
            IAttitudeTargetTable targets,
            ITorqueActuators actuators,
            ILandingGearCommands gear)
        {
            _gear = gear;
            _inputs = inputs;
            _staging = staging;
            _mass = mass;
            _controller = controller;
            _targets = targets;
            _actuators = actuators;
        }

        public double MaxStep => double.PositiveInfinity;

        public void Step(UniverseState universe, in StepContext context)
        {
            // Staging may append vehicles; they get control from the next step.
            int count = universe.Vehicles.Count;
            for (int i = 0; i < count; i++)
            {
                VehicleState vehicle = universe.Vehicles[i];
                if (vehicle.Situation == Situation.Destroyed)
                {
                    continue;
                }

                _inputs.TryRead(vehicle.Id, out ControlInput input);
                VehicleCommands commands = vehicle.Commands;
                commands.Throttle = MathD.Clamp01(input.Throttle);
                commands.ShutdownTime = input.HasShutdownTime ? input.ShutdownTime : double.NaN;
                commands.BankAngle = input.BankAngle;

                if (StageRequests.IsPending(in input, vehicle))
                {
                    // Counted before activating, so a separation inside the activation hands the consumed count to the
                    // new piece; taken back if nothing fired.
                    commands.LastStageRequestCount++;
                    if (!_staging.ActivateNextStage(universe, vehicle))
                    {
                        commands.LastStageRequestCount--;
                    }
                }

                // The gear command is idempotent: a leg's extension is analytic in time, re-anchored where it is.
                if (input.Gear == GearCommand.Deploy)
                {
                    _gear.Deploy(vehicle, context.Time);
                }
                else if (input.Gear == GearCommand.Stow)
                {
                    _gear.Stow(vehicle, context.Time);
                }

                // The parachutes' arm switch (idempotent) and counted deploy requests (one per step, as staging).
                RecoveryState recovery = vehicle.Recovery;
                recovery.Armed = input.ParachuteArming == ParachuteArming.Arm || (recovery.Armed && input.ParachuteArming != ParachuteArming.Disarm);
                if (input.ParachuteDeployRequestCount > recovery.DeployRequestsConsumed)
                {
                    recovery.DeployRequestsConsumed++;
                    recovery.PendingDeploys++;
                }

                if (input.AttitudeMode != commands.AttitudeMode || input.HasRotationInput)
                {
                    commands.AttitudeMode = input.AttitudeMode;
                    commands.HoldAttitude = vehicle.Attitude;
                }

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

                _actuators.Apply(vehicle, in massProperties, torque, context.StepIndex);
            }
        }
    }
}
