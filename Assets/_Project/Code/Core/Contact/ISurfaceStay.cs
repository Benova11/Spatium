using Spatium.Core.Vehicles;

namespace Spatium.Core.Contact
{
    /// <summary>The one home of a landed vehicle's stay read-out (UX return-and-entry §5.1). Pure query over the state now; main thread.</summary>
    public interface ISurfaceStay
    {
        /// <summary>The stay of <paramref name="vehicle"/>; false when it is not landed (or unknown).</summary>
        bool TryGet(VehicleId vehicle, out SurfaceStayReadout stay);
    }
}
