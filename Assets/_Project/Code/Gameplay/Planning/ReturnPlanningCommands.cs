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

        /// <summary>The free-return TLI to <paramref name="target"/> (<see cref="IOutboundPlanningCommands"/>; S5 T8). False when none was found.</summary>
        bool PlanFreeReturn(BodyId target);
    }

    /// <summary>The return proposals' Core planners, the TEI budget line and the search (rules §1: one facade for related dependencies).</summary>
    public sealed class ReturnProposalSources
    {
        public ReturnProposalSources(ITransEarthPlanner tei, IReturnCorrectionPlanner mcc, ReturnBudget budget, Spatium.Gameplay.Flight.ReturnSearch search)
        {
            Tei = tei;
            Mcc = mcc;
            Budget = budget;
            Search = search;
        }

        public ITransEarthPlanner Tei { get; }
        public IReturnCorrectionPlanner Mcc { get; }
        public ReturnBudget Budget { get; }

        /// <summary>The return times tried, the earliest TEI and the correction's lead (the flight-control asset's).</summary>
        public Spatium.Gameplay.Flight.ReturnSearch Search { get; }
    }

    /// <inheritdoc cref="IReturnPlanningCommands"/>
    public sealed class ReturnPlanningCommands : IReturnPlanningCommands
    {
        readonly IUniverseReader _universe;
        readonly IBodyCatalog _bodies;
        readonly ITransEarthPlanner _tei;
        readonly IReturnCorrectionPlanner _mcc;
        readonly IPlanningCommands _planning;
        readonly ReturnBudget _budget;
        readonly Spatium.Gameplay.Flight.ReturnSearch _search;
        readonly IAlertSink _alerts;
        readonly IOutboundPlanningCommands _outbound;
        readonly Spatium.Gameplay.Hud.IFlightHudModel _hud;

        public ReturnPlanningCommands(IUniverseReader universe, IBodyCatalog bodies, ReturnProposalSources sources, IPlanningCommands planning, IAlertSink alerts,
            IOutboundPlanningCommands outbound, Spatium.Gameplay.Hud.IFlightHudModel hud)
        {
            _hud = hud;
            _outbound = outbound;
            _universe = universe;
            _bodies = bodies;
            _tei = sources.Tei;
            _mcc = sources.Mcc;
            _budget = sources.Budget;
            _search = sources.Search;
            _planning = planning;
            _alerts = alerts;
        }

        public ReturnOffer Offer(BodyId selected)
        {
            // The way out first: a moon of the parking orbit's body selected (its own rule, S5 T8).
            if (_outbound.OffersFreeReturn(selected))
            {
                return ReturnOffer.FreeReturn;
            }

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
            double bestTime = double.NaN, cheapestTime = double.NaN;
            for (int i = 0; i < _search.ReturnTimes.Count; i++)
            {
                double returnTime = _search.ReturnTimes[i];
                ReturnProposal p = _tei.Propose(vehicle.ReferenceBody, vehicle.State, now, now + _search.Earliest, returnTime);
                if (!p.Found)
                {
                    continue;
                }

                if (!cheapest.Found || p.DeltaV < cheapest.DeltaV)
                {
                    cheapest = p;
                    cheapestTime = returnTime;
                }

                if (!best.Found && p.DeltaV <= _budget.Tei)
                {
                    best = p;
                    bestTime = returnTime;
                }
            }

            bool fits = best.Found;
            ReturnProposal chosen = fits ? best : cheapest;
            double chosenTime = fits ? bestTime : cheapestTime;
            if (!chosen.Found)
            {
                return false;
            }

            Place(chosen);
            // UX gate S10: the advisory quotes no return duration of its own (the node panel's RESULT is the one, Core's landing time from the
            // burn); it names the TEI budget line it is judged against and what the stage burning it has.
            CurrentStage(out string stage, out double stageDeltaV);
            _alerts.Raise(AlertKind.ReturnPlanned, fits ? AlertLevel.Advisory : AlertLevel.Caution, stage, string.Empty, double.NaN, chosen.DeltaV,
                0, _budget.Tei, stageDeltaV);
            return true;
        }

        /// <summary>The stage that would fly the burn (the HUD's current row): its label and Δv; empty and NaN when none.</summary>
        void CurrentStage(out string label, out double deltaV)
        {
            label = string.Empty;
            deltaV = double.NaN;
            System.Collections.Generic.IReadOnlyList<Spatium.Gameplay.Hud.HudStage> stages = _hud.Stages;
            for (int i = 0; i < stages.Count; i++)
            {
                if (stages[i].Current)
                {
                    label = stages[i].Label;
                    deltaV = stages[i].DeltaV;
                    return;
                }
            }
        }

        public bool PlanCorrection()
        {
            if (!_universe.TryGetActiveVehicle(out IVehicleReader vehicle))
            {
                return false;
            }

            double now = _universe.Time;
            ReturnProposal p = _mcc.Correct(vehicle.ReferenceBody, vehicle.State, now, now + _search.CorrectionAfter);
            if (p.Found)
            {
                Place(p);
            }

            return p.Found;
        }

        public bool PlanFreeReturn(BodyId target) => _outbound.PlanFreeReturn(target);

        void Place(in ReturnProposal p)
        {
            PlanEditResult added = _planning.AddNode(p.NodeTime);
            if (!added.Applied)
            {
                return;
            }

            _planning.SetComponents(added.NodeId, p.Prograde, p.Normal, p.Radial);
            _planning.SelectNode(added.NodeId);
        }
    }
}
