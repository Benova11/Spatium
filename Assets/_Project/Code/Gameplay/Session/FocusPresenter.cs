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

        public FocusPresenter(IUniverseReader universe, ISimulationCoordinator coordinator, IFloatingOriginControl originControl)
        {
            _universe = universe;
            _coordinator = coordinator;
            _originControl = originControl;
        }

        public Vector3 FocusPoint { get; private set; }

        public Vector3 LocalUp { get; private set; } = Vector3.up;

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
            _originControl.Set(vehicle.ReferenceBody, origin, _universe.Time);

            FocusPoint = SceneSpace.ToScene(attitude.Rotate(vehicle.CentreOfMass));
            LocalUp = SceneSpace.ToScene(origin.Normalized);

            double extent = 0;
            for (int i = 0; i < vehicle.Parts.Count; i++)
            {
                extent = System.Math.Max(extent, (vehicle.Parts[i].Position - vehicle.CentreOfMass).Magnitude);
            }

            FramingDistance = (float)(extent * 2.6 + 12.0);
        }
    }
}
