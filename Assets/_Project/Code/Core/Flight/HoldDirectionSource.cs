using Spatium.Core.Math;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Flight
{
    /// <summary>The direction the pilot (or the manoeuvre node) supplied in <see cref="ControlInput.HoldDirection"/>.</summary>
    public sealed class HoldDirectionSource : IDirectionSource
    {
        public Vector3d Direction(VehicleState vehicle, in ControlInput input) => input.HoldDirection.Normalized;
    }
}
