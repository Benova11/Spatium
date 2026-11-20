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
        const int MaxStageRows = 6;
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
        readonly FormattedValue[] _fields = new FormattedValue[System.Enum.GetValues(typeof(HudText)).Length];
        readonly FormattedValue[,] _stageFields = new FormattedValue[MaxStageRows, 3];
        readonly string[] _stageLabels = new string[MaxStageRows];
        bool _initialised;
        double _lastWarpRequested = -1;
        int _lastRung = -2, _lastRequestedRung = -2, _lastHold = -1, _lastStageRows = -1, _lastAlertLevel = -2, _lastOthers = -1;
        int _lastActionKey = int.MinValue;
        string _lastBody, _lastDatum, _lastSpeedBody, _lastAltBody;
        HudPresence _lastPresence = (HudPresence)(-1);
        SpeedFrame _lastFrame = (SpeedFrame)(-1);
        bool _lastAscent;
        string _lastChip = string.Empty;
        bool _lastAlertAction;
        float _lastSafeInset = -1f;
        bool _lastHidden, _lastMap, _lastPeCaution, _lastPeWarning, _lastFlash;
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
            for (int r = 0; r < MaxStageRows; r++)
            {
                for (int c = 0; c < 3; c++)
                {
                    _stageFields[r, c] = new FormattedValue();
                }
            }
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
            PresentOrbit();
            PresentFlight();
            PresentAir();
            PresentLoad();
            PresentStages();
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
            _view.AscentClicked += () =>
            {
                // The PROG chip (planning UX §6.1): the selected program on or off, as G.
                if (_commands.Autopilot.Status.State == Spatium.Core.Flight.ProgramState.Armed || _commands.Autopilot.Status.State == Spatium.Core.Flight.ProgramState.Active
                    || _commands.Autopilot.Status.State == Spatium.Core.Flight.ProgramState.Hold)
                {
                    _commands.Autopilot.Disengage();
                }
                else
                {
                    _commands.Autopilot.Engage(_commands.Autopilot.Selection);
                }
            };
            _view.AlertActionClicked += () => _commands.Session.RevertToLaunch();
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
            // Spec §2.6: paused, the clock shows PAUSED; the time returns on resume.
            if (_model.Paused)
            {
                if (!_pausedShown)
                {
                    _pausedShown = true;
                    _view.SetText(HudText.Met, "PAUSED");
                }
            }
            else
            {
                bool changed = _format.MissionClock(_model.MissionElapsed, Field(HudText.Met));
                Show(HudText.Met, changed || _pausedShown);
                _pausedShown = false;
            }

            Show(HudText.Utc, _format.Utc(_model.SimTime, Field(HudText.Utc)));
        }

        bool _pausedShown;

        void PresentWarp()
        {
            Show(HudText.WarpRate, _format.WarpRate(_model.Paused ? 0 : _model.WarpEffective, Field(HudText.WarpRate)));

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
            if (_warpReason.Update(reason, _model.WarpLimitBody, _model.WarpLimitAltitude) || reason != _lastReason)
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

        void PresentOrbit()
        {
            SetIfChanged(ref _lastBody, _model.ReferenceBodyName, HudText.OrbitBody);
            Show(HudText.ApValue, _format.Distance(_model.ApoapsisAltitude, Field(HudText.ApValue)), HudText.ApUnit);
            Show(HudText.ApTime, _format.TimeTo(_model.TimeToApoapsis, Field(HudText.ApTime)));
            Show(HudText.PeValue, _format.Distance(_model.PeriapsisAltitude, Field(HudText.PeValue)), HudText.PeUnit);
            Show(HudText.PeTime, _format.TimeTo(_model.TimeToPeriapsis, Field(HudText.PeTime)));
            Show(HudText.IncValue, _format.Inclination(_model.Inclination, Field(HudText.IncValue)), HudText.IncUnit);
            Show(HudText.PerValue, _format.TimeTo(_model.Period, Field(HudText.PerValue)));

            // Periapsis in caution colour inside the atmosphere, warning below the surface (with the alert's word).
            double pe = _model.PeriapsisAltitude;
            // Coloured only when the alert rule fires: an underground periapsis is expected while climbing under thrust.
            bool armed = _model.TrajectoryAlertsArmed;
            bool warning = armed && pe < 0;
            bool caution = armed && !warning && pe < _model.AtmosphereHeight;
            if (warning != _lastPeWarning || caution != _lastPeCaution)
            {
                _lastPeWarning = warning;
                _lastPeCaution = caution;
                _view.SetTextClass(HudText.PeValue, "num--warning", warning);
                _view.SetTextClass(HudText.PeValue, "num--caution", caution);
            }
        }

        void PresentFlight()
        {
            SpeedFrame frame = _model.Frame;
            if (frame != _lastFrame)
            {
                _lastFrame = frame;
                _view.SetText(HudText.SpeedFrame, frame == SpeedFrame.Surface ? "SRF" : "ORB");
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
            Show(HudText.TerValue, _format.Distance(_model.TerrainAltitude, Field(HudText.TerValue)), HudText.TerUnit);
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
            bool programRunning = program.State == Spatium.Core.Flight.ProgramState.Armed || program.State == Spatium.Core.Flight.ProgramState.Active
                                  || program.State == Spatium.Core.Flight.ProgramState.Hold;
            if (programRunning != _lastAscent)
            {
                _lastAscent = programRunning;
                _view.SetRegionClass(HudRegion.AscentChip, "chip--ascent-engaged", _lastAscent);
            }

            // The chip names the program and its phase (planning UX §6.1 "PROG [EXEC v]"); the PROGRAM block is the UI task's.
            string chip = ProgramText.Chip(in program, _model.ProgramSelection);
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

        void PresentStages()
        {
            IReadOnlyList<HudStage> stages = _model.Stages;
            int rows = Mathf.Min(stages.Count, MaxStageRows);
            if (rows != _lastStageRows)
            {
                _lastStageRows = rows;
                _view.SetStageRowCount(rows);
            }

            Show(HudText.DvTotal, _format.DeltaV(_model.TotalDeltaV, Field(HudText.DvTotal)));

            // The stack reads top to bottom as the vehicle stands: the last stage to burn on top, the current at the bottom.
            string currentLabel = null;
            for (int i = 0; i < rows; i++)
            {
                HudStage stage = stages[i];
                int row = rows - 1 - i;
                bool changed = _format.Percent(stage.PropellantFraction, _stageFields[row, 0]);
                changed |= _format.DeltaV(stage.DeltaV, _stageFields[row, 1]);
                changed |= _format.TimeTo(stage.BurnTime, _stageFields[row, 2]);
                changed |= !ReferenceEquals(_stageLabels[row], stage.Label);
                if (changed)
                {
                    _view.SetStageRow(row, stage.Label, _stageFields[row, 0].Text + _stageFields[row, 0].Unit, _stageFields[row, 1].Text,
                        _stageFields[row, 1].Unit, _stageFields[row, 2].Text);
                }

                _view.SetStageBar(row, (float)stage.PropellantFraction);
                PresentStageEngines(row, stage);
                if (!ReferenceEquals(_stageLabels[row], stage.Label) || _stageCurrent[row] != stage.Current)
                {
                    _stageLabels[row] = stage.Label;
                    _stageCurrent[row] = stage.Current;
                    _view.SetStageRowClass(row, "stage-row--current", stage.Current);
                    _view.SetStageRowClass(row, "stage-row--other", !stage.Current);
                }

                if (stage.Current)
                {
                    currentLabel = stage.Label;
                }
            }

            PresentStageAction(currentLabel);
        }

        readonly bool[] _stageCurrent = new bool[MaxStageRows];
        readonly int[] _stageEngineKeys = { -1, -1, -1, -1, -1, -1 };

        /// <summary>
        /// The engine column's words (spec §2.7, M2): restarts left while ready or running (<c>R3</c>), <c>OFF R2</c> once shut
        /// down, <c>OUT</c> flamed out; nothing for an engine without a restart limit. Built once.
        /// </summary>
        static readonly string[] RestartsText = { "R0", "R1", "R2", "R3", "R4", "R5", "R6", "R7", "R8", "R9", "R9+" };
        static readonly string[] OffText = { "OFF R0", "OFF R1", "OFF R2", "OFF R3", "OFF R4", "OFF R5", "OFF R6", "OFF R7", "OFF R8", "OFF R9", "OFF R9+" };

        void PresentStageEngines(int row, in HudStage stage)
        {
            int key = (int)stage.Engines * 1000 + stage.RestartsLeft + 1;
            if (key == _stageEngineKeys[row])
            {
                return;
            }

            _stageEngineKeys[row] = key;
            int restarts = Mathf.Min(stage.RestartsLeft, RestartsText.Length - 1);
            bool unlimited = stage.RestartsLeft == EngineStatus.Unlimited;
            string text;
            switch (stage.Engines)
            {
                case EngineCondition.FlamedOut:
                    text = "OUT";
                    break;
                case EngineCondition.ShutDown:
                    text = unlimited ? "OFF" : OffText[restarts];
                    break;
                case EngineCondition.Ready:
                case EngineCondition.Running:
                    text = unlimited ? string.Empty : RestartsText[restarts];
                    break;
                default:
                    text = string.Empty;
                    break;
            }

            _view.SetStageEngines(row, text);
            bool caution = stage.Engines == EngineCondition.FlamedOut || (stage.Engines == EngineCondition.ShutDown && !unlimited && restarts == 0);
            _view.SetStageEnginesClass(row, "stage-engines--caution", caution);
        }

        void PresentStageAction(string currentLabel)
        {
            StageActivation next = _model.NextActivation;
            int key = next.Index * 8 + (next.Ignites ? 1 : 0) + (next.Separates ? 2 : 0) + (next.Releases ? 4 : 0);
            if (key == _lastActionKey)
            {
                return;
            }

            _lastActionKey = key;
            _view.SetRegionClass(HudRegion.StageAction, "stage-action--none", next.Index < 0);
            if (next.Index < 0)
            {
                return;
            }

            string current = currentLabel != null && currentLabel.IndexOf(' ') > 0 ? currentLabel.Substring(0, currentLabel.IndexOf(' ')) : "stage";
            string text = next.Releases ? "release clamps" : string.Empty;
            if (next.Separates)
            {
                text += (text.Length > 0 ? ", " : string.Empty) + "separate " + current;
            }

            if (next.Ignites)
            {
                text += (text.Length > 0 ? ", " : string.Empty) + "ignite S" + (next.Index + 1);
            }

            _view.SetText(HudText.StageActionText, text.Length > 0 ? text : "activate S" + (next.Index + 1));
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
            bool activity = input || warpChanged || _view.PointerOverHud || _model.ThrottleCommand > 0 || _model.Thrust > 0;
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
