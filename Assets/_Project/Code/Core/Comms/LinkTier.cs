namespace Spatium.Core.Comms
{
    /// <summary>
    /// The link's tier (M6 brief §3: tiers only, nothing gated on HIGH): none, LOW (≥ 40 dB-Hz), HIGH (≥ 1 Mbit/s), or the pad's umbilical
    /// until lift-off (UX living-vehicle §17.3).
    /// </summary>
    public enum LinkTier
    {
        None = 0,
        Low = 1,
        High = 2,
        Umbilical = 3,
    }
}
