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

        /// <summary>
        /// Lifting entry (<see cref="EntryAttitude"/>): heat shield into the air-relative flow, the aerodynamic trim sets the angle of
        /// attack, the controller rolls the lift vector to <see cref="ControlInput.BankAngle"/> and damps rates.
        /// </summary>
        Entry,

        /// <summary>
        /// Entry spin (<see cref="EntrySpinAttitude"/>; S5 T9 review A2): the vehicle rolled about its own axis at
        /// <see cref="ControlInput.RollRate"/>, the other axes' rates damped and the angle of attack left to the trim, so the lift
        /// turns round and averages out (the ENTRY program's SPIN mode).
        /// </summary>
        EntrySpin,
    }
}
