namespace Spatium.Core.Vehicles
{
    /// <summary>
    /// Which supply a consumer draws first (M6 brief §2 draw order; UX living-vehicle §17.1). A primary store or thruster host is used
    /// first. A <see cref="Reserve"/> life-support store opens by itself once no primary store of its resource has any left; a reserve
    /// thruster host (the capsule's RCS) stays sealed while the vehicle carries any primary thruster — it opens at separation, never
    /// behind the player's back.
    /// </summary>
    public enum SupplyOrder
    {
        Primary = 0,
        Reserve = 1,
    }
}
