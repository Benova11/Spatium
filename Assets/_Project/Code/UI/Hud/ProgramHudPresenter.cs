using System;
using System.Collections.Generic;
using Spatium.Core.Flight;
using Spatium.Core.Simulation;
using Spatium.Gameplay.Flight;
using Spatium.Gameplay.Hud;
using Spatium.Gameplay.Session;
using Spatium.UI.Formatting;

namespace Spatium.UI.Hud
{
    /// <summary>
    /// Drives <see cref="ProgramHudView"/> (planning UX §6.1–§6.3): the PROGRAM block while a program is armed, active or holding, and
    /// for the HUD's linger time after it is done, refused or taken over — the program and state, its phases as a row with the current
    /// one marked, the status line from Core's status kind and numbers, the refusal or ending with its numbers, and the take-over rule
    /// as a note (<see cref="ITakeoverNotes"/>); and the PROG chip's list (click the chip), each program with its availability (Core's refusal, worded). Words come
    /// from <see cref="ProgramText"/>; a string is rebuilt only when a value it quotes changed.
    /// </summary>
    public sealed class ProgramHudPresenter : IFramePresenter, IProgramList, IDisposable
    {
        readonly ProgramHudView _view;
        readonly IFlightHudModel _hud;
        readonly IAutopilot _autopilot;
        readonly IFlightComputer _computer;
        readonly IUniverseReader _universe;
        readonly ITakeoverNotes _takeover;
        readonly Spatium.Gameplay.Planning.IPlanningReadModel _planning;
        readonly Spatium.Gameplay.Map.IViewMode _viewMode;
        readonly HudSettings _settings;
        readonly ProgramText _text;
        readonly ProgramText _listText;

        bool _subscribed, _listOpen, _lastVisible, _lastNote, _lastRefused, _lastCollapsed;
        float _linger;
        ProgramState _lastState = (ProgramState)(-1);
        ProgramPhase _lastHeaderPhase = (ProgramPhase)(-1);
        FlightProgramId _lastProgram = (FlightProgramId)(-1);
        ProgramPhase _lastPhase = (ProgramPhase)(-1);
        ProgramOutcome _lastOutcome = (ProgramOutcome)(-1);
        string _lastNoteText;
        float _listAge;

        public ProgramHudPresenter(ProgramHudView view, IFlightHudModel hud, IAutopilot autopilot, ProgramHudSources sources, IUnitFormatter format,
            HudSettings settings)
        {
            _view = view;
            _hud = hud;
            _autopilot = autopilot;
            _computer = sources.Computer;
            _universe = sources.Universe;
            _takeover = sources.Takeover;
            _planning = sources.Planning;
            _viewMode = sources.ViewMode;
            _settings = settings;
            // Each ProgramText is a per-owner wording buffer (its formatted values remember what they last showed): one for the
            // block, one for the list, so neither rebuilds the other's strings.
            _text = new ProgramText(format);
            _listText = new ProgramText(format);
        }

        /// <summary>The PROG list is open (scripted captures open it through <see cref="ToggleList"/>).</summary>
        public bool ListOpen => _listOpen;

        public void Present(float frameSeconds)
        {
            if (!_view.TryBind())
            {
                return;
            }

            if (!_subscribed)
            {
                _subscribed = true;
                _view.ChipClicked += ToggleList;
                _view.ItemClicked += OnItem;
            }

            PresentBlock(frameSeconds);
            PresentList(frameSeconds);
        }

        public void Dispose()
        {
            if (_subscribed)
            {
                _view.ChipClicked -= ToggleList;
                _view.ItemClicked -= OnItem;
            }
        }

        /// <summary>Opens or closes the PROG list (the chip's click).</summary>
        public void ToggleList()
        {
            _listOpen = !_listOpen;
            _view.SetListVisible(_listOpen);
            _listAge = float.PositiveInfinity;
        }

