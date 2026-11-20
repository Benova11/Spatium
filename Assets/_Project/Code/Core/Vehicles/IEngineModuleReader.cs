namespace Spatium.Core.Vehicles
{
    /// <summary>Read-only engine state.</summary>
    public interface IEngineModuleReader : IPartModuleReader
    {
        /// <summary>Ignited (running, possibly at zero throttle) and not flamed out.</summary>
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
    }
}
