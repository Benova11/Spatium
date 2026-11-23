using Spatium.Core.Vehicles;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// The vehicle's moving parts as the input commands them (idempotent, extension analytic in time): the landing legs
    /// (<see cref="ControlInput.Gear"/>), the solar wings (<see cref="ControlInput.Wings"/>) and the high-gain antenna
    /// (<see cref="ControlInput.Antenna"/>). An appendage does not move with the bus dead, nor deploy while enclosed by a shroud or while the
    /// sensed acceleration is above its load limit (UX living-vehicle §4 refusals).
    /// </summary>
    public interface IVehicleMechanisms
    {
        void Apply(VehicleState vehicle, in ControlInput input, double time);

        /// <summary>
        /// The wings' and antenna's part of <see cref="Apply"/> alone, returning whether anything started to move — also run by the vehicle-system
        /// rules, so a command given during rails warp acts in the jump (<see cref="MechanismsRule"/>).
        /// </summary>
        bool ApplyAppendages(VehicleState vehicle, in ControlInput input, double time);

        /// <summary>True when <paramref name="input"/> asks a wing or antenna to move that is not already moving that way (refusals aside).</summary>
        bool Pending(VehicleState vehicle, in ControlInput input, double time);

        /// <summary>Why <paramref name="vehicle"/>'s appendages of the wings' (or antenna's) family would not deploy now; <see cref="DeployRefusal.None"/> if they would.</summary>
        DeployRefusal RefusalFor(VehicleState vehicle, int partIndex, double time);
    }

    /// <summary>Why an appendage will not deploy (UX living-vehicle §4).</summary>
    public enum DeployRefusal
    {
        None = 0,

        /// <summary>The bus is dead.</summary>
        NoPower = 1,

        /// <summary>Inside a shroud.</summary>
        Enclosed = 2,

        /// <summary>The sensed acceleration is above its load limit.</summary>
        OverLoadLimit = 3,
    }
}
