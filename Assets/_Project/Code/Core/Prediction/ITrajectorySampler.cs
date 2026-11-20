using Spatium.Core.Math;

namespace Spatium.Core.Prediction
{
    /// <summary>Turns a patch into points for drawing.</summary>
    public interface ITrajectorySampler
    {
        /// <summary>
        /// Fills <paramref name="destination"/>[0 .. <paramref name="count"/>) with BCI positions along
        /// <paramref name="patch"/> (in its body's frame), first at the start and last at the end (at most one
        /// revolution), spaced evenly in eccentric/hyperbolic anomaly so curvature is resolved near periapsis.
        /// </summary>
        void Sample(TrajectoryPatch patch, Vector3d[] destination, int count);
    }
}
