using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using Cysharp.Threading.Tasks;
using Spatium.Core.Assembly;
using Spatium.Gameplay.Assembly;
using Spatium.Gameplay.Session;
using Spatium.Meta.Crafts;
using Spatium.UI.Formatting;

namespace Spatium.UI.Assembly
{
    /// <inheritdoc cref="IAssemblyFlows"/>
    /// <remarks>
    /// One sheet at a time: the question asked is remembered (<see cref="Question"/>) with what follows its answer, and the
    /// sheet's buttons — or <see cref="Cancel"/> — resolve it. File operations run through the session's async forms, cancelled
    /// with the hall's scope; a flow that replaces or leaves the design (New, Open, Exit) first waits for a file operation still
    /// running, so a requested save is never cut short or overtaken. "Save" on the unsaved-changes sheet for a design with no
    /// file goes through Save as and carries the action asked for: it runs when that save succeeds and is dropped if the
    /// browser closes without one. Binds to the view once the document is built (a frame presenter for that, and to drop a
    /// carried action).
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
        readonly AssemblyPanelContext _context;
        readonly CancellationTokenSource _lifetime = new CancellationTokenSource();
        readonly FormattedValue _value = new FormattedValue();
        bool _bound;
        Question _question;
        Then _then, _afterSaveAs;
        string _argument = string.Empty, _name = string.Empty, _afterSaveAsArgument = string.Empty;

        public AssemblyFlows(AssemblyScreenView view, ICraftFileSession file, IAssemblySessionCommands session, AssemblyReadouts readouts,
            AssemblyPanelContext context)
        {
            _view = view;
            _file = file;
            _session = session;
            _readouts = readouts;
            _context = context;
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

            if (_afterSaveAs != Then.Nothing && !_context.Ui.BrowserOpen && !_file.IsBusy && !IsAsking)
            {
                // The save-as browser closed without a save: the action that waited on it is dropped.
                _afterSaveAs = Then.Nothing;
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

        public void New() => AfterUnsaved(Then.New, string.Empty).Forget();

        public void Browse() => _context.UiCommands.OpenBrowser();

        public void Open(string craftId) => AfterUnsaved(Then.Open, craftId).Forget();

        public void Save()
        {
            if (string.IsNullOrEmpty(_file.CraftId))
            {
                SaveAs();
                return;
            }

            _file.SaveAsync(_lifetime.Token).Forget();
        }

        public void SaveAs()
        {
            _afterSaveAs = Then.Nothing;
            _context.UiCommands.OpenBrowserToSave();
        }

        public void SaveAs(string name) => SaveAsNamed(name).Forget();

        public void Delete(string craftId, string name) =>
            Ask(Question.Delete, craftId, AssemblyText.DeletePrompt(name), null, AssemblyText.DeleteButton, AssemblyText.CancelButton, null);

        public void Exit() => AfterUnsaved(Then.Exit, string.Empty).Forget();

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
                Ask(Question.LaunchCautions, string.Empty, AssemblyText.LaunchCautionsPrompt(cautions), null, AssemblyText.LaunchButton, AssemblyText.BackButton,
                    null);
                return;
            }

            _session.Launch();
        }

        public void AskCustomTarget()
        {
            // Pre-filled with what the current target asks for, worded as the target menu words it.
            // The budget's own total (the ascent loss for this design's lift-off T/W included); the legs' ideal sum without a readout.
            DesignReadout readout = _readouts.Model.Readout;
            double required = readout != null && readout.Budget != null && !readout.Budget.BeyondEstimate
                ? readout.Budget.Required
                : _readouts.Model.Target.RequiredDeltaV;
            string field = required > 0 && _readouts.Format.DeltaV(required, _value) ? _value.Text : string.Empty;
            Ask(Question.CustomTarget, string.Empty, AssemblyText.CustomTargetPrompt, field, AssemblyText.SetButton, AssemblyText.CancelButton, null);
        }

        public void Cancel()
        {
            if (!IsAsking)
            {
                return;
            }

            _question = Question.None;
            _then = Then.Nothing;
            _view.Sheet.Close();
        }

