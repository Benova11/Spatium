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
    /// safe-margin tunable it was judged against, whether the design has flown there, and whether the numbers are a proof's or the estimate's.
    /// </summary>
    public sealed class FitReadout
    {
        public FitReadout(FitState state, double speedToSpareMs, double spareKg, double shortfallChance, double safeMarginMs, bool proven, string neededFairingId,
            PerformanceBasis basis)
        {
            Basis = basis;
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
        /// <summary>The design has flown there: the route is open.</summary>
        public bool Proven { get; }

        /// <summary>What the numbers rest on: the instant estimate (provisional or for good) or the simulation's proof.</summary>
        public PerformanceBasis Basis { get; }

        /// <summary>For <see cref="FitState.WillNotFit"/>: the nose cover the payload needs.</summary>
        public string NeededFairingId { get; }
    }

    public interface IFitRules
    {
        FitReadout Fit(CompanyState state, DesignState design, string destinationId, double payloadKg, string payloadFairingId);
    }

    public sealed class FitRules : IFitRules
    {
        readonly ScenarioDefinition _scenario;
        readonly IDesignPerformance _performance;
        readonly ISheetMapper _mapper;

        public FitRules(ScenarioDefinition scenario, IDesignPerformance performance, ISheetMapper mapper)
        {
            _scenario = scenario ?? throw new ArgumentNullException(nameof(scenario));
            _performance = performance ?? throw new ArgumentNullException(nameof(performance));
            _mapper = mapper ?? throw new ArgumentNullException(nameof(mapper));
        }

        public FitReadout Fit(CompanyState s, DesignState design, string destinationId, double payloadKg, string payloadFairingId)
        {
            var margin = _scenario.Tunables.Fit.SafeMarginMs;
            var sheet = _mapper.ToFlight(design.Sheet);
            var est = _performance.Estimate(s, sheet, destinationId, payloadKg);
            var spare = _performance.PayloadWithMarginKg(s, sheet, destinationId, margin) - payloadKg;
            var proven = design.Proven.Contains(destinationId);
            var shortfall = _performance.ShortfallChance(s, sheet, destinationId, payloadKg);
            var basis = _performance.Standing(s, sheet, destinationId).Basis;
            FitState state;
            if (Rank(design.Sheet.FairingId) < Rank(payloadFairingId))
                state = FitState.WillNotFit;
            else if (est.SpeedToSpareMs < 0 || !est.ClearsLiftoffFloor || basis == PerformanceBasis.Refused)
                state = FitState.CannotReach;
            else
                state = est.SpeedToSpareMs >= margin ? FitState.Fits : FitState.Marginal;
            return new FitReadout(state, est.SpeedToSpareMs, spare, shortfall, margin, proven, state == FitState.WillNotFit ? payloadFairingId : string.Empty, basis);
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
