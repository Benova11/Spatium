using Spatium.Core.Math;
using Spatium.Gameplay.Cockpit;
using Spatium.Gameplay.Hud;
using UnityEngine;

namespace Spatium.Gameplay.Cameras
{
    /// <summary>
    /// COCKPIT (return UX §11.1): the commander's eye in the active vehicle's crewed capsule, offered whenever there is one. Right-drag
    /// turns the head within its limits and leaves it there, <c>Backspace</c> recentres, the wheel zooms the field of view (the pure
    /// <see cref="HeadLook"/>); the felt g and the dynamic pressure shake it by at most the settings' angle, never with reduce motion.
    /// No free mouse-look: the cursor stays for the HUD.
    /// </summary>
    public sealed class CockpitCameraMode : ICameraModeStrategy, ICockpitLookCommands
    {
        readonly ICockpitSeat _seat;
        readonly CockpitSettings _settings;
        readonly CameraRigSettings _rig;
        readonly IFlightHudModel _flight;
        readonly HeadLook _head;
        readonly IViewPreferences _preferences;
        double _time;

        public CockpitCameraMode(ICockpitSeat seat, CockpitSettings settings, CameraRigSettings rig, IFlightHudModel flight, IViewPreferences preferences)
        {
            _preferences = preferences;
            _seat = seat;
            _settings = settings;
            _rig = rig;
            _flight = flight;
            _head = new HeadLook(settings.HeadLimits);
        }

        public CameraMode Mode => CameraMode.Cockpit;

        public bool Available => _seat.Available;

        public CameraLens Lens => new CameraLens(_settings.NearClip, _rig.FarClip, _head.FieldOfView);

        public void Enter()
        {
        }

        public void SetHead(float yawDegrees, float pitchDegrees, float fieldOfView)
        {
            _head.Recentre();
            _head.Turn(yawDegrees, pitchDegrees);
            _head.Zoom((_head.FieldOfView - fieldOfView) / Mathf.Max(1e-3f, _settings.FieldOfViewPerNotch), _settings.FieldOfViewPerNotch);
        }

        public CameraShot Frame(in CameraFrameInput input)
        {
            Vector2 drag = input.Camera.OrbitDelta;
            _head.Turn(drag.x * _rig.DegreesPerPixel, drag.y * _rig.DegreesPerPixel);
            if (input.Camera.ZoomNotches != 0f)
            {
                _head.Zoom(input.Camera.ZoomNotches, _settings.FieldOfViewPerNotch);
            }

            if (input.Recentre)
            {
                _head.Recentre();
            }

            _time += input.FrameSeconds;
            float shakeYaw = 0f, shakePitch = 0f;
            if (!_preferences.ReduceMotion)
            {
                double felt = _flight.HasVehicle ? _flight.ProperAcceleration / PhysicalConstants.StandardGravity : double.NaN;
                float amplitude = HeadLook.ShakeAmplitude(felt, _flight.InAir ? _flight.DynamicPressure : double.NaN, _settings.ShakeMaxDegrees,
                    _settings.ShakeFullG, _settings.ShakeFullDynamicPressure);
                HeadLook.Shake(_time, amplitude, _settings.ShakeFrequency, out shakeYaw, out shakePitch);
            }

            _seat.TryGetEye(out Vector3 eye, out Quaternion seat);
            Quaternion head = seat * Quaternion.Euler(-(_head.Pitch + shakePitch), _head.Yaw + shakeYaw, 0f);
            return new CameraShot(eye, head);
        }
    }
}
