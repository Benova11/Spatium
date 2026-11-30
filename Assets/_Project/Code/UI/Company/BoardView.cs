using System;
using System.Collections.Generic;
using Spatium.UI.Elements;
using UnityEngine;
using UnityEngine.UIElements;

namespace Spatium.UI.Company
{
    /// <summary>How a calendar mark is drawn: yours below the line, the rival's above, a deadline in amber, a ten-day tick.</summary>
    public enum CalendarMarkKind
    {
        Yours = 0,
        Rival = 1,
        Due = 2,
        Tick = 3,
    }

    /// <summary>A mark on the calendar strip: where along it (0 = today, 1 = its far end) and its words.</summary>
    public readonly struct CalendarMark
    {
        public CalendarMark(float position, string label, CalendarMarkKind kind)
        {
            Position = position;
            Label = label;
            Kind = kind;
        }

        public float Position { get; }
        public string Label { get; }
        public CalendarMarkKind Kind { get; }
    }

    /// <summary>A Manifest row as the Board shows it: its words, its status words, and whether the go is offered.</summary>
    public readonly struct ManifestLine
    {
        public ManifestLine(string entryId, string text, string status, bool firstFlight, bool offersGo)
        {
            EntryId = entryId;
            Text = text;
            Status = status;
            FirstFlight = firstFlight;
            OffersGo = offersGo;
        }

        public string EntryId { get; }
        public string Text { get; }
        public string Status { get; }
        public bool FirstFlight { get; }
        public bool OffersGo { get; }
    }

    /// <summary>How a fit line is toned (the word in it says the same: no colour-only meaning).</summary>
    public enum FitTone
    {
        Fits = 0,
        Marginal = 1,
        Short = 2,
    }

    /// <summary>A job card's words.</summary>
    public sealed class JobCard
    {
        public JobCard(string jobId, string heading, string title, IReadOnlyList<string> lines, string rival, string fit, FitTone tone, bool signed)
        {
            JobId = jobId;
            Heading = heading;
            Title = title;
            Lines = lines;
            Rival = rival;
            Fit = fit;
            Tone = tone;
            Signed = signed;
        }

        public string JobId { get; }
        public string Heading { get; }
        public string Title { get; }
        public IReadOnlyList<string> Lines { get; }

        /// <summary>The rival's bid line; empty for none.</summary>
        public string Rival { get; }

        public string Fit { get; }
        public FitTone Tone { get; }

        /// <summary>Signed: no buttons, the accent border.</summary>
        public bool Signed { get; }
    }

    /// <summary>An open question's words and its answers' buttons, in the model's order.</summary>
    public sealed class QuestionCard
    {
        public QuestionCard(string questionId, string text, IReadOnlyList<string> answers)
        {
            QuestionId = questionId;
            Text = text;
            Answers = answers;
        }

        public string QuestionId { get; }
        public string Text { get; }
        public IReadOnlyList<string> Answers { get; }
    }

    /// <summary>
    /// The company's Board (year-one UX §2; S8 T3 — thin: date and cash, the stop on screen, the Manifest's next flights, open jobs, the
    /// news wire, the calendar strip; no map yet), and the placeholder the screens not built yet show over it. Passive (rules §6): binds
    /// to <c>Board.uxml</c> once its tree is built, takes words from the presenter, raises the player's choices as events.
    /// </summary>
    public sealed class BoardView : MonoBehaviour, IBoardView, Spatium.UI.Settings.IDisplayPanel
    {
        [SerializeField] UIDocument _document;

        VisualElement _screen, _halt, _haltLines, _questions, _questionList, _manifestList, _jobList, _marks, _placeholder;
        Label _company, _cash, _net, _rockets, _pad, _date, _haltTitle, _haltHint, _refusal, _proof, _news, _next, _placeholderTitle, _placeholderBody;
        Button _tabBoard, _tabDesign, _tabRecord;
        ScaledBox _scaled;
        readonly List<Label> _manifestStatus = new List<Label>();

