using Spatium.Core.Math;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Flight
{
    /// <summary>A direction (BCI) an attitude mode points the nose along; zero when undefined.</summary>
    public interface IDirectionSource
    {
        Vector3d Direction(VehicleState vehicle, in ControlInput input);
    }
}
