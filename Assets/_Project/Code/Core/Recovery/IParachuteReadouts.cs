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

        /// <summary>True when any of <paramref name="vehicle"/>'s sets is out of its pack (deploying, open or torn); the one home of that check (S5 T9).</summary>
        bool AnyOut(VehicleId vehicle);

        /// <summary>
        /// Under canopy: seconds for <paramref name="vehicle"/> to fall <paramref name="height"/> m to the ground at the open sets' equilibrium
        /// descent rate (<see cref="ParachuteDescent"/>, their full drag area, the air from here to the ground); NaN with no set open or no air.
        /// </summary>
        double TimeToGround(VehicleId vehicle, double height);
    }
}
