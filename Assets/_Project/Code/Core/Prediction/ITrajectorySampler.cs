using Spatium.Core.Bodies;
using Spatium.Core.Math;

namespace Spatium.Core.Prediction
{
    /// <summary>
    /// Turns patches into points for drawing (allocation-free: the caller owns every buffer). Points are spaced evenly in
    /// eccentric/hyperbolic anomaly so curvature is resolved near periapsis; a closed patch is sampled over one revolution.
    /// </summary>
    public interface ITrajectorySampler
    {
        /// <summary>
        /// Fills <paramref name="destination"/>[0 .. <paramref name="count"/>) with BCI positions along
        /// <paramref name="patch"/> in its own body's frame, first at the start and last at the end.
        /// </summary>
        void Sample(TrajectoryPatch patch, Vector3d[] destination, int count);

        /// <summary>
        /// As <see cref="Sample"/>, re-expressed in <paramref name="frameBody"/>'s BCI frame <b>at each point's own time</b>: the
        /// path as seen from that body (a lunar flyby drawn in the Earth's frame is the honest kinked loop, UX §3.3).
        /// </summary>
        void SampleInFrame(TrajectoryPatch patch, BodyId frameBody, Vector3d[] destination, int count);

        /// <summary>
        /// As <see cref="Sample"/>, offset by the patch body's position relative to <paramref name="frameBody"/> at one
        /// <paramref name="frameEpoch"/> (the conic drawn rigidly about where its body is then — e.g. at SOI entry, beside the
        /// target ghost).
        /// </summary>
        void SampleInFrameAt(TrajectoryPatch patch, BodyId frameBody, double frameEpoch, Vector3d[] destination, int count);

        /// <summary>
        /// The vehicle on <paramref name="prediction"/> at <paramref name="time"/>, also in <paramref name="frameBody"/>'s frame
        /// (UX §12 <c>trajectory_sample(t, frame_body)</c>). False outside the prediction.
        /// </summary>
        bool TrySampleAt(TrajectoryPrediction prediction, double time, BodyId frameBody, out TrajectoryPoint point);

        /// <summary>
        /// The instants of the points <see cref="Sample"/> (and its frame variants) write for the same <paramref name="count"/>:
        /// <paramref name="destination"/>[k] is the time of point k, s since J2000 — what the map needs to turn a picked point
        /// into a time (hover card, node placement).
        /// </summary>
        void SampleTimes(TrajectoryPatch patch, double[] destination, int count);
    }
}
