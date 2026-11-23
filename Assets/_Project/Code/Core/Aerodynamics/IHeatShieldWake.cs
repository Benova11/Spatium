using Spatium.Core.Math;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Aerodynamics
{
    /// <summary>
    /// Which parts fly in a windward heat shield's wake (M5 brief §E "off-nominal attitude"): the one rule the aerodynamics (no
    /// side force, friction or face drag in the wake) and the part heating (no convective flux in the wake) both read.
    /// </summary>
    public interface IHeatShieldWake
    {
        /// <summary>
        /// Fills <paramref name="inWake"/>[i] for every part of <paramref name="vehicle"/> (parallel to its parts; the caller owns
        /// the buffer) and returns the index of the shield whose wake it is, or −1 when no heat shield faces the flow within its
        /// wake angle (nothing is in a wake then).
        /// </summary>
        /// <param name="vehicle">The vehicle.</param>
        /// <param name="exposures">Its stack exposure (<see cref="IStackShadowing"/>), parallel to its parts.</param>
        /// <param name="air">Its velocity relative to the air, vehicle frame, m/s.</param>
        /// <param name="inWake">Per part, true when the shield's wake covers it.</param>
        int Compute(VehicleState vehicle, PartExposure[] exposures, Vector3d air, bool[] inWake);
    }
}
