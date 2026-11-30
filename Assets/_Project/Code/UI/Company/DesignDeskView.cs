using System;
using System.Collections.Generic;
using Spatium.UI.Elements;
using UnityEngine;
using UnityEngine.UIElements;

namespace Spatium.UI.Company
{
    /// <summary>
    /// The design desk (year-one UX §4; S8 T5): the sheet on the left, the rocket drawn to scale in the middle, and on the right what
    /// it carries, the open jobs, the chief engineer's proposals, the proof and the buttons. It lives in the Board's document, over the
    /// Board's body and under its top bar. Passive (rules §6): it lays out the words it is given and raises the player's choices.
    /// </summary>
    public sealed class DesignDeskView : MonoBehaviour, IDesignDeskView
    {
        [SerializeField] UIDocument _document;

        VisualElement _root, _nose, _cost, _lines, _table, _facts, _jobs, _jobList, _proof, _proofLegs, _proofRows, _proofReport, _proposals, _cards, _performance;
        readonly VisualElement[] _stages = new VisualElement[2];
        Label _title, _sub, _linesTitle, _linesNote, _caption, _performanceTitle, _footnote, _warning, _jobsTitle, _proofTitle, _proofProgress, _proposalsHeading,
            _proposalsTarget, _proposalsWaiting, _hint, _message;
        Button _prove, _build, _discard, _back;
        RocketSilhouetteElement _silhouette;
        string _engine = string.Empty, _engines = string.Empty, _tank = string.Empty, _recovery = string.Empty, _throwAway = string.Empty, _bringBack = string.Empty,
            _noseCover = string.Empty, _costLabel = string.Empty;

        public event Action<int, string> EngineChosen;
        public event Action<int, int> EnginesStepped;
        public event Action<int, int> TankStepped;
        public event Action<string> NoseChosen;
        public event Action<string> QualifyClicked;
        public event Action<string> JobChosen;
        public event Action<int> ProposalChosen;
        public event Action ProveClicked;
        public event Action BuildClicked;
        public event Action DiscardClicked;
        public event Action BackClicked;
        public event Action<int> ProposalHovered;
        public event Action<string> ActionHovered;

        public bool TryBind()
        {
            if (_root != null)
            {
                return true;
            }

            VisualElement document = _document != null ? _document.rootVisualElement : null;
            VisualElement root = document?.Q("desk-root");
            if (root == null)
            {
                return false;
            }

            _title = root.Q<Label>("desk-title");
            _sub = root.Q<Label>("desk-sub");
            _stages[0] = root.Q("desk-stage-0");
            _stages[1] = root.Q("desk-stage-1");
            _nose = root.Q("desk-nose");
            _cost = root.Q("desk-cost");
            _linesTitle = root.Q<Label>("desk-lines-title");
            _linesNote = root.Q<Label>("desk-lines-note");
            _lines = root.Q("desk-lines");
            _message = root.Q<Label>("desk-message");
            _caption = root.Q<Label>("desk-caption");
            _performance = root.Q("desk-performance");
            _performanceTitle = root.Q<Label>("desk-performance-title");
            _table = root.Q("desk-table");
            _footnote = root.Q<Label>("desk-footnote");
            _facts = root.Q("desk-facts");
            _warning = root.Q<Label>("desk-warning");
            _jobs = root.Q("desk-jobs");
            _jobsTitle = root.Q<Label>("desk-jobs-title");
            _jobList = root.Q("desk-job-list");
            _proof = root.Q("desk-proof");
            _proofTitle = root.Q<Label>("desk-proof-title");
            _proofLegs = root.Q("desk-proof-legs");
            _proofRows = root.Q("desk-proof-rows");
            _proofProgress = root.Q<Label>("desk-proof-progress");
            _proofReport = root.Q("desk-proof-report");
            _proposals = root.Q("desk-proposals");
            _proposalsHeading = root.Q<Label>("desk-proposals-heading");
            _proposalsTarget = root.Q<Label>("desk-proposals-target");
            _proposalsWaiting = root.Q<Label>("desk-proposals-waiting");
            _cards = root.Q("desk-cards");
            _hint = root.Q<Label>("desk-hint");
            _prove = root.Q<Button>("desk-prove");
            _build = root.Q<Button>("desk-build");
            _discard = root.Q<Button>("desk-discard");
            _back = root.Q<Button>("desk-back");
            _prove.clicked += () => ProveClicked?.Invoke();
            _build.clicked += () => BuildClicked?.Invoke();
            _discard.clicked += () => DiscardClicked?.Invoke();
            _back.clicked += () => BackClicked?.Invoke();
            RowParts.OnHover(_prove, () => ActionHovered?.Invoke("prove"));
            RowParts.OnHover(_build, () => ActionHovered?.Invoke("build"));
            RowParts.OnHover(_discard, () => ActionHovered?.Invoke("discard"));
            _silhouette = new RocketSilhouetteElement();
            _silhouette.AddToClassList("desk-silhouette");
            root.Q("desk-silhouette-slot").Add(_silhouette);
            KeyboardSafety.ButtonsNonFocusable(root);
            _root = root;
            return true;
        }

