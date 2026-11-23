using UnityEngine;

namespace Spatium.Gameplay.Cameras
{
    /// <summary>
    /// CHASE (the cycle's first view, always offered): orbits the focus with the local vertical as up, so the horizon stays level
    /// from the pad to orbit; near the ground of an airless body its bearing follows the surface heading and it keeps clear of the
    /// terrain (planning UX §7.7). Framed by <see cref="ChaseFraming"/> (gate N5): never farther than the vehicle's minimum pixel height
    /// allows, and the limb kept in frame while the body is near.
    /// </summary>
    public sealed class ChaseCameraMode : ICameraModeStrategy
    {
        readonly ICameraFocus _focus;
        readonly ChaseOrbit _orbit;
        readonly GroundFrame _ground;
        readonly CameraRigSettings _settings;

        public ChaseCameraMode(ICameraFocus focus, ChaseOrbit orbit, GroundFrame ground, CameraRigSettings settings)
        {
            _focus = focus;
            _orbit = orbit;
            _ground = ground;
            _settings = settings;
        }

        public CameraMode Mode => CameraMode.Chase;

        public bool Available => true;

        public CameraLens Lens => new CameraLens(_settings.NearClip, _settings.FarClip, _settings.FieldOfView);

        public void Enter()
        {
        }

        public CameraShot Frame(in CameraFrameInput input)
        {
            _orbit.Steer(input.Camera, input.FrameSeconds);
            Vector3 focusPoint = _focus.FocusPoint;
            Vector3 up = _ground.Up;
            // UX gate N5: the vehicle stays at least the minimum pixel height and the limb, when near, stays in frame (ChaseFraming).
            float maxDistance = (float)ChaseFraming.MaxDistance(_focus.Extent, input.ViewHeight, _settings.FieldOfView, _settings.MinVehiclePixels);
            float elevation = _ground.Near
                ? _orbit.Elevation
                : (float)ChaseFraming.Elevation(_orbit.Elevation, _focus.LimbDepressionDegrees, _settings.FieldOfView, _settings.LimbBand,
                    _settings.LimbMaxDepressionDegrees);
            Vector3 position = _orbit.Position(focusPoint, up, _ground.Reference, maxDistance, elevation);
            if (_ground.Near)
            {
                position = _ground.AboveTerrain(position);
            }

            return new CameraShot(position, Quaternion.LookRotation(focusPoint - position, up));
        }
    }
}
