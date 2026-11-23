using System.Collections.Generic;
using Spatium.Core.Flight;
using Spatium.Core.Math;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Hud;
using Spatium.Gameplay.Session;
using Spatium.Services.Input;
using Spatium.UI.Elements;
using Spatium.UI.Formatting;
using UnityEngine;

namespace Spatium.UI.Hud
{
    /// <summary>
    /// Drives <see cref="FlightHudView"/> from <see cref="IFlightHudModel"/> and <see cref="IAlertFeed"/> each frame (rules §6):
    /// formats through <see cref="IUnitFormatter"/> and touches a label only when its text changed (no steady-state
    /// garbage), runs the recede state machine (spec §2.4), and turns the view's intents into commands.
    /// </summary>
    public sealed class FlightHudPresenter : IFramePresenter
    {
        const float FrameFlashSeconds = 0.6f;

        readonly FlightHudView _view;
        readonly IFlightHudModel _model;
        readonly IAlertFeed _alerts;
        readonly IUnitFormatter _format;
        readonly HudInputs _inputs;
        readonly HudCommands _commands;

        readonly HudRecede _recede = new HudRecede();
        readonly AlertText _alertText;
        readonly WarpLimitText _warpReason;
        readonly ProgramChipText _chip = new ProgramChipText();
        readonly FormattedValue[] _fields = new FormattedValue[System.Enum.GetValues(typeof(HudText)).Length];
        bool _initialised;
        double _lastWarpRequested = -1;
        int _lastRung = -2, _lastRequestedRung = -2, _lastHold = -1, _lastAlertLevel = -2, _lastOthers = -1;
        string _lastDatum, _lastSpeedBody, _lastAltBody;
        HudPresence _lastPresence = (HudPresence)(-1);
        SpeedFrame _lastFrame = (SpeedFrame)(-1);
        bool _lastAscent;
        string _lastChip = string.Empty;
        bool _lastAlertAction;
        float _lastSafeInset = -1f;
        bool _lastHidden, _lastMap, _lastFlash;
        float _flash;

        public FlightHudPresenter(FlightHudView view, IFlightHudModel model, IAlertFeed alerts, IUnitFormatter format,
            HudInputs inputs, HudCommands commands)
        {
            _view = view;
            _model = model;
            _alerts = alerts;
            _format = format;
            _inputs = inputs;
            _commands = commands;
            _alertText = new AlertText(format);
            _warpReason = new WarpLimitText(format);
        }

        public void Present(float frameSeconds)
        {
            if (!_view.TryBind())
            {
                return;
            }

            if (!_initialised)
            {
                Initialise();
            }

            SessionInputFrame session = _inputs.Session.Read();
            FlightInputFrame flight = _inputs.Flight.Read();
            if (session.HideHud)
            {
                _inputs.Visibility.Toggle();
            }

            if (session.FrameToggle)
            {
                _commands.Hud.ToggleSpeedFrame();
            }

            PresentRootState();
            PresentTime();
            PresentWarp();
            PresentFlight();
            PresentAir();
            PresentLoad();
            PresentAlert();
            PresentRecede(frameSeconds, flight);
        }

        void Initialise()
        {
            _initialised = true;
            IReadOnlyList<double> rungs = _commands.Ladder.Rungs;
            var labels = new string[rungs.Count];
            for (int i = 0; i < rungs.Count; i++)
            {
                labels[i] = _format.WarpRung(rungs[i]);
            }

            _view.BuildRungs(labels, _commands.Ladder.PhysicsRungCount - 1);
            _view.BuildHoldChips(HoldTable.Labels);
            _view.RungClicked += index => _commands.Warp.SetRate(_commands.Ladder.Rungs[index]);
            _view.HoldClicked += index => _commands.Flight.SetHoldMode(HoldTable.Modes[index]);
            _view.FrameToggleClicked += () => _commands.Hud.ToggleSpeedFrame();
            _view.ThrottleDragged += fraction => _commands.Flight.SetThrottle(fraction);
            _view.AlertActionClicked += () => _commands.Reverts.RevertToLaunch();
            _view.SetRegionClass(HudRegion.AlertAction, "alert-action--none", true);
        }