        public void SetVisible(bool visible) => _root.EnableInClassList("desk-root--hidden", !visible);

        public void SetLabels(string engine, string engines, string tankLength, string recovery, string throwAway, string bringBackLater, string noseCover, string cost,
            string engineLines)
        {
            _engine = engine;
            _engines = engines;
            _tank = tankLength;
            _recovery = recovery;
            _throwAway = throwAway;
            _bringBack = bringBackLater;
            _noseCover = noseCover;
            _costLabel = cost;
            _linesTitle.text = engineLines;
        }

        // ---- The sheet -------------------------------------------------------------------------------------------------------------

        public void SetSheet(DeskSheet sheet)
        {
            _title.text = sheet.Title;
            _sub.text = sheet.Sub;
            FillStage(0, sheet.Booster, sheet.Editable);
            FillStage(1, sheet.Upper, sheet.Editable);

            _nose.Clear();
            _nose.Add(Text(_noseCover, "desk-row-name"));
            VisualElement chips = Box("desk-chips");
            for (int i = 0; i < sheet.Nose.Count; i++)
            {
                DeskChip chip = sheet.Nose[i];
                chips.Add(Chip(chip.Label, chip.Selected, sheet.Editable, () => NoseChosen?.Invoke(chip.Id)));
            }

            _nose.Add(chips);

            _cost.Clear();
            _cost.Add(Text(_costLabel, "desk-row-name"));
            _cost.Add(ValueWithWas(sheet.Cost, sheet.CostWas));

            _linesNote.text = sheet.EngineLinesNote;
            _lines.Clear();
            for (int i = 0; i < sheet.EngineLines.Count; i++)
            {
                _lines.Add(Text("●  " + sheet.EngineLines[i], "desk-line"));
            }
        }

