using Spatium.Core.Recovery;
using Spatium.Gameplay.Planning;
using Spatium.Gameplay.Session;
using Spatium.Services.Input;

namespace Spatium.Gameplay.Hud
{
    /// <summary>The hint line's read model: the hint shown now (none when <see cref="HintKind.None"/>) and the numbers it quotes (Core's).</summary>
    public interface IHintFeed
    {
        HintKind Current { get; }

        /// <summary>A number the hint quotes (the corridor's target γ, rad; the drogues' Mach limit; 1 when the pad has a window), NaN when none.</summary>
        double Value { get; }

        /// <summary>A second number (the drogues' q limit, Pa).</summary>
        double Value2 { get; }
    }

    /// <summary>
    /// The hint system (UX return-and-entry §14, planning UX §10 format; UX gate B2): each frame it gathers the facts the trigger table reads
    /// (<see cref="HintConditions"/>, from the flight, pad, landing, entry and return-plan read models — Core's numbers) and runs
    /// <see cref="HintScheduler"/> on <see cref="HintRules"/>: each hint once per session (in memory until saves carry it, M6), cleared after
    /// its lifetime, at its phase's end or with the vehicle lost; <c>F1</c> dismisses it or recalls the last. The one latch it keeps is the
    /// last body orbited (closed orbit or landed after launch), which tells the return coast from the way out.
    /// </summary>
    public sealed class HintFeed : IHintFeed, IFramePresenter
    {
        readonly IEntryHudModel _entry;
        readonly ILandingHudModel _landing;
        readonly IReturnPlanModel _return;
        readonly IFlightHudModel _hud;
        readonly IPadWindowModel _pad;
        readonly IFlightInput _input;
        readonly HudSettings _settings;
        readonly HintScheduler _scheduler = new HintScheduler();
        string _orbited = string.Empty;

        public HintFeed(IEntryHudModel entry, ILandingHudModel landing, IReturnPlanModel returnPlan, IFlightHudModel hud, IPadWindowModel pad,
            IFlightInput input, HudSettings settings)
        {
            _entry = entry;
            _landing = landing;
            _return = returnPlan;
            _hud = hud;
            _pad = pad;
            _input = input;
            _settings = settings;
        }

        public HintKind Current => _scheduler.Current;
        public double Value { get; private set; } = double.NaN;
        public double Value2 { get; private set; } = double.NaN;

        public void Present(float frameSeconds)
        {
            HintConditions conditions = Gather();
            if (_scheduler.Update(in conditions, frameSeconds, _input.Read().Hint, _settings.HintSeconds))
            {
                Quote(_scheduler.Current);
            }
        }

        HintConditions Gather()
        {
            bool launched = !double.IsNaN(_hud.MissionElapsed) && !_pad.OnPad;
            bool landedAirless = launched && _landing.Landed && !(_hud.AtmosphereHeight > 0);
            bool lost = _hud.VehicleLost;
            if (!lost && launched && (landedAirless || (_hud.InFlight && _hud.ClosedOrbit && !_hud.Suborbital)))
            {
                _orbited = _hud.ReferenceBodyName;
            }

            ParachuteSetReadout drogue = DrogueSet(out bool hasDrogue);
            return new HintConditions
            {
                VehicleLost = lost,
                OnPad = _pad.OnPad,
                LandedAirless = landedAirless,
                ReferenceBody = _hud.ReferenceBodyName,
                NodeEntryBody = _return.NodeEntry.HasEntry ? _return.BodyName(_return.NodeEntry) : string.Empty,
                PathEntryBody = _entry.Prediction.HasEntry ? _return.BodyName(_entry.Prediction) : string.Empty,
                OrbitedBody = _orbited,
                TimeToInterface = _entry.TimeToInterface,
                ReturnCoastAhead = _settings.ReturnCoastHintAhead,
                Thrusting = _hud.Thrust > 0,
                CorridorShown = _entry.CorridorShown || _return.NodeEntry.HasEntry,
                PrepShown = _entry.Prep.Shown,
                EntryRegime = _entry.Column == HudColumn.Entry,
                Captured = _entry.Captured,
                Down = _entry.Down,
                SkipPredicted = _entry.Guidance.SkipPredicted,
                DrogueInEnvelope = hasDrogue && drogue.State == Spatium.Core.Vehicles.ParachuteCanopyState.Packed && drogue.InsideEnvelope,
            };
        }

        /// <summary>The drogues: the first of several sets (Core's order); a single set is the mains.</summary>
        ParachuteSetReadout DrogueSet(out bool found)
        {
            found = _entry.Chutes.Count > 1;
            return found ? _entry.Chutes[0] : default;
        }

        /// <summary>The numbers the hint now shown quotes (Core's: the corridor's target, the drogues' limits; whether the pad has a window).</summary>
        void Quote(HintKind kind)
        {
            Value = Value2 = double.NaN;
            switch (kind)
            {
                case HintKind.FirstCorridorGauge:
                    Value = _entry.CorridorShown ? _entry.Corridor.Target : _return.CorridorOf(_return.NodeEntry).Target;
                    break;
                case HintKind.FirstReturnCoast:
                    Value = _entry.Corridor.Target;
                    break;
                case HintKind.DrogueSafe:
                    ParachuteSetReadout drogue = DrogueSet(out bool found);
                    Value = found ? drogue.Limits.MaxMach : double.NaN;
                    Value2 = found ? drogue.Limits.MaxDynamicPressure : double.NaN;
                    break;
                case HintKind.Pad:
                    Value = _pad.HasWindow ? 1 : 0;
                    break;
            }
        }
    }
}