        FormattedValue Field(HudText id)
        {
            // An array indexed by the enum: no dictionary lookups (or enum-key boxing) per frame.
            return _fields[(int)id] ??= new FormattedValue();
        }

        /// <summary>Shows a formatted value (and its unit label, if it has one) when the text changed.</summary>
        void Show(HudText id, bool changed, HudText unit = (HudText)(-1))
        {
            if (!changed)
            {
                return;
            }

            FormattedValue field = Field(id);
            _view.SetText(id, field.Text);
            if ((int)unit >= 0)
            {
                _view.SetText(unit, field.Unit);
            }
        }

        void SetIfChanged(ref string last, string value, HudText id)
        {
            if (!ReferenceEquals(last, value))
            {
                last = value;
                _view.SetText(id, value ?? string.Empty);
            }
        }

        void PresentRootState()
        {
            bool hidden = _inputs.Visibility.Hidden;
            if (hidden != _lastHidden)
            {
                _lastHidden = hidden;
                _view.SetRegionClass(HudRegion.Root, "hud--hidden", hidden);
            }

            // Spec §2.1: on screens wider than 16:9 the HUD keeps a centred 16:9 box.
            Vector2 panel = _view.PanelSize;
            float inset = panel.y > 0 ? Mathf.Max(0f, (panel.x - panel.y * 16f / 9f) * 0.5f) : 0f;
            if (Mathf.Abs(inset - _lastSafeInset) > 0.5f)
            {
                _lastSafeInset = inset;
                _view.SetSideInset(inset);
            }

            bool map = _inputs.ViewMode.MapOpen;
            if (map != _lastMap)
            {
                _lastMap = map;
                _view.SetRegionClass(HudRegion.Root, "hud--map", map);
            }
        }

        void PresentTime()
        {
            // UX gate N2: paused, the clock keeps its time and the warp field reads PAUSED (not a second PAUSED over WARP ×0).
            // On the pad (first 30 seconds): PAD · T− the launch window, or PAD without one.
            if (_inputs.Pad.OnPad)
            {
                bool window = _inputs.Pad.HasWindow;
                if (_format.TimeTo(window ? _inputs.Pad.TimeToWindow : double.NaN, _padTime) || !_padShown || window != _padWindow)
                {
                    _view.SetText(HudText.Met, window ? "PAD · T− " + _padTime.Text : "PAD");
                }

                _padShown = true;
                _padWindow = window;
            }
            else
            {
                bool changed = _format.MissionClock(_model.MissionElapsed, Field(HudText.Met));
                Show(HudText.Met, changed || _padShown);
                _padShown = false;
            }

            Show(HudText.Utc, _format.Utc(_model.SimTime, Field(HudText.Utc)));
        }

        readonly FormattedValue _padTime = new FormattedValue();
        bool _padShown, _padWindow;

        bool _pausedShown;

