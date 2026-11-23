using Spatium.Core.Bodies;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Simulation
{
    /// <summary>
    /// Physics warp (<see cref="SimulationSettings.MaxPhysicsWarpRate"/>) while any vehicle is kept off rails by
    /// <see cref="IRailsHandoff.Assess"/>, otherwise the top of the rails ladder. The active vehicle is asked first so its
    /// reason is the one shown; then the active vehicle's <see cref="IWarpCeiling"/> (e.g. DESCENT near the ground) may hold it lower.
    /// </summary>
    public sealed class WarpLimits : IWarpLimits
    {
        readonly UniverseState _universe;
        readonly IRailsHandoff _handoff;
        readonly SimulationSettings _settings;
        readonly IWarpCeiling _ceiling;

        public WarpLimits(UniverseState universe, IRailsHandoff handoff, SimulationSettings settings, IWarpCeiling ceiling)
        {
            _universe = universe;
            _handoff = handoff;
            _settings = settings;
            _ceiling = ceiling;
        }

        public WarpLimit Current()
        {
            if (_universe.TryGetVehicle(_universe.ActiveVehicleId, out VehicleState active))
            {
                if (_ceiling.TryGetCeiling(active, out double ceiling, out WarpLimitReason why) && ceiling <= _settings.MaxPhysicsWarpRate)
                {
                    return new WarpLimit(ceiling, why, active.Id, active.ReferenceBody);
                }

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
