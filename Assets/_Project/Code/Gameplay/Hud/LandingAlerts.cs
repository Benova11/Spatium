using Spatium.Core.Vehicles;
using Spatium.Gameplay.Session;

namespace Spatium.Gameplay.Hud
{
    /// <summary>
    /// The landing's alert lines (planning UX §7.1, §7.3, §7.6), raised into the one feed (<see cref="IAlertSink"/>) from the landing
    /// read model: the STOP warning ("full thrust cannot stop above the terrain", replacing the impact warning below an airless body's
    /// surface-frame ceiling), stowed legs close to the ground, the live tip-over warning, and each finished touchdown with its cause
    /// and limit. Runs after <see cref="LandingHudModel"/> and before <see cref="AlertFeed"/> ranks the line.
    /// </summary>
    public sealed class LandingAlerts : IFramePresenter
    {
        readonly ILandingHudModel _landing;
        readonly IFlightHudModel _hud;
        readonly IAlertSink _sink;
        readonly HudSettings _settings;
        int _touchdownSerial;

        public LandingAlerts(ILandingHudModel landing, IFlightHudModel hud, IAlertSink sink, HudSettings settings)
        {
            _landing = landing;
            _hud = hud;
            _sink = sink;
            _settings = settings;
        }

        public void Present(float frameSeconds)
        {
            bool live = _hud.HasVehicle && !_hud.VehicleLost && _landing.SurfaceColumn && !_landing.Landed;
            string body = _hud.ReferenceBodyName;
            bool unsafeStop = live && _landing.StopShown && _landing.StopLevel == ReadoutLevel.Warning && !double.IsNaN(_landing.TimeToImpact);
            _sink.Hold(AlertKind.StopUnsafe, AlertLevel.Warning, unsafeStop, body, _landing.TimeToImpact, _landing.ImpactSpeed);

            bool stowed = live && _landing.Legs.Count > 0 && _landing.LegsSummary <= LegState.Stowing && _landing.RadarAltitude < _settings.LegsStowedBelow;
            _sink.Hold(AlertKind.LegsStowed, AlertLevel.Caution, stowed, body, _landing.RadarAltitude, double.NaN);

            bool tipping = _hud.HasVehicle && !_hud.VehicleLost && _landing.Contact && _landing.Tipping;
            _sink.Hold(AlertKind.Tipping, AlertLevel.Warning, tipping, body, _landing.Tilt, _landing.TipAngleLimit);

            if (_landing.TouchdownSerial != _touchdownSerial)
            {
                _touchdownSerial = _landing.TouchdownSerial;
                RaiseTouchdown(body);
            }
        }

        void RaiseTouchdown(string body)
        {
            TouchdownMessage message = _landing.TouchdownMessage;
            TouchdownReport report = _landing.Touchdown;
            if (report == null || message.Outcome == TouchdownOutcome.Destroyed)
            {
                // A destruction is the vehicle-lost warning's line.
                return;
            }

            AlertLevel level = message.Outcome == TouchdownOutcome.Landed ? AlertLevel.Advisory
                : message.Outcome == TouchdownOutcome.HardLanding ? AlertLevel.Caution
                : AlertLevel.Warning;
            int legCode = message.LegCause == TouchdownLimit.LegBottomed ? 1 : message.LegCause == TouchdownLimit.LegOverloaded ? 2 : 0;
            int code = (int)message.Outcome * 1000 + (int)message.Cause * 10 + legCode;
            bool within = message.Outcome == TouchdownOutcome.Landed;
            _sink.Raise(AlertKind.Touchdown, level, body, message.Leg > 0 ? message.Leg.ToString(System.Globalization.CultureInfo.InvariantCulture) : string.Empty,
                within ? report.SinkRate : message.Value, within ? report.HorizontalSpeed : message.Limit, code);
        }
    }
}
