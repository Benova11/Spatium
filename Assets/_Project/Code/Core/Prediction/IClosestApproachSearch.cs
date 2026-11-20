using Spatium.Core.Bodies;
using Spatium.Core.Orbits;

namespace Spatium.Core.Prediction
{
    /// <summary>
    /// Closest approach to a body along a coasting arc (brief §C "Root finding"): a scan of the range rate
    /// ḋ = (Δr·Δv)/|Δr| at 1/<see cref="PredictionSettings.ScanStepsPerOrbit"/> of the shorter of the vehicle's and the
    /// target's orbital time scales, each sign change (−→+) refined by bisection on ḋ = 0 to the tolerance; the smallest of
    /// those minima and the arc's two ends is the answer. At most <see cref="PredictionSettings.MaxScanSamples"/> samples.
    /// </summary>
    public interface IClosestApproachSearch
    {
        /// <summary>
        /// The closest approach of the conic through <paramref name="state"/> (in <paramref name="referenceBody"/>'s frame at
        /// <paramref name="time"/>) to <paramref name="target"/> over [time, time + <paramref name="duration"/>]. False when the
        /// target is the reference body itself, unknown, or the arc is empty.
        /// </summary>
        bool TryFind(BodyId referenceBody, StateVector state, double time, double duration, BodyId target, double timeTolerance, out ClosestApproach approach);
    }
}