        /// <summary>Run pressed (the calendar chip's button; Enter is the presenter's).</summary>
        public event Action RunClicked;

        /// <summary>A tab pressed: 0 Board, 1 Design, 2 Record, 3 the menu.</summary>
        public event Action<int> TabClicked;

        /// <summary>A first flight given its go: its Manifest entry.</summary>
        public event Action<string> GoClicked;

        public event Action<string> SignClicked;
        public event Action<string> DeclineClicked;

        /// <summary>A question answered: its id and the answer's index among those shown.</summary>
        public event Action<string, int> AnswerClicked;

        public bool TryBind()
        {
            if (_screen != null)
            {
                return true;
            }

            VisualElement root = _document != null ? _document.rootVisualElement : null;
            VisualElement screen = root?.Q("board-root");
            if (screen == null)
            {
                return false;
            }

            _company = root.Q<Label>("board-company");
            _cash = root.Q<Label>("board-cash");
            _net = root.Q<Label>("board-net");
            _rockets = root.Q<Label>("board-rockets");
            _pad = root.Q<Label>("board-pad");
            _date = root.Q<Label>("board-date");
            _halt = root.Q("board-halt");
            _haltTitle = root.Q<Label>("board-halt-title");
            _haltLines = root.Q("board-halt-lines");
            _haltHint = root.Q<Label>("board-halt-hint");
            _questions = root.Q("board-questions");
            _questionList = root.Q("board-question-list");
            _refusal = root.Q<Label>("board-refusal");
            _manifestList = root.Q("board-manifest-list");
            _proof = root.Q<Label>("board-proof");
            _jobList = root.Q<ScrollView>("board-job-list");
            _news = root.Q<Label>("board-news-line");
            _next = root.Q<Label>("board-next-line");
            _marks = root.Q("board-strip-marks");
            _placeholder = root.Q("board-placeholder");
            _placeholderTitle = root.Q<Label>("board-placeholder-title");
            _placeholderBody = root.Q<Label>("board-placeholder-body");
            _tabBoard = root.Q<Button>("board-tab-board");
            _tabDesign = root.Q<Button>("board-tab-design");
            _tabRecord = root.Q<Button>("board-tab-record");
            _tabBoard.clicked += () => TabClicked?.Invoke(0);
            _tabDesign.clicked += () => TabClicked?.Invoke(1);
            _tabRecord.clicked += () => TabClicked?.Invoke(2);
            root.Q<Button>("board-tab-menu").clicked += () => TabClicked?.Invoke(3);
            root.Q<Button>("board-run").clicked += () => RunClicked?.Invoke();
            KeyboardSafety.ButtonsNonFocusable(root);
            _screen = screen;
            return true;
        }

        /// <summary>The fixed labels, once (the presenter's words).</summary>
        public void SetLabels(string tabBoard, string tabDesign, string tabRecord, string tabMenu, string manifest, string jobs, string questions, string news,
            string next, string run)
        {
            _tabBoard.text = tabBoard;
            _tabDesign.text = tabDesign;
            _tabRecord.text = tabRecord;
            _screen.Q<Button>("board-tab-menu").text = tabMenu;
            _screen.Q<Label>("board-manifest-title").text = manifest;
            _screen.Q<Label>("board-jobs-title").text = jobs;
            _screen.Q<Label>("board-questions-title").text = questions;
            _screen.Q<Label>("board-news-title").text = news;
            _screen.Q<Label>("board-next-title").text = next;
            _screen.Q<Button>("board-run").text = run;
        }

        public void SetTopBar(string company, string cash, string net, string rockets, string pad, string date)
        {
            _company.text = company;
            _cash.text = cash;
            _net.text = net;
            _rockets.text = rockets;
            _pad.text = pad;
            _date.text = date;
        }

