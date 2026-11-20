using Spatium.Core.Math;

namespace Spatium.Core.Vehicles
{
    /// <summary>
    /// Where a held vehicle (on the pad or landed) is fixed to its reference body: the vehicle-frame origin's position and
    /// the vehicle's attitude in the body-fixed frame. The surface hold re-derives the inertial state from it every step,
    /// so a held vehicle never drifts. <see cref="None"/> (unset) makes the hold capture it from the current state.
    /// </summary>
    public readonly struct SurfaceAnchor
    {
        public SurfaceAnchor(Vector3d bodyFixedReferencePosition, QuaternionD bodyFixedAttitude)
        {
            BodyFixedReferencePosition = bodyFixedReferencePosition;
            BodyFixedAttitude = bodyFixedAttitude;
            IsSet = true;
        }

        /// <summary>Not anchored yet.</summary>
        public static SurfaceAnchor None => default;

        /// <summary>The vehicle-frame origin, m, body-fixed frame.</summary>
        public Vector3d BodyFixedReferencePosition { get; }

        /// <summary>Vehicle → body-fixed rotation.</summary>
        public QuaternionD BodyFixedAttitude { get; }

        /// <summary>False for <see cref="None"/>.</summary>
        public bool IsSet { get; }
    }
}
