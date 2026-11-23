using Spatium.Gameplay.Cockpit;
using Spatium.Gameplay.Hud;
using UnityEngine;

namespace Spatium.Gameplay.Cameras
{
    /// <summary>
    /// SPLASH (return UX §10.3–§10.4, gate B9): the splashdown moment's shot — from where the chase stood, the camera eases over
    /// <see cref="CameraRigSettings.SplashEaseSeconds"/> to a three-quarter view of the capsule and its canopy on the water (turned
    /// <see cref="CameraRigSettings.SplashTurnDegrees"/> round, <see cref="CameraRigSettings.SplashElevationDegrees"/> up,
    /// <see cref="CameraRigSettings.SplashDistance"/> out) and holds it while the summary shows. Offered only while the moment runs;
    /// reduce-motion cuts straight to the view. Focus-relative, so the bobbing capsule stays framed.
    /// </summary>
    public sealed class SplashCameraMode : ICameraModeStrategy
    {
        readonly ICameraFocus _focus;
        readonly ChaseOrbit _orbit;
        readonly GroundFrame _ground;
        readonly CameraRigSettings _settings;
        readonly ISplashMoment _moment;
        readonly IViewPreferences _preferences;
        Vector3 _startOffset = Vector3.back;

        public SplashCameraMode(ICameraFocus focus, ChaseOrbit orbit, GroundFrame ground, CameraRigSettings settings, ISplashMoment moment,
            IViewPreferences preferences)
        {
            _focus = focus;
            _orbit = orbit;
            _ground = ground;
            _settings = settings;
            _moment = moment;
            _preferences = preferences;
        }

        public CameraMode Mode => CameraMode.Splash;

        public bool Available => _moment.Active;

        public CameraLens Lens => new CameraLens(_settings.NearClip, _settings.FarClip, _settings.FieldOfView);

        /// <summary>Starts the ease from where the chase stands now.</summary>
        public void Enter()
        {
            Vector3 focus = _focus.FocusPoint;
            _startOffset = _orbit.Position(focus, _ground.Up, _ground.Reference) - focus;
        }

        public CameraShot Frame(in CameraFrameInput input)
        {
            Vector3 focus = _focus.FocusPoint;
            Vector3 up = _focus.LocalUp;
            Vector3 end = EndOffset(up);
            float t = _preferences.ReduceMotion ? 1f : Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_moment.Since / Mathf.Max(1e-3f, _settings.SplashEaseSeconds)));
            float startDistance = Mathf.Max(1e-3f, _startOffset.magnitude);
            Vector3 direction = Vector3.Slerp(_startOffset / startDistance, end.normalized, t);
            Vector3 position = focus + direction * Mathf.Lerp(startDistance, end.magnitude, t);
            return new CameraShot(position, Quaternion.LookRotation(focus - position, up));
        }

        /// <summary>The three-quarter view: the chase's bearing turned round, raised to the view's elevation, at its distance.</summary>
        Vector3 EndOffset(Vector3 up)
        {
            Vector3 flat = Vector3.ProjectOnPlane(_startOffset, up);
            if (flat.sqrMagnitude < 1e-6f)
            {
                flat = -_focus.LocalNorth;
            }

            Vector3 bearing = Quaternion.AngleAxis(_settings.SplashTurnDegrees, up) * flat.normalized;
            Vector3 side = Vector3.Cross(up, bearing).normalized;
            return Quaternion.AngleAxis(-_settings.SplashElevationDegrees, side) * bearing * _settings.SplashDistance;
        }
    }

    /// <summary>
    /// Cuts the flight camera to <see cref="SplashCameraMode"/> as each splashdown moment starts (gate B9); the pilot can still cycle away
    /// with <c>V</c>.
    /// </summary>
    public sealed class SplashCameraCue : Session.IFramePresenter
    {
        readonly ISplashMoment _moment;
        readonly ICameraModeCommands _camera;
        int _serial;

        public SplashCameraCue(ISplashMoment moment, ICameraModeCommands camera)
        {
            _moment = moment;
            _camera = camera;
        }

        public void Present(float frameSeconds)
        {
            if (_moment.Active && _moment.Serial != _serial)
            {
                _serial = _moment.Serial;
                _camera.Select(CameraMode.Splash);
            }
        }
    }
}
