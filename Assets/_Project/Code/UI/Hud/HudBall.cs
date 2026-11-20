using Spatium.Core.Flight;
using Spatium.Core.Math;
using Spatium.Gameplay.Hud;
using Spatium.UI.Elements;
using UnityEngine;

namespace Spatium.UI.Hud
{
    /// <summary>The one mapping from the HUD model's attitude (Core vehicle axes) to an attitude-ball pose.</summary>
    static class HudBall
    {
        public static BallPose Pose(in HudAttitude attitude, bool valid, AttitudeMode hold) => new BallPose
        {
            Valid = valid,
            MarkersValid = valid && attitude.DirectionsValid,
            East = ToBall(attitude.East),
            North = ToBall(attitude.North),
            Up = ToBall(attitude.Up),
            Prograde = ToBall(attitude.Prograde),
            Normal = ToBall(attitude.Normal),
            Radial = ToBall(attitude.Radial),
            Held = HoldTable.MarkerOf(hold),
        };

        /// <summary>Core's vehicle axes (x left, y top, z nose) to the ball's (x right, y up, z forward).</summary>
        static Vector3 ToBall(Vector3d v) => new Vector3(-(float)v.X, (float)v.Y, (float)v.Z);
    }
}
