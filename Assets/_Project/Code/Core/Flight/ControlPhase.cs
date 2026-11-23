using Spatium.Core.Math;
using Spatium.Core.Power;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// First phase of a step: turns each vehicle's latest <see cref="ControlInput"/> into actuator commands — throttle,
    /// staging (the staging rules, <see cref="IStagingRules"/>: pairs, lock-out, confirm-to-drop), and a torque demand (pilot rotation input, else the attitude mode's hold)
    /// shared over the fixed torque sources and gimbals. Every commanded attitude, whichever program or mode issued it, goes
    /// through the one controller, which limits it in rate and acceleration (<see cref="SlewProfile"/>) with the engaged program's
    /// <see cref="FlightProgramState.AttitudeLimits"/>; a landing-gear command (<see cref="ControlInput.Gear"/>) moves the legs; the parachutes' arm
    /// switch and deploy requests go to the vehicle's <see cref="RecoveryState"/> (acted on by <c>Recovery.ParachutePhase</c>); the wings and the
    /// high-gain antenna move by <see cref="IVehicleMechanisms"/>; with the bus dead the throttle is cut (M6 brief §1). A vehicle with no
    /// input written gets <c>default</c> input (throttle 0, Free).
    /// </summary>
    public sealed class ControlPhase : ISimulationPhase
    {
        readonly IControlInputBuffer _inputs;
        readonly IStagingRules _staging;
        readonly IAttitudeControl _attitude;
        readonly IVehicleMechanisms _mechanisms;
        readonly IVehiclePower _power;

        public ControlPhase(IControlInputBuffer inputs, IStagingRules staging, IAttitudeControl attitude, IVehicleMechanisms mechanisms, IVehiclePower power)
        {
            _inputs = inputs;
            _staging = staging;
            _attitude = attitude;
            _mechanisms = mechanisms;
            _power = power;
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
                // With the bus dead a running engine shuts down and none ignites (M6 brief §1).
                commands.Throttle = _power.IsPowered(vehicle) ? MathD.Clamp01(input.Throttle) : 0;
                commands.ShutdownTime = input.HasShutdownTime ? input.ShutdownTime : double.NaN;
                commands.BankAngle = input.BankAngle;

                _staging.Apply(universe, vehicle, in input, context.Time);

                // Legs, wings and the antenna: idempotent commands, their extension analytic in time.
                _mechanisms.Apply(vehicle, in input, context.Time);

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

                _attitude.Fly(vehicle, in input, in context);
            }
        }
    }
}