        void PresentWarp()
        {
            if (_model.Paused)
            {
                if (!_pausedShown)
                {
                    _pausedShown = true;
                    _view.SetText(HudText.WarpRate, "PAUSED");
                }
            }
            else
            {
                Show(HudText.WarpRate, _format.WarpRate(_model.WarpEffective, Field(HudText.WarpRate)) || _pausedShown);
                _pausedShown = false;
            }

            IReadOnlyList<double> rungs = _commands.Ladder.Rungs;
            int current = Rung(rungs, _model.WarpEffective);
            int requested = Rung(rungs, _model.WarpRequested);
            int allowed = Rung(rungs, _model.WarpLimitMax);
            if (current != _lastRung || requested != _lastRequestedRung || allowed != _lastAllowedRung)
            {
                _lastRung = current;
                _lastRequestedRung = requested;
                _lastAllowedRung = allowed;
                for (int i = 0; i < rungs.Count; i++)
                {
                    // Spec §4: rungs above the limit dimmed, a tick on the highest one allowed.
                    _view.SetRungClass(i, "rung--current", i == current);
                    _view.SetRungClass(i, "rung--requested", i == requested && requested != current);
                    _view.SetRungClass(i, "rung--limited", i > allowed);
                    _view.SetRungClass(i, "rung--edge", i == allowed && allowed < rungs.Count - 1);
                }
            }

            WarpLimitReason reason = _model.WarpLimitReason;
            if (_warpReason.Update(reason, _model.WarpLimitBody, _model.WarpLimitAltitude, _model.WarpLimitVehicle) || reason != _lastReason)
            {
                _lastReason = reason;
                bool none = reason == WarpLimitReason.None;
                _view.SetText(HudText.WarpReason, none ? string.Empty : "max " + _format.WarpRung(_model.WarpLimitMax) + "x - " + _warpReason.Text);
                _view.SetRegionClass(HudRegion.WarpReason, "warp-reason--empty", none);
            }
            else if (reason != WarpLimitReason.None && _model.WarpLimitMax != _lastLimitMax)
            {
                _view.SetText(HudText.WarpReason, "max " + _format.WarpRung(_model.WarpLimitMax) + "x - " + _warpReason.Text);
            }

            _lastLimitMax = _model.WarpLimitMax;
        }

        WarpLimitReason _lastReason = (WarpLimitReason)(-1);
        double _lastLimitMax = -1;
        int _lastAllowedRung = -2;

        static int Rung(IReadOnlyList<double> rungs, double rate)
        {
            if (rate <= 0)
            {
                return -1;
            }

            int index = 0;
            for (int i = 0; i < rungs.Count; i++)
            {
                if (rungs[i] <= rate * 1.0000001)
                {
                    index = i;
                }
            }

            return index;
        }

        void PresentFlight()
        {
            SpeedFrame frame = _model.Frame;
            if (frame != _lastFrame)
            {
                _lastFrame = frame;
                _view.SetText(HudText.SpeedFrame, SpeedFrameText.Word(frame));
                _view.SetFrame(frame == SpeedFrame.Surface);
            }

            if (_model.FrameChanged)
            {
                _flash = FrameFlashSeconds;
            }

            bool flash = _flash > 0;
            if (flash != _lastFlash)
            {
                _lastFlash = flash;
                _view.SetRegionClass(HudRegion.SpeedFrameTag, "frame-tag--flash", flash);
            }

            SetIfChanged(ref _lastSpeedBody, _model.ReferenceBodyName, HudText.SpeedBody);
            SetIfChanged(ref _lastAltBody, _model.ReferenceBodyName, HudText.AltBody);
            SetIfChanged(ref _lastDatum, _model.DatumLabel, HudText.AltDatum);
            Show(HudText.SpeedValue, _format.Speed(_model.Speed, Field(HudText.SpeedValue)), HudText.SpeedUnit);
            Show(HudText.VsValue, _format.SignedSpeed(_model.VerticalSpeed, Field(HudText.VsValue)), HudText.VsUnit);
            Show(HudText.AltValue, _format.Distance(_model.Altitude, Field(HudText.AltValue)), HudText.AltUnit);
            Show(HudText.ThrValue, _format.Percent(_model.ThrottleCommand, Field(HudText.ThrValue)));
            Show(HudText.TwrValue, _format.Ratio(_model.ThrustToWeight, Field(HudText.TwrValue)));
            Show(HudText.AccValue, _format.Gravities(_model.ProperAcceleration, Field(HudText.AccValue)));

            HudAttitude attitude = _model.Attitude;
            bool valid = _model.HasVehicle && !_model.VehicleLost;
            Show(HudText.HdgValue, _format.Heading(valid ? attitude.Angles.Heading : double.NaN, Field(HudText.HdgValue)));
            Show(HudText.PitValue, _format.Pitch(valid ? attitude.Angles.Pitch : double.NaN, Field(HudText.PitValue)));
            Show(HudText.RolValue, _format.Roll(valid ? attitude.Angles.Roll : double.NaN, Field(HudText.RolValue)));

            int hold = HoldTable.IndexOf(_model.HoldMode);
            _view.SetBall(HudBall.Pose(attitude, valid, _model.HoldMode, _inputs.Planning));
            _view.SetThrottle((float)(double.IsNaN(_model.ThrottleActual) ? 0 : _model.ThrottleActual), (float)_model.ThrottleCommand);

            Spatium.Core.Flight.ProgramStatus program = _model.Program;
            bool programRunning = program.IsRunning;
            if (programRunning != _lastAscent)
            {
                _lastAscent = programRunning;
                _view.SetRegionClass(HudRegion.AscentChip, "chip--ascent-engaged", _lastAscent);
            }

            // The chip names the program and its phase (planning UX §6.1 "PROG [EXEC v]"); its list and the PROGRAM block are ProgramHudPresenter's.
            string chip = _chip.For(in program, _model.ProgramSelection);
            if (!string.Equals(chip, _lastChip, System.StringComparison.Ordinal))
            {
                _lastChip = chip;
                _view.SetRegionText(HudRegion.AscentChip, chip);
            }

            if (hold != _lastHold)
            {
                _lastHold = hold;
                for (int i = 0; i < HoldTable.Modes.Length; i++)
                {
                    _view.SetChipClass(i, "chip--engaged", i == hold);
                }
            }

            // Planning UX §6.3: the MNV chip appears once a node exists (and stays while it is the held mode).
            bool manoeuvre = _inputs.Planning.Burn.HasNode || hold == HoldTable.ManoeuvreChip;
            if (manoeuvre != _lastManoeuvreChip)
            {
                _lastManoeuvreChip = manoeuvre;
                _view.SetChipClass(HoldTable.ManoeuvreChip, "chip--hidden", !manoeuvre);
            }
        }

