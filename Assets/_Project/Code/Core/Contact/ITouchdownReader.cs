using Spatium.Core.Vehicles;

namespace Spatium.Core.Contact
{
    /// <summary>
    /// Ground contact read-only (UX §12 "Legs / contact"): the loaded contact points of the last evaluated step (per leg: load,
    /// stroke, bottomed), whether a touchdown is in progress, and the last finished touchdown's report. The HUD's LEGS glyphs,
    /// CONTACT light and touchdown advisory read it; nothing is recomputed here. Allocation-free.
    /// </summary>
    public interface ITouchdownReader
    {
        /// <summary>The vehicle's ground contact; false if no such vehicle exists. Live: read it each frame, don't keep it.</summary>
        bool TryGetContact(VehicleId vehicle, out IGroundContactReader contact);

        /// <summary>The vehicle's last finished touchdown; false if none (or no such vehicle).</summary>
        bool TryGetLastTouchdown(VehicleId vehicle, out TouchdownReport report);
    }
}
