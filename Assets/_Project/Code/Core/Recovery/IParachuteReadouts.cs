using Spatium.Core.Vehicles;

namespace Spatium.Core.Recovery
{
    /// <summary>
    /// The parachute read-outs (UX §10.1, §17 <c>chutes[]</c>, <c>chutes.armed</c>, <c>.auto_alts_m</c>): per set its state, load,
    /// fill and deploy envelope, in deployment order. Pure queries over the current state; allocation-free (caller-owned buffer).
    /// </summary>
    public interface IParachuteReadouts
    {
        /// <summary>
        /// Fills <paramref name="into"/> with <paramref name="vehicle"/>'s sets in deployment order (as many as fit) and returns how
        /// many it has; <paramref name="armed"/> is its barometric switch. 0 when it has none or does not exist.
        /// </summary>
        int Read(VehicleId vehicle, ParachuteSetReadout[] into, out bool armed);
    }
}
