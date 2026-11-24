using System.Collections.Generic;
using Spatium.Core.Flight;
using Spatium.Gameplay.Hud;
using Spatium.Gameplay.Session;
using Spatium.UI.Formatting;
using UnityEngine;

namespace Spatium.UI.Hud
{
    /// <summary>
    /// The HUD's stage stack and its action line (spec §2.1, M2 engine column; UX return-and-entry §3, §6.3), split from
    /// <see cref="FlightHudPresenter"/> (S5 review): rows top to bottom as the vehicle stands, each with propellant, Δv, burn time and the
    /// engines' word; the SPACE prompt from Core's staging rules. Touches an element only when its text or state changed.
    /// </summary>
    public sealed class StageStackPresenter : IFramePresenter
    {
        const int MaxStageRows = 6;

        readonly FlightHudView _view;
        readonly IFlightHudModel _model;
        readonly IUnitFormatter _format;
        readonly StagingText _stagingText;
        readonly FormattedValue _total = new FormattedValue();
        readonly FormattedValue[,] _stageFields = new FormattedValue[MaxStageRows, 3];
        readonly string[] _stageLabels = new string[MaxStageRows];
        int _lastStageRows = -1;
        bool _lastStageActionNone;

        readonly ISeparationVerdictModel _verdict;

        readonly ISystemsReadModel _systems;

        public StageStackPresenter(FlightHudView view, IFlightHudModel model, IUnitFormatter format, ISeparationVerdictModel verdict, ISystemsReadModel systems)
        {
            _systems = systems;
            _verdict = verdict;
            _view = view;
            _model = model;
            _format = format;
            _stagingText = new StagingText(format);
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
            if (_view.TryBind())
            {
                PresentStages();
            }
        }

        void PresentStages()
        {
            IReadOnlyList<HudStage> stages = _model.Stages;
            int rows = Mathf.Min(stages.Count, MaxStageRows);
            bool craft = rows == 0 && _model.CraftLabel.Length > 0;
            int shown = craft ? 1 : rows;
            if (shown != _lastStageRows)
            {
                _lastStageRows = shown;
                _view.SetStageRowCount(shown);
                _stageLabels[0] = null;
                _lastCraft = null;
            }

            if (craft)
            {
                PresentCraft();
            }

            if (_format.DeltaV(_model.TotalDeltaV, _total))
            {
                _view.SetText(HudText.DvTotal, _total.Text);
            }

            // The stack reads top to bottom as the vehicle stands: the last stage to burn on top, the current at the bottom.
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
                    _view.SetStageRowClass(row, "stage-row--craft", false);
                    _view.SetStageRowClass(row, "stage-row--other", !stage.Current);
                }
            }

            PresentStageAction();
        }

        readonly FormattedValue _onboard = new FormattedValue();
        string _lastCraft;

        /// <summary>
        /// Gate S7: no propulsive stage left — one row naming the vehicle, <c>S13 CAPSULE · no main engine · RCS 64 kg</c>, not an empty
        /// block. The RCS figure is the SYSTEMS block's (the active host's amount, UX gate S6 should-fix 2): one source.
        /// </summary>
        void PresentCraft()
        {
            double rcs = _systems.HasRcs && _systems.ActiveHost >= 0 ? _systems.Rcs.Hosts[_systems.ActiveHost].Amount : double.NaN;
            bool changed = _format.Consumable(rcs, _onboard) | !ReferenceEquals(_lastCraft, _model.CraftLabel);
            if (!changed)
            {
                return;
            }

            _lastCraft = _model.CraftLabel;
            string text = rcs > 0
                ? _model.CraftLabel + " · no main engine · RCS " + AlertText.WithUnit(_onboard)
                : _model.CraftLabel + " · no main engine";
            _view.SetStageRow(0, text, string.Empty, string.Empty, string.Empty, string.Empty);
            _view.SetStageBar(0, 0f);
            _view.SetStageEngines(0, string.Empty);
            _view.SetStageRowClass(0, "stage-row--current", true);
            _view.SetStageRowClass(0, "stage-row--other", false);
            _view.SetStageRowClass(0, "stage-row--craft", true);
        }

        readonly bool[] _stageCurrent = new bool[MaxStageRows];
        readonly int[] _stageEngineKeys = { -1, -1, -1, -1, -1, -1 };

        /// <summary>
        /// The engine column's words (spec §2.7, M2): ignitions left while ready or running (<c>ign 3</c>, UX return-and-entry §6.3), <c>OFF ign 2</c> once shut
        /// down, <c>HELD</c> held shut by the lift-off (the stage left on the surface), <c>OUT</c> flamed out; nothing for an engine without a restart limit. Built once.
        /// </summary>
        static readonly string[] RestartsText = { "ign 0", "ign 1", "ign 2", "ign 3", "ign 4", "ign 5", "ign 6", "ign 7", "ign 8", "ign 9", "ign 9+" };
        static readonly string[] OffText = { "OFF ign 0", "OFF ign 1", "OFF ign 2", "OFF ign 3", "OFF ign 4", "OFF ign 5", "OFF ign 6", "OFF ign 7", "OFF ign 8", "OFF ign 9", "OFF ign 9+" };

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
                case EngineCondition.HeldOff:
                    text = "HELD";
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

        void PresentStageAction()
        {
            // UX return-and-entry §3: what the next SPACE does, from Core's staging rules; the countdown while locked.
            StagingNext next = _model.Staging;
            bool none = next.Kind == StagingKind.None;
            if (none != _lastStageActionNone)
            {
                _lastStageActionNone = none;
                _view.SetRegionClass(HudRegion.StageAction, "stage-action--none", none);
            }

            bool noPower = _systems.BusDead;
            if (none || !_stagingText.Update(in next, _model, _verdict.Verdict, noPower))
            {
                return;
            }

            _view.SetText(HudText.StageActionText, _stagingText.Text);
            _view.SetRegionClass(HudRegion.StageAction, "stage-action--caution", _stagingText.Caution);
            _view.SetRegionClass(HudRegion.StageAction, "stage-action--warning", _stagingText.Warning);
            _view.SetRegionClass(HudRegion.StageAction, "stage-action--locked", _stagingText.Locked);
        }

    }
}
