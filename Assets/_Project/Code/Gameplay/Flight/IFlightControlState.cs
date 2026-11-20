using Spatium.Core.Flight;

namespace Spatium.Gameplay.Flight
{
    /// <summary>What is being commanded right now — the pilot's command, or the engaged program's effective one — read by the HUD.</summary>
    public interface IFlightControlState
    {
        /// <summary>Commanded throttle, 0–1.</summary>
        double ThrottleCommand { get; }

        AttitudeMode HoldMode { get; }
    }
}
