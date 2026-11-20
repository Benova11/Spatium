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
    public sealed class FocusPresenter : IFramePresenter, ICameraFocus
    {
        readonly IUniverseReader _universe;
        readonly ISimulationCoordinator _coordinator;
        readonly IFloatingOriginControl _originControl;
        readonly Spatium.Core.Bodies.IBodyFrames _frames;

        public FocusPresenter(IUniverseReader universe, ISimulationCoordinator coordinator, IFloatingOriginControl originControl, Spatium.Core.Bodies.IBodyFrames frames)
        {
            _universe = universe;
            _coordinator = coordinator;
            _originControl = originControl;
            _frames = frames;
        }

        public Vector3 FocusPoint { get; private set; }

        public Vector3 LocalUp { get; private set; } = Vector3.up;

        public Vector3 LocalNorth { get; private set; } = Vector3.forward;

        public float FramingDistance { get; private set; } = 60f;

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
            _originControl.Set(vehicle.ReferenceBody, origin, renderTime);

            FocusPoint = SceneSpace.ToScene(attitude.Rotate(vehicle.CentreOfMass));
            Vector3d up = origin.Normalized;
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