        void OnItem(int index)
        {
            IReadOnlyList<FlightProgramId> programs = _computer.Programs;
            if (index >= 0 && index < programs.Count)
            {
                _autopilot.Select(programs[index]);
            }

            ToggleList();
        }

        void PresentBlock(float frameSeconds)
        {
            ProgramStatus status = _hud.Program;
            bool running = status.IsRunning;
            bool ended = !running && (status.State != _lastState || status.Outcome != _lastOutcome);
            if (ended && _lastState != (ProgramState)(-1) && status.Program != FlightProgramId.None)
            {
                // Done, refused or taken over: the block stays for the linger time (UX §6.1 "5 s after REFUSED/DONE").
                _linger = _settings.ProgramLingerSeconds;
            }

            _linger = running ? 0f : Math.Max(0f, _linger - frameSeconds);
            bool visible = _hud.HasVehicle && (running || _linger > 0);
            if (visible != _lastVisible)
            {
                _lastVisible = visible;
                _view.SetBlockVisible(visible);
            }

            if (status.Program != _lastProgram || status.State != _lastState || status.Outcome != _lastOutcome || status.Phase != _lastHeaderPhase)
            {
                _lastHeaderPhase = status.Phase;
                _lastProgram = status.Program;
                _lastState = status.State;
                _lastOutcome = status.Outcome;
                _lastPhase = (ProgramPhase)(-1);
                _view.SetText(ProgramHudText.Name, ProgramText.Word(status.Program));
                _view.SetText(ProgramHudText.State, ProgramText.HeaderWord(status.State, status.Phase));
                // Review N9: the key says what it does; nothing to engage once the program is DONE.
                _view.SetText(ProgramHudText.Key, running ? "G disengage" : "G engage");
                _view.SetTextClass(ProgramHudText.Key, "program-key--none", status.State == ProgramState.Done);
                bool refused = status.State == ProgramState.Refused;
                if (refused != _lastRefused)
                {
                    _lastRefused = refused;
                    _view.SetTextClass(ProgramHudText.State, "program-state--refused", refused);
                }

                if (!running)
                {
                    _view.SetText(ProgramHudText.Status, EndLine(in status));
                }
            }

            if (!visible)
            {
                return;
            }

            // Gate S6 blocker 4: a DONE block beside the open node panel folds to its header (it only says the program finished).
            bool collapsed = status.State == ProgramState.Done && _viewMode.MapOpen && _planning.SelectedIndex >= 0;
            if (collapsed != _lastCollapsed)
            {
                _lastCollapsed = collapsed;
                _view.SetBlockCollapsed(collapsed);
            }

            if (status.Phase != _lastPhase)
            {
                _lastPhase = status.Phase;
                PresentPhases(status.Program, running ? status.Phase : ProgramPhase.None, status.State == ProgramState.Done);
            }

            // Gate B5: the lift-off's status names the stage it leaves (Core's staging read-out, the one home of what the release drops).
            StagingNext staging = _hud.Staging;
            string leaving = status.Kind == ProgramStatusKind.Climbing ? _hud.ReferenceBodyName
                : staging.ReleasePending && staging.DroppedStage >= 0 ? _hud.StageLabel(staging.DroppedStage) : string.Empty;
            _text.DropLabel = staging.DroppedStage >= 0 ? _hud.StageLabel(staging.DroppedStage) : string.Empty;
            // Gate S6 blocker 5: the BURNING line's time is the BURN block's (one read-out), never a second estimate.
            Spatium.Gameplay.Planning.BurnReadout burn = _planning.Burn;
            _text.BurnTimeLeft = burn.HasNode && burn.IsExecuted ? burn.TimeLeft : double.NaN;
            if (running && _text.Status(in status, leaving))
            {
                _view.SetText(ProgramHudText.Status, _text.StatusText);
            }

            string note = running ? _takeover.Note(status.Program, status.Phase)
                : status.Outcome == ProgramOutcome.InterruptedByPilot ? ProgramText.TookOver(status.Program)
                : string.Empty;
            if (!ReferenceEquals(note, _lastNoteText))
            {
                _lastNoteText = note;
                _view.SetText(ProgramHudText.Note, note);
                bool shown = note.Length > 0;
                if (shown != _lastNote)
                {
                    _lastNote = shown;
                    _view.SetNoteVisible(shown);
                }
            }
        }

