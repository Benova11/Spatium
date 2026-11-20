namespace Spatium.Core.Assembly
{
    /// <summary>The seven staging checks (UX §6.3), stable ids — the UI's text table keys on them.</summary>
    public enum StagingCheckId
    {
        /// <summary>Caution: a stage ignites an engine below the decoupler it fires (the engine is dropped as it lights). Stage = that stage.</summary>
        EngineBelowDecouplerLitInItsStage = 1,
        /// <summary>Caution: an engine just above a stack decoupler lights in an earlier stage (it fires into the stage below). Stage = ignition, other = separation.</summary>
        EngineAboveDecouplerLitEarlier = 2,
        /// <summary>Caution: parachutes deploy before the capsule separates. Stage = deploy, other = separation.</summary>
        ChutesBeforeCapsuleSeparation = 3,
        /// <summary>Caution: parachutes deploy while a jettisonable heat shield is still attached. Stage = deploy, other = jettison.</summary>
        ChutesBeforeHeatShieldJettison = 4,
        /// <summary>Caution: a fairing jettisons at or before lift-off. Stage = jettison.</summary>
        FairingInLiftOffStage = 5,
        /// <summary>Caution: an activatable part (not a clamp) is in no stage.</summary>
        ActivatablePartUnstaged = 6,
        /// <summary>Blocker: launch clamps are in no stage.</summary>
        ClampsUnstaged = 7,
    }
}
