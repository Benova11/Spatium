using System;
using System.Collections.Generic;
using Spatium.Core.Assembly;
using Spatium.Gameplay.Assembly;
using Spatium.Gameplay.Session;
using Spatium.UI.Formatting;

namespace Spatium.UI.Assembly
{
    /// <summary>
    /// Drives the stage stack (vehicle-assembly UX §6): the unstaged tray on top when it holds anything, then the stages listed
    /// last first (S1 at the bottom), each with its condition chip, Δv, TWR, burn time, masses, item chips and staging-check
    /// badges in the spec's words. The one place display rows map to stage indices; drags, the condition menus, remove and
    /// reset become the screen's staging commands. Refills when the read model's revision changes.
    /// </summary>
    public sealed class StageStackPresenter : IFramePresenter, IDisposable
    {
        readonly AssemblyScreenView _view;
        readonly AssemblyReadouts _readouts;
        readonly AssemblyHall _hall;
        readonly IStageConditionChoices _conditions;
        readonly FormattedValue _a = new FormattedValue();
        readonly FormattedValue _b = new FormattedValue();
        readonly List<int> _rowStage = new List<int>();
        readonly List<StageItem> _tray = new List<StageItem>();
        readonly List<string> _conditionLabels = new List<string>();

        StageStackView _stack;
        int _revision = -1, _menuStage = -1;

        public StageStackPresenter(AssemblyScreenView view, AssemblyReadouts readouts, AssemblyHall hall, IStageConditionChoices conditions)
        {
            _view = view;
            _readouts = readouts;
            _hall = hall;
            _conditions = conditions;
            for (int i = 0; i < conditions.All.Count; i++)
            {
                _conditionLabels.Add(AssemblyText.Condition(conditions.All[i]));
            }
        }

        public void Present(float frameSeconds)
        {
            if (_stack == null)
            {
                if (!_view.TryBind())
                {
                    return;
                }

                Bind();
            }

            if (_readouts.Model.Revision != _revision)
            {
                _revision = _readouts.Model.Revision;
                Refill(_readouts.Model);
            }
        }

        public void Dispose()
        {
            if (_stack == null)
            {
                return;
            }

            _stack.ResetClicked -= _readouts.Commands.ResetStagingToAuto;
            _stack.AllConditionsClicked -= OnAllConditions;
            _stack.ConditionClicked -= OnCondition;
            _stack.RemoveClicked -= OnRemove;
            _stack.ChipClicked -= OnChipClicked;
            _stack.ChipDroppedOnRow -= OnChipOnRow;
            _stack.ChipDroppedInGap -= OnChipInGap;
            _stack.RowDropped -= OnRowDropped;
        }

        void Bind()
        {
            _stack = _view.Stages;
            _stack.SetAllConditions("CONDITIONS");
            _stack.ResetClicked += _readouts.Commands.ResetStagingToAuto;
            _stack.AllConditionsClicked += OnAllConditions;
            _stack.ConditionClicked += OnCondition;
            _stack.RemoveClicked += OnRemove;
            _stack.ChipClicked += OnChipClicked;
            _stack.ChipDroppedOnRow += OnChipOnRow;
            _stack.ChipDroppedInGap += OnChipInGap;
            _stack.RowDropped += OnRowDropped;
        }

        void Refill(IAssemblyScreenModel model)
        {
            _stack.SetAuto(model.Design.AutoStaging);
            IReadOnlyList<StageReadout> stages = model.Stages.Stages;
            BuildTray(model);
            _rowStage.Clear();
            if (_tray.Count > 0)
            {
                _rowStage.Add(-1);
            }

            for (int s = stages.Count - 1; s >= 0; s--)
            {
                _rowStage.Add(s);
            }

            _stack.SetRowCount(_rowStage.Count);
            for (int row = 0; row < _rowStage.Count; row++)
            {
                int stage = _rowStage[row];
                if (stage < 0)
                {
                    ShowTray(row, model);
                }
                else
                {
                    ShowStage(row, stages[stage], model);
                }
            }
        }

        void ShowStage(int row, StageReadout stage, IAssemblyScreenModel model)
        {
            _stack.SetRowHeader(row, "S" + (stage.Index + 1), AssemblyText.Condition(stage.Condition), true, false);
            if (stage.IsPropulsive)
            {
                IUnitFormatter f = _readouts.Format;
                f.DeltaV(stage.DeltaV, _a);
                string deltaV = "Δv " + _a.Text + " m/s";
                f.Ratio(stage.TwrIgnition, _a);
                string twr = "TWR " + _a.Text + " " + AssemblyText.Body(stage.Condition.Body);
                f.TimeTo(stage.BurnTime, _a);
                string burn = _a.Text;
                f.Mass(stage.MassAtIgnition, _a);
                f.Mass(stage.MassAtBurnout, _b);
                string mass = "m " + _a.Text + (_a.Unit == _b.Unit ? string.Empty : " " + _a.Unit) + " → " + _b.Text + " " + _b.Unit;
                _stack.SetRowFigures(row, deltaV, twr, burn, mass);
            }
            else
            {
                _stack.SetRowFigures(row, string.Empty, string.Empty, string.Empty, string.Empty);
            }

            _stack.SetRowClass(row, "stage-group--liftoff", stage.Index == model.Stages.LiftOffStage);
            _stack.SetChipCount(row, stage.Items.Count);
            for (int i = 0; i < stage.Items.Count; i++)
            {
                _stack.SetChip(row, i, _readouts.Text.Item(stage.Items[i]), false);
            }

            ShowBadges(row, stage.Index, model);
        }

