using Spatium.Services.Input;
using UnityEngine;

namespace Spatium.Gameplay.Cameras
{
    /// <summary>
    /// The external camera's orbit about the focus (shared by CHASE and DOWN, so a drag or zoom in DOWN carries back to the chase):
    /// bearing from the reference direction, elevation, and a logarithmically zoomed, damped distance.
    /// </summary>
    public sealed class ChaseOrbit
    {
        readonly ICameraFocus _focus;
        readonly CameraRigSettings _settings;

        float _azimuth;
        float _elevation;
        float _targetDistance;
        float _distance;
        bool _framed;

        public ChaseOrbit(ICameraFocus focus, CameraRigSettings settings)
        {
            _focus = focus;
            _settings = settings;
            _azimuth = settings.DefaultAzimuthDegrees;
            _elevation = settings.DefaultElevationDegrees;
        }

        /// <summary>The first frame frames the focused object (its framing distance); later frames keep the player's zoom.</summary>
        public void EnsureFramed()
        {
            if (!_framed)
            {
                _targetDistance = _distance = Mathf.Clamp(_focus.FramingDistance, _settings.MinDistance, _settings.MaxDistance);
                _framed = true;
            }
        }

        public void Set(float azimuthDegrees, float elevationDegrees, float distance)
        {
            _azimuth = azimuthDegrees;
            _elevation = Mathf.Clamp(elevationDegrees, -89f, 89f);
            _targetDistance = _distance = Mathf.Clamp(distance, _settings.MinDistance, _settings.MaxDistance);
            _framed = true;
        }

        /// <summary>The drag turns the orbit; the wheel zooms (fast with Alt); the distance eases to the zoom.</summary>
        public void Steer(in CameraInputFrame input, float frameSeconds)
        {
            _azimuth += input.OrbitDelta.x * _settings.DegreesPerPixel;
            _elevation = Mathf.Clamp(_elevation - input.OrbitDelta.y * _settings.DegreesPerPixel, -89f, 89f);

            if (input.ZoomNotches != 0f)
            {
                float factor = input.FastZoom ? _settings.FastZoomPerNotch : _settings.ZoomPerNotch;
                _targetDistance = Mathf.Clamp(_targetDistance * Mathf.Pow(factor, -input.ZoomNotches), _settings.MinDistance, _settings.MaxDistance);
            }

            float blend = 1f - Mathf.Exp(-frameSeconds / Mathf.Max(1e-4f, _settings.ZoomDampingSeconds));
            _distance = Mathf.Exp(Mathf.Lerp(Mathf.Log(_distance), Mathf.Log(_targetDistance), blend));
        }

        /// <summary>
        /// The camera's place on the orbit: its bearing is measured from <paramref name="reference"/> (local north, or the surface
        /// heading near the ground), so "azimuth 135" is always the same side.
        /// </summary>
        public Vector3 Position(Vector3 focusPoint, Vector3 up, Vector3 reference) =>
            Position(focusPoint, up, reference, float.PositiveInfinity, _elevation);

        /// <summary>
        /// The place on the orbit with the chase framing applied (<see cref="ChaseFraming"/>): no farther than
        /// <paramref name="maxDistance"/>, at <paramref name="elevationDegrees"/> (the framed elevation). The player's own zoom and drag
        /// are kept, so the view returns to them once the bounds allow.
        /// </summary>
        public Vector3 Position(Vector3 focusPoint, Vector3 up, Vector3 reference, float maxDistance, float elevationDegrees)
        {
            Quaternion frame = Quaternion.LookRotation(-reference, up);
            Quaternion orbit = frame * Quaternion.Euler(Mathf.Clamp(elevationDegrees, -89f, 89f), _azimuth, 0f);
            float distance = Mathf.Max(_settings.MinDistance, Mathf.Min(_distance, maxDistance));
            return focusPoint - orbit * Vector3.forward * distance;
        }

        /// <summary>The asked elevation (the drag's, or a scripted one), degrees.</summary>
        public float Elevation => _elevation;
    }
}
