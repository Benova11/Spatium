using Spatium.Core.Bodies;
using Spatium.Core.Math;

namespace Spatium.Core.Propulsion
{
    /// <summary>The surroundings an engine works against. The atmosphere milestone supplies the real one.</summary>
    public interface IAmbientConditions
    {
        /// <summary>Static ambient pressure, Pa, at a BCI position of <paramref name="referenceBody"/>.</summary>
        double PressureAt(BodyId referenceBody, Vector3d position, double time);
    }
}
