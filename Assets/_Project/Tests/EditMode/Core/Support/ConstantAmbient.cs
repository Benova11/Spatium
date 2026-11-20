using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Propulsion;

namespace Spatium.Tests.EditMode.Core.Support
{
    /// <summary>Test double: the same ambient pressure everywhere.</summary>
    public sealed class ConstantAmbient : IAmbientConditions
    {
        readonly double _pressure;

        public ConstantAmbient(double pressure)
        {
            _pressure = pressure;
        }

        public double PressureAt(BodyId referenceBody, Vector3d position, double time) => _pressure;
    }
}