        async UniTaskVoid SaveAsNamed(string name)
        {
            IReadOnlyList<CraftEntry> entries = await _file.ListAsync(_lifetime.Token);
            string existing = _file.FindByName(entries, name);
            if (!string.IsNullOrEmpty(existing))
            {
                _name = DesignNames.Normalise(name);
                Ask(Question.Replace, existing, AssemblyText.ReplacePrompt(_name), null, AssemblyText.ReplaceButton, AssemblyText.CancelButton, null);
                return;
            }

            Saved(await _file.SaveAsAsync(name, _lifetime.Token));
        }

        async UniTaskVoid SaveOver(string craftId, string name) => Saved(await _file.SaveOverAsync(craftId, name, _lifetime.Token));

        /// <summary>A save from the browser finished: on success the browser closes and a carried action runs.</summary>
        void Saved(CraftLoadError result)
        {
            if (result != CraftLoadError.None)
            {
                return;
            }

            _context.UiCommands.CloseBrowser();
            Then then = _afterSaveAs;
            string argument = _afterSaveAsArgument;
            _afterSaveAs = Then.Nothing;
            Do(then, argument).Forget();
        }

        /// <summary>Waits for a file operation still running, then asks about unsaved changes (or carries straight on).</summary>
        async UniTaskVoid AfterUnsaved(Then then, string argument)
        {
            await Idle();
            if (_file.IsDirty)
            {
                _then = then;
                Ask(Question.Unsaved, argument, AssemblyText.SaveChangesPrompt(_file.Name), null, AssemblyText.SaveButton, AssemblyText.DontSaveButton,
                    AssemblyText.CancelButton);
                return;
            }

            await Do(then, argument);
        }

        async UniTask Do(Then then, string argument)
        {
            if (then == Then.Nothing)
            {
                return;
            }

            await Idle();
            switch (then)
            {
                case Then.New:
                    _file.New();
                    break;
                case Then.Open:
                    if (await _file.OpenAsync(argument, _lifetime.Token) == CraftLoadError.None)
                    {
                        _context.UiCommands.CloseBrowser();
                        Report();
                    }

                    break;
                case Then.Exit:
                    _session.ExitToEntry();
                    break;
            }
        }

        /// <summary>
        /// Saves, then carries on with what the unsaved-changes sheet was asked for; a design with no file goes to Save as with
        /// the action carried; a failed save carries on with nothing (the top bar shows why).
        /// </summary>
        async UniTaskVoid SaveThen(Then then, string argument)
        {
            await Idle();
            if (string.IsNullOrEmpty(_file.CraftId))
            {
                SaveAs();
                _afterSaveAs = then;
                _afterSaveAsArgument = argument;
                return;
            }

            if (await _file.SaveAsync(_lifetime.Token) == CraftLoadError.None)
            {
                await Do(then, argument);
            }
        }

        UniTask Idle() => _file.IsBusy ? UniTask.WaitWhile(() => _file.IsBusy, cancellationToken: _lifetime.Token) : UniTask.CompletedTask;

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
                    Do(then, argument).Forget();
                    break;
                case Question.LaunchCautions when button == 0:
                    _session.Launch();
                    break;
                case Question.Replace when button == 0:
                    SaveOver(argument, _name).Forget();
                    break;
                case Question.Delete when button == 0:
                    _file.DeleteAsync(argument, _lifetime.Token).Forget();
                    break;
                case Question.CustomTarget when button == 0:
                    if (TryParseDeltaV(field, out double deltaV))
                    {
                        _readouts.Commands.SelectCustomTarget(deltaV);
                    }

                    break;
            }
        }

        /// <summary>A typed Δv, m/s: digits with or without the formatter's group separator.</summary>
        static bool TryParseDeltaV(string field, out double deltaV)
        {
            string digits = field?.Replace(UnitFormatter.GroupSeparator.ToString(), string.Empty).Replace(" ", string.Empty);
            return double.TryParse(digits, NumberStyles.Float, CultureInfo.InvariantCulture, out deltaV) && deltaV > 0;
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

            Ask(Question.Report, string.Empty, AssemblyText.OpenReport(missing, repairs.Count), null, AssemblyText.OkButton, null, null);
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
