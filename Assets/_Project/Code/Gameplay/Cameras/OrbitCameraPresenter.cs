using Spatium.Gameplay.Session;
using Spatium.Services.Input;
using UnityEngine;

namespace Spatium.Gameplay.Cameras
{
    /// <summary>
    /// The flight camera: runs the active view of the <c>V</c> cycle (<see cref="CameraModeTable"/>: CHASE, COCKPIT, DOWN — registered
    /// strategies, no per-view branching here), falls back to the first view when the active one is no longer offered, applies the
    /// view's lens and shot to the scene camera, and publishes the pose for audio and terrain. The external views share the orbit
    /// (<see cref="ChaseOrbit"/>) and the ground frame (<see cref="GroundFrame"/>), ticked here once a frame.
    /// </summary>
    public sealed class OrbitCameraPresenter : IFramePresenter, ICameraCommands, ICameraPose, ICameraModeReader, ICameraModeCommands, ICameraProjection
    {
        readonly CameraView _view;
        readonly ICameraInput _input;
        readonly ISessionInput _session;
        readonly Map.IViewMode _viewMode;
        readonly CameraModeTable _modes;
        readonly ChaseOrbit _orbit;
        readonly GroundFrame _ground;

        ICameraModeStrategy _current;
        CameraLens _lens;
        bool _lensSet;

        public OrbitCameraPresenter(CameraView view, ICameraInput input, ISessionInput session, Map.IViewMode viewMode, CameraModeTable modes,
            ChaseOrbit orbit, GroundFrame ground)
        {
            _view = view;
            _input = input;
            _session = session;
            _viewMode = viewMode;
            _modes = modes;
            _orbit = orbit;
            _ground = ground;
            _current = modes.First;
        }

        public Vector3 Position { get; private set; }

        public Vector3 Forward { get; private set; } = Vector3.forward;

        public CameraMode Mode => _current.Mode;

        public bool IsShown(CameraMode mode) => !_viewMode.MapOpen && _current.Mode == mode && _current.Available;

        public bool NearGround => _ground.NearGround;

        public void CycleMode() => Switch(_modes.Next(_current));

        public bool Select(CameraMode mode)
        {
            if (!_modes.TryGet(mode, out ICameraModeStrategy strategy) || !(strategy.Available || strategy == _modes.First))
            {
                return false;
            }

            Switch(strategy);
            return true;
        }

        public Vector2 PixelSize => _view.PixelSize;

        public bool TryProject(Vector3 scene, out Vector2 pixels, out float pixelsPerMetre) => _view.TryProject(scene, out pixels, out pixelsPerMetre);

        public void SetOrbit(float azimuthDegrees, float elevationDegrees, float distance) => _orbit.Set(azimuthDegrees, elevationDegrees, distance);

        public void Present(float frameSeconds)
        {
            _orbit.EnsureFramed();

            // The map has the screen: the flight camera rests and leaves the pointer to the map (the view is kept: M returns to it).
            _view.SetActive(!_viewMode.MapOpen);
            if (_viewMode.MapOpen)
            {
                return;
            }

            SessionInputFrame session = _session.Read();
            if (session.CameraMode)
            {
                CycleMode();
            }

            if (!_current.Available)
            {
                Switch(_modes.First);
            }

            _ground.Tick(frameSeconds);
            CameraShot shot = _current.Frame(new CameraFrameInput(frameSeconds, _input.Read(), session.CameraReset, _view.PixelSize.y));
            ApplyLens(_current.Lens);
            Position = shot.Position;
            Forward = shot.Rotation * Vector3.forward;
            _view.SetPose(shot.Position, shot.Rotation);
        }

        void Switch(ICameraModeStrategy next)
        {
            if (next == _current)
            {
                return;
            }

            _current = next;
            _current.Enter();
        }

        /// <summary>The view is driven only from the frame loop, never from construction (rules §3); a lens is applied when it changes.</summary>
        void ApplyLens(in CameraLens lens)
        {
            if (_lensSet && lens.Same(_lens))
            {
                return;
            }

            _lensSet = true;
            _lens = lens;
            _view.SetClipPlanes(lens.Near, lens.Far);
            _view.SetFieldOfView(lens.FieldOfView);
        }
    }
}
