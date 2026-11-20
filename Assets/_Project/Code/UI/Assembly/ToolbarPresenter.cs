using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Spatium.Core.Assembly;
using Spatium.Gameplay.Assembly;
using Spatium.Gameplay.Session;
using Spatium.Meta.Crafts;
using Spatium.UI.Formatting;

namespace Spatium.UI.Assembly
{
    /// <summary>
    /// Drives the top bar (vehicle-assembly UX §2.1, §9, §11): the craft's name and unsaved mark, the target, undo/redo state,
    /// the status line (the last refused edit or file result), the part count and Launch — disabled with the first blocker as
    /// its reason. Updates by revision only; its buttons go to <see cref="IAssemblyFlows"/>, the hall and the screen's commands.
    /// </summary>
    public sealed class ToolbarPresenter : IFramePresenter, IDisposable
    {
        readonly AssemblyScreenView _view;
        readonly AssemblyReadouts _readouts;
        readonly AssemblyHall _hall;
        readonly ICraftFileSession _file;
        readonly IAssemblyFlows _flows;
        readonly FormattedValue _count = new FormattedValue();
        readonly FormattedValue _custom = new FormattedValue();
        readonly List<string> _targetLabels = new List<string>();
        readonly CancellationTokenSource _lifetime = new CancellationTokenSource();

        ToolbarView _toolbar;
        int _modelRevision = -1, _fileRevision = -1, _undoRevision = -1, _interactionRevision = -1, _editRevision = -1;
        bool _holding;
        EditResult _shownEdit;

        public ToolbarPresenter(AssemblyScreenView view, AssemblyReadouts readouts, AssemblyHall hall, ICraftFileSession file, IAssemblyFlows flows)
        {
            _view = view;
            _readouts = readouts;
            _hall = hall;
            _file = file;
            _flows = flows;
        }

        public void Present(float frameSeconds)
        {
            if (_toolbar == null)
            {
                if (!_view.TryBind())
                {
                    return;
                }

                Bind();
            }

            IAssemblyScreenModel model = _readouts.Model;
            if (_file.Revision != _fileRevision || _hall.Undo.Revision != _undoRevision)
            {
                _toolbar.SetName(_file.Name);
                _toolbar.SetDirty(_file.IsDirty);
                _toolbar.SetUndo(_hall.Undo.CanUndo, _hall.Undo.CanRedo);
                if (_file.Revision != _fileRevision)
                {
                    ShowFileResult();
                }

                _fileRevision = _file.Revision;
                _undoRevision = _hall.Undo.Revision;
            }

            if (_hall.Interaction.Revision != _interactionRevision)
            {
                _interactionRevision = _hall.Interaction.Revision;
                EditResult edit = _hall.Interaction.LastEdit;
                if (!SameEdit(edit, _shownEdit))
                {
                    ShowEdit(edit);
                }
            }

            if (model.LastEditRevision != _editRevision)
            {
                _editRevision = model.LastEditRevision;
                ShowEdit(model.LastEdit);
            }

            bool holding = _hall.Interaction.IsHolding;
            if (model.Revision != _modelRevision || holding != _holding)
            {
                _modelRevision = model.Revision;
                _holding = holding;
                ShowModel(model);
            }
        }

        public void Dispose()
        {
            _lifetime.Cancel();
            _lifetime.Dispose();
            if (_toolbar == null)
            {
                return;
            }

            _toolbar.NewClicked -= _flows.New;
            _toolbar.OpenClicked -= _flows.Browse;
            _toolbar.SaveClicked -= _flows.Save;
            _toolbar.SaveAsClicked -= _flows.SaveAs;
            _toolbar.ExitClicked -= _flows.Exit;
            _toolbar.LaunchClicked -= _flows.Launch;
            _toolbar.UndoClicked -= _hall.Commands.Undo;
            _toolbar.RedoClicked -= _hall.Commands.Redo;
            _toolbar.TargetClicked -= OnTarget;
            _toolbar.NameEdited -= OnName;
        }

