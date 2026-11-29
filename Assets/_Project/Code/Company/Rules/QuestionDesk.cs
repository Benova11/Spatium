using System;
using System.Collections.Generic;
using System.Globalization;
using Spatium.Company.Definitions;
using Spatium.Company.State;

namespace Spatium.Company.Rules
{
    /// <summary>The answers a question can take. Each question kind accepts its own (see <see cref="IQuestionDesk.Options"/>).</summary>
    public enum QuestionAnswer
    {
        /// <summary>Grounding: pay to have the investigation back in service next month.</summary>
        Expedite = 0,

        /// <summary>Grounding: let it run its course.</summary>
        NormalPace = 1,

        /// <summary>Price cut: match the rival's price on the signed job.</summary>
        MatchPrice = 2,

        /// <summary>Price cut: keep the price by promising the job by the end of next month.</summary>
        PromiseEarlier = 3,

        /// <summary>Price cut: let the customer move to the rival and keep the break fee.</summary>
        LetItGo = 4,
    }

    /// <summary>
    /// What the answers to an open question would do, worked out without doing it — the one home of those figures (rules §9):
    /// <see cref="IQuestionDesk.Answer"/> applies exactly these, the screens show them.
    /// </summary>
    public sealed class QuestionPreview
    {
        public QuestionPreview(int groundedThroughIfExpedited, int groundedThroughAtNormalPace, double matchedPayM, int promisedDeadlineMonth)
        {
            GroundedThroughIfExpedited = groundedThroughIfExpedited;
            GroundedThroughAtNormalPace = groundedThroughAtNormalPace;
            MatchedPayM = matchedPayM;
            PromisedDeadlineMonth = promisedDeadlineMonth;
        }

        /// <summary>Grounding: the last month the engine stays grounded if the investigation is expedited (back the month after); −1 for a price cut.</summary>
        public int GroundedThroughIfExpedited { get; }

        /// <summary>Grounding: the last month it stays grounded at normal pace (as the line stands); −1 for a price cut.</summary>
        public int GroundedThroughAtNormalPace { get; }

        /// <summary>Price cut: what the job pays if the rival's price is matched, M; 0 for a grounding.</summary>
        public double MatchedPayM { get; }

        /// <summary>Price cut: the deadline month if the job is promised earlier; −1 for a grounding.</summary>
        public int PromisedDeadlineMonth { get; }
    }

    /// <summary>What the open questions offer. Changes nothing (what a read model is given).</summary>
    public interface IQuestionQuery
    {
        /// <summary>The answers a kind of question accepts, in the order the screen offers them.</summary>
        IReadOnlyList<QuestionAnswer> Options(QuestionKind kind);

        /// <summary>What each answer to <paramref name="question"/> would do as <paramref name="state"/> stands.</summary>
        QuestionPreview Preview(CompanyState state, OpenQuestion question);
    }

    /// <summary>Questions that stop the year until answered (paper <c>events</c> and <c>resolveEvent</c>).</summary>
    public interface IQuestionDesk : IQuestionQuery
    {
        void Raise(CompanyState state, QuestionKind kind, string engineId, string jobId);

        RuleResult Answer(CompanyState state, string questionId, QuestionAnswer answer);
    }

    public sealed class QuestionDesk : IQuestionDesk
    {
        static readonly IReadOnlyList<QuestionAnswer> GroundingOptions = Array.AsReadOnly(new[] { QuestionAnswer.Expedite, QuestionAnswer.NormalPace });
        static readonly IReadOnlyList<QuestionAnswer> UndercutOptions =
            Array.AsReadOnly(new[] { QuestionAnswer.MatchPrice, QuestionAnswer.PromiseEarlier, QuestionAnswer.LetItGo });

        readonly ScenarioDefinition _scenario;
        readonly ILedger _ledger;
        readonly INewsWire _news;
        readonly IRivalScript _rival;
        readonly ICompanyEvents _events;
        readonly ICompanyCalendar _calendar;

        public QuestionDesk(ScenarioDefinition scenario, ILedger ledger, INewsWire news, IRivalScript rival, ICompanyEvents events, ICompanyCalendar calendar)
        {
            _scenario = scenario ?? throw new ArgumentNullException(nameof(scenario));
            _ledger = ledger ?? throw new ArgumentNullException(nameof(ledger));
            _news = news ?? throw new ArgumentNullException(nameof(news));
            _rival = rival ?? throw new ArgumentNullException(nameof(rival));
            _events = events ?? throw new ArgumentNullException(nameof(events));
            _calendar = calendar ?? throw new ArgumentNullException(nameof(calendar));
        }

