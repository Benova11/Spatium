using Spatium.Core.Vehicles;
using Spatium.Gameplay.Session;

namespace Spatium.Gameplay.Hud
{
    /// <summary>
    /// The landing's alert lines (planning UX §7.1, §7.3, §7.6), raised into the one feed (<see cref="IAlertSink"/>) from the landing
    /// read model: the STOP warning ("full thrust cannot stop above the terrain", replacing the impact warning below an airless body's
    /// surface-frame ceiling), stowed legs close to the ground, the live tip-over warning, and each finished touchdown with its cause
    /// and limit — a part broken during the touchdown folded into that line as one warning. Runs after <see cref="LandingHudModel"/>
    /// and before <see cref="AlertFeed"/> ranks the line.
    /// </summary>
    public sealed class LandingAlerts : IFramePresenter
    {
        readonly ILandingHudModel _landing;
        readonly IFlightHudModel _hud;
        readonly IAlertSink _sink;
        readonly HudSettings _settings;
        readonly IEntryHudModel _entry;
        int _touchdownSerial;

        public LandingAlerts(ILandingHudModel landing, IFlightHudModel hud, IAlertSink sink, HudSettings settings, IEntryHudModel entry)
        {
            _entry = entry;
            _landing = landing;
            _hud = hud;
            _sink = sink;
            _settings = settings;
        }

        public void Present(float frameSeconds)
        {
            bool live = _hud.HasVehicle && !_hud.VehicleLost && _landing.SurfaceColumn && !_landing.Landed;
            string body = _hud.ReferenceBodyName;
            // S6 UX gate blocker 1: only when the full-thrust stop (Core's, the thrust carrying the weight) ends below the terrain; its numbers are
            // that path's meeting with the ground, not a ballistic fall.
            bool unsafeStop = live && _landing.StopShown && _landing.StopLevel == ReadoutLevel.Warning && !double.IsNaN(_landing.TimeToImpact)
                && !double.IsNaN(_landing.StopImpactTime);
            _sink.Hold(AlertKind.StopUnsafe, AlertLevel.Warning, unsafeStop, body, _landing.StopImpactTime, _landing.StopImpactSpeed);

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
            if (report == null || message.Outcome == TouchdownOutcome.Destroyed || _entry.Column == HudColumn.Entry)
            {
                // A destruction is the vehicle-lost warning's line; a splashdown is the entry alerts' (UX return-and-entry §10.3).
                return;
            }

            // A part that broke during this touchdown is its cause's consequence: one warning line, not a second alert behind the badge.
            bool broke = _sink.TryTakeStructuralFailure(report.Time, out string broken);
            AlertLevel level = broke ? AlertLevel.Warning
                : message.Outcome == TouchdownOutcome.Landed ? AlertLevel.Advisory
                : message.Outcome == TouchdownOutcome.HardLanding ? AlertLevel.Caution
                : AlertLevel.Warning;
            bool within = message.Outcome == TouchdownOutcome.Landed;
            _sink.Raise(AlertKind.Touchdown, level, body, broke ? broken : string.Empty,
                within ? report.SinkRate : message.Value, within ? report.HorizontalSpeed : message.Limit, TouchdownAlertCode.Of(in message));
        }
    }
}
