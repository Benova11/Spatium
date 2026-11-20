namespace Spatium.Core.Vehicles
{
    /// <summary>What a vehicle is doing, as the rules see it.</summary>
    public enum Situation
    {
        /// <summary>Held by launch clamps (not integrated; see <c>IVehicleHold</c>).</summary>
        Prelaunch,

        /// <summary>Off rails: integrated at the fixed step.</summary>
        Flying,

        /// <summary>On rails: advanced analytically (see <c>IRailsHandoff</c> for the rule).</summary>
        Coasting,

        /// <summary>At rest on the ground, carried with the rotating body by the surface hold until thrust exceeds weight.</summary>
        Landed,

        /// <summary>At rest on water (held like <see cref="Landed"/>).</summary>
        Splashed,

        /// <summary>Destroyed: no longer stepped; its last state is kept.</summary>
        Destroyed,
    }
}
