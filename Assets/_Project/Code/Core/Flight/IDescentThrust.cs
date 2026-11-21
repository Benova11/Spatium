using Spatium.Core.Vehicles;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// DESCENT's engine questions (<see cref="DescentThrust"/>), shared by its engage checks, the PDI prediction and its phases:
    /// the stage that will fire, that stage as powered guidance plans it, the thrust available and the throttle for a thrust.
    /// </summary>
    public interface IDescentThrust
    {
        /// <summary>The first stage of <paramref name="vehicle"/> that can fire with thrust; false when none.</summary>
        bool TryGetStage(VehicleId vehicle, out StageSummary stage);

        /// <summary>The first stage that can fire, at <paramref name="throttle"/>, as powered guidance plans it (the vehicle's mass now).</summary>
        bool TryBurnStage(IVehicleReader vehicle, double throttle, out BurnStage stage);

        /// <summary>The running engines' vacuum thrust; before they light, the first stage that can fire's, N (1 with no engine).</summary>
        double MaxThrust(IVehicleReader vehicle);

        /// <summary>The throttle for <paramref name="thrust"/> N of <paramref name="maxThrust"/>, within [the engines' minimum, 1] (never 0: see <see cref="DescentThrust.ThrottleFloor"/>).</summary>
        double Throttle(IVehicleReader vehicle, double thrust, double maxThrust);

        /// <summary>The lowest throttle DESCENT commands while it flies: the engines' minimum, at least <see cref="DescentThrust.ThrottleFloor"/>.</summary>
        double MinimumThrottle(IVehicleReader vehicle);
    }
}
