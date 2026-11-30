using System;
using Spatium.Company.Random;

namespace Spatium.Company.Flight.StandIn
{
    /// <summary>
    /// The stand-in <see cref="IFlightEstimator"/>: the paper game's rocket equation (<c>perf</c>, <c>maxPayload</c>, <c>safePayload</c>,
    /// <c>shortfallChance</c>). Kilograms at the contract, tonnes inside. It "proves" every destination (<see cref="EstimateProofSource"/>
    /// reports the estimate as the proof), so a paper year plays on records exactly as it played on the estimate.
    /// </summary>
    public sealed class PaperFlightEstimator : IFlightEstimator
    {
        const double KgPerT = 1000.0;

        readonly IPaperRocketModel _model;
        readonly PaperRocketTunables _tunables;
        readonly IKeyedRandom _random;

        public PaperFlightEstimator(IPaperRocketModel model, PaperRocketTunables tunables, IKeyedRandom random)
        {
            _model = model ?? throw new ArgumentNullException(nameof(model));
            _tunables = tunables ?? throw new ArgumentNullException(nameof(tunables));
            _random = random ?? throw new ArgumentNullException(nameof(random));
        }

        /// <summary>The paper rocket's data is fixed in code: one identity.</summary>
        public string ModelId => "paper-1";

        public bool Proves(string destinationId) => true;

        /// <summary>The paper rocket builds any sheet in the scenario's ranges.</summary>
        public string BuildProblem(FlightSheet sheet) => string.Empty;

        public FlightEstimate Estimate(FlightSheet sheet, string destinationId, double payloadKg)
        {
            var p = _model.Perform(sheet, payloadKg / KgPerT, destinationId, PaperDispersion.Nominal);
            return new FlightEstimate(p.MarginMs, p.ReserveFraction, p.LiftoffThrustToWeight, _tunables.LiftoffFloor, p.UpperThrustToWeight);
        }

        public double MaxPayloadKg(FlightSheet sheet, string destinationId) => _model.MaxPayloadT(sheet, destinationId) * KgPerT;

        public double PayloadWithMarginKg(FlightSheet sheet, string destinationId, double speedToSpareMs) =>
            _model.PayloadWithMarginT(sheet, destinationId, speedToSpareMs) * KgPerT;

        public double ShortfallChance(FlightSheet sheet, string destinationId, double payloadKg, double neededSpeedToSpareMs)
        {
            // The paper's quick estimate: a fixed sample, so the read-out does not flicker between calls.
            var r = _random.Sequence(_tunables.ShortfallSampleSeed);
            var payloadT = payloadKg / KgPerT;
            var fails = 0;
            for (var i = 0; i < _tunables.ShortfallSamples; i++)
            {
                var d = _model.DrawDispersion(r);
                if (_model.Perform(sheet, payloadT, destinationId, d).MarginMs < neededSpeedToSpareMs)
                    fails++;
            }
            return (double)fails / _tunables.ShortfallSamples;
        }
    }

    /// <summary>The stand-in <see cref="IDesignCostInputs"/>: propellant per tank step and the (invented) tank lengths of the paper rocket.</summary>
    public sealed class PaperDesignCostInputs : IDesignCostInputs
    {
        readonly PaperRocketTunables _tunables;

        public PaperDesignCostInputs(PaperRocketTunables tunables)
        {
            _tunables = tunables ?? throw new ArgumentNullException(nameof(tunables));
        }

        public DesignBill Bill(FlightSheet sheet)
        {
            var engines = new System.Collections.Generic.List<EngineTally>();
            var stages = new StageTanks[sheet.Stages.Count];
            for (var i = 0; i < sheet.Stages.Count; i++)
            {
                var s = sheet.Stages[i];
                var st = _tunables.Stages[i];
                stages[i] = new StageTanks(s.TankSteps * st.PropellantPerStepT * 1000.0, st.BaseLengthM + st.LengthPerStepM * s.TankSteps, 0);
                var found = -1;
                for (var k = 0; k < engines.Count; k++)
                    if (engines[k].EngineId == s.EngineId)
                        found = k;
                if (found < 0)
                    engines.Add(new EngineTally(s.EngineId, s.EngineCount));
                else
                    engines[found] = new EngineTally(s.EngineId, engines[found].Count + s.EngineCount);
            }
            return new DesignBill(engines, stages, sheet.FairingId);
        }
    }
}