        /// <summary>
        /// The speed block's air data (spec §2.7): Mach, q, angle of attack and the max-Q marker, shown only in air and coloured
        /// with the aerodynamic-load caution; the throttle's reason while the ascent program holds it for the max-Q bucket.
        /// </summary>
        void PresentAir()
        {
            bool air = _model.InAir;
            if (air != _lastAir)
            {
                _lastAir = air;
                _view.SetRegionClass(HudRegion.AirRows, "air-rows--none", !air);
            }

            Show(HudText.MachValue, _format.Mach(_model.Mach, Field(HudText.MachValue)));
            Show(HudText.QValue, _format.DynamicPressure(_model.DynamicPressure, Field(HudText.QValue)));
            Show(HudText.AoaValue, _format.Degrees(_model.AngleOfAttack, Field(HudText.AoaValue)), HudText.AoaUnit);

            bool maxQ = _model.MaxQPassed;
            if (maxQ != _lastMaxQ)
            {
                _lastMaxQ = maxQ;
                _view.SetRegionClass(HudRegion.MaxQRow, "maxq-row--none", !maxQ);
            }

            // Gate S3: the entry's own peak, named for what it is (the launch's max-Q stays MAX-Q).
            SetIfChanged(ref _lastMaxQKey, _model.PeakDynamicPressureInEntry ? "PEAK Q" : "MAX-Q", HudText.MaxQKey);

            Show(HudText.MaxQValue, _format.DynamicPressure(maxQ ? _model.MaxDynamicPressure : double.NaN, Field(HudText.MaxQValue)));

            bool caution = _alerts.IsActive(AlertKind.AerodynamicLoad);
            if (caution != _lastAeroCaution)
            {
                _lastAeroCaution = caution;
                _view.SetTextClass(HudText.QValue, "num--caution", caution);
                _view.SetTextClass(HudText.AoaValue, "num--caution", caution);
            }

            bool limited = _model.ThrottleLimitedByDynamicPressure;
            if (limited != _lastThrottleLimited)
            {
                _lastThrottleLimited = limited;
                _view.SetRegionClass(HudRegion.ThrReason, "thr-reason--none", !limited);
            }
        }

