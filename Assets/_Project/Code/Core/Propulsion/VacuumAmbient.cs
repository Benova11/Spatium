using Spatium.Core.Bodies;
using Spatium.Core.Math;

namespace Spatium.Core.Propulsion
{
    /// <summary>Vacuum everywhere (Null Object until the atmosphere lands).</summary>
    public sealed class VacuumAmbient : IAmbientConditions
    {
        public double PressureAt(BodyId referenceBody, Vector3d position, double time) => 0;
    }
}
