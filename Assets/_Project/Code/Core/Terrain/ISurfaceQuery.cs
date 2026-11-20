using Spatium.Core.Bodies;
using Spatium.Core.Math;

namespace Spatium.Core.Terrain
{
    /// <summary>
    /// Geometric questions about a body's ground at an instant, in its BCI frame (the ground turns with the body: the time
    /// fixes where it is). Read-outs and the impact predictor use these instead of the reference sphere (brief §C Finding 3, §E).
    /// </summary>
    public interface ISurfaceQuery
    {
        /// <summary>
        /// Height of the BCI point <paramref name="bciPosition"/> above the ground directly below it (along the local vertical,
        /// the radial direction) at <paramref name="time"/>: r − (R + h(φ, λ)), m; negative below the ground.
        /// </summary>
        double AltitudeAboveGround(BodyId body, Vector3d bciPosition, double time);

        /// <summary>
        /// The first place the straight segment <paramref name="from"/> → <paramref name="to"/> (BCI, both at
        /// <paramref name="time"/>) meets the ground, as the fraction of the way along it (0…1); false if it stays above.
        /// Found by marching at ≤ <see cref="SurfaceQuery.MarchStep"/> and bisecting the first sign change, so ground features
        /// narrower than the march step can be stepped over.
        /// </summary>
        bool TryIntersect(BodyId body, Vector3d from, Vector3d to, double time, out double fraction);
    }
}
