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
        /// <summary>A parking orbit: bound, its apoapsis inside this share of the target's distance from the parent.</summary>
        const double ParkingShare = 0.5;

        readonly IUniverseReader _universe;
        readonly IBodyCatalog _bodies;
        readonly IEphemeris _ephemeris;
        readonly IFreeReturnPlanner _freeReturn;
        readonly IPlanningCommands _planning;
        readonly OutboundPlanningSettings _settings;

        public OutboundPlanningCommands(IUniverseReader universe, IBodyCatalog bodies, IEphemeris ephemeris, IFreeReturnPlanner freeReturn, IPlanningCommands planning,
            OutboundPlanningSettings settings)
        {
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

            double mu = _bodies.Get(vehicle.ReferenceBody).GravitationalParameter, r = vehicle.Position.Magnitude;
            double inverseA = 2.0 / r - vehicle.Velocity.SqrMagnitude / mu;
            if (!(inverseA > 0))
            {
                return false;
            }

            double h = Vector3d.Cross(vehicle.Position, vehicle.Velocity).Magnitude, a = 1.0 / inverseA;
            double apoapsis = a * (1 + System.Math.Sqrt(System.Math.Max(0, 1 - h * h / (mu * a))));
            double distance = _ephemeris.StateRelativeTo(selected, vehicle.ReferenceBody, _universe.Time).Position.Magnitude;
            return apoapsis < ParkingShare * distance;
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
            _planning.SetComponents(added.NodeId, deltaV, 0, 0);
            _planning.SelectNode(added.NodeId);
            return true;
        }
    }
}
