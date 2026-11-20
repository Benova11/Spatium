using System;
using UnityEngine;

namespace Spatium.Gameplay.Vehicles.Data
{
    /// <summary>
    /// A stock vehicle's own ascent program (authoring form, on its <see cref="VehicleBlueprintAsset"/>): the tunables that
    /// depend on the vehicle — its pitch-over, kick, acceleration and dynamic-pressure limits and its hand-over to the closed
    /// loop. The mission's numbers (target orbit, heading, tolerances) and the guidance's own stay in
    /// <c>FlightControlSettings</c>; player-built designs fly those defaults with a kick derived from their thrust-to-weight.
    /// Angles in degrees, accelerations in g where named so; otherwise SI.
    /// </summary>
    [Serializable]
    public sealed class AscentProgramData
    {
        [Tooltip("Air-relative speed at which the pitch kick starts, m/s.")]
        public double pitchOverSpeed = 35;

        [Tooltip("The kick's tilt from the vertical, held until the air-relative velocity has tilted as far, degrees.")]
        public double pitchKickDegrees = 7;

        [Tooltip("The throttle keeps the sensed acceleration under this, g.")]
        public double maxAccelerationG = 4;

        [Tooltip("The max-Q throttle bucket keeps the dynamic pressure under this, Pa.")]
        public double maxDynamicPressure = 40000;

        [Tooltip("Past max-Q, the gravity turn hands over to the closed loop below this dynamic pressure, Pa.")]
        public double handoverDynamicPressure = 1000;

        [Tooltip("The closed loop takes over at this altitude at the latest, m.")]
        public double handoverAltitude = 100000;
    }
}
