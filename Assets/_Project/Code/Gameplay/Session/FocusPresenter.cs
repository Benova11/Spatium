using Spatium.Core.Math;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Cameras;
using Spatium.Gameplay.Space;
using UnityEngine;

namespace Spatium.Gameplay.Session
{
    /// <summary>
    /// Keeps the floating origin with the active vehicle (its interpolated reference point) by the rule in
    /// <see cref="OriginPlacement"/>, announces every origin move through <see cref="IOriginShift"/>, and answers what the
    /// camera looks at.
    /// </summary>
    public sealed class FocusPresenter : IFramePresenter, ICameraFocus, IOriginShift
    {
        readonly IUniverseReader _universe;
        readonly ISimulationCoordinator _coordinator;
        readonly IFloatingOriginControl _originControl;
        readonly Spatium.Core.Bodies.IBodyFrames _frames;
        readonly Spatium.Core.Bodies.IBodyCatalog _bodies;
        readonly ScenePresentationSettings _settings;

        readonly OriginPlacement _placement;

        public FocusPresenter(IUniverseReader universe, ISimulationCoordinator coordinator, IFloatingOriginControl originControl,
            Spatium.Core.Bodies.IBodyFrames frames, Spatium.Core.Bodies.IBodyCatalog bodies, ScenePresentationSettings settings)
        {
            _universe = universe;
            _coordinator = coordinator;
            _originControl = originControl;
            _frames = frames;
            _bodies = bodies;
            _settings = settings;
            _placement = new OriginPlacement(settings.SurfaceAnchorCeiling, settings.ReanchorDistance);
        }

        public Vector3 ShiftThisFrame { get; private set; }

        public Vector3 FocusPoint { get; private set; }

        public Vector3 LocalUp { get; private set; } = Vector3.up;

        public Vector3 LocalNorth { get; private set; } = Vector3.forward;

        public float FramingDistance { get; private set; } = 60f;

        public float Extent { get; private set; }

        public float LimbDepressionDegrees { get; private set; } = float.NaN;

        public void Present(float frameSeconds)
        {
            if (!_universe.TryGetActiveVehicle(out IVehicleReader vehicle))
            {
                ShiftThisFrame = Vector3.zero;
                return;
            }

            double alpha = _coordinator.InterpolationAlpha;
            Vector3d origin = Vector3d.Lerp(vehicle.PreviousReferencePosition, vehicle.ReferencePosition, alpha);
            QuaternionD attitude = QuaternionD.Slerp(vehicle.PreviousAttitude, vehicle.Attitude, alpha);
            double renderTime = _coordinator.RenderTime;
            Vector3d vehiclePosition = origin;
            QuaternionD inertialFromBody = _frames.BodyFixedToInertial(vehicle.ReferenceBody, renderTime);
            origin = _placement.Place(vehicle.ReferenceBody, _bodies.Get(vehicle.ReferenceBody).Radius, vehiclePosition, inertialFromBody,
                out Vector3d shift);
            ShiftThisFrame = SceneSpace.ToScene(shift);
            _originControl.Set(vehicle.ReferenceBody, origin, renderTime);

            FocusPoint = SceneSpace.ToScene(vehiclePosition - origin + attitude.Rotate(vehicle.CentreOfMass));
            Vector3d up = vehiclePosition.Normalized;
            LocalUp = SceneSpace.ToScene(up);
            Vector3d axis = inertialFromBody.Rotate(Vector3d.UnitZ);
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

            FramingDistance = (float)(extent * _settings.FramingExtentFactor + _settings.FramingMargin);
            Extent = (float)extent;
            LimbDepressionDegrees = (float)ChaseFraming.LimbDepressionDegrees(_bodies.Get(vehicle.ReferenceBody).Radius, vehiclePosition.Magnitude);
        }
    }
}