        /// <summary>The stop on screen: its title, a line an event, the hint; <paramref name="waits"/> draws it in the accent.</summary>
        public void SetHalt(string title, IReadOnlyList<string> lines, string hint, bool waits)
        {
            _haltTitle.text = title;
            _haltTitle.style.display = string.IsNullOrEmpty(title) ? DisplayStyle.None : DisplayStyle.Flex;
            _haltLines.Clear();
            for (int i = 0; i < lines.Count; i++)
            {
                _haltLines.Add(Line(lines[i], "board-line"));
            }

            _haltHint.text = hint;
            _halt.EnableInClassList("board-halt--quiet", !waits);
        }

        public void SetQuestions(IReadOnlyList<QuestionCard> questions)
        {
            _questions.EnableInClassList("board-questions--none", questions.Count == 0);
            _questionList.Clear();
            for (int q = 0; q < questions.Count; q++)
            {
                QuestionCard card = questions[q];
                _questionList.Add(Line(card.Text, "board-line"));
                var buttons = new VisualElement();
                buttons.AddToClassList("board-job-buttons");
                for (int a = 0; a < card.Answers.Count; a++)
                {
                    int answer = a;
                    buttons.Add(NewButton(card.Answers[a], () => AnswerClicked?.Invoke(card.QuestionId, answer), false));
                }

                _questionList.Add(buttons);
            }
        }

        /// <summary>Why the last action was refused, in the rules' words; empty clears it.</summary>
        public void SetRefusal(string text)
        {
            _refusal.text = text;
            _refusal.style.display = string.IsNullOrEmpty(text) ? DisplayStyle.None : DisplayStyle.Flex;
        }

        public void SetManifest(IReadOnlyList<ManifestLine> rows, string none)
        {
            _manifestList.Clear();
            _manifestStatus.Clear();
            if (rows.Count == 0)
            {
                _manifestList.Add(Line(none, "board-job-line"));
            }

            for (int i = 0; i < rows.Count; i++)
            {
                ManifestLine line = rows[i];
                var row = new VisualElement();
                row.AddToClassList("board-row");
                row.Add(Line(line.Text, "board-row-text"));
                Label status = Line(line.Status, "board-row-status");
                status.EnableInClassList("board-row-status--first", line.FirstFlight);
                _manifestStatus.Add(status);
                row.Add(status);
                if (line.OffersGo)
                {
                    row.Add(NewButton(_goLabel, () => GoClicked?.Invoke(line.EntryId), true));
                }

                _manifestList.Add(row);
            }
        }

        public void SetManifestStatus(int row, string status)
        {
            if (row >= 0 && row < _manifestStatus.Count && !string.Equals(_manifestStatus[row].text, status, StringComparison.Ordinal))
            {
                _manifestStatus[row].text = status;
            }
        }

        string _goLabel = string.Empty, _signLabel = string.Empty, _declineLabel = string.Empty;

        /// <summary>The words of the buttons the lists build.</summary>
        public void SetButtonLabels(string go, string sign, string decline)
        {
            _goLabel = go;
            _signLabel = sign;
            _declineLabel = decline;
        }

        /// <summary>The proof under way, one line; empty hides it.</summary>
        public void SetProof(string text)
        {
            _proof.text = text;
            _proof.style.display = string.IsNullOrEmpty(text) ? DisplayStyle.None : DisplayStyle.Flex;
        }

        public void SetJobs(IReadOnlyList<JobCard> jobs, string none)
        {
            _jobList.Clear();
            if (jobs.Count == 0)
            {
                _jobList.Add(Line(none, "board-job-line"));
            }

            for (int i = 0; i < jobs.Count; i++)
            {
                JobCard job = jobs[i];
                var card = new VisualElement();
                card.AddToClassList("board-job");
                card.EnableInClassList("board-job--signed", job.Signed);
                card.Add(Line(job.Heading, "board-job-heading"));
                card.Add(Line(job.Title, "board-job-title"));
                for (int l = 0; l < job.Lines.Count; l++)
                {
                    card.Add(Line(job.Lines[l], "board-job-line"));
                }

                if (!string.IsNullOrEmpty(job.Rival))
                {
                    card.Add(Line(job.Rival, "board-job-rival"));
                }

                Label fit = Line(job.Fit, "board-fit");
                fit.AddToClassList(job.Tone == FitTone.Fits ? "board-fit--fits" : job.Tone == FitTone.Marginal ? "board-fit--marginal" : "board-fit--short");
                card.Add(fit);
                if (!job.Signed)
                {
                    var buttons = new VisualElement();
                    buttons.AddToClassList("board-job-buttons");
                    buttons.Add(NewButton(_signLabel, () => SignClicked?.Invoke(job.JobId), true));
                    buttons.Add(NewButton(_declineLabel, () => DeclineClicked?.Invoke(job.JobId), false));
                    card.Add(buttons);
                }

                _jobList.Add(card);
            }
        }

