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
                return new ProofReport(fingerprint, destinationId, true, kg, kg, at.SpeedToSpareMs, at.ReserveFraction, 0, ProofProgramSettings.None, string.Empty, 0);
            var reason = !at.ClearsLiftoffFloor
                ? "lift-off thrust-to-weight " + at.LiftoffThrustToWeight.ToString("0.00", CultureInfo.InvariantCulture) + " is below the floor"
                : "not enough push: " + Math.Floor(-at.SpeedToSpareMs + 0.5).ToString(CultureInfo.InvariantCulture) + " m/s short with nothing aboard";
            return new ProofReport(fingerprint, destinationId, false, 0, 0, Math.Min(0, at.SpeedToSpareMs), Math.Min(0, at.ReserveFraction), 0,
                ProofProgramSettings.None, reason, 0);
        }
    }
}
