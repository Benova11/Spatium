using Spatium.Gameplay.Cameras;
using Spatium.Gameplay.Session;
using Spatium.Services.Input;
using UnityEngine;
using Spatium.Gameplay.Ui;

namespace Spatium.Gameplay.Assembly
{
    /// <summary>
    /// The hall camera (vehicle-assembly UX spec §5): orbits a focus point on the vehicle axis, moves it up and down the
    /// stack (middle-drag, <c>Ctrl</c>+right-drag, <c>Shift</c>+wheel, <c>PgUp</c>/<c>PgDn</c>), zooms (wheel, <c>Alt</c> fast),
    /// frames the selection (<c>F</c>) or the vehicle (<c>Home</c>), resets (<c>Backspace</c>). Every motion eases towards
    /// its target; the camera never goes below the floor. No allocation per frame.
    /// </summary>
    public sealed class AssemblyCameraPresenter : IFramePresenter, IAssemblyCameraCommands, IAssemblyCameraPose
    {
        readonly CameraView _view;
        readonly ICameraInput _cameraInput;
        readonly IAssemblyInput _input;
        readonly IDesignBounds _design;
        readonly AssemblyCameraSettings _settings;
        readonly AssemblyHallSettings _hall;
        readonly IUiGate _ui;

        float _azimuth, _elevation, _distance, _focusHeight;
        float _targetAzimuth, _targetElevation, _targetDistance, _targetFocusHeight;
        bool _initialised;

        public AssemblyCameraPresenter(CameraView view, ICameraInput cameraInput, IAssemblyInput input, IDesignBounds design,
            AssemblyCameraSettings settings, AssemblyHallSettings hall, IUiGate ui)
        {
            _ui = ui;
            _view = view;
            _cameraInput = cameraInput;
            _input = input;
            _design = design;
            _settings = settings;
            _hall = hall;
            _targetAzimuth = _azimuth = settings.DefaultAzimuthDegrees;
            _targetElevation = _elevation = settings.DefaultElevationDegrees;
            _targetDistance = _distance = settings.MinDistance;
        }

        public Vector3 Position { get; private set; }

        public Quaternion Rotation { get; private set; } = Quaternion.identity;

        public float FocusHeight => _focusHeight;

        public float Distance => _distance;

        public int PoseRevision { get; private set; }

        public void SetOrbit(float azimuthDegrees, float elevationDegrees, float distance)
        {
            _initialised = true;
            _targetAzimuth = _azimuth = azimuthDegrees;
            _targetElevation = _elevation = ClampElevation(elevationDegrees);
            _targetDistance = _distance = ClampDistance(distance);
            Apply();
        }

        public void SetFocusHeight(float height)
        {
            _initialised = true;
            _targetFocusHeight = _focusHeight = ClampFocus(height);
            Apply();
        }

        public void FrameAll()
        {
            Frame(_design.Vehicle);
            Snap();
        }

        public void FrameSelection()
        {
            Frame(_design.TryGetSelection(out Bounds selection) ? selection : _design.Vehicle);
            Snap();
        }

        public void ResetView()
        {
            _targetAzimuth = _settings.DefaultAzimuthDegrees;
            _targetElevation = _settings.DefaultElevationDegrees;
            FrameAll();
        }

        public Ray PointerRay(Vector2 screenPosition) => _view.Camera.ScreenPointToRay(screenPosition);

        public Vector2 ViewportSize => new Vector2(_view.Camera.pixelWidth, _view.Camera.pixelHeight);

        public bool TryProjectToScreen(Vector3 scenePoint, out Vector2 screenPosition)
        {
            Vector3 point = _view.Camera.WorldToScreenPoint(scenePoint);
            screenPosition = new Vector2(point.x, point.y);
            return point.z > 0f;
        }

        public void Present(float frameSeconds)
        {
            if (!_initialised)
            {
                // The view is driven only from the frame loop, never from construction (rules §3).
                _initialised = true;
                _view.SetClipPlanes(_settings.NearClip, _settings.FarClip);
                _view.SetFieldOfView(_settings.VerticalFieldOfView);
                ResetView();
            }

            ReadInput(frameSeconds);

            float blend = 1f - Mathf.Exp(-frameSeconds / Mathf.Max(1e-4f, _settings.DampingSeconds));
            _azimuth = Mathf.LerpAngle(_azimuth, _targetAzimuth, blend);
            _elevation = Mathf.Lerp(_elevation, _targetElevation, blend);
            _distance = Mathf.Exp(Mathf.Lerp(Mathf.Log(_distance), Mathf.Log(_targetDistance), blend));
            _focusHeight = Mathf.Lerp(_focusHeight, _targetFocusHeight, blend);
            Apply();
        }

