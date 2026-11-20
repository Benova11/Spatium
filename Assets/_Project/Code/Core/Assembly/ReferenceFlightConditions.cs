using Spatium.Core.Aerodynamics;
using Spatium.Core.Bodies;
using Spatium.Core.Math;

namespace Spatium.Core.Assembly
{
    /// <summary>The reference <see cref="IReferenceFlightConditions"/> (vacuum until set).</summary>
    public sealed class ReferenceFlightConditions : IReferenceFlightConditions
    {
        FlightConditions _conditions;

        public void Set(in FlightConditions conditions)
        {
            _conditions = conditions;
        }

        public FlightConditions For(BodyId body, Vector3d position, Vector3d velocity, QuaternionD attitude) => _conditions;
    }
}
