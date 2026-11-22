using System;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// A vehicle's own bounds on how its attitude is commanded (immutable; SI): the slew rate of the commanded direction and the
    /// angular acceleration the controller may ask for. They lower what the vehicle's authority allows
    /// (<see cref="SlewProfile"/>); <see cref="None"/> leaves the authority as the only bound. Launchers carry theirs on the ascent
    /// program (<see cref="AscentParameters.AttitudeLimits"/>): the gimbals' side force is what bends a tall stack (flight-dynamics
    /// brief M5 finding 1).
    /// </summary>
    public readonly struct AttitudeLimits
    {
        public AttitudeLimits(double maxSlewRate, double maxAngularAcceleration)
        {
            if (!(maxSlewRate > 0)) throw new ArgumentOutOfRangeException(nameof(maxSlewRate));
            if (!(maxAngularAcceleration > 0)) throw new ArgumentOutOfRangeException(nameof(maxAngularAcceleration));
            MaxSlewRate = maxSlewRate;
            MaxAngularAcceleration = maxAngularAcceleration;
        }

        /// <summary>No bound beyond the vehicle's authority.</summary>
        public static AttitudeLimits None => new AttitudeLimits(double.PositiveInfinity, double.PositiveInfinity);

        /// <summary>The commanded direction turns no faster than this, rad/s.</summary>
        public double MaxSlewRate { get; }

        /// <summary>The controller never asks for more angular acceleration than this, rad/s² (the gimbals never slam).</summary>
        public double MaxAngularAcceleration { get; }
    }
}
