using System;
using Spatium.Company.Definitions;
using Spatium.Company.State;

namespace Spatium.Company.Rules
{
    /// <summary>Starts a company year from a seed (paper <c>newGame</c>), then flies the scenario's opening flights.</summary>
    public interface INewGame
    {
        CompanyState Create(string seed, CompanyIdentity identity);
    }

    public sealed class NewGame : INewGame
    {
        readonly ScenarioDefinition _scenario;
        readonly IFlightCostModel _cost;
        readonly INewsWire _news;
        readonly IFlightOperations _flights;
        readonly ILookahead _lookahead;
        readonly IProofRequests _proofs;

        public NewGame(ScenarioDefinition scenario, IFlightCostModel cost, INewsWire news, IFlightOperations flights, ILookahead lookahead, IProofRequests proofs)
        {
            _proofs = proofs ?? throw new ArgumentNullException(nameof(proofs));
            _scenario = scenario ?? throw new ArgumentNullException(nameof(scenario));
            _cost = cost ?? throw new ArgumentNullException(nameof(cost));
            _news = news ?? throw new ArgumentNullException(nameof(news));
            _flights = flights ?? throw new ArgumentNullException(nameof(flights));
            _lookahead = lookahead ?? throw new ArgumentNullException(nameof(lookahead));
        }

        public CompanyState Create(string seed, CompanyIdentity identity)
        {
            var t = _scenario.Tunables;
            var start = _scenario.StartingDesign;
            var s = new CompanyState
            {
                ScenarioId = _scenario.Id, Seed = seed ?? string.Empty, CashM = t.Economy.StartCashM, NextDesignNumber = 2,
                Identity = new CompanyIdentity
                {
                    Name = string.IsNullOrEmpty(identity?.Name) ? _scenario.Names.CompanyDefault : identity.Name, Colour = identity?.Colour ?? string.Empty,
                    Mark = identity?.Mark ?? string.Empty,
                },
            };
            foreach (var e in _scenario.Engines)
                s.Engines.Add(new EngineLineState { EngineId = e.Id, UnitsBuilt = e.UnitsBuiltAtStart, Qualified = e.QualifiedAtStart });
            s.Heritage.LongestBoosterTankSteps = start.Sheet.Booster.TankSteps;
            s.Heritage.LongestUpperTankSteps = start.Sheet.Upper.TankSteps;
            foreach (var id in new[] { start.Sheet.Booster.EngineId, start.Sheet.Upper.EngineId })
                if (!s.Heritage.FlownEngines.Contains(id))
                    s.Heritage.FlownEngines.Add(id);
            s.Heritage.BoosterClusters.Add(new EngineArrangement { EngineId = start.Sheet.Booster.EngineId, Count = start.Sheet.Booster.EngineCount });
            s.Heritage.UpperArrangements.Add(new EngineArrangement { EngineId = start.Sheet.Upper.EngineId, Count = start.Sheet.Upper.EngineCount });
            foreach (var f in _scenario.Fairings)
                if (f.FlownAtStart)
                    s.Heritage.FlownFairings.Add(f.Id);
            s.Designs.Add(new DesignState { Id = "d1", Name = start.Name, Block = 1, Sheet = start.Sheet.Copy(), Proven = new System.Collections.Generic.List<string>(start.ProvenDestinations), Flights = start.FlightsBefore });
            // The first rocket's numbers are the instant estimate until its proofs are accepted (the proof service flies them as the year opens).
            _proofs.RequestFor(s, s.Designs[0]);
            s.Factory.RocketsReady = t.Factory.StartReady;
            s.Factory.Progress = t.Factory.StartProgress;
            foreach (var j in _scenario.Jobs)
                s.Jobs.Add(new JobState
                {
                    JobId = j.Id, Status = JobStatus.Hidden, PayM = j.PayM, BasePayM = j.PayM, DeadlineMonth = j.DeadlineMonth, RivalBidMonth = j.RivalBidMonth,
                });
            s.Rival.UpperStageFromMonth = _scenario.Rival.NewUpperStageMonth;
            s.StartCostPerKgLowOrbit = _cost.CostPerKg(s, s.Designs[0].Sheet, _scenario.Destinations[0].Id) ?? 0;

            _news.Say(s, 0, NewsSender.Rival, _scenario.Rival.Quotes.Opening);
            _news.Say(s, 0, NewsSender.You, OpeningLine());
            foreach (var j in s.Jobs)
                if (_scenario.Job(j.JobId).AppearMonth == 0)
                    j.Status = JobStatus.Open;
            foreach (var opening in _scenario.OpeningFlights)
                _flights.FlyOpening(s, opening);
            _lookahead.Scan(s);
            return s;
        }

        string OpeningLine()
        {
            var open = new System.Collections.Generic.List<string>();
            foreach (var j in _scenario.Jobs)
                if (j.AppearMonth == 0)
                    open.Add(j.Name.Split(' ')[0] + " (" + _scenario.Destination(j.DestinationId).Name.ToLowerInvariant() + ")");
            return open.Count + " jobs open: " + string.Join(", ", open) + ". " + _scenario.Names.RivalShortName + " bids on whatever is unsigned at its bid date.";
        }
    }
}
