namespace Spatium.Core.Vehicles
{
    /// <summary>What produced a <see cref="PartForceRecord"/> (for read-outs and diagnostics; loads treat every source alike).</summary>
    public enum PartForceSource
    {
        Thrust,
        Aerodynamic,

        /// <summary>The ground's reaction (normal and friction) at a contact point.</summary>
        Contact,

        /// <summary>A parachute set's drag at its riser attach point.</summary>
        Parachute,

        /// <summary>A control-torque module's push or couple (wheels, attitude thrusters) on its part.</summary>
        AttitudeControl,
    }
}
