using System;
using System.Globalization;

namespace Spatium.Company.Flight.StandIn
{
    /// <summary>
    /// The stand-in <see cref="IProofSource"/>: it flies nothing and reports the instant estimate as the proof — the payload the estimator
    /// gives, the estimate's margin at it as the reserve, no program. A record it fills agrees with the estimate exactly, so a year played
    /// on records with it is the year played on the estimator alone (the paper game, seed for seed).
    /// </summary>
    public sealed class EstimateProofSource : IProofSource
    {
        readonly IFlightEstimator _estimator;

        public EstimateProofSource(IFlightEstimator estimator)
        {
            _estimator = estimator ?? throw new ArgumentNullException(nameof(estimator));
        }

        public ProofReport Prove(FlightSheet sheet, string destinationId, string fingerprint)
        {
            var kg = _estimator.MaxPayloadKg(sheet, destinationId);
            var at = _estimator.Estimate(sheet, destinationId, kg);
            if (kg > 0)
                return new ProofReport(fingerprint, destinationId, true, kg, kg, at.SpeedToSpareMs, at.ReserveFraction, 0, ProofProgramSettings.None, ProofVerdict.Flies, 0);
            // With nothing aboard: it does not clear the lift-off floor, or it is short of the speed by the estimate's own figure.
            var shortBy = double.IsInfinity(at.SpeedToSpareMs) ? 0 : Math.Max(0, -at.SpeedToSpareMs);
            var verdict = !at.ClearsLiftoffFloor
                ? new ProofVerdict(ProofVerdictKind.DoesNotLiftOff, 0, at.LiftoffThrustToWeight, 1, sheet.Stages.Count, string.Empty)
                : new ProofVerdict(ProofVerdictKind.NotEnoughSpeed, shortBy, 0, 0, sheet.Stages.Count, string.Empty);
            return new ProofReport(fingerprint, destinationId, false, 0, 0, Math.Min(0, at.SpeedToSpareMs), Math.Min(0, at.ReserveFraction), 0,
                ProofProgramSettings.None, verdict, 0);
        }
    }
}
