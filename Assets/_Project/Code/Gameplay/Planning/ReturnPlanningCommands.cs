using Spatium.Core.Bodies;
using Spatium.Core.Planning;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Hud;

namespace Spatium.Gameplay.Planning
{
    /// <summary>What the map can offer for the way out and home with a body selected (UX return-and-entry §7.1, §7.5; S5 T8 the free return).</summary>
    public enum ReturnOffer
    {
        None,

        /// <summary>In orbit about a moon of the selected body (which has an entry corridor): plan the trans-Earth burn.</summary>
        TransEarth,

        /// <summary>Coasting home to the selected body: plan a mid-course correction onto the corridor's target.</summary>
        Correction,

        /// <summary>In a parking orbit about the selected body's parent: plan the free-return TLI to it (S5 T8, <see cref="IOutboundPlanningCommands"/>).</summary>
        FreeReturn,
    }

    /// <summary>The return proposals (UX §7.5) as commands: Core's planners put the node; the plan panel then shows its RESULT.</summary>
    public interface IReturnPlanningCommands
    {
        ReturnOffer Offer(BodyId selected);

        /// <summary>
        /// The TEI node: the shortest return time between the planning range's ends whose Δv fits the mission's TEI budget, else the cheapest
        /// (S5 T4: the default 2.7 d return was over budget on the mission date) — one advisory names the choice. False when none was found.
        /// </summary>
        bool PlanReturn();

        /// <summary>A mid-course correction node an hour on (Core's correction planner). False when none was found.</summary>
        bool PlanCorrection();
    }

    /// <inheritdoc cref="IReturnPlanningCommands"/>
    public sealed class ReturnPlanningCommands : IReturnPlanningCommands
    {
        /// <summary>The return times asked of the planner, days (S5 T4 note: 2.5–3.2 d), and the earliest burn from now, s.</summary>
        static readonly double[] ReturnDays = { 2.5, 2.6, 2.7, 2.8, 2.9, 3.0, 3.1, 3.2 };
        const double EarliestAfter = 600.0, CorrectionAfter = 3600.0, Day = 86400.0;

        readonly IUniverseReader _universe;
        readonly IBodyCatalog _bodies;
        readonly ITransEarthPlanner _tei;
        readonly IReturnCorrectionPlanner _mcc;
        readonly IPlanningCommands _planning;
        readonly ReturnBudget _budget;
        readonly IAlertSink _alerts;

        public ReturnPlanningCommands(IUniverseReader universe, IBodyCatalog bodies, ITransEarthPlanner tei, IReturnCorrectionPlanner mcc, IPlanningCommands planning,
            ReturnBudget budget, IAlertSink alerts)
        {
            _universe = universe;
            _bodies = bodies;
            _tei = tei;
            _mcc = mcc;
            _planning = planning;
            _budget = budget;
            _alerts = alerts;
        }

        public ReturnOffer Offer(BodyId selected)
        {
            if (selected.IsNone || !_universe.TryGetActiveVehicle(out IVehicleReader vehicle) || vehicle.Situation == Situation.Landed
                || !_bodies.Get(selected).Atmosphere.Entry.Exists)
            {
                return ReturnOffer.None;
            }

            CelestialBodyDefinition here = _bodies.Get(vehicle.ReferenceBody);
            if (here.Parent == selected)
            {
                return ReturnOffer.TransEarth;
            }

            return vehicle.ReferenceBody == selected ? ReturnOffer.Correction : ReturnOffer.None;
        }

        public bool PlanReturn()
        {
            if (!_universe.TryGetActiveVehicle(out IVehicleReader vehicle))
            {
                return false;
            }

            double now = _universe.Time;
            ReturnProposal best = default, cheapest = default;
            double bestDays = double.NaN, cheapestDays = double.NaN;
            for (int i = 0; i < ReturnDays.Length; i++)
            {
                ReturnProposal p = _tei.Propose(vehicle.ReferenceBody, vehicle.State, now, now + EarliestAfter, ReturnDays[i] * Day);
                if (!p.Found)
                {
                    continue;
                }

                if (!cheapest.Found || p.DeltaV < cheapest.DeltaV)
                {
                    cheapest = p;
                    cheapestDays = ReturnDays[i];
                }

                if (!best.Found && p.DeltaV <= _budget.Tei)
                {
                    best = p;
                    bestDays = ReturnDays[i];
                }
            }

            bool fits = best.Found;
            ReturnProposal chosen = fits ? best : cheapest;
            double days = fits ? bestDays : cheapestDays;
            if (!chosen.Found)
            {
                return false;
            }

            Place(chosen);
            _alerts.Raise(AlertKind.ReturnPlanned, fits ? AlertLevel.Advisory : AlertLevel.Caution, string.Empty, string.Empty, days * Day, chosen.DeltaV,
                0, _budget.Tei);
            return true;
        }

        public bool PlanCorrection()
        {
            if (!_universe.TryGetActiveVehicle(out IVehicleReader vehicle))
            {
                return false;
            }

            double now = _universe.Time;
            ReturnProposal p = _mcc.Correct(vehicle.ReferenceBody, vehicle.State, now, now + CorrectionAfter);
            if (p.Found)
            {
                Place(p);
            }

            return p.Found;
        }

        void Place(in ReturnProposal p)
        {
            PlanEditResult added = _planning.AddNode(p.NodeTime);
            _planning.SetComponents(added.NodeId, p.Prograde, p.Normal, p.Radial);
            _planning.SelectNode(added.NodeId);
        }
    }
}
