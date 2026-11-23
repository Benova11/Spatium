namespace Spatium.Core.Flight
{
    /// <summary>A deploy / stow command for a family of appendages (solar wings, the high-gain antenna) carried on a <see cref="ControlInput"/>.</summary>
    public enum DeployCommand
    {
        /// <summary>Leave them as they are.</summary>
        None = 0,

        /// <summary>Move every one toward deployed (refused while inside a shroud, above its load limit, or with the bus dead).</summary>
        Deploy = 1,

        /// <summary>Move every one toward stowed (refused with the bus dead).</summary>
        Stow = 2,
    }
}
