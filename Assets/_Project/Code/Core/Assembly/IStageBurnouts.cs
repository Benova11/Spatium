using Spatium.Core.Vehicles;

namespace Spatium.Core.Assembly
{
    /// <summary>
    /// The design's vehicle as it is when a propulsive stage burns out: every propulsive stage up to it burned for its burn
    /// time at its limited full throttle, drawing from its sections as the flight draws (<see cref="IPropellantSource"/>), and
    /// the parts dropped before it lit taken away. For the CoM track and the peak-acceleration load case.
    /// </summary>
    public interface IStageBurnouts
    {
        /// <summary>
        /// A fresh detached state of <paramref name="vehicle"/> at stage <paramref name="stageIndex"/>'s burnout (its stage
        /// list kept; attitude identity; situation flying).
        /// </summary>
        VehicleState AtBurnout(DesignVehicle vehicle, StagePerformance performance, int stageIndex);
    }
}
