using Spatium.Core.Vehicles;

namespace Spatium.Gameplay.Hud
{
    /// <summary>
    /// The HUD's seam onto the structural model (ADR-0018; spec §2.7 load margin): per vehicle, the worst connection's
    /// utilisation, where it is, its governing load component and the flight peak. <see cref="StructuralReadout"/> adapts
    /// Core's structure reader to it. Read once per frame by the HUD model; implementations must not allocate per call.
    /// </summary>
    public interface IStructuralReadout
    {
        /// <summary>The vehicle's loads now; false when no structural model covers it (the HUD shows <c>—</c>).</summary>
        bool TryRead(VehicleId vehicle, out StructuralReading reading);
    }
}
