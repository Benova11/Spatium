using System.Collections.Generic;
using Spatium.Core.Bodies;
using Spatium.Core.Flight;
using Spatium.Core.Math;
using Spatium.Core.Terrain;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Simulation
{
    /// <summary>The reference <see cref="IRailsHandoff"/> (the rule is stated on the interface).</summary>
    public sealed class RailsHandoff : IRailsHandoff
    {
        readonly IControlInputBuffer _inputs;
        readonly IAttitudeTargetTable _targets;
        readonly IBodyCatalog _catalog;
        readonly ITerrainModel _terrain;
        readonly IVehicleHold _hold;
        readonly ISimulationEventSink _events;
        readonly RailsSettings _settings;

        public RailsHandoff(
            IControlInputBuffer inputs,
            IAttitudeTargetTable targets,
            IBodyCatalog catalog,
            ITerrainModel terrain,
            IVehicleHold hold,
            ISimulationEventSink events,
            RailsSettings settings)
        {
            _inputs = inputs;
            _targets = targets;
            _catalog = catalog;
            _terrain = terrain;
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
            if (EnginesFiring(vehicle, in input))
            {
                return WarpLimitReason.EngineFiring;
            }

            if (input.HasRotationInput || input.StageRequestCount > vehicle.Commands.LastStageRequestCount)
            {
                return WarpLimitReason.PilotInput;
            }

            if (_hold.IsHeld(vehicle))
            {
                return WarpLimitReason.None;
            }

            WarpLimitReason floor = BelowFloor(vehicle);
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

        public double FloorRadius(BodyId body)
        {
            CelestialBodyDefinition definition = _catalog.Get(body);
            double atmosphere = definition.Atmosphere.HasAtmosphere ? definition.Atmosphere.Height : double.NegativeInfinity;
            return definition.Radius + System.Math.Max(atmosphere, _terrain.MaxHeight(body) + _settings.SurfaceMargin);
        }

        void Change(VehicleState vehicle, Situation to, double time)
        {
            Situation from = vehicle.Situation;
            vehicle.Situation = to;
            _events.Publish(new SituationChanged(time, vehicle.Id, from, to));
        }

        WarpLimitReason BelowFloor(VehicleState vehicle)
        {
            double floor = FloorRadius(vehicle.ReferenceBody);
            double r = vehicle.Position.Magnitude;
            bool descending = Vector3d.Dot(vehicle.Position, vehicle.Velocity) < 0;
            bool below = r <= floor || (descending && r < floor + _settings.BoundaryTolerance);
            if (!below)
            {
                return WarpLimitReason.None;
            }

            CelestialBodyDefinition body = _catalog.Get(vehicle.ReferenceBody);
            double top = body.Radius + body.Atmosphere.Height;
            bool inAtmosphere = body.Atmosphere.HasAtmosphere && (r <= top || (descending && r < top + _settings.BoundaryTolerance));
            return inAtmosphere ? WarpLimitReason.InAtmosphere : WarpLimitReason.NearSurface;
        }

        bool Turning(VehicleState vehicle, in ControlInput input)
        {
            if (!_targets.For(input.AttitudeMode).TryGetTarget(vehicle, in input, out QuaternionD target))
            {
                return false;
            }

            QuaternionD q = vehicle.Attitude;
            double dot = System.Math.Abs(q.X * target.X + q.Y * target.Y + q.Z * target.Z + q.W * target.W);
            double error = 2.0 * System.Math.Acos(System.Math.Min(1.0, dot));
            return error > _settings.AttitudeTolerance || vehicle.AngularVelocity.Magnitude > _settings.AngularRateTolerance;
        }

        static bool EnginesFiring(VehicleState vehicle, in ControlInput input)
        {
            double commanded = System.Math.Max(input.Throttle, vehicle.Commands.Throttle);
            for (int i = 0; i < vehicle.Parts.Count; i++)
            {
                List<IPartModuleState> modules = vehicle.Parts[i].Modules;
                for (int m = 0; m < modules.Count; m++)
                {
                    if (modules[m] is EngineModuleState engine && engine.Ignited &&
                        (commanded > 0 || engine.Throttle > 0 || engine.CurrentThrust > 0))
                    {
                        return true;
                    }
                }
            }

            return false;
        }
    }
}
