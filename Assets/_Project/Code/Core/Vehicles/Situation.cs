namespace Spatium.Core.Vehicles
{
    /// <summary>What a vehicle is doing, as the rules see it.</summary>
    public enum Situation
    {
        /// <summary>Held by launch clamps (not integrated; see <c>IVehicleHold</c>).</summary>
        Prelaunch,

        /// <summary>Off rails: integrated at the fixed step.</summary>
        Flying,

        /// <summary>On rails: no thrust, drag, contact or torque demand (the rails task advances it analytically).</summary>
        Coasting,

        Landed,
        Splashed,
        Destroyed,
    }
}