        void ShowTray(int row, IAssemblyScreenModel model)
        {
            _stack.SetRowHeader(row, "UNSTAGED", string.Empty, false, true);
            _stack.SetRowFigures(row, string.Empty, string.Empty, string.Empty, string.Empty);
            _stack.SetRowClass(row, "stage-group--liftoff", false);
            _stack.SetChipCount(row, _tray.Count);
            for (int i = 0; i < _tray.Count; i++)
            {
                StageItem item = _tray[i];
                _stack.SetChip(row, i, _readouts.Text.Label(item.PartId) + (item.Count > 1 ? " ×" + item.Count : string.Empty), true);
            }

            ShowBadges(row, -1, model);
        }

        /// <summary>The staging checks about <paramref name="stage"/> (−1: unstaged parts), in the spec's words (UX §6.3).</summary>
        void ShowBadges(int row, int stage, IAssemblyScreenModel model)
        {
            IReadOnlyList<ChecklistItem> items = model.Checklist.Items;
            int count = 0;
            for (int i = 0; i < items.Count; i++)
            {
                if (items[i].Id == ChecklistItemId.StagingIssue && items[i].Staging.StageIndex == stage)
                {
                    count++;
                }
            }

            _stack.SetBadgeCount(row, count);
            int badge = 0;
            for (int i = 0; i < items.Count; i++)
            {
                ChecklistItem item = items[i];
                if (item.Id == ChecklistItemId.StagingIssue && item.Staging.StageIndex == stage)
                {
                    _stack.SetBadge(row, badge++, _readouts.Text.Staging(item.Staging, model.Design), item.Severity == CheckSeverity.Blocker);
                }
            }
        }

        /// <summary>The unstaged parts grouped by definition (the tray's chips).</summary>
        void BuildTray(IAssemblyScreenModel model)
        {
            _tray.Clear();
            IReadOnlyList<int> unstaged = model.Stages.Unstaged;
            VehicleDesign design = model.Design;
            var groups = new Dictionary<string, List<int>>();
            var order = new List<string>();
            for (int i = 0; i < unstaged.Count; i++)
            {
                if (!design.TryGetPart(unstaged[i], out DesignPart part))
                {
                    continue;
                }

                if (!groups.TryGetValue(part.PartId, out List<int> ids))
                {
                    groups[part.PartId] = ids = new List<int>();
                    order.Add(part.PartId);
                }

                ids.Add(unstaged[i]);
            }

            for (int i = 0; i < order.Count; i++)
            {
                _tray.Add(new StageItem(StageAction.None, order[i], groups[order[i]]));
            }
        }

        int FirstPart(int row, int chip)
        {
            int stage = _rowStage[row];
            if (stage < 0)
            {
                return chip < _tray.Count && _tray[chip].Count > 0 ? _tray[chip].PartInstanceIds[0] : -1;
            }

            IReadOnlyList<StageReadout> stages = _readouts.Model.Stages.Stages;
            return stage < stages.Count && chip < stages[stage].Items.Count && stages[stage].Items[chip].Count > 0
                ? stages[stage].Items[chip].PartInstanceIds[0]
                : -1;
        }

        void OnChipClicked(int row, int chip)
        {
            int part = FirstPart(row, chip);
            if (part >= 0)
            {
                _hall.Commands.Select(part);
            }
        }

        void OnChipOnRow(int from, int chip, int to)
        {
            int part = FirstPart(from, chip);
            if (part < 0)
            {
                return;
            }

            int stage = _rowStage[to];
            if (stage < 0)
            {
                _readouts.Commands.Unstage(part);
            }
            else
            {
                _readouts.Commands.MoveToStage(part, stage);
            }
        }

        /// <summary>Gap <paramref name="gap"/> (0 above the first row) between display rows → the new stage's index.</summary>
        void OnChipInGap(int from, int chip, int gap)
        {
            int part = FirstPart(from, chip);
            if (part < 0)
            {
                return;
            }

            int offset = _tray.Count > 0 ? 1 : 0;
            int stageCount = _rowStage.Count - offset;
            int k = Math.Max(0, gap - offset);
            _readouts.Commands.MoveToNewStage(part, Math.Max(0, stageCount - k));
        }

        void OnRowDropped(int from, int to)
        {
            if (_rowStage[from] >= 0 && _rowStage[to] >= 0)
            {
                _readouts.Commands.MoveStage(_rowStage[from], _rowStage[to]);
            }
        }

        void OnRemove(int row)
        {
            if (_rowStage[row] >= 0)
            {
                _readouts.Commands.RemoveStage(_rowStage[row]);
            }
        }

        void OnCondition(int row, UnityEngine.UIElements.VisualElement anchor)
        {
            int stage = _rowStage[row];
            if (stage < 0 || stage >= _readouts.Model.Design.Stages.Count)
            {
                return;
            }

            _menuStage = stage;
            _view.Menu.Open(anchor, _conditionLabels, _conditions.IndexOf(_readouts.Model.Design.Stages[stage].Condition), OnConditionChosen);
        }

        void OnConditionChosen(int choice) => _readouts.Commands.SetStageCondition(_menuStage, choice);

        void OnAllConditions(UnityEngine.UIElements.VisualElement anchor) =>
            _view.Menu.Open(anchor, _conditionLabels, -1, _readouts.Commands.SetAllStageConditions);
    }
}
