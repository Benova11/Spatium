using System;
using System.Collections.Generic;
using Spatium.Company.Reading;
using Spatium.Company.Rules;
using Spatium.Company.Session;
using Spatium.Company.State;
using Spatium.Gameplay.Company.Board;
using Spatium.Gameplay.Company.Playtest;
using Spatium.UI.Formatting;

namespace Spatium.UI.Company
{
    /// <summary>
    /// The Board's left column in words (year-one UX §1.2, §2.6; S8 T7): the opening cue, the stop on screen — headed with today's date,
    /// each event with its own, and under a first flight that waits for its go what it carries and its odds — and the open questions.
    /// It holds no rule: which flight can be given its go is the Manifest's own word (<see cref="ManifestRowView.CanFlyNow"/>).
    /// </summary>
    public interface IBoardStops
    {
        /// <summary>The Manifest entry the stop on screen offers its go to (Enter gives it); empty when it offers none.</summary>
        string GoEntry { get; }

        /// <summary>The opening cue, while it is up: the chief engineer on the factory, and who the rival is.</summary>
        void ShowCue(IBoardView view, FactoryAndPadView factory);

        /// <summary>The stop on screen, or — when none waits — the hint of what Enter does.</summary>
        void ShowHalt(IBoardView view, CompanyView company, bool timeRunning);

        void ShowQuestions(IBoardView view);

        /// <summary>The pointer came over a question's answer.</summary>
        void AnswerHovered(string questionId, int answer);

        /// <summary>A question was answered with these words (said before the answer is applied).</summary>
        void Answered(string questionId, string answer);

        /// <summary>The go the stop offers was given (Enter), or put off (Space): said before it is acted on.</summary>
        void GoAnswered(string choice);

        /// <summary>The Board left the screen: its questions and its go are no longer put before the player.</summary>
        void Left();
    }

    public sealed class BoardStops : IBoardStops
    {
        readonly BoardReaders _readers;
        readonly IYearRunReader _run;
        readonly IBoardCues _cues;
        readonly ScreenFacts _facts;
        readonly List<KeyedLine> _halt = new List<KeyedLine>(), _cue = new List<KeyedLine>();
        readonly List<QuestionCard> _questions = new List<QuestionCard>();
        readonly List<string> _asked = new List<string>();
        bool _cueSaid;

        public BoardStops(BoardReaders readers, IYearRunReader run, IBoardCues cues, ScreenFacts facts)
        {
            _readers = readers ?? throw new ArgumentNullException(nameof(readers));
            _run = run ?? throw new ArgumentNullException(nameof(run));
            _cues = cues ?? throw new ArgumentNullException(nameof(cues));
            _facts = facts ?? throw new ArgumentNullException(nameof(facts));
        }

        ICompanyFormatter F => _readers.Names.Format;

        public string GoEntry { get; private set; } = string.Empty;

        static readonly string[] GoOptions = { "go", "not now" };

        static string ChoiceOf(string questionId) => "question:" + questionId;

        static string GoChoice(string entryId) => "go:" + entryId;

        /// <summary>The go on offer changed: the old one is withdrawn as a choice, the new one put before the player.</summary>
        void OfferGo(string entryId)
        {
            if (entryId == GoEntry)
            {
                return;
            }

            if (GoEntry.Length > 0)
            {
                _facts.Decisions.Withdrawn(GoChoice(GoEntry));
            }

            GoEntry = entryId;
            if (entryId.Length > 0)
            {
                _facts.Decisions.Presented(GoChoice(entryId), DecisionKind.Go, GoOptions);
            }
        }

        public void GoAnswered(string choice)
        {
            if (GoEntry.Length > 0)
            {
                _facts.Decisions.Made(GoChoice(GoEntry), choice);
            }
        }

        public void ShowCue(IBoardView view, FactoryAndPadView factory)
        {
            if (!_cues.Opening)
            {
                view.SetCue(string.Empty, Array.Empty<KeyedLine>(), string.Empty);
                return;
            }

            string rival = _readers.Names.RivalShortName;
            _cue.Clear();
            _cue.Add(new KeyedLine("factory", BoardText.FactoryCue(F, _readers.Names.Desk.Designs()[0].Name, factory)));
            _cue.Add(new KeyedLine("rival", BoardText.RivalCue(rival)));
            view.SetCue(BoardText.CueWho(_readers.Names.ChiefEngineer), _cue, BoardText.ShowMeTheJobs);
            if (!_cueSaid)
            {
                _cueSaid = true;
                _facts.Prompts.CueShown("factory");
                _facts.Prompts.CueShown("rival");
            }
        }

