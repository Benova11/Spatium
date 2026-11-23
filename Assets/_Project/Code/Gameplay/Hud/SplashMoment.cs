using Spatium.Core.Vehicles;
using Spatium.Gameplay.Cameras;
using Spatium.Gameplay.Session;

namespace Spatium.Gameplay.Hud
{
    /// <summary>
    /// The splashdown moment (UX return-and-entry §10.3–§10.4, gate B9): from the touchdown of a vehicle that comes down whole after
    /// this flight, the <c>CONTACT</c> chip and <c>SPLASHDOWN 8.6 m/s</c> show, the entry column collapses to its chutes line, the camera
    /// eases to a three-quarter view for <see cref="CameraRigSettings.SplashEaseSeconds"/> — then the summary is due. One timeline, read
    /// by the HUD, the camera and the summary; never by a loss or after a revert.
    /// </summary>
    public interface ISplashMoment
    {
        /// <summary>Down whole after this flight (until the vehicle changes, a restore, or it is lost).</summary>
        bool Active { get; }

        /// <summary>Seconds since the touchdown that started it.</summary>
        float Since { get; }

        /// <summary>Bumped each time a moment starts.</summary>
        int Serial { get; }

        /// <summary>The camera's ease done: the summary may show.</summary>
        bool SummaryDue { get; }
    }

    /// <inheritdoc cref="ISplashMoment"/>
    public sealed class SplashMoment : ISplashMoment, IFramePresenter
    {
        readonly IEntryHudModel _entry;
        readonly IFlightHudModel _hud;
        readonly CameraRigSettings _settings;
        int _splashSerial = -1;

        public SplashMoment(IEntryHudModel entry, IFlightHudModel hud, CameraRigSettings settings)
        {
            _entry = entry;
            _hud = hud;
            _settings = settings;
        }

        public bool Active { get; private set; }
        public float Since { get; private set; }
        public int Serial { get; private set; }
        public bool SummaryDue => Active && Since >= _settings.SplashEaseSeconds;

        public void Present(float frameSeconds)
        {
            TouchdownReport report = _entry.Splash;
            bool down = _hud.HasVehicle && !_hud.VehicleLost && _entry.Column == HudColumn.Entry && _entry.Down && report != null
                        && report.Outcome != TouchdownOutcome.Destroyed;
            if (down && (!Active || _entry.SplashSerial != _splashSerial))
            {
                _splashSerial = _entry.SplashSerial;
                Since = 0f;
                Serial++;
            }
            else if (down)
            {
                Since += frameSeconds;
            }

            Active = down;
        }
    }
}
