using Spatium.Core.Math;
using Spatium.Gameplay.Session;
using Spatium.Gameplay.Space;
using Spatium.Services.Input;
using UnityEngine;

namespace Spatium.Gameplay.Cameras
{
    /// <summary>
    /// The external flight camera: orbits the focus at a logarithmically zoomed distance, with the local
    /// vertical as its up reference so the horizon stays level from the pad to orbit. Near the ground of an airless body (planning
    /// UX §7.7) the chase measures its bearing from the surface velocity's heading instead of north (eased), <c>V</c> cycles to the
    /// <c>DOWN</c> look beside the descent stage, and the camera is kept above the terrain under it.
    /// </summary>
    public sealed class OrbitCameraPresenter : IFramePresenter, ICameraCommands, ICameraPose, ICameraModeReader, ICameraModeCommands, ICameraProjection
    {
        readonly CameraView _view;
        readonly ICameraInput _input;
        readonly ICameraFocus _focus;
        readonly CameraRigSettings _settings;
        readonly Map.IViewMode _viewMode;
        readonly GroundCameraSources _ground;
        Vector3 _reference;

        float _azimuth;
        float _elevation;
        float _targetDistance;
        float _distance;
        bool _framed;
        bool _clipPlanesSet;

        public OrbitCameraPresenter(CameraView view, ICameraInput input, ICameraFocus focus, CameraRigSettings settings, Map.IViewMode viewMode,
            GroundCameraSources ground)
        {
            _ground = ground;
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

        public CameraMode Mode { get; private set; } = CameraMode.Chase;

        /// <summary>Below the ground height on an airless body (the ground-relative chase and the DOWN look apply).</summary>
        public bool NearGround => _ground.Landing.SurfaceColumn && _ground.Landing.RadarAltitude < _settings.GroundRelativeBelow;

        public void CycleMode()
        {
            Mode = Mode == CameraMode.Chase && NearGround ? CameraMode.Down : CameraMode.Chase;
        }

        public Vector2 PixelSize => _view.PixelSize;

        public bool TryProject(Vector3 scene, out Vector2 pixels, out float pixelsPerMetre) => _view.TryProject(scene, out pixels, out pixelsPerMetre);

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

            if (_ground.Session.Read().CameraMode)
            {
                CycleMode();
            }

            bool near = NearGround;
            if (!near)
            {
                Mode = CameraMode.Chase;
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
            Vector3 reference = Reference(near, up, frameSeconds);
            Vector3 focusPoint = _focus.FocusPoint;
            Vector3 position, look;
            if (Mode == CameraMode.Down)
            {
                // Beside the descent stage, looking down past a leg, leaning toward where it is going (UX §7.7).
                Vector3 side = Vector3.Cross(up, reference).normalized;
                position = focusPoint + side * _settings.DownLookSide - up * _settings.DownLookDrop;
                look = Quaternion.AngleAxis(_settings.DownLookLeanDegrees, side) * -up;
            }
            else
            {
                Quaternion frame = Quaternion.LookRotation(-reference, up);
                Quaternion orbit = frame * Quaternion.Euler(_elevation, _azimuth, 0f);
                position = focusPoint - orbit * Vector3.forward * _distance;
                look = focusPoint - position;
            }

            if (near)
            {
                position = AboveTerrain(position, up);
                look = Mode == CameraMode.Down ? look : focusPoint - position;
            }

            Position = position;
            Forward = look.normalized;
            _view.SetPose(position, Quaternion.LookRotation(look, Mode == CameraMode.Down ? reference : up));
        }

        /// <summary>
        /// The bearing's reference: local north, or near the ground the surface velocity's horizontal heading, eased over the rig's ease
        /// time so the chase swings round smoothly.
        /// </summary>
        Vector3 Reference(bool near, Vector3 up, float frameSeconds)
        {
            Vector3 target = _focus.LocalNorth;
            Vector3d heading = _ground.Landing.SurfaceHeading;
            if (near && heading.SqrMagnitude > 0)
            {
                Vector3 scene = SceneSpace.ToScene(heading);
                target = (scene - up * Vector3.Dot(scene, up)).normalized;
            }

            if (_reference.sqrMagnitude < 0.5f)
            {
                _reference = target;
            }

            float blend = 1f - Mathf.Exp(-frameSeconds / Mathf.Max(1e-3f, _settings.GroundRelativeEaseSeconds));
            Vector3 eased = Vector3.Slerp(_reference, target, blend);
            eased -= up * Vector3.Dot(eased, up);
            _reference = eased.sqrMagnitude > 1e-6f ? eased.normalized : target;
            return _reference;
        }

        /// <summary>Lifts a scene point to the rig's clearance above the terrain under it (Core's surface query at the origin's time).</summary>
        Vector3 AboveTerrain(Vector3 scene, Vector3 up)
        {
            IFloatingOrigin origin = _ground.Origin;
            Vector3d bci = origin.Position + SceneSpace.ToCore(scene);
            double height = _ground.Surface.AltitudeAboveGround(origin.Body, bci, origin.Time);
            return double.IsNaN(height) || height >= _settings.TerrainClearance ? scene : scene + up * (float)(_settings.TerrainClearance - height);
        }
    }
}
