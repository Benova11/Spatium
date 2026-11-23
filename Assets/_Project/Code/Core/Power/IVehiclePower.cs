using Spatium.Core.Vehicles;

namespace Spatium.Core.Power
{
    /// <summary>
    /// The one question every powered system asks (M6 brief §1 "bus dead: what is lost"): is the bus up? With it down the attitude
    /// thrusters and wheels give nothing, programs halt, engines shut down and none ignites, comms go silent, the wings cannot move and
    /// CO₂ removal stops. Each of those consults this — no <c>if (power)</c> elsewhere. A vehicle without batteries is always powered.
    /// </summary>
    public interface IVehiclePower
    {
        bool IsPowered(VehicleState vehicle);
    }

    /// <summary>The reference <see cref="IVehiclePower"/>: the bus latch the power rule keeps (<see cref="VehicleSystemsState.BusUp"/>).</summary>
    public sealed class VehiclePower : IVehiclePower
    {
        public bool IsPowered(VehicleState vehicle) => vehicle.Systems.BusUp;
    }
}
