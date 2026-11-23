using Spatium.Core.Vehicles;

namespace Spatium.Core.VehicleSystems
{
    /// <summary>
    /// The path a vehicle follows over an advance from <c>time</c>: the coasting conic of the gravity model from its state now, or, for
    /// a held vehicle (pad, landed, afloat), its anchor turning with its body. In a fixed step under thrust the conic is off by ½aΔt²
    /// (millimetres over 0.02 s): nothing the shadow or link times feel.
    /// </summary>
    public interface IVehiclePaths
    {
        /// <summary>The path from <paramref name="time"/>; valid until the next call.</summary>
        IVehiclePath For(VehicleState vehicle, double time);
    }
}
