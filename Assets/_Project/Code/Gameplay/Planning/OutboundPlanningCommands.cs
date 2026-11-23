using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Orbits;
using Spatium.Core.Planning;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;

namespace Spatium.Gameplay.Planning
{
    /// <summary>The way out as a proposal (S5 T8, the TEI pattern of UX §7.5 turned around): Core's free-return planner puts the TLI node.</summary>
    public interface IOutboundPlanningCommands
    {
        /// <summary>True when the vehicle is in a parking orbit about <paramref name="selected"/>'s parent: a free-return TLI to it can be proposed.</summary>
        bool OffersFreeReturn(BodyId selected);

        /// <summary>
        /// Targets <paramref name="target"/> and puts the free-return TLI node (the first opportunity no sooner than the planners' minimum
        /// coast from now), selected, so the node panel shows its RESULT. False when none was found.
        /// </summary>
        bool PlanFreeReturn(BodyId target);
    }

    /// <inheritdoc cref="IOutboundPlanningCommands"/>
    public sealed class OutboundPlanningCommands : IOutboundPlanningCommands
    {
        readonly IUniverseReader _universe;
        readonly IBodyCatalog _bodies;
        readonly IEphemeris _ephemeris;
        readonly IFreeReturnPlanner _freeReturn;
        readonly IPlanningCommands _planning;
        readonly OutboundPlanningSettings _settings;
        readonly IOrbitReader _orbits;

        public OutboundPlanningCommands(IUniverseReader universe, IBodyCatalog bodies, IEphemeris ephemeris, IFreeReturnPlanner freeReturn, IPlanningCommands planning,
            OutboundPlanningSettings settings, IOrbitReader orbits)
        {
            _orbits = orbits;
            _universe = universe;
            _bodies = bodies;
            _ephemeris = ephemeris;
            _freeReturn = freeReturn;
            _planning = planning;
            _settings = settings;
        }

        public bool OffersFreeReturn(BodyId selected)
        {
            if (selected.IsNone || !_universe.TryGetActiveVehicle(out IVehicleReader vehicle) || vehicle.Situation == Situation.Landed
                || _bodies.Get(selected).Parent != vehicle.ReferenceBody)
            {
                return false;
            }

            if (!_orbits.TryGet(vehicle.Id, out OrbitReadout orbit) || !(orbit.Orbit.Eccentricity < 1))
            {
                return false;
            }

            double apoapsis = orbit.Orbit.ApoapsisAltitude + _bodies.Get(vehicle.ReferenceBody).Radius;
            double distance = _ephemeris.StateRelativeTo(selected, vehicle.ReferenceBody, _universe.Time).Position.Magnitude;
            return apoapsis < _settings.ParkingShare * distance;
        }

        public bool PlanFreeReturn(BodyId target)
        {
            if (!OffersFreeReturn(target) || !_universe.TryGetActiveVehicle(out IVehicleReader vehicle))
            {
                return false;
            }

            double now = _universe.Time;
            if (!_freeReturn.Solve(target, vehicle.State, now, now + _settings.MinimumCoast, out double nodeTime, out double deltaV, out _))
            {
                return false;
            }

            _planning.SetTarget(target);
            PlanEditResult added = _planning.AddNode(nodeTime);
            if (!added.Applied)
            {
                return false;
            }

            _planning.SetComponents(added.NodeId, deltaV, 0, 0);
            _planning.SelectNode(added.NodeId);
            return true;
        }
    }
}
