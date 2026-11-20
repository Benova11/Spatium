using Spatium.Core.Vehicles;

namespace Spatium.Core.Simulation
{
    /// <summary>
    /// The seam for vehicles held in place (launch clamps on a pad, landed). A held vehicle is moved by the hold, not
    /// integrated, at any step size (the rails jumps call it too).
    /// </summary>
    public interface IVehicleHold
    {
        /// <summary>True if the hold, not integration, moves this vehicle this step.</summary>
        bool IsHeld(VehicleState vehicle);

        /// <summary>Moves a held vehicle over the step (recording its step-start pose as the previous one for interpolation).</summary>
        void Hold(VehicleState vehicle, in StepContext context);
    }
}