        string _lastMaxQKey;
        bool _lastAir, _lastMaxQ, _lastAeroCaution, _lastThrottleLimited;
        bool _lastManoeuvreChip = true;
        StructuralLoadLevel? _lastLoadLevel;

        /// <summary>
        /// The load margin (spec §2.7): the worst connection's load over its failure load, a tick at its design limit, and the
        /// model's grade (<see cref="IFlightHudModel.LoadLevel"/>) as the caution and warning colours.
        /// </summary>
        void PresentLoad()
        {
            double load = _model.StructuralLoad;
            Show(HudText.LoadValue, _format.Percent(load, Field(HudText.LoadValue)), HudText.LoadUnit);
            _view.SetLoad((float)load, (float)_model.LoadDesignLimit);

            StructuralLoadLevel level = _model.LoadLevel;
            if (level != _lastLoadLevel)
            {
                _lastLoadLevel = level;
                bool caution = level == StructuralLoadLevel.Caution, warning = level == StructuralLoadLevel.Warning;
                _view.SetTextClass(HudText.LoadValue, "num--caution", caution);
                _view.SetTextClass(HudText.LoadValue, "num--warning", warning);
                _view.SetLoadClass("load-bar--caution", caution);
                _view.SetLoadClass("load-bar--warning", warning);
            }
        }

        void PresentAlert()
        {
            int level = _alerts.HasAlert ? (int)_alerts.Current.Level : -1;
            if (level != _lastAlertLevel)
            {
                _lastAlertLevel = level;
                _view.SetRegionClass(HudRegion.AlertLine, "alert-line--none", level < 0);
                for (int i = 0; i < AlertText.LevelCount; i++)
                {
                    _view.SetRegionClass(HudRegion.AlertLine, AlertText.LevelClassAt(i), i == level);
                }

                if (level >= 0)
                {
                    _view.SetText(HudText.AlertLevel, AlertText.LevelWord((AlertLevel)level));
                }
            }

            if (_alerts.HasAlert && _alertText.Update(_alerts.Current))
            {
                _view.SetText(HudText.AlertText, _alertText.Text);
            }

            // Spec §2.5: the vehicle-lost warning carries its action, [Revert to launch].
            bool action = _alerts.HasAlert && _alerts.Current.Kind == AlertKind.VehicleDestroyed;
            if (action != _lastAlertAction)
            {
                _lastAlertAction = action;
                _view.SetRegionClass(HudRegion.AlertAction, "alert-action--none", !action);
            }

            int others = _alerts.HasAlert ? _alerts.OthersCount : 0;
            if (others != _lastOthers)
            {
                _lastOthers = others;
                _view.SetRegionClass(HudRegion.AlertBadge, "alert-badge--none", others == 0);
                if (others > 0)
                {
                    _view.SetText(HudText.AlertBadge, "+" + others);
                }
            }
        }

        void PresentRecede(float frameSeconds, in FlightInputFrame flight)
        {
            _flash -= frameSeconds;
            bool warpChanged = _model.WarpRequested != _lastWarpRequested;
            _lastWarpRequested = _model.WarpRequested;
            bool input = flight.Pitch != 0 || flight.Yaw != 0 || flight.Roll != 0 || flight.ThrottleRate != 0 || flight.ThrottleFull
                         || flight.ThrottleCut || flight.Stage || flight.StabilityToggle || flight.HoldSelection >= 0;
            bool activity = input || warpChanged || _view.PointerOverHud || _model.ThrottleCommand > 0 || _model.Thrust > 0 || _inputs.Entry.HoldsPresence;
            bool alert = _alerts.HasAlert && _alerts.HighestLevel >= AlertLevel.Caution;
            HudPresence presence = _recede.Update(frameSeconds, activity, alert, _inputs.Settings.QuietAfterSeconds);
            if (presence != _lastPresence)
            {
                _lastPresence = presence;
                _view.SetRegionClass(HudRegion.Root, "hud--quiet", presence == HudPresence.Quiet);
            }
        }
    }
}
