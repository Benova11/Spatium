using Spatium.Core.Recovery;
using Spatium.Core.Simulation;
using Spatium.Gameplay.Planning;
using Spatium.Gameplay.Session;
using Spatium.Services.Input;

namespace Spatium.Gameplay.Hud
{
    /// <summary>The hint line's read model: the hint shown now (none when <see cref="HintKind.None"/>) and the numbers and body it quotes (Core's).</summary>
    public interface IHintFeed
    {
        HintKind Current { get; }

        /// <summary>A number the hint quotes (the corridor's target γ, rad; the drogues' Mach limit; 1 when the pad has a window), NaN when none.</summary>
        double Value { get; }

        /// <summary>A second number (the drogues' q limit, Pa; the tight dead-band's cost in coasting holds).</summary>
        double Value2 { get; }

        /// <summary>A third number (the coasting dead-band, rad).</summary>
        double Value3 { get; }

        /// <summary>The body the hint names (the shadow's, the one hiding the stations); empty when none.</summary>
        string Body { get; }
    }

    /// <summary>The hint feed's supporting sources as one dependency: the pad, the F1 key, the tunables, the clock and the systems facts.</summary>
    public sealed class HintSources
    {
        public HintSources(IPadWindowModel pad, IFlightInput input, HudSettings settings, ISimulationClock clock, HintSystemsFacts systems,
            Spatium.Services.Storage.IFlightSaveSections saves, HintPlayerFacts player)
        {
            Player = player;
            Saves = saves;
            Pad = pad;
            Input = input;
            Settings = settings;
            Clock = clock;
            Systems = systems;
        }

        public IPadWindowModel Pad { get; }
        public IFlightInput Input { get; }
        public HudSettings Settings { get; }
        public ISimulationClock Clock { get; }
        public HintSystemsFacts Systems { get; }

        /// <summary>The flight save's sections: the hint flags ride in the save (<see cref="HintSaveSection"/>).</summary>
        public Spatium.Services.Storage.IFlightSaveSections Saves { get; }

        /// <summary>The player's hint settings and the flight's autosaves (S6 T6b).</summary>
        public HintPlayerFacts Player { get; }
    }

    /// <summary>The hint facts from outside the flight (S6 T6b): the player's settings (hints on, shown again) and the autosaves taken.</summary>
    public sealed class HintPlayerFacts
    {
        public HintPlayerFacts(Spatium.Services.Settings.IUserSettings settings, ISimulationCheckpoints checkpoints)
        {
            Settings = settings;
            Checkpoints = checkpoints;
        }

        public Spatium.Services.Settings.IUserSettings Settings { get; }
        public ISimulationCheckpoints Checkpoints { get; }

        /// <summary>An autosave of this flight other than the launch's exists (§13 #7).</summary>
        public bool Autosaved
        {
            get
            {
                var list = Checkpoints.Checkpoints;
                for (int i = 0; i < list.Count; i++)
                {
                    if (list[i].Kind != CheckpointKind.Launch)
                    {
                        return true;
                    }
                }

                return false;
            }
        }
    }

    /// <summary>
    /// The hint system (UX return-and-entry §14, planning UX §10 format; UX gate B2; living vehicle §13): each frame it gathers the facts the
    /// trigger table reads (<see cref="HintConditions"/>, from the flight, pad, landing, entry and return-plan read models and Core's systems
    /// read-outs) and runs <see cref="HintScheduler"/> on <see cref="HintRules"/> — which also says what each hint quotes. Each hint once per
    /// flight, cleared after its lifetime (real or simulation time, the faster), at its phase's end or with the vehicle or crew lost; <c>F1</c>
    /// dismisses it or recalls the last. The one latch it keeps is the last body orbited (closed orbit or landed after launch), which tells the
    /// return coast from the way out.
    /// </summary>
    public sealed class HintFeed : IHintFeed, IFramePresenter
    {
        readonly IEntryHudModel _entry;
        readonly ILandingHudModel _landing;
        readonly IReturnPlanModel _return;
        readonly IFlightHudModel _hud;
        readonly HintSources _sources;
        readonly HintScheduler _scheduler = new HintScheduler();
        string _orbited = string.Empty;
        double _lastTime = double.NaN;
        int _hintResets;

