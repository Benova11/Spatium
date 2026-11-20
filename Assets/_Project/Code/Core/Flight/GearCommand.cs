namespace Spatium.Core.Flight
{
    /// <summary>A landing-gear command carried on a <see cref="ControlInput"/> (the Control phase applies it through <c>ILandingGearCommands</c>).</summary>
    public enum GearCommand
    {
        /// <summary>Leave the legs as they are.</summary>
        None = 0,

        /// <summary>Move every leg toward deployed (already deployed: no change).</summary>
        Deploy = 1,

        /// <summary>Move every leg toward stowed.</summary>
        Stow = 2,
    }
}
