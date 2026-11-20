using System.Collections.Generic;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Structure
{
    /// <summary>
    /// The one home for derived structural values (rules §9, ADR-0018): per vehicle, the load at every connection in the
    /// last step, the worst one (utilisation, governing component, which connection) and the flight's peak. Read-only;
    /// the HUD's load-margin bar and structural cautions read it, never recompute loads.
    /// </summary>
    public interface IStructureReader
    {
        /// <summary>The vehicle's structural readout; false if no such vehicle exists.</summary>
        bool TryGet(VehicleId vehicle, out StructureReadout readout);

        /// <summary>
        /// Every connection's load in the vehicle's last evaluated step, in part order (one per non-root part). Live: read
        /// it by index each frame, don't keep it. Empty when the vehicle does not exist or is not loaded
        /// (<see cref="StructureReadout.IsLoaded"/>).
        /// </summary>
        IReadOnlyList<ConnectionLoad> Connections(VehicleId vehicle);
    }
}
