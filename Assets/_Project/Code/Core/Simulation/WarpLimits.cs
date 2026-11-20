using Spatium.Core.Bodies;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Simulation
{
    /// <summary>
    /// Physics warp (<see cref="SimulationSettings.MaxPhysicsWarpRate"/>) while any vehicle is kept off rails by
    /// <see cref="IRailsHandoff.Assess"/>, otherwise the top of the rails ladder. The active vehicle is asked first so its
    /// reason is the one shown.
    /// </summary>
    public sealed class WarpLimits : IWarpLimits
    {
        readonly UniverseState _universe;
        readonly IRailsHandoff _handoff;
        readonly SimulationSettings _settings;

        public WarpLimits(UniverseState universe, IRailsHandoff handoff, SimulationSettings settings)
        {
            _universe = universe;
            _handoff = handoff;
            _settings = settings;
        }

        public WarpLimit Current()
        {
            if (_universe.TryGetVehicle(_universe.ActiveVehicleId, out VehicleState active))
            {
                WarpLimitReason reason = _handoff.Assess(active);
                if (reason != WarpLimitReason.None)
                {
                    return new WarpLimit(_settings.MaxPhysicsWarpRate, reason, active.Id, active.ReferenceBody);
                }
            }

            for (int i = 0; i < _universe.Vehicles.Count; i++)
            {
                VehicleState vehicle = _universe.Vehicles[i];
                WarpLimitReason reason = vehicle == active ? WarpLimitReason.None : _handoff.Assess(vehicle);
                if (reason != WarpLimitReason.None)
                {
                    return new WarpLimit(_settings.MaxPhysicsWarpRate, reason, vehicle.Id, vehicle.ReferenceBody);
                }
            }

            return new WarpLimit(_settings.MaxWarpRate, WarpLimitReason.None, VehicleId.None, BodyId.None);
        }
    }
}
