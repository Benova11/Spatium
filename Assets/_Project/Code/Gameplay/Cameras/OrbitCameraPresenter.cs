using Spatium.Gameplay.Session;
using Spatium.Services.Input;
using UnityEngine;

namespace Spatium.Gameplay.Cameras
{
    /// <summary>
    /// The external flight camera: orbits the focus at a logarithmically zoomed distance, with the local
    /// vertical as its up reference so the horizon stays level from the pad to orbit.
    /// </summary>
    public sealed class OrbitCameraPresenter : IFramePresenter, ICameraCommands, ICameraPose
    {
        readonly CameraView _view;
        readonly ICameraInput _input;
        readonly ICameraFocus _focus;
        readonly CameraRigSettings _settings;
        readonly Map.IViewMode _viewMode;

        float _azimuth;
        float _elevation;
        float _targetDistance;
        float _distance;
        bool _framed;
        bool _clipPlanesSet;

        public OrbitCameraPresenter(CameraView view, ICameraInput input, ICameraFocus focus, CameraRigSettings settings, Map.IViewMode viewMode)
        {
            _view = view;
            _input = input;
            _focus = focus;
            _settings = settings;
            _viewMode = viewMode;
            _azimuth = settings.DefaultAzimuthDegrees;
            _elevation = settings.DefaultElevationDegrees;
        }

        public Vector3 Position { get; private set; }

        public Vector3 Forward { get; private set; } = Vector3.forward;

        public void SetOrbit(float azimuthDegrees, float elevationDegrees, float distance)
        {
            _azimuth = azimuthDegrees;
            _elevation = Mathf.Clamp(elevationDegrees, -89f, 89f);
            _targetDistance = _distance = Mathf.Clamp(distance, _settings.MinDistance, _settings.MaxDistance);
            _framed = true;
        }

        public void Present(float frameSeconds)
        {
            if (!_clipPlanesSet)
            {
                // The view is driven only from the frame loop, never from construction (rules §3).
                _clipPlanesSet = true;
                _view.SetClipPlanes(_settings.NearClip, _settings.FarClip);
            }

            if (!_framed)
            {
                _targetDistance = _distance = Mathf.Clamp(_focus.FramingDistance, _settings.MinDistance, _settings.MaxDistance);
                _framed = true;
            }

            // The map has the screen: the flight camera rests and leaves the pointer to the map.
            _view.SetActive(!_viewMode.MapOpen);
            if (_viewMode.MapOpen)
            {
                return;
            }

            CameraInputFrame input = _input.Read();
            _azimuth += input.OrbitDelta.x * _settings.DegreesPerPixel;
            _elevation = Mathf.Clamp(_elevation - input.OrbitDelta.y * _settings.DegreesPerPixel, -89f, 89f);

            if (input.ZoomNotches != 0f)
            {
                float factor = input.FastZoom ? _settings.FastZoomPerNotch : _settings.ZoomPerNotch;
                _targetDistance = Mathf.Clamp(_targetDistance * Mathf.Pow(factor, -input.ZoomNotches), _settings.MinDistance, _settings.MaxDistance);
            }

            float blend = 1f - Mathf.Exp(-frameSeconds / Mathf.Max(1e-4f, _settings.ZoomDampingSeconds));
            _distance = Mathf.Exp(Mathf.Lerp(Mathf.Log(_distance), Mathf.Log(_targetDistance), blend));

            // The camera's bearing is measured from local north, so "azimuth 135" is always the south-east side.
            Vector3 up = _focus.LocalUp;
            Vector3 north = _focus.LocalNorth;
            Quaternion frame = Quaternion.LookRotation(-north, up);
            Quaternion orbit = frame * Quaternion.Euler(_elevation, _azimuth, 0f);
            Vector3 focusPoint = _focus.FocusPoint;
            Vector3 position = focusPoint - orbit * Vector3.forward * _distance;
            Position = position;
            Forward = (focusPoint - position).normalized;
            _view.SetPose(position, Quaternion.LookRotation(focusPoint - position, up));
        }
    }
}
