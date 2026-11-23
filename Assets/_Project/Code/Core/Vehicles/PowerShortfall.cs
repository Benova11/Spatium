namespace Spatium.Core.Vehicles
{
    /// <summary>Why the battery ran down (UX living-vehicle §6.4 bus causes; judged when the bus fails).</summary>
    public enum PowerShortfall
    {
        None = 0,

        /// <summary>The vehicle has solar wings but none was deployed.</summary>
        WingsStowed = 1,

        /// <summary>Wings deployed but the Sun along their booms (sin ψ &lt; 0.5) or in shadow.</summary>
        WingsEdgeOn = 2,

        /// <summary>Wings working, the load above what they give.</summary>
        LoadAboveGeneration = 3,

        /// <summary>No wings on the vehicle: on its battery alone (the capsule after separation).</summary>
        BatteryAlone = 4,
    }
}
