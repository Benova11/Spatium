using Spatium.Core.Vehicles;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// The entry instruments' read-outs (UX §9.2, §17 <c>entry.*</c>: g, flux, heat load, ablator, shield and part temperatures,
    /// bank and bank command, γ, lift direction). Pure queries over the current state; the HUD and the later ENTRY program read them.
    /// </summary>
    public interface IEntryReadouts
    {
        /// <summary>The read-outs of <paramref name="vehicle"/>; false if no such vehicle exists.</summary>
        bool TryGet(VehicleId vehicle, out EntryReadout readout);
    }
}
