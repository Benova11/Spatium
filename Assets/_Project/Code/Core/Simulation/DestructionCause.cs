namespace Spatium.Core.Simulation
{
    /// <summary>Why a vehicle was destroyed.</summary>
    public enum DestructionCause
    {
        /// <summary>Hit the ground faster than the contact rules survive.</summary>
        Impact,

        /// <summary>A part heated past its temperature limit in the air (burned up; M5 brief §E).</summary>
        Overheated,

        /// <summary>A heat shield's ablator ran out: burn-through (M5 brief §E rule i).</summary>
        HeatShieldBurnThrough,

        /// <summary>A heat shield's flux limit was exceeded for longer than it takes (spallation, M5 brief §E rule ii).</summary>
        HeatShieldOverload,

        /// <summary>A deployed solar wing or antenna loaded above its limit: torn off (UX living-vehicle §17.4).</summary>
        AppendageOverload,
    }
}
