using System.Globalization;
using Spatium.Company.Reading;
using Spatium.Company.Rules;
using Spatium.Company.State;
using Spatium.Gameplay.Company.Flow;
using Spatium.Gameplay.Company.Proving;
using Spatium.UI.Formatting;

namespace Spatium.UI.Company
{
    /// <summary>
    /// The Board's words (year-one UX §9; S8 T3), the one table: its labels, a job's rows and fit line, a Manifest row, a stop, a proof
    /// under way, the questions' answers and the placeholders, in the glossary's words — speed to spare, fuel reserve, nose cover, tilt.
    /// Every number in them is formatted by <see cref="ICompanyFormatter"/> (<c>$21.8 M</c>, <c>1.15 t</c>, <c>260 m/s</c>, <c>2 Jul</c>),
    /// which the design desk's words share.
    /// </summary>
    public static class BoardText
    {
        public const string TitleNewCompany = "NEW COMPANY";
        public const string TitleContinue = "CONTINUE";
        public static string TitleContinueOf(string company) => TitleContinue + "  " + company;

        public const string Cash = "CASH", Net = "NET", Rockets = "ROCKETS", Pad = "PAD";
        public const string TabBoard = "Board  B", TabDesign = "Design  D", TabRecord = "Record  R", TabMenu = "Menu  Esc";
        public const string Manifest = "MANIFEST · NEXT FLIGHTS", Jobs = "JOBS", Questions = "A QUESTION FOR YOU", NewsWire = "NEWS WIRE", Next = "NEXT";
        public const string TakeTheJob = "Take the job", Decline = "Decline", GoForLaunch = "Go for launch", Run = "Run  Enter";
        public const string Signed = "SIGNED", FirstFlight = "FIRST FLIGHT", RouteFlight = "route flight", BeingProven = "BEING PROVEN", Held = "held";
        public const string NoFlights = "Nothing is on the Manifest. A signed job goes on the first rocket that can carry it.";
        public const string NoJobs = "No open jobs.";
        public const string NoNews = "—";
        public const string RunHint = "Nothing needs you today. Press Enter to let time run. It stops when something needs you.";
        public const string HaltHint = "Enter to go on";
        public const string FlightResult = "THE FLIGHT";
        public const string YearOverHint = "The year is over. Press R for the Record.";
        public const string FlightWaitsForGo = "waits for your go";
        public const string RunningToNextStop = "Enter to run";

        public static string NetAMonth(ICompanyFormatter f, double millions) => f.SignedMoney(millions) + " a month";

        public static string RocketsLine(ICompanyFormatter f, FactoryAndPadView factory) =>
            f.Count(factory.RocketsReady) + " ready · next " + f.Date(factory.NextReadyDay);

        public static string PadLine(ICompanyFormatter f, FactoryAndPadView factory, int today) =>
            factory.PadFreeFromDay <= today ? "free" : "busy until " + f.Date(factory.PadFreeFromDay) +
                                                       (string.IsNullOrEmpty(factory.PadBusyReason) ? string.Empty : " (" + factory.PadBusyReason + ")");

        // ---- Stops ---------------------------------------------------------------------------------------------------------------

        public static string HaltTitle(ICompanyFormatter f, int dayOfYear, int events) =>
            f.DateWithYear(dayOfYear) + " · " + (events == 1 ? "one thing needs you" : f.Count(events) + " things need you");

        public static string NextLine(ICompanyFormatter f, TimelineMarker marker, int today, string rivalShortName) =>
            (marker.Owner == Party.Rival ? rivalShortName + ": " : string.Empty) + marker.Label + " · " + f.Date(marker.Day) + " · in " +
            f.Days(System.Math.Max(0, marker.Day - today)) + " · " + RunningToNextStop;

        // ---- Jobs ----------------------------------------------------------------------------------------------------------------

        public static string JobHeading(JobView job) => job.DestinationName + " · " + job.Difficulty;

        public static string JobCustomer(JobView job) => job.Customer + " · " + job.What;

        public static string JobPayload(ICompanyFormatter f, JobView job) => "Payload " + f.Tonnes(job.PayloadKg) + " to " + job.DestinationName.ToLowerInvariant();

        public static string JobTerms(ICompanyFormatter f, JobView job) => "Pays " + f.Money(job.PayM) + " · Fly by " + f.DateWithYear(job.DeadlineDay);

        /// <summary>The rival's bid date on an open job; empty when it will not bid.</summary>
        public static string RivalBid(ICompanyFormatter f, JobView job, string rivalShortName, int today) =>
            job.RivalBidDay < 0 ? string.Empty : rivalShortName + " bids in " + f.Days(System.Math.Max(0, job.RivalBidDay - today));

        public static string SignedOn(JobView job) => string.IsNullOrEmpty(job.ManifestEntryId) ? "not on a flight yet" : "on a flight";

