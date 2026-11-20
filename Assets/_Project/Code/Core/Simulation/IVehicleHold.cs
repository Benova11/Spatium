using Spatium.Core.Vehicles;

namespace Spatium.Core.Simulation
{
    /// <summary>
    /// The seam for vehicles held in place (launch clamps on a pad). A held vehicle is moved by the hold, not
    /// integrated. The launch-pad task replaces the default with one that carries the vehicle on the rotating body.
    /// </summary>
    public interface IVehicleHold
    {
        /// <summary>True if the hold, not integration, moves this vehicle this step.</summary>
        bool IsHeld(VehicleState vehicle);

        /// <summary>Moves a held vehicle over the step.</summary>
        void Hold(VehicleState vehicle, in StepContext context);
    }
}