        void FillStage(int stage, DeskStage row, bool editable)
        {
            VisualElement box = _stages[stage];
            box.Clear();
            box.Add(Text(row.Heading, "desk-stage-heading"));

            VisualElement engine = Box("desk-row");
            engine.Add(Text(_engine, "desk-row-name"));
            VisualElement chips = Box("desk-chips");
            for (int i = 0; i < row.Engines.Count; i++)
            {
                DeskChip chip = row.Engines[i];
                chips.Add(Chip(chip.Label, chip.Selected, editable, () => EngineChosen?.Invoke(stage, chip.Id)));
            }

            engine.Add(chips);
            box.Add(engine);
            if (!string.IsNullOrEmpty(row.EngineNote))
            {
                VisualElement note = Box("desk-row desk-row--note");
                note.Add(Text(row.EngineNote, "desk-note desk-note--caution"));
                if (!string.IsNullOrEmpty(row.QualifyEngineId))
                {
                    note.Add(NewButton(row.QualifyLabel, "board-button", true, () => QualifyClicked?.Invoke(row.QualifyEngineId)));
                }

                box.Add(note);
            }

            box.Add(StepperRow(_engines, row.Count, editable, by => EnginesStepped?.Invoke(stage, by)));
            box.Add(StepperRow(_tank, row.Tank, editable, by => TankStepped?.Invoke(stage, by)));

            VisualElement recovery = Box("desk-row");
            recovery.Add(Text(_recovery, "desk-row-name"));
            VisualElement choices = Box("desk-chips");
            choices.Add(Chip(_throwAway, true, false, null));
            Button later = Chip(_bringBack, false, false, null);
            later.AddToClassList("desk-chip--later");
            choices.Add(later);
            recovery.Add(choices);
            box.Add(recovery);
        }

        VisualElement StepperRow(string name, DeskStepper stepper, bool editable, Action<int> stepped)
        {
            VisualElement row = Box("desk-row");
            row.Add(Text(name, "desk-row-name"));
            VisualElement right = Box("desk-row-value");
            if (!string.IsNullOrEmpty(stepper.Was))
            {
                right.Add(Text(stepper.Was, "desk-was"));
            }

            VisualElement step = Box("desk-stepper");
            step.Add(NewButton("−", "desk-step", editable && stepper.CanLess, () => stepped(-1)));
            step.Add(Text(stepper.Value, "desk-step-value"));
            step.Add(NewButton("+", "desk-step", editable && stepper.CanMore, () => stepped(1)));
            right.Add(step);
            row.Add(right);
            return row;
        }

        public void SetSilhouette(RocketOutline draft, RocketOutline built, double tallestMetres, string caption)
        {
            _silhouette.Set(draft, built, tallestMetres);
            _caption.text = caption;
        }

        // ---- What it carries -------------------------------------------------------------------------------------------------------

        public void SetPerformance(DeskPerformance performance)
        {
            _performanceTitle.text = performance.Title;
            _performance.EnableInClassList("desk-panel--stale", performance.Stale);
            _table.Clear();
            if (performance.Rows.Count > 0)
            {
                VisualElement head = Box("desk-table-row desk-table-row--head");
                for (int c = 0; c < performance.Columns.Count; c++)
                {
                    head.Add(Cell(performance.Columns[c], string.Empty, c, DeskTone.Plain, true));
                }

                _table.Add(head);
            }

            for (int r = 0; r < performance.Rows.Count; r++)
            {
                DeskPerformanceRow row = performance.Rows[r];
                VisualElement line = Box("desk-table-row");
                line.Add(Cell(row.Destination, string.Empty, 0, DeskTone.Plain, false));
                line.Add(Cell(row.Payload, row.PayloadWas, 1, DeskTone.Plain, false));
                line.Add(Cell(row.Change, string.Empty, 2, row.ChangeTone, false));
                line.Add(Cell(row.Spare, row.SpareNote, 3, DeskTone.Plain, false));
                line.Add(Cell(row.PerKg, row.PerKgWas, 4, DeskTone.Plain, false));
                line.Add(Cell(row.Rival, string.Empty, 5, DeskTone.Plain, false));
                _table.Add(line);
            }

            _footnote.text = performance.Footnote;
            _footnote.style.display = string.IsNullOrEmpty(performance.Footnote) ? DisplayStyle.None : DisplayStyle.Flex;
            _facts.Clear();
            for (int i = 0; i < performance.Facts.Count; i++)
            {
                _facts.Add(Fact(performance.Facts[i]));
            }
        }