        void ReadInput(float frameSeconds)
        {
            CameraInputFrame camera = _cameraInput.Read();
            AssemblyInputFrame input = _input.Read();
            bool keysElsewhere = _ui.HasKeyboard || _ui.IsModal;
            if (_ui.IsPointerOverUi(input.Pointer.Position, ViewportSize))
            {
                // Over a UI panel the wheel scrolls the panel and drags belong to it: the camera holds.
                camera = default;
                input = new AssemblyInputFrame(keysElsewhere ? AssemblyAction.None : input.Pressed, AssemblyPointerFrame.Idle(input.Pointer.Position),
                    input.Modifiers, keysElsewhere ? 0f : input.HeightAxis);
            }
            else if (keysElsewhere)
            {
                input = new AssemblyInputFrame(AssemblyAction.None, input.Pointer, input.Modifiers, 0f);
            }

            _targetAzimuth += camera.OrbitDelta.x * _settings.DegreesPerPixel;
            _targetElevation = ClampElevation(_targetElevation - camera.OrbitDelta.y * _settings.DegreesPerPixel);
            if (camera.ZoomNotches != 0f)
            {
                float factor = camera.FastZoom ? _settings.FastZoomPerNotch : _settings.ZoomPerNotch;
                _targetDistance = ClampDistance(_targetDistance * Mathf.Pow(factor, -camera.ZoomNotches));
            }

            // Up and down the stack: drag the vehicle (content follows the pointer), Shift+wheel, PgUp/PgDn.
            float lift = -input.Pointer.PanDelta.y * _settings.PanPerPixel * _targetDistance;
            if ((input.Modifiers & AssemblyModifiers.Shift) != 0)
            {
                lift += input.Pointer.ScrollNotches * _settings.PanPerNotch * _targetDistance;
            }

            lift += input.HeightAxis * _settings.HeightSpeed * _targetDistance * frameSeconds;
            if (lift != 0f)
            {
                _targetFocusHeight = ClampFocus(_targetFocusHeight + lift);
            }

            if (input.WasPressed(AssemblyAction.CameraReset))
            {
                _targetAzimuth = _settings.DefaultAzimuthDegrees;
                _targetElevation = _settings.DefaultElevationDegrees;
                Frame(_design.Vehicle);
            }
            else if (input.WasPressed(AssemblyAction.FrameAll))
            {
                Frame(_design.Vehicle);
            }
            else if (input.WasPressed(AssemblyAction.FrameSelection))
            {
                Frame(_design.TryGetSelection(out Bounds selection) ? selection : _design.Vehicle);
            }
        }

        /// <summary>Targets a focus and distance that fit <paramref name="bounds"/> in the view at the current bearing.</summary>
        void Frame(Bounds bounds)
        {
            float halfFov = _settings.VerticalFieldOfView * 0.5f * Mathf.Deg2Rad;
            float aspect = Mathf.Max(0.1f, _view.Camera.aspect);
            float halfHorizontalFov = Mathf.Atan(Mathf.Tan(halfFov) * aspect);
            Vector3 extents = bounds.extents;
            float radius = Mathf.Max(Mathf.Abs(bounds.center.x) + extents.x, Mathf.Abs(bounds.center.z) + extents.z);
            float margin = _settings.FramingMargin;
            float vertical = extents.y * margin / Mathf.Tan(halfFov) + radius;
            float horizontal = radius * margin / Mathf.Tan(halfHorizontalFov) + radius;
            _targetDistance = ClampDistance(Mathf.Max(vertical, horizontal));
            _targetFocusHeight = ClampFocus(bounds.center.y);
        }

        void Snap()
        {
            _azimuth = _targetAzimuth;
            _elevation = _targetElevation;
            _distance = _targetDistance;
            _focusHeight = _targetFocusHeight;
            Apply();
        }

        void Apply()
        {
            // Never below the floor: lift the elevation just enough at this distance and focus height.
            float floor = _settings.MinHeightAboveFloor;
            float elevation = _elevation;
            float minSine = (floor - _focusHeight) / Mathf.Max(1e-3f, _distance);
            if (Mathf.Sin(elevation * Mathf.Deg2Rad) < minSine)
            {
                elevation = Mathf.Asin(Mathf.Clamp(minSine, -1f, 1f)) * Mathf.Rad2Deg;
            }

            float azimuth = _azimuth * Mathf.Deg2Rad;
            float pitch = elevation * Mathf.Deg2Rad;
            var direction = new Vector3(Mathf.Sin(azimuth) * Mathf.Cos(pitch), Mathf.Sin(pitch), Mathf.Cos(azimuth) * Mathf.Cos(pitch));
            var focus = new Vector3(0f, _focusHeight, 0f);
            Vector3 position = focus + direction * _distance;
            Quaternion rotation = Quaternion.LookRotation(-direction, Vector3.up);
            if (position != Position || rotation != Rotation)
            {
                PoseRevision++;
            }

            Position = position;
            Rotation = rotation;
            _view.SetPose(position, rotation);
        }

        float ClampElevation(float degrees) => Mathf.Clamp(degrees, _settings.MinElevationDegrees, _settings.MaxElevationDegrees);

        float ClampDistance(float distance) => Mathf.Clamp(distance, _settings.MinDistance, _settings.MaxDistance);

        float ClampFocus(float height)
        {
            Bounds vehicle = _design.Vehicle;
            return Mathf.Clamp(height, 0f, Mathf.Max(vehicle.max.y, _hall.ClearHeight));
        }
    }
}