        void Bind()
        {
            _toolbar = _view.Toolbar;
            _toolbar.NewClicked += _flows.New;
            _toolbar.OpenClicked += _flows.Browse;
            _toolbar.SaveClicked += _flows.Save;
            _toolbar.SaveAsClicked += _flows.SaveAs;
            _toolbar.ExitClicked += _flows.Exit;
            _toolbar.LaunchClicked += _flows.Launch;
            _toolbar.UndoClicked += _hall.Commands.Undo;
            _toolbar.RedoClicked += _hall.Commands.Redo;
            _toolbar.TargetClicked += OnTarget;
            _toolbar.NameEdited += OnName;
            _toolbar.SetStatus(string.Empty, false);
        }

        void ShowModel(IAssemblyScreenModel model)
        {
            DesignReadout readout = model.Readout;
            if (readout != null && model.HasVehicle)
            {
                _readouts.Format.Count(readout.PartCount, _count);
                _toolbar.SetPartCount(_count.Text + " / " + readout.PartLimit);
            }
            else
            {
                _toolbar.SetPartCount(FormattedValue.Unknown);
            }

            _toolbar.SetTarget(TargetLabel(model.Target));
            string reason = !model.HasVehicle ? "Nothing to launch - the hall is empty"
                : model.FirstBlocker != null ? _readouts.Text.Checklist(model.FirstBlocker, model.Design, model.Target)
                : _holding ? "Place or drop the part first" : string.Empty;
            _toolbar.SetLaunch(model.CanLaunch && !_holding, reason);
        }

        string TargetLabel(MissionTargetDefinition target)
        {
            if (target.Id != "custom" || target.Legs.Count == 0)
            {
                return target.Name;
            }

            _readouts.Format.DeltaV(target.Legs[0].DeltaV, _custom);
            return "Custom " + _custom.Text + " m/s";
        }

        void ShowEdit(EditResult edit)
        {
            _shownEdit = edit;
            _toolbar.SetStatus(edit.IsApplied ? string.Empty : _readouts.Text.Refusal(edit), !edit.IsApplied);
        }

        void ShowFileResult()
        {
            CraftLoadError error = _file.LastError;
            if (error != CraftLoadError.None)
            {
                _toolbar.SetStatus(AssemblyText.CraftError(error), true);
            }
            else if (!_file.IsDirty && !string.IsNullOrEmpty(_file.CraftId))
            {
                _toolbar.SetStatus("Saved \"" + _file.Name + "\"", false);
            }
        }

        void OnTarget(UnityEngine.UIElements.VisualElement anchor)
        {
            IReadOnlyList<MissionTargetDefinition> targets = _readouts.Model.Targets;
            _targetLabels.Clear();
            int selected = -1;
            for (int i = 0; i < targets.Count; i++)
            {
                _targetLabels.Add(targets[i].Name);
                if (ReferenceEquals(targets[i], _readouts.Model.Target))
                {
                    selected = i;
                }
            }

            _targetLabels.Add("Custom Δv…");
            _view.Menu.Open(anchor, _targetLabels, selected < 0 ? targets.Count : selected, OnTargetChosen);
        }

        void OnTargetChosen(int index)
        {
            if (index < _readouts.Model.Targets.Count)
            {
                _readouts.Commands.SelectTarget(index);
            }
            else
            {
                _flows.AskCustomTarget();
            }
        }

        void OnName(string name) => RenameAsync(name).Forget();

        async UniTaskVoid RenameAsync(string name)
        {
            if (await _file.RenameAsync(name, _lifetime.Token) != CraftLoadError.None && _toolbar != null)
            {
                _toolbar.SetName(_file.Name);
            }
        }

        static bool SameEdit(EditResult a, EditResult b) => a.Refusal == b.Refusal && ReferenceEquals(a.AffectedInstanceIds, b.AffectedInstanceIds);
    }
}
