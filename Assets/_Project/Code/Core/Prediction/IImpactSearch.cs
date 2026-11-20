using Spatium.Core.Bodies;
using Spatium.Core.Orbits;

namespace Spatium.Core.Prediction
{
    /// <summary>
    /// Where a coasting arc meets the terrain (brief §C "Impact on an airless body", Finding 3) — never the bare reference
    /// radius. First against R + <c>ITerrainModel.MaxHeightInBand</c> over the latitude band the orbit covers (analytic time
    /// to radius); then along the arc below that radius, terrain samples every
    /// <see cref="PredictionSettings.TerrainSampleSpacing"/> of track until r − (R + h(lat, lon)) changes sign, refined by a
    /// bracketing root finder (Illinois regula falsi, brief §C "bisection/Brent") to the tolerance. An arc that passes under
    /// the band's top without touching the ground does not impact.
    /// (`sprint4/t3-terrain-contact` replaces the terrain model; this search only uses <c>HeightAt</c> and <c>MaxHeightInBand</c>.)
    /// </summary>
    public interface IImpactSearch
    {
        /// <summary>
        /// The first time in [<paramref name="time"/>, time + <paramref name="horizon"/>] at which the conic through
        /// <paramref name="state"/> (in <paramref name="body"/>'s frame) meets the ground. False when it does not.
        /// </summary>
        bool TryFind(BodyId body, StateVector state, double time, double horizon, double timeTolerance, out double impactTime);
    }
}