        public void SetNews(string line) => _news.text = line;

        public void SetNext(string line) => _next.text = line;

        /// <summary>Marks past this share of the strip hang to the left of their day (layout: a label is 220 px of a strip about 1 450 px wide).</summary>
        const float RightHangFrom = 0.82f;

        public void SetCalendar(IReadOnlyList<CalendarMark> marks)
        {
            _marks.Clear();
            int yours = 0, rival = 0;
            for (int i = 0; i < marks.Count; i++)
            {
                CalendarMark mark = marks[i];
                Label label = Line(mark.Label, "board-mark");
                // Neighbouring marks alternate between two heights so their words do not overprint.
                label.AddToClassList(mark.Kind == CalendarMarkKind.Tick ? "board-mark--tick"
                    : mark.Kind == CalendarMarkKind.Rival ? (rival++ % 2 == 0 ? "board-mark--rival" : "board-mark--rival-high")
                    : (yours++ % 2 == 0 ? "board-mark--yours" : "board-mark--yours-low"));
                label.EnableInClassList("board-mark--due", mark.Kind == CalendarMarkKind.Due);
                // Near the strip's far end a mark hangs to the left of its day, so its words stay on the strip.
                float position = Mathf.Clamp01(mark.Position);
                bool hangsLeft = position > RightHangFrom && mark.Kind != CalendarMarkKind.Tick;
                label.EnableInClassList("board-mark--left", hangsLeft);
                if (hangsLeft)
                {
                    label.style.right = Length.Percent(100f * (1f - position));
                }
                else
                {
                    label.style.left = Length.Percent(100f * position);
                }
                _marks.Add(label);
            }
        }

        /// <summary>Which tab is lit, and the placeholder over the Board (hidden when its title is empty).</summary>
        public void SetScreen(int tab, string placeholderTitle, string placeholderBody)
        {
            _tabBoard.EnableInClassList("board-tab--on", tab == 0);
            _tabDesign.EnableInClassList("board-tab--on", tab == 1);
            _tabRecord.EnableInClassList("board-tab--on", tab == 2);
            _placeholder.EnableInClassList("board-placeholder--none", string.IsNullOrEmpty(placeholderTitle));
            _placeholderTitle.text = placeholderTitle;
            _placeholderBody.text = placeholderBody;
        }

        /// <summary>The whole Board, top bar and all: off while a flight is watched (UX §1.1: Watch hides it).</summary>
        public void SetShown(bool shown) => _screen.style.display = shown ? DisplayStyle.Flex : DisplayStyle.None;

        public void SetHighContrast(bool on) => _screen?.EnableInClassList("board-root--high-contrast", on);

        public void SetReduceMotion(bool on) => _screen?.EnableInClassList("board-root--reduce-motion", on);

        public void SetHudScale(float scale)
        {
            _scaled ??= new ScaledBox(_screen, _screen.parent, 0f);
            _scaled.SetScale(scale);
        }

        static Label Line(string text, string style)
        {
            var label = new Label(text);
            label.AddToClassList(style);
            return label;
        }

        static Button NewButton(string text, Action clicked, bool primary)
        {
            var button = new Button(clicked) { text = text };
            button.AddToClassList("board-button");
            button.EnableInClassList("board-button--primary", primary);
            KeyboardSafety.NonFocusable(button);
            return button;
        }
    }
}
