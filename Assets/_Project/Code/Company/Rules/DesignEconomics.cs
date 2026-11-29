using System;
using System.Collections.Generic;
using Spatium.Company.Definitions;
using Spatium.Company.Flight;
using Spatium.Company.State;

namespace Spatium.Company.Rules
{
    /// <summary>The company's sheet as the flight contract's plain record (booster first).</summary>
    public interface ISheetMapper
    {
        FlightSheet ToFlight(DesignSheet sheet);
    }

    public sealed class SheetMapper : ISheetMapper
    {
        public FlightSheet ToFlight(DesignSheet sheet) => new FlightSheet(
            new[]
            {
                new StageSheet(sheet.Booster.EngineId, sheet.Booster.EngineCount, sheet.Booster.TankSteps),
                new StageSheet(sheet.Upper.EngineId, sheet.Upper.EngineCount, sheet.Upper.TankSteps),
            },
            sheet.FairingId);
    }

    /// <summary>What one rocket of a design costs to build and fly, M.</summary>
    public sealed class FlightCostBreakdown
    {
        public FlightCostBreakdown(double enginesM, IReadOnlyList<KeyValuePair<string, double>> byEngine, double tanksM, double fairingM, double fixedM)
        {
            EnginesM = enginesM;
            ByEngine = byEngine;
            TanksM = tanksM;
            FairingM = fairingM;
            FixedM = fixedM;
        }

        public double TotalM => EnginesM + TanksM + FairingM + FixedM;
        public double EnginesM { get; }
        public IReadOnlyList<KeyValuePair<string, double>> ByEngine { get; }
        public double TanksM { get; }
        public double FairingM { get; }
        public double FixedM { get; }
    }

    /// <summary>Prices a sheet: engines on their lines' learning curves, tanks per kg of propellant, the nose cover, a fixed cost per flight.</summary>
    public interface IFlightCostModel
    {
        FlightCostBreakdown Cost(CompanyState state, DesignSheet sheet);

        /// <summary>Price per kg delivered to a destination at full load, in k$/kg (= M per tonne); null when it cannot carry 10 kg there.</summary>
        double? CostPerKg(CompanyState state, DesignSheet sheet, string destinationId);
    }

    public sealed class FlightCostModel : IFlightCostModel
    {
        const double MinimumPayloadKg = 10;

        readonly ScenarioDefinition _scenario;
        readonly IDesignCostInputs _inputs;
        readonly IEngineLinesQuery _engines;
        readonly ISheetMapper _mapper;
        readonly IDesignPerformance _performance;

        public FlightCostModel(ScenarioDefinition scenario, IDesignCostInputs inputs, IEngineLinesQuery engines, ISheetMapper mapper, IDesignPerformance performance)
        {
            _scenario = scenario ?? throw new ArgumentNullException(nameof(scenario));
            _inputs = inputs ?? throw new ArgumentNullException(nameof(inputs));
            _engines = engines ?? throw new ArgumentNullException(nameof(engines));
            _mapper = mapper ?? throw new ArgumentNullException(nameof(mapper));
            _performance = performance ?? throw new ArgumentNullException(nameof(performance));
        }

        public FlightCostBreakdown Cost(CompanyState state, DesignSheet sheet)
        {
            var bill = _inputs.Bill(_mapper.ToFlight(sheet));
            var byEngine = new List<KeyValuePair<string, double>>(bill.Engines.Count);
            double engines = 0;
            foreach (var tally in bill.Engines)
            {
                var v = _engines.CostOfUnitsM(tally.EngineId, state.EngineLine(tally.EngineId).UnitsBuilt, tally.Count);
                byEngine.Add(new KeyValuePair<string, double>(tally.EngineId, v));
                engines += v;
            }
            var tankRates = _scenario.Tunables.Economy.TankCostMPerKgByStage;
            double tanks = 0;
            for (var i = 0; i < bill.Stages.Count; i++)
                tanks += bill.Stages[i].PropellantKg * tankRates[i];
            return new FlightCostBreakdown(engines, byEngine, tanks, _scenario.Fairing(sheet.FairingId).CostM, _scenario.Tunables.Economy.FixedPerFlightM);
        }

        public double? CostPerKg(CompanyState state, DesignSheet sheet, string destinationId)
        {
            var kg = _performance.MaxPayloadKg(state, _mapper.ToFlight(sheet), destinationId);
            if (kg <= MinimumPayloadKg)
                return null;
            return Cost(state, sheet).TotalM / (kg / 1000.0);
        }
    }
}
