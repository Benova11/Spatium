using Spatium.Core.Math;
using Spatium.Gameplay.Hud;
using Spatium.Gameplay.Session;
using Spatium.Services.Input;
using UnityEngine;

namespace Spatium.Gameplay.Cockpit
{
    /// <summary>What the panel's instruments read, as one dependency (rules §1): the HUD's read models, the alert feed and the keys.</summary>
    public sealed class CockpitInstrumentSources
    {
        public CockpitInstrumentSources(IFlightHudModel flight, ILandingHudModel landing, IAlertFeed alerts, IFlightInput keys, ISessionInput session,
            Spatium.Core.Recovery.IParachuteReadouts chutes, ISystemsReadModel systems)
        {
            Systems = systems;
            Chutes = chutes;
            Flight = flight;
            Landing = landing;
            Alerts = alerts;
            Keys = keys;
            Session = session;
        }

        public IFlightHudModel Flight { get; }
        public ILandingHudModel Landing { get; }
        public IAlertFeed Alerts { get; }
        public IFlightInput Keys { get; }
        public ISessionInput Session { get; }
        public Spatium.Core.Recovery.IParachuteReadouts Chutes { get; }

        /// <summary>The bus: on a dead one the lamps go dark (UX living-vehicle §9).</summary>
        public ISystemsReadModel Systems { get; }

        /// <summary>The panel has power: anything but a dead bus (ground power and a vehicle without a power model count as powered).</summary>
        public bool Powered => !(Systems.HasPower && !Systems.Power.Ground && !Systems.Power.BusUp);
    }

    /// <summary>
    /// Drives the interior's instruments while it is shown (return UX §11.2, §11.4), through the view's setters only: the caution and
    /// event lamps (<see cref="CockpitLampRules"/>), the G meter's needle (lagged like a damped movement) and its max-hold needle (the
    /// flight's peak, tracked whether or not the cockpit is on screen), the hand controller deflected by the attitude keys, and the
    /// panel lighting (<c>F4</c> in the cockpit: displays, lamps and floodlights from the settings' level for the mode). Runs after the
    /// alert feed. The chute-arm switch has a setter on the view and no source yet; the plasma light is CockpitPlasmaLightPresenter's.
    /// </summary>
    public sealed class CockpitInstrumentsPresenter : IFramePresenter
    {
        readonly ICockpitInterior _interior;
        readonly CockpitInstrumentSources _sources;
        readonly CockpitSettings _settings;
        readonly IPanelLighting _lighting;
        readonly IPanelLightingCommands _lightingCommands;
        readonly ICockpitSeat _seat;

        CockpitInteriorView _lit;
        Spatium.Core.Vehicles.VehicleId _peakOf;
        readonly Spatium.Core.Recovery.ParachuteSetReadout[] _chutes = new Spatium.Core.Recovery.ParachuteSetReadout[4];
        PanelLightMode _litMode;
        float _gShown;
        float _gPeak;

        public CockpitInstrumentsPresenter(ICockpitInterior interior, CockpitInstrumentSources sources, CockpitSettings settings,
            IPanelLighting lighting, IPanelLightingCommands lightingCommands, ICockpitSeat seat)
        {
            _seat = seat;
            _interior = interior;
            _sources = sources;
            _settings = settings;
            _lighting = lighting;
            _lightingCommands = lightingCommands;
        }

        public void Present(float frameSeconds)
        {
            IFlightHudModel flight = _sources.Flight;
            double felt = flight.HasVehicle && !flight.VehicleLost ? flight.ProperAcceleration / PhysicalConstants.StandardGravity : double.NaN;
            float g = double.IsNaN(felt) ? 0f : (float)felt;
            // The max-hold needle is the flight's: it starts over when the seat is another vehicle's.
            if (_seat.Available && _seat.Vehicle != _peakOf)
            {
                _peakOf = _seat.Vehicle;
                _gPeak = 0f;
            }

            _gPeak = Mathf.Max(_gPeak, g);
            float blend = 1f - Mathf.Exp(-frameSeconds / Mathf.Max(1e-3f, _settings.GNeedleSeconds));
            _gShown = Mathf.Lerp(_gShown, g, blend);

            if (!_interior.Shown)
            {
                _lit = null;
                return;
            }

            if (_sources.Session.Read().PanelLighting)
            {
                _lightingCommands.Cycle();
            }

            CockpitInteriorView view = _interior.View;
            ApplyLighting(view);
            IAlertFeed alerts = _sources.Alerts;
            // UX living-vehicle §9: a dead bus darkens every lamp (the separation pyros and the chutes keep their own batteries, not the panel).
            bool powered = _sources.Powered;
            view.SetLamp(CockpitLamp.MasterAlarm, powered && CockpitLampRules.MasterAlarm(alerts.HasAlert, alerts.HighestLevel));
            view.SetLamp(CockpitLamp.MasterCaution, powered && CockpitLampRules.MasterCaution(alerts.HasAlert, alerts.HighestLevel));
            view.SetLamp(CockpitLamp.Contact, powered && _sources.Landing.Contact);
            view.SetLamp(CockpitLamp.Stage, powered && CockpitLampRules.Stage(alerts.IsActive(AlertKind.PropellantDepleted), flight.Staging.Activation));
            view.SetGMeter(_gShown, _gPeak);

            // DROGUE and MAIN out of their packs, and the chute-arm switch on the capsule's barometric arm (Core's read-out).
            bool armed = false;
            int sets = _seat.Available ? _sources.Chutes.Read(_seat.Vehicle, _chutes, out armed) : 0;
            armed &= sets > 0;
            view.SetLamp(CockpitLamp.Drogue, powered && sets > 0 && CockpitLampRules.ChuteOut(_chutes[0].State));
            view.SetLamp(CockpitLamp.Main, powered && sets > 1 && CockpitLampRules.ChuteOut(_chutes[1].State));
            view.SetChuteArm(armed);

            // W is nose down (stick forward), Q/E roll, A/D yaw (twist).
            FlightInputFrame keys = _sources.Keys.Read();
            view.SetHandController(-keys.Pitch, keys.Roll, keys.Yaw);
        }

        void ApplyLighting(CockpitInteriorView view)
        {
            PanelLightMode mode = _lighting.Mode;
            if (view == _lit && mode == _litMode)
            {
                return;
            }

            _lit = view;
            _litMode = mode;
            PanelLightLevel level = _settings.Level(mode);
            view.SetDisplayBrightness(level.displayBrightness);
            view.SetLampBrightness(level.lampBrightness);
            view.SetFloodlights(level.panelFloodLumens, level.floodLumens);
        }
    }
}
