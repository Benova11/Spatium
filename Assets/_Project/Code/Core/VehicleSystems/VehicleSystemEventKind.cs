namespace Spatium.Core.VehicleSystems
{
    /// <summary>
    /// A vehicle-system fact (M6 brief §1–§5; UX living-vehicle §5, §7): a stable id the UI words from its own table. Whether one stops
    /// warp, and with which leads, is <see cref="SystemEventTable"/>'s (one table).
    /// </summary>
    public enum VehicleSystemEventKind
    {
        None = 0,

        // Power.
        /// <summary>Into a body's shadow (informational). Body the occulting body.</summary>
        EclipseEntered = 1,

        /// <summary>Out of shadow (informational).</summary>
        EclipseExited = 2,

        /// <summary>The bus dropped at the floor. Value the state of charge; Cause the <c>PowerShortfall</c> (int).</summary>
        BusDead = 3,

        /// <summary>A dead bus restarted at the restart level. Value the state of charge.</summary>
        BusRestored = 4,

        /// <summary>
        /// Sunlit with the wings out, but the load above what they give because the Sun is along their booms (sin ψ under the edge-on level):
        /// informational (no warp stop of its own — the bus's death keeps its 24 h and 1 h leads). Value the best sin ψ.
        /// </summary>
        WingsEdgeOn = 5,

        // Life support.
        /// <summary>Cabin CO₂ rose through a warning level. Value the level, Pa.</summary>
        CarbonDioxideLevel = 10,

        /// <summary>CO₂ removal stopped (bus dead or LiOH out). Cause 0 bus, 1 LiOH.</summary>
        CarbonDioxideRemovalStopped = 11,

        /// <summary>Cabin O₂ fell to the impaired level. Value the level, Pa.</summary>
        CabinOxygenLow = 12,

        /// <summary>The crew is impaired. Cause the <c>CrewLossCause</c> it would become (int).</summary>
        CrewImpaired = 13,

        /// <summary>The crew is lost (incapacitated): the mission ends. Cause the <c>CrewLossCause</c> (int).</summary>
        CrewLost = 14,

        /// <summary>The oxygen supply is empty (every store).</summary>
        OxygenSupplyExhausted = 15,

        /// <summary>The water is gone.</summary>
        WaterExhausted = 16,

        /// <summary>The food is gone (no consequence within a slice mission).</summary>
        FoodExhausted = 17,

        /// <summary>The LiOH is gone: CO₂ removal stops.</summary>
        LithiumHydroxideExhausted = 18,

        /// <summary>A reserve store opened (the service's ran out). Part the reserve's part.</summary>
        ReserveOpened = 19,

        // Attitude propellant.
        /// <summary>An RCS host fell to a warning fraction. Part the host; Value the fraction (0.25, 0.10).</summary>
        RcsLow = 30,

        /// <summary>An RCS host is empty: its thrusters are inert. Part the host.</summary>
        RcsEmpty = 31,

        // Comms.
        /// <summary>Loss of signal (informational). Body the occulting body, or none when no station is in view.</summary>
        SignalLost = 40,

        /// <summary>Signal acquired (informational). Value the tier (int).</summary>
        SignalAcquired = 41,

        // Appendages.
        /// <summary>A solar wing or antenna was torn off above its load limit. Part the lost part; Value the sensed acceleration, m/s²; Cause its <c>AppendageKind</c>.</summary>
        AppendageLost = 50,

        /// <summary>A forecast lead: <c>Subject</c> happens in <c>Value</c> s (warp stops here).</summary>
        ConsequenceAhead = 60,
    }
}