        static VisualElement Cell(string value, string was, int column, DeskTone tone, bool head)
        {
            VisualElement cell = Box("desk-cell desk-cell--" + column);
            Label label = Text(value, head ? "desk-cell-head" : column == 0 ? "desk-cell-name" : "desk-cell-value");
            Toned(label, tone);
            cell.Add(label);
            if (!string.IsNullOrEmpty(was))
            {
                cell.Add(Text(was, "desk-was"));
            }

            return cell;
        }

        /// <summary>A label and its value; a fact with no value is a line of small print across the panel.</summary>
        static VisualElement Fact(DeskFact fact)
        {
            if (string.IsNullOrEmpty(fact.Label))
            {
                Label sentence = Text(fact.Value, "desk-sentence");
                Toned(sentence, fact.Tone);
                return sentence;
            }

            if (string.IsNullOrEmpty(fact.Value))
            {
                return Text(fact.Label, "desk-gloss");
            }

            VisualElement row = Box("desk-fact");
            row.Add(Text(fact.Label, "desk-fact-name"));
            VisualElement right = Box("desk-row-value");
            if (!string.IsNullOrEmpty(fact.Was))
            {
                right.Add(Text(fact.Was, "desk-was"));
            }

            Label value = Text(fact.Value, "desk-fact-value");
            Toned(value, fact.Tone);
            right.Add(value);
            row.Add(right);
            return row;
        }

        public void SetJobs(string title, IReadOnlyList<DeskJob> jobs)
        {
            _jobs.EnableInClassList("desk-panel--none", jobs.Count == 0);
            _jobsTitle.text = title;
            _jobList.Clear();
            for (int i = 0; i < jobs.Count; i++)
            {
                DeskJob job = jobs[i];
                var row = new Button(() => JobChosen?.Invoke(job.JobId));
                KeyboardSafety.NonFocusable(row);
                row.AddToClassList("desk-job");
                row.EnableInClassList("desk-job--target", job.Target);
                row.Add(Text(job.Text, "desk-job-text"));
                Label fit = Text(job.Fit, "desk-job-fit");
                Toned(fit, job.Tone);
                row.Add(fit);
                _jobList.Add(row);
            }
        }

        public void SetWarning(string text, DeskTone tone)
        {
            _warning.text = text;
            _warning.EnableInClassList("desk-panel--none", string.IsNullOrEmpty(text));
            _warning.EnableInClassList("desk-warning--bad", tone == DeskTone.Bad);
        }

        public void SetProposals(string heading, string target, IReadOnlyList<DeskProposalCard> cards, string waiting)
        {
            _proposals.EnableInClassList("desk-panel--none", cards.Count == 0 && string.IsNullOrEmpty(waiting) && string.IsNullOrEmpty(target));
            _proposalsHeading.text = heading;
            _proposalsTarget.text = target;
            _proposalsWaiting.text = waiting;
            _proposalsWaiting.style.display = string.IsNullOrEmpty(waiting) ? DisplayStyle.None : DisplayStyle.Flex;
            _cards.Clear();
            for (int i = 0; i < cards.Count; i++)
            {
                DeskProposalCard card = cards[i];
                int index = i;
                var box = new Button(() => ProposalChosen?.Invoke(index));
                RowParts.OnHover(box, () => ProposalHovered?.Invoke(index));
                KeyboardSafety.NonFocusable(box);
                box.SetEnabled(card.Found);
                box.AddToClassList("desk-card");
                box.EnableInClassList("desk-card--on", card.OnDesk);
                VisualElement top = Box("desk-card-top");
                top.Add(Text(card.Tag, "desk-card-tag"));
                top.Add(Text(card.Cost, "desk-card-cost"));
                box.Add(top);
                box.Add(Text(card.Quote, "desk-card-quote"));
                _cards.Add(box);
            }
        }

        // ---- The proof and the buttons ---------------------------------------------------------------------------------------------

