using Spatium.Core.Flight;
using Spatium.Core.Math;

namespace Spatium.Gameplay.Flight
{
    /// <summary>Flight commands from anything that is not the keyboard: HUD buttons, the flight computer, scripted runs.</summary>
    public interface IFlightCommands
    {
        void SetThrottle(double throttle);

        void SetHoldMode(AttitudeMode mode);

        /// <summary>Hold a direction given in the reference body's inertial frame.</summary>
        void SetHoldDirection(Vector3d direction);

        void RequestStage();
    }
}
