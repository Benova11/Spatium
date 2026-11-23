namespace Spatium.Core.Vehicles
{
    /// <summary>Read-only engine state.</summary>
    public interface IEngineModuleReader : IPartModuleReader
    {
        /// <summary>
        /// Ignited (running, possibly at zero throttle before its first throttle-up) and not flamed out. A throttle command
        /// of 0 after running shuts it down (false; it spools down); a later throttle-up relights it for one restart.
        /// </summary>
        bool Ignited { get; }

        /// <summary>Ran out of a propellant; stays out until re-ignited with propellant available.</summary>
        bool FlamedOut { get; }

        /// <summary>Actual (spooled) throttle, 0..1.</summary>
        double Throttle { get; }

        /// <summary>Thrust produced in the last step, N.</summary>
        double CurrentThrust { get; }

        /// <summary>Ignitions used so far.</summary>
        int Ignitions { get; }

        /// <summary>Commanded gimbal deflection about the part's X axis, −1..1 of the range.</summary>
        double GimbalX { get; }

        /// <summary>Commanded gimbal deflection about the part's Y axis, −1..1 of the range.</summary>
        double GimbalY { get; }

        /// <summary>Held shut by the staging rules: its stage is the one a surface lift-off leaves behind (S5 T9 A9; the stage panel's HELD, S5 T8).</summary>
        bool HeldOff { get; }
    }
}
