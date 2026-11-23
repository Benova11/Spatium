using Spatium.Core.Vehicles;

namespace Spatium.Core.Flight
{
    /// <summary>What the next stage request will do (UX return-and-entry §17 <c>staging.*</c>): the prompt's read model. Main thread.</summary>
    public interface IStagingReadout
    {
        /// <summary>
        /// The next request on <paramref name="vehicle"/> judged with its commanded throttle (thrust commanded: a pair) and the rules'
        /// state now; <see cref="StagingNext.None"/> for an unknown vehicle or none left.
        /// </summary>
        StagingNext Next(VehicleId vehicle);
    }
}
