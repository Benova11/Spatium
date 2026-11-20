using Spatium.Core.Bodies;
using Spatium.Core.Math;

namespace Spatium.Gameplay.Space
{
    /// <summary>
    /// The floating origin's placement rule (ADR-0012 "As built"), engine-free so it can be tested: near a surface the
    /// origin is a point fixed to the rotating body, re-anchored to the focus once the focus is
    /// <see cref="ScenePresentationSettings.ReanchorDistance"/> from it; higher up it rides the focus. Every frame it also
    /// reports how far body-fixed content (smoke, dust) moved relative to the new origin: the previous origin, carried with
    /// the rotating body to this frame's time, minus the new origin — zero while anchored, the jump on a re-anchor and on
    /// leaving the anchor, the focus's body-fixed displacement while riding it.
    /// </summary>
    public sealed class OriginPlacement
    {
        readonly double _anchorCeiling;
        readonly double _reanchorDistance;

        bool _anchored;
        bool _hasPrevious;
        BodyId _body;
        Vector3d _anchorInBody;
        Vector3d _previousInBody;

        /// <param name="anchorCeiling">Altitude below which the origin is anchored to the surface, m.</param>
        /// <param name="reanchorDistance">How far the focus may travel from the anchor before it re-anchors, m.</param>
        public OriginPlacement(double anchorCeiling, double reanchorDistance)
        {
            _anchorCeiling = anchorCeiling;
            _reanchorDistance = reanchorDistance;
        }

        /// <summary>
        /// Places the origin for this frame.
        /// </summary>
        /// <param name="body">The focus's reference body (the origin's frame).</param>
        /// <param name="bodyRadius">That body's radius, m.</param>
        /// <param name="focus">The focus's position in the body's inertial frame, m.</param>
        /// <param name="inertialFromBody">The body's orientation at this frame's render time (body-fixed → inertial).</param>
        /// <param name="shift">
        /// How far body-fixed content moved relative to the origin this frame, in Core axes, m: (previous origin carried with
        /// the body) − (new origin). Zero on the first frame and when the body changed.
        /// </param>
        /// <returns>The origin's position in the body's inertial frame, m.</returns>
        public Vector3d Place(BodyId body, double bodyRadius, Vector3d focus, QuaternionD inertialFromBody, out Vector3d shift)
        {
            QuaternionD bodyFromInertial = inertialFromBody.Inverse;
            bool sameBody = _hasPrevious && body == _body;
            Vector3d origin = focus;
            if (focus.Magnitude - bodyRadius > _anchorCeiling)
            {
                _anchored = false;
            }
            else if (_anchored && sameBody && (focus - inertialFromBody.Rotate(_anchorInBody)).SqrMagnitude < _reanchorDistance * _reanchorDistance)
            {
                origin = inertialFromBody.Rotate(_anchorInBody);
            }
            else
            {
                _anchored = true;
                _anchorInBody = bodyFromInertial.Rotate(focus);
            }

            shift = sameBody ? inertialFromBody.Rotate(_previousInBody) - origin : Vector3d.Zero;
            _hasPrevious = true;
            _body = body;
            _previousInBody = bodyFromInertial.Rotate(origin);
            return origin;
        }
    }
}