        /// <summary>The status line once a program has let go: its refusal or its ending, worded with Core's numbers.</summary>
        string EndLine(in ProgramStatus status)
        {
            string body = _hud.ReferenceBodyName;
            if (status.State == ProgramState.Refused)
            {
                ProgramRefusal refusal = status.Refusal;
                return _text.Refused(status.Program, refusal.Kind, refusal.Value1, refusal.Value2, refusal.Index, body);
            }

            return status.Outcome == ProgramOutcome.None ? string.Empty
                : _text.Ended(status.Program, status.Outcome, status.Report.Value1, status.Report.Value2, body);
        }

        /// <summary>The phase row: every phase of the program, the current one bracketed and underlined, those before it dimmer.</summary>
        void PresentPhases(FlightProgramId program, ProgramPhase current, bool done)
        {
            IReadOnlyList<ProgramPhase> phases = _computer.PhasesOf(program);
            int at = -1;
            for (int i = 0; i < phases.Count; i++)
            {
                if (phases[i] == current)
                {
                    at = i;
                }
            }

            // Review N10: one line — the current phase with one either side; earlier and later ones collapse to "...".
            int n = phases.Count;
            int first = at >= 0 ? Math.Max(0, at - 1) : done ? Math.Max(0, n - 2) : 0;
            int last = at >= 0 ? Math.Min(n - 1, at + 1) : done ? n - 1 : Math.Min(n - 1, 2);
            bool before = first > 0, after = last < n - 1;
            int count = (before ? 1 : 0) + (last - first + 1) + (after ? 1 : 0);
            _view.SetPhaseCount(count);
            int slot = 0;
            if (before)
            {
                _view.SetPhase(slot++, Ellipsis, false, true);
            }

            for (int i = first; i <= last; i++)
            {
                string word = ProgramText.PhaseWord(phases[i]);
                _view.SetPhase(slot++, i == at ? "[" + word + "]" : word, i == at, done || (at >= 0 && i < at));
            }

            if (after)
            {
                _view.SetPhase(slot, Ellipsis, false, false);
            }
        }

        const string Ellipsis = "...";

        /// <summary>The refusal without its "EXEC unavailable - " head (the list names the program already).</summary>
        static string Reason(string sentence)
        {
            int dash = sentence.IndexOf(" - ", StringComparison.Ordinal);
            return dash >= 0 ? "unavailable: " + sentence.Substring(dash + 3) : sentence;
        }

        /// <summary>The PROG list while open: each program's word, the selection marked, and why it would refuse now (refreshed at the HUD's slow read-out interval).</summary>
        void PresentList(float frameSeconds)
        {
            _listAge += frameSeconds;
            if (!_listOpen || _listAge < _settings.SlowReadoutSeconds)
            {
                return;
            }

            _listAge = 0;
            IReadOnlyList<FlightProgramId> programs = _computer.Programs;
            _view.SetItemCount(programs.Count);
            FlightProgramId selection = _autopilot.Selection;
            string body = _hud.ReferenceBodyName;
            for (int i = 0; i < programs.Count; i++)
            {
                ProgramRefusal refusal = _computer.Availability(_universe.ActiveVehicleId, programs[i]);
                string reason = refusal.IsAvailable ? "available"
                    : Reason(_listText.Refused(programs[i], refusal.Kind, refusal.Value1, refusal.Value2, refusal.Index, body));
                _view.SetItem(i, ProgramText.Word(programs[i]), reason, programs[i] == selection, refusal.IsAvailable);
            }
        }
    }
}
