using Spatium.Core.Flight;
using Spatium.Core.Math;
using Spatium.Gameplay.Hud;
using Spatium.Gameplay.Planning;
using Spatium.UI.Elements;
using UnityEngine;

namespace Spatium.UI.Hud
{
    /// <summary>The one mapping from the HUD model's attitude (Core vehicle axes) to an attitude-ball pose.</summary>
    static class HudBall
    {
        /// <summary>
        /// The pose with the planning markers (planning UX §2.2, §4.2): the manoeuvre marker along the next node's remaining Δv
        /// while one exists, the target diamonds while a target other than the reference body is set.
        /// </summary>
        public static BallPose Pose(in HudAttitude attitude, bool valid, AttitudeMode hold, IPlanningReadModel planning) => new BallPose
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
            ManoeuvreValid = valid && planning.Burn.HasNode,
            Manoeuvre = ToBall(planning.Burn.RemainingInVehicle),
            TargetValid = valid && planning.HasTargetReadout && !planning.TargetReadout.IsReferenceBody,
            Target = ToBall(planning.TargetInVehicle),
        };

        /// <summary>Core's vehicle axes (x left, y top, z nose) to the ball's (x right, y up, z forward).</summary>
        static Vector3 ToBall(Vector3d v) => new Vector3(-(float)v.X, (float)v.Y, (float)v.Z);
    }
}
