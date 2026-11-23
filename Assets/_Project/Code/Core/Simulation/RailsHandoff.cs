using System.Collections.Generic;
using Spatium.Core.Bodies;
using Spatium.Core.Flight;
using Spatium.Core.Math;
using Spatium.Core.Orbits;
using Spatium.Core.Terrain;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Simulation
{
    /// <summary>The reference <see cref="IRailsHandoff"/> (the rule is stated on the interface).</summary>
    public sealed class RailsHandoff : IRailsHandoff
    {
        readonly IControlInputBuffer _inputs;
        readonly IAttitudeTargetTable _targets;
        readonly IVehicleModuleQuery _modules;
        readonly IRailsFloor _floor;
        readonly IVehicleHold _hold;
        readonly ISimulationEventSink _events;
        readonly RailsSettings _settings;

        public RailsHandoff(
            IControlInputBuffer inputs,
            IAttitudeTargetTable targets,
            IVehicleModuleQuery modules,
            IRailsFloor floor,
            IVehicleHold hold,
            ISimulationEventSink events,
            RailsSettings settings)
        {
            _inputs = inputs;
            _targets = targets;
            _modules = modules;
            _floor = floor;
            _hold = hold;
            _events = events;
            _settings = settings;
        }

        public WarpLimitReason Assess(VehicleState vehicle)
        {
            if (vehicle.Situation == Situation.Destroyed)
            {
                return WarpLimitReason.None;
            }

            _inputs.TryRead(vehicle.Id, out ControlInput input);
            if (_modules.AnyEngineFiring(vehicle.Parts, System.Math.Max(input.Throttle, vehicle.Commands.Throttle)))
            {
                return WarpLimitReason.EngineFiring;
            }

            // A program engage or take-over still on its way: the flight computer acts on it in a fixed step, which a rails coast
            // would never run (an engage sent with warp would wait forever).
            if (input.HasRotationInput || StageRequests.IsPending(in input, vehicle) || input.ProgramRequestCount > vehicle.Program.RequestsConsumed)
            {
                return WarpLimitReason.PilotInput;
            }

            if (input.RequiresActiveControl && !_hold.IsHeld(vehicle))
            {
                // A flight program pointing the vehicle (EXEC's ORIENT, DESCENT before PDI, ENTRY): the hold is flown, not coasted. In the
                // air or near the ground that is the reason that holds the warp down whatever the program does (UX gate S4: ENTRY read
                // `turning to the held attitude` to splashdown) — the same rate, the truer word.
                WarpLimitReason below = _floor.Below(vehicle);
                return below != WarpLimitReason.None ? below : WarpLimitReason.Turning;
            }

            if (_hold.IsHeld(vehicle))
            {
                return WarpLimitReason.None;
            }

            WarpLimitReason floor = _floor.Below(vehicle);
            if (floor != WarpLimitReason.None)
            {
                return floor;
            }

            return vehicle.Situation == Situation.Flying && Turning(vehicle, in input) ? WarpLimitReason.Turning : WarpLimitReason.None;
        }

        public void Update(UniverseState universe, double time)
        {
            List<VehicleState> vehicles = universe.Vehicles;
            for (int i = 0; i < vehicles.Count; i++)
            {
                VehicleState vehicle = vehicles[i];
                if (vehicle.Situation == Situation.Flying && Assess(vehicle) == WarpLimitReason.None)
                {
                    Change(vehicle, Situation.Coasting, time);
                }
                else if (vehicle.Situation == Situation.Coasting && Assess(vehicle) != WarpLimitReason.None)
                {
                    Change(vehicle, Situation.Flying, time);
                }
            }
        }

        public double FloorRadius(BodyId body, StateVector state) => _floor.Radius(body, state);

        void Change(VehicleState vehicle, Situation to, double time)
        {
            Situation from = vehicle.Situation;
            vehicle.Situation = to;
            _events.Publish(new SituationChanged(time, vehicle.Id, from, to));
        }

        bool Turning(VehicleState vehicle, in ControlInput input)
        {
            if (!_targets.For(input.AttitudeMode).TryGetTarget(vehicle, in input, out AttitudeCommand command))
            {
                return false;
            }

            QuaternionD target = command.Target;

            QuaternionD q = vehicle.Attitude;
            double dot = System.Math.Abs(q.X * target.X + q.Y * target.Y + q.Z * target.Z + q.W * target.W);
            double error = 2.0 * System.Math.Acos(System.Math.Min(1.0, dot));
            return error > _settings.AttitudeTolerance || vehicle.AngularVelocity.Magnitude > _settings.AngularRateTolerance;
        }
    }
}
