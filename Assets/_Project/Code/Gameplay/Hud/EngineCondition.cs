namespace Spatium.Gameplay.Hud
{
    /// <summary>What an engine (or a stage's engines, the worst of them) is doing, for the stage stack and the alerts.</summary>
    public enum EngineCondition
    {
        /// <summary>No engine.</summary>
        None,

        /// <summary>Not lit yet.</summary>
        Ready,

        /// <summary>Lit (running, possibly at zero throttle).</summary>
        Running,

        /// <summary>Lit before and shut down: a throttle-up relights it while it has a restart left.</summary>
        ShutDown,

        /// <summary>Held shut by the staging rules: its stage is left on the surface at a lift-off (S5 T8, the stage panel's HELD).</summary>
        HeldOff,

        /// <summary>Ran out of a propellant.</summary>
        FlamedOut,
    }
}
