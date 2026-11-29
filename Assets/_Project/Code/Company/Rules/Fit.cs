using System;
using Spatium.Company.Definitions;
using Spatium.Company.Flight;
using Spatium.Company.State;

namespace Spatium.Company.Rules
{
    /// <summary>The fit line's states (UX spec §3, decision (f)).</summary>
    public enum FitState
    {
        /// <summary>Speed to spare at or above the safe margin.</summary>
        Fits = 0,

        /// <summary>0 ≤ speed to spare &lt; the safe margin.</summary>
        Marginal = 1,

        /// <summary>Short of the destination (or cannot leave the pad briskly enough to fly).</summary>
        CannotReach = 2,

        /// <summary>The nose cover is too small for the payload.</summary>
        WillNotFit = 3,
    }

    /// <summary>
    /// A fit line for (design, payload, destination): speed to spare in m/s first, spare tonnes second, the shortfall chance, the
    /// safe-margin tunable it was judged against, and whether the design has flown there (proven) or this is the estimate.
    /// </summary>
    public sealed class FitReadout
    {
        public FitReadout(FitState state, double speedToSpareMs, double spareKg, double shortfallChance, double safeMarginMs, bool proven, string neededFairingId)
        {
            State = state;
            SpeedToSpareMs = speedToSpareMs;
            SpareKg = spareKg;
            ShortfallChance = shortfallChance;
            SafeMarginMs = safeMarginMs;
            Proven = proven;
            NeededFairingId = neededFairingId ?? string.Empty;
        }

        public FitState State { get; }
        public double SpeedToSpareMs { get; }

        /// <summary>Payload it could add and keep the safe margin, kg (negative when already under it).</summary>
        public double SpareKg { get; }

        public double ShortfallChance { get; }
        public double SafeMarginMs { get; }
        public bool Proven { get; }

        /// <summary>For <see cref="FitState.WillNotFit"/>: the nose cover the payload needs.</summary>
        public string NeededFairingId { get; }
    }

    public interface IFitRules
    {
        FitReadout Fit(DesignState design, string destinationId, double payloadKg, string payloadFairingId);
    }

    public sealed class FitRules : IFitRules
    {
        readonly ScenarioDefinition _scenario;
        readonly IFlightProof _proof;
        readonly ISheetMapper _mapper;

        public FitRules(ScenarioDefinition scenario, IFlightProof proof, ISheetMapper mapper)
        {
            _scenario = scenario ?? throw new ArgumentNullException(nameof(scenario));
            _proof = proof ?? throw new ArgumentNullException(nameof(proof));
            _mapper = mapper ?? throw new ArgumentNullException(nameof(mapper));
        }

        public FitReadout Fit(DesignState design, string destinationId, double payloadKg, string payloadFairingId)
        {
            var margin = _scenario.Tunables.Fit.SafeMarginMs;
            var sheet = _mapper.ToFlight(design.Sheet);
            var est = _proof.Estimate(sheet, destinationId, payloadKg);
            var spare = _proof.PayloadWithMarginKg(sheet, destinationId, margin) - payloadKg;
            var proven = design.Proven.Contains(destinationId);
            var shortfall = _proof.ShortfallChance(sheet, destinationId, payloadKg);
            FitState state;
            if (Rank(design.Sheet.FairingId) < Rank(payloadFairingId))
                state = FitState.WillNotFit;
            else if (est.SpeedToSpareMs < 0 || !est.ClearsLiftoffFloor)
                state = FitState.CannotReach;
            else
                state = est.SpeedToSpareMs >= margin ? FitState.Fits : FitState.Marginal;
            return new FitReadout(state, est.SpeedToSpareMs, spare, shortfall, margin, proven, state == FitState.WillNotFit ? payloadFairingId : string.Empty);
        }

        int Rank(string fairingId)
        {
            for (var i = 0; i < _scenario.Fairings.Count; i++)
                if (_scenario.Fairings[i].Id == fairingId)
                    return i;
            return -1;
        }
    }
}