        public void ShowHalt(IBoardView view, CompanyView company, bool timeRunning)
        {
            StopHalt halt = _run.Current;
            _halt.Clear();
            if (timeRunning)
            {
                OfferGo(string.Empty);
                _halt.Add(new KeyedLine("running", BoardText.TimeRunning));
                view.SetHalt(string.Empty, _halt, string.Empty, false);
                return;
            }

            if (!halt.Waits)
            {
                OfferGo(string.Empty);
                _halt.Add(new KeyedLine("hint", company.Outcome == CompanyOutcome.Running ? BoardText.RunHint : BoardText.YearOverHint));
                view.SetHalt(string.Empty, _halt, string.Empty, false);
                return;
            }

            string go = string.Empty;
            int today = company.Today;
            IReadOnlyList<ManifestRowView> rows = null;
            foreach (CompanyEvent e in halt.Events)
            {
                string key = F.Count(e.Number);
                _halt.Add(new KeyedLine(key, BoardText.HaltLine(F, e, today)));
                if (e.Type != CompanyEventType.FirstFlightAwaitingGo)
                {
                    continue;
                }

                // A first flight that waits for its go: the stop repeats what it carries and how that stands, and Enter gives the go.
                rows ??= _readers.Manifest.Rows();
                foreach (ManifestRowView row in rows)
                {
                    if (row.EntryId != e.Subject || !row.FirstFlight || !row.CanFlyNow)
                    {
                        continue;
                    }

                    foreach (string job in row.JobIds)
                    {
                        _halt.Add(new KeyedLine(key + "-fit-" + job, BoardText.GoFit(F, _readers.Names.Job(job), _readers.Jobs.FitFor(job, row.DesignId))));
                    }

                    string odds = BoardText.GoOdds(F, row.Plan);
                    if (odds.Length > 0)
                    {
                        _halt.Add(new KeyedLine(key + "-odds", odds));
                    }

                    if (go.Length == 0)
                    {
                        go = row.EntryId;
                    }
                }
            }

            OfferGo(go);
            view.SetHalt(BoardText.HaltTitle(F, today, halt.Events.Count), _halt, GoEntry.Length > 0 ? BoardText.GoHint : BoardText.HaltHint, true);
        }

        public void ShowQuestions(IBoardView view)
        {
            _questions.Clear();
            foreach (QuestionView question in _readers.Events.Questions())
            {
                var answers = new List<string>(question.Options.Count);
                foreach (QuestionAnswer answer in question.Options)
                {
                    answers.Add(BoardText.Answer(answer));
                }

                _questions.Add(new QuestionCard(question.Id, BoardText.Question(F, question,
                    string.IsNullOrEmpty(question.EngineId) ? string.Empty : _readers.Names.Engine(question.EngineId),
                    string.IsNullOrEmpty(question.JobId) ? string.Empty : _readers.Names.Job(question.JobId)), answers));
            }

            view.SetQuestions(_questions);
            // As choices (the playtest log's): those no longer asked are withdrawn, those on screen presented — once, however often the Board is filled.
            for (int i = _asked.Count - 1; i >= 0; i--)
            {
                string asked = _asked[i];
                if (!_questions.Exists(card => card.QuestionId == asked))
                {
                    _facts.Decisions.Withdrawn(ChoiceOf(asked));
                    _asked.RemoveAt(i);
                }
            }

            foreach (QuestionCard card in _questions)
            {
                if (!_asked.Contains(card.QuestionId))
                {
                    _asked.Add(card.QuestionId);
                    _facts.Decisions.Presented(ChoiceOf(card.QuestionId), DecisionKind.Question, card.Answers);
                }
            }
        }

        public void AnswerHovered(string questionId, int answer)
        {
            foreach (QuestionCard card in _questions)
            {
                if (card.QuestionId == questionId && answer >= 0 && answer < card.Answers.Count)
                {
                    _facts.Decisions.Hovered(ChoiceOf(questionId), card.Answers[answer]);
                }
            }
        }

        public void Answered(string questionId, string answer) => _facts.Decisions.Made(ChoiceOf(questionId), answer);

        public void Left()
        {
            foreach (string questionId in _asked)
            {
                _facts.Decisions.Withdrawn(ChoiceOf(questionId));
            }

            _asked.Clear();
            OfferGo(string.Empty);
        }
    }
}
