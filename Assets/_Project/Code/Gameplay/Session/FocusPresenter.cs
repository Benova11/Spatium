using Spatium.Core.Math;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Cameras;
using Spatium.Gameplay.Space;
using UnityEngine;

namespace Spatium.Gameplay.Session
{
    /// <summary>
    /// Keeps the floating origin on the active vehicle (its interpolated reference point), so the vehicle sits
    /// at the scene origin and everything else is placed relative to it. Also answers what the camera looks at.
    /// </summary>
    public sealed class FocusPresenter : IFramePresenter, ICameraFocus, IOriginShift
    {
        readonly IUniverseReader _universe;
        readonly ISimulationCoordinator _coordinator;
        readonly IFloatingOriginControl _originControl;
        readonly Spatium.Core.Bodies.IBodyFrames _frames;
        readonly Spatium.Core.Bodies.IBodyCatalog _bodies;

        /// <summary>Below this altitude the origin is anchored to the body's surface, metres.</summary>
        const double SurfaceAnchorCeiling = 80000.0;

        /// <summary>How far the vehicle may travel from the anchor before the origin moves to it, metres.</summary>
        const double ReanchorDistance = 3000.0;

        bool _anchored;
        Spatium.Core.Bodies.BodyId _anchorBody;
        Vector3d _anchorInBody;

        public FocusPresenter(IUniverseReader universe, ISimulationCoordinator coordinator, IFloatingOriginControl originControl, Spatium.Core.Bodies.IBodyFrames frames, Spatium.Core.Bodies.IBodyCatalog bodies)
        {
            _universe = universe;
            _coordinator = coordinator;
            _originControl = originControl;
            _frames = frames;
            _bodies = bodies;
        }

        public Vector3 ShiftThisFrame { get; private set; }

        public Vector3 FocusPoint { get; private set; }

        public Vector3 LocalUp { get; private set; } = Vector3.up;

        public Vector3 LocalNorth { get; private set; } = Vector3.forward;

        public float FramingDistance { get; private set; } = 60f;

        /// <summary>
        /// Near a body's surface the origin is a point fixed to the rotating body, moved only when the vehicle
        /// has travelled <see cref="ReanchorDistance"/> from it — so the ground, smoke and anything else left
        /// behind stay still in the scene. Higher up nothing is nearby, and the origin simply rides the vehicle.
        /// </summary>
        Vector3d PlaceOrigin(IVehicleReader vehicle, Vector3d vehiclePosition, double renderTime)
        {
            ShiftThisFrame = Vector3.zero;
            double radius = _bodies.Get(vehicle.ReferenceBody).Radius;
            if (vehiclePosition.Magnitude - radius > SurfaceAnchorCeiling)
            {
                _anchored = false;
                return vehiclePosition;
            }

            QuaternionD inertialFromBody = _frames.BodyFixedToInertial(vehicle.ReferenceBody, renderTime);
            if (_anchored && _anchorBody == vehicle.ReferenceBody)
            {
                Vector3d anchor = inertialFromBody.Rotate(_anchorInBody);
                if ((vehiclePosition - anchor).SqrMagnitude < ReanchorDistance * ReanchorDistance)
                {
                    return anchor;
                }

                // Re-anchoring: what stood at the old anchor now stands this far from the new origin.
                ShiftThisFrame = SceneSpace.ToScene(anchor - vehiclePosition);
            }

            _anchored = true;
            _anchorBody = vehicle.ReferenceBody;
            _anchorInBody = inertialFromBody.Inverse.Rotate(vehiclePosition);
            return vehiclePosition;
        }

        public void Present(float frameSeconds)
        {
            if (!_universe.TryGetActiveVehicle(out IVehicleReader vehicle))
            {
                return;
            }

            double alpha = _coordinator.InterpolationAlpha;
            Vector3d origin = Vector3d.Lerp(vehicle.PreviousReferencePosition, vehicle.ReferencePosition, alpha);
            QuaternionD attitude = QuaternionD.Slerp(vehicle.PreviousAttitude, vehicle.Attitude, alpha);
            double renderTime = _coordinator.RenderTime;
            Vector3d vehiclePosition = origin;
            origin = PlaceOrigin(vehicle, vehiclePosition, renderTime);
            _originControl.Set(vehicle.ReferenceBody, origin, renderTime);

            FocusPoint = SceneSpace.ToScene(vehiclePosition - origin + attitude.Rotate(vehicle.CentreOfMass));
            Vector3d up = vehiclePosition.Normalized;
            LocalUp = SceneSpace.ToScene(up);
            Vector3d axis = _frames.BodyFixedToInertial(vehicle.ReferenceBody, renderTime).Rotate(Vector3d.UnitZ);
            Vector3d north = Vector3d.ProjectOnPlane(axis, up);
            if (north.SqrMagnitude > 1e-12)
            {
                LocalNorth = SceneSpace.ToScene(north.Normalized);
            }

            double extent = 0;
            for (int i = 0; i < vehicle.Parts.Count; i++)
            {
                extent = System.Math.Max(extent, (vehicle.Parts[i].Position - vehicle.CentreOfMass).Magnitude);
            }

            FramingDistance = (float)(extent * 2.6 + 12.0);
        }
    }
}
