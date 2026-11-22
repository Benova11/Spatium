using UnityEngine;

namespace Spatium.Gameplay.Cameras
{
    /// <summary>
    /// DOWN (planning UX §7.7), offered below the ground height on an airless body: beside the descent stage, looking down past a
    /// leg and leaning toward where it is going. The drag and wheel still steer the chase's orbit, which DOWN returns to.
    /// </summary>
    public sealed class DownCameraMode : ICameraModeStrategy
    {
        readonly ICameraFocus _focus;
        readonly ChaseOrbit _orbit;
        readonly GroundFrame _ground;
        readonly CameraRigSettings _settings;

        public DownCameraMode(ICameraFocus focus, ChaseOrbit orbit, GroundFrame ground, CameraRigSettings settings)
        {
            _focus = focus;
            _orbit = orbit;
            _ground = ground;
            _settings = settings;
        }

        public CameraMode Mode => CameraMode.Down;

        public bool Available => _ground.NearGround;

        public CameraLens Lens => new CameraLens(_settings.NearClip, _settings.FarClip, _settings.FieldOfView);

        public void Enter()
        {
        }

        public CameraShot Frame(in CameraFrameInput input)
        {
            _orbit.Steer(input.Camera, input.FrameSeconds);
            Vector3 up = _ground.Up;
            Vector3 reference = _ground.Reference;
            Vector3 side = Vector3.Cross(up, reference).normalized;
            Vector3 position = _focus.FocusPoint + side * _settings.DownLookSide - up * _settings.DownLookDrop;
            Vector3 look = Quaternion.AngleAxis(_settings.DownLookLeanDegrees, side) * -up;
            if (_ground.Near)
            {
                position = _ground.AboveTerrain(position);
            }

            return new CameraShot(position, Quaternion.LookRotation(look, reference));
        }
    }
}
