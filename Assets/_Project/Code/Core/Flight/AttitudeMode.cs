namespace Spatium.Core.Flight
{
    /// <summary>What the attitude controller holds. Directions are in the reference body's BCI frame.</summary>
    public enum AttitudeMode
    {
        /// <summary>No hold: only the pilot's rotation input acts.</summary>
        Free,

        /// <summary>Hold the attitude captured on entering the mode (or on releasing the rotation input).</summary>
        StabilityAssist,

        Prograde,
        Retrograde,
        Normal,
        AntiNormal,
        RadialOut,
        RadialIn,

        /// <summary>Point along the manoeuvre burn vector, supplied in <see cref="ControlInput.HoldDirection"/>.</summary>
        Manoeuvre,

        /// <summary>Point along <see cref="ControlInput.HoldDirection"/>.</summary>
        HoldDirection,
    }
}
