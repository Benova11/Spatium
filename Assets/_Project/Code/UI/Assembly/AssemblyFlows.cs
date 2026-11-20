using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Threading;
using Cysharp.Threading.Tasks;
using Spatium.Core.Assembly;
using Spatium.Gameplay.Assembly;
using Spatium.Gameplay.Session;
using Spatium.Meta.Crafts;

namespace Spatium.UI.Assembly
{
    /// <inheritdoc cref="IAssemblyFlows"/>
    /// <remarks>
    /// One sheet at a time: the question asked is remembered (<see cref="Question"/>) with what follows its answer, and the
    /// sheet's buttons resolve it. File operations run through the session's async forms, cancelled with the hall's scope.
    /// Binds to the view once the document is built (a frame presenter for that only).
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
        readonly CancellationTokenSource _lifetime = new CancellationTokenSource();
        bool _bound;
        Question _question;
        Then _then;
        string _argument = string.Empty, _name = string.Empty;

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
            _lifetime.Cancel();
            _lifetime.Dispose();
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

            _file.SaveAsync(_lifetime.Token).Forget();
        }

        public void SaveAs() => _ui.OpenBrowserToSave();

        public void SaveAs(string name) => SaveAsNamed(name).Forget();

        public void Delete(string craftId, string name) =>
            Ask(Question.Delete, craftId, "Delete \"" + name + "\"? This cannot be undone.", null, "DELETE", "CANCEL", null);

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

        async UniTaskVoid SaveAsNamed(string name)
        {
            IReadOnlyList<CraftEntry> entries = await _file.ListAsync(_lifetime.Token);
            string existing = _file.FindByName(entries, name);
            if (!string.IsNullOrEmpty(existing))
            {
                _name = DesignNames.Normalise(name);
                Ask(Question.Replace, existing, "Replace \"" + _name + "\"? The saved craft is overwritten.", null, "REPLACE", "CANCEL", null);
                return;
            }

            if (await _file.SaveAsAsync(name, _lifetime.Token) == CraftLoadError.None)
            {
                _ui.CloseBrowser();
            }
        }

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
                    _file.NewAsync(_lifetime.Token).Forget();
                    break;
                case Then.Open:
                    OpenAndReport(argument).Forget();
                    break;
                case Then.Exit:
                    _session.ExitToEntry();
                    break;
            }
        }

        async UniTaskVoid OpenAndReport(string craftId)
        {
            if (await _file.OpenAsync(craftId, _lifetime.Token) == CraftLoadError.None)
            {
                _ui.CloseBrowser();
                Report();
            }
        }

        /// <summary>Saves, then carries on with what the unsaved-changes sheet was asked for; a design with no file goes to Save as.</summary>
        async UniTaskVoid SaveThen(Then then, string argument)
        {
            if (string.IsNullOrEmpty(_file.CraftId) || await _file.SaveAsync(_lifetime.Token) != CraftLoadError.None)
            {
                SaveAs();
                return;
            }

            Do(then, argument);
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
                    SaveThen(then, argument).Forget();
                    break;
                case Question.Unsaved when button == 1:
                    Do(then, argument);
                    break;
                case Question.LaunchCautions when button == 0:
                    _session.Launch();
                    break;
                case Question.Replace when button == 0:
                    SaveOver(argument, _name).Forget();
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

        async UniTaskVoid SaveOver(string craftId, string name)
        {
            if (await _file.SaveOverAsync(craftId, name, _lifetime.Token) == CraftLoadError.None)
            {
                _ui.CloseBrowser();
            }
        }

        /// <summary>The missing-parts report and the values the loader had to bring into range (UX §11), after an open.</summary>
        void Report()
        {
            IReadOnlyList<MissingPartRecord> missing = _file.LastMissingParts;
            IReadOnlyList<TweakableRepair> repairs = _file.LastRepairs;
            if (missing.Count == 0 && repairs.Count == 0)
            {
                return;
            }

            var text = new StringBuilder();
            if (missing.Count == 1)
            {
                text.Append("Part \"").Append(missing[0].PartId).Append("\" no longer exists - replace or delete it. It stands in as a grey placeholder.");
            }
            else if (missing.Count > 1)
            {
                text.Append(missing.Count).Append(" part definitions no longer exist (\"").Append(missing[0].PartId)
                    .Append("\" …) - replace or delete them. They stand in as grey placeholders.");
            }

            if (repairs.Count > 0)
            {
                text.Append(text.Length > 0 ? " " : string.Empty).Append(repairs.Count)
                    .Append(repairs.Count == 1 ? " tweakable was out of range and was reset" : " tweakables were out of range and were reset")
                    .Append(" (fills to 0-100 %, thrust limits to the engine's range).");
            }

            Ask(Question.Report, string.Empty, text.ToString(), null, "OK", null, null);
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
    }
}
