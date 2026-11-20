namespace Spatium.Gameplay.Hud
{
    /// <summary>
    /// How the HUD grades the worst connection's load (spec §2.7), decided once by <see cref="IFlightHudModel.LoadLevel"/>:
    /// the load bar and the structural alert both show it.
    /// </summary>
    public enum StructuralLoadLevel
    {
        /// <summary>Within the design limit, or not known.</summary>
        None = 0,

        /// <summary>At or past the design limit (design-limit utilisation ≥ 1), short of the warning load.</summary>
        Caution = 1,

        /// <summary>At or past <see cref="HudSettings.LoadWarning"/> of the failure load.</summary>
        Warning = 2,
    }
}
