using System;
using System.Collections.Generic;
using System.Globalization;
using Spatium.Gameplay.Assembly;
using Spatium.Gameplay.Session;
using Spatium.Meta.Crafts;

namespace Spatium.UI.Assembly
{
    /// <inheritdoc cref="IAssemblyFlows"/>
    /// <remarks>
    /// One sheet at a time: the question asked is remembered (<see cref="Question"/>) with what follows its answer, and the
    /// sheet's buttons resolve it. Binds to the view once the document is built (a frame presenter for that only).
    /// </remarks>
    public sealed class AssemblyFlows : IAssemblyFlows, IFramePresenter, IDisposable
    {
        enum Question
        {
            None,
            Unsaved,
            LaunchCautions,
            Replace,
            Delete,
            CustomTarget,
            Report,
        }

        enum Then
        {
            Nothing,
            New,
            Open,
            Exit,
        }

        readonly AssemblyScreenView _view;
        readonly ICraftFileSession _file;
        readonly IAssemblySessionCommands _session;
        readonly AssemblyReadouts _readouts;
        readonly IAssemblyUiCommands _ui;
        bool _bound;
        Question _question;
        Then _then;
        string _argument = string.Empty;

        public AssemblyFlows(AssemblyScreenView view, ICraftFileSession file, IAssemblySessionCommands session, AssemblyReadouts readouts, IAssemblyUiCommands ui)
        {
            _view = view;
            _file = file;
            _session = session;
            _readouts = readouts;
            _ui = ui;
        }

        public bool IsAsking => _question != Question.None;

        public void Present(float frameSeconds)
        {
            if (!_bound && _view.TryBind())
            {
                _bound = true;
                _view.Sheet.Chosen += OnChosen;
                _view.Sheet.Close();
            }
        }

        public void Dispose()
        {
            if (_bound)
            {
                _view.Sheet.Chosen -= OnChosen;
            }
        }

        public void New() => AfterUnsaved(Then.New, string.Empty);

        public void Browse() => _ui.OpenBrowser();

        public void Open(string craftId) => AfterUnsaved(Then.Open, craftId);

        public void Save()
        {
            if (string.IsNullOrEmpty(_file.CraftId))
            {
                SaveAs();
                return;
            }

            _file.Save();
        }

        public void SaveAs() => _ui.OpenBrowserToSave();

        public void SaveAs(string name)
        {
            string existing = _file.FindByName(name);
            if (!string.IsNullOrEmpty(existing))
            {
                Ask(Question.Replace, existing, "Replace \"" + name.Trim() + "\"? The saved craft is overwritten.", null, "REPLACE", "CANCEL", null);
                return;
            }

            if (_file.SaveAs(name) == CraftLoadError.None)
            {
                _ui.CloseBrowser();
            }
        }

        public void Delete(string craftId)
        {
            string name = NameOf(craftId);
            Ask(Question.Delete, craftId, "Delete \"" + name + "\"? This cannot be undone.", null, "DELETE", "CANCEL", null);
        }

        public void Exit() => AfterUnsaved(Then.Exit, string.Empty);

        public void Launch()
        {
            IAssemblyScreenModel model = _readouts.Model;
            if (!model.CanLaunch)
            {
                return;
            }

            int cautions = model.Checklist.CautionCount;
            if (cautions > 0)
            {
                Ask(Question.LaunchCautions, string.Empty, "Launch with " + cautions + (cautions == 1 ? " caution?" : " cautions?"), null, "LAUNCH", "BACK", null);
                return;
            }

            _session.Launch();
        }

        public void AskCustomTarget() =>
            Ask(Question.CustomTarget, string.Empty, "Custom Δv target, m/s", "9400", "SET", "CANCEL", null);

        void AfterUnsaved(Then then, string argument)
        {
            if (_file.IsDirty)
            {
                _then = then;
                Ask(Question.Unsaved, argument, "Save changes to \"" + _file.Name + "\"?", null, "SAVE", "DON'T SAVE", "CANCEL");
                return;
            }

            Do(then, argument);
        }

        void Do(Then then, string argument)
        {
            switch (then)
            {
                case Then.New:
                    _file.New();
                    break;
                case Then.Open:
                    if (_file.Open(argument) == CraftLoadError.None)
                    {
                        _ui.CloseBrowser();
                        ReportMissing();
                    }

                    break;
                case Then.Exit:
                    _session.ExitToEntry();
                    break;
            }
        }

        void OnChosen(int button, string field)
        {
            Question question = _question;
            string argument = _argument;
            Then then = _then;
            _question = Question.None;
            _then = Then.Nothing;
            _view.Sheet.Close();
            switch (question)
            {
                case Question.Unsaved when button == 0:
                    // Save first; a design with no file (or a refused save) goes to Save as instead, and the action waits for the player.
                    if (string.IsNullOrEmpty(_file.CraftId) || _file.Save() != CraftLoadError.None)
                    {
                        SaveAs();
                        return;
                    }

                    Do(then, argument);
                    break;
                case Question.Unsaved when button == 1:
                    Do(then, argument);
                    break;
                case Question.LaunchCautions when button == 0:
                    _session.Launch();
                    break;
                case Question.Replace when button == 0:
                    if (_file.SaveOver(argument) == CraftLoadError.None)
                    {
                        _ui.CloseBrowser();
                    }

                    break;
                case Question.Delete when button == 0:
                    _file.Delete(argument);
                    break;
                case Question.CustomTarget when button == 0:
                    if (double.TryParse(field?.Replace(" ", string.Empty).Replace(" ", string.Empty), NumberStyles.Float, CultureInfo.InvariantCulture,
                            out double deltaV) && deltaV > 0)
                    {
                        _readouts.Commands.SelectCustomTarget(deltaV);
                    }

                    break;
            }
        }

        void ReportMissing()
        {
            IReadOnlyList<MissingPartRecord> missing = _file.LastMissingParts;
            if (missing.Count == 0)
            {
                return;
            }

            string text = missing.Count == 1
                ? "Part \"" + missing[0].PartId + "\" no longer exists - replace or delete it"
                : missing.Count + " part definitions no longer exist (\"" + missing[0].PartId + "\" …) - replace or delete them";
            Ask(Question.Report, string.Empty, text + ". They stand in as grey placeholders with their recorded mass.", null, "OK", null, null);
        }

        void Ask(Question question, string argument, string message, string field, string first, string second, string third)
        {
            _question = question;
            _argument = argument ?? string.Empty;
            if (_bound)
            {
                _view.Sheet.Open(message, field, first, second, third);
            }
        }

        string NameOf(string craftId)
        {
            IReadOnlyList<CraftEntry> entries = _file.List();
            for (int i = 0; i < entries.Count; i++)
            {
                if (entries[i].CraftId == craftId)
                {
                    return entries[i].Name;
                }
            }

            return craftId;
        }
    }
}