        public void SetProof(DeskProofPanel panel)
        {
            _proof.EnableInClassList("desk-panel--none", panel == null);
            if (panel == null)
            {
                return;
            }

            _proofTitle.text = panel.Title;
            _proof.EnableInClassList("desk-proof--good", panel.Tone == DeskTone.Good);
            _proof.EnableInClassList("desk-proof--bad", panel.Tone == DeskTone.Bad);
            _proofLegs.Clear();
            for (int i = 0; i < panel.Legs.Count; i++)
            {
                _proofLegs.Add(Text(panel.Legs[i], "desk-gloss"));
            }

            _proofRows.Clear();
            for (int i = 0; i < panel.Rows.Count; i++)
            {
                DeskRehearsalRow rehearsal = panel.Rows[i];
                VisualElement row = Box("desk-rehearsal");
                row.EnableInClassList("desk-rehearsal--best", rehearsal.Best);
                row.Add(Text(rehearsal.Name, "desk-rehearsal-name"));
                row.Add(Text(rehearsal.Settings, "desk-rehearsal-settings"));
                Label outcome = Text(rehearsal.Outcome, "desk-rehearsal-outcome");
                Toned(outcome, rehearsal.Tone);
                row.Add(outcome);
                _proofRows.Add(row);
            }

            _proofProgress.text = panel.Progress;
            _proofProgress.style.display = string.IsNullOrEmpty(panel.Progress) ? DisplayStyle.None : DisplayStyle.Flex;
            _proofReport.Clear();
            for (int i = 0; i < panel.Report.Count; i++)
            {
                _proofReport.Add(Fact(panel.Report[i]));
            }
        }

        public void SetActions(DeskActions actions)
        {
            _prove.text = actions.Prove;
            _prove.SetEnabled(actions.CanProve);
            _prove.EnableInClassList("desk-prove--stop", actions.Proving);
            _hint.text = actions.Hint;
            _build.text = actions.Build;
            _build.SetEnabled(actions.CanBuild);
            _discard.text = actions.Discard;
            _discard.SetEnabled(actions.CanDiscard);
            _back.text = actions.Back;
        }

        public void SetMessage(string text, DeskTone tone)
        {
            _message.text = text;
            _message.style.display = string.IsNullOrEmpty(text) ? DisplayStyle.None : DisplayStyle.Flex;
            Toned(_message, tone);
        }

        // ---- Elements --------------------------------------------------------------------------------------------------------------

        static VisualElement ValueWithWas(string value, string was)
        {
            VisualElement right = Box("desk-row-value");
            if (!string.IsNullOrEmpty(was))
            {
                right.Add(Text(was, "desk-was"));
            }

            right.Add(Text(value, "desk-fact-value"));
            return right;
        }

        static VisualElement Box(string classes)
        {
            var box = new VisualElement();
            foreach (string name in classes.Split(' '))
            {
                box.AddToClassList(name);
            }

            return box;
        }

        static Label Text(string text, string classes)
        {
            var label = new Label(text);
            foreach (string name in classes.Split(' '))
            {
                label.AddToClassList(name);
            }

            return label;
        }

        /// <summary>The one table from a tone to its style class.</summary>
        static void Toned(VisualElement element, DeskTone tone)
        {
            element.EnableInClassList("desk-tone--good", tone == DeskTone.Good);
            element.EnableInClassList("desk-tone--caution", tone == DeskTone.Caution);
            element.EnableInClassList("desk-tone--bad", tone == DeskTone.Bad);
        }

        static Button Chip(string text, bool selected, bool enabled, Action clicked)
        {
            Button chip = NewButton(text, "desk-chip", enabled, clicked);
            chip.EnableInClassList("desk-chip--on", selected);
            return chip;
        }

        static Button NewButton(string text, string style, bool enabled, Action clicked)
        {
            var button = clicked != null ? new Button(clicked) : new Button();
            button.text = text;
            button.AddToClassList(style);
            button.SetEnabled(enabled);
            KeyboardSafety.NonFocusable(button);
            return button;
        }
    }
}
