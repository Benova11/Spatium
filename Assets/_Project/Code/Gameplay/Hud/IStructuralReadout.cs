using Spatium.Core.Vehicles;

namespace Spatium.Gameplay.Hud
{
    /// <summary>
    /// The HUD's seam onto the structural model (ADR-0018; spec §2.7 load margin): per vehicle, the worst connection's
    /// utilisation, where it is, its governing load component and the flight peak. An adapter over Core's structure reader
    /// implements it; until that lands <see cref="NullStructuralReadout"/> reports nothing and the HUD shows <c>—</c>.
    /// Read once per frame by the HUD model; implementations must not allocate per call.
    /// </summary>
    public interface IStructuralReadout
    {
        /// <summary>The vehicle's loads now; false when no structural model covers it (the HUD shows <c>—</c>).</summary>
        bool TryRead(VehicleId vehicle, out StructuralReading reading);
    }
}
