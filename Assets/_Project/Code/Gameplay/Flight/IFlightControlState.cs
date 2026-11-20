using Spatium.Core.Flight;

namespace Spatium.Gameplay.Flight
{
    /// <summary>What the player is commanding right now — read by the HUD.</summary>
    public interface IFlightControlState
    {
        /// <summary>Commanded throttle, 0–1.</summary>
        double ThrottleCommand { get; }

        AttitudeMode HoldMode { get; }
    }
}
