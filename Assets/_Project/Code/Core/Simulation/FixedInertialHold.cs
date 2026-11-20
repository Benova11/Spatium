using Spatium.Core.Vehicles;

namespace Spatium.Core.Simulation
{
    /// <summary>Default hold: a <see cref="Situation.Prelaunch"/> vehicle stays exactly at its BCI state.</summary>
    public sealed class FixedInertialHold : IVehicleHold
    {
        public bool IsHeld(VehicleState vehicle) => vehicle.Situation == Situation.Prelaunch;

        public void Hold(VehicleState vehicle, in StepContext context)
        {
        }
    }
}
