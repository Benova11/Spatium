namespace Spatium.Core.Flight
{
    /// <summary>The parachutes' arm switch in a <see cref="ControlInput"/> (idempotent, like <see cref="GearCommand"/>).</summary>
    public enum ParachuteArming
    {
        /// <summary>Leave it as it is.</summary>
        None,

        /// <summary>Arm: the barometric rule deploys the sets at their altitudes.</summary>
        Arm,

        /// <summary>Disarm (safe): nothing deploys on its own.</summary>
        Disarm,
    }
}