        public HintFeed(IEntryHudModel entry, ILandingHudModel landing, IReturnPlanModel returnPlan, IFlightHudModel hud, HintSources sources)
        {
            _entry = entry;
            _landing = landing;
            _return = returnPlan;
            _hud = hud;
            _sources = sources;
            sources.Saves.Register(new HintSaveSection(_scheduler));
            // "Show hints again" counts over the run: only a click during this flight clears its flags (not one from an earlier screen).
            _hintResets = sources.Player.Settings.HintResets;
        }

        public HintKind Current => _scheduler.Current;
        public double Value => _scheduler.Quote.Value;
        public double Value2 => _scheduler.Quote.Value2;
        public string Body => _scheduler.Quote.Body;
        public double Value3 => _scheduler.Quote.Value3;

        public void Present(float frameSeconds)
        {
            HudSettings settings = _sources.Settings;
            double now = _sources.Clock.Time;
            double simSeconds = double.IsNaN(_lastTime) ? 0 : System.Math.Max(0, now - _lastTime);
            _lastTime = now;
            bool launched = !double.IsNaN(_hud.MissionElapsed) && !_sources.Pad.OnPad;
            _sources.Systems.Refresh(launched);
            if (_sources.Player.Settings.HintResets != _hintResets)
            {
                // Settings: "Show hints again" (UX §12).
                _hintResets = _sources.Player.Settings.HintResets;
                _scheduler.ClearGiven();
            }

            HintConditions conditions = Gather(launched);
            _scheduler.Update(in conditions, frameSeconds, simSeconds, _sources.Input.Read().Hint, settings.HintSeconds, settings.HintWarpLimit);
        }

        HintConditions Gather(bool launched)
        {
            bool landedAirless = launched && _landing.Landed && !(_hud.AtmosphereHeight > 0);
            bool lost = _hud.VehicleLost || _sources.Systems.CrewLost;
            if (!lost && launched && (landedAirless || (_hud.InFlight && _hud.ClosedOrbit && !_hud.Suborbital)))
            {
                _orbited = _hud.ReferenceBodyName;
            }

            ParachuteSetReadout drogue = DrogueSet(out bool hasDrogue);
            return new HintConditions
            {
                VehicleLost = lost,
                WarpRate = _sources.Clock.WarpRate,
                OnPad = _sources.Pad.OnPad,
                PadHasWindow = _sources.Pad.HasWindow,
                LandedAirless = landedAirless,
                ReferenceBody = _hud.ReferenceBodyName,
                NodeEntryBody = _return.NodeEntry.HasEntry ? _return.BodyName(_return.NodeEntry) : string.Empty,
                PathEntryBody = _entry.Prediction.HasEntry ? _return.BodyName(_entry.Prediction) : string.Empty,
                OrbitedBody = _orbited,
                TimeToInterface = _entry.TimeToInterface,
                ReturnCoastAhead = _sources.Settings.ReturnCoastHintAhead,
                Thrusting = _hud.Thrust > 0,
                CorridorShown = _entry.CorridorShown || _return.NodeEntry.HasEntry,
                GaugeCorridorTarget = _entry.CorridorShown ? _entry.Corridor.Target : _return.CorridorOf(_return.NodeEntry).Target,
                PathCorridorTarget = _entry.Corridor.Target,
                PrepShown = _entry.Prep.Shown,
                EntryRegime = _entry.Column == HudColumn.Entry,
                Captured = _entry.Captured,
                Down = _entry.Down,
                SkipPredicted = _entry.Guidance.SkipPredicted,
                DrogueInEnvelope = hasDrogue && drogue.State == Spatium.Core.Vehicles.ParachuteCanopyState.Packed && drogue.InsideEnvelope,
                DrogueMaxMach = hasDrogue ? drogue.Limits.MaxMach : double.NaN,
                DrogueMaxDynamicPressure = hasDrogue ? drogue.Limits.MaxDynamicPressure : double.NaN,
                Systems = _sources.Systems.State,
                Autosaved = launched && _sources.Player.Autosaved,
                Muted = !_sources.Player.Settings.Hints,
            };
        }

        /// <summary>The drogues: the first of several sets (Core's order); a single set is the mains.</summary>
        ParachuteSetReadout DrogueSet(out bool found)
        {
            found = _entry.Chutes.Count > 1;
            return found ? _entry.Chutes[0] : default;
        }
    }
}
