using System;
using Spatium.Company.Definitions;
using Spatium.Company.Flight;
using Spatium.Company.State;

namespace Spatium.Company.Rules
{
    /// <summary>The record: flights flown, firsts claimed, the price-per-kg line.</summary>
    public interface IFlightRecords
    {
        /// <summary>Completes a record from its resolution, appends it and raises the flight's event.</summary>
        void Add(CompanyState state, FlightRecord record, FlightResolution resolution);

        /// <summary>Claims the first flight to a destination for a party, if nobody has it yet.</summary>
        void ClaimFirst(CompanyState state, string destinationId, Party by, string label);

        /// <summary>A sheet's price per kg to low orbit now (0 when it cannot reach it).</summary>
        double CostPerKgLowOrbit(CompanyState state, DesignSheet sheet);
    }

    public sealed class FlightRecords : IFlightRecords
    {
        readonly ScenarioDefinition _scenario;
        readonly IFlightCostModel _cost;
        readonly ICompanyEvents _events;

        public FlightRecords(ScenarioDefinition scenario, IFlightCostModel cost, ICompanyEvents events)
        {
            _scenario = scenario ?? throw new ArgumentNullException(nameof(scenario));
            _cost = cost ?? throw new ArgumentNullException(nameof(cost));
            _events = events ?? throw new ArgumentNullException(nameof(events));
        }

        public void Add(CompanyState state, FlightRecord r, FlightResolution res)
        {
            r.Succeeded = res.Succeeded;
            r.FailureKind = res.Failure.Kind;
            r.FailureBeat = res.Failure.Beat;
            r.FailurePart = res.Failure.Part;
            r.FailureCause = res.Failure.Cause;
            r.FailureEngineId = res.Failure.EngineId;
            r.FailureRiskKey = res.Failure.RiskKey;
            r.NominalSpeedToSpareMs = res.Nominal.SpeedToSpareMs;
            r.NominalReserveFraction = res.Nominal.ReserveFraction;
            r.LiftoffThrustToWeight = res.Nominal.LiftoffThrustToWeight;
            r.ActualSpeedToSpareMs = res.ActualSpeedToSpareMs;
            r.ActualReserveFraction = res.ActualReserveFraction;
            r.ReserveAfterLiftoff = res.ReserveForecastAfterLiftoff;
            r.ReserveAfterStaging = res.ReserveForecastAfterStaging;
            state.Flights.Add(r);
            var where = _scenario.Destination(r.DestinationId).Name.ToLowerInvariant();
            if (res.Succeeded)
                _events.RaiseOn(state, r.DayOfYear, r.First ? CompanyEventType.FlightSucceeded : CompanyEventType.RoutineLaunch,
                    "Flight " + r.Number + ": " + r.DesignName + " B" + r.Block + " reached " + where + ".", r.Number.ToString());
            else
                _events.RaiseOn(state, r.DayOfYear, CompanyEventType.FlightFailed,
                    "Flight " + r.Number + " lost: " + res.Failure.Part + ", " + res.Failure.Cause + ".", r.Number.ToString());
        }

        public void ClaimFirst(CompanyState state, string destinationId, Party by, string label)
        {
            if (state.FirstAt(destinationId) != null)
                return;
            state.Firsts.Add(new FirstRecord { DestinationId = destinationId, By = by, Month = state.Month, Label = label ?? string.Empty });
            var who = by == Party.You ? state.Identity.Name : _scenario.Names.RivalShortName;
            _events.Raise(state, by == Party.You ? CompanyEventType.FirstAchieved : CompanyEventType.RivalFirstAchieved, who + " reaches " + _scenario.Destination(destinationId).Name.ToLowerInvariant() + " first.", destinationId);
        }

        public double CostPerKgLowOrbit(CompanyState state, DesignSheet sheet) => _cost.CostPerKg(state, sheet, _scenario.Destinations[0].Id) ?? 0;
    }
}