        public void Raise(CompanyState state, QuestionKind kind, string engineId, string jobId)
        {
            var q = new OpenQuestion
            {
                Id = "q" + (++state.NextQuestionNumber).ToString(CultureInfo.InvariantCulture), Kind = kind, Month = state.Month, EngineId = engineId ?? string.Empty,
                JobId = jobId ?? string.Empty,
            };
            state.Questions.Add(q);
            var text = kind == QuestionKind.ExpediteInvestigation
                ? _scenario.Engine(engineId).Name + " is grounded. Expedite the investigation for " + Money(_scenario.Tunables.Jobs.ExpediteCostM) + "?"
                : _scenario.Names.RivalShortName + " cut its prices. Match it on " + _scenario.Job(jobId).Name + ", promise it earlier, or let it go?";
            _events.Raise(state, CompanyEventType.QuestionRaised, text, q.Id);
        }

        public IReadOnlyList<QuestionAnswer> Options(QuestionKind kind) => kind == QuestionKind.ExpediteInvestigation ? GroundingOptions : UndercutOptions;

        public QuestionPreview Preview(CompanyState s, OpenQuestion q)
        {
            if (q.Kind == QuestionKind.ExpediteInvestigation)
                return new QuestionPreview(s.Month, s.EngineLine(q.EngineId).GroundedThroughMonth, 0, -1);
            var j = s.Job(q.JobId);
            return new QuestionPreview(-1, -1, CompanyMath.Round2(j.PayM * (1 - _scenario.Tunables.Jobs.UndercutFraction)), Math.Min(j.DeadlineMonth, s.Month + 1));
        }

        public RuleResult Answer(CompanyState s, string questionId, QuestionAnswer answer)
        {
            var q = s.Questions.Find(x => x.Id == questionId);
            if (q == null)
                return RuleResult.Refused("There is no such question.");
            if (!Offers(Options(q.Kind), answer))
                return RuleResult.Refused("That is not an answer to this question.");
            if (answer == QuestionAnswer.LetItGo && !_rival.CouldTake(s, s.Job(q.JobId), s.Month))
                return RuleResult.Refused(_scenario.Names.RivalShortName + " cannot carry " + _scenario.Job(q.JobId).Name + ": the customer stays.");
            s.Questions.Remove(q);
            var t = _scenario.Tunables.Jobs;
            var preview = Preview(s, q);
            if (q.Kind == QuestionKind.ExpediteInvestigation)
            {
                var name = _scenario.Engine(q.EngineId).Name;
                if (answer == QuestionAnswer.Expedite)
                {
                    _ledger.Post(s, LedgerCategory.Expedite, -t.ExpediteCostM, "expedited " + name + " investigation");
                    s.EngineLine(q.EngineId).GroundedThroughMonth = preview.GroundedThroughIfExpedited;
                    _news.Say(s, s.Month, NewsSender.You, "Expedited " + name + " investigation: back in service next month.");
                }
                else
                    _news.Say(s, s.Month, NewsSender.You, name + " investigation at normal pace.");
                return RuleResult.Done;
            }

            var j = s.Job(q.JobId);
            var def = _scenario.Job(q.JobId);
            switch (answer)
            {
                case QuestionAnswer.MatchPrice:
                    j.PayM = preview.MatchedPayM;
                    _news.Say(s, s.Month, NewsSender.You, "You matched " + _scenario.Names.RivalShortName + " on " + def.Name + ": it now pays " + Money(j.PayM) + ".");
                    break;
                case QuestionAnswer.PromiseEarlier:
                    j.DeadlineMonth = preview.PromisedDeadlineMonth;
                    j.PromisedEarly = true;
                    _news.Say(s, s.Month, NewsSender.You, "You kept your price on " + def.Name + " by promising it by the end of " + _calendar.MonthName(j.DeadlineMonth) + ".");
                    break;
                default:
                    // Checked above: the rival takes only what its rocket can carry (the paper game does not check; its jobs all fit).
                    _rival.TryTake(s, j, s.Month);
                    _ledger.Post(s, LedgerCategory.BreakFee, t.BreakFeeM, def.Name + " break fee");
                    _news.Say(s, s.Month, NewsSender.Rival, Capital(def.Customer) + " moves " + def.Name + " to " + _scenario.Names.RivalShortName + ". You keep a " +
                                                            Money(t.BreakFeeM) + " break fee.");
                    s.Manifest.ForEach(e => e.JobIds.Remove(def.Id));
                    break;
            }
            return RuleResult.Done;
        }

        static bool Offers(IReadOnlyList<QuestionAnswer> options, QuestionAnswer answer)
        {
            foreach (var option in options)
                if (option == answer)
                    return true;
            return false;
        }

        static string Money(double m) => m.ToString("0.0", CultureInfo.InvariantCulture) + " M";

        static string Capital(string text) => string.IsNullOrEmpty(text) ? text : char.ToUpperInvariant(text[0]) + text.Substring(1);
    }
}
