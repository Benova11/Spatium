using Spatium.Core.Vehicles;

namespace Spatium.Core.Contact
{
    /// <summary>
    /// The one home of the landing read-outs (rules §9; brief §D, UX §12 "Surface"): radar altitude, surface speeds, time to
    /// impact and the speed at impact, the full-thrust stop, hover throttle and time, the tilt, the static tip margin and tip limit, the
    /// surface heading. Pure queries over the current state; the
    /// HUD and the descent program read them, never recompute them.
    /// </summary>
    public interface ISurfaceReadouts
    {
        /// <summary>
        /// The read-outs of <paramref name="vehicle"/>, assuming its engines take <paramref name="spoolTime"/> to reach full thrust
        /// (s; the caller's ignition allowance); false if no such vehicle exists.
        /// </summary>
        bool TryGet(VehicleId vehicle, double spoolTime, out SurfaceReadout readout);
    }
}
