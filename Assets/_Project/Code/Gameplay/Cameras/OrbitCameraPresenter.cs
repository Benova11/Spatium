using Spatium.Gameplay.Session;
using Spatium.Services.Input;
using UnityEngine;

namespace Spatium.Gameplay.Cameras
{
    /// <summary>
    /// The external flight camera: orbits the focus at a logarithmically zoomed distance, with the local
    /// vertical as its up reference so the horizon stays level from the pad to orbit.
    /// </summary>
    public sealed class OrbitCameraPresenter : IFramePresenter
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
        Vector3 _reference = Vector3.forward;
        bool _framed;

        public OrbitCameraPresenter(CameraView view, ICameraInput input, ICameraFocus focus, CameraRigSettings settings, Map.IViewMode viewMode)
        {
            _view = view;
            _input = input;
            _focus = focus;
            _settings = settings;
            _viewMode = viewMode;
            _azimuth = settings.DefaultAzimuthDegrees;
            _elevation = settings.DefaultElevationDegrees;
            _view.SetClipPlanes(settings.NearClip, settings.FarClip);
        }

        public void Present(float frameSeconds)
        {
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

            // A stable horizontal reference: the previous one, re-projected onto the plane of the new vertical.
            Vector3 up = _focus.LocalUp;
            _reference = Vector3.ProjectOnPlane(_reference, up);
            if (_reference.sqrMagnitude < 1e-6f)
            {
                _reference = Vector3.Cross(up, Mathf.Abs(up.x) < 0.9f ? Vector3.right : Vector3.forward);
            }

            _reference.Normalize();

            Quaternion frame = Quaternion.LookRotation(_reference, up);
            Quaternion orbit = frame * Quaternion.Euler(_elevation, _azimuth, 0f);
            Vector3 focusPoint = _focus.FocusPoint;
            Vector3 position = focusPoint - orbit * Vector3.forward * _distance;
            _view.SetPose(position, Quaternion.LookRotation(focusPoint - position, up));
        }
    }
}