        /// <summary>The fit line (UX §3): the state in a word, then m/s first and tonnes second; <c>est.</c> until the design is proven.</summary>
        public static string Fit(ICompanyFormatter f, FitReadout fit)
        {
            string basis = fit.Basis == PerformanceBasis.Proven ? string.Empty : " · est.";
            switch (fit.State)
            {
                case FitState.Fits:
                    return "Fits · " + f.Speed(fit.SpeedToSpareMs) + " to spare" + (fit.SpareKg > 0 ? " · room for " + f.Tonnes(fit.SpareKg) + " more" : string.Empty) + basis;
                case FitState.Marginal:
                    return "Marginal · " + f.Speed(fit.SpeedToSpareMs) + " to spare · " + OneIn(f, fit.ShortfallChance) + " of falling short" + basis;
                case FitState.WillNotFit:
                    return "Cannot carry · needs another nose cover (" + fit.NeededFairingId + ")";
                default:
                    return double.IsInfinity(fit.SpeedToSpareMs) ? "Cannot reach" + basis : "Cannot reach · " + f.Speed(fit.SpeedToSpareMs) + " short" + basis;
            }
        }

        static string OneIn(ICompanyFormatter f, double chance) =>
            chance <= 0 ? "little chance" : "a 1 in " + f.Count(System.Math.Max(1, (int)System.Math.Round(1 / chance))) + " chance";

        // ---- Manifest ------------------------------------------------------------------------------------------------------------

        public static string ManifestRow(ICompanyFormatter f, ManifestRowView row, string destinationName) =>
            f.Count(row.Position) + "  " + row.DesignName + " B" + f.Count(row.Block) + " · " + f.Date(row.EstimatedDay) + " · " + destinationName + " · " +
            f.Tonnes(row.PayloadKg);

        /// <summary>A proof under way for a first flight: rehearsals flown of those planned, and the best so far in the glossary's words.</summary>
        public static string Proving(ICompanyFormatter f, ProofActivity activity) =>
            BeingProven + " · " + ProvingProgress(f, activity);

        /// <summary>Rehearsals flown of those planned, and the best so far (shared with the desk's progress line).</summary>
        public static string ProvingProgress(ICompanyFormatter f, ProofActivity activity) =>
            "rehearsal " + f.Count(activity.Flights) + " of " + f.Count(activity.Planned) +
            (double.IsNaN(activity.BestReserveMs) ? " · none has reached orbit yet" : " · best so far " + f.Speed(activity.BestReserveMs) + " to spare");

        /// <summary>The Board's proof line: which design and where, then <see cref="ProvingProgress"/>.</summary>
        public static string ProofLine(ICompanyFormatter f, ProofActivity activity, string designName, string destinationName) =>
            "Proving " + designName + " to " + destinationName.ToLowerInvariant() + " in the simulation · " + ProvingProgress(f, activity);

        // ---- Questions -----------------------------------------------------------------------------------------------------------

        public static string Question(ICompanyFormatter f, QuestionView question, string engineName, string jobName)
        {
            switch (question.Kind)
            {
                case QuestionKind.ExpediteInvestigation:
                    return engineName + " is grounded while the failure is investigated. Expedite for " + f.Money(question.ExpediteCostM) + " and it is back on " +
                           f.Date(question.BackIfExpeditedDay) + "; at the normal pace, " + f.Date(question.BackAtNormalPaceDay) + ".";
                default:
                    return "The rival has cut its prices and " + jobName + "'s customer asks you to match: " + f.Money(question.MatchedPayM) +
                           ", or keep the price by flying by " + f.Date(question.PromisedDeadlineDay) + ", or let it go for the " + f.Money(question.BreakFeeM) + " break fee.";
            }
        }

        /// <summary>The one table from an answer to its button.</summary>
        public static string Answer(QuestionAnswer answer)
        {
            switch (answer)
            {
                case QuestionAnswer.Expedite: return "Expedite the investigation";
                case QuestionAnswer.NormalPace: return "Normal pace";
                case QuestionAnswer.MatchPrice: return "Match the price";
                case QuestionAnswer.PromiseEarlier: return "Promise it earlier";
                default: return "Let it go";
            }
        }

        // ---- News and placeholders -----------------------------------------------------------------------------------------------

        /// <summary>The one table from a sender to its tag.</summary>
        public static string Sender(NewsSender sender, string rivalShortName)
        {
            switch (sender)
            {
                case NewsSender.You: return "YOU";
                case NewsSender.Rival: return rivalShortName.ToUpperInvariant();
                default: return "MARKET";
            }
        }

        public static string News(ICompanyFormatter f, NewsView item, string rivalShortName) =>
            f.Date(item.Day) + "  " + Sender(item.Sender, rivalShortName) + "  " + item.Text;

        /// <summary>The one table from a screen that is not built yet to its placeholder's title.</summary>
        public static string PlaceholderTitle(CompanyScreen screen)
        {
            switch (screen)
            {
                case CompanyScreen.Watch: return "WATCH";
                default: return "THE RECORD";
            }
        }

        public const string PlaceholderBody = "This screen is not built yet. Press B or Esc to go back to the Board.";

        public static string RecordBody(ICompanyFormatter f, YearSummary summary, CompanyOutcome outcome) =>
            (outcome == CompanyOutcome.Running ? "The year so far: " : outcome == CompanyOutcome.Bankrupt ? "The company ran out of money. " : "The year is over. ") +
            f.Count(summary.Flights) + " flights · " + f.Count(summary.Lost) + " lost · cash " + f.Money(summary.StartCashM) + " to " + f.Money(summary.CashM) + " · " +
            f.Count(summary.JobsWon.Count) + " jobs delivered, " + f.Count(summary.JobsToRival.Count) + " to the rival.";
    }
}
